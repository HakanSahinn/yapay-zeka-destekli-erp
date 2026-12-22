# Sipariş ve mal kabul arayüzleri — 22 Aralık 2026

Satın alma siparişleri ve mal kabuller mevcut ERP tasarımına taşındı. Menüden iki listeye, dashboard üzerinden sipariş detayına ve stok ekstresinden kaynak mal kabul belgesine gidilebilir.

- Sipariş listesinde belge numarası araması, sunucu sayfalaması ve sıralama var. Sipariş ayrıntısında ürün bazında sipariş edilen, alınan ve kalan miktar gösterilir.
- Admin ve Operator sipariş taslağı açabilir, siparişi onaylayabilir, kısmi mal kabul yapabilir, ilgili belgeyi iptal edebilir ve bir mal kabulden alış faturası taslağı oluşturabilir. Viewer liste ve detayları görüntüleyebilir.
- Mal kabul listesi siparişe göre filtrelenebilir. Mal kabul detayında kaynak sipariş bağlantısı vardır. Bağlı alış faturası taslağı mevcut fatura ekranında açılır.
- Yazma işlemleri tipli ERP istemcisini kullanır. İptal ve onay belge ayrıntısındaki RowVersion ile gönderilir. Çakışma mesajı gösterilir ve belge yeniden yüklenebilir. Aynı form açıkken aynı içerikle yeniden gönderimde idempotency anahtarı korunur.
- API sözleşmesi, veritabanı şeması ve proje bağımlılıkları bu fazda değişmedi.

## Faz doğrulaması

- TypeScript ve Vite üretim derlemesi başarılı.
- Frontend paketi 126 geçti, 1 atlandı. Yedi yeni satın alma testi; liste ve sayfalama, Viewer ve bağlı mal kabuller, taslak oluşturma, RowVersion ile onay, kısmi kabul isteğinin yeniden gönderimi, iptal çakışması ve fatura taslağına geçişi doğruladı.
- Yeni senaryolar API yanıtları taklit edilerek çalıştırıldı. Canlı OIDC ve veritabanı ile ekran akışları ve responsive tarayıcı kontrolleri doğrulama listesinde duruyor. Kimlik bilgisi isteyen mevcut canlı istemci testi normal frontend koşusunda atlandı.
- Proje geneli test betiği, kullanıcının fazları bitirdikten sonra test başlatma sırasına göre beklemede. Önceki 483 genel kontrol bu sürümün yeni sonucu olarak raporlanmaz.

Sıradaki frontend fazı mevcut fatura ve MRP ekranlarının yeni tasarıma taşınmasıdır.
