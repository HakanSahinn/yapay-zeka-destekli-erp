# Python talep tahmin servisi

Python 3.12+ gerekir. Doğrulama Python 3.12.16 ile yapıldı.
Başka makinede kendi Python kurulumunuzla `python -m venv .venv` kullanın.
`requirements.in` doğrudan bağımlılıkları, `requirements.txt` doğrulanan tam sürümleri içerir.

## Kurulum ve başlatma

04_AI_MODULE içinde `.venv\Scripts\python -m pip install -r requirements.txt`.
ODBC Driver 18 for SQL Server işletim sisteminde kurulu olmalıdır.

Ortam değişkenleri:
- ERP_AI_CONNECTION_STRING: yalnızca okuma yetkili MSSQL hesabının ODBC bağlantısı.
- ERP_AI_TENANT_KEYS: JSON nesnesi; tenant UUID -> en az 32 karakterlik benzersiz servis sırrı.
- ERP_AI_SEED_CONNECTION_STRING: sadece seed CLI için yazma yetkili ayrı demo bağlantısı.

` .venv\Scripts\python -m uvicorn main:create_app --factory --host 127.0.0.1 --port 8000 --workers 1`

GET /health/live yalnızca process canlılığıdır. GET /v1/forecast/{product_uuid} için
X-Tenant-Id ve Authorization: Bearer <tenant'a özel servis sırrı> gerekir.
DTO schema_version=1, tenant_id/product_id, 30 günlük daily_forecast ve toplam,
selected_model, trained_through, validation_folds ve test_metrics içerir.
İş yükü süreç başına tek tahminle sınırlıdır; dolulukta Retry-After ile 503 döner.
30 günlük ufuk sabittir. Ürün yok:404; geçmiş yetersiz/geçersiz:422; DB yok:503.
Başarısız tahmin sıfır talep olarak döndürülmez.

Servis yalnızca güvenilir backend tarafından çağrılmalı; tarayıcıya servis sırrı verilmemelidir.
Yerel geliştirme loopback HTTP kullanır. Ağ erişiminde HTTPS/mTLS ve ağ kısıtlaması uygulanmalıdır.
Servis sırrı herhangi bir tenant başlığını yetkilendirmez: anahtar yalnızca kayıtlı tenant'ına erişir.
.NET MrpService entegrasyonu tamamlandı. Cache/kalıcı model deposu yoktur; tahmin isteğinde yeniden hesaplanır.

## Sentetik veri

` .venv\Scripts\python seed_synthetic_data.py --tenant <DEMO_UUID>` yalnızca önizleme yapar.
`--apply` eklenirse ERP_AI_SEED_CONNECTION_STRING hedefindeki BOŞ demo tenant'a yazar.
Üretim bağlantısı kullanmayın. Betik schema oluşturmaz; EF migration önceden uygulanmalıdır.
Tek DB transaction, tenant'a özel transaction lock, altı tabloda boşluk kontrolü,
aynı tenant'a tekrar seed reddi ve hatada rollback vardır. Mevcut veriyi silmez.
İlk satın alma tüm satışları ve 100 birim rezervi karşılar. Günlük satış faturaları,
satırları, stok/cari hareketleri birlikte eklenir; özetler aynı transaction'da ledger'dan türetilir.
Bu yalnızca demo/fixture üretim yoludur; uygulama iş servislerinin yerini almaz.
CreatedAt gerçek seed zamanıdır; InvoiceDate/OccurredAt geçmiş sentetik işlem zamanıdır.
Son iki takvim yılı; deterministik RNG, hafta sonu düşüşü, yıllık mevsimsellik ve kampanya sıçramaları.
Kampanya günleri modelin gelecekteki hedeflerinden çıkarılmaz; yalnızca üretici bunları kullanır.

## Model ve değerlendirme

XGBoost; haftanın günü, yıllık sin/cos, zaman eğilimi, 1/7/14/28 günlük gecikmeler,
önceki 7/28 gün ortalamaları. Recursive tahminde sonraki günler önceki tahminleri kullanır.
Referans: son haftayı tekrarlayan seasonal naive. İki ardışık 30 günlük validation
fold'unda ortalama MAE daha düşük olan seçilir; eşitlikte basit referans seçilir.
Son 30 gün seçimde kullanılmaz ve iki adayın test metrikleri birlikte raporlanır.
Seçilen yaklaşım bütün tamamlanmış günlük geçmişe yeniden fit edilerek gelecek 30 gün tahmin edilir.
MAE/RMSE miktar biriminde; MAPE yalnızca pozitif gerçek satış günlerinde, dışlanan gün sayısıyla;
WAPE tüm günlerde toplam mutlak hatanın toplam satışa oranı. Payda sıfırsa JSON null.

Kaynak: tenant'a ait, iptal edilmemiş onaylı satış faturaları; Türkiye saatine göre günler, en çok son 730 gün.
Kısmi bugünkü gün hariç; ilk gözlenen satıştan sonraki eksik günler sıfır kabul edilir.
İade/tahsilat akışı kapsamda değildir. Stok tükenmesinden kaynaklı kayıp talep gözlenemez;
satış tahminini doğrudan sınırsız talep tahmini saymayın. En az 180 günlük geçmiş gerekir.
Sentetik veri başarısı gerçek ürün/işletme performansının kanıtı değildir.

## Kontroller

` .venv\Scripts\python -m unittest discover -s tests -v`

integration_checks.py yalnızca ERP_AI_TEST_CONNECTION_STRING ile verilen benzersiz
ERP_Phase3_Test_<32 hex> veritabanına yazar; migration/oluşturma/temizliği PowerShell koşucusu yapar.
Kontroller: ledger mutabakatı, tekrar seed koruması, tenant izolasyonu, 3 ürün tahmini,
gerçek HTTP auth/tenant/UUID/JSON sözleşmesi. XGBoost'un referansı mutlaka yenmesi beklenmez.
artifacts/Phase3_Evaluation.json test verisinden elde edilen ara çıktıdır;
nihai sonuçlar Model_Performans_Raporu.md dosyasındadır.

Teknik kaynaklar:
- https://xgboost.readthedocs.io/en/stable/python/python_api.html
- https://scikit-learn.org/stable/modules/generated/sklearn.model_selection.TimeSeriesSplit.html
- https://fastapi.tiangolo.com/tutorial/security/

Windows uçtan uca test koşucusu: ./run_checks.ps1 (kendi benzersiz test DB'sini oluşturur ve temizler).
Tam koşucu: ../01_DOKUMANTASYON/run_full_checks.ps1. Son sonuç: [düzeltme raporu](../01_DOKUMANTASYON/Duzeltme_Raporu.md).

## Genişletilmiş deneyler

`experiments/`, 96 yapay ve 160 gerçek ürünle on tahmin yöntemini karşılaştırır ve hatanın satın alma önerisine etkisini stok benzetimiyle ölçer. Servis bu klasörü kullanmaz. [Çalıştırma](experiments/README.md), [sonuçlar](../01_DOKUMANTASYON/Ilerleme_Raporu.pdf).

## Gerçek veriyle çevrimdışı değerlendirme

evaluate_history.py CSV dosyasını tek tenant ve açık günlük gözlemlerle doğrular; iç model seçimi ve ayrı dış test pencereleriyle değerlendirme üretir. SQL yazımı veya canlı model değişikliği yapmaz. [Sözleşme ve komutlar](../01_DOKUMANTASYON/Gelistirme_Kayitlari/Phase8_Runbook.md), [ilk sonuçlar](../01_DOKUMANTASYON/Gelistirme_Kayitlari/Phase8_Checks.md).
