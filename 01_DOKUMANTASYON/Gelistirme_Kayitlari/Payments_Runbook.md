# Tahsilat/ödeme kullanım rehberi

Faz 11 ana projede ve ERP_Development üzerinde devrededir. Kullanıcı hedef onayından sonra doğrulanmış yedek alındı ve migration uygulandı. Yeni ortam/hedef DB üzerinde uygulama ayrıca hedef onayı gerektirir.

## API

| Yol | İşlem |
|---|---|
| GET /api/cash-transactions | Sayfalama, search, sort=number/date/amount/status, desc, accountId, type, status, [from,to) |
| POST /api/cash-transactions | Taslak; number/idempotencyKey/accountId/type/transactionDate/amount/description |
| GET /api/cash-transactions/{id} | Tenant'a ait belge |
| PUT /api/cash-transactions/{id} | `{value: CashTransactionWrite, rowVersion: base64}`; yalnızca taslak |
| POST /api/cash-transactions/{id}/post | `{rowVersion: base64}`; onay |
| POST /api/cash-transactions/{id}/cancel | `{rowVersion: base64}`; taslak iptali veya onaylı ters kayıt |
| GET /api/v2/accounts/{id}/statement | Bütün fatura ve cash hareketleri; sayfalama, [from,to) |

Okuma Admin/Operator/Viewer; yazma Admin/Operator. Tenant istemciden alınmaz. Tutar pozitif ve en çok iki ondalık; Type=1 Collection bakiyeyi azaltır, Type=2 Payment artırır. Status=1 Draft/2 Posted/3 Cancelled. Tarih ISO 8601 ve açık offset/Z; hareketin ekstre tarihi onay anıdır, transactionDate belge tarihidir. Tutarlar decimal(18,2), JSON number; frontend hassasiyeti korumalıdır.

Aynı idempotencyKey ve aynı içerik mevcut belgeyi döndürür; farklı içerik 409. Düzenlemede key korunur. Aynı hedef duruma tekrar onay/iptal hareket çoğaltmaz; diğer geçişlerde güncel RowVersion gerekir. 409 sonrası GET ile durum kontrolü yapın. V2 sourceType `Invoice`/`CashTransaction`, sourceId/sourceNumber gerçek belgeyi belirtir; invoiceId/cashTransactionId'den tam biri doludur. Ters hareket reversalOfId içerir.

V1 `/api/accounts/{id}/statement`, herhangi bir cash hareketi bulunan hesapta açıklayıcı 409 verir; iptal sonrası da tarihçe korunur ve v2 kullanılmalıdır. Kart bakiyesi/overview bütün hareketleri kapsar. Frontend kaynakları değiştirilmedi; yeni ekranları ve v2 bağlantısını frontend geliştiricisi eklemelidir.

## Genel test

Ana proje kökünden normal genel test:

```powershell
01_DOKUMANTASYON/run_general_checks.ps1
```

Bu koşu üç rol ile fatura, tahsilat ve ödeme onay/iptalini, v2 ekstreyi ve yedi tablonun restart kalıcılığını sınar. Net etkisi sıfır olan bir iptal fatura ve iki iptal cash belgesi bırakır. [Nihai rapor](Phase11_Checks.md).

Yalnızca ayrı aday kopyada, kalıcı hedefe geçmeden önce kullanılan izolasyon modu:

```powershell
01_DOKUMANTASYON/run_general_checks.ps1 -CandidateStableRoot PROJE_KLASORU
```

Bu mod 292 regresyon ve ayrı geçici DB/HTTPS API/Python süreçlerinde gerçek Keycloak PKCE ile 18 ek kontrol çalıştırır. Stabil Keycloak/API/AI açık olmalıdır; stabil servisler yeniden başlatılmaz, kalıcı DB'ye migration yapılmaz. Aday API/AI yeniden başlatılır; yedi tablonun sayımı ve ledger mutabakatı karşılaştırılır. Oluşturulan DB temizlenir ve yokluğu doğrulanır. Bağımlılıklar mevcut onaylı .venv/node_modules üzerinden yerel bağlantılarla paylaşılmıştır; yeni paket kurulmadı. Taşınan kopyada bağımlılıkları standart kurulum rehberine göre hazırlayın.

## Yayına alma kararı

Migration `20261122101926_AddCashTransactions`. [SQL teslim betiği](../../02_VERITABANI/Database_Design_and_Scripts.sql) idempotenttir; eski kayıtları korur. Down, cash belgesi/hareketi varsa mali tarihçe kaybını engellemek için açıkça durur. Bu durumda ileri düzeltme veya kontrollü tam yedek geri dönüşü gerekir.

Kalıcı hedef onayından sonra: demo servislerini durdur, hedefi doğrula, SQL yedeği alıp doğrula, incelenen aday dosyalarını ana kaynağa taşı, build ve yalnızca onaylı ERP_Development migration, genel test ve kaynak paketi yenileme. Hedef onayından önce initialize/database update çalıştırılmamalıdır. Banka hesabı, gerçek ödeme kuruluşu, fatura kapama dağıtımı veya frontend eklenmez.
