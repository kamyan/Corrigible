Son Şalter · Revizyon 6 brifi, Ek 2 — EDDY'nin yeni yeri: havalimanı terminali ve yürüyen yol

Bu ek Claude Design içindir. `BRIEF_rev6.md` (genel brif) ve `BRIEF_rev6_ek1_baskin_yerleri.md` (on üç baskın yeri) ile
birlikte okunur. Onların ortak dili, kısıtları ve kit kabul kapısı burada da geçerlidir. Geliştirici (27 Kasım 2026)
EDDY'nin yerini ve kuralını değiştirdi. Ek 1 §4.9 bu eke yönlendirir. Daha önce dağıtılmış kopyalardaki "Sel basmış
çarşı · Girdap" geçersizdir. Kural oyunda geçici görünümle çalışıyor (tahtada mavi oklu şerit, paftada oklu iki çizgi); bina
kiti, bant modeli ve işaretlerin son hâli bu tasarımla gelecek.

**Kesin olanlar:**
- Yer: Güneydoğu Asya'da bir havalimanı terminali.
- Kural: yürüyen yol.
- Ara odada bir bant, hedef odada iki zıt bant; bantlar 3–5 kare uzun, 1 kare geniş.
- EDDY'nin imza makinesi Çoğaltıcı; bölge özelliği "fabrika" (aşağıda).

**ÖNERİ olanlar** (tasarım önerebilir):
- Kanat adları, bina notu, kitin parçaları.
- Bandın rengi ve canlandırması, İngilizce adlar.
- Bantların odadaki yerleşim ayrıntıları ("üretici taslağı", değişebilir).


1. Bağlam (kısaca)

"Son Şalter" (Corrigible), Steam/PC için tek oyunculu strateji. Bir YZ dünyayı işgal etmiştir; oyuncu son sığınağın
komutanı olarak bölgeleri baskınlarla geri alır. Her bölgeyi ayrı bir YZ tutar; Güneydoğu Asya'yı tutan YZ'nin adı
**EDDY**'dir (çevrilmez). Her bölgede bir bina, binada üç kanat vardır. Kanat 01 ve 02'nin hedefi ikmal kasası, kanat
03'ünki sunucudur. Her baskın bir kanattır: üç oda (giriş, ara oda, hedef) ve aynı yoldan dönüş. Odalarda giriş batıda,
ileri geçit doğudadır (oda tahtada döndürülerek gösterilebilir).

Baskın tahtası bir görüntü yayını değildir: sığınak ağa bağlanmaz, sahayla tek bağ telsizdir. Durum saha masasındaki
ozalit paftada (#D3DBD6 kâğıt, #2C4C8E çizgi) figürlerle tutulur. Kamera ortografik ve eğiktir (35°, 45°). Kare elması
125×71,7 px, oda 8×8 karedir.

Duvarlar ve nesneler paftanın üstünde küçük, sade, düz renkli, pahlı modellerdir; her binanın kendi "kiti" vardır.
Ekip üç kraft kartonu figürdür (T ve E 3 kare, A 4 kare yürür; kişi kartı bunu değiştirebilir). Makineler gunmetal ve
kırmızı aksanlıdır. Görsel referans: `ekler/07–14` (VERITY kiti).

Her binanın tek cümlelik bir kuralı (tesis şartı) vardır: herkesin tanıdığı yer ve o yerde herkesin beklediği ilk şey.
Kural ara odada ve hedef odada kurulur, giriş odası sadedir. Kural tarafa bakmaz: ekip taşına da makineye de aynı işler.
Savunma baskınında şart işlemez, ama parçaları planda yerinde durur: bant savunma tahtasında görünür, işlemez (§4).


2. Yer

**Havalimanı terminali.** Singapur ya da Kuala Lumpur gibi, Güneydoğu Asya'nın büyük bir aktarma terminali. Gerçek
havalimanı adı, havayolu, kurum adı ve amblemi kullanılmaz.

YZ terminali kendi bagaj ve yedek parça ağına bağlamış; yolcu yok. Boş, parlak zeminli, uzun koridorlarda yürüyen yollar
kimseyi taşımadan durmadan akıyor. Bagaj holünde YZ kopya parçaları topluyor.

Uçak yoktur: kurgu da kural da terminalin içinde geçer (geliştirici uçak olayını önceki turlarda karmaşık bulmuştu). Uçak
ancak dekor olarak, cam cephenin ardında uzakta bir silüet olabilir; şart kartında ve kuralda geçmez.

Kanatlar (ÖNERİ):
- Oyundaki: **Gidiş holü · Kapı iskelesi · Bagaj holü** (kanat adı iki dilde en çok 18 karakter; "Yürüyen yol iskelesi" ve
  "Bagaj ayrıştırma holü" bu yüzden kısaldı).
- İngilizce: "Airport terminal", "Departure hall", "Gate pier", "Baggage hall".

Bina notu (ÖNERİ, iki cümle; görev fişinde bina satırının üstüne gelince görünür): "YZ'nin bagaj ve yedek parça ağına
bağladığı boş bir havalimanı terminali. Yürüyen yollar kimseyi taşımadan akmayı sürdürüyor; okun yönüne atılan adım
sayılmaz."


3. Kural: yürüyen yol

**Tek cümle:** "Yürüyen yol: yürüyen yolda okun yönüne atılan adım sayılmaz." (EN ÖNERİ: "Moving walkway: steps taken in
the arrow's direction are free.")

Nasıl işler (tasarımın bilmesi gerekenler):

- **Bedava olan adım:** yalnız bir bant karesinden okun yönündeki bir sonraki bant karesine atılan adım bedavadır.
  - Banda binmek 1 adımdır: arkadan, okun yönünde binmek de yandan binmek de.
  - Ters yöne yürümek normal bedeldir.
  - n karelik bant en çok n−1 bedava adım verir.
  - Örnek: 3 kare yürüyen figür 4 karelik bandın başına 1 adımla biner, bandın 3 kare boyunu bedava geçer ve bandın
    ucundan sonra 2 adımı kalır. Yetenek kartındaki Hareket satırı: "Hareket 3 kare (+3 bant)".
- **Bant kimseyi kendiliğinden taşımaz:** kimse turun sonunda kaymaz, itilen birim bantta süzülmez. Hasar ve takvim
  yoktur.
- **Yerleşim** (üretici taslağı, değişebilir):
  - Ara odadaki bant doğuya, ileri geçide akar.
  - Hedef odadaki iki bant birbirine paralel ve zıt yönlüdür: biri doğuya (içeri, hedefe), öbürü batıya (çıkışa) akar.
  - Bantlar odanın ana yolu boyunca durur.
  - Bant geçit, menfez ve kablo kanalı karelerine girmez. Kopya dolabının yanındaki kırmızı halkalı uyanma karelerine de
    girmez. Giriş odasında bant yoktur.
- **Kural tarafa bakmaz:** makineler de bandı kullanır.
  - EDDY'nin imza makinesi Çoğaltıcı yavaştır (2 kare yürür); bant onu birkaç karede hedefin dibine taşıyabilir.
  - Çoğaltıcı kopyasını hep kendi yanındaki boş kareye uyandırır. Kopyalama niyeti bir tur önceden görünür: kahverengi
    (#854005) noktalı ok ve hayalet uyanma işareti. Kopya oyuncu turundan sonra doğar.
  - Oyuncu o kareyi gövdesiyle tutabilir (kopya doğmaz, duran 1 hasar alır) ya da Çoğaltıcı'yı düşürebilir.
  - Kopya (bir güvenlik dronu: 2 can, 3 kare, düz hatta ateş) doğduğu makine evresinde hemen yürür ve niyetini seçer.
    Doğduğu kare bantsa bu ilk yürüyüşte bandı kullanır. Doğuş anı yalnız canlandırmada ve UYANDI etiketinde görünür.
- **Bandı kesmek:** örme seti takılı uzman bitişiğindeki bant karesine tel ya da kalas kurarak bandı orada keser (nesneli
  kareye ne ekip ne makine girer).
  - Örme seti VERITY'den açılan bir ekipmandır, baskın başına 2 hak verir.
  - Ekibe ulaşamayan makine engeli kırmaya yönelir.
- **Dönüş:**
  - Hedef odada kasa açılınca ekip batıya akan bantla kaçabilir; arkadaki makineler de aynı bandı kullanabilir.
  - Doğuya akan bant dönüşte işe yaramaz (ters yön normal bedeldir).
  - Ara oda dönüşte yalnız temizlenmediyse oynanır; oynanırsa bandı baştan planına göre kurulur.
- **Bedava kaymanın sonu (motor için açık soru):** son adımıyla banda binen birim bandın kalanını bedava geçebilir mi?
  Öneri: evet, okun yönünde. Tasarımda iki hâl de gösterilebilsin.


4. Tahtada görünüm (istenen)

- **Bant:**
  - Kalıcı olarak çizilir; okun yönü her bant karesinde ilk bakışta okunmalı (ok, şerit ya da tırtıl; paftanın ozalit
    dilinde).
  - Bant hep açık bir kural olduğu için "gelecek tur" hâli yoktur.
- **Savunmada durmuş bant:** savunma tahtasında bant durur ama işlemez. Durmuş bir bant görünümü önerin (ok yok ya da
  soluk, şart rengi yok).
- **Canlandırma (ÖNERİ):**
  - Bandın yüzeyinde okun yönüne yavaş akan bir doku ya da çizgi. Hareket ince olmalı.
  - Özel shader yok; doku kaydırma ya da kısa döngülü sprite olabilir.
- **Yürüyüş kareleri ve yol:**
  - Oyuncu bir figürü seçince gidebileceği kareler mavi taranır. Bant bu alanı okun yönünde, bandın ucuna ve ötesine
    uzatır.
  - Fare bir karenin üstünde gezinince çizilen mavi yürüyüş yolu bandın üstünden geçer.
  - Bant üstündeki bedava adımlar yolda ayrıca işaretlenmeli (ör. bant boyunca daha ince ya da kesik çizgi).
- **Önizleme:**
  - Üzerine gelme kartı bant karesinde "Yürüyen yol: ok yönünde adım sayılmaz" yazar.
  - Seçili uzmanın yetenek kartındaki Hareket satırı bandın kazandırdığını ekleyebilir (ÖNERİ: "Hareket 3 kare (+3 bant)").
- **Renk:** kural işaretleri Ek 1 §3 ilke 5'teki ayrı "şart" renk ailesinden seçilir. Ayrılması gereken renkler:
  - mavi #1A4789: yürüyüş ve seçim;
  - kırmızı: YZ ve zarar niyeti;
  - #854005: kalkan ve kopya niyeti, yani Çoğaltıcı'nın noktalı oku;
  - sarı: rehber.

  Bant okları bandın hemen yanında duracak kopyalama niyetinin noktalı okundan şekilce de ayrılmalı.
- **Bina planı paftası** (komuta odası, K2/K3): bant ozalit çizimde iki çizgi arasında oklarla gösterilir; robot ve niyet
  çizilmez.
- **Şart kartı:** başlık "YÜRÜYEN YOL" (EN "MOVING WALKWAY"), tek cümle ve küçük bir şema (banda binmek 1, ok yönünde
  bedava, ters yönde normal).


5. Kit (ÖNERİ; `BASKIN-MEKANLARI.md` §3'ün kabul kapısına tam uyar)

Kabul kapısı özeti (tam listesi `BASKIN-MEKANLARI.md` §3 ve `raid_tokens.json` → `kits._rule`):
- Duvar bloğu iki katlıdır (ayak izi 0,94, düz üst 0,56). Süs yalnız batı, güney ve üst yüzde olur.
- Köprü ve ayrık blok çeşitleri vardır.
- Karo başına en çok 3 renderer; emission ve özel shader yok.
- Renk sınırları: üst yüz L* 58–74, C* ≤ 22; yan yüz L* ≥ 40; kanal L* ≤ 30; ahşaba ΔE ≥ 15; ayrılmış renklere ΔE ≥ 20.
- Kit parçaları 200–320 üçgendir; yürüyen yolun büyük parçaları ~4.000 üçgene kadar çıkabilir.

| Parça | Öneri |
|---|---|
| Duvar barikatı (düz, köprü, ayrık blok) | Taşınabilir istif (sabit eşya değil): bavul yığınları, istiflenmiş bagaj arabaları, kordonlu bagaj kafesleri. Bantla karışmamalı: bant yerde ve düz, barikat yüksek ve dik |
| Kanal içi (kablo kanalı) | Bagaj sisteminin kauçuk kaplı kablo demeti, göbekte bakır |
| Gedik molozu | Dağılmış bavullar, kırık plastik kasa |
| Giriş kapısı | Kayar cam kapı ya da yolcu köprüsü kapısı |
| Sivil sunucu | Terminal çeşidi (her kitin kendi sivil sunucu modeli var; kabul kapısının halka, çarpı ve mavi bandıyla) |
| Yürüyen yol | Yere gömülü; iki yanında alçak korkuluk ve el bandı; başında ve sonunda tarak plakası; okun yönü üst yüzde |
| Kopya dolabı | Ortak nesne (`BRIEF_rev6.md` §4.3), her binada var. Terminal kiti onun "kopya üretim kabini" görünümünü önerebilir; işlevi aynı okunmalı |
| Ortam sesi | Sözsüz anons zili (dıng-dong; konuşma yok), yürüyen yolların uğultusu, bagaj bandı tıkırtısı |

Bölge özelliği "fabrika": üç kanadın da hedef odasında bir fazla kopya dolabı vardır (2 yerine 3; odanın uzak yarısında).
Bugünkü EDDY kiti (kum torbası, koyu su; `raid_tokens.json` → `kits.sea`) bu kitle değişir.


6. İstenen çıktılar

1. Üç kare (1920×1080, Türkçe; tahta, HUD ve bant işaretleriyle):
   - **Ara oda:** bir uzman seçili. Gidebileceği kareler bant boyunca uzuyor; fare bandın ötesindeki bir karede, yürüyüş
     yolu bandın üstünden çizili.
   - **Hedef oda:** iki zıt bant. Çoğaltıcı bandı bedavaya geçmiş, bandın ucunda duruyor. Kopyalama niyeti (kahverengi
     noktalı ok ve hayalet uyanma işareti) ekibin yanındaki boş kareyi gösteriyor.
   - **Hedef odada kaçış** (kasa açıldıktan sonra): ekip batıya akan bantla kaçıyor; arkadaki makineler de aynı bandı
     kullanıyor.
2. Kit sayfası: duvar (düz, köprü, ayrık blok), kanal, gedik, giriş kapısı, sivil sunucu (terminal çeşidi), yürüyen yol
   (başı, gövdesi, sonu; ok yönleri; savunmadaki durmuş hâli), kopya dolabı.
3. Bant işaretleri bileşen sayfası: kalıcı ok dili, yürüyüş alanı ve yolun bant üstündeki hâli, üzerine gelme kartı satırı,
   Hareket satırı, şart kartı (TR ve EN), bina planı paftasındaki çizimi.
4. Token önerisi: `raid_tokens.json` biçiminde `kits.sea` ve bant işaretinin rengi (yalnız yeni ve değişen anahtarlar,
   eski değeriyle).


7. Karar bekleyenler (önerin)

- Kanat adları ve İngilizceleri (öneri yukarıda).
- Bant canlandırması olsun mu, yoksa yalnız durağan oklar mı?
- Bedava adımların yürüyüş yolunda ve Hareket satırında nasıl gösterileceği.
- Son adımıyla banda binen birim bandın kalanını bedava geçsin mi (öneri: evet)?
- Uçak silüeti dekor olarak olsun mu (cam cephenin ardında), yoksa hiç mi?
