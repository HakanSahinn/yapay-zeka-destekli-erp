---
name: erp-ai-design
description: Rota ERP React ekranları için kurumsal tasarım, erişilebilirlik ve API kuralları.
---

# Rota ERP tasarım sistemi

- Lacivert tasarımı kullanılır: koyu lacivert menü, açık zemin, tek vurgu mavi. Renkler yalnızca src/theme.css değişkenlerinden gelir. Gradyan, cam efekti, büyük harfli üst başlık ve tek kenarlı renk şeridi yok.
- Tailwind CSS v4, shadcn/ui New York ve lucide-react kullan. Yazı tipi Public Sans'tır; src/assets/fonts içinden sunulur, dışarıdan yüklenmez. @/* alias src/* yoluna gider. Bileşenler 06_FRONTEND/src/components/ui içinde, cn yardımcısı src/lib/utils.ts içinde.
- İçerik beyaz `.panel` içinde durur: ince kenarlık, 8px köşe, gölge yok, iç içe kart yok. Birincil aksiyon mavi, diğerleri outline/ghost. Yazı en az 12px, metin karşıtlığı en az 4,5:1.
- Grafikler src/Charts.tsx içindedir: tek eksen, yuvarlak eksen sayıları, ekran okuyucu için metin karşılığı. Stok bitiş günü son 30 günün ortalama satışıyla hesaplanır; model tahmini gibi sunulmaz.
- Sayılar, para, tarihler, KPI ve tablolar tabular-nums kullanır. Para Türkçe TRY, tarihler tr-TR. Başlıklar kısa; tüm ürün metinleri kurumsal Türkçe.
- Sol menü iş alanına göre gruplanır, dar ekranda panel olarak açılır; mobilde yatay taşma olmaz. Tablo kendi alanında kayar. 360px, 768px ve 1440px genişliklerinde kontrol et.
- İkon butonlarında erişilebilir ad, görünür klavye odağı, form etiketleri bulunur. Sheet Radix odak kilidi, Escape ve odağın tetikleyiciye dönüşünü korur. Hareket azaltma tercihini destekle.
- Arama ve durum değişince sayfa 1'e döner. Boş sonuç, yüklenme, hata ve tekrar deneme durumları zorunlu. Filtreler ve sayfalama aynı veri kümesine uygulanır.
- Gerçek veriyi src/services.ts tipli ERP istemcisinden al; auth/token güvenliğini koru. Ekrana sayı uydurma, tüm zamanlar toplamını aylık ciro olarak gösterme.
- /design yalnızca açıkça etiketlenmiş örnek veri önizlemesidir; API'ye veya veritabanına yazmaz. Canlı modda örnek verilere sessiz geri dönüş yapma.
- Mevcut AI servisi tahmin/MRP sağlar, sohbet LLM API'si değildir. Sohbet prototipini açıkça belirt; hazır önerileri veya örnek yanıtları gerçek model çıktısı gibi sunma.
- node_modules, package-lock.json ve dist içeriklerini okuma. npm bunları normal kurulum/build sırasında yönetebilir.
- Değişiklik sonunda npm run build, npm test ve proje kökündeki 01_DOKUMANTASYON/run_general_checks.ps1 çalıştır. Sonuçları yeni tarih ve gerçek kapsamla kaydet.
