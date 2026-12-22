# Cari tahsilat ve ödeme tasarım önerisi

Bu belge sonraki adımın gözden geçirilebilir şema ve işlem tasarımıdır; henüz migration üretilmedi veya mevcut veritabanına uygulanmadı. Amaç, frontend eklemeden cari bakiyeyi fatura dışındaki tahsilat/ödeme hareketleriyle de doğru takip etmektir. Gerçek banka/kasa transferi, ödeme kuruluşu veya e-fatura entegrasyonu yapılmaz.

## Önerilen veri değişikliği

| Tablo | Değişiklik |
|---|---|
| CashTransaction (yeni) | Ortak BaseEntity alanları; Number nvarchar(50), IdempotencyKey nvarchar(100), AccountId, Type (Collection=1 / Payment=2), Status (Draft/Posted/Cancelled), TransactionDate datetimeoffset, Amount decimal(18,2), Description nvarchar(500). Tenant+number/key unique; tutar >0. |
| AccountMovement (mevcut) | InvoiceId nullable olur; nullable CashTransactionId eklenir. Tam olarak bir kaynak zorunlu: InvoiceId XOR CashTransactionId CHECK constraint. Her iki kaynağa TenantId içeren FK; aynı tenant/account/kaynak tutarlılığı write guard'da korunur. |

AccountMovement mevcut satırları, Id'leri, tutarları ve audit/RowVersion alanlarıyla korunur; yeniden oluşturulmaz veya silinmez. İlk migration yalnızca yeni tablo ve genişletilmiş kaynak ilişkisini ekler. Mevcut Invoice kaynağı için filtreli unique indeksler, cash transaction için ayrı source/reversal tekillikleri kullanılır. Hangi migration'ın hangi DB'ye uygulanacağı ayrıca belirtilir.

Kasa/banka hesabı bu aşamada eklenmez; bu, nakit defteri veya banka mutabakatı değil cari tahsilat/ödeme belgesidir. Tek para birimi kapsamı korunur. Kısmi tahsilat faturaya dağıtılmaz; alacak yaşlandırma veya hangi faturanın kapandığı iddia edilmez.

## İş kuralları

- Taslak bakiye etkilemez. Tutarın 2 basamağa uygunluğu doğrulanır; belirsiz yuvarlama yapılmaz.
- Collection (işletmeye tahsilat) cari bakiyeyi **azaltır**: −Amount. Payment (işletmenin ödemesi) bakiyeyi **artırır**: +Amount. Cari fazla ödeme/alacak bakiyesine izin verilir; bunu hata olarak kabul etmeyiz.
- Onayda bir asıl AccountMovement, cari özet delta ve belge durum değişikliği tek transaction'da gerçekleşir. Stok hareketi oluşmaz.
- İptal, onaylı belgede birebir ters hareket oluşturur; taslak iptalinde hareket yoktur. Çift onay/iptal yeni hareket yaratamaz. Onaylı mali alanlar ve hareketler değiştirilemez/silinemez.
- Oluşturma tenant'a özel idempotencyKey ile; aynı key+payload aynı belge, farklı payload 409. Düzenleme taslakta ve RowVersion ile; onay/iptalde de son RowVersion gerekir.
- Eşzamanlı fatura ve ödeme aynı cariyi değiştirdiğinde RowVersion çakışması bütün işlemi geri alır. İşlem sonunda cari özeti bütün fatura+tahsilat/ödeme hareketlerinin toplamıdır.
- Read: Admin/Operator/Viewer. Write: Admin/Operator. Tenant ve ilişki izolasyonu mevcut kurallarla korunur.

## API ve mevcut sözleşme sınırı

CRUD yerine mevcut fatura modeliyle uyumlu belge yaşam döngüsü: `/api/cash-transactions` GET/POST, `/{id}` GET/PUT, `/{id}/post` POST, `/{id}/cancel` POST. Kaydetme zarfı ve RowVersion/idempotency davranışı fatura ile aynı yaklaşımı kullanır.

Mevcut v1 ekstre `invoiceId` ve `invoiceNumber` alanlarını zorunlu kabul ediyor. Tahsilatı sahte fatura gibi göstermeyeceğiz. Öneri: `/api/v2/accounts/{id}/statement` tam cari ekstresi; hareketlerde sourceType, sourceId, sourceNumber ve nullable invoiceId/cashTransactionId bulunur. Toplamlar bütün kaynakları kapsar. Mevcut stok ekstresi değişmez.

V1 cari ekstresi, tahsilat/ödeme hareketi bulunmayan hesaplarda aynen çalışır. Böyle hareketi olan hesapta sessizce eksik toplam döndürmek yerine açık 409 ve v2 kullanım açıklaması verir. Mevcut frontend değiştirilmediği için bu hesapta eski ekstre ekranı hata gösterecektir; frontend'i geliştirirken v2'ye geçirilmelidir. Bu bilinçli uyumluluk sınırı kullanıcı tarafından kabul edilmeden uygulamaya geçilmez. Kart bakiyesi ve overview bütün hareketleri yansıtır.

## Kabul testleri

Yeni ve migration öncesi fatura verisiyle migration uyumluluğu; collection/payment işaretleri; taslak etkisizliği; post/cancel idempotency; yanlış tenant/account/source; XOR ve FK/unique SQL kısıtları; immutable posted/ledger; eski sürüm ve fatura ile eşzamanlı cari güncellemesinde rollback; v2 dönem/sayfalama/devir; v1 açıklayıcı ret; stok değişmediği; tüm cari özetlerinin ledger ile mutabakatı. Önce ayrı geçici LocalDB, sonra zorunlu genel regresyon.

## Uygulama için gereken karar

AGENTS.md, “Köklü şema değişikliği ... öncesinde gerekçe ve onay gerekli” ve “Migration üretmek DB'ye uygulama izni değildir” kurallarını koyar. Bu adım yeni tablo, finansal hareket kaynağı ve eski ekstre için uyumluluk kararı içerir. Tasarımın uygulanması için açık onay gerekir. Önerilen ilk yetki yalnızca kaynak/migration üretimi ve ayrı geçici test DB'sinde doğrulamadır; kalıcı ERP_Development'a migration bu yetkiye dahil değildir.

Sonraki sırada satın alma siparişi ve mal kabul tasarımı bulunur. Önce cari hareket kaynağı genişlemesi tamamlanır; bu belgede sipariş/üretim reçetesi kapsamı eklenmemiştir.

Faz 11 güncel durum: tasarım onaylandı, migration ERP_Development üzerine uygulandı ve 292 regresyon + gerçek OIDC/cash/fatura/MRP/restart geçti. Ayrıntı [Faz 11 raporu](Phase11_Checks.md). Cari ekstre için v2 kullanılmalıdır. Yukarıdaki tasarım/onay öncesi ifadeler tarihsel öneridir.
