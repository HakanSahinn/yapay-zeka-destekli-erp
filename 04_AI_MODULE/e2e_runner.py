"""Real LocalDB -> Python HTTP -> authenticated .NET HTTP -> planning checks."""
import json
import os
from pathlib import Path
import re
import secrets
import socket
import subprocess
import threading
import time
from contextlib import closing
from datetime import datetime, timezone
from uuid import uuid4, UUID
import pyodbc
import uvicorn
import business_day
from main import create_app
from repository import SalesRepository
from seed_synthetic_data import seed_database
from Demand_Forecasting import forecast

ai_root=Path(__file__).resolve().parent
root=ai_root.parent
connection=os.environ["ERP_AI_TEST_CONNECTION_STRING"]
match=re.search(r"(?:^|;)Database=(ERP_Phase3_Test_[0-9a-f]{32})(?:;|$)",connection,re.I)
if not match: raise RuntimeError("Dedicated test DB required")
with closing(pyodbc.connect(connection,autocommit=True)) as c:
    if c.getinfo(pyodbc.SQL_DATABASE_NAME).lower()!=match[1].lower(): raise RuntimeError("Wrong test database")
tenant=uuid4()
manifest=seed_database(connection,tenant,business_day.today())
repo=SalesRepository(connection)
evaluation={"source":"synthetic_phase4_test_database","seed":manifest,
            "results":[{"product_id":p,**forecast(repo.load(tenant,UUID(p)))} for p in manifest["products"]]}
artifacts=ai_root/"artifacts"
artifacts.mkdir(exist_ok=True)
(artifacts/"Phase4_Evaluation.json").write_text(json.dumps(evaluation,indent=2,allow_nan=False),encoding="utf-8")
key=secrets.token_urlsafe(48)
sock=socket.socket()
sock.bind(("127.0.0.1",0))
sock.listen(128)
base_url=f"http://127.0.0.1:{sock.getsockname()[1]}/"
server=uvicorn.Server(uvicorn.Config(create_app(repo,{str(tenant):key}),log_level="error"))
thread=threading.Thread(target=lambda:server.run(sockets=[sock]),daemon=True)
thread.start()
try:
    deadline=time.monotonic()+15
    while not server.started:
        if time.monotonic()>deadline: raise RuntimeError("Python startup timeout")
        time.sleep(.02)
    config={"DatabaseName":match[1],"ConnectionString":os.environ["ERP_CONNECTION_STRING"],
            "BaseUrl":base_url,"TenantId":str(tenant),"ServiceKey":key,"ProductIds":manifest["products"],
            "StockMovementCount":manifest["rows"]["StockMovements"],
            "AccountMovementCount":manifest["rows"]["AccountMovements"],"ArtifactDirectory":str(artifacts)}
    env=os.environ.copy()
    env["ERP_E2E_CONFIG"]=json.dumps(config)
    result=subprocess.run(["dotnet","run","--project","ERP.MrpChecks","--no-build"],cwd=root/"03_BACKEND_SOURCE_CODE",env=env,timeout=240)
    if result.returncode: raise SystemExit(result.returncode)
finally:
    server.should_exit=True
    thread.join(timeout=10)
    sock.close()

def number(x): return "tanımsız" if x is None else f"{x:.3f}"
lines=["# Model Performans Raporu", "", "## Veri ve deney tasarımı", "",
       f"Üretim zamanı (UTC): {datetime.now(timezone.utc).isoformat()}",
       f"Kaynak: ayrı, koşu sonunda temizlenen LocalDB üzerinde sentetik satışlar. {manifest['start_date']}–{manifest['end_date']}; {manifest['sales_days']} gün ve 3 ürün.",
       "", "RNG seed=42. Hafta sonu düşüşü, yıllık mevsimsellik ve belirli kampanya günlerinde sıçrama içerir. Gerçek işletme verisi kullanılmadı.",
       "", "İlk iki validation penceresi 30'ar gündür; model, ortalama validation MAE ile seçilir. Son 30 gün bağımsız holdout testidir. Eşitlikte seasonal naive seçilir. Test sonucu model seçimine geri beslenmez.",
       "", "XGBoost: 160 ağaç, max_depth=3, learning_rate=0.05, reg:squarederror, hist, random_state=42, n_jobs=1. Özellikler: hafta günü, yıllık sin/cos, zaman eğilimi, 1/7/14/28 günlük gecikmeler ve önceki 7/28 gün ortalamaları.",
       "", "Tahmin recursive 30 adımdır; gelecek günlerin gerçek satışları gecikme/ortalama özelliklerine eklenmez. Referans son haftanın tekrarından oluşur. Canlı tahmin, seçilen yaklaşımın bütün tamamlanmış geçmişe yeniden fit edilmesiyle üretilir.",
       "", "## Son 30 günlük test metrikleri", "",
       "| Ürün | Aday | MAE | RMSE | MAPE % | WAPE % |", "|---|---|---:|---:|---:|---:|"]
for i,r in enumerate(evaluation["results"],1):
    for candidate,m in r["test_metrics"].items():
        lines.append(f"| Demo {i} | {candidate} | {number(m['mae'])} | {number(m['rmse'])} | {number(m['mape_percent'])} | {number(m['wape_percent'])} |")
lines.extend(["", "## Model seçimi ve zayıflıklar", "", "| Ürün | Validation seçimi | XGBoost validation MAE | Referans validation MAE | Seçilen model testte referanstan kötü mü? |", "|---|---|---:|---:|---|"])
for i,r in enumerate(evaluation["results"],1):
    means={k:sum(f[k]["mae"] for f in r["validation_folds"])/len(r["validation_folds"]) for k in ("xgboost","seasonal_naive")}
    worse=r["test_metrics"][r["selected_model"]]["mae"]>r["test_metrics"]["seasonal_naive"]["mae"]
    lines.append(f"| Demo {i} | {r['selected_model']} | {number(means['xgboost'])} | {number(means['seasonal_naive'])} | {'Evet' if worse else 'Hayır'} |")
lines.extend(["", "MAE ve RMSE ürün miktarı birimindedir. MAPE sıfır gerçek satış günlerini dışlar; dışlanan gün sayısı ham JSON'da bulunur. WAPE bütün günleri kapsar. MAPE/WAPE paydası sıfırsa null kullanılır; sıfır günleri keyfi epsilon ile doldurulmaz.",
              "", "ModelUnderperformsBaseline alanı, seçilen modelin son test MAE'si referanstan kötüyse planlayıcıya bunu bildirir. Bu uyarı seçim sürecini holdout'a göre geriye dönük değiştirmez. Üretimde izleme ve yeniden eğitim politikası gerekir.",
              "", "## Sınırlar ve tekrar üretim", "",
              "Sentetik başarı gerçek işletme başarısı değildir. Stok tükenmesinden kaynaklı gözlenemeyen kayıp talep modellenmez. Gelecek kampanya planı entegrasyonu yoktur. Güven aralığı/olasılıksal emniyet stoğu ve çoklu depo/kur modeli bu sürümde yoktur. Satın alma siparişi ve kısmi mal kabul takibi backend içinde mevcuttur.",
              "", "MRP yalnızca öneri üretir: max(0, tedarik süresi içindeki tahmini satış + kritik stok - mevcut stok - teyitli giriş miktarı). Sipariş tabanlı uç açık siparişlerin tedarik penceresindeki kalan miktarını kullanır; manuel uç planlayıcı girdisini kullanır. İki kaynak birlikte toplanmaz. Miktar, adetle sayılan birimlerde tam sayıya, KG, LİTRE ve METRE gibi ölçülen birimlerde dört ondalığa yukarı yuvarlanır. Gelen mal miktarı, ilgili süre içinde varacak teyitli toplamdır; zaman bazlı teslimat/stockout simülasyonu yapılmaz.",
              "", "Tam akış için 01_DOKUMANTASYON/run_full_checks.ps1 çalıştırılır. requirements.txt bütün Python sürümlerini sabitler. Phase4_Evaluation.json tam fold/test metriklerini, günlük tahminleri ve veri manifestini içerir; Mrp_E2E_Result.json doğrulanmış önerileri içerir.",
              "", "Teknik kaynaklar: [XGBoost API](https://xgboost.readthedocs.io/en/stable/python/python_api.html), [zaman sıralı değerlendirme](https://scikit-learn.org/stable/modules/generated/sklearn.model_selection.TimeSeriesSplit.html)."])
(ai_root/"Model_Performans_Raporu.md").write_text("\n".join(lines)+"\n",encoding="utf-8")
print("SUCCESS: real JWT/.NET/Python/MSSQL end-to-end flow and model report")
