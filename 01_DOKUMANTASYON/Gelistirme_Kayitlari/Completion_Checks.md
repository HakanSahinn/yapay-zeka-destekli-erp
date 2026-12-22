# ERP açık işleri — faz ve genel test raporu

Kart ve satın alma fazı

- Yalnızca geçmişi olmayan ve stok veya bakiyesi sıfır olan kartlar arşivlenebilir. Arşivden geri alma ve kart durumu filtresi var. Aktif işlemlerde kart seçimini ve geçmiş kayıtları koruyan SQL kontrolleri eklendi.
- Sipariş tarih, numara ve satırları taslakta değiştirilebilir. Cari ve ilk oluşturma anahtarı korunur. Onaylı siparişe değişiklik reddedilir.
- Dashboard ciro, aktif sipariş, geciken sipariş ve kritik stok değerlerini sunucudan hesaplar. Arama ve durum filtresi tam veri kümesi üzerinde çalışır. CSV açık sayfayı dışa aktarır.

Finans ve ekran fazı

- Tahsilat/ödeme, onay ve ters kayıt, açık fatura, vade, ödeme eşleme ve geri alma, dönem ve denetim ekranları tipli API istemcisine bağlandı.
- Dönem kapanışı Admin rolüyle tarih, gerekçe ve onay ister. Kalıcı demo dönemine kapanış uygulanmadı.
- Fatura ve MRP ekranları güncellendi. Cari ve stok ekstreleri kaynak finans veya mal kabul belgesine bağlanır.

Analiz fazı

- MRP ekranında planlanan satın alma miktarı ile ikmal önerisi, kullanıcı birim maliyetiyle karşılaştırılır. Gerçekleşmiş tasarruf verisi bu kapsamda ölçülmedi.
- İsteğe bağlı yerel Ollama taşıyıcısı, soru ve yetkili tenant için dört toplu değer üzerinden yanıt alır. İşlem çalıştırma yetkisi yok. Test sağlayıcısı ile sözleşme doğrulandı. Bilgisayarda model kurulumu tespit edilmedi ve canlı sağlayıcı açık değil.

Genel test

- Başlangıç 2026-12-22T19:32:34.2063644+03:00 ve bitiş 2026-12-22T19:35:46.3026133+03:00.
- Toplam 508 başarılı. Backend 286, frontend 135, Python birim 28, Python SQL/API 14, MRP 45.
- Canlı OIDC, tipli API ve SQL/Python, mal kabulden alış faturası, yeniden başlatma ve servis durumu geri yükleme geçti.
- İlk genel koşuda mal kabulden fatura üretiminin zaten açık SQL transaction içinde çalıştığı görüldü. Fatura hizmeti mevcut transactionı kullanacak şekilde düzeltildi ve tam koşu yeniden geçti.
- Şema değişikliği veya yeni uygulama paketi yok. Manuel sunum provası kullanıcı talimatıyla beklemede.

Kanıt: PROJE_KLASORU\.local\logs\general-checks-20261222-193234.log
