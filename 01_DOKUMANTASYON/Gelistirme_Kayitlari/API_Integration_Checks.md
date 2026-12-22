# API entegrasyonları — güncel kabul raporu

**Ana proje: `PROJE_KLASORU`. Mevcut ekranların API bağlantıları ve tüm48 operasyon için tipli istemci tamamlandı.** Genel koşu 2026-11-22T20:20:08.4524713+03:00 – 2026-11-22T20:23:17.5339452+03:00: **455 regresyon ve ayrıca1 gerçek TypeScript istemci iş akışı testi başarılı**. Üç servis açık; SQL/AI readiness ready.

## Uygulanan değişiklikler

- OpenAPI'den deterministik63 şema, request/path/query/response tipleri üretildi. `services.ts` içindeki `erp` tüm48 operasyonu içerir. `generate_api_client.py --check` genel ve CI regresyonunda sözleşme kaymasını durdurur. Backend route/DTO sözleşme testleri korunur.
- Mevcut session/genel bakış/ürün/cari/fatura okuma ve yazmaları tipli istemciye bağlandı. Cari/stok ekstreleri v2 kaynak belge şekline geçirildi; tahsilat/ödeme ve mal kabul görünür. Fatura kaynağı bağlantısı detay penceresini açar.
- MRP varsayılanı açık siparişlerden kalan miktardır. Manuel teyitli giriş ayrı seçilebilir. Mal kabul bağlantılı fatura satır düzenlemesi gösterilmez; onayın stok girişini tekrarlamadığı açıklanır.
- Bearer/cookie ayrımı, Headers desteği, aynı origin/redirect sınırı, AbortSignal ve70 saniye zaman sınırı, yapılandırılmış ApiError(traceId/retryAfter), boş/bozuk yanıt ve ağ hatası yönetimi tamamlandı. Yazmalar otomatik tekrar edilmez; idempotencyKey ve RowVersion korunur.401 uygulamaya tek taşıma katmanından bildirilir.
- İstemci üretiminin yakaladığı mevcut sözleşme hatası düzeltildi: sıralama desteklemeyen allocation listesinde boş enum yerine nullable/yalnızca null sort tanımı kullanılır. Sunucu iş davranışı değişmedi. Yeni paket ve DB migration yok. Yeni kaynaklarda yorum eklenmedi.

## Test kanıtları

455 = backend277 + frontend91 + Python birim28 + Python SQL/API14 + MRP45. Frontend91: önceki24 +48 operasyonun request/metot/path/query/body/auth eşleşmesi +15 taşıma/istemci kontrolü +4 güncel ekran entegrasyonu. TypeScript/Vite ve .NET build başarılı; backend0 hata/0 uyarı; EF drift yok; teslim SQL'i iki kez uygulandı; sentetik rolling değerlendirme geçti.

Normal frontend koşusunda canlı kimlik bilgisi olmayan1 test bilinçli atlanır. Genel koşucu bunu ayrıca gerçek OIDC token'ları ve izole GUID LocalDB/API/AI üzerinden çalıştırdı: 2026-11-22T17:22:02.897983+00:00 – 2026-11-22T17:22:36.782022+00:00. Aynı TypeScript istemcisiyle üç rol/403, health/session, sipariş idempotency/onay, kısmi kabul, açık sipariş MRP, bağlı fatura ve stok tekrarının olmaması, stale-version409, vade/açık tutar, tahsilat/ödeme düzenleme/onay, eşleme/ters eşleme, v2 kaynakları, aktör/gerekçe audit, iptallerle başlangıç stok/bakiyeye dönüş ve kapalı dönem409 doğrulandı. Kart oluşturma/güncelleme de gerçek HTTP üzerinden geçti. Bu1 geniş iş akışı testidir; içindeki her assertion ayrı test gibi sayılmadı.

Gerçek HTTPS sertifika/hostname doğrulaması kapatılmadı; yerel sertifika yalnızca Node test sürecine eklendi. Token/parola kaynak veya rapora yazılmadı. Kalıcı demo15 tablo satır/hashleri ve servis PID'leri canlı istemci kontrolü boyunca değişmedi. Sonrasında standart genel yeniden başlatma kalıcılığı geçti. Genel demo kontrolünün iptal belgeleri ve audit satırları beklenen, net finansal etkisi0 olan kayıtlardır.

Son DBCC CHECKDB/CHECKCONSTRAINTS ve bütün tenant stok/cari ledger mutabakatı temiz. Geçici DB0. Kalıcı migration sayısı4 ve değişmedi; demo üzerinde dönem kapatılmadı/mal kabul test geçmişi oluşturulmadı. Orijinal PDF korundu. Kaynak değişimlerinin önceki kopyaları `.local/backups/api-integration-source-*` altında; son kurulum kaydı `.local/logs/api-integration-install.json`. Ham test logları, JSON frontend/genel/canlı kanıtları `.local` içinde.

## Kullanım ve kalan ekran işi

Ortam açık: **https://localhost:7043**. [API istemci rehberi](../API_Integration_Guide.md) ve [OpenAPI](../OpenApi.v1.json) güncel. Kaynak ZIP/hash manifesti `.local/deliveries/latest.json` ile bulunur; sırlar ve bağımlılıklar paketlenmez.

Yeni sipariş/mal kabul, cash/eşleme, vade/açık fatura, audit ve Admin dönem ekranlarının görsel tasarımı/oluşturulması kullanıcıya bırakıldı;48 metot hazır olması48 ekranın yapıldığı anlamına gelmez. Bu doğrulama jsdom + gerçek HTTP'dir; gerçek tarayıcı tıklama turu değildir. Gerçek müşteri verisiyle model doğrulaması, üretim hosting ve uzak CI çalışması yapılmış sayılmaz. Önceki388 kontrol raporu backend geçişinin tarihsel kanıtıdır; bu fazın güncel sonucu455+1'dir.

Makine okunur kanıt: [API_Integration_Evidence.json](API_Integration_Evidence.json).
