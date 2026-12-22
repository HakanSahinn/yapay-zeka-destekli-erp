# Faz 11 tahsilat/ödeme ve devreye alma raporu

**Tamamlandı ve ana projede etkin.** Kullanıcı, aday raporu ve kalıcı hedef sorusunun ardından “devam et” talimatıyla geçişi onayladı. `20261122101926_AddCashTransactions` migration'ı yalnızca **ERP_Development** üzerine uygulandı. Frontend kaynakları değiştirilmedi; yeni NuGet/npm/Python paketi eklenmedi.

## Kapsam

CashTransactions belgesi: tenant idempotency, taslak/düzenleme/onay/iptal, RowVersion, immutable mali alanlar, aynı transaction içinde AccountMovement ve bakiye. Collection bakiyeyi azaltır, Payment artırır; fazla ödeme/alacak bakiyesi geçerlidir. İptal bir ters kayıt üretir, tekrar hareket çoğaltmaz, stok değişmez.

AccountMovements.InvoiceId nullable ve CashTransactionId nullable; XOR CHECK tam bir kaynak zorunlu kılar. Composite FK tenant ve cariyi kaynağa bağlar. Kaynak başına bir asıl hareket ve bir ters kayıt korunur. Mali cash kaydı varken otomatik Down veri kaybını engellemek için durur.

Altı cash API işlemi ve v2 tam cari ekstresi eklendi; OpenAPI **27 işlem/37 şema**. [İş akışı ve API rehberi](Payments_Runbook.md), [frontend rehberi](../Frontend_Integration_Guide.md), [sözleşme](../OpenApi.v1.json).

**Uyumluluk:** V1 ekstre, cash hareketi bulunan caride açıklayıcı 409 verir; iptal sonrası da tarihçe korunur. Frontend cari ekstreyi `/api/v2/accounts/{id}/statement` üzerinden almalıdır. Genel test demo carisine net etkisi sıfır olan iki iptal cash belgesi bırakmıştır; bu caride artık v2 kullanılmalıdır.

## Yedek ve geçiş

Geçiş başlangıcı: 2026-11-22T14:26:19+03:00. Demo servisleri durduruldu. `COPY_ONLY, CHECKSUM` SQL yedeği alındı; **RESTORE VERIFYONLY WITH CHECKSUM** başarılı. Bu doğrulama ayrı DB'ye tam restore denemesi değildir.

Yedek: `PROJE_KLASORU\.local\backups\phase11-20261122T112619Z\ERP_Development.bak`. SHA-256: `1f7cc5a45516c5023fc9a526a57b9ee6cce6ca90eb571c2b9f328ff0d5c0fe15`. Önceki değişen kaynak dosyaları yedeğin yanındaki `source` dizininde saklanır. Özel yedek ve sırlar kaynak ZIP'e girmez.

Migration sonrası mevcut Products, Accounts, Invoices, InvoiceItems, StockMovements, AccountMovements satırlarının bütün eski kolonları, kimlik/audit/RowVersion dahil, sıralı SHA-256 karşılaştırmasıyla aynen korundu. Yeni CashTransactions tablosu genel testten önce boştu. İlk kontrol betiğinde ODBC datetimeoffset dönüşümü düzeltildi; şema/veri değişmeden önce durmuştu. Başarılı geçiş kanıtı `.local/logs/phase11-deployment.json` ve `phase11-deployment-output.log`.

## Nihai standart genel test

**2026-11-22T14:27:28.5599192+03:00 – 2026-11-22T14:29:51.8083285+03:00**. `01_DOKUMANTASYON/run_general_checks.ps1` ana proje ve kalıcı demo üzerinde başarılı. Başlangıç servis durumu `running` korundu.

| Kontrol grubu | Sonuç |
|---|---|
| Önceki regresyonlar | 231 başarılı |
| Yeni ödeme/migration/SQL/HTTP kontrolleri | 61 başarılı |
| Toplam regresyon | **292 başarılı** |
| .NET build | 0 hata / 0 uyarı |
| React build/24 test, Python/rolling/SQL/API, MRP | Başarılı |
| SQL teslim betiğini iki kez uygulama / model drift | Başarılı |
| Gerçek CLI/web PKCE, üç rol, 401/403 | Başarılı |
| Canlı fatura, tahsilat/ödeme onay ve iptal, v2, MRP | Başarılı |
| Restart sonrası fatura, iki cash belgesi ve yedi tablo | Başarılı |
| Ledger mutabakatı, DBCC ve geçici DB temizliği | Başarılı |

Yeni 61 kontrol: eski veriden migration ve RowVersion korunumu; hassasiyet, idempotency, durum/sürüm kontrolleri; mali immutability; her iki yönde fatura/cash stale-account rollback; v2 dönem/devir/sayfalama/kaynak; v1 ret; stok etkisizliği. SQL testleri, farklı mevcut cari ve tenant kaynaklarında beklenen FK adını, XOR ve duplicate asıl hareketin unique indeksini/hata numarasını doğrular.

Bu koşunun temizlenen DB'leri: `ERP_Phase2_Test_443b4db174de4772b8b04bb4ebcb3792`, `ERP_Phase3_Test_2d8c04448b6f4b1885fdd492f5f419bd`. Önceki aday genel koşusunda ayrıca **18 gerçek OIDC/lifecycle kontrolü**, ayrı geçici DB ve aday API/AI restart ile başarılıydı; aday kanıtları `.local/logs/phase11-candidate-general.json` ve `phase11-candidate-lifecycle.json`. Bu 18 kontrol nihai 292 sayısına yeniden eklenmez.

Nihai kanıt: `PROJE_KLASORU\.local\logs\general-checks-20261122-142728.log`, `.local/logs/phase11-deployed-general-output.log`, `.local/general-checks-last.json`, `.local/last-check.json`. Canlı genel test bir iptal fatura ve iki iptal cash belgesi bırakır; net stok ve cari etkileri sıfırdır. DBCC ve bütün cari/stok ledger mutabakatı doğrulandı.

Gerçek banka/kasa hesabı, ödeme kuruluşu, fatura kapama/yaşlandırma, sipariş/mal kabul, yeni arayüz, gerçek müşteri verisi ve yük testi bu teslimde yoktur. Sıradaki öneri satın alma siparişi/mal kabulün somut şema tasarımıdır; ilgili köklü şema ayrıca onaylanmalıdır.
