# Corrigible — Yapay zeka geliştirici rehberi

Bu dosya, projeye devam edecek bir yapay zeka ajanının (ya da insan geliştiricinin) **ilk okuması gereken** belgedir.
Ayrıntılar `Docs/` altında; burada bağlam, değişmez kurallar ve en sık kullanılan komutlar var.

**Klasör düzeni (20 Aralık 2026'dan beri):** Unity projesi ve git deposu bu klasördür (`Corrigible/Corrigible`). `Docs` onun içinde değil,
**yanındadır** (`Corrigible/Docs`, buradan `../Docs/`) ve **git'te değildir**: silinen ya da üzerine yazılan belge git'ten geri gelmez,
değiştirmeden önce yedekle. Kod yorumlarındaki ve belgelerdeki `Docs/…` aynı klasörü anlatır; kodda yol `DocsPaths.Root`'tan kurulur.

## Proje bir bakışta

- **Oyun:** Tek oyunculu strateji. Bir yapay zekâ (YZ) dünyayı işgal etmiştir; oyuncu KYGA'nın son sığınağındaki komuta
  odasından direnişi yönetir: bölgeleri sektör sektör baskınlarla geri alır, sığınağı ayakta tutar. Oyunun adı
  iki dilde de **Corrigible** (23 Aralık 2026'dan beri; Türkçede "Son Şalter" denmez, oyundaki son şalter mekaniğinin adı aynı kalır).
  İlk hedef platform **Steam (PC)**.
- **Üç sahne:** `Desk/Scenes/Giris.unity` (menü: sığınağın kapısının dışı; vardiya kartı, ayarlar dolabı, son şalter;
  build'de ilk), `Desk/Scenes/DeskGame.unity` (Sığınak komuta odası: harita, sayaçlar, vardiya şalteri, kartlı vardiya panosu,
  kabul tezgâhı, CRT, ayarlar dolabı) ve `Scenes/Baskin.unity` (8×8 taktik baskın tahtası; DeskGame'in üstüne eklemeli yüklenir).
  DeskGame doğrudan açılınca menüsüz eski açılış çalışır. Başka oyun ya da deneme sahnesi yok.
- **Motor:** Unity **6000.3.12f1**, URP, **uGUI + TextMeshPro** (UI Toolkit DEĞİL), Input System.
- **Dil:** Oyun içi metinler, kod yorumları ve belgeler **Türkçe**. Kod tanımlayıcıları (sınıf, alan, metot) **İngilizce**.
  Simülasyondaki kimlikler (`"silme"`, `"kopya"`, `"loot"`, `"tek"`) Türkçe ya da kısa ASCII dizgilerdir; kayıt dosyaları
  onlara bağlı, değiştirme.
- **Tasarım dokümanı (GDD):** Claude Docs'ta tutuluyor (https://claude.ai/code/artifact/ea541028-8253-46b0-839e-897f1a7708b4).
  Uygulanmış hâlin güncel özeti `../Docs/OYUN-TASARIMI.md`; çelişki varsa **kod ve bu belge** geçerlidir.

## Belgeler

| Belge | İçerik |
|---|---|
| `../Docs/OYUN-TASARIMI.md` | Kurtuluş harekâtı, sektörler, baskın, sığınak, sayılar; kodda nerede oldukları |
| `../Docs/MIMARI.md` | Assembly'ler, simülasyon/sunum ayrımı, kayıt/replay, sahneler, prefab'lar, UI, ses, lokalizasyon |
| `../Docs/GELISTIRME.md` | Unity CLI ile çalışma, testler, oyunu ajan olarak denemek, sık yapılan işler, bilinen tuzaklar |
| `../Docs/DURUM.md` | Ne yapıldı, hangi kararlar neden alındı, açık işler |
| `../Docs/KABUL-OLAYLAR-VE-SONLAR-TASARIMI.md` | Aday seçimi, sığınak olayları ve yeni sonlar (ifşa, terk, son şalter, zaferin tonu): tasarım, Core tasarımı, testler ve bot ölçümü, uygulama aşamaları, geliştirici kararları (§11) |
| `../Docs/TESIS-BASKINLARI-TASARIMI.md` | Tesis baskınları (aşama 0–18 uygulandı; tesis oyunun tek baskın kipi; Ek 5'ten beri baskın tek oda; kayıt 27'den beri tur sınırı yok, üç telsiz istasyonu korunur; sahadaki sızmacı varsayılan açık; denge hedefleri §11.6'da). Tek odalı baskın, on iki imza makinesi, bina planı, hamleler ve ekipman, önlem defteri, kalıcı tahta, tek odalı savunma, Katar ve Yalpa, kişisel unvanlar ve sahadaki sızmacı. Uygulama ve geliştirici kararları §12 ve §14 |
| `../Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md` | Dışarıdan gelen belgeler (olay tutanağı, sunucu ödülü) önce kapı panosuna gelir, bırakılınca EVRAK'a iner (§A, uygulandı); VERITY dışındaki YZ'lerin mekân ve kural önerileri ve Mars finalinin şartı (§B, son liste B.9; robot kol, yürüyen yol, asansör, varil, döküm oluğu, su basmış bölme, kereste, soğuk koridor, istif ve Mars finali uygulandı) |
| `../Docs/ILK-SAATLER-PLANI.md` | Yazısız ilk saatler planı (25 Aralık 2026, onaylı): beş kural, vardiya vardiya keşif, beş aşama; hepsi uygulandı: 1 (odanın tek işareti), 2 (baskının tek işareti), 3 (sakin ilk oda), 4 (panonun dersleri, kapı sırası), 5 (ilk olay V.006, işaret sesleri); görünüş 26 Aralık 2026'da `UI_Rev6/SonSalter_IlkSaatler` paketinden geldi |
| `../Docs/OGRETICI-TASARIMI.md` | Öğretici **kaldırıldı** (22 Aralık 2026, geliştiricinin isteği): rehber, eğitim odası, İLK KEZ notları ve menüdeki REHBERLİ / REHBERSİZ seçimi yok; YENİ HAREKÂT doğrudan başlar. Belge yalnız kaldırma notu; ayrıntı `../Docs/DURUM.md` → "Öğretici kaldırıldı" |
| `../Docs/MARS-FINALI-TASARIMI.md` | Mars finali (28 Kasım 2026): son şalter 12/12'de açılır ve LODESTAR'ın yörünge istasyonunu açar (üç kanat, çekirdek), ağırlıksızlık ve güneş fırtınası (`yorunge`), İtki dronu, finalde İFŞA her vardiya +1; ÇEKİLME/TAHLİYE kalktı; kayıt 23 |
| `../Docs/UI_Rev6/BRIEF_rev6.md` | Claude Design brifi (24 Kasım 2026): menü, komuta odası ve baskın tahtasının bugünkü hâli, istenen tasarım, kısıtlar; ekleri `ekler/` |
| `../Docs/UI_Rev6/BRIEF_rev6_ek1_baskin_yerleri.md` | Brifin Ek 1'i (27 Kasım 2026): on üç baskın yeri ve kuralları (B.9), son şalterin finale bağlanması ve Mars finali; kesin olanlar ve ÖNERİ'ler ayrı |
| `../Docs/UI_Rev6/BRIEF_rev6_ek3_son_hal.md` | Brifin Ek 3'ü (28 Kasım 2026, Claude Design prompt'u): on iki yerin, Mars'ın (yer, kural, İtki dronu, final) ve son şalterin uygulanmış son hâli; Ek 1'in ÖNERİ'lerinin yerine geçer |
| `../Docs/UI_Rev6/uygulama_ek4/` | Ek 4 "tasarımın aynısı" (29 Kasım 2026'dan): Claude Design paketi `SonSalter_Rev6_Ek4/` (PROMPT_rev6_ek4.md, hedef kareler, çapalar), Unity kareleri `unity/`, aşama planları, günlükleri ve raporları `raporlar/<aşama>/` (E0–E4, E4C, E4D ve E6 temizliği bitti; E5'in kalanı Ek 5'le birleşti, bkz. `uygulama_ek5`) |
| `../Docs/UI_Rev6/uygulama_ek5/` | Ek 5 (11 Aralık 2026'dan): Claude Design paketi `SonSalter_Rev6_Ek5/` (PROMPT_rev6_ek5.md, hedef kareler, çapalar, sahne, GLB, dokular), Unity kareleri `unity/`, birleşik plan `raporlar/plan/E5_Ek5_plan.md`, aşama raporları ve günlükleri `raporlar/<A…I, Y, Z>/`. Tesis baskını tek oda, kayıt 26 |
| `../Docs/UI_Siginak_Rev3/IMPLEMENTATION_MAP.md` | Revizyon 3 (model paketi, token 1.3): güncel eşleme, kararlar, açık sorular, aşama sonuçları ve günlük |
| `../Docs/UI_Siginak_Rev3/A10_DOGRULAMA.md` | Aşama 10 kanıtı: dil ve punto ölçümleri, gölge atlası ve kare süresi, T1 temizliği |
| `../Docs/UI_Siginak_Rev3/IMPLEMENTATION_MAP_A9.md` | Haritanın Aşama 9 sonundaki tam metni (son hâl sadeleşmeden önceki kopya) |
| `../Docs/UI_Siginak_Rev2/IMPLEMENTATION_MAP.md` | Revizyon 2 (S1–S8): önceki tur; eşleme, görsel farklar ve günlük (oda primitifleri Revizyon 3 Aşama 2'de modellere geçti) |
| `../Docs/UI_Siginak/IMPLEMENTATION_MAP.md` | İlk tur (K1–K7) eşlemesi, poz/kamera ayrıntısı ve günlüğü |

## Baskın ve pano kuralları (kayıt 28, 21 Aralık 2026)

- **Roller yok (kayıt 28).** Teknisyen, EMP uzmanı ve Analist kalktı. Panoda tek başlık BASKIN KADROSU; kadro üç cep (`PlanningBoardData.FieldJobs`
  `tek/emp/ana` artık yalnız cep kimliği), 3 kişi şart, kit şart değil. Baskında kadro tek birim türüdür (`Baskin.FieldType = "saha"`); tahtada kişinin
  figürü, kartta adının baş harfi (`Baskin.UnitInitial`), seçim tuşu cep sırası 1–3 (`Baskin.UnitKey`).
- **Yetenek taşınan kitten gelir** (`Baskin.AbilitiesOf`, `PlanningBoardData.KitAbility`): `kit_tek` **Levye** → Sabotaj, `kit_emp` **EMP kiti** → EMP
  atışı, `kit_ana` **Kanca** → Kanca (hedefi kullananın yanına kadar çeker). Kişi en çok üç eşya taşır (`MaxItems`), aynı türden ikisini ve iki
  yardımcı ekipmanı taşımaz. İkmal görevinde kasanın bitişiğindeki herkes İkmal alma ile kasayı açar; menfezden herkes geçer (köpek geçmez). EMP hücresi 25 Aralık 2026'da kalktı: panoda `emp_cell` emri olan kayıt yüklenmez (`SaveStore.RetiredRecipes`). T/E/A ustalıkları tek SAHA ustalığı (`FieldSubject`).
- **Kapı otomatik çıkarmaz (22 Aralık 2026).** Kaçışta kapı karesine gelen kişi kapıda durur; kişi kartının en üstündeki Çık satırıyla
  (`Baskin.CanEnterGate`, `EnterGate`, `RaidViewModel.ExitRow`) çıkar. Taşıyan gövdeyle kapıda durur, Çık ikisini çıkarır; köpek de Çık ile
  çıkar. Kapıda çıkmayan varken EMRİ İLET onay ister. Menfez ucuna yürüyen, yeteneğini kullanmadıkça aynı tur geçer (`Unit.VentStep`). Saldırıda
  boş uyanma karesinde doğacak robotun kırmızı hayaleti durur (`RaidBoard3D.WakeGhosts`). Test botu kapıya varınca hemen çıkar (`RaidBot.GateOnArrival`).
- **Baskında tuş göstergesi yok** (`RaidKeyCaps`): tuşlar çalışır ama kartta, düğmede ve metinlerde tuş adı yazmaz. Tek ayrık şekil EMRİ İLET'in
  yanındaki Enter simgesidir (26 Aralık 2026 tasarımı; yazı değil).
- **Fon yok (23 Aralık 2026).** Fon mekaniği kalktı: baskın bedelsiz (görev fişinin BEDEL'i "1 vardiya"), fon ödülü ve vardiya geliri yok,
  `WorldState.Fon` ve fon defteri silindi; kayıt sürümü 28'de kaldı.
- **Duvara çarpan robot duvarı çatlatır (23 Aralık 2026).** İtilip ya da kayıp düz duvara çarpan robot (makine ya da tutsak; Yalpa dahil)
  duvara bir vuruş işletir (`Baskin.SlamWall`): ilki çatlatır, ikincisi yıkar. Ekip, köpek, aygıt, tahta kenarı ve dayanıklı duvar sayılmaz.
- **Duvarın üç hâli (23 Aralık 2026, yalnız görünüş).** Her bölge duvarı sağlam, ilk darbede `_hasarli`, yıkılınca türünün `_yikik`'i
  (`RaidRoomKit.WallModel`, `SpawnBroken`); hâl Core'dan okunur, tür baskın kurulurken donar, köprü yalnız iki sağlam duvar arasında.
  Ayrıntı `../Docs/UI_Rev6/SonSalter_DuvarHasari/rapor.md`.
- **Baskına giriş geçişi (23 Aralık 2026, yalnız sunum).** HAT AÇILIYOR'dan sonra telsiz raporu, tahta çizimi, tarama ve büyüme oynar
  (`SiginakCrt.Reveal`, `SiginakCrtReveal`); sahne bu sırada etkinleşmeden yüklenir (`RaidLauncher.HookedLoad`). Rapor sayfalı (24 Aralık
  2026): açılış üstte kalır; sayfa 1 her makine türü, sayfa 2 her istasyon, sayfa 3 kasa ya da sunucu birer satır; yeni sayfa öncekini siler.
  Her satırdan sonra 0,5 sn beklenir (25 Aralık 2026; önce 1); satırın makinesi, istasyonu ya da hedefi o satır yazılınca belirir. Geçiş ~12 sn
  (`CrtRevealSchedule`, `CrtRevealData.Pages`; `CrtRevealTimeline`'ın anları çizelge anı, rapor uzarken `Hold`'da bekler). Oynarken
  `RaidIntro.Playing` baskın girdisini ve HUD'u kapatır: baskına giren PlayMode testi `!RaidIntro.Playing`'i bekler (40 sn).
  Uzun kareler kımıldamayan ekrana düşer (donma düzeltmesi): HAT yükleme başlarken tüpü kapalı tutar ve sonunda oturur, `Reveal` durgun HAT'ın altında ısınır, devirde donmuş
  katman bekler. Beklemelerin toplamı en çok 3 sn (`CrtRevealTests`). DeskGame parça kütüphanesini `RaidAssetPreload` ile tutar (menüye
  koyma). Menü DeskGame'i ekran kararınca yükler; masanın açılışı ilk ağır kareler geçince başlar (`OpeningSequence.Settling`, kayıttan
  devamda örtü o ana dek: `EntranceVeil.Hold`). Ayrıntı `../Docs/UI_Rev6/SonSalter_BaskinGecisi/rapor.md`.
- **Telsiz kutusu (24 Aralık 2026, yalnız sunum).** Baskında alt ortada tek kutu (`RadioCaption.prefab`, `RadioCaptionView`, `RadioQueue`):
  emir turuncu, ekip yeşil, makine kırmızı (kırmızı yalnız makinede); ışın tutmaz, altındaki kare tıklanır. Satırlar `RaidRadioText`, ekibin
  haberi `RaidRadioNews` (§6 öncelik), bağlantılar `RaidDataSource`'ta. EMRİ İLET'ten sonra ilk makineye 0,8 sn (`hud.ek5.radio.time.leadS`,
  hızlı kipte yok); makine evresinde kutu kapanıp açılmaz, sol alttaki saha günlüğü kapalı başlar (L açar). Dönüşte satır kamera geri
  çekilirken komuta odasındaki kutuda (`RadioHandoff`, `SiginakCrt.Depart`), teleks şeridi kutuyla söner. Sesler satır ekrana gelince
  (`Spoken`). Ayrıntı `../Docs/UI_Rev6/uygulama_telsiz/rapor.md`.
- **Menfez bir duvarın iki yanındadır (24 Aralık 2026).** Çiftin iki ucu bir duvar karesinin karşılıklı iki yanındaki zemin kareleridir
  (`Baskin.PlaceVents`, `FacilityRoom.VentWall`): menfez duvarın öbür yanına geçirir, odanın uzak bir yerine değil; duvarın çevresinden
  dolaşma en az `FacilityMaps.VentMinDetour` (6) adım. Geçiş kuralı aynı. Üretici sürümü o gün 17'ydi (bugün 18, aşağıda).
- **Düşen taşınır (25 Aralık 2026).** Sürükleme (`surukle`) yok. `Baskin.ActCarry` (`tasi`): yanındaki ya da karesindeki yatanı sırtlar, yetenek
  yerine geçer; gövde taşıyanın karesindedir (`Unit.Carry`, `CarrierOf`). Taşıyan yalnız yürür (`CarryRange` = yürüyüş − 1, en az 1) ve
  `Baskin.ActDrop` (`birak`, bedelsiz; yürümeden bırakan yine yürür, `Unit.WalkKept`) ile bırakır; kapıda Çık ikisini çıkarır. Taşıyan düşerse gövde o karede yatar.
- **Donanım ve büyük sandık yok (25 Aralık 2026).** Sigorta panosu, çağrı anteni, soğutma vanası ve "Büyük sandığı aç" kalktı; iki kişilik iş
  yalnız ağır kepenktir. Üretici sürümü 18, tesis izi `f18` (saha kapalıyken `f8s18`); kayıt sürümü 28'de kaldı, izi `f17` olan kayıt
  yüklenmez (`.map.backup`).
- **Baskın canlandırmaları (25 Aralık 2026, yalnız sunum).** Uzaktan her saldırının uçan parçası vardır, bitişik saldırı o kareye atılıp döner,
  vurulan sarsılır; saldırı sürerken o makinenin nişan hattı gizlenir (`RaidIntentLayer.Arrow.Hide`); kancanın halatı uzar ve çeker (`RaidBoard3D.Strikes`, `RaidShotStyle`).
  Patlama, ateş, duman, buz, kubbe ve EMP'yi 26 Aralık'tan beri `RaidFxKit` çizer (aşağıda). Baskında ekrana gelen her telsiz satırı
  `SoundBank.raidVoices`'tan (`Assets/RadioSounds`) rastgele bir klip çalar (`Sfx.RadioVoice`); arka plan sesi yine yok. Bulutun tavan memesi
  çizilmez, zemin işareti kalır.
- **İnsan figürleri (25 Aralık 2026, yalnız görünüş).** Tahtada harf taşı yok: kadro kişisi, adsız uzman ve taraf değiştiren kişi kendi başı, elinde
  kiti ve hâlini anlatan duruşuyla çizilir (`RaidFigure`, `Rev3Raid/Pawn_Figur.prefab`, `Settings/RaidFigureSet.asset`). Duruş, yük, sargı ve eldeki
  kit her eşitlemede durumdan okunur (`RaidFigure.Read`), kendi sayacı yoktur. Köpeğin iki duruşu `RaidPoseSwap`. Kadroya kişi eklenirse
  `kadro_figur.json` ve baş modeli de gerekir; ardından **Corrigible > Rev6 > Figür takımını kur**. Ayrıntı
  `../Docs/UI_Rev6/SonSalter_InsanFigurleri/rapor.md`.
- **Hamle penceresi (25 Aralık 2026, yalnız sunum).** Kişi kartında üstünde durulan hamlenin canlandırmalı penceresi
  (`RaidMovePopupView`, `RaidMoveInfoText`, `Settings/RaidMoveClips.asset`). Yeni hamle ya da değişen figür: Baskin.unity tek başına Play'de,
  **Corrigible > Baskın > Hamle canlandırmalarını çek**.
  Baskının arka planı düz siyahtır: 25 Aralık'ta eklenen yeşil parazit ertesi gün geliştiricinin isteğiyle kalktı, geri ekleme.
  Tarif defterinin her sayfası ne işe yaradığını ve nasıl kullanıldığını yazar (`RecipeGuideText`): kural değişirse metni de güncelle.
- **Baskının yeni görünüşü (26 Aralık 2026, yalnız sunum; Core, kural ve kayıt aynı).** Koyu pafta (#7F898D), 17 yeni makine ve dolap modeli, tek
  efekt takımı, dokulu zemin işaretleri, şerit niyet okları, düz koyu paneller. Ayrıntı `../Docs/UI_Rev6/SonSalter_BaskinYenileme/rapor.md`.
  - **Efekt:** `RaidFxKit` (`RaidFx.shader`, `Settings/RaidFxAssets.asset`, yaprak tablosu `yapraklar.json`); hangi hamlede ne çizileceği `RaidBoard3D.Fx.cs`
    ve `RaidBoard3D.Strikes.cs`'te. Süren sis ve buz her eşitlemede durumdan kurulur, `Clear` hepsini kaldırır; efekt vurulan karelerin dışına taşmaz.
  - **Yeni bölge duvarı ya da kural nesnesi** zemine en az 2:1 durmalı: kitin çarpanı `board.kitTint` ↔ `Kit_<bölge>.asset` (`RaidWallTint`; malzemeye yazma,
    duvar malzemeleri bölgeler arasında ortak).
  - **Paneller:** yüzey `SteelPanelGraphic` (düz koyu, solda 5 px anlam çizgisi), simgeler `Settings/RaidIconLibrary.asset`, makine resimleri
    `Settings/RaidThumbLibrary.asset`. Yeni hamle simge, yeni makine resim ve tek satırlık açıklama (`RaidInspectText.Brief`) ister; testler arar.
  - **Tahta etiketi** yalnız can kareleri ve sıra kutusudur; harf ve tür simgesi yok, üstünde durulunca ya da vurulunca görünür.
- **Odanın tek işareti (25 Aralık 2026, yalnız sunum; `../Docs/ILK-SAATLER-PLANI.md`, aşama 1).** Boş anda yalnız sıradaki işin nesnesi yanar, 20 sn'de kımıldar, 45 sn'de teleks
  tek cümle basar (`DeskJobFinder`, `CueClock`, `SiginakCue`; `deskCue.*`). Kapı, EVRAK ya da kuşatma lambası yanarken işaret yok; iki kez yapılan iş geç yanar. Yönerge yazma,
  hiçbir şeyi kilitleme. Yeni oyuncu işi eklersen `DeskJobFinder`'a da ekle (`DeskCuePlayTests` sekiz vardiyada tek işareti sınar).
- **Baskının tek işareti (25 Aralık 2026, yalnız sunum; aynı plan, aşama 2).** İlk kişi seçili gelir; sıradaki iş (düşen arkadaş, kasa, hedef, kapı, sıradaki kişi, EMRİ İLET) yanar,
  40 sn'de kımıldar, 90 sn'de ekip telsizden tek cümle söyler (`RaidJobFinder`, `RaidCue`; `hud.ek5.cue.*`). EMRİ İLET yalnız işi kalan kişi için onay ister (`RaidJobFinder.HasWork`);
  yerde biri varken son kişinin Çık'ı da. Yeni hamle ya da görev eklersen `RaidJobFinder`'a da ekle (`RaidCueTests`, `RaidCuePlayTests`).
  26 Aralık: ilk baskın üçer saniyelik, onaysız üç adımla açılır (`RaidCue.Tour`, `RaidGuidePopupView`, `hud.ek5.tour`); sonra her tür işaret baskında toplam 3 sn yanar.
- **Pusu kitle vurur (26 Aralık 2026).** Yönü ve hattı yok: kitin normal menziline giren makineye makine evresinde o kit vurur (`FireAmbush`). Kurmak bedava; vurursa kit sonraki tur
  kullanılmış sayılır (`Unit.Fired`). Yeni yetenek eklersen `AmbushTiles` ile `Targets` aynı menzili vermeli; canlandırması kite göredir (`pusu_<kit>`).
- **Sakin ilk oda (25 Aralık 2026; aynı plan, aşama 3).** `GameController.NewGame()` tohumu `CalmSeeds`'ten (256 ölçülmüş tohum) alır: ilk odanın yolu kısa, ilk turda az nişan, ilk aday
  grubu V.005'te. Verilen tohum ve kayıtlar değişmez. Oda, baskın kuralı ya da denge değişince `CalmSeedTests` kırılırsa havuzu `CalmSeedTests.Generate` ile yeniden üret. Kayda tohumla
  bağlanan yeni bir dosya eklersen `SaveStore.SeedsOnDisk`'e de yaz.
- **Panonun dersleri ve kapı sırası (25 Aralık 2026, yalnız sunum; aynı plan, aşama 4).** Zırh, Gözetim ve Gelişim ihtiyaç doğunca panoda yanar (`DeskJobFinder.Lesson`, `BoardCue`,
  `CueFrame`); yanıtsız kalan ders o vardiya, iki kez yapılan ders hiç çıkmaz. Kapıda çekmece, satır, KARAR ve çekmecenin kolu sırayla çağrılır. Çekmecede tek belge durur: olay ödülden
  önce (`SiginakServerReward.EventFirst`). `CueSpot` sayıları sahnede saklıdır, yenisini yalnız sona ekle. Teleks cümlesi en çok 52 (İngilizce 56) karakter.
- **İlk olay V.006 ve işaret sesleri (25 Aralık 2026; aynı plan, aşama 5).** `Balance.eventFirstDay` yeni harekâtın ilk olağan olayını V.006'dan önce açmaz: değer yalnız `BalanceConfig.asset`'te 5,
  C# varsayılanı 0 kalır (alansız eski kayıt aynı oynansın). İşaretin sesi `CueSound`'dan, çarpanı temadan (`deskCue.sound.*`, `hud.ek5.cue.sound.*`); klip değişirse çarpanı ayarla
  (`CueSoundTests`). Yeni işi ya da dersi `NewCampaign_FollowingTheCue_MeetsThePlansCalendar`'la sına.
- **Belge çekmecesi (25 Aralık 2026, yalnız sunum).** Kapalı kutu, buzlu cam, mille bağlı kol (`belge_cekmecesi.prefab`). Tek hareket tablanındır: kol ve kapak
  `PassDrawer.Advance`'ta ondan hesaplanır, onlara ayrı canlandırma ekleme. Kola tık ile öne tık aynıdır (`SiginakPassDrawer.Toggle`); karardan sonra kamera K8D'de kalır
  (`DocReadFocus.Sync`). Değerler `admission.docDrawer.*`; ele alınan kâğıtta çekmecenin ışığı söner
  (`belge_cekmecesi_isigi.png`: ışık değişirse `Tools/ek4/cekmece_isigi_olc.cs.txt` ile yeniden ölç). Ayrıntı `../Docs/UI_Rev6/SonSalter_BelgeCekmecesi/rapor.md`.
- **Ses (24 Aralık 2026).** Komuta odasında ve baskında tek müzik çalar: `SoundBank.gameMusic` (parçayı geliştirici Inspector'da seçer, testler adını sınamaz; `gameMusicVolume`),
  filtresiz, baskında kısılmadan (`AudioDirector`: Music ve Grit iki döngü kaynağı; Grit baskında susar). Baskında arka plan sesi yok:
  telsiz hışırtısı, bina uğultusu ve bölge yatakları (`LoopCue`, `Sfx.RaidSite`, `SoundBank.sites`) kalktı; yeniden ekleme.
- **Kabulde kapı açılmaz (24 Aralık 2026).** KABUL'den sonra kamera kapıya dönmez, çark ve kanat oynamaz, açılma ve kapanma sesi çalmaz;
  karar dizisi istasyonun dizisidir (`SiginakAdmission.StartSequence`, `AdmissionStation.PlayDecision`). Vuruş, lamba, tezgâh ve damgalar aynı.
- **Baskının tur sınırı yoktur.** Odada üç telsiz istasyonu durur (`Core/Baskin.Stations.cs`, kimliği eski sivil sunucununki: `civ`). Üçü de
  yıkılınca ya da ekibin hepsi düşünce baskın kaybedilir. Savunma, üç dalganın makineleri düşünce kazanılır.
- **Makineler yalnız ekibe ve istasyonlara nişan alır** (`Core/Baskin.Targets.cs`); ulaşamayan makine gidebildiği yere kadar yürür ve bekler.
  **Hedefi kaçan makine önündekine vurur (24 Aralık 2026):** itilen makine gibi aynı yönde karşısına çıkana saldırır (uzaktaki birim, nesne,
  duvar; hat boşsa boşa), `Baskin.Ahead`; ateşi yalnız çevresi boş Patlayan, önünde kare olmayan ve sızmacı tutar. Kayıt sürümü 28'de kaldı.
- **Vardiya panosu kilitlenmez**; kapanış planı yeniden denetler. Karakterlerin HAREKET'i en az 3 (`Balance.boardMinFieldMove`).
- **Portreler** `Desk/Data/Rev3/portreler.json` eşlemesinden basılır (**Corrigible > Portreler > Yeniden bas**).

## Değişmez kurallar

1. **Simülasyon deterministiktir; kayıt bunun üstüne kurulu.** Aynı tohum + aynı komutlar = aynı oyun. Kayıt dosyası
   yalnız tohum, denge değerleri ve komut geçmişidir; devam ederken oyun yeniden oynatılır. Bu yüzden rastgelelik yalnız
   `S.Rng` (mulberry32) ve RNG tüketen satırların sırası anlamlıdır. Var olan bir komutun sonucunu ya da RNG sırasını
   değiştirirsen eski kayıtlar başka oyuna döner: `GameRecord.CurrentVersion`'ı artır (eski kayıt yüklenmez) ve
   `LiberationCampaignTests`'in kayıt testlerini güncelle. Taktik tahta (`Core/Baskin.cs`) kendi tohumuyla çalışır;
   motorun altın imzaları örnek tahta (`Baskin.Create`, kampanyada kullanılmaz) üzerinde `RaidEngineTests`'te kilitli.
2. **Core motordan bağımsızdır.** `Corrigible.Core` asmdef'i `noEngineReferences: true`. Orada `UnityEngine` kullanma,
   `System.Random`/`DateTime`/`float` kullanma: tüm sayılar `double`, yuvarlama `Js.Round`, rastgelelik yalnızca `S.Rng`.
3. **Sunum simülasyonu okur, değiştirmez.** Oda, harita ve raporlar `WorldState`'i ve `Simulation`'ın türetilmiş
   değerlerini (`Occupation`, `LiberationFrontier`, `NextLiberationSector`…) okur; hiçbir görünüm durumu doğrudan yazmaz.
   Simülasyon hiçbir kararı metne göre vermez.
4. **Simülasyonu yalnızca komutlar değiştirir.** Oyuncu eylemleri `LiberationDeskView` → `GameController` →
   `Simulation` public metotları (`StartLiberationRaid`, `ResolveRaid`, `SelectLiberationRegion`, `ShelterUpgrade`,
   `ShelterAssign`; panoda `AssignResident`, `DevelopResident` (kayıt 24, `board_develop`) …) üzerinden gider; vardiya `GameController.AdvanceShift` → `Simulation.Step` ile biter (kartlı oyunda pano komutları `GameController.ExecuteBoardCommand`, vardiya `PrintBoardShift` → `FileBoardShift`;
   kapı, olay ve son: `ChooseCandidate`, `PassCandidates`, `DecideShelterEvent`, `PullLastSwitch`; tesis baskını
   tek odadır, bitince `AdvanceRaidRoom` (kayıtta `raid_room`, saldırıda baskın başına bir kez; kayıt 26); tesisin sunucu ödülü: `ExecuteBoardCommand(s => s.ChooseServerReward(…))`, kayıtta
   `server_reward`; kuşatmanın kararı: `GameController.DefendSector`/`YieldSector` → `Simulation.DefendSector`/`YieldSector`, kayıtta
   `siege_defend`/`siege_yield`). Her başarılı
   komut `Rec(...)` ile `GameRecord`'a yazılır. Yeni oyuncu eylemi eklersen `Rec(...)` ile kaydet ve `Replay.Restore`'a
   karşılığını ekle; yoksa kayıttan devam bozulur.
5. **Sahne ve prefab'lar asıl kaynaktır.** Oda ve UI hiyerarşisi `DeskGame.unity`, `Baskin.unity` ve `Desk/Prefabs`
   içinde durur. Bileşenler birbirine **`[SerializeField]` referanslarla** bağlanır; obje adıyla arama (`Find("...")`)
   yapılmaz. Sahneyi sıfırdan üreten kalıcı bir kurucu YOK (bilinçli karar, bkz. `../Docs/DURUM.md`). Sahneyi koddan
   değiştirmen gerekirse tek seferlik bir editör script'i yaz, çalıştır, sil.
6. **Her MonoBehaviour/ScriptableObject kendi dosyasında, dosya adı = sınıf adı.** Aksi hâlde sahne kaydedilince
   bileşen "Missing Script" olur (bu projede yaşandı).
7. **Denge değerleri koda gömülmez.** `Balance` (C#) içinde durur; oyunda `Settings/BalanceConfig.asset` üzerinden
   düzenlenir. Renk ve ölçüler tema asset'lerinde (`Desk/Resources/SiginakTheme`, `SadeTheme`, `RaidTheme`,
   `DeskTheme`; kaynakları `Desk/Data/*/tokens_*.json`, `Desk/Data/Sade/raid_tokens.json` ve `../Docs/UI_C/spec/tokens.json`), sesler `Settings/SoundBank.asset`'te.
8. **Değişiklikten sonra doğrula:** derle (yeni hata yok), EditMode testleri **boş sahne açıkken** geç, oyunda gerçekten
   dene (bkz. `../Docs/GELISTIRME.md` → "Oyunu ajan olarak test etmek").
9. **Oyuncuya görünen her metin çevrilir (Türkçe + İngilizce).** Kodda metin Türkçe yazılır ve `Loc` ile sarılır:
   `Loc.T("...")` düz metin, `Loc.F("... {0} ...", x)` biçimli metin (asla `$"..."` ya da `+` ile birleştirme), statik
   tablolarda `Loc.N("...")` ve gösterirken `Loc.T(değer)`. İlk argüman dizgi sabiti olmalı. Sahne ve prefab'daki sabit
   yazılar `DeskLocText` bileşeniyle çevrilir. Metin ekledikten sonra **Corrigible > Lokalizasyon > Çeviri tablosunu
   güncelle** ve `Resources/Localization/strings.txt`'te İngilizcesini yaz; `LocalizationTests` eksik çeviride kırılır.
   Ayrıntı: `../Docs/MIMARI.md` → Lokalizasyon.
10. **Git:** Kullanıcı istemedikçe commit/push yapma. Varsayılan dal `main`. `../Docs` git dışındadır; oraya `git` komutu işlemez.

## Hızlı komutlar

Unity Editor açıkken `unity` CLI'si (Pipeline paketi `com.unity.pipeline`) ile sürülür. Her çağrıya
`--caller plugin --skill unity-cli` ekle. Proje kökü: bu dosyanın bulunduğu klasör. Kısayollar için
`source Tools/unity-helpers.sh` (`ueval`, `ucompile`, `utest`, `uptest`, `uplay`, `ustop`, `ushot`, `uerrors`).

```bash
unity command recompile --caller plugin --skill unity-cli                 # derle
unity command console --caller plugin --skill unity-cli --format json      # konsol (hataları zaman damgasıyla süz)
unity command run_tests --caller plugin --skill unity-cli --format json    # EditMode testleri (önce boş sahne aç)
unity command editor_play --caller plugin --skill unity-cli                # Play
unity command eval --caller plugin --skill unity-cli --code 'return Corrigible.EditorTools.CorrigibleDebug.Capture("Temp/shot.png");'
```

Ayrıntılar ve tuzaklar (`recompile_status` güvenilmez, domain reload sırasında `run_tests` zaman aşımı, testlerin açık
sahneyi kirletmesi vb.): `../Docs/GELISTIRME.md`.
