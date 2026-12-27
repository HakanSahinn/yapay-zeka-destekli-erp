# İlerleme Raporu: Tahmin ve İkmal Deneyleri

AI-Powered ERP: Yapay Zeka Destekli Akıllı Stok ve Talep Tahminleme Sistemi. Hakan Şahin. Danışman: Dr. Öğretim Üyesi Melike Şişeci Çeşmeli. 27 Aralık 2026.

Bu rapor, jüri geri bildiriminde istenen üç çalışmayı ve sonuçlarını sunar. Önceki değerlendirme yalnızca üç yapay ürüne dayanıyordu.

| İstenen | Yapılan | Sonuç |
|---|---|---|
| Farklı talep davranışlarına sahip daha geniş veri | 256 ürün: 96 yapay, 160 gerçek (Online Retail II ve M5). Dört talep sınıfının hepsi temsil edildi. | Üç üründe görülen başarı genellenemiyor; sonuç talep sınıfına göre değişiyor. |
| XGBoost'un farklı algoritmalarla karşılaştırılması | Aynı ürün ve aynı test pencerelerinde on yöntem | XGBoost düzenli satışta haftalık referanstan belirgin iyi, seyrek satışta on yöntemin en kötüsü. Genelde en düşük hata SARIMA ve Holt-Winters'ta. |
| Tahmin hatasının satın alma önerisine etkisi | ERP'nin ikmal formülü gün gün işleyen bir stok benzetiminde çalıştırıldı | Belirleyici olan hatanın büyüklüğünden çok yönü. Kritik stok, yöntemler arasındaki farkın çoğunu kapatıyor. |

Deneyler sırasında XGBoost'un seyrek satıştaki hatasının nedeni de bulundu ve bir düzeltme, deneyde hiç kullanılmamış 346 yeni üründe sınandı (Bölüm 3). ERP uygulamasında yalnızca “Tedarik süresi” alanının açıklaması düzeltildi; diğer öneriler Bölüm 5'tedir.

## 1. Veri ve yöntem

**Ürünler.** Yapay seriler sekiz davranıştan (kararlı, mevsimsel, trendli, kampanyalı, düzey değişimi, dalgalı, seyrek, düzensiz-seyrek) on ikişer üründür. Gerçek veriler, İngiltere merkezli bir çevrimiçi perakendecinin satış kayıtları olan Online Retail II [1] ile Walmart mağazalarının günlük satışlarını içeren M5 [2] kümelerinden alındı. M5'te her ürün, bir kalemin tek mağazadaki satışıdır. Her üründe tahmin servisi gibi en çok son 730 gün kullanıldı.

**Talep sınıfları.** Ürünler, satışlar arasındaki ortalama süre (ADI, eşik 1,32) ve satış miktarının değişkenliğine (CV², eşik 0,49) göre dört sınıfa ayrıldı [3]. Gerçek verilerden sınıf başına en çok 25 ürün rastgele seçildi. Sınıflandırma ve seçim, doğrulama ve test için ayrılan son 180 günü görmeden yapıldı.

**Tablo 1. Deneyde kullanılan ürünler**

<!-- tablo:veri -->
| Veri | Uygun ürün | Seçilen | Düzenli | Dalgalı | Seyrek | Düzensiz-seyrek | Satışsız gün (%) |
|---|---|---|---|---|---|---|---|
| Yapay | 96 | 96 | 58 | 14 | 12 | 12 | 19 |
| Online Retail II | 1.698 | 60 | 0 | 10 | 25 | 25 | 74 |
| M5 | 23.118 | 100 | 25 | 25 | 25 | 25 | 33 |
| **Toplam** |  | **256** | **83** | **49** | **62** | **62** | 38 |
<!-- tablo sonu -->

Online Retail II içinde düzenli sınıfa giren uygun ürün yoktur. “Uygun ürün”, geçmişin başında ve ayrılan dönemden hemen önce satılmış, en az on satış günü olan üründür.

**Tahmin.** Her yöntem 30 günlük tahmini üç ayrı test penceresinde (son 90, 60 ve 30. günden başlayarak) yalnızca o güne kadarki satışlarla üretti. XGBoost ve haftalık referans, tahmin servisindeki kodun kendisidir. Ridge, rastgele orman ve HistGradientBoosting aynı on özelliği kullanır; böylece fark özelliklerden değil algoritmadan gelir. Croston-SBA, seyrek satış için geliştirilmiş bir yöntemdir [4]. Hiçbir yöntemin ayarı test verisine bakılarak yapılmadı.

**Ölçüler.** MASE, ortalama mutlak hatanın geçmişte “yedi gün önceki satış” kuralının yaptığı hataya oranıdır [5]; farklı satış hacmindeki ürünler böylece karşılaştırılabilir. RMSSE aynı oranın kareli hata ile hesaplanan ve M5 yarışmasında kullanılan biçimidir. Yanlılık, tahminin satıştan ortalama sapmasıdır; artı değer fazla tahmini gösterir. Yöntemler ürün bazında eşleştirilmiş Wilcoxon testiyle karşılaştırıldı, p değerleri Holm yöntemiyle düzeltildi.

## 2. Algoritma karşılaştırması

**Tablo 2. On yöntemin tahmin hatası (256 ürün; düşük değer iyidir)**

<!-- tablo:dogruluk -->
| Yöntem | Ortalama sıra | MASE ortalama | MASE ortanca | RMSSE ortalama | Düzenli | Dalgalı | Seyrek | Düzensiz-seyrek |
|---|---|---|---|---|---|---|---|---|
| SARIMA | 4,3 | 0,870 | 0,790 | 0,690 | 0,764 | 0,754 | 1,087 | 0,885 |
| Holt-Winters | 4,2 | 0,874 | 0,791 | 0,692 | 0,774 | 0,781 | 1,087 | 0,868 |
| Ridge regresyonu | 4,8 | 0,882 | 0,823 | 0,699 | 0,784 | 0,805 | 1,072 | 0,883 |
| 28 günlük ortalama | 5,3 | 0,939 | 0,837 | 0,747 | 0,972 | 0,803 | 1,107 | 0,833 |
| Üstel düzeltme (SES) | 5,4 | 0,942 | 0,825 | 0,746 | 0,979 | 0,812 | 1,086 | 0,852 |
| Croston-SBA | 5,4 | 0,962 | 0,842 | 0,755 | 0,972 | 0,807 | 1,136 | 0,898 |
| HistGradientBoosting | 5,6 | 0,966 | 0,833 | 0,717 | 0,762 | 0,850 | 1,252 | 1,043 |
| Rastgele orman | 6,0 | 1,033 | 0,839 | 0,717 | 0,755 | 0,833 | 1,437 | 1,160 |
| Haftalık referans | 7,2 | 1,045 | 0,947 | 0,905 | 0,989 | 1,027 | 1,236 | 0,943 |
| **XGBoost** | **6,8** | **1,208** | **0,870** | **0,810** | **0,788** | **0,876** | **2,014** | **1,227** |
<!-- tablo sonu -->

Sınıf sütunları MASE ortalamasıdır. Ortalama sıra, yöntemin her üründe MASE'ye göre kaçıncı olduğunun ortalamasıdır.

![Dört talep sınıfında on yöntemin MASE değeri](Ekranlar/deney-yontemler.svg)

*Şekil 1. Talep sınıfına göre tahmin hatası*

- **Düzenli satışta öğrenen modeller başarılıdır.** XGBoost'un hatası haftalık referanstan %20 düşüktür. Rastgele orman, HistGradientBoosting ve SARIMA biraz daha iyidir.
- **Seyrek satışta XGBoost en kötü sonucu verir.** MASE değeri 2,014, haftalık referansın değeri 1,236'dır. Ortalama yanlılığı bütün ürünlerde +%59,6'dır; ortanca yanlılık +%6,9 olduğu için sorun az sayıda üründeki çok büyük fazla tahminlerden gelir.
- **Genelde en iyi iki yöntem klasik istatistik yöntemleridir.** SARIMA (0,870) ve Holt-Winters (0,874) hem ortalamada hem sıralamada öndedir. XGBoost, SARIMA'dan ürünlerin yalnızca %22'sinde daha iyidir.

**Tablo 3. Veri kaynağına göre MASE**

<!-- tablo:kaynak -->
| Yöntem | Yapay: ortalama / ortanca | Online Retail II: ortalama / ortanca | M5: ortalama / ortanca |
|---|---|---|---|
| SARIMA | 0,805 / 0,788 | 1,026 / 0,761 | 0,838 / 0,807 |
| Holt-Winters | 0,814 / 0,796 | 1,008 / 0,724 | 0,851 / 0,800 |
| Ridge regresyonu | 0,823 / 0,827 | 1,002 / 0,792 | 0,866 / 0,823 |
| 28 günlük ortalama | 0,988 / 0,878 | 0,993 / 0,716 | 0,858 / 0,805 |
| Üstel düzeltme (SES) | 0,989 / 0,884 | 1,004 / 0,780 | 0,860 / 0,809 |
| Croston-SBA | 0,984 / 0,885 | 1,094 / 0,800 | 0,862 / 0,831 |
| HistGradientBoosting | 0,822 / 0,825 | 1,321 / 0,896 | 0,891 / 0,833 |
| Rastgele orman | 0,859 / 0,815 | 1,537 / 1,019 | 0,899 / 0,862 |
| Haftalık referans | 0,985 / 0,987 | 1,155 / 0,797 | 1,037 / 0,971 |
| **XGBoost** | **0,863 / 0,842** | **2,214 / 1,001** | **0,936 / 0,894** |
<!-- tablo sonu -->

**Tablo 4. XGBoost'un karşılaştırılan yöntemden daha düşük MASE verdiği ürünlerin oranı**

<!-- tablo:testler -->
| Karşılaştırılan yöntem | Tüm ürünler (%) | p | Gerçek (%) | p | Yapay (%) | p |
|---|---|---|---|---|---|---|
| SARIMA | 22 | < 0,001 | 18 | < 0,001 | 28 | 0,007 |
| Holt-Winters | 25 | < 0,001 | 19 | < 0,001 | 35 | 0,018 |
| Ridge regresyonu | 32 | < 0,001 | 22 | < 0,001 | 48 | 0,707 |
| 28 günlük ortalama | 36 | < 0,001 | 20 | < 0,001 | 62 | 0,007 |
| Üstel düzeltme (SES) | 37 | < 0,001 | 23 | < 0,001 | 59 | 0,017 |
| Croston-SBA | 37 | 0,004 | 24 | < 0,001 | 57 | 0,025 |
| HistGradientBoosting | 32 | < 0,001 | 28 | < 0,001 | 38 | 0,005 |
| Rastgele orman | 38 | < 0,001 | 34 | < 0,001 | 44 | 0,707 |
| Haftalık referans | 61 | 0,053 | 51 | 0,177 | 78 | < 0,001 |
<!-- tablo sonu -->

Yapay veride XGBoost, haftalık referansı ürünlerin %78'inde geçer ve fark anlamlıdır. Gerçek veride bu oran %51'e iner ve fark anlamlı değildir (p = 0,177). Yapay ürünlerdeki başarının gerçek veriye olduğu gibi taşınmadığı bu karşılaştırmayla görülmüştür.

## 3. XGBoost seyrek satışta neden fazla tahmin ediyor?

Bir örnek nedeni gösterir. Online Retail II'deki 90011B ürünü 200 günde iki kez, toplam 7 adet satılmıştır. Model sonraki 30 gün için 67 adet öngörmüş, gerçekte hiç satış olmamıştır. Özelliklerden ikisi, “gün sayısı” (serinin başından geçen süre) ve “yılın günü”, her günü neredeyse tek başına tanımlar. Model bu iki özellikle geçmişteki tek bir satışı ezberleyebilir. Tahmin gün gün ilerlerken kendi tahminini sonraki günün girdisi olarak kullandığından hata da büyür.

Bunu sınamak için model aynı ayarlarla, bu özellikler çıkarılarak yeniden eğitildi. Seçim test sonucuna göre yapılmasın diye her seçenek önce testten eski üç doğrulama penceresinde ölçüldü.

**Tablo 5. Takvim konumu özelliklerinin etkisi (sınıf sütunları test MASE değeridir)**

<!-- tablo:ozellik -->
| Kullanılan özellikler | Doğrulama: MASE | Test: MASE | Test: yanlılık (%) | Düzenli | Dalgalı | Seyrek | Düzensiz-seyrek | Yapay mevsimsel |
|---|---|---|---|---|---|---|---|---|
| Tüm özellikler | 1,036 | 1,208 | +59,6 | 0,788 | 0,876 | 2,014 | 1,227 | 0,783 |
| Gün sayısı yok | 0,934 | 0,950 | +8,9 | 0,783 | 0,877 | 1,128 | 1,052 | 0,766 |
| Yılın günü yok | 1,043 | 1,040 | +26,5 | 0,779 | 0,850 | 1,572 | 1,008 | 0,837 |
| İkisi de yok | 0,920 | 0,878 | −3,6 | 0,771 | 0,802 | 1,071 | 0,887 | 0,900 |
<!-- tablo sonu -->

İki özelliğin birden çıkarılması doğrulamada da testte de en düşük genel hatayı verir; test hatası 1,208'den 0,878'e iner ve XGBoost, SARIMA'ya yaklaşır. Bedeli yapay mevsimsel ürünlerdedir: iki özellik de çıkarılınca bu gruptaki hata 0,783'ten 0,900'e çıkar.

Bu yüzden modeli değiştirmek yerine seçeneği artırmak denendi. **Önerilen seçim**, ERP'nin bugün kullandığı doğrulama kuralını korur; yalnızca haftalık referans ve XGBoost'un yanına takvim konumu olmayan XGBoost'u üçüncü aday olarak ekler. Bu düzen ilk deneyin test sonuçları görüldükten sonra, sekiz aday düzen arasından belirlendiği için ilk ürünler kanıt sayılmadı; karşılaştırma ilk deneyde yer almayan 346 yeni üründe yinelendi.

**Tablo 6. Önerilen seçimin yeni ürünlerde sınanması**

<!-- tablo:yeni_urun -->
| Ürün grubu | Yeni ürün | ERP'deki seçim: MASE | Önerilen seçim: MASE | Daha iyi / kötü | p | İlk deney, ERP'deki seçim | İlk deney, Önerilen seçim |
|---|---|---|---|---|---|---|---|
| Tümü | 346 | 1,001 | 0,959 | 163 / 93 | < 0,001 | 1,046 | 0,913 |
| Yapay | 96 | 0,909 | 0,885 | 49 / 28 | 0,008 | 0,860 | 0,812 |
| Online Retail II | 50 | 1,310 | 1,211 | 10 / 13 | 0,831 | 1,522 | 1,114 |
| M5 | 200 | 0,969 | 0,931 | 104 / 52 | < 0,001 | 0,938 | 0,890 |
| Düzenli | 109 | 0,842 | 0,818 | 58 / 29 | < 0,001 | 0,815 | 0,786 |
| Dalgalı | 63 | 0,864 | 0,824 | 34 / 19 | 0,004 | 0,901 | 0,852 |
| Seyrek | 87 | 1,219 | 1,199 | 28 / 31 | 0,988 | 1,549 | 1,145 |
| Düzensiz-seyrek | 87 | 1,083 | 0,993 | 43 / 14 | < 0,001 | 0,966 | 0,900 |
| Yapay, mevsimsel | 12 | 0,788 | 0,834 | 0 / 7 | 0,016 | 0,804 | 0,800 |
<!-- tablo sonu -->

Yeni ürünlerde de kazanç vardır (163 üründe iyi, 93 üründe kötü, p < 0,001), ancak ilk deneydekinden küçüktür: hata 1,001'den 0,959'a iner. Seyrek sınıfta ve Online Retail II'de anlamlı fark yoktur; on iki mevsimsel yapay üründe sonuç kötüleşir. M5'teki yeni ürünlerin 18'i ilk deneydeki bir kalemin başka mağazadaki satışıdır; bunlar çıkarıldığında sonuç aynıdır (92 iyi, 49 kötü, p < 0,001). Yeni ürünlerde takvim konumu olmayan model tek başına kullanıldığında ortalama hata 0,921 ile her iki seçimden de düşüktür; otuz günlük iki pencereye dayanan model seçiminin kendisi de hata eklemektedir.

## 4. Tahmin hatasının satın alma önerisine etkisi

**Kurulum.** Son 90 günde haftada bir öneri alınıp aynen sipariş edildi. Sipariş miktarı ERP'deki formülle hesaplandı: tahmini talep + kritik stok − mevcut stok − beklenen giriş. Ana senaryoda mal 7 günde gelir, ekrana 14 günlük süre yazılır ve kritik stok 5 günlük ortalama satıştır. Karşılanamayan satış kaybedilmiş sayıldı. Stok, günlük ortalama satışın katı olarak verildi. Ölçüm 62 günü kapsar; bu sürede hiç satılmayan 10 ürün karşılama oranına girmez.

**Tablo 7. Yöntemin sipariş ve stok sonucu, ana senaryo**

<!-- tablo:siparis -->
| Yöntem | Plandaki eksik (%) | Plandaki fazla (%) | Karşılanan talep (%) | Stoksuz gün (%) | Ortanca stok (gün) |
|---|---|---|---|---|---|
| SARIMA | 9,2 | 13,5 | 93,7 | 1,8 | 9,2 |
| Holt-Winters | 9,5 | 13,3 | 93,7 | 1,9 | 9,5 |
| Ridge regresyonu | 8,7 | 13,5 | 92,7 | 2,1 | 9,5 |
| 28 günlük ortalama | 12,5 | 12,8 | 93,6 | 2,1 | 9,3 |
| Üstel düzeltme (SES) | 10,4 | 14,4 | 93,7 | 1,8 | 9,6 |
| Croston-SBA | 13,7 | 11,5 | 92,4 | 2,5 | 8,7 |
| HistGradientBoosting | 10,2 | 16,7 | 95,3 | 1,7 | 10,1 |
| Rastgele orman | 6,9 | 20,3 | 96,7 | 1,2 | 11,0 |
| Haftalık referans | 16,4 | 17,0 | 95,7 | 1,9 | 11,0 |
| **XGBoost** | 8,5 | 23,6 | 97,0 | 1,2 | 11,9 |
| ERP'deki seçim | 11,9 | 19,4 | 96,5 | 1,4 | 11,6 |
| Önerilen seçim | 10,7 | 17,2 | 95,8 | 1,6 | 10,3 |
| Hatasız tahmin | 0,0 | 0,0 | 100,0 | 0,0 | 8,4 |
<!-- tablo sonu -->

Plandaki eksik ve fazla, 14 günlük tahminin gerçekleşen satıştan sapmasının 14 günlük ortalama satışa oranıdır; bu iki sütun ortancadır.

XGBoost talebin en büyük bölümünü karşılar (%97,0), fakat en çok stoğu da o tutar. Yöntemleri adil karşılaştırmak için her üründe şu soruldu: kritik stok, diğer yöntem de XGBoost kadar stok tutacak biçimde ayarlansaydı talebin ne kadarı karşılanırdı?

**Tablo 8. Aynı stok düzeyinde XGBoost'a göre karşılanan talep farkı (yüzde puan; parantezde daha iyi / daha kötü ürün sayısı)**

<!-- tablo:esit_stok -->
| Yöntem | Kritik stok yok | Kritik stok 2 gün | Kritik stok 5 gün | Kritik stok 10 gün |
|---|---|---|---|---|
| SARIMA | +3,6 (112 / 33) | +1,9 (89 / 45) | +0,9 (50 / 24) | +0,2 (13 / 8) |
| Holt-Winters | +2,7 (100 / 41) | +1,3 (81 / 51) | +0,5 (44 / 40) | +0,0 (9 / 14) |
| Ridge regresyonu | +3,4 (105 / 31) | +1,7 (86 / 54) | +0,8 (51 / 23) | +0,1 (10 / 4) |
| 28 günlük ortalama | +2,3 (100 / 55) | +1,1 (74 / 71) | +0,5 (41 / 49) | +0,1 (10 / 13) |
| Üstel düzeltme (SES) | +2,7 (102 / 44) | +1,3 (74 / 59) | +0,5 (44 / 37) | +0,0 (10 / 14) |
| Croston-SBA | +1,4 (86 / 88) | +0,7 (68 / 77) | +0,4 (41 / 44) | −0,0 (8 / 11) |
| HistGradientBoosting | +2,8 (107 / 41) | +1,4 (78 / 65) | +0,6 (42 / 40) | +0,1 (9 / 13) |
| Rastgele orman | +2,2 (101 / 40) | +1,1 (82 / 56) | +0,2 (45 / 33) | −0,2 (11 / 21) |
| Haftalık referans | −0,8 (38 / 54) | −1,5 (30 / 111) | −1,4 (26 / 77) | −0,4 (8 / 39) |
| XGBoost, takvim konumu olmadan | +3,4 (101 / 38) | +1,6 (77 / 59) | +0,6 (49 / 28) | +0,0 (11 / 11) |
<!-- tablo sonu -->

Aynı stok düzeyinde XGBoost yalnızca haftalık referansın önünde kalır (kritik stok 5 günde 1,4 puan). Tablo 7'deki üstünlüğünün geri kalanı daha çok sipariş vermesinden gelir. Kritik stok yokken SARIMA aynı stokla 3,6 puan daha çok talep karşılar. Kritik stok 5 güne çıkınca fark 0,9 puana, 10 günde 0,2 puana iner. **Kritik stok, tahmin yöntemleri arasındaki farkın çoğunu kapatmaktadır.** Stok aralıkları örtüşmeyen ürünler bu tabloya girmez; SARIMA karşılaştırması 246 ürünün kritik stok yokken 161'ini, 5 günlük kritik stokta 199'unu kapsar.

**Hatanın yönü.** Yöntemden bağımsız ikinci deneyde, gerçekleşen satışa aynı büyüklükte üç tür hata eklendi: hep eksik, hep fazla ve rastgele.

**Tablo 9. Aynı büyüklükteki üç hata türünün etkisi (karşılanan talep / ortanca stok, gün)**

<!-- tablo:hata_turu -->
| Hata büyüklüğü | Hep eksik | Hep fazla | Rastgele | Hep eksik, kritik stok yok | Rastgele, kritik stok yok |
|---|---|---|---|---|---|
| %0 | %100,0 / 8,4 | %100,0 / 8,4 | %100,0 / 8,4 | %100,0 / 3,3 | %100,0 / 3,3 |
| %10 | %100,0 / 7,3 | %100,0 / 9,9 | %100,0 / 8,7 | %92,3 / 2,7 | %98,7 / 3,6 |
| %20 | %100,0 / 5,9 | %100,0 / 11,3 | %100,0 / 8,7 | %83,1 / 2,3 | %97,1 / 3,8 |
| %30 | %100,0 / 4,5 | %100,0 / 12,8 | %100,0 / 8,6 | %74,2 / 2,0 | %95,5 / 4,0 |
| %50 | %90,1 / 2,8 | %100,0 / 15,5 | %100,0 / 8,8 | %57,3 / 1,4 | %93,1 / 4,4 |
<!-- tablo sonu -->

- **Sürekli eksik tahmin satış kaybettirir.** Kritik stok yokken %30 eksik tahminde talebin dörtte biri karşılanamaz (%74,2). 5 günlük kritik stok aynı hatayı tamamen örter, %50'de yetmez (%90,1).
- **Sürekli fazla tahmin stok biriktirir.** %50 fazla tahminde ortanca stok 8,4 günden 15,5 güne çıkar.
- **Rastgele hata büyük ölçüde birbirini götürür.** Öneri 14 günün toplamına dayandığı için aynı büyüklükteki rastgele hata çok daha az zarar verir.

![Üç hata türünün karşılanamayan talebe ve stoğa etkisi](Ekranlar/deney-hata-turu.svg)

*Şekil 2. Hata türüne göre karşılanamayan talep ve stok*

Bu sonuç yöntem karşılaştırmasıyla uyumludur. Ürün içinde yöntemler sıralandığında yanlılığın stok düzeyiyle ilişkisi (Spearman 0,61), MASE'nin ilişkisinden (0,35) güçlüdür. M5 verisiyle yapılan yakın tarihli bir çalışma da tahmin doğruluğu ile stok başarısı arasındaki ilişkinin çoğu zaman zayıf olduğunu bildirmektedir [6].

**Tablo 10. Senaryolara göre sonuç (karşılanan talep / ortanca stok, gün)**

<!-- tablo:senaryolar -->
| Senaryo | Haftalık referans | SARIMA | XGBoost | Hatasız tahmin |
|---|---|---|---|---|
| Ana senaryo: tedarik 7, plan 14, kritik stok 5 gün | %95,7 / 11,0 | %93,7 / 9,2 | %97,0 / 11,9 | %100,0 / 8,4 |
| Tedarik 3, plan 10 gün | %95,9 / 9,6 | %95,1 / 8,9 | %97,5 / 10,5 | %100,0 / 8,2 |
| Tedarik 14, plan 21 gün | %95,0 / 13,8 | %92,8 / 10,1 | %96,1 / 14,7 | %100,0 / 8,7 |
| Kritik stok yok | %86,7 / 7,1 | %84,7 / 5,0 | %90,9 / 7,5 | %100,0 / 3,3 |
| Kritik stok 10 gün | %97,8 / 15,6 | %96,1 / 14,0 | %98,3 / 16,5 | %100,0 / 13,5 |
| Plan yalnız tedarik süresi kadar (7 gün) | %81,0 / 4,6 | %80,3 / 3,9 | %84,5 / 5,0 | %80,6 / 3,7 |
<!-- tablo sonu -->

Son satır kullanım biçimiyle ilgili önemli bir bulgudur. Haftada bir sipariş verilirken ekrana yalnızca tedarik süresi (7 gün) yazılırsa **hatasız tahmin bile talebin ancak %80,6'sını karşılar**; çünkü bir sonraki siparişe kadar geçen hafta plana girmez. Süre 14 gün yazıldığında on yöntemin hepsinde karşılanan talep 12–15 puan artar; aynı senaryoda yöntemler arasındaki en büyük fark 4,6 puandır. Karşılığında tutulan stok da artar.

## 5. Projeye etkisi ve öneriler

“Tedarik süresi” alanının açıklaması Bölüm 4'teki bulguya göre düzeltildi: ekran artık malın gelme süresi ile iki sipariş arasındaki günün toplamını istemektedir. Aşağıdaki değişiklikler uygulanmadı; jüri ve danışman görüşüne sunulmaktadır.

1. **Takvim konumu olmayan XGBoost'un üçüncü aday olarak eklenmesi.** Yeni paket gerektirmez, yeni ürünlerde sınanmıştır.
2. **Öneri ekranında yanlılığın da gösterilmesi.** Bugün yalnızca ortalama mutlak hata gösterilmektedir; stok sonucunu daha iyi açıklayan ölçü yanlılıktır.
3. **SARIMA veya Holt-Winters'ın aday havuzuna alınması.** Genelde en düşük hatayı verdiler; ancak tahmin servisine yeni bir paket (statsmodels) gerektirir.

## 6. Sınırlar

- Gerçek veriler herkese açık kümelerdir; projeyi kullanan bir işletmenin kendi satışları değildir.
- Satış kaydı talebin kendisi değildir. M5'teki sıfır satışların bir bölümü rafta ürün olmamasından kaynaklanabilir.
- Ürünler sınıflara göre dengeli seçildi; genel ortalamalar bir işletmenin gerçek ürün dağılımını temsil etmez. Sınıf sonuçları daha anlamlıdır.
- XGBoost, servisteki sabit ayarlarla denendi; ayar araması yapılmadı. SARIMA'nın derecesi de her üründe aynıdır (1,0,1)(0,1,1)₇.
- Benzetimde tedarik süresi sabittir; en küçük sipariş miktarı, fiyat ve raf ömrü yoktur. Maliyet hesabı, gerçek maliyet verisi olmadığı için yapılmadı.
- Çok yavaş satan ürünlerde “gün” cinsinden stok ve MASE çok büyüyebilir; bu nedenle ortalamanın yanında ortanca da verildi.

## 7. Yeniden üretim

Deney kodu `04_AI_MODULE/experiments`, bütün sonuçlar `04_AI_MODULE/artifacts/Experiment_Results.json` dosyasındadır. Bu rapordaki tablolar ve grafikler o kayıttan üretilir. Hesap kuralları `tests/test_experiments.py` ile denetlenir; benzetimdeki ikmal formülünün sonucu, uygulamanın kayıtlı önerileriyle aynıdır. Gerçek veri dosyaları depoya konmamıştır; adresleri ve çalıştırma adımları `experiments/README.md` içindedir.

## Kaynakça

1. D. Chen, “Online Retail II”, UCI Machine Learning Repository, 2012. CC BY 4.0. doi: 10.24432/C5CG6D
2. S. Makridakis, E. Spiliotis ve V. Assimakopoulos, “The M5 competition: Background, organization, and implementation”, *International Journal of Forecasting*, 38(4), 2022, s. 1325–1336. doi: 10.1016/j.ijforecast.2021.07.007. Veri kopyası: https://github.com/Nixtla/m5-forecasts
3. A. A. Syntetos, J. E. Boylan ve J. D. Croston, “On the categorization of demand patterns”, *Journal of the Operational Research Society*, 56(5), 2005, s. 495–503.
4. A. A. Syntetos ve J. E. Boylan, “The accuracy of intermittent demand estimates”, *International Journal of Forecasting*, 21(2), 2005, s. 303–314. doi: 10.1016/j.ijforecast.2004.10.001
5. R. J. Hyndman ve A. B. Koehler, “Another look at measures of forecast accuracy”, *International Journal of Forecasting*, 22(4), 2006, s. 679–688. doi: 10.1016/j.ijforecast.2006.03.001
6. E. Theodorou, E. Spiliotis ve V. Assimakopoulos, “Forecast accuracy and inventory performance: Insights on their relationship from the M5 competition data”, *European Journal of Operational Research*, 322(2), 2025, s. 414–426.

Çevrimiçi kaynaklara 27 Aralık 2026 tarihinde erişilmiştir.
