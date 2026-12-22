# Faz 8 doğrulama raporu

Genel koşu: 2026-11-20T17:02:07.7541807+03:00 – 2026-11-20T17:04:38.4495770+03:00. Tüm zamanlar koşucunun ISO saat dilimiyle kaydedilmiştir. **211 regresyon başarılı**, gerçek CLI/web Keycloak PKCE, fatura/MRP ve yeniden başlatma kalıcılığı başarılı. Başlangıç servis durumu `running`; geri yükleme `True`.

## Değişiklik

`04_AI_MODULE/evaluate_history.py`: tek tenant günlük CSV kalite kontrolü ve iç model seçimini dış testten ayıran rolling değerlendirme. Yeni bağımlılık/şema yok; SQL yazımı yok; canlı tahmin/MRP sözleşmesi değişmedi. Kullanım: [Phase8_Runbook.md](Phase8_Runbook.md).

## Test kapsamı

Önceki 201 kontrol + 10 yeni Python testi = 211. Yeni testler: sıralama/açık sıfır, tenant karışması, tekrar, tarih boşluğu, negatif/sonlu olmayan değer, kısmi gün, şema/boş/yetersiz/eski geçmiş, pencere sayısı, dış test sızıntısı ve havuzlanmış metrikler, gerçek model ile sıfır seri. Ayrıca CLI ile üç ürün × üç dış pencere sentetik değerlendirme ve mevcut raporun üzerine yazma reddi geçti. Bu ek CLI doğrulamaları 211 sayısına ayrı test olarak eklenmedi.

React 24 test ve üretim/tip derlemesi; .NET 0 hata/0 uyarı; 19 ledger, 7 JWT, 67 Faz 6 SQL/HTTP, 15 Faz 7 hosting/session, toplam 20 Python unit, 14 Python SQL/API, 45 MRP kontrolü geçti. Teslim SQL betiği iki kez uygulandı; model drift ve pip check temiz. Bu fazda yeni tarayıcı testi yapılmadı; önceki Faz 7 tarayıcı kapsam sınırları geçerlidir.

## Sentetik dış test sonuçları

Kesim: 2026-11-20; ürün başına 730 gün; üç ayrı 30 günlük dış pencere. Pooled MAE miktar birimindedir.

| Sentetik ürün | Seçilen yaklaşım MAE | Haftalık referans MAE | Referanstan kötü pencere |
|---|---:|---:|---:|
| 1 | 3.1697 | 3.6444 | 0/3 |
| 2 | 3.6077 | 3.9333 | 0/3 |
| 3 | 4.7486 | 3.9667 | 1/3 |

Üçüncü üründe seçilen yaklaşım referanstan kötü kaldı. Bu sonuç gizlenmedi ve API model seçim kuralı bu rapora göre değiştirilmedi. Gerçek veri verilmedi; gerçek işletme başarısı veya model iyileşmesi iddia edilmez. Stok tükenmesinin kayıp talebi gözlenmez. `--source real` operatör beyanıdır.

## Genel test kanıtı ve temizlik

- Koşucu: `run_general_checks.ps1`; çıktı `.local/logs/phase8-general-output.log`.
- Transcript: `PROJE_KLASORU\.local\logs\general-checks-20261120-170207.log`.
- Sonuç: `.local/general-checks-last.json` (sonraki koşularda güncellenir).
- Silinmesi ve ardından DB_ID yokluğu doğrulanan DB'ler: `ERP_Phase2_Test_7175f41d5e9341da986b1f0b35b4821f`, `ERP_Phase3_Test_b63e09f9bc3a425a9eff54344d6e5f21`.
- Kalıcı ERP_Development üzerinde salt okunur DBCC CHECKDB / CHECKCONSTRAINTS temiz; servisler başlangıç durumunda bırakıldı.
- Canlı genel test, izin verilen tek iptal edilmiş kontrol faturasını kalıcı demo tenant'ta bıraktı; stok net değişmedi.

İlk hedefli unittest çağrısı proje kökünden yapıldığında Python modül yolu nedeniyle import edilemedi; AI modül dizininden çağrı ve genel koşucu içindeki doğru dizinden bütün testler geçti. Başarısız ilk çağrı başarılı koşu gibi sayılmadı.

## Sonraki adım

Gerçek veri elde edilince müşteri dosyasını depoya eklemeden aynı sözleşmeyle değerlendirin; veri paylaşılana kadar bu adım bekler. Cache veya kalıcı model deposu için gerçek gecikme/güncellik ölçümü gerekir. Faz 9 teslim/kurulum/demo dokümantasyonudur; yeni faz kullanıcı talimatı gerektirir.
