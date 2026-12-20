# Mars finali (Son Şalter) — tasarım ve uygulama

Tarih: 28 Kasım 2026. Kaynaklar: `Docs/UI_Rev6/BRIEF_rev6_ek1_baskin_yerleri.md` §1–2 ve §4.13,
`Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md` §B.9 (Mars alt bölümü). Bu belge oradaki ÖNERİ'lerin hangisinin
seçildiğini ve kodda nasıl kurulduğunu yazar; çelişki varsa bu belge ve kod geçerlidir.

> **Ek 5 (Aralık 2026, kayıt 25 ve 26):** baskın kanat başına tek odaya indi; Mars'ın üç kanadı da birer odadır ve 8 turdur. Aşağıdaki
> kurallar buna göre düzeltildi. §7'nin test sayıları 28 Kasım 2026'nındır.

## 1. Geliştirici kararları (28 Kasım 2026)

| Soru | Karar |
|---|---|
| Kurgu | **Yörünge istasyonu.** Mars yörüngesinde, Phobos'a kenetli eski bir araştırma istasyonu. Yüzey üssü (düşük yerçekimi) ve anten seçenekleri düşer. |
| Kural | **İkisi birlikte:** Ağırlıksızlık (öneri) ve Güneş fırtınası (yedek) aynı odada işler. |
| İmza makinesi | **İter** (geliştirici). Seçim bizim: **İtki dronu** (`itki`, tür `thrust`). Tampon'dan ayrıdır: koşmaz, uzaktan iter. |
| Son YZ'nin adı | Bizim seçimimiz: **LODESTAR** (yol gösteren yıldız; Dünya'dan bakınca kırmızı bir yıldız gibi duran, öbür on iki YZ'nin yön aldığı kök). Desen öbürleriyle aynı: duygu taşıyan tek İngilizce sözcük, çevrilmez. |
| ÇEKİLME ve TAHLİYE | **Kalkar.** Şalter harekât boyunca mühürlüdür, 12/12'de açılır ve yalnız finali başlatır. `salter` sonu, iki başarım ve iki emir kâğıdı kalkar. |
| Finalin saati | **İFŞA her vardiya kapanışında +1.** Eşikte bugünkü KONUM ÇÖZÜLDÜ uyarısı, süre bitince sığınak düşer (`dusus`). |
| Kaybedilen Mars baskını | **Yeniden denenebilir.** Bedeli vardiya, ölenler, baskın fonu ve İFŞA. |
| 12/12'den sonra kuşatma | **12/12 olunca alarm donar:** yeni kuşatma ve karşı saldırı gelmez (finalin savunma baskını yoktur). Daha önce açılmış bir kuşatma kararı bugünkü gibi verilir (savun ya da bırak); karar bekliyorken şalter çekilmez. Bırakılan ya da kaybedilen sektör şalteri yeniden mühürler ("11/12") ve alarm yeniden işler. |

## 2. Akış

1. **Harekât.** Şalter mühürlüdür. Plaka "mühürlü · n/12 bölge" yazar (Mars ve son YZ adı geçmez).
2. **12/12.** Son bölge özgür olunca oyun bitmez. On ikinci bölgenin sunucu ödülü ve önlem öğrenimi artık her bölge
   gibi işler. Teleks "MÜHÜR KIRILDI" basar, plaka "açık · çek" olur.
3. **Şalter.** Bugünkü iki adım (kapak/kol, emir kâğıdı, DAMGALA). Kâğıdın adı **BAĞLANTI EMRİ**. Damgada final açılır
   (`last_switch` kaydı; RNG çekmez). Teleks LODESTAR'dan bir satır basar.
4. **Final.** Hedef Mars'ın üç kanadıdır, sırayla: `mars_1` Yaşam halkası, `mars_2` Reaktör modülü, `mars_3` Çekirdek
   modülü. Her kanat öbür bölgelerdeki gibi tek odalı tesis baskınıdır; aynı görev fişi ve baskın emriyle
   verilir (`liberation_raid`, sektör `mars_n`). Kademe en yüksektir. 1. ve 2. kanadın hedefi ikmal sandığıdır (yağma),
   3. kanadınki çekirdektir (`IsCore`; sunucu ödülü yok).
5. **Her vardiya kapanışı** İFŞA'yı 1 artırır (neden `mars`). Eşik, uyarı ve düşüş bugünkü kurallarla işler.
6. **Zafer.** Çekirdek düşünce `silme` sonu gelir; üç ton (temiz, bedelli, gölgeli) aynen kalır. Başlık:
   "Hat kesildi. Mars susuyor." Tonun İFŞA ölçütü şalterin çekildiği andaki İFŞA'yı okur (final her vardiya artırdığı
   için).

Eski oda yolu (kartlı pano yok, `Board == null`) son şaltere sahip değildir; orada 12/12 bugünkü gibi `silme` ile biter.

## 3. Bina: yörünge istasyonu

| Alan | Değer |
|---|---|
| Kimlik | `mars` (`GameData.Mars`; `GameData.Regions`'ta değil, yalnız kimlik sözlüğünde) |
| YZ | LODESTAR |
| Bina | Yörünge istasyonu (Orbital station) |
| Kanatlar | Yaşam halkası · Reaktör modülü · Çekirdek modülü (Habitat ring · Reactor module · Core module) |
| İmza | İtki dronu (`itki`) |
| Şart | `yorunge` ("Ağırlıksızlık ve fırtına"), üç kanadın odasında |
| Bina notu | "Mars yörüngesinde, Phobos'a kenetli eski bir araştırma istasyonu. Son YZ yaşam halkasının dönüşünü durdurdu: içeride ağırlık yok, güneş fırtınası gövdeyi döver." |

Mars'ın planı `FacilityMaps.For` içinde öbür bölgelerden ayrı üretilir (kendi tohumu `Fnv1a32("mars")`);
`FacilityPlan.Rooms` ve `Digest` on iki bölgeyle kalır, böylece seed 79 özeti değişmez.

## 4. Şart: Ağırlıksızlık ve güneş fırtınası (`yorunge`)

Tek olay kimliği iki kuralı birlikte taşır (Katar'ın kurallarını bir kimlikte taşıması gibi). Böylece
plan parçaları ve sunum bugünkü tek olay yolundan geçer.

**Ağırlıksızlık.** İtilen birim bir kare ilerledikten sonra durmaz: sonraki kare tahta içi, zemin, nesnesiz ve
birimsizse süzülmeye devam eder. Çarpma itmenin bugünkü kuralıyla işler (duvar ya da kenar 1; nesne 1 ve nesneye 1;
birim çarpışmasında ikisine 1). Bir itmede itilen en çok 1 hasar alır: yoldaki kablo vurduysa çarpma ona ayrıca
vurmaz, kablo da yalnız bir kez vurur. Cıvatalı makine bugünkü gibi tutar; turnike adımı keser.
- Tampon'un, İtki'nin ve koşu darbesinin itme döngüsü ağırlıksızlıkta tek itmede durur (süzülme mesafeyi zaten taşır).
- Çapa'nın çekmesi ve Analist'in kancası süzülmez (kural yalnız itilene işler).
- Sabotaj, EMP, havan, patlama ve çarpışma bugünkü Push'tan geçtiği için kendiliğinden süzülür.

**Güneş fırtınası.** Her üçüncü turun sonunda, son tur hariç (`t % 3 == 0 && t < MaxTurns`; 8 turda 3. ve 6. tur) siper karesinde durmayan
her birim 1 olay hasarı alır (ekip, makine, aygıt). Plaka ve buz kabuğu karşılar; olay tavanı geçerlidir. Siper yeni
bir kare bayrağıdır (`Cell.Shelter`, plan parçası `siper`): odada girişin ve hedefin üç adım yakınına
birer çift, yan yana iki kare. Kapı, menfez, çıkış ve uyanma yeri siper olmaz. Makine aklı fırtına turunda siper dışını −1,5 puanlar.

**Önizleme.** Fırtına turu şeritte "FIRTINA" çipi, tahtada siper işareti ve "FIRTINA n" etiketi; birim uyarıları
Forecast'tan kendiliğinden gelir. Süzülme yetenek önizlemesinde ve makine niyetlerinde kopyada çalıştığı için ayrıca
kod istemez.

## 5. İmza makinesi: İtki dronu

| Alan | Değer |
|---|---|
| Kimlik / tür | `itki` / `thrust`; kısa harf "İ"; can 2, yürüyüş 2; uzaktan |
| Menzil | `facilityThrustRange` = 4 (duvar ve nesne keser; sis ve bulut nişanı keser) |
| Etki | Hattındaki ilk birimi bir kare uzağa iter. Ağırlıksızlıkta itilen süzülür ve dron da ters yöne bir kez geri teper (o da süzülür, çarparsa kendisi hasar alır). |
| Puan | Tampon ve Çapa gibi: ekip birimi 10 (+3 Teknisyen), cıvatalı 0, makine −4, öbürleri 2 |
| Önlem | Cıvatalı ayak bütün imza makineleri gibi işler: cıvatalı itki geri tepmez |

Neden itki: Tampon yakına koşup iter, Çapa uzaktan çeker; İtki uzaktan iter. Ağırlıksızlıkta tek itme odanın bir
ucundan öbürüne savurur; cıvata ve siper birlikte değer kazanır. Makinenin kendi dengesi botla ölçülmedi (açık iş).

## 6. Kayıt

`GameRecord.CurrentVersion` 22 → 23: `last_switch`'in sonucu, 12/12'nin bitirmemesi ve vardiyalık İFŞA eski kayıtları
başka oyuna döndürür. Yeni komut yok: final kanatları `liberation_raid` (a = `mars_n`) ile verilir.
Sonraki sürümler finalin kurallarını değiştirmedi: 24 karakter geliştirme, 25 tek odalı baskın, 26 Sedye ve yıkım önlemi.

## 7. Uygulama ve açık işler

**Kod:**
- Core:
  - `Simulation.Mars.cs`: `OpenMars`, `AlarmFrozen`, `AdvanceFinalExposure`.
  - `Simulation.Endings.cs`: `LastSwitchCheck`, `PullLastSwitch`.
  - `CampaignLiberation.cs`: Mars dalı, `IsCore`, kademe, alarm.
  - `Baskin.Orbit.cs`: siper, fırtına, işaretler.
  - `Baskin.cs`: `Push` süzülmesi, `Cell.Shelter`, `itki`.
  - `Baskin.Signatures.cs`: `thrust`, `Displace`.
  - `FacilityRoom.cs`: 13. yuva.
  - `Simulation.Siege.cs`: Mars kanatları da onarılır.
- Sunum:
  - `LastSwitchViewBuilder` ve `SiginakLastSwitch`: plaka, BAĞLANTI EMRİ, teleks.
  - `MarsText`: CRT, fiş, rapor, mührü kırık şalter.
  - `FinalReportBuilder`.
  - `SiginakMap`: haritada çizilmeyen cephe; figüre tık ya da bırakma fişi açar.
  - `RaidBoard3D`: `thrust`, `firtina`, `shelter`.
  - `FacilityMoveText`: ağırlıksızlıkta koşu darbesi.
  - Rehber metinleri.

**Testler:**
- Yeni ve güncellenen sınıflar:
  - `MarsFinalTests` (10), `FacilityOrbitTests` (24) ve `EndingTests` (şalter, final İFŞA'sı, tam harekât kaydı).
  - Masa testleri: `Rev3LastSwitchTests`, `KosFinalReportTests` ve öbürleri.
  - PlayMode `KosEndingsPlayTests` (6): BAĞLANTI EMRİ'nin damgası finali açar, oyun sürer.
- Kayıt sürümünü 23'e çeken testler güncellendi.
- 28 Kasım 2026 sonuçları:
  - Tam EditMode: 2323 testten 2320'si geçti; kalan 3 hata Mars'tan bağımsız, önceden bilinen hatalar.
  - PlayMode: `FacilityConditionPlayTests` 10/10, `KosEndingsPlayTests` 6/6, `PlanningTutorialPlayTests` ve kayıttan devam testleri yeşil.

**Açık işler:**
- Haritada Mars paftası yok: görev fişi Mars'ı haritada çizilmeyen ön cephe olarak açıyor.
- Final sürerken şalterin kolu inik kalmıyor; plaka finalin durumunu yazıyor.
- Mars'ın oda sesi (SoundBank sitesi) ve kendi kiti yok; varsayılan kit kullanılıyor.
- Denge ölçümü yapılmadı: ağırlıksızlıkta EMP, sabotaj ve İtki'nin dengesi, siperin yeterliliği ve finalin İFŞA saati ölçülmeli. Elde
  yalnız küçük bir duman koşusu var (19 Aralık 2026, 8 tur ve alarm 0): altı harekâtın altısı Mars'a çıktı, beşi kazandı
  ([Ek5-Y6 ölçümü](UI_Rev6/uygulama_ek5/raporlar/Y/Ek5-Y6_olcum.md)).

**Kapananlar:** İtki dronunun modeli geldi (`Desk/Prefabs/Rev6Ek4/Baskin/makine/itki_dronu.prefab`).
