# Faz 10 API sözleşmesi ve genel test

22 Kasım 2026 tarihinde API sözleşmesi ve frontend entegrasyon rehberi tamamlandı. Yeni paket veya şema eklenmedi; frontend kaynakları değiştirilmedi.

## Teslimler

- [OpenAPI 3.0.3 sözleşmesi](../OpenApi.v1.json): 20 işlem, 29 şema; DTO, sayfalama, filtre, rol, RowVersion, hata ve MRP sözleşmeleri.
- [Frontend entegrasyon rehberi](../Frontend_Integration_Guide.md) ve [HTTP örnekleri](../Api_Examples.http).
- `ApiDocs__Enabled=true` ile `/openapi/v1.json`; varsayılan kapalı. JSON assembly kaynağıdır, publish sırasında dış dosyaya ihtiyaç duymaz. Yerel geliştirme başlatıcısı belgeyi etkinleştirir.
- 20 yeni kontrol gerçek endpoint metadatası, yetki, DTO ve HTTP yanıtlarını sözleşmeyle karşılaştırır. Sözleşme elle sürdürülen üreticiyle hazırlanır; tam kapsamlı üçüncü taraf OpenAPI doğrulayıcısı kullanıldığı iddia edilmez.

## Doğrulama

Genel koşu: **2026-11-22T13:16:00+03:00 – 2026-11-22T13:18:23+03:00**. **231 kontrol başarılı**: önceki 211 + 20 API sözleşmesi kontrolü. .NET build 0 hata/0 uyarı, React build/test, Python unit/SQL/API, MRP, migration drift, SQL betiğinin iki kez uygulanması ve sentetik rolling değerlendirme başarılı.

Gerçek üç rol CLI/web PKCE, yetki, liste/ekstre/overview, fatura düzenleme/onay/iptal, MRP, servis restart ve veri kalıcılığı geçti. İlk `running` servis durumu geri yüklendi. Test bir iptal edilmiş kontrol faturası bırakır; net stok etkisi sıfırdır. DBCC ve geçici DB yokluğu kontrolleri genel koşucu içinde geçti.

Temizlenen veritabanları: `ERP_Phase2_Test_2985e5304b704430b639e9c61133ad73`, `ERP_Phase3_Test_7d873629277e40e48f5b6a15c4dbdff1`. Genel kanıt `.local/logs/general-checks-20261122-131600.log`; çıktı `.local/logs/phase10-general-output.log`, makine özeti `.local/general-checks-last.json`.

İlk genel denemede 231 regresyon geçti fakat canlı kontrol, ürün sayısını yalnızca seed manifestine eşitlediği için önceki QA ürünü yüzünden durdu. Kontrol ürün liste toplamını overview ile karşılaştıracak ve seed ürün sayısının altına düşülmediğini doğrulayacak şekilde düzeltildi; yukarıdaki tam koşu düzeltmeden sonra yapıldı.

Ek publish kontrolünde ayrı çıktı dizinindeki uygulama geçici loopback portta açıldı; harici OpenAPI JSON olmadan 20 işlemli belge HTTP üzerinden alındı. SQL kullanılmadı; test süreci kapatıldı. Kanıt `.local/logs/phase10-publish.log`.

## Sonraki adım

[Tahsilat/ödeme tasarımı](Payments_Design_Proposal.md) kullanıcı tarafından onaylandı. Yetki kod/migration üretimi ve ayrı geçici test DB doğrulamasıdır; kalıcı ERP_Development migration uygulaması kapsam dışıdır. Çalışan demoyu korumak için bu geliştirme ayrı aday kopyada hazırlanır. Gerçek veri, yük testi veya yeni arayüz bu fazda yapılmış sayılmaz.
