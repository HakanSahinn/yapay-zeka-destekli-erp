# Faz 8 — Veri kalitesi ve zaman sıralı model değerlendirmesi

Kullanıcının “Kaldığın yerden devam et” talimatı ile başlatıldı. Mimari tercih: mevcut HTTP tahmin sözleşmesini ve MRP davranışını koruyan, çevrimdışı çalışan bir değerlendirme aracı. Yeni paket, migration veya DB veri aktarımı yoktur. Gerçek müşteri verisi henüz verilmedi; gerçek veri performansı doğrulanmış değildir.

## Girdi sözleşmesi

UTF-8 CSV başlığı tam olarak `tenant_id,product_id,date,quantity`. Her satır tek tenant, ürün ve tamamlanmış UTC gününün satış miktarıdır. UUID kimlikler kullanılır. İptal edilmemiş onaylı satışlardan kaynak sistemde günlük toplulaştırma yapılmalıdır. Araç bu iş kuralının kaynakta doğru uygulandığını bağımsız doğrulayamaz.

Tek dosyada yalnızca `--tenant` ile verilen tenant bulunabilir. Ürün başına 210–730 gün, tekil ve kesintisiz tarih gerekir. Son gün `--as-of` tarihinden bir gün önce olmalıdır. Satır sırası serbesttir; araç sıralar. Negatif/NaN/sonsuz miktarlar, tekrar eden ürün/gün ve eksik günler reddedilir. Eksik günler otomatik sıfır yapılmaz: yalnızca satış yapılmadığı doğrulanan günler için açık sıfır satırı hazırlanmalıdır. Başlangıç öncesi satış yokluğu uydurulmaz. En az üç dış pencere için 270 gün gerekir; `windows=1..12` ve yeterli geçmiş zorunludur.

Örnek satır (tam dosyanın gerekli günlük geçmişi içermesi gerekir):

```csv
tenant_id,product_id,date,quantity
00000000-0000-0000-0000-000000000001,00000000-0000-0000-0000-000000000002,2026-11-19,12.5
```

## Çalıştırma

Proje kökünde PowerShell:

```powershell
Push-Location 04_AI_MODULE
try {
  .venv/Scripts/python.exe evaluate_history.py --input C:/veri/sales.csv --tenant 00000000-0000-0000-0000-000000000001 --as-of 2026-11-20 --source real --windows 3 --output C:/veri/evaluation-20261120.json
} finally { Pop-Location }
```

Tarih, tenant ve yollar gerçek dosyaya göre verilmelidir. `--source real` yalnızca operatör beyanıdır; dosyayı gerçek veri haline getirmez. Müşteri CSV/raporları depoya eklenmemelidir. Rapor tenant/ürün kimliklerini ve toplam metrikleri içerir; erişimi buna göre kısıtlayın. Araç SQL'e bağlanmaz ve içe aktarma yapmaz. Mevcut rapor veya girdi dosyası üzerine yazmayı reddeder. Başarısız doğrulama yeni rapor üretmez.

## Değerlendirme tasarımı

Son `windows × 30` gün, ardışık ve çakışmayan dış test pencerelerine ayrılır. Her pencerede mevcut `forecast` yalnızca o pencerenin öncesindeki geçmişi alır. Model seçimi bu geçmişin içindeki iki validation penceresinde yapılır; iç holdout ve dış test birbirinden ayrıdır. Sonraki dış pencere önceki test günlerini artık gözlenmiş geçmiş olarak kullanır. Bu, periyodik yeniden eğitim senaryosudur.

Her dış pencerede seçilmiş modelin 30 günlük tahmini haftalık seasonal-naive ile karşılaştırılır. MAE/RMSE ve sıfır politika bilgisiyle MAPE/WAPE; model seçimi ve referanstan kötüleşme bayrağı raporlanır. Birleştirilmiş metrikler bütün dış test günlerinden hesaplanır; yüzdelerin aritmetik ortalaması alınmaz. Rapor SHA-256 girdi özeti, tenant, kesim tarihi, kaynak türü ve sıfır gün sayısını taşır. Ham müşteri satırları rapora kopyalanmaz.

Kontrollü sentetik kanıt:

```powershell
Push-Location 04_AI_MODULE
try { .venv/Scripts/python.exe evaluation_checks.py } finally { Pop-Location }
```

Sabit 2026-11-20 kesimi, seed=42, üç ürün × 730 gün ve üç dış pencere ile `artifacts/Phase8_Evaluation.json` yeniden üretilir. CSV geçici dizinde oluşturulup temizlenir. Bu betik yalnızca kendi sentetik rapor dosyasını günceller; müşteri raporu yolunu kabul etmez. Genel koşucu bunu da çalıştırır.

## Sınırlar ve sonraki karar

Satış, stok tükenmesi nedeniyle karşılanamayan talebi göstermez. İade/negatif satış bu sözleşmede yoktur. Gerçek veri alınmadan model iyileşmesi iddia edilemez. Bu faz API'ye cache/kalıcı model deposu veya otomatik model terfisi eklemez; gerçek trafik gecikmesi ve güncellik gereksinimi ölçüldükten sonra ayrı bir değişiklik olarak değerlendirilmelidir. Çevrimdışı araç güvenilir yerel dosyalar için tasarlanmıştır; internete açık yükleme servisi değildir.

Sonraki faz: teslim dokümantasyonu, kurulum/tekrar üretilebilirlik ve bitirme projesi demo senaryosu. Yeni faz kullanıcı talimatıyla başlatılır.
