# Backend geliştirme tasarımı — 22 Kasım 2026

Kullanıcının “Hepsini yap; projeye zarar verebilecekleri yapma; bana sorma” talimatı, önceki önerilerdeki backend geliştirmelerinin uygulanmasını yetkilendirir. Frontend kapsam dışıdır. Yeni modüller önce ayrı aday kaynakta ve benzersiz geçici LocalDB veritabanlarında doğrulanır. Kalıcı demo geçişi ancak genel kontroller başarılı olduktan sonra COPY_ONLY/CHECKSUM yedeği, ayrı veritabanına gerçek geri yükleme ve mevcut kayıt karşılaştırmasıyla yapılır. Veri silen otomatik geri migration kullanılmaz.

## Faz 12: sipariş, mal kabul ve MRP

Sipariş, benzersiz ürün satırları içeren değiştirilemez bir taslaktır; onay sonrası açık sipariş olur. Hatalı sipariş iptal edilip yeniden oluşturulur. Kısmi mal kabul yalnızca açık siparişin kalan miktarına kadar stok ekler; cari borç doğurmaz. Teslim alınan miktar aktif mal kabullerinden hesaplanır. Tam teslimde kalan sıfırdır; fazladan teslim reddedilir. Aktif mal kabul varsa sipariş iptal edilemez.

Mal kabulden alış faturası ayrı endpoint ile, siparişteki fiyat ve vergiye göre oluşturulur. Bu faturanın onayı yalnızca cari hareket üretir. Bağlı faturanın satırları değiştirilemez; iptal/yeniden oluşturma kullanılır. Mal kabulü iptal etmek için bağlı aktif fatura olmamalı ve stok yeterli olmalıdır. Mevcut bağımsız alış faturalarının stok davranışı korunur; aynı harici belgenin bağımsız fatura olarak ikinci kez girilmesini işletme belge numaralarıyla önlemelidir.

Stok hareketinin kaynağı fatura satırı veya mal kabul satırıdır; SQL XOR ve tenant/ürün bileşik FK ile korunur. Mal kabul geçmişi bulunan üründe eski stok ekstresi 409 ile v2'yi gösterir. Yeni v2 iki kaynağı ve ters kayıtları kapsar. Sipariş tabanlı MRP, tedarik penceresi bitişinden önce beklenen açık miktarı kullanır; gecikmiş siparişleri dahil eder. Manuel MRP endpoint'i korunur. Hesaplama sırasında stok, sipariş veya planlama günü değişirse sonuç reddedilir.

## Faz 13: finansal kontrol ve işlem geçmişi

EF SaveChanges değişiklikleriyle aynı transaction içinde tenant/aktör/zaman/kaynak/alan/eski/yeni değerleri kaydeden append-only denetim tablosu. HTTP iptal gerekçesi ve dağıtık iz kimliği kayda eklenir. Parola/token/konfigürasyon bu tablodan geçmez. Veritabanı yöneticisinin doğrudan SQL işlemleri bu uygulama denetiminin kapsamı dışındadır.

Ödeme eşleme ayrı bir kayıt olup cari hareket oluşturmaz. Yalnızca aynı tenant ve carideki onaylı satış–tahsilat veya alış–ödeme eşleşebilir. Fatura ve ödeme toplamı kadar eşleme yapılır, fazla eşleme reddedilir. Eşleme iptali ters durum kaydıyla izlenir; eşleme bulunan belgenin iptali önce eşlemeyi çözmeyi gerektirir. Vade, fatura tarihi varsayılanıyla ayrı tutulur; açık tutar ve gecikme raporu sayfalıdır.

Tenant bazlı dönem kapanışı yalnızca geçmiş UTC günleri için ve ileri yönde yapılır; Admin rolü gerekir. Mali onay/iptal, mal kabul/iptal ve ödeme eşleme işlemleri ile kapanış aynı tenant transaction kilidini paylaşır. Kapalı iş tarihine kayıt yapılamaz. Kapanış otomatik açılmaz; hata durumunda test ortamında doğrulanmış kontrollü müdahale gerekir.

## Faz 14: işletim, gözlemlenebilirlik ve doğrulama

Canlılık yalnızca süreç durumudur. Readiness SQL ve AI erişimini kısa süre sınırıyla denetler; hata ayrıntıları/sırlar halka açık yanıtta dönmez. Yapılandırılmış loglar yalnızca route şablonu, yöntem, durum, süre ve trace kimliği taşır. OpenTelemetry isteğe bağlı export eder; yerel ortamda harici bir adrese veri gönderimi varsayılan kapalıdır.

Yedekleme araçları yalnızca yerel ERP_Development kaynağını okur, benzersiz dosya üretir; restore tatbikatı benzersiz ERP_Restore_Test_GUID hedefine gider, REPLACE kullanmaz. CHECKDB ve ledger mutabakatı sonrası yalnızca o koşuda yaratılan test DB temizlenir. Otomatik yedekleme işletim sistemi zamanlayıcısında kullanıcının yerel hesabına özgü, sır içermeyen komutla çalışır. Saklama politikası veri/yedek silmez; büyüme işletim raporuna yazılır.

CI kaynak kontrollü bağımlılıklarla build/test/SQL denetimini çalıştırır; demo sırları veya Keycloak parolaları pipeline'a eklenmez. Fiziksel ikinci makine ve gerçek üretim yükü test edilmiş sayılmaz. Performans kontrolü ayrı sentetik veritabanı kullanır, kapasite garantisi vermez.

Gerçek müşteri verisi mevcut değildir. Mevcut CSV kalite/rolling değerlendirme hattına tahmin–gerçekleşen eşleştirmesi ve hata/dağılım izleme eklenir. Araçlar çevrimdışı çalışır; müşteri verisini SQL'e otomatik aktarmak veya sentetik başarıyı gerçek başarı diye sunmak kapsam dışıdır.
