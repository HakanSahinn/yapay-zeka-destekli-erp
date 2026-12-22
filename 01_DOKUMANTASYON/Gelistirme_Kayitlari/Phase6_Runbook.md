# Faz 6 — Arayüz için ERP API sorguları ve taslak düzenleme

Kullanıcının “Tamam devam et” talimatıyla Faz 6 başlatıldı. Yeni paket, migration, tablo veya üretim ortamı değişikliği yoktur. Web arayüzü sonraki fazdır.

## Liste sözleşmesi

Tüm `/api` uçları mevcut JWT ve tenant politikalarını kullanır. Aşağıdaki GET uçlarına Admin, Operator ve Viewer erişir; kimliksiz erişim 401, geçersiz sorgu 400 olur. Tenant istemciden alınmaz.

| Uç | Filtre / arama | `sort` değerleri | Varsayılan |
|---|---|---|---|
| `GET /api/products` | `search` kod/ad içinde; `criticalOnly=true/false` | `code`, `name`, `stock`, `criticalStock` | `code` artan |
| `GET /api/accounts` | `search` kod/ad içinde | `code`, `name`, `balance` | `code` artan |
| `GET /api/invoices` | `search` fatura no/cari adı içinde; `accountId`, `type`, `status`, `from`, `to` | `number`, `date`, `total`, `status` | `date` artan |

Ortak parametreler: `page=1`, `pageSize=25` (1–100), `desc=false`. Arama en fazla 200 karakterdir; boş arama filtre uygulamaz. Arama literal alt dizedir (`%` joker değildir); harf/aksan eşleşmesi mevcut SQL collation'a bağlıdır. Sıralama alanları izinli listeyle sınırlıdır; eşitliklerde Id artan sıralanır. Başlangıç satırı Int32 kapasitesini aşamaz. Son sayfanın ötesi boş Items döndürür.

Yanıt: `{items, page, pageSize, totalCount}`. Ürün/cari satırları mevcut View DTO'larıdır. Fatura listesi satırları Id, Number, AccountId, AccountName, Type, Status, InvoiceDate, GrandTotal ve RowVersion içerir; detay için mevcut GET kullanılır. Type: Sale=1/Purchase=2; Status: Draft=1/Posted=2/Cancelled=3. Tanımsız enum ve boş GUID filtreleri reddedilir.

`from` dahil, `to` hariçtir. ISO 8601 offset tarih kullanın; UTC için `Z` önerilir. URL içinde `+` offset işareti `%2B` olarak kodlanmalıdır. Fatura tarihi filtresi InvoiceDate'e uygulanır. Başlangıç, bitişten küçük olmalıdır. Örnek:

```text
GET /api/products?page=1&pageSize=25&search=DEMO&sort=stock&desc=true
GET /api/invoices?type=1&status=2&from=2026-01-01T00:00:00Z&to=2027-01-01T00:00:00Z&sort=date&desc=true
```

Liste count ve sayfa sorguları READ COMMITTED altında ayrı okumalardır; eşzamanlı yazmalarda totalCount/sayfa kayabilir. Id ile sıralama sabit veri üzerinde deterministiktir; sayfalar arasında kalıcı snapshot veya cursor garantisi vermez. UI güncelleme sonrası listeyi yeniden yüklemelidir.

## Stok ve cari ekstreleri

`GET /api/products/{id}/movements` ve `GET /api/accounts/{id}/statement`: `page`, `pageSize`, `from`, `to` kabul eder. Tarih, hareketin OccurredAt alanıdır; fatura tarihi değildir. Başka tenant'a ait veya bulunmayan kart 404'tür.

Yanıt: EntityId, From, To, Opening, Change, Closing ve Movements sayfası. Opening, from öncesi hareket toplamıdır (from yoksa 0); Change tüm dönem toplamıdır; Closing=Opening+Change. Toplamlar yalnızca gösterilen sayfaya ait değildir. Hareket satırında Id, InvoiceId, InvoiceNumber, OccurredAt, Delta ve ReversalOfId vardır. Hareketler OccurredAt/Id artan sıralanır. İptalin asıl ve ters hareketi birlikte görünür; iptal edilmiş fatura hareketleri gizlenmez. Satır bazlı yürüyen bakiye verilmez.

Stokta artı giriş/eksi çıkış; caride artı borç/eksi alacak işaretidir. Her ekstre yanıtı kısa SERIALIZABLE read transaction içinde hesaplanır; toplam/sayfa aynı işlem aralığında tutarlıdır. Bu kilitler yoğun yazma altında bekleme/deadlock oluşturabilir; mevcut 409 hata politikası geçerlidir. Yük testi yapılmamıştır.

## Özet

`GET /api/overview`: tenant'ın tüm zamanlardaki ürün/cari sayıları, CurrentStock <= CriticalStock ürün sayısı, taslak/onaylı/iptal fatura sayıları, yalnızca halen Posted faturaların vergi dahil satış/satın alma toplamları, pozitif cari bakiyelerin toplamı Receivables ve negatiflerin mutlak toplamı Payables. Sıfır kayıtlar 0 döner. İptal edilmiş faturalar ciroya katılmaz. Dönem filtresi yoktur; bu değerler dönemsel nakit akışı/kâr veya resmi muhasebe raporu değildir. Yanıt SERIALIZABLE read transaction kullanır.

## Taslak düzenleme

`PUT /api/invoices/{id}` yalnızca Admin/Operator içindir. Gövde `{value, rowVersion}`; Value mevcut InvoiceWrite alanlarını içerir: number, idempotencyKey, accountId, type, invoiceDate, items. Her items satırı productId, quantity, unitPrice, taxRate taşır. Güncel GET detay yanıtına IdempotencyKey eklendi; oluşturmadan gelen anahtar aynen korunur. RowVersion JSON base64 string'dir.

Yalnızca Draft düzenlenir; Posted/Cancelled 409, eksik fatura 404, tenant dışı ilişkiler 404, geçersiz DTO/version biçimi 400, eski version/numara çakışması 409 olur. Sonuç yeni InvoiceView/RowVersion'dır. Eski onay/iptal isteği yeni version'ı kullanmalıdır. IdempotencyKey değiştirilemez; düzenleme sonrası eski CREATE gövdesini aynı anahtarla tekrarlamak içerik farklıysa 409 üretir. Güncel içerikle CREATE tekrarı aynı faturayı bulur.

Başlık/satır toplamları sunucuda yeniden hesaplanır. Güncel başlık version'ı kontrol edilir, eski taslak satırları transaction içinde fiziksel değiştirilir ve yeni satırlar eklenir. Satır Id'leri yeniden oluşur. Kalıcı taslak değişiklik geçmişi tutulmaz. Her iki SaveChanges tek transaction içindedir; ikinci adım hata verirse başlık, version ve eski satırlar geri gelir. Eşit toplamlı düzenleme dahi başlığın version'ını değiştirir. Stok/cari/hareket yazılmaz. DataAccess doğrudan satır güncellemesini ve genel satır silmesini engellemeye devam eder; silme istisnası yalnızca transaction içindeki izlenen taslak satır değişimine özgüdür.

## Doğrulama ve sonraki mimari adım

`01_DOKUMANTASYON/run_general_checks.ps1`: 95 önceki + 67 Faz 6 = 162 otomatik kontrol; ayrıca gerçek Keycloak PKCE, üç rolün listeleri/ekstreleri/özeti, Viewer taslak yasağı, Operator düzenleme, eski version reddi, onay/iptal, MRP ve yeniden başlatma kalıcılığı. Geçici DB temizlenir, başlangıç servis durumu korunur. Canlı test bir iptal edilmiş demo faturası bırakır.

Kaynaklar: ERP.Business/QueryService.cs, InvoiceEditing.cs, ERP.DataAccess/ErpDbContext.cs, ERP.WebAPI/Program.cs ve ERP.IntegrationChecks/Phase6Checks.cs. Sonuçlar Phase6_Checks.md içindedir.

Faz 7 için öneri: bu DTO'ları tüketen web arayüzü; auth code + PKCE giriş, ürün/cari/fatura ekranları, ekstre ve MRP. Frontend çatısı ve bağımlılıklar sonraki fazın onayıyla seçilmelidir. Üretim yükü ölçüldüğünde cursor pagination, uygun ek indeksler ve snapshot isolation ayrıca değerlendirilebilir; bu fazda DB şeması değişmedi.
