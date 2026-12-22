# Eksiklerin kapatılması / ön doğrulama

- Kart ve satın alma fazı: işlem görmemiş, sıfır bakiyeli veya sıfır stoklu kartlar arşivlenebilir ve geri alınabilir. Taslak siparişte tarih, numara ve kalemler düzenlenebilir. SQL hesaplamaları dashboard sayfalamasından bağımsızdır.
- Finans ve ekran fazı: nakit belge taslakları, onay/iptal, açık faturalar, vade, eşleme ve geri alma, dönem ile denetim ekranları eklendi. Fatura ve MRP tasarımları uyumlandı. Dönem kapanışı yalnızca test ortamlarında doğrulanır.
- Analiz fazı: ikmal önerisine satın alma harcaması senaryosu eklendi. Gerçek tasarruf iddiası yerine kullanıcı maliyeti ve planladığı miktarla karşılaştırma yapılır. Yerel sohbet adaptörü sözleşmeye eklendi; varsayılan kapalıdır. Gerçek çalıştırma, bu bilgisayarda kurulu ve yapılandırılmış bir yerel Ollama modeli gerektirir.
- Genel testten önce .NET ve React üretim derlemeleri ile 132 frontend testi geçti. Üç ek finans testi ve SQL kontrolleri genel koşuya dahil edildi. Manuel sunum provası beklemede.
