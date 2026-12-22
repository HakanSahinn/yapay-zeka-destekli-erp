# Çalışma kuralları

Bu projede yapay zekâ kodlama asistanlarından yararlanıldı. Bu dosya, asistanın uyması gereken proje kurallarını tutar.

## Çalışma biçimi

- Mevcut PDF'yi (`Bitirme Projesi.pdf`) koru.
- Kodun tamamını sohbete yazma; incelemede ilgili satırları oku. Her adımı en fazla 5-6 maddede dosya yolları, build/test sonucu ve kritik notlarla özetle.
- Yeni faza açık onay olmadan geçme. Köklü şema değişikliği, yeni NuGet/Python/npm paketi ve mimari kırılma öncesinde gerekçe ve onay gerekir.
- Migration üretmek veritabanına uygulama izni değildir. Gerçek veritabanına güncelleme ve demo verisi yükleme ayrıca açıkça istenmelidir.
- Gizli bilgi commit etme. `.local` parolaları, sertifikaları, yedekleri ve çalışma ortamını içerir; paylaşılmaz. `.venv`, `.local/python-3.12.16` kopyasına bağlı olabilir, silme. Sistem Java'sını değiştirme.
- Yapay veri başarısını gerçek veri başarısı olarak sunma. Yapılmayan testi yapılmış gösterme.

## Mimari ve iş kuralları

- .NET 8 / EF Core 8 / SQL Server; ERP.Entities, ERP.DataAccess, ERP.Business, ERP.WebAPI. Tahmin servisi Python FastAPI'dir.
- Stok ve cari hareketleri esas kayıttır. CurrentStock ve CurrentBalance yalnızca Business tarafından, hareketle aynı transaction içinde güncellenir; DTO'dan değiştirilemez.
- Onaylı faturalar ve hareketler silinmez; iptal ters kayıtla yapılır.
- Tüm varlıklarda Id, TenantId, CreatedAt, UpdatedAt, CreatedBy, IsDeleted ve RowVersion bulunur. TenantId doğrulanmış kimlikten alınır; okuma filtresi yanında yazma ve ilişkiler de korunur.
- Tek depo, tek para birimi, temel stok birimi. Miktar ve birim fiyat decimal(18,4), parasal toplam decimal(18,2). Vergi ve fiyat fatura satırında saklanır.
- İş günü Türkiye saatidir: `BusinessCalendar.cs`, `business_day.py` ve `business-day.ts` birlikte değişir.
- İkmal önerisi salt okunurdur; stok sürümü değişirse 409 döner. Tahmin hatası sessizce sıfır talebe çevrilmez.
- Tahmin zaman sıralı doğrulanır ve haftalık referansla kıyaslanır. Stok bitiş günü son 30 günün ortalama satışıdır (`StockOutlook.cs`), model tahmini değildir.

## Sözleşme, arayüz ve belgeler

- API değişince OpenAPI ve üretilen TypeScript tipleri birlikte güncellenir; `generate_openapi.py --check` ve `generate_api_client.py --check` geçmelidir.
- Arayüzde `.agents/skills/erp-ai-design/SKILL.md` kuralları uygulanır. Özet kartları lirayı yuvarlar; ekstre ve belgeler kuruşlu gösterilir.
- Sınıf ve kural başlarında tek cümlelik Türkçe açıklama kullanılır; gereksiz yorum eklenmez.
- Teslim PDF'leri `build_documents.py` ile üretilir ve sayıları son koşudan okur; elle değiştirilmez. Teknik raporun metni `Bitirme_Projesi_Teknik_Raporu.md` içindedir, PDF'ini `build_report.py` koda karşı denetleyerek üretir.

## Doğrulama

- Her faz sonunda `01_DOKUMANTASYON/run_general_checks.ps1` zorunludur. Yeni kontroller bu koşuya eklenir, başarısızlık giderilmeden faz tamamlanmış sayılmaz. Tarih, kapsam, sonuç ve sınırlar raporlanır; eski sonuç yeni koşu gibi sunulmaz.
- Testler benzersiz adlı geçici LocalDB veritabanları kullanır ve kendi oluşturduklarını temizler. Genel koşu demo firmasında iptal edilmiş kontrol belgeleri bırakır; başlangıçtaki servis durumunu geri yükler.
- `development.ps1 refresh_demo` yedek alıp bütün demo kayıtlarını siler ve düne kadar yeniden kurar; sunumdan önceki son adımdır.

Güncel sonuç `01_DOKUMANTASYON/Duzeltme_Raporu.md` dosyasındadır. Tarihli ayrıntılı günlük yalnızca geliştirme bilgisayarında, `.local/CALISMA_GUNLUGU.md` içinde tutulur.
