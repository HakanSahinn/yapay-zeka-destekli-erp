# Düzeltme raporu — 27 Aralık 2026

Proje, ön dosyayla (`Bitirme Projesi.pdf`) karşılaştırılarak baştan incelendi; bulunan eksik ve hatalar giderildi. Bu sayfa neyin değiştiğini, neyin çalıştırılarak doğrulandığını ve neyin açık kaldığını yazar.

## 27 Aralık: jüri geri bildirimi

Üç yapay ürünle sınırlı değerlendirme 256 ürüne (96 yapay, 160 gerçek) çıkarıldı, on tahmin yöntemi karşılaştırıldı ve hatanın satın alma önerisine etkisi stok benzetimiyle ölçüldü. Sonuçlar [ilerleme raporundadır](Ilerleme_Raporu.pdf). Sunuma bu deneyleri anlatan iki sayfa eklendi. Uygulamada yalnızca “Tedarik süresi” alanının açıklaması değişti: deney, sipariş aralığı eklenmeden girilen sürenin satış kaybettirdiğini gösterdi. Veritabanı ve tahmin servisi aynı kaldı; genel koşuya 24 deney kontrolü eklendi.

## 23 Aralık düzeltmeleri

- Önceki dönemden devreden faturalar açık dönemin ödemesiyle kapatılabilir. Ödenen faturaların eşleme geçmişi erişilebilir. Kısmi ödemelerde kullanılabilir tutar gösterilir.
- Gönderilmeyen cari kart alanları korunur. Cari türü, e-posta, telefon ve birime göre miktar denetlenir. Eşik değişikliği açık alarma yansır.
- Panelde gecikme ve taslak bağlantıları listeyi süzer. Sipariş toplamları satır bazında kuruşa yuvarlanır. Bir günden az yetecek stok ayrı gösterilir.
- İkmal hesabında gecikmiş tedarikler ayrıca gösterilir ve istenirse hesap dışında bırakılır. Ekstre sırası seçilebilir.
- Geçmiş Türkiye saatleri, gece yarısı kontrolleri ve Türkçe işlem gerekçeleri düzeltildi. Örnek SQL'in iki kez kurulması genel kontrole eklendi.

## Önceki düzeltmeler

| Alan | Önce | Şimdi |
|---|---|---|
| Kritik stok alarmı | Yalnızca listede renk vardı. | Stok eşiğe inince tarihli alarm kaydı kendiliğinden açılır, toparlanınca kapanır; bildirim panelinde görünür. |
| Cari kart | Müşteri/tedarikçi ayrımı ve iletişim bilgisi yoktu. | Tür, vergi/T.C. no, telefon, e-posta ve adres eklendi; türe göre süzülür. |
| Kart silme | Silme ucu yoktu. | Kullanılmamış ürün ve cari silinir, geri alınabilir. Belgede kullanılan kart korunur. |
| Gün sınırı | İş günü UTC'ye göreydi; gece 00–03 arası belgeler önceki güne düşüyordu. | Ekran, sunucu ve tahmin aynı Türkiye gününü kullanır. |
| Oturum | Beş dakika sonra oturum kapanıyordu. | Kullanım sürerken kendiliğinden yenilenir. |
| İkmal önerisi | Adetle sayılan ürüne kesirli miktar öneriliyordu. | Adet tam sayıya, KG ve litre gibi birimler dört ondalığa yuvarlanır. |
| Arama | "istanbul" yazınca "İSTANBUL" bulunmuyordu. | Büyük/küçük harf ve aksan farkı aramayı etkilemez. |
| Ekran | Seçim kutularında yazı okun altında kalıyordu; denetim kaydı İngilizce tür adları gösteriyordu. | Düzeltildi; denetim kaydında işlemi yapan kullanıcı da görünür. |
| Demo verisi | "Demo 1" gibi ürünler ve test kayıtları vardı. | 10 ürün, 5 tedarikçi ve 8 müşterili, iki yıllık yapay bir kırtasiye firması. |
| Belgeler | SRS tek sayfaydı, ER diyagramında 6 tablo vardı, sınıf diyagramının yerinde katman şeması duruyordu. | SRS, ER, sınıf, kullanım ve sıra diyagramları, sunum ve model raporu yeniden üretildi. |
| Veritabanı kurulumu | Betik veritabanını oluşturmuyordu, örnek veri yoktu. | `Create_Database.sql` boş sunucuda tek komutla kurar. |
| Teslim paketi | İstenen PDF'ler ZIP'e girmiyordu. | Biri eksikse paket üretilmez; yerel parola ve anahtarlar pakette aranır. |
| Python ortamı | Başka bir uygulamanın, güncellemeyle silinen klasörüne bağlıydı. | Projenin kendi kopyasını kullanır. |

Kullanılmayan `Planning.tsx` ile iki yardımcı kaldırıldı. C# ve TypeScript dosyaları davranış değişmeden okunur satırlara bölündü; sınıf ve kuralların başına birer cümlelik Türkçe açıklama eklendi.

## Şema ve veri değişikliği

`20261222180128_AddAccountDetailsAndStockAlerts` geçişi beş boş bırakılabilir cari sütunu ile `StockAlerts` tablosunu ekler. Önce geri yüklenmiş bir kopyada denendi, sonra doğrulanmış yedek alınıp `ERP_Development` üzerine uygulandı. Demo kayıtları yedek alındıktan sonra silinip yeniden kuruldu.

## Arayüz tasarımı

Bütün ekranlar Lacivert tasarıma geçirildi: koyu lacivert menü, Public Sans yazı tipi (uygulamanın içinden sunulur), tek tip tablo ve form düzeni. Genel bakışa aylık satış, stok bitiş günü ve bugün yapılacaklar eklendi.

- Stok bitiş günü son 30 günün ortalama satışından hesaplanır; tahmin modelinin sonucu değildir.
- Bunun için API'ye yalnızca okunan alanlar eklendi (sözleşme 1.7.0: 57 operasyon, 79 şema). Veritabanı şeması değişmedi.
- Kontrolde cari ekstresinin kuruşları göstermediği görüldü; düzeltildi ve teste bağlandı.

## Doğrulama

Genel koşu 27.12.2026 tarihinde 22:14–22:17 arasında tamamlandı. Tüm kontroller geçti.

| Kontrol grubu | Sayı |
|---|---|
| Sunucu: iş kuralları, SQL, HTTP, yetki, sözleşme | 426 |
| Arayüz | 190 |
| Python birim | 65 |
| Python SQL ve servis | 17 |
| Uçtan uca tahmin ve ikmal | 45 |
| **Toplam** | **743** |

- Aynı koşuda üç rolle gerçek Keycloak girişi, 401/403, fatura ve tahsilat yaşam döngüsü, canlı ikmal hesabı, tipli istemci akışı ve yeniden başlatma sonrası verinin korunması geçti.
- Geçici veritabanında Edge ile satış onayı, iptali ve hareketlerin geri alınması doğrulandı. Örnek SQL iki kez çalıştırıldı.

### Önceki koşuların gözlemleri

- Gerçek tarayıcıda (Edge) Operator ile satış taslağı → onay → iptal çalıştırıldı: stok 2.844 → 2.842 → 2.844, bakiye 142.440,72 → 142.680,72 → 142.440,72 TL.
- Yeni tasarımın ekranları 1440, 768, 390 ve 360 piksel genişlikte açıldı; yatay taşma ve konsol hatası yok. Viewer'da yazma düğmesi görünmüyor.
- Oturum yenileme gerçek Keycloak'ta izlendi: 3. dakikada yenilendi, 5 dakika 20 saniye sonra ekranlar çalışmaya devam etti.
- Paylaşılacak dosyaların temiz bir kopyasında .NET derlemesi, arayüz derlemesi ve testleri ile Python birim testleri ayrıca çalıştırıldı.
- Düzeltmeler sırasındaki iki genel koşu, uygulamadan değil kontrol betiklerinden durdu. Birincisi, mal kabul görmüş üründe bilerek 409 dönen eski ekstre ucunu çağırıyordu. İkincisi, ekran değişince iptal edilen bir okuma isteğini hata sayıyordu; hata yapay gecikmeyle yeniden üretildi, betik yalnızca tarayıcının iptal ettiğini bildirdiği okumaları geçecek biçimde düzeltildi. Her düzeltmeden sonra koşu baştan yapıldı.

## Açık kalanlar

- XGBoost seyrek satışta fazla tahmin yapar; nedeni ve denenmiş düzeltmesi ilerleme raporundadır, uygulamaya eklenmedi. Uygulamayı kullanan bir işletmenin verisiyle ölçüm yapılmadı.
- Üç demo ürününde MAPE yüksektir: model, kampanyanın ardından gelen az satışlı günleri fazla tahmin eder.
- Kurulum ikinci bir bilgisayarda denenmedi. Yük ve sızma testi yapılmadı.
- Tek depo, tek para birimi; stok sayım düzeltmesi, iade, e-Fatura ve mobil uygulama yoktur. Tam liste SRS'nin 5. bölümündedir.
- Demo verisi kurulduğu günden bir gün öncesinde biter. Sunumdan önce `development.ps1 refresh_demo` çalıştırılmalıdır.
