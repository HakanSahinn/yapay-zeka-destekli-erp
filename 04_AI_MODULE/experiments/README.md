# Tahmin ve ikmal deneyleri

Jüri geri bildirimi üzerine eklenen çevrimdışı deneyler. ERP uygulaması ve tahmin servisi bu klasörü kullanmaz; deneyler veritabanına bağlanmaz.

| Dosya | Görevi |
|---|---|
| `demand_data.py` | Yapay seriler, iki gerçek veri kümesinin okunması, talep sınıfı ve dengeli ürün seçimi |
| `models.py` | Karşılaştırılan on tahmin yöntemi; XGBoost ve haftalık referans tahmin servisinin kendi kodudur |
| `evaluation.py` | Test pencereleri, ölçekli hatalar, tahmin servisinin model seçme kuralı |
| `inventory.py` | ERP'nin ikmal formülü ve gün gün stok benzetimi |
| `bias_check.py` | XGBoost'un seyrek satışta fazla tahmin yapmasının nedeni |
| `new_products.py` | Önerilen model seçiminin ilk deneyde kullanılmayan ürünlerde sınanması |
| `summary.py` | Kayıtlı tahminlerden bütün sonuç tabloları |
| `run_experiments.py` | Adımları çalıştırır |

## Veri

Gerçek veriler depoda yer almaz. Aşağıdaki adreslerden indirilip belirtilen yere konur:

| Veri | Adres | Yer |
|---|---|---|
| Online Retail II (D. Chen, UCI, CC BY 4.0) | https://archive.ics.uci.edu/dataset/502/online+retail+ii | `.local/deney/indirilen/uci/online_retail_ii.zip` |
| M5 (Walmart; tahmin yarışması verisi) | https://github.com/Nixtla/m5-forecasts/raw/main/datasets/m5.zip | `.local/deney/indirilen/m5/m5.zip` |

Jüriye sunulan sonuçlar `01_DOKUMANTASYON/Ilerleme_Raporu.pdf` dosyasındadır; PDF `build_progress_report.py` ile üretilir. Kullanılan dosyaların SHA-256 özetleri `artifacts/Experiment_Results.json` içindeki `sources` bölümündedir.

## Çalıştırma

statsmodels yalnızca deneyler için gerekir; tahmin servisinin ortamına kurulmaz. `04_AI_MODULE` içinde:

```powershell
python -m venv ..\.local\deney-ortami
..\.local\deney-ortami\Scripts\python -m pip install -r experiments\requirements.txt
..\.local\deney-ortami\Scripts\python -X utf8 -m experiments.check_statistical_models
..\.local\deney-ortami\Scripts\python -X utf8 -m experiments.run_experiments prepare forecast explain confirm summarize
```

Tahmin adımı 12 iş parçacıklı bir işlemcide birkaç dakika sürer. Tohum sabittir (`SEED = 20261227`). Hesap kuralları `tests/test_experiments.py` ile genel koşuda da denetlenir.
