# Jüri teslimi kabul kaydı — 27 Aralık 2026

Kapsam, ön dosyanın 1–2. sayfalarıdır. 3–4. sayfalardaki ticarileştirme, bulut ve mobil uygulama gelecek çalışmadır. Danışman adı ön dosyada boş olduğu için sunuma yazılmadı.

| Ön dosyadaki istek | Projedeki karşılığı |
|---|---|
| Cari: müşteri/tedarikçi, borç/alacak | Türlü ve iletişim bilgili kartlar, hareketlerden oluşan bakiye, ekstre, tahsilat ve ödeme |
| Stok: mevcut stok, kritik eşik, otomatik alarm | Hareketlerden oluşan stok, eşiğe inince açılan alarm kaydı, bildirim paneli |
| Satış: kim, ne zaman, hangi ürün, kaç adet | Taslak, onay ve iptal akışlı faturalar |
| AI: 30 günlük talep tahmini, hata ölçüleri | XGBoost ve haftalık referans; MAE, RMSE, MAPE, WAPE |
| Stok tavsiyesi | Talep + kritik eşik − mevcut stok − beklenen giriş |
| Katmanlı mimari, API-first | Entities, DataAccess, Business, WebAPI; 57 işlemlik OpenAPI sözleşmesi |
| Çok kiracılı yapı, SQL enjeksiyonuna karşı koruma, yetki | Her tabloda TenantId, parametreli sorgular, üç rol |
| SRS, UML ve ER | `SRS_Gereksinim_Dokumani.pdf`, `UML_ve_ER_Diyagramlari.pdf` |
| SQL betikleri | `02_VERITABANI/Database_Design_and_Scripts.sql`, tek komutla kurulum için `Create_Database.sql` |
| Jüri geri bildirimi: daha geniş veri, algoritma karşılaştırması, ikmale etkisi | `Ilerleme_Raporu.pdf`, `04_AI_MODULE/experiments` |
| C# projesi, Python kodu, model raporu | `03_BACKEND_SOURCE_CODE`, `04_AI_MODULE/Demand_Forecasting.py`, `04_AI_MODULE/Model_Performans_Raporu.pdf` |

Son genel koşu 27.12.2026 22:17 itibarıyla 743 kontrol, gerçek oturum, satış, tahmin ve yeniden başlatma testi başarılı. Ayrıntı ve sınırlar [düzeltme raporunda](Duzeltme_Raporu.md).

Kaynak ön dosyanın SHA-256 değeri: 31697B18DA7BDAF8832DC736298089F4164C2E35ADB35C5CEDDCFD7DA6D51A49.
