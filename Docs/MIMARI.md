# Mimari

## Tesis baskını hangi katmandan geçer?

| Sorumluluk | Güncel kaynak |
|---|---|
| Emir, pafta ve yeniden oynatma | `Simulation.Facility` emri açar, `FacilityMaps` ve `FacilityRoom` deterministik kurulumu verir, `RaidChain` baskının tek odasını ve raporunu yürütür (Ek 5). `AdvanceRaidRoom` raporu baskın başına bir kez kaydeder. `Replay.Restore` komutları yeniden yürütür. Dosya sürümü 26, üretilmiş harita g5, tesis izi saha açık f16 / kapalı f8s16 (`FacilityMaps.GeneratorVersion` 16). |
| Tahta | `Baskin.Actions/Gear/Counters/Conditions/Signatures/Infiltrators` hamle, araç, önlem, şart, niyet ve taraf değiştirmeyi çözer. `FacilityMarks` odanın kalıcı izlerini, `FacilityTitles` kişilerin iş ve unvanını tutar. |
| Sığınak ve savunma | `FacilityGear` tarif ve takım kazanımlarını, `FacilityCounters` öğrenme ve cevapları tanımlar. `Simulation.Siege` kuşatma kararı, `Baskin.Defense` dalga ve röle içindir. |
| Görünüm | Görev fişi ve bina planı emir öncesini, `LiveRaidDataSource` ve `RaidDataSource` aktif paftayı tahtaya aktarır. `SiginakTutorial` mevcut adımı `PlanningTutorialFlow.BodyText` ile çevirir. Notun açılması komut üretmez. |
| Ölçüm | `Camp8` gerçek Core'u, `CampaignBot` ve `RaidBot` sığınak ve tahtayı çalıştırır. `tesis17.txt` koşulları, `ozet.py --tesis/--esli` görev paydaları ve eşli farkları tanımlar. R saldırı, S savunma, C harekât sonudur. |

Tesis baskını oyunun tek baskın kipidir (kayıt 21; ana anahtar `raidFacilityEnabled` ve eski tek tahta yolu kaldırıldı). Alt seçenekler `facilityCountermeasures`, `facilityMarks`, `facilityDefenseEnabled`, `facilityKatar`, `facilityYalpa`, `facilitySignatureMachines`, `facilityTitlesEnabled` ve `infiltratorFieldEnabled`; hepsinin C# varsayılanı açık. `facilityStretcherAlways`, `facilityTallyAmbush` ve `facilityLastBreathDies` deneysel kural seçenekleridir. Rehber ve ölçüm aracı değişikliği sürümü yükseltmez.

## Klasörler

```
Corrigible/                          (Unity proje kökü, git deposu)
├─ AGENTS.md, CLAUDE.md              yapay zeka ajanları için giriş
├─ Docs/                             bu belgeler; UI_Siginak (oda tasarımı, ilk tur), UI_Siginak_Rev2 (Revizyon 2: önceki tur eşlemesi,
│                                    S1–S9 panoları, görüntü seti), UI_Siginak_Rev3 (Revizyon 3 + ek 11-05: model paketi,
│                                    token 1.3, IMPLEMENTATION_MAP: güncel eşleme), UI_Sade ve UI_C (masa/baskın arayüzü
│                                    kökenleri), SonSalter_Baskin_Paketi (baskın görsel referansı), UI_Rev6 (Claude Design
│                                    brifleri ve Rev6 raporları; uygulama_ek4/ ve uygulama_ek5/: paketler, Unity kareleri, aşama
│                                    raporları)
├─ Tools/unity-helpers.sh            Unity CLI kısayolları
├─ Tools/ek4/, ek4-python,           Ek 4 ölçümü: menu_glb.py (menü GLB'lerinden doku ve malzeme tablosu), hover_golge.py,
│  ek4_karsilastir.sh                fark_haritasi.py, yazi_olc.py (paketteki aracın düzeltilmiş kopyası); E2: k1_yerlesim.py,
│                                    k1_yazi.py, m3_maske.py, tus_simge.py, plaka_golge.py; Python Tools/.venv'den (git dışı),
│                                    ek4_karsilastir.sh kare karşılaştırması; baskın GLB'leri baskin_glb.py, moloz_renk.py
├─ Tools/ek5/, ek5_karsilastir.sh    Ek 5: etiket_doku.py (tahta etiketleri, KURALLAR lejantı), isaret_vent.py (menfez), capa_say.py,
│                                    ek5_karsilastir.sh (Ek 5 kartlarının karşılaştırması)
├─ Tools/Audio/                      yer tutucu ses üreticileri: raid_site_audio.py (9 yatak, 22 olay sesi), cabinet_audio.py (dolap, menü),
│                                    rev3_placeholder_audio.py (Revizyon 3'ün 42 ipucu)
└─ Assets/Corrigible/
   ├─ Core/                          saf C# simülasyon (asmdef Corrigible.Core, motor referansı yok)
   ├─ Game/                          GameController, BalanceConfig, platform; Audio/, Localization/, Raid/ (3B baskın tahtası)
   ├─ Desk/                          komuta odası ve ekran kâğıtları
   │  ├─ Scripts/Runtime/            asmdef Corrigible.Desk: Siginak/ (oda bileşenleri, vardiya ve operasyon raporu),
   │  │                              PlanningBoard/ (kart, cep ve görünüm), Settings/ (ayarlar dolabı),
   │  │                              Entrance/ (menü sahnesi), Raid/ (baskın HUD'u),
   │  │                              Sade/Map/ (kâğıt harita), Components/,
   │  │                              Theme/, Core/, Rev3/ (model prefab'ının kökü, parça sürücüsü, yazı yuvası,
   │  │                              malzeme kitaplığı)
   │  ├─ Scripts/Bridge/             asmdef Corrigible.Desk.Bridge: oyunu sunuma bağlar (Siginak/ bağlayıcılar, Entrance/
   │  │                              menü sahnesi, SimDesk*, baskın veri kaynağı)
   │  ├─ Scripts/Editor/             varlık hattı (Import/), oda araçları (Siginak/), bina kiti araçları (Raid/),
   │  │                              Revizyon 3 model hattı (Rev3/)
   │  ├─ Scenes/Giris.unity          menü sahnesi: kapısız sahanlık (Rev6 Aşama 2; build listesinde ilk)
   │  ├─ Scenes/DeskGame.unity       oyunun sahnesi (build listesinde ikinci)
   │  ├─ Prefabs/                    Siginak/ (SettingsCabinet: ayarlar dolabı),
   │  │                              Sade/Raid/ (baskın HUD, kart, panel, etiket prefab'ları), Rev3/<aile>/ (102 model),
   │  │                              Rev3Board/ (pano kartları), Rev3Raid/ (baskının duvar ve nesne parçaları),
   │  │                              Rev6Ek4/ (GLB varyantları: Menu/, Oda/, Salter/, Baskin/<TESİS>/)
   │  ├─ Resources/                  temalar (DeskTheme, SadeTheme, RaidTheme, SiginakTheme), DeskSprites, fontlar
   │  ├─ Data/                       tema kaynakları (tokens_*.json), harita ekip noktaları, stil sayfası
   │  ├─ Art/, Fonts/                sprite'lar, atlaslar, dokular, modeller, malzemeler (Rev3/: OBJ kopyaları ve
   │  │                              malzeme kitaplığı; Rev6/Ek4/: Rev6Son, çerezler, ortam haritası, menü GLB'leri, malzeme
   │  │                              ve dokuları, Oda/: odanın e2_* malzeme kopyaları, mesh'leri, pano çerezi, Baskin/:
   │  │                              baskın GLB'leri; Rev6/Ek5/: Baskin/ (baskının ortamı, malzemeleri, dokuları, HUD
   │  │                              shader'ları), Siginak/ (K4 panosunun kâğıtları ve shader'ları)); font dosyaları
   │  │                              ve lisansları
   │  └─ Tests/EditMode/             asmdef Corrigible.Desk.Tests
   ├─ Scenes/Baskin.unity            taktik baskın; DeskGame'in üstüne eklemeli yüklenir
   ├─ Prefabs/Raid/                  3B baskın parçaları (karo, duvar, kanal, dolaplar, olay nesneleri, birimler; Kits/ gedik molozları)
   ├─ Art/Raid/                      baskın malzemeleri, dokuları, mesh'leri; Kits/<bölge>/ bina kitlerinin dokuları ve malzemeleri
   ├─ Audio/Placeholder/             yer tutucu sesler (SoundBank'a bağlı olanlar)
   ├─ Settings/                      BalanceConfig, RaidPieceLibrary, SoundBank; Kits/ (bina kitleri, Kit_<bölge>.asset)
   ├─ Resources/Localization/        strings.txt (çeviri tablosu, tr → en)
   ├─ Editor/                        CorrigibleDebug, LocalizationTool
   ├─ Tests/EditMode/                Core ve lokalizasyon testleri; harekât botunun baskın (RaidBot.cs) ve vardiya planı
   │                                 (CampaignBot.cs, aşama 8; Camp8 ve FacilityBotTests ortak, Tools/DengeBotu/derle.sh derler)
   └─ Steam/                         Steamworks.NET entegrasyonu (paket yoksa derlenmez)
```

## Assembly'ler

| asmdef | Referanslar | Not |
|---|---|---|
| `Corrigible.Core` | — | `noEngineReferences: true`. Deterministik simülasyon, veri, kayıt, taktik motor, `Loc` |
| `Corrigible.Game` | Core, Input System, UI, TMP | GameController, ses, dil seçimi, 3B baskın tahtası ve RaidLauncher |
| `Corrigible.Desk` | Core (yalnız `Loc` ve veri tipleri), UI, TMP, Input System, URP ve Core RP Runtime | Oda ve ekran kâğıtları; oyun kuralı görmez. URP başvurusu Ek 4'ün `Rev6SonFeature`'ı (Full Screen Pass alt sınıfı) için |
| `Corrigible.Desk.Bridge` | Core, Game, Desk, UI, TMP, Input System | Oyunu odaya bağlar; Game'den Bridge'e ters bağımlılık yok |
| `Corrigible.Steam` | Game, com.rlabrecque.steamworks.net | `defineConstraints: STEAMWORKS_NET`; paket kurulunca derlenir |
| `Corrigible.Editor` | Core, Game, UI, TMP, URP | Editör araçları |
| `Corrigible.Desk.Editor` | Core, Desk, Bridge, Game, Editor, URP | Varlık hattı, oda yakalama ve denetim araçları |
| `Corrigible.Tests.EditMode` | Core, Game, Editor | Simülasyon, taktik motor, sığınak, lokalizasyon testleri |
| `Corrigible.Desk.Tests` | Core, Desk, Desk.Editor, Editor, Bridge, Game, URP | Sahne bağlantıları, oda, raporlar, baskın sunumu testleri; `Editor` başvurusu kare çekicinin testi için (Ek 4 · E1) |

## Katmanlar

```
 Girdi (fare: odadaki hedefler, harita, fişler; klavye: DeskInput, SiginakDesk anahtarları)
        │
        ▼
 Oda bağlayıcıları (PlanningBoardPresenter, SiginakDesk/Map/Crt/Shift/Briefing/Cabinet)
        │ komut                                            ▲ okur
        ▼                                                  │
 LiberationDeskView ── GameController ── komut/Step ──► Simulation (Core) ── WorldState
   (komut kapısı,       (kayıt, olaylar,                    │ olaylar (SimEvent: Raid, RegionLiberated, End)
    teleks gerekçesi)    vardiya)  ◄── Flush ───────────────┘
                                   │
                                   ├─► SimDeskDataSource → SimDeskBuilder → DeskPresenter (son rapor)
                                   ├─► RaidLauncher (Baskin sahnesini yükler/kaldırır)
                                   └─► AudioDirector (yalnız okur)
```

- **`Simulation`** (`Core/Simulation.cs` + partial'lar): bütün kurallar. `NewGame(seed, balance)`, `Step()` (bir vardiya),
  komutlar (`StartLiberationRaid`, `ResolveRaid`, `SelectLiberationRegion`, `AssignResident`, `DevelopResident`,
  `EquipResident`, `ScrapEquipment`, `QueueProduction`, `ReserveProductionMaterial`, `CancelProduction`, `PrintShift`, `FileShift`,
  `ChooseCandidate`, `PassCandidates`, `DecideShelterEvent`, `PullLastSwitch`),
  denetimler (`LiberationRaidCheck`, `PlanningRaidCheck`, `BoardPlanCheck`, `CandidateChoiceCheck`, `CandidatePassCheck`, olay ve
  son şalter `*Check` metotları: komut yapılamıyorsa gerekçe metni) ve türetilmiş değerler (`Occupation`, `LiberationFrontier`,
  `NextLiberationSector`, `IncomeBreakdown`, `DoorVisitor`, `DoorOptions`, `DoorOptionEffect`, `ShelterEventOptions`,
  `DismissSuppliesPreview`, son varken `EndReport`). Eski tek adaylı kabulün komutları (`InspectApplicant`, `DecideApplicant`,
  `ReviewResident`, `RestrictResident`, `DismissResident`) ve okuyucuları KOS aşama 7'de silindi.
  Komutlar `RunCommand` üstünden geçer: `ActResult { Ok, Msg }` döner, fon değişimini `TransactionLedger`'a, komutu kayda
  yazar. Dosyalar: `CampaignLiberation.cs` (bölge/sektör ve baskın), `Simulation.PlanningBoard.cs` (kart komutları,
  üretim, karakter geliştirme, devir), `Simulation.PlanningRaid.cs` (gerçek kişiden kadro ve kişiye dönüş),
  `Simulation.CommunityAdmissions.cs` (kurucu dosyaları, kapı aralığı, grubun süre aşımı), `Simulation.CandidateGroups.cs` (aday
  grubu, seçim, geri çevirme, yollama), `Simulation.ShelterEvents.cs` (olaylar, sızma zinciri, tecrit, kısıt), `Simulation.Endings.cs`
  (ifşa, `dusus`, `terk`, son şalter, zafer tonu), veri ve durum dosyaları `CommunityAdmissionState.cs` (aday, kişi dosyası,
  gizli kimlik), `ShelterEventData.cs` (olay tabloları, seçenekler, `SafeOption`), `ShelterEventState.cs` (açık olay, sayaçlar,
  günlük, vadeli kayıtlar), `EndReport.cs` (son raporun Core verisi), `Teams.cs` (ekip), `Economy.cs`
  (gelir ve işlem defteri). `Simulation.Shelter.cs`/`ShelterLogic.cs`, `Door.cs`/`DoorCards.cs` eski oda ve ziyaretçi
  yolunu korur; `Balance.planningBoardEnabled = true` varsayılanında bu döngü çalışmaz.
- **`WorldState`** (`Core/WorldState.cs`): oyunun tüm durumu (gün, fon, ekipler, süren baskın, baskın günlüğü, harekât ve
  sığınak, kapı (`DoorState`: bekleyen ziyaretçi, sıradaki vuruş, bayraklar, zincirler, ziyaretler), işgal geçmişi, kırılma
  anları, son). `Shelter.Plan` (`PlanningBoardState`) isimli sakinler, tek sahipli eşya, tür bazlı stok, üretim emri,
  plan kilidi ve fiş kimliğini taşır; `Simulation.Board` burayı okur. `Board.Admission` kapıdaki aday grubu,
  geri çevrilenler, kalıcı kişi dosyası, gizli kimlik ve izleri tutar; `Board.ShelterEvents` açık olayı, sırayı ve günlüğü. Görünümler doğrudan yazmaz. `S.Raid` varken veya kartlı
  oyunda etkin fiş dosyalanmıyorken `Step` çalışmaz.
- **`Baskin`** (`Core/Baskin.cs`): 8×8 taktik savaş motoru, kendi RNG'si (`BState.Rs`), Unity yok. `Create(RaidParams)` →
  `BState`; `DoMove`, `DoAct`, `Undo`, `Preview`, `EndTurn`, `Retreat`, `Result`, `Intents`. Stratejiye yalnız
  oda raporu ve `RaidResult` döner (kayda `raid_room` ve `raidres` olarak yazılır; taktik hamleler kaydedilmez). `Create` kampanyada kullanılmaz: örnek/test
  tahtasıdır (elle çizilmiş `Layouts`; Baskin sahnesi tek başına, editör önizlemesi, motor testleri ve `RaidEngineTests`'in altın
  imzaları). Kampanya baskını (tesis, `Docs/TESIS-BASKINLARI-TASARIMI.md`) baskının tek odasını `CreateRoom` ile kurar; kapı ve çıkış
  `Baskin.Chain.cs`'te, baskının kuruluşu, raporu ve sonucu saf `RaidChain`'de, raporu `RaidState.Reports`'ta (`RoomReport`; en çok bir). Bölgenin
  gösterilen adı YZ'nin adıdır (`RegionDef.Ai`, `Simulation.RegionName`; iki dilde aynı, `strings.txt`'te kendine çevrilir);
  coğrafi `RegionDef.Name` yalnız iç kimlik ve eski metinlerde kalır.
- **Tek odalı baskın** (Ek 5, Aşama A; kurallar `Docs/TESIS-BASKINLARI-TASARIMI.md`, adım günlükleri
  `Docs/UI_Rev6/uygulama_ek5/raporlar/A/`). Baskın kanadın saldırı odasında başlar ve biter; savunma da aynı tek odadadır.
  - `RaidParams.Rooms` tek oda kimliği taşır (`RaidChain.IsFacility`: sayısı 1). Odanın dizini `FacilityMaps.AttackIndex` (3); `RoomReport.Room` ve
    `RoomStep.Room` bu dizindir, emirdeki sıra değil. Okuyucular `RaidChain.AttackRoom`, `RaidChain.RoomIdAt`, `Baskin.IsAttackRoom`.
  - Zincirin tek adımı vardır: `RaidChain.Next` rapor yokken saldırı odasını, rapor gelince null döner; ilk rapor son rapordur. Sunum, bot ve
    yeniden oynatma aynı `Open` / `Report` / `Result` üçlüsünü kullanır.
  - Üretici (sürüm 16): kanat başına bir oda (`Room(sector, index)` dizine göre arar), kapı D8 ve E8'de (Katar'da H5 ve H4), odanın donanımı
    `FacilityMaps.Devices`'tan (pano, anten, vana eşit olasılıkla), her odada bir ağır kepenk ve bir menfez çifti.
  - Donanım aynı odada kırılır ve etkisi o an işler (`Baskin.DeviceDown`): pano `MoveRules.PanelQuietTurns` tur kopya dolaplarının uyandırmasını durdurur,
    anten sonraki uyanmadan `AntennaMachines` makine düşürür (`BState.WakeLess`), vana `ValveStillTurns` tur makineleri yürütmez. Önceki
    baskından kalan kırık donanım izi odanın kurulumunda işler (`RaidChain.MarkedDevices`, `RaidChain.Setup`: `QuietTurns`, `MachinesLess`; vana ikmalde
    `StillTurns`, sunucuda `TargetHpLess`).
  - Kaçış: kasa açılınca ya da son hedef kırılınca `BeginEscape`; Açık hat kazanımı bütçeyi `MoveRules.OpenLineTurns` kadar uzatır. Kapı kareleri yalnız
    kaçışta vardır (`GateTiles`, `IsFinalExit`); kendi yürüyüşüyle kapıya basan hemen çıkar, kapıya itilen ya da çekilen kendi turunda `EnterGate` ile çıkar. `DoorReach`
    sunumun salt okuyucusudur (`AtDoor`, `Reaches`, `Cannot`). Süre dolunca tahtada kalan düşmüş sayılır.
  - Sedye (kayıt 26): ekipten biri ayakta çıkarsa odada yatan düşenler de çıkarılır (`RoomMember.Body` 2; `RaidChain.Report`). Baskının sonucuna bakmaz.
  - **Kodda duran ama oyunda okunmayanlar:** `Balance`'ın yedi alanı (`facilityEntryTurns`, `facilityMiddleTurns`, `facilityEntryMachines`,
    `facilityMiddleMachines`, `facilityReturnTurns`, `facilityDefenseRoomTrust`, `facilityFollowRange`; kaydın dengesi onları taşıdığı için silinmedi, Ek5-S12). Oda
    raporunun eski dizgi yerleri (`RoomReport.Return`, `RoomReport.Sniff`, `RoomMember.Picked`) yazılmaya devam eder ama değerleri değişmez; alanların sırası kaydın biçimidir.
- **Tesis hamleleri** (aşama 6; `Core/Baskin.Actions.cs`, `Baskin` `partial`; kurallar `Docs/TESIS-BASKINLARI-TASARIMI.md` §4):
  - Eski API (`Reachable`, `Targets`, `CanMove`, `CanAct`, `DoMove`, `DoAct`, `Preview`) uzmanın tek yeteneğidir ve değişmedi.
    Yeni hamleler ayrı API'den girer: `CanAction`, `ActionTargets`, `DoAction`, `PreviewAction` (kimlikler `ActionKinds`:
    `pusu`, `kosu`, `surukle`, `firlat`, `ortak`, `menfez`; bedel `CostOf`). `Preview`'ın gövdesi saf `Diff(B, C)`'dir; ikisi de
    onu kullanır.
  - Değerler `Balance` → `MoveRules.From` → `RoomSetup.Moves` → `BState.Moves` (örnek tahtada null; `CanAction` false). Her
    yeni kural `B.Room != null` arkasındadır; hiçbiri RNG çekmez; makine aklı pusu hattını, gövdeyi, yerdeki yükü görmez.
  - Tur içi durum: `Unit.AmbushDir/X/Y`, `Unit.Breath`, `BState.CargoX/Y`, `HoldId/HoldX/HoldY`, `CrateOpen`, `Cell.Crate`.
    Hepsi `Snapshot`/`Undo` ile geri gelir (`CopyInto` taşır); `Signature` onları yalnız varsayılan dışındayken basar.
    `EndTurn` pusuyu `PlanEnemies`'ten sonra ateşler (`FireAmbush`), tutuşu bırakır (`ClearHold`) ve son nefes için eski gövdeyi
    (`EndTurnCore`) sarar.
  - **Gövde modeli:** düşen kişi için yeni alan yok. `IsBody` (ekip, `Dead`, `!Left`, `Slot ≥ 0`); yerde yatan `LyingBody`
    (`!Out`), tesisten çıkarılan `Out`. `OnBoard` gövdeyi dışlar: kareyi kapatmaz, hedef
    alınmaz, itilmez; yalnız `surukle` taşır. Raporda `RoomMember.Body` (0 yerde, 2 çıkarıldı); `RaidChain.IsExtracted` →
    `RaidResult.Extracted`, `ReturnPlanningSquad`'ın tesis dalı yalnız çıkarılan düşeni kurtarır. Kaçışta kapıya sürüklenen gövde sürükleyenle birlikte çıkar.
  - Büyük sandık plan bayrağıdır (`Cell.Crate`, duvar nişi; `Baskin.PlaceBigCrate`, RNG'siz).
- **Tesis ekipmanı** (aşama 8; `Core/FacilityGear.cs`, `Core/Baskin.Gear.cs`, kurallar `Docs/TESIS-BASKINLARI-TASARIMI.md` §5,
  §6.2):
  - Tablolar (kimlikler, bölge → tarif/kazanım, adlar, tarif, hak) `FacilityGear`'da statik, sayılar `Balance`'ta.
  - `Unit.Class` (null uzman, `kopek`, `aygit`, `tutsak`) ve `Baskin.IsSpecialist`: kaçış, son nefes, sonuç ve bot yalnız
    uzmanı sayar. Bölge olaylarının nişanı (`Baskin.Events.cs` `EventAim`) aşama 10'dan beri `TeamLike`'a bakar (uzman, yürüyen yem,
    erimde havlayan köpek; yağ yalnız uzmana).
  - Eylemler `ActionKinds` (altı, aşama 7'nin tuşları) ile ayrı `GearActionKinds`/`UnitActionKinds`/`AllActionKinds`; aynı
    `CanAction`/`ActionTargets`/`DoAction`/`PreviewAction` API'si. Aygıtlar `EndTurnCore`'da niyetlerden sonra, uyanmadan önce
    (`RunDevices`); tutsakların süresi planlamadan önce (`AdvanceCaptives`).
  - Simülasyon: `FacilityState.Recipes/Perks/PendingReward`, `server_reward` (`Core/Simulation.Facility.cs`), `BoardRecipes`
    açılan tariflerle, `SquadSlot.Gear`, `RaidParams.Perks`; oda raporu `Units`, `CargoDog`. Köpeğin komutları `havla` ve `getir` (KOKLA Ek 5'te silindi). Yeni RNG çekimi yok.
- **Önlem defteri** (aşama 10; `Core/FacilityCounters.cs`, `Core/Baskin.Counters.cs`, kurallar `Docs/TESIS-BASKINLARI-TASARIMI.md`
  §6.3 "Uygulanan hâl (aşama 10)"):
  - `FacilityCounters`: altı sınıfın tablosu (adlar, etkiler, cevap eşlemesi, imza makinesi), saf öğrenme (`Learn`) ve sınıf başına
    tavanlı toplama (`RaidTally`). Durum `FacilityState.Tally/Counter/Learned`; alt bayrak `facilityCountermeasures`
    (`Simulation.CountermeasuresOn`), ölçüm anahtarı `facilityTallyAmbush`.
  - `Baskin.Counters.cs` (`Baskin` `partial`): sayım (`BState.Tally*`, emirde `MoveRules.Tally`), altı önlemin tahtadaki kuralları,
    beş cevabın etkisi, kaplama (`ApplyCounterCells`: çift cidar, koku yayıcı; oda üretimine girmez, Digest aynı) ve bot ile sunumun
    okuduğu public yardımcılar (`Bolted`, `IsDoubleWall`, `DoubleWallCost`, `EmitterBlocks`, `DeviceTurnsFor`, `ClampTurnsFor`,
    `DangerTiles`; vinç için `Baskin.Gear.cs`'te `WinchPulls`). Kademeler ve cevaplar emirde kopyalanır (`RaidParams.Counters/Answers`
    → `MoveRules.From`). Tek yeni `Rnd`: kısa bağın 2. kademesi.
  - Simülasyon: `ResolveRaid` sayımı toplar ve bölgenin ilk tamamlanışında öğrenir; cevap tarifi temelin sayfasına geçer
    (`BoardRecipe.Answer`, aynı `Id`, +1 devre) ve başlamamış taslak emri siler. Yeni komut yok; tesis izi f4.
- **Kalıcı tahta ve savunma** (aşama 11; `Core/FacilityMarks.cs`, `Core/Baskin.Defense.cs`, `Core/Simulation.Siege.cs`, kurallar
  `Docs/TESIS-BASKINLARI-TASARIMI.md` §9 "Uygulanan hâl (aşama 11)"; alt bayraklar `facilityMarks` → `Simulation.MarksOn`,
  `facilityDefenseEnabled` → `Simulation.DefenseOn`):
  - `FacilityMarks` (saf, çekimsiz): `Apply(cells, room, marks, rubble, events)` izleri plan kopyasına uygular ve uygulanamayanları döner
    (`RoomBoard`'da önlem kaplamasından sonra, `DefenseBoard`'da, `Simulation.FacilityPlanCells`'te; plan = emirdeki tahta), `Derive`/`Merge`
    (rapordan iz), `InWing`, `Copy`, `Links` (bağ kuralı). Durum `FacilityState.Marks/Repairs`; emirde `RaidParams.Marks`
    (`Simulation.WingMarks`). `RaidChain.Setup`'ın isteğe bağlı `FacilityPlan plan` parametresi kırık donanım izini hazırlığa katar
    (`MarkedDevices`). Hazırlık yalnız emrin izlerinden gelir: baskın tek oda olduğu için aynı baskında önceden kırılmış donanım olmaz.
  - Savunma tahtası (`Baskin` `partial`; Ek 5'te tek oda, kanadın saldırı odası): `RaidParams.Mode = "defense"` → `RaidChain.SetupDefense` →
    `RoomSetup.Defense/RelayHp/Marks/Waves` → `Baskin.DefenseBoard`; `BState.Defense/Incoming/Waves` (`Clone`, `CopyInto`,
    `Signature` "yalnız varsayılan dışındayken"). Kadro saha rölesinin yanında başlar (`Baskin.RelayTiles`), dalgaların hepsi bu odanın kapısından gelir.
    `EndTurnCore`'da `PlaceIncoming` (tur arttıktan sonra); `Turn > MaxTurns` savunmada kazanma (`DefenseTimeUp`), rölenin kırılması kayıptır (`RelayBroken`). Röle nesne `role` (`Baskin.RelayKind`, `ObjNames`'te
    adı var; `IsTarget` değil). Takvim `Baskin.DefenseSchedule` (saf; dengeden `RaidChain.DefenseSchedule`). Okuyucular `IsDefense`,
    `DefenseWaves`, `DefenseIncoming`, `RelayHp/RelayMax`, `BarricadeTurn`, `CanEndTurn`; test kancası
    `Baskin.TestPlan` (internal). Savunma aynı API ile oynanır (`OpenRaidRoom`, `AdvanceRaidRoom`, `FacilityRaidResult`,
    `ResolveRaid`); sunum (`FacilityRaidSession`) ve bot (`RaidBot.PlayFacility`) kip bilmeden sürer. Terk edilen oda yoktur; sonuç `Simulation.ResolveDefense`'te.
  - Simülasyon (`Simulation.Siege.cs`): `ChangeAlarm` eşikte `DefenseOn` iken `BeginSiege` (yoksa `Counterattack` = `PickCounterTarget` +
    `FallSector`); kuşatma günlüğü `FacilityState.Sieges` (`FacilitySiegeEntry`; tek kaynak), karar vardiyası (`stepping` bayrağı,
    `Step` → `StepCore`), kilitler `LiberationRaidCheck`'te; komutlar `DefendSector` (`siege_defend`; ortak emir gövdesi `OrderRaid`,
    tohum `Rng.Mix(S.Seed, 0x53494547 + dizin)`) ve `YieldSector` (`siege_yield`); `ResolveDefense`; `Step`'te `AdvanceFacilitySiege` →
    `AdvanceFacilityRepairs` → `StepAlarm`; `raidres`'te `UpdateFacilityMarks`. Okuma sözleşmesi: `PendingSiege`, `ActiveSiege`,
    `SiegeDecisionDue`, `SiegeSector`, `YieldedToday`, `DefendSectorCheck`, `YieldSectorCheck`, `FacilityMarksOf`, `WingMarks`,
    `RegionRewarded`, `RegionFundsDue`, `DefenseWaveSize`, `DefenseRelayHpFor`, `DefenseTurns`, `DefenseWaveCount`,
    `DefenseSchedulePreview`, `IsDefense`, sabitler `DefenseMode`, `Siege*`. Kartsız kapının ziyareti kuşatmayı bilir (`DoorVisit.Siege`).
    Yeni RNG çekimi yok; tesis izi f5.
- **Tesis şartları Katar ve Yalpa** (aşama 12; `Core/Baskin.Conditions.cs`, kurallar `Docs/TESIS-BASKINLARI-TASARIMI.md` §10 "Uygulanan
  hâl (aşama 12)"; alt bayraklar `facilityKatar`, `facilityYalpa`):
  - Kimlik: `RegionDef.FacilityEvent` → tek okuyucu `FacilityMaps.EventFor(def, FacilityRules)` (`Core/FacilityRules.cs`: `Of(Balance)`,
    `All`/`None`, `Allows`; plan, `OrderRaid`, `Simulation.RegionEvent`); plan önbelleği (tohum + `FacilityRules`); Katar'da odanın kapısı
    doğu sütunundadır (H5, H4). Şart parçası yok.
  - Katar (`Baskin` `partial`): tek giriş `Push` (cıvata → açık kenar `FallOff` → turnike/duvar); `Unit.Overboard` (`Dead` ile; gövde ve
    ayakta değil), `fall` Fx; kişi durumu `"k"`, `RaidResult.Overboard`. Vagonlar arası takip ve AYIR'ın Core yolu Ek 5'te silindi; Teknisyen'in kartında
    AYIR satırı kapalı durur (aşağıda, baskın HUD'u).
  - Yalpa: `EventEnd` → `EndTilt` (takvim `TiltAt/TiltDir/TiltSchedule`), `Push(…, slide: true)` kayma kipi, hurda/gövde/yük kayması;
    `Slides(B)` uyarılarla aynı öngörüden (`Forecast`: önce makine niyetleri, sonra olay adımı) hatlar üretir (`Hazards`'ın `slide` çizgileri;
    `HazardLine.Unit` kayan birim ya da gövde); makine aklı yatış turunda −0,5.
  - Simülasyon: `ReturnPlanningSquad`'ın `over` dalı (yaşar, `facilityFallInjuryTurns` düz yatış; `SquadOutcome.Overboard`),
    okuyucular `RegionEvent`, `RegionNote`, `FacilityRoomTurns` (odanın tur
    bütçesi: `RaidChain.Setup` + `Baskin.FirstVisitTurns`; `RoomBoard` aynı kuralı okur). Yeni komut ve yeni RNG çekimi yok; tesis izi f6.
- **Bina şartları** (`Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md` §B.9; Katar ve Yalpa kalıbında, yeni kimlik eski olayın yerine
  tesiste geçer, eski kimlik örnek tahtada aynen kalır; alt bayraklar `facilityRobotArm`, `facilityWalkway`, `facilityCabin`,
  `facilityBarrel`, `facilityTrough`, `facilityFlood`, `facilityLumber`, `facilityColdAisle`, `facilityStack`):
  - cn `robotkol`: kaynak kolunun kurulumu ve vuruşu, darbe dönüşü değiştirmez (`EventObjectHit`).
  - sea `yuruyenyol`: `Cell.Belt`, `Baskin.Walkway.cs` (`SetupBelts`, `BeltWalk` 0-1 BFS; `Reachable`/`Walk`/`WalkDist` yalnız bu kimlikte).
  - in `kabin`: yük asansörünün durakları (`SetupLift`), `CabinDeparts`/`EndCabin` (yolculuksuz taşıma).
  - me `varil`: `SetupBarrels`, fitil `EventObjectHit` → `EndBarrels` (dört komşu, tavanlı); `IsEventObject`, `PhysicalKinds`.
  - af `oluk`: `Cell.Melt`, `Baskin.Areas.cs` `SetupTroughs`/`EndTroughs` (olay adımında olukta duran 1 hasar).
  - eeu `bolme`: `Cell.Flood`, `SetupPools`; tek kural yeri `Baskin.InFlood` (`CanAct`, `IntentTarget`, `RunDevices`, `CanAction`).
  - sa `kereste`: `Baskin.Lumber.cs` (`SetupLumber`, `Kindle` gazın `Fire` kancasından, `EndLumber`); EMP `Fire(…, emp: true)`;
    `IsEventObject`, `PhysicalKinds`.
  - ru `koridor`: `Cell.Cold`, `SetupColdAisles`; tek kural yeri `Hurt` (`InCold`, tavan `B.Ev.Hurt`, Fx `brittle`). Alan şartlarının kuru
    yol sınaması `MaskedSteps`.
  - jk `istif`: `Baskin.Stack.cs` (`SetupStack`, `StackAt`, `EndStack`, `StackHazards`); konteyner `Shelf` bayraklı duvar (`Ev.P`/`Ev.Q`,
    `Ev.Mode`), `IsContainer` (dinamit, lokum ve sunum; savunmada `Room.Event`); `RecheckRoom` öbür konumu da sınar.
  - Mars `yorunge` (Mars finali, `Docs/MARS-FINALI-TASARIMI.md`): `Baskin.Orbit.cs` (`Weightless`, `StormAt`, `SetupShelters`, `EndStorm`,
    `StormHazards`); ağırlıksızlık `Push`'ta (süzülme, bir itmede en çok 1 hasar; `drift: false` çekmeler), `Cell.Shelter`, parça `siper`;
    İtki dronu (`itki`/`thrust`, `Baskin.Signatures.cs`). Mars planı `FacilityPlan`'ın 13. yuvası (`GameData.Mars`; `Rooms`/özet dışında).
    Akış `Simulation.Mars.cs` (`OpenMars`, `AlarmFrozen`, `AdvanceFinalExposure`) ve `Simulation.Endings.cs` (`LastSwitchCheck`, `PullLastSwitch`).
- **Tesis imza makineleri** (aşama 13). `Simulation.RegionSignature` imza alt bayrağını (`facilitySignatureMachines`) okur. `Baskin.Signatures`
  niyeti hedef ve alan olarak üretir, makine aklıyla puanlar ve makine evresinde uygular. Baskın sunumu `Intents`, `Hazards` ve
  `Fx` üzerinden çizilir. `Cell.FrostUntil` oda tahtasına aittir. `RoomMachine` ve `RoomUnit` içindeki `Assembled` dronla taşınır.
  `RoomObject.MachineBuilt` makinenin yaptığı geçici kalası ve hurdayı işaretler; `FacilityMarks.Derive` onları kalıcı izlere almaz.
- **Tek kip ve kayıt uyumu (aşama 16, kayıt 21'de yeniden yazıldı).** Her harekât emri saldırı odasını taşır (`RaidParams.Rooms`; Ek 5'e kadar üç oda); `LiveRaidDataSource` emri oda oturumuna verir, odasız emirde `Debug.LogError` basıp sahneyi kapatır, `Baskin.Create`'i yalnız sahne tek başına açılınca (örnek baskın) çağırır. `ResolveRaid` verilen `RaidResult`'ı yok sayar: oda raporlanmadıysa reddeder, sonucu rapordan türetir (`FacilityRaidResult`; yalnız `Reason` korunur). Harita torbası, `MapSlot`, `ExtraTurns` ve görev ek turları kaldırıldı. G5 paketinin YZ adı `MapRegion.SourceName` olarak harita izine girer. Pano ve canlı hurda komutu `Simulation.ScrapEquipmentCheck` ile aynı kurala bağlıdır. Kaydedilmiş hurdanın tekrarında eski köpek işlemi de desteklenir.
- **Sahadaki sızmacı (aşama 15).** `Simulation.SnapshotFieldIdentities` mevcut aday değerlerini emir anında `RaidParams` içindeki internal kadro maskelerine dönüştürür. Masa, HUD ve plan bu alanları okuyamaz. Gözlenen taraf değişiminden sonra `Baskin.IsTurncoat`, niyet ve telsiz satırları okunabilir. Oda raporunda `t` ve `x` kalıcı sonuçtur. Yeni komut gerekmez. Saha tutanağı mevcut olay kararlarını kullanır.
- **Kişisel unvanlar** (aşama 14). `FacilityTitles` işi ve eşikleri tanımlar. Birimin oda içi `Work` ve `Dragged` bitleri
  `RaidChain.Report` üzerinden `RoomMember`'a, oradan `raid_room` kaydına eklenir. `ReturnPlanningSquad` yaşayan kişiye
  kazanılmış baskın başına en çok bir iş ilerlemesi verir. `ResidentState.Deeds/Titles` replay sırasında tekrar türetilir.
  Kişisel etkiler emir anında `SquadSlot.Titles` olarak kilitlenir. Bot ve baskın önizlemesi `Baskin` menzil ve süre
  okuyucularını kullanır. `OperationReportBuilder` sonuçtan yeni unvanı, kişi dosyası mevcut unvan ve etkisini okur.
- **Bölge olayları** (`Core/Baskin.Events.cs`, `Baskin` `partial`; kurallar `Docs/BOLGE-OLAYLARI.md`): `RegionDef.Event` →
  `RaidParams.Event` (`Balance.liberationRegionEvents`) → `BState.Ev` (`EvState`), kare bayrakları (`Cell.Cloud/Gas/Crack/Oil/
  Shelf/Phase`), birim `Frozen/Ice/Cab`. `EventSetup` `Create`'te bütün RNG çekimlerinden sonra (RNG çekmez), `EventEnd`
  `EndTurn`'de uyanmadan sonra ve `CheckEscape`'ten önce (son turda yok); tepkili kurallar çağrı noktalarında yalnız olay
  varken. `BState.InEvent` hasar tavanını ve nesne muafiyetini açar. Kabindeki birim `OnBoard` değildir ama baskındadır
  (`CheckEscape`, makine sınırı `Machines`). Sunuma `Baskin.Hazards(B)` (kare işaretleri, turnike kenarları, hatlar, birim
  uyarıları, tur şeridi; kopyada niyetler ve olay adımı oynatılarak), `PreviewMove`, `PreviewResult.Hazards`, `CanStep`
  (turnike yönü; `Reachable`, `MachinePath`, bot) ve `RoomName`. Sunum: `RaidBoard3D.Marks.Hazards` → olay katmanı (renkler
  `RaidPieceLibrary.hazard*`; Ek 5'te dokulu işaretler, aşağıda "Baskın tahtası"; nesneler `tup`/`kol`/`enkaz`), `RaidViewModel.TurnEvents` → tur şeridi,
  inceleme kartının satırları (`RaidRuleCardText`), görev fişinin OLAY satırı (`OperationSlip` dördüncü alan).
- **`RaidMaps`** (`Core/RaidMaps.cs`): tesis odalarının harita üreticisi (`FacilityMaps` çağırır). Altı tür (`Kinds`: koridor,
  kasa odası, iki hat, açık salon, şebeke, rehine), türün kendi oda adları (`Names`). `Generate(kind, rng)` türün yapısını
  kurar (`BuildVault`, `BuildLanes`…), sonra dolapları ve makineleri yerleştirir; `Valid(rows, kind)` ortak kuralları ve türün
  adım aralığını (`PathRange`, bot ölçümüyle ayarlı) sınar (bağlantı, hedefe uzaklık, sayılar, dronların girişe açık atış hattı
  yok); kendi üreteciyle çalışır, `S.Rng`'den tüketmez. Üretici `RaidMapsTests.Generate_Golden` ile bit bit kilitli. Eski
  harekât havuzu (`Pool`, `Slot`, `PoolSize`, `KindOf`, tek argümanlı `Valid`) kayıt 21'de kaldırıldı. `StartLiberationRaid`
  `RaidParams.MapSeed = S.Seed` ve `Tactics = 1` (gelişmiş makine aklı) yazar; `MapSeed` Core'da tahtayı seçmez (örnek tahta
  `Baskin.Create` onu yok sayar, `RaidMapsTests.Create_IgnoresMapSeed`), sunumda bölgenin bina kitini seçer (0 = varsayılan
  kit). Kayıt etkilenmez: tahta stratejiye yalnız sonuç verir.
- **Kaçış ve makine aklı** (`Baskin`): `BState.Carrier` (kasayı açan Teknisyen), `Exits` (giriş kareleri, her görevde) ve
  `Escape` (görev hedefi tamam: kasa açıldı ya da hedef dolaplar kırıldı). `CheckEscape` yürüyüş, yetenek ve makine
  evresinden sonra kaçışta çıkıştaki uzmanı tahliye eder (`Unit.Out`), tahtada uzman kalmadıysa `FinishEscape` sonucu yazar;
  süre dolarken kalanlar `Unit.Left` (düşmüş, `RaidResult.Left`). Tahtadaki birim `Baskin.OnBoard` (düşmemiş, çıkmamış):
  `UnitAt`, `Alive`, `CanMove/CanAct` onu kullanır; tahliye edilen kadro sırası (`Result.Hp`) için `Units`'te kalır. `BState.Smart` (`RaidParams.Tactics > 0`) iken
  `PlanEnemies` `KeyTiles` (hedefin önü ya da kaçış yolu), `Zone` (niyetin tuttuğu kilit kareler) ve `Covers` (eşgüdüm)
  ile puanlar; RNG tüketimi temel akılla aynı. `RaidParams.TargetHpBonus/ExtraMachines` sunucu görevinin sertliği
  (kampanya dengeden yazar; düğüm dolabına ek can, çekirdek hariç; baştaki ek makine). Sunum: `RaidBoard3D.Marks.Exits/Carrier` (yeşil kesik çıkış çerçevesi,
  "YÜKLÜ" etiketi), `RaidBoard3D.AnimateLeave` ve "evac" efekti (tahliye), `RaidViewModel.Escaping/CargoLost/CanRetreat`
  (kaçış hâli, kapalı GERİ ÇEKİL), `RaidTeamModel.Out/Left`, `PreviewResult.Escape`.
- **`GameController`** (`Game/GameController.cs`): komut kapısı. `NewGame`, komut metotları,
  `ExecuteBoardCommand` (pano/kabul için `Run` ile kayıt ve olay dağıtımı), `PrintBoardShift`, `FileBoardShift`;
  `AdvanceShift` yalnız eski oyunda doğrudan vardiya ilerletir,
  `Flush` (olayları `EventsRaised` ile dağıtır; harekât bitince başarımı açar, kaydı siler), `Save`/`ContinueSaved` (dosya
  `SaveStore`'da; menü sahnesi kartın özetini aynı yerden okur).
  `StoryHold` açılış ve emir belgesi açıkken vardiyayı engeller. Olaylar: `Changed`, `EventsRaised`, `NewGameStarted`,
  `GameLoaded`. Zaman kendiliğinden akmaz.
- **`LiberationDeskView`** (Bridge): odanın komut kapısı (`IDeskSurface`). Komutları GameController'a iletir, sonucu
  gerekçesiyle teleksten bastırır (`TelexReasons`), girdi kilidini (`InputBlocked`: açık ekran kâğıdı, hikâye, baskına
  geçiş) tek yerde hesaplar.

## Determinizm ve kayıt

- RNG: `Rng` (mulberry32, `Core/Rng.cs`). Durumu `S.Rng.State`. Kişi profili, geliş aralığı, aday ve gizli kimlik
  bu üreteçle ve sabit tüketim sırasıyla kurulur. Kimlik sonradan karar anında yeniden çekilmez. Eski ziyaretçi kapısı
  kendi üretecini harekât tohumu, gün ve amaçtan kurar (`Simulation.DoorRng`); ana sıraya dokunmaz (`DoorTests`). `Js.Round` = JS `Math.round` (`Math.Floor(v + 0.5)`);
  tüm sayılar `double`. Aynı tohum + aynı komutlar = aynı oyun (`LiberationCampaignTests`).
- **Ayrı akışlar:** tesis planı (`FacilityMaps`, `RaidMaps` üreticisiyle) ve üretilmiş dünya haritası (`WorldMap`) kendi üreteçlerini harekât
  tohumundan ve bir tuzdan kurar (`Rng.Mix`, ortak splitmix karıştırıcı; `WorldMap.Salt` = 0x4D415031 "MAP1"); ana sırayı
  tüketmez, altın zaman çizgileri anahtardan bağımsızdır (`WorldMapTests.Generation_DoesNotConsumeTheMainRng`).
- **Üretilmiş harita (`Core/WorldMap.cs`, `WorldMap.Gen.cs`, `WorldMap.Names.cs`):** `Balance.liberationMapGen` = 1 iken
  `Simulation.NewGame` haritayı kurar (`Simulation.Map`; 0'da null). Simülasyon haritayı yalnız `Simulation.Links` (sınır),
  `Simulation.RegionName(id)` (anlar, baskın parametresi, mesajlar) ve `Simulation.HQ` (hep "weu" paketi, sabit kalır) üstünden
  bilir. Sunumun okuyacağı geometri: `MapCell` (6 köşe `X/Y` double, ortak köşe kimliği `Vertex`, `Neighbor`, `Land`,
  `Region`, `Continent`, `Depth`, merkez `CX/CY`), `MapRegion` (`Cells`, en içten dışa `Inner`, `Neighbors`, `Distance`,
  `Stage`, `SourceName`), `MapLink` (`Cable`, uç hücreler ve merkezleri), `Coast` ve `Borders` kenar
  listeleri (köşe kimlikleriyle zincirlenir), `HqCell`. Harita salt okunurdur (dışarıya `IReadOnlyList`, iç alanlar `internal`;
  testler `Core/AssemblyInfo.cs` ile iç üyeleri görür) ve son üretilen harita önbellekte paylaşılır (`WorldMap.Generate`; kayıt
  süzgeci, yeniden oynatma ve özet aynı tohumu art arda ister). Sunum kenar kırarken kendi kopyasını kurar. Kararlarda
  trigonometri ve kayan noktalı karekök yok (tam sayı elips ve karekök, BFS, altıgen uzaklığı, kablo hattı için tam sayı
  örnekleme); köşe sapması yalnız çizim içindir. Geçerlilik `WorldMap.Validate()`; altın harita tohum 79
  (`WorldMapTests.Seed79_GoldenMap`): üretici ya da tabloları değişirse `WorldMap.GeneratorVersion` (parmak izine girer) ve
  yayındaysa kayıt sürümü artar (şimdi **5**. Ayrı `KARI` akışındaki açılış karıştırması ve karargâh alan eşikleri g3/g4'ten
  gelir. g5'te yer adları ve ortak imza için komşuluk takasları kalktı). Görsel döküm `Tools/HaritaDokumu/dokum.sh`. Anahtar `Settings/BalanceConfig.asset`'te **1** (oyun
  üretilmiş haritayla açılır); C# varsayılanı 0 kalır (dünya haritası; eski testler ve geri dönüş yolu).
- `GameRecord` (`Core/GameRecord.cs`): `version` (**26**; 16 aday grubu ve olaylar, 17 ifşa ve sonlar, 18 üretilmiş harita,
  19 tesis oda zinciri, 20 g5 harita, 21 tek kip: tek tahta kaldırıldı, 22 görevde iyileşme, 23 Mars finali, 24 bakım ve ikmal
  kalktı, ölü eğitim yolu silindi, karakter geliştirme `board_develop`, 25 tek odalı tesis baskını (Ek 5), 26 Sedye ekipten biri ayakta çıkarsa yatan düşenleri
  de çıkarır ve yıkım önleminin 2. kademesi dört çift duvar koyar), `seed`, `balance`, `commands[]`, `day`, `map` (haritanın parmak izi: `m0-…` dünya, `m1-…` üretilmiş;
  `Replay.MapMatches` yükleme süzgeci ve `SaveStore.Write`'ta `.map.backup` arşivi, `Replay.Restore` uyuşmazsa hata verir,
  izsiz geçici kayıtları denetlemez ve izlerini doldurur; `GameController.ContinueSaved` başarısız komut sayısını loglar),
  `facility` (`FacilityMaps.FingerprintFor`: saha açıkken `f<GeneratorVersion>`, kapalıyken `f8s<GeneratorVersion>`, bugün f16 / f8s16; kayıt 21'den beri hiç boş değil, boş izli kayıt `MapMatches`'ten geçmez).
  `MapMatches` iki izi de sınar. f2–f6 tesis kurallarını, f7 imza makinelerini ve Katar/Yalpa pafta adlarını, f8 unvan işlerini, f9 sahadaki sızmacının sonucunu izler.
  g5 üretilmiş harita sonucu tesis kipinden bağımsız değiştiği için kayıt süzgeci tüm sürüm 19 dosyalarını reddeder; sürüm 20
  dosyaları tek tahtanın sonucunu taşıyabildiği için reddedilir (`SaveStoreTests.Load_RejectsVersion20`).
  `SavedCommand { day, kind, a, b }`. Harekât komutları `liberation_region`, `liberation_raid`, `raid_room` (tesis
  baskınında biten oda, a = `RoomReport.Encode()`; tek odalı baskında baskın başına bir kez), `raidres`, `server_reward` (tesis, aşama 8: a ödülü bekleyen bölge, b
  `tarif` ya da `kazanim`), `siege_defend` ve `siege_yield` (tesis, aşama 11: kuşatmanın karar vardiyasında savun ya da bırak; argümansız);
  pano komutları `board_assign`, `board_develop` (a kişi, b `har`/`can`; kayıt 24), `board_equip`, `board_queue`, `board_reserve`, `board_cancel`,
  `board_print`, `board_file`, `board_scrap`; kapı, olay ve son komutları `candidate_choose` (a aday, b yollanacak kişi),
  `candidate_pass`, `event_decide` (a seçenek), `last_switch`. `shelter_upgrade`, `shelter_assign`, `door_answer` eski yol için
  korunur. Eski kabulün beş türü (`inspectApplicant`, `decideApplicant`, `reviewResident`, `restrictResident`, `dismissResident`)
  aşama 7'de `Replay.Apply`'dan silindi (bilinmeyen tür sessizce atlanır); bunlardan birini taşıyan kayıt `SaveStore.Load`'da
  yüklenmez (`HasRetiredCommand`) ve yeni oyun yazılırken `.retired.backup` olarak arşivlenir (sürüm 17 kalır).
- **Denge kaydın parçasıdır.** `GameController.NewGame` dengeyi `BalanceConfig.CreateRuntimeCopy()` ile alır (asset'in
  `Clone()`'u; `Balance` düz alanlıdır, sığ kopya yeter), `Simulation.NewGame` kopyasını `GameRecord.balance`'a yazar ve
  JsonUtility bütün public alanları serileştirir. Kayıttan devam kaydın dengesiyle kurulur, `BalanceConfig.asset` okunmaz. Bu
  yüzden yalnız varsayılan sayıyı değiştirmek (`Balance.cs` ve asset) sürüm istemez; kural ya da RNG sırası değişirse ister
  (AGENTS kural 1). Yeni bir `Balance` alanı eklenince eski kayıtta o alan yoktur ve JsonUtility `new Balance()` varsayılanını
  bırakır: alanın varsayılanı eski davranışı vermiyorsa sürüm gerekir. `BalanceConfig.asset` `Balance` varsayılanlarıyla
  alan alan aynı tutulur (KOS aşama 8'de yansımayla doğrulandı); testlerin çoğu `new Balance()` kullanır, oyun asset'i.
- `Replay.Restore(rec)` aynı tohumu ve dengeyi kurar, komutları sırasıyla uygular; başarısız komutları
  `Simulation.ReplayFailures`'ta sayar (0 olmalı; sunum isterse loglar). Kartlı oyunda `board_file`
  kapanan güne kaydedilir ve `FileShift` günü kendisi ilerletir. Gün atlamak için eksik fişle doğrudan `Step` eden
  bozuk kayıt sonsuz döngü yerine hata verir. Baskın sonucu `RaidResult.Encode` ile kadro canı, zırhı ve geride kalan
  sıralarını da taşır; aynı kişi kimlikleri başlangıç/atama komutlarından yeniden kurulur.
- `GameController.Save()` → `SaveStore.Write` → `persistentDataPath/liberation_savegame.json` (JsonUtility); her
  başarılı komutta, kapanışta ve uygulama kapanırken. Dosya önce `.writing` olarak yazılıp atomik değiştirilir. Farklı
  sürümdeki eski dosya üzerine ilk yazmada `.v<eski sürüm>.backup` kopyası tutulur; bu, sürüm göçü değildir.
  Sürümü 26 olmayan dosya `SaveStore.Load`'da yüklenmez (`rec.version != GameRecord.CurrentVersion`); eski harekât yeni
  sürümde devam etmez. Sürümü tutup harita ya da tesis izi tutmayan dosya `Replay.MapMatches`'ten geçmez ve `.map.backup` olarak arşivlenir. Kayda girmeyen oda durumu (`SiginakDeskStore`, `liberation_desk.json`)
  tohum eşleşmezse yok sayılır.
- Editörde `SessionState["Corrigible.TestStorage"]` doluysa `SaveStore.StorageDirectory` ve `SiginakDeskStore` ayrı
  doğrulama klasörüne gider. Bu anahtar oyun kaydının parçası değildir; test sonunda silinmelidir.
- **Yeni bir oyuncu komutu eklerken:** `Simulation`'a `XCore` + `public ActResult X(...) => RunCommand(() => XCore(...), "kind", ...)`,
  `Replay.Restore`'a `case "kind"`, GameController'a ince bir metot, `LiberationDeskView`'a gerekçeli komut, test.

## DeskGame sahnesi (`Desk/Scenes/DeskGame.unity`)

```
EventSystem              [InputSystemUIInputModule]
DeskUI                   Overlay; Modal (sıra 100): FinalReport (harekât sonu raporu)
DeskPresenter (oyun)     DeskPresenter, DeskInput, SimDeskDataSource, SimDeskCommands, BridgeSettings, LiberationDeskView
Game                     GameController (BalanceConfig), RaidLauncher
Audio                    AudioDirector (SoundBank)
CommandPost3D            CommandPostDesk (kamera girdisi kapısı); Main Camera + SiginakCameraRig
SiginakRaidLink          baskın sahnesi yüklüyken odayı gizler, CRT geçişini RaidLauncher'a verir
SiginakRoom              oda: masa (sayaçlar ve plakaları, anahtar rayı, şalter, teleks daktilosu, evrak tepsisi, Desk/MapMount altında kâğıt
                         harita SadeMapCanvas), vardiya şalteri (basma düğmesi; devir fişi teleks daktilosundan çıkar) ve mevcut EVRAK kutusu; Planning board (daha küçük ayaklı pano,
                         kişi kartları, görev alanları, ayrı depo ve üretim alanı),
                         CRT, duvar; sağ duvarda Bunker door
                         (DoorProp, DeskTarget; SM_Door = kasa, Leaf = menteşe pivotu (LeafMesh, Wheel, PeepCover, ColdGlass),
                         kanat koridora açılır (Rev6 A3, layout3d.door.swingOut); ziyaretçi çentiği; yanda IntercomBox) ve ardında Corridor (merdiven boşluğu, iki lamba, Visitors:
                         VisitorSilhouette); Admission station (AdmissionStation: kabul tezgâhı, panel, tezgâh lambası,
                         iki yuvalı damga rafı StampRack2 (KABUL, GERİ ÇEVİR), Aday grubu (CandidateGroupView: üç kart, grup fişi)),
                         Admission controller (SiginakAdmission); kapı ile tezgâh arasında Belge çekmecesi (PassDrawer, DocDrawer6
                         örneği; tavanda drawerSpot); Poses/K8 (kapı pozu), K8A, K8R, K8D (K8G emekli çapa);
                         arka duvarın sağında, CRT'nin üstünde Settings cabinet (SettingsCabinet prefab'ı; K9 çapası içinde) ve Cabinet controller
                         (SiginakCabinet);
                         SiginakHud (Overlay 45: karartma, görev fişi, paftalar, kadro raporu, ATLA plakası, vardiya raporu,
                         operasyon raporu, emir belgesi, kapı kâğıdı, Held slip (elde devir fişi), Evrak drop frame, Aday okuma
                         kartı (ekran kartı), Telex strip (kalıcı teleks şeridi), üzerine gelme etiketi; Rev6 A3'te kenar satırı kalktı)
Planning closing fade   Overlay; fiziksel devir kâğıdı mevcut EVRAK kutusuna girince kararıp açılır
SiginakCrtOverlay        Overlay 60, CRT'ye dalış geçişi
```

- **Üçüncü taraf oda modelleri (2026-11-13):** masa (`Desk/DeskModel`, `SM_Table_2`), kapı (`Bunker door/SM_Door`), monitör
  (`CRT desk/CRT/CRT`, `SM_TV_2`), telsiz (`CRT desk/Radio/SM_Radio`, `SM_Device_1`) ve duvarlar (`Shell/SM_Wall4x4`, `SM_Wall15`)
  `Assets/LeartesStudios/ColdWarUndergroundBunker` paketinden, kullanıcının yerleştirdiği yerde durur; Rev3 manifest hattının
  (`Rev3Model`, `PartDriver`) dışındadır ve çarpıştırıcı taşımaz (tık hedefleri köklerdeki `DeskTarget` kutuları).
  - Kapı tek parça geldiği için `SM_Door_LOD0` üç türev mesh'e bölündü (`Art/Rev3/SceneMeshes/Door/DoorFrame_SM`, `DoorLeaf_SM`,
    `DoorWheel_SM`; köşeler SM_Door koordinatında): kasa `SM_Door_LOD0`'da kalır (LODGroup kapalı, LOD1–4 kapalı), kanat ve çark
    `Bunker door/Leaf` pivotunun altında. Pivot menteşe ekseninde (SM_Door yereli −0,1265; y; −0,540) ve yerel y'si aşağı bakar:
    `DoorProp`'un +95°'si kanadı odaya açar. Yeni kapıda gözetleme deliği yok; `Leaf/PeepCover` görünmeyen bir Transform.
    Rev6 Aşama 3: kanat koridora açılır. `DoorProp` dış menteşeyi (`outHinge`, `outSign`) tutar ve kanadı `LeafPose` ile yazar;
    menteşe yazılmamışsa ya da `layout3d.door.swingOut` 0 ise eski içe açılış. İnterkom kapının öbür yanında (`layout3d.door.intercom`).
  - Monitörün ekranı eski `Crt` modelinin `Screen` parçası (tüp + `Display` tuvali + `ScreenLight`), TV'nin tüp çukurunda
    (`CRT/Body/Screen`); `Body` yalnız taşıyıcı. Telsizde ayrı ibre/düğme yok: `CrtInstruments.dial/needle/tune` boş, `DialLight`
    `Radio` kökünde. KOS aşama 8'den beri `SM_Radio`'nun LOD0–4 renderer'ları ahize kordonu çıkarılmış türev mesh'leri çizer
    (`SceneMeshes/Radio/SM_Radio_LOD*_NoCord`, prefab örneğinde mesh geçersiz kılması; kordon kanat ve CRT arasında yer bulamıyordu).
  - Model entegrasyonu 2: masa lambası (`Desk/Desk lamp/SM_Lamp`; ışık `Desk lamp light` abajurun ağzında), fincan (`Desk/Mug/SM_Cup`),
    kapı lambası (`Bunker door/KnockLamp/SM_SmallLight`; `SceneMeshes/KnockLight` kafes + cam, cam `DoorProp.lamp`), kurtarılan bölgeler
    panosu (`Shell/Freed board/CorkBoard/SM_Board`) ve sığınak panosu (`Planning board/PlanningBoard/SM_Board (1)`). Panolarda Rev3
    modeli (parçalar, çapalar, yazılar) mesh'siz iskelet olarak kalır; kökler eski baskı yüzü yeni yüze denk gelecek biçimde oturtuldu
    (`BoardLayout.FaceZ` = yeni yüz). Sığınak panosunun işlevsel yüzeyleri `Body/Pano ekleri` (`SceneMeshes/PlanningBoard`).
  - Ayarlar dolabı `SM_PowerBox1` (Ek 4 · E4'e dek odada ve menüde aynı; **bugün yalnız menünün dolabı**, `Giris`'in
    `SettingsCabinetMenu` prefab'ı, GLB'si "Menü sahnesi › Dolap (Ek 4 · E1 3c)"; odanın dolabı Ek 4 · E4'ten beri K9 GLB seti,
    aşağıda "Ek 4 · E4"): `SceneMeshes/PowerBox/PowerBox1*`
    gövde/kapak/kilit; kapak `<model>/Body/Leaf`, kilit `Leaf/Latch`, gövde iç içe Rev3 modelinin altında (hover kaldırma).
    `Interior` 0,70 ölçekli, `Camera anchor` aynı afinle yaklaşır. Menüde (`Giris`) `SettingsCabinetMenu` prefab örneği aynı sahne
    override'larıyla çevrildi (prefab'lar Rev3 dolabını göstermeye devam eder); MENÜYE DÖN yok, kör kapak ve altında YALNIZ OYUNDA.
    Rev6 Aşama 2 (iki prefab birlikte, S2/S3/S7): kapak −118°, kanal sayaçları yok, kanal ve SES lambaları yeşil (CabLamp swap
    `readyLampOff` ↔ `readyLamp`), SES döner düğme (`CabinetToggle.rotary`, KAPALI/AÇIK "switch" bağlamıyla çevrilir), düzen
    rmenu2.js'in sütunlarıyla, CabPlate punto 0,205 (M1'den em ≥ 16 px; plaka yazıya göre genişler, yazı gerilmez), iç levha
    galvaniz (`cabPanel`). Kapağın iç yüzü (sahnede `PowerBox door/Kapak iç yüzü`): lamba ve gösterge arkaları, kablolar, cep ve
    AYAR KARTI (DeskLocText). Sağ tık (sürüklemesiz) kapağı kapatır.
  - Teleks daktilosu (kullanıcının modeli `Assets/Typewriter/Prefabs/Typewriter_FBX_Unity`, `Desk/Teleprinter` altında, çarpıştırıcısız;
    eski Rev3 `Telex` örneği silindi): kâğıt `TelexPaper` silindirden çıkar (kök 13° döndürülüp silindire oturtuldu, türev mesh
    `SceneMeshes/Telex/TypewriterTelexPaper_SM` yalnız ön kâğıt, alt kenarı silindirin altında), rulo `Paper roll`
    (`TypewriterTelexRoll_SM`, eski Telex.obj'nin rulosu, `Teleprinter.roll` harf başına döner) ve besleme şeridi `Paper feed` arkada,
    `Telex plate` (`TelexPlate_SM` + `TXT_Plate` "TELEKS") kapakta. Kökteki DeskTarget kutusu gövdeyle sınırlı, kâğıdın kendi
    `Paper target`'ı var. Devir fişinin çıkış çapaları `Teleprinter/Slip feed/SlipStart, SlipExit` (token
    `shiftClose.slip.typewriterLocal*`); şalterin fiş ağzı (`SlipMouth`) odadan kalktı.
  - Menüde kapı yok (Rev6 Aşama 2); eski menü kapısı, zil, interkom ve son şalter örneği Giris'ten kalktı. Eski Rev3 `DoorFrame`/`DoorLeaf`/`OuterWheel`/`PeepRing`,
    `DoorBell`, `OuterIntercom`, `LandingLamp`, `Stairs` ve `CardRack` prefab'ları hiçbir sahnede yok (manifest hattında duruyorlar).
- Oda, yerleşim ve bileşen bağlantıları sahnede serileştirilir; kalıcı kurucu yoktur (son kurucu `eed2824`'te). Tasarım
  eşlemesi ve değişiklik günlüğü: `Docs/UI_Siginak_Rev3/IMPLEMENTATION_MAP.md` (Revizyon 3, güncel); önceki turlar
  `Docs/UI_Siginak_Rev2/IMPLEMENTATION_MAP.md` ve `Docs/UI_Siginak/IMPLEMENTATION_MAP.md` (ilk tur, poz/kamera ayrıntısı).
- **Malzeme üretimi:** Core `EnableAutomaticProduction` ve `StageProductionMaterial` komutları `Rec`/Replay ile kayıtlıdır.
  `AutomaticProduction` yalnız yeni komutla açılır; eski geçmişte false kalıp eski emir sonuçlarını korur. `ProductionInputs`
  serbest stok hesabına dahildir. Kapanışta uygun tarif/üretici/yer varsa tek kez ödenip tek ürün depoya eklenir. Sunum
  `ProductionMaterials` kartlarıyla yalnız bu durumu gösterir. Eğitim işaretleri sahnede serileştirilmiş kalem halkalarıdır.
- **Teleks şeridi, sayaç plakaları, İFŞA penceresi, rehber işaretçisi (Rev6 Aşama 3; `Docs/UI_Rev6/rapor/asama3.md`):**
  - **Alt teleks şeridi** (`SiginakHud/Telex strip`, `TelexStrip`): bütün pozlarda kalıcı 960 × 44 kâğıt şerit, alt ortaya çapalı (y 15),
    iki uçta üçer delik (adım 12; `space.telexStrip`). Son satırı gösterir: kod (CP 700 19 #6E665A), tür etiketi (`colors.telexKind.*`),
    durum ve ileti. Yeni satır `motion.telexStripInS` (0,15 s) aşağıdan kayar, art arda gelenler en az `motion.telexStripMinHoldS` (1,2 s)
    kalır. Kuyruk ve gizlenme yok; `TelexFeed` her satırı şeride verir (eski "yalnız kâğıt okunmuyorken" koşulu kalktı). `Restore(line)`
    kayıttan devamda son satırı animasyonsuz koyar, `Settle()` kare çekimi içindir. Şerit yalnız oda ışığıyla kararır
    (`TelexStrip.RoomLight`, 0–1; `OpeningSequence` yazar, şeridin `shade` örtüsü 1 − ışık); modal karartmalar (OP, FIN, aday ekran kartı)
    şeridin üstünde biter (alt 59 px açık).
  - **Tür etiketi (S27):** `TelexTag` { None, Devir, Belge, Karar, Kapi, Olay, Rapor, Harekat } ve `TelexLine.ai`; `TelexFeed.Post(...,
    tag, ai)`. Çizim: `kod · ETİKET · DURUM · ileti`; durum etiketle aynıysa yinelenmez; `ai` satırında etiket yerine kırmızı durum metni
    (`status.threat`). Kırmızı yalnız YZ ve tehdit: "Failed → kırmızı" kuralı kalktı (YAPILAMADI artık kırmızı değil); `TelexKind`
    korunur (`ShiftReportBuilder` Failed'ı süzer). Kâğıda etiket basılmaz. Yan dosya `SiginakDeskStore`'daki eski satır None/false açılır.
    Damga renkleri (S22): KUŞATMA `stamp.siege`, BASKINA HAZIR `stamp.ready` yeşil, DURDU `stamp.stopped` amber.
  - **Üst kenar satırı (S26):** `EdgeLine` ve `SiginakHud/Edge line` silindi; `SiginakDesk`'in şerit kolları ve "VARDİYA {0:000} · FON …"
    dizgisi kalktı (`CounterBank.Face` durur).
  - **Sayaç plakaları:** `CounterPlate` (`Runtime/Siginak`, prefab `Prefabs/Rev3/desk/CounterPlate.prefab`; `CounterBank.Plate(slot)`,
    `ConfigurePlates`): sayaç rafının önünde, K1 kamerasına dik krem emaye plaka; kök dünya tuvali, bir birim K1'de bir piksel. Yükseklik
    26 px (`space.counterPlate.hPx`), yazı CP 700 16 (`type.counterPlateLabel`), genişlik sütun (124 px) ya da yazı + iç pay (TR 13, EN 8)
    hangisi büyükse; yazı sığmazsa plaka genişler, punto küçülmez. Komşular çakışırsa `CounterBank.LateUpdate` → `CounterPlate.Spread`
    en az 6 px açar (EN RAW MATERIALS / FREE REGIONS). Işıksız; renkler yerindeki ışık çarpanı (0,85) × `TelexStrip.RoomLight` ile.
    Yazının kaynağı nesnedeki `DeskLocText`. (Ek 4 · E2'de değişti: sabit genişlik, EN 40 px, yayıcı yok, PostWorld; aşağıda.)
  - **İFŞA penceresi (S72):** `ExposurePanel.windowTop/windowBottom` (3B TMP, CP Bold, ışıksız kırmızı `exposure.window.ink`; koyu cam
    `Exposure window.mat`), `ShowWindow(top, bottom)` yalnız değişeni yazar. Metni `SiginakDesk` `ShelterEventSnapshotBuilder.ExposureWindow(sim)`
    ile yazar (salt okuma; öncelik: konum çözüldü → Mars finali → "İFŞA e/eşik"). Pano 0,58 × 0,226 m (`layout3d.exposureBoard.size`),
    KONUM lambası ve plakası camın sağındaki sütunda; ölçüler `exposure.window.*`. (Ek 4 · E2'de pano İFŞA kutusu oldu; aşağıda.)
  - **Rehber işaretçisi:** `TutorialPointerView` hedefin ekran dikdörtgenine dört sarı köşe parantezi çizer (`guide.marker` #F5D646,
    6 px, 1 Hz, opaklık %70 → 100) ve aralarında ince soluk çerçeve; tıklamayı yutmaz. (Ek 4 · E2'de masa kipi değişti; aşağıda.)
  - **Harita adları (S33):** `space.mapGen.labelSize` 48/45/42 (`GeneratedMapLayout.Metrics.FontTiers`); adın yatay em'i K1'de ≥ 14 px
    (`space.mapGen.labelMinScreenPxK1`; ölçü `Rev6MapLabelK1Tests`).
  - **Görev fişi, paftalar, kadro raporu (3.10, 3.11):** `OperationSlip` 600 × 944 sabit kâğıt (`space.slipW/slipH`; bilgi fişi içerik
    boyunda), sektör satırları başlıktaki 01/02/03 kutularına indi (`SectorBox`: ✓ alındı, ▶ sırada sarı zemin, kilit, ✕ yeniden işgal;
    kuşatılan kanat `stamp.siege` çerçeveli), `Overflowing` testlere söyler. Paftaların yeri `FacilityPlanBandLayout.Solve` (statik, saf):
    fişin karşı tarafında alt köşe; düz diziliş sığmazsa (dar oran, kadro raporu açık) yelpaze, tek pafta sığmazsa gizli. Paftada lejant
    (`PlanLegendEntry`, en çok 4; `FacilityPlanBuilder`), durum ("dinleme bekleniyor" / "plan biliniyor"), ölçek, A–H/1–8 kenar adları,
    PLAN YOK damgası `space.planSheet.stampDeg` (+8°). Kadro raporu fişin üst iç köşesinde (`SquadReportSlip.Place`).
- **Ek 4 · E2: oda kabuğu, K1 (1–2 Aralık 2026; rapor `Docs/UI_Rev6/uygulama_ek4/raporlar/E2/E2_rapor.md`):** oda Ek 4 paketinin §5.1
  yerleşim tablosunda, K1 tasarım karesine kalibre. Yukarıdaki Rev6 Aşama 3 maddelerinden değişenler burada; çelişirse bu madde geçerli.
  - **Görüntü hattı:** DeskGame `Main Camera`'da `allowMSAA` açık, AA None (MSAA 4× URP varlığından; E2 K1) ve renderer indeks 2:
    `Assets/Settings/PC_Renderer_Oda.asset` (`PC_Renderer`'ın kopyası). `PC_RPAsset` listesi [PC_Renderer (varsayılan),
    PC_Renderer_Menu (Giris), PC_Renderer_Oda (DeskGame), PC_Renderer_Oda_K9 (K9 pozu), PC_Renderer_Baskin (Baskin)]; `Mobile_RPAsset`'te oda renderer'ı yok.
  - **Post sonrası dünya katmanı `PostWorld` (kullanıcı katmanı 8):** yalnız `PC_Renderer_Oda` ayrı çizer: RenderObjects "Rev6 PostWorld"
    (After Rendering Post Processing, Transparent, yalnız 8. katman, derinlik testi LessEqual, derinliğe yazmaz); opak ve saydam maskeler
    8'i dışlar. Bu katmandaki nesne ton eşlemeden, bloom'dan ve vinyetten geçmez: tasarım parlak yüzeyleri son işlemden sonra boyadı,
    ışıksız yüzey Neutral tavanında L\* ≈ 83'te kalıyordu. Önünden geçen opak nesne onu örter
    (`ShiftClosePlayTests.Slip_Returning_InFrontOfCounterPlates_HidesThem`); bir şeyi "üstüne boyamak" gerekirse nesne derinlikte öne
    alınır (sayaç plakaları rafın üst kenarının 14 mm önünde, `space.counterPlate.k1.plateZ` 1,490). Öbür renderer'lar bütün katmanları
    normal geçişte çizer: Giris ve Baskin'de 8. katmanda nesne olmamalı (bekçi `Rev6Ek4RoomTests.PostWorld_LayerOnlyInRoomRenderer`).
    Renk doğruluğu ±2 sRGB düzeyi (B10G11R11 ara tampon). `Rev6Son` aynı olayda, özellik listesinde önce.
  - **Katmandakiler:** altı sayaç plakası (`CounterPlate`, prefab katman 8); masadaki devir fişinin yüz tuvali (kâğıt Image'ı #E4DCCC ve
    yazılar; `SlipPostWorldPaper` daktilodayken kâğıdı çıkışın `belowExitMm` (30 mm) altında keser, token `shiftClose.slip.postWorld`);
    EVRAK dik levhası (ışıksız saydam `e2_evrak_levha_pw`, kuyruk 2990 < yazının 3000'i). Işıksız yüzeyler oda ışığına iki yoldan uyar:
    `CounterPlate` kendi boyar (`lightFactor` × `TelexStrip.RoomLight`); yeni `PostWorldRoomLight` (Runtime/Siginak) bağlı Graphic'lerin
    rengini ve renderer'ların `_BaseColor`'ını `Clamp01(TelexStrip.RoomLight)` ile çarpar (renderer'da MaterialPropertyBlock, ışık tamken
    blok kalkar, paylaşılan malzeme değişmez; Edit modunda çalışmaz). Sahnede iki örnek: fişin kâğıdı ve EVRAK levhası.
  - **Sayaç plakaları (yukarıdakinin yerine):** sabit genişlik (`columnPx` = `space.counterPlate.k1.wPx`), kök pivotu üstte; TR 26 px tek
    satır, EN 40 px ve sarar (`space.counterPlate.hEnPx`, `lineStepEnPx`, `padXEnPx`), aşağı uzar; `lightFactor` 0–1,2
    (`colors.counterPlate.lightFactor`); gölge sabit, yumuşak 9 dilim `ui_soft_r4` (`Tools/ek4/plaka_golge.py`,
    `space.counterPlate.shadow`); `CounterBank`'ın yayıcısı (`Spread`) kalktı. Yer ve ölçek K1 izdüşümünden (`space.counterPlate.k1`;
    paketin kfix tablosu `k1.counterPlates`).
  - **Teleks şeridi:** `TelexStrip.Format` kodu ve tür etiketini `<b>` ile kalın basar (CP-Regular SDF'in ağırlık tablosunda 700 →
    CP-Bold SDF; sahte kalın yok), durum ve ileti ince (YZ/tehdit satırında durum kırmızı ve kalın); aralıklar
    `space.telexStrip.gapCodePx`/`gapTagPx`. Yazının dinlenme yeri sahnedeki `Text` y'si (`RestTextY`; taban 1050 = şeridin üstü +
    `space.telexStrip.baselinePx`); `Update` yalnız yeni satırın kayma payını ekler. Katmanlar: Fill (#EFE4BC), `Bottom line` (2 px opak
    #D3C9A5), delikler, Text, Shade (oda ışığı örtüsü); Edge, Shadow ve Grain kapalı.
  - **İFŞA kutusu (K29–K32; yukarıdaki pano ve KONUM sütununun yerine):** kök (0,3375; 1,0565; 2,27), 45 mm derin kutu. `ExposurePanel`'in
    yeni alanları: `caps` (hücre başına kare amber kapak; sönük hücrede görünür, yanınca kalkar; mercekler `cells`), `count` ("n/6" sayı
    penceresi, `ShowCount`; metni `ShelterEventSnapshotBuilder.ExposureCount(sim)`, salt okuma) ve `title` (İFŞA plakası; harf aralığı
    dile göre `ApplyLanguage`, `layout3d.exposureBoard.inner.titlePlate.cs`/`csEn`). Alt yuva (`Frame/Window`) bugünkü metinleri gösterir
    (`ExposureWindow`; S-E2-2 varsayılanı). KONUM lambası kutunun tepe kubbesi (`Frame/Tepe lambası/Kubbe`, glow onun çocuğu; mesh'ler
    `Rev6Ek4RoomMeshes.BuildBeacon`); "KONUM" levhası kapalı.
  - **KURTARILAN BÖLGELER:** `FreedRegionsBoard.Show(IReadOnlyList<RegionCardData> regions, bool animate)`: on iki yuvada bütün bölgeler
    simülasyonun sırasıyla (yuvada fiş: `strip`, `stripName`), özgür olan damgalı büyük karta döner (raptiye yuvanın), kurşun kalem notu
    gösterilmez. Veri `SiginakDesk.FreedBoardData(sim)` (salt okuma). Işığı `SiginakRoom/Freed board lamp` (`lights.freedBoardLamp`;
    PoseLighting'de yalnız K1'de açık; çerezli, gölgesiz, panonun sağ-alt-önünde görünmez dolgu); `boardLamp` K1'de kapalı.
  - **Tuşlar ve vardiya plakası:** `StationKey.ActiveJewelLit(theme)` (token `stationKey.activeJewelLit`, false: dinlenmede üç mücevher
    sönük), `ShiftPlate.ReadyLineShown()` (`shiftClose.states.ready.plate2Shown`, false: hazırda görünen ikinci satır boş; `Text` ve
    üzerine gelme satırı aynı). MASA simgesi elle çizilir (`Tools/ek4/tus_simge.py` → `Art/Siginak/Textures/tx_key_desk.png`;
    `SiginakTextureBaker.HandDrawnKeyIcons` onu üretmez), karosu `Rev3TextureBaker.BakeKeyIcon("desk")` ile tek başına pişirilir.
    Vardiya şalterinin çarpıştırıcısı iki kutu (gövde; kapak ve kol; `layout3d.shiftSwitch.colliders`): K1'de EVRAK'ın görünen yeri
    tepsiye tıklanır.
  - **CRT:** kanal satırı ("TELSİZ · KANAL 07"; `CrtScreen.channelSize`, boşsa gizli). Satırların sönük fosforu: masadaki monitör
    `crt.deskPhosphorDim` (#88C09C; `CrtScreen.Bind`), baskın geçişinin düz katmanı (`SiginakCrtOverlay`) `crt.phosphorDim` (#5E9C73; sahne
    değeri, tasarımın K5b'si). Ekranın zemini `CRT/Body/Screen` (`crtScreen.mat`, URP/Lit) ve onu aydınlatan ışıklardan (ScreenLight,
    tavan, masa lambası) gelir; `Display` tuvalindeki `Scanlines` (siyah, α 0,3) ve `Vignette` yalnız karartır. CRT'nin yeri E3'te.
  - **Rehber notu ve işaretçi (K42):** `TutorialNoteView` iki görünüş tutar: masada sahnedeki (Ek 4: sağ üst, 376 px, Kalam 400 19 koyu,
    sarı bant), baskında `raidLook` (Ek 4 öncesinin kopyası; E5'e dek). `SetRaid(bool)` görünüşü değiştirir; `SiginakTutorial.UpdatePointer`
    kipi işaretçiye de verir (`TutorialPointerView.SetRaid`; masa değerleri temadan: `guide.frame`, `guide.tab`, `guide.marker.armPx`,
    çerçeve rengi `guide.frame.color`; baskında `guide.marker.color`). `TutorialAnchor`'ın isteğe bağlı yerel çerçeve kutusu
    (`frameCenter`, `frameSize`; `ConfigureFrame`): işaretçi renderer sınırına değil o kutuya oturur (sayaç rafında tasarımın dikdörtgeni).
  - **M3 kısa dönüşünün radyal örtüsü (K5):** `OpeningSequence.radialShade` (`[SerializeField] Image`; `SiginakHud` indeks 1: siyahın
    üstünde, ATLA plakası ve teleks şeridinin altında; ışın almaz). Yalnız menüden gelen kısa dönüşte (`deskAt` > 0). Doku çalışma anında
    bir kez (`BuildRadialTexture`, 512 × 288; `motion.entrance.m3.radial`: merkez, r0Px, r1Px, α(r) durakları, a = 1 − (1 − α)^linearK,
    linearK 1,8). Oda K1 tarifine vardığı ilk kareye dek tam, sonra `motion.entrance.m3.radialFadeS` (0,6 s) içinde düz çizgiyle söner;
    açılış bittikten sonra da sürer, kilit eklemez. Yeni harekâtta, menüsüz kayıttan devamda, Stop, Skip ve FadeOut'ta yok. E1'in
    zamanlaması aynı (`deskLampAtS` 1,2, `motion.opening.returnS` 0,6). `OpeningSequence.deskLamp` sahnede bağsız (HEAD'de de; E3).
  - **Oda malzemeleri ve mesh'leri:** kalıcı, idempotent editör yardımcıları `Rev6Ek4RoomMaterials` ("Corrigible/Rev6/Ek 4/Oda
    malzemeleri"; `materials.room.e2.*` → `Art/Rev6/Ek4/Oda/Materials/e2_*.mat`; `shader`, `surface: transparent`, `queue`,
    `emissivePower` anahtarları; `e4m_*` kaynaklarının Occlusion'sız kopyası) ve `Rev6Ek4RoomMeshes` ("… Oda mesh'leri ve çerezi": pano
    gövdesi, özgür kart, pano çerezi, damga halkası, tepe lambası, lamba prizi ve kablosu → `Art/Rev6/Ek4/Oda/{Meshes,Cookies,Textures}`).
    Sahne kurmazlar. Malzemeler DeskGame örneklerinde yuva yuva geçersiz kılınır (`layout3d.*.materials`,
    `layout3d.counterBank.materialSlots`); ortak Rev3 malzemeleri ve prefab varlıkları değişmez.
  - **Yerleşim ve bekçi:** kök pozları `layout3d.*` tokenlarında (uygulanan değerler). PROMPT §8.1'in tasarım değerleri belge kaydı
    `layout3d.k1.design` (ve E2 öncesi `designToday`; okuyan kod yok). Bekçi `Rev6Ek4RoomLayoutTests.Scene_Section51_RootPosesMatchTokens`:
    §5.1'in 16 nesnesi ve E2'nin taşıdığı 5 süs (tablo `Section51`: yol, konum tokenu, yaw ya da euler, ölçek, `layout3d.k1.design`
    anahtarı); ±1 mm, ±0,1°, ölçek ±1e-4; bütün sapmalar tek iletide. Harita (K19) dışarıda, kilidi `SiginakRoomTests`'te. Aynı sınıfta
    görünmemesi gerekenler (`K1Hidden_NotDrawnInK1`), K4 frustumu (`K4Frustum_NothingButTheBoard`) ve adım adım sahne = token savları.
  - **Oda yerleşimi (dünya):** planlama panosu sol duvarda (−2,171; 0; 1,16), Y 270° (K1 kadrajının dışında; panoya SIĞINAK tuşuyla);
    son şalter (1,33; 1,153; 2,30); ayarlar dolabı (2,06; 1,176; 2,30), E4'e dek geçici; KLS çapası (0,901; 1,293; 1,472); duvar şablonu
    (−1,5516; 1,744; 2,30), ışıksız; doktrin afişi (−0,0615; 1,3507; 2,30) × 1,09; YZ ALARMI (−0,456; 1,078; 2,258) × 1,395; sayaç rafı
    (0,0045; 0,049; −0,1415) × 0,935; anahtar rayı (−0,0365; 0,76; 0,8163) × 0,965; teleks (−0,8332; 0,76; 1,0799), Y 338,68°, model
    × 0,9665; EVRAK tepsisi (0,7438; 0,76; 1,1778), Y 356° + dik levha (`Paper tray/EVRAK levhası`); masa lambası duvar rafında
    (`Desk/Desk lamp` (0,8699; 0,86228; 2,0777), Y 57,49°, × 1,1365; `Shell/Lamp shelf`, `Lamp socket`, `Lamp cable` çarpıştırıcısız);
    CRT yerinde (1,3436; 0,76; 1,915), Y 35° (E3). Tebeşir çetelesi ve çocuk resmi sol duvarda (K1 ve K4 dışında); `Shell/Pipe run`,
    `Junction box` ve fincan kapalı.
- **Ek 4 · E3: istasyonlar ve kâğıtlar (2–5 Aralık 2026; rapor `Docs/UI_Rev6/uygulama_ek4/raporlar/E3/E3_rapor.md`):** harita pozu,
  OP, FIN, K6, kapı, olay tutanağı, kabul tezgâhı ve K4 panosu paketin tasarımına; geliştiricinin 3 Aralık düzeni. Yukarıdaki E2
  maddesinden ve daha eski maddelerden değişenler burada; çelişirse bu madde geçerli.
  - **Oda yerleşimi (E3 sonu):** sol duvarın iç yüzü x −2,356 (`layout3d.shell.leftWallX`; zemin, tavan ve ön duvar şeridi üç parça,
    `layout3d.shell.stripX/stripZ`); harita kökü `Desk/MapMount` z 1,2383 (`layout3d.mapMount`; ön kenarı tuş rayının 1 cm arkasında,
    `railClearM`); sayaç rafı z 0,0233 (`layout3d.counterBank`, haritanın 9,9 mm arkasında, `mapClearM`; gövdesi oda mesh'i
    `e3_sayac_rafi_govde`, eski pirinç ad şeritleri ve vidaları yok, `layout3d.counterBank.bodyMesh`); YZ ALARMI, İFŞA ve tepe lambası
    tasarım yüksekliğinde (`layout3d.k1.wallBoxLiftM` 0); CRT grubu `CRT desk/CRT` E2'nin CrtSpot'unda (yaw 35°): `CRT` (SM_TV_2, ölçek 1,
    yerel y 0,10338) ve altında `Ayak` (SM_Device_1, dünya ölçeği 0,6), kökte iki BoxCollider (CRT ve ayak, DeskTarget "TELSİZ HATTI");
    telsiz `CRT desk/Radio` masanın üst yüzünde (masa yereli 0,208; 0,248; kutusu yalnız telsize, "TELSİZ · K-07"); CRT masasının gövdesi
    oda mesh'i `e3_crt_masasi_govde` (telsiz yükseltisi yok; `CrtTable.obj` Rev3 manifestindeki hâlinde; `RadioSpot` kullanılmıyor);
    alçak EVRAK tepsisi `e3_evrak_tepsi` (`layout3d.paperTray.model`; PaperTray örneğinin Body MeshFilter geçersiz kılması); belge
    çekmecesi `admission.docDrawer.rootPos` (+13,8 cm); kabul tezgâhında `Admission station/KABUL levhası`. Kök pozlarını yerleşim bekçisi
    `Rev6Ek4RoomLayoutTests.Scene_Section51_RootPosesMatchTokens` kilitler (biçim: `local <yol>`, `x <yol>`, `local0`; E3 satırları CRT,
    ayak, telsiz, EVRAK tepsisi, sayaç rafı, YZ ALARMI, İFŞA, tepe lambası, sol duvar, harita, pano, KABUL levhası, çekmece).
  - **Harita pozu ve kâğıdı:** `cameras.map` (0; 2,45; −0,0181) → (0; 0,7616; 1,2065), 54,047°, fovV 27,18: iki raf (üstte plakalar,
    altta tuş rayı) kadrajda, harita yatayda ortada. Harita tuvali, ön fiş, yaralı etiketi, seçim halkası ve taşıma gölgesi PostWorld'de
    (katman 8; `map.paper.layer`). **`MapPaperShade`** (Runtime/Siginak; tuvalin son çocuğu, ön fişte, yaralı etiketinde ve olay tutanağının
    yüzünde de): üç siyah örtü, alfa = 1 − oda ışığı × pozun kazancı (`map.paper.poseShade`: Desk 1/0, Map 1/0,35 düşüş, ShiftClose 0,85/0),
    pişmiş düşüş `e3_harita_dususu`; `Hold(value, weight)`/`EffectiveGain`: pozun kazancının üstüne karışan sabit kazanç (olay tutanağı ve
    sunucu ödülü yazar). Haritanın küçük yazıları `map.smallText`'ten (`LiberationRegionMarks`, `LiberationMapLayer.ApplySmallTextScale`,
    `FrontSlip`, `TeamFigure`; ADAY damgası `GeneratedMapLayout.CandidateDrop`); yerleşimin örtücüleri daktilo, kalem ve anahtar rayı
    (`space.mapGen.occluder*`, harita pikselinde, harita pozu kamerasından ölçülür; `GeneratedMapLayout.ClearOfBands`); yaralı etiketi
    adları örtmeyen yana kayar (`LiberationMapLayer.InjuredTagShift`/`InjuredTagCover`). `SiginakTextScan`'de harita istisnası yok.
  - **Görev fişi ve paftalar:** `OperationSlip`'in K23 düzeni (`papers.k23.slip`; sağdaki fişte başlık aynalı, `MirrorHead`), `slipAt`
    [52; 67]; `FieldMemberFace.SlipLine`; ortak çift çizgi `report.head.rule`; paftalar `FacilityPlanSheet` (harf havuzu: var olan adın
    ilk harfi, iç çerçeve, PLAN YOK), bant `space.planBand` (`at` [36; 148]).
  - **OP (`OperationReportView`):** yerleşim `papers.op`'tan sahneye yazılır; yazı rolleri `type.op*`; KİŞİLER akışı (`peopleGap`,
    `PeopleFlow`); damga `report.stampInk` (çift çerçeve `ui_frame_double_6px_aa` × `papers.op.stamp.frameScale` 0,8); düğme gölgesi
    `space.inkButtonDrop`; karartma siyah, doğrusal α (`report.opDim`); kâğıt +0,30° (`space.opReport.rot`); çizgiler `ui_fill_r0_aa`
    Sliced, kutu = mürekkep × 4/3; numara `V.{0:000}`; `Settled` (salt okunur; kare zinciri).
  - **FIN:** Bridge **`OccupationGridBuilder`** (salt okunur: RaidLog + kuşatma günlüğü, savunma kapalıyken anlar `S.Hist`'le; `HistPoint.Day`
    öz denetimi, `GridVerified`); `OccupationGrid` (MaskableGraphic; kâğıt-yerel px, tarama dokusu, yumuşak kenar, `Drawn`; n ≤ 46 adım
    15, n > 46 adım 690/n); `FinalReportView`'ın ana sayfası (ızgara, sağ sütun akışı ve sıkışma seviyeleri, HAREKÂT/SİCİL sütunları) ve
    SİCİL ikinci sayfası (`mainPage`/`recordPage`, Tab, ←/→, iki sekme; etkin sekmenin çizgisi `report.page.tabActiveInk`); yerleşim
    `papers.fin`, yazı rolleri `type.fin*`, mürekkepler `colors.report.fin`; neden damgası `PlaceReason`; `Settled`.
  - **K6:** `HandoverSlipFace` tasarımın tabanlarıyla dizer (`shiftClose.slip.screenMetrics`), çift çizgi `InkLine`, desenli çizgiler
    `PatternLine` (`held_slip_dots/dashes`), iki alanlı başlık, satır içi uyarılar (`HandoverSlipWarning.TextXMm`), sığmayan fişte sıkı
    ikinci geçiş (`Tight`); ekran kâğıdı `HeldSlipPaperBaker` tokendan (`shiftClose.slip.paper`, `.rules`); alçak tepside
    `CampaignWear.traySheetLow/High` 0,0339 / 0,0636, geç yığın bloğun üstünde, `EvrakTray.SlipDropPose` üst kâğıdı izler, EVRAK lambasının
    yanık camı `e3_evrak_lamba`.
  - **Kapı, çekmece, olay tutanağı:** kafes lambası `layout3d.door.knockLampLocal` (başlığın ortasında); interkom ve buğu camı yok; K8
    kamerası `cameras.door` belge kaydı (FOV 53,1); çekmece lambası ve şalteri oda mesh'leri (`Rev6Ek4RoomMeshes.SaveDocDrawerParts`;
    çarpıştırıcı `model.lever.collider`); çekmece spotu `lights.drawerSpot.*` (`drawerLocalEuler` 56,2°, koni 20,5/17,94°). Olay tutanağı
    ve sunucu ödülü yüzü `ShelterEventPaperFace` (240 × `shelterEvent.paper.heightMm` 145,2 mm; ölçüler `shelterEvent.layout.*`; sıkı
    yerleşim `Compact`; iz `LayoutStamp`; kıskaç `UIVerticalGradient`; KARAR düğmesi sabit `DeskLocText`); `ShelterEventPaperView`
    `Busy` iken PostWorld (ele gelirken, elde, iz basılırken, dönerken, dosyalanırken; kökteki `MapPaperShade`'i `Hold` ile sürer,
    `shelterEvent.paper.drawerGain` 0,97); K8D el yerleşimi `shelterEvent.hand.k8d.*` (`DocReadFocus`), K8D kamerası `cameras.K8D` (fov 38).
  - **Kabul tezgâhı:** KABUL levhası (oda mesh'leri `e3_kabul_levha`, vidalar; iki ışıklı 3B TMP + `DeskLocText`; EN'de `LocVariant`
    genişletir; görünmez gölgesiz dolgu `signFill`, yalnız poz 8); AdmissionPanel görünmez; `CandidateGroupView` kaldırma yolu dinlenme →
    `admission.mouth.lipLocal` → ağzın içi (`stowLocal`; `lipAt`'ten sonra gizli), aday sırası `CardLocal`, `SlipLocalFor(n)`,
    `CardRotDeg(i)` (`admission.candidates.*`, `three`); `StampDecision.UsedLocal` = `admission.stamp.usedLocal` (keçede),
    `UsedPathPoint` (doğrusal + up × `admission.stamp.arcMm` × sin(π·e)); katlanışta damga raf ve araçlarla gizlenir; okuma kartı
    `admission.readCard.layout.*`, gölge `e3u_okuma_golge`, kademe adları `CandidateData.TierName`. `DeskLocText` bağlamlı kaynak
    (`metin@@bağlam` → `DeskLoc.Ctx`).
  - **K4 panosu:** ölçek C (pano × 0,918, 1,132 px/mm); `BoardLayout` kökeni (−0,545; 1,609), iç alan 1360 × 870 (dört const "her ölçü
    tokendadır" kuralının belgelenmiş istisnası, `board.innerMm`). Kâğıtların, bantların, defterin, dosyanın ve depo kartlarının bugünkü hâli
    aşağıdaki "Ek 5 · K4 panosu" maddesindedir; E3'ün KAYIPLAR zarfı ve BOŞTA bandının çizgisi kalktı. HURDA cephane kutusu (`HurdaBin`;
    bırakma hacmi gövde + kapak). Pano lambası `board.lamp.modelPos/tiltDeg/cookie/k4Recipe` (0,61 m, #FFE6C4 (E4C; E4'te
    #FFDCAE), çerez `Art/Rev6/Ek4/Oda/Cookies/e3_k4_pano_cerezi.png`, `Tools/ek4/k4_cerez.py`; HURDA kutusu için `kutu` alt komutu).
  - **K1 ayrıntıları:** teleks şeridi köşesiz (`space.telexStrip.cornerPx` 0, `ui_frame_1px_r0`); İFŞA eski şerit hücrelerini ve gövde
    lambasını örnekte kaldırılmış GameObject geçersiz kılmasıyla bırakır; İFŞA'nın mercekleri `materials.room.e3.ifsaMercek/ifsaMercekBos`,
    alarm bölgesinin kesik kenarları `ExposurePanel.alarmRims` (PostWorld, `exposure.cellLens.alarmRims.enabled`); YZ ALARMI başlığı
    `e3_krem_alarm`; `OpeningSequence.deskLamp` bağlı (lambayı yalnız açılış ve menüye dönüş karartması sürerken yazar; taban o anın değeri);
    sayaç plakaları rafın Body yerelinde eğik yüzde (`space.counterPlate.k1.rackMount`; EN kaldırması `CounterPlate.Layout`), altısı 140
    birim, `CounterPlate` genişlemez (sığmayan yazıda yalnız harf aralığı daralır).
  - **Oda mesh'leri yöntemi (`Rev6Ek4RoomMeshes`):** Rev3 manifestine bağlı bir modelin parçası silinecekse OBJ düzenlenmez; oda mesh'i
    üretilir (prefab mesh'inin kopyası, alt mesh sayısı ve sırası korunur, kullanılmayan köşeler atılır; uv boyutu kaynaktan) ve sahne
    örneğine MeshFilter geçersiz kılması yapılır (`SaveCounterRackBody`, `SaveCrtTableBody`, `SaveEvrakTray`, `SaveDocDrawerParts`,
    `SaveAdmissionSign`, `SaveBoardK4`, K4 kitleri). `SaveMeshAsset` var olan mesh'e yazınca GPU tamponunu da yeniler (köşe sayısı aynı
    kalınca eski geometri çiziliyordu). `Rev6MeshKit.Reserve(anahtar)` geometrisiz anahtarın alt mesh'ini korur. `Rev6Ek4RoomMaterials`
    iki kök okur (`materials.room.e2`, `.e3`; `Build(kök)` kökün bütün malzemelerini yeniden yazar).
  - **Kare zinciri (E3):** yeni fikstür adımları K3t (K23/K23-EN; tohum 86), K4t (K4), S6t (K6), A1t (K8A), ER2 (K8R), O1t (OP), FR3 (FIN;
    FR3s = FIN-sicil); bilgi ve ölçüm kareleri K1i (İFŞA 2/6), ER1k, S6r, `K1r-EN`, `K5a` (C1), `K5a-baskin` (C3); Rev3 adımları (K3b, K4j,
    S6, D3, D4, A1, AR3, ER1, O1, FR1) anlamını korur; Ek 4 adımları kareden önce `RoomSteady` bekler; kâğıt kartlarının adımları
    `<kart>_kagitlar.json` yazar; `Rev3CaptureSet.Start` kanıt kökünde `allowEvidence` olmadan reddeder.
- **Ek 4 · E4: oda, ayarlar dolabı, son şalter, harita ve ışık (5–7 Aralık 2026; rapor `Docs/UI_Rev6/uygulama_ek4/raporlar/E4/E4_rapor.md`):**
  yukarıdaki E2 ve E3 maddelerinden ve daha eski maddelerden (özellikle model entegrasyonundaki `SM_PowerBox1` dolabı ve aşağıdaki
  "Ayarlar dolabı") değişenler burada; çelişirse bu madde geçerli.
  - **Ayarlar dolabı (K9):** `Settings cabinet` (`Siginak/SettingsCabinet.prefab` örneği) → `Rev6_K9_kok`: K9 GLB seti
    (`Art/Rev6/Ek4/Oda/K9/Glb`, prefab'lar `Prefabs/Rev6Ek4/Oda/k9_dolap_govde`, `k9_dolap_kapak`, `k9_duvar_ve_boru`, malzemeler
    `e4k9_*`), `GLB_kok`, `Pivot_kapak` (kapak −118°), `Interior`, `Camera anchor`. Dolap kökü x 1,666 (geliştirici kararı, PROMPT
    1,97). Kontroller GLB düğümleriyle: dört sürgü (`CabinetFader`; Slide Y ± 0,065, dB ibresi), SES ve DİL ± 45° (`CabinetToggle`,
    `CabinetSelector`), MENÜYE DÖN `ShiftSwitch`'in eski kipiyle GLB düğümlerinde (`Cover hinge`; `CabMenuButton` örneği yok). Eski
    `Body` ve Rev3 `Cab*` örnekleri prefab'dan silindi (adım 11); Rev3 iç içe modeli, eski kanat, panel ve düğme ilkeleri E6'da. Tokenlar
    `k9.cabinet.*` ve `cameras.K9.*` (çapa dünya (1,586; 1,530; −0,050), fov 24, near 0,05). Bekçiler
    `K9Cabinet_ClearOfWallSwitchMainLine` (yedi madde) ve `Cabinet_LeafSweep_ClearsCrtAndRadio`.
  - **K9 pozunun ortamı ve post'u (`SiginakPosePost`, `SiginakRoom/K9 post`):** poz 6'ya girerken `RenderSettings`'in anlık görüntüsü
    alınır; ortam Custom kip, Trilight SH'ı ile roomenv SH'ı (`Rev6AmbientSh` varlığı) 0,25 s'de karışır, yansıma roomenv küpüne
    (şiddet 0 → 1), yerel sonda yalnız bu sürede açık; `K9 post` hacmi (`Settings/RoomK9VolumeProfile`: ACES, postExposure, Bloom)
    ağırlık 0 → 1; kameranın renderer'ı URP listesinin 3. öğesi `PC_Renderer_Oda_K9` (oda renderer'ının yalnız SSAO'su farklı kopyası;
    liste 0 `PC_Renderer`, 1 `PC_Renderer_Menu`, 2 `PC_Renderer_Oda`, 3 `PC_Renderer_Oda_K9`); beton duvarlar (`walls`) roomenv SH'ını
    envK 0,12'yle renderer başına ışık sondasıyla alır; teleks kalın (`TelexStrip.SetBold`). Çıkışın son karesinde hepsi girişteki gibi
    geri yazılır. Işıklar `k9Ceiling` ve `k9Fill` yalnız poz 6'da; gölgeleri Custom Shadow Layers ile yalnız rendering layer bit 3'teki
    renderer'lara (dolap, son şalter) düşer.
  - **Son şalter (Ek 3; `Prefabs/Rev6Ek4/LastSwitchEk3.prefab`, parçalar `Prefabs/Rev6Ek4/Salter/son_salter*`):** `Shell/Last switch`;
    şalter grubu (şalter, levha, ANA HAT) x −0,245. Görünüşü `LastSwitchLook` sürer: `Resolve` saf öncelik tablosu (final > on iki
    bölge özgür değil > bekleyen karar > sunum kilidi > çekilebilir), KİLİTLİ bandı, mühür, lamba camı ve nokta ışığı, finalde asma
    kilit; `ShiftSwitch`'in `lockBand`/`readyLamp` alanları son şalterde boş. Girdiyi `SiginakLastSwitch` (Bridge)
    `LastSwitchViewBuilder`'dan verir. `LastSwitchPlate.Fit` yalnız yatay hizayı yazar (Ek 3 tabelası Baseline). ANA HAT
    `SiginakRoom/Shell/Main line`; GLB'nin kanal ağzı gizli (`lastSwitch.model._conduitStub`). `LastSwitchShake`
    (`SiginakHud/Last switch shake`) `ShiftSwitch.Denied`'ı dinler, mühürlü tıkta altı yay çizer (yalnız sunum). KLS'nin iki ışığı
    (`switchKey`, `switchFill`, poz 11) yalnız rendering layer bit 4'ü aydınlatır.
  - **Masa lambası ve köşe borusu:** lamba, ışığı (`deskLamp.target`) ve rafı 0,10 m sola. Boydan boya köşe borusu ve kırmızı çark
    (`layout3d.cornerPipe`) koyu oda kopyasıyla (`Art/Rev6/Ek4/Oda/K8/e4k8_kose_boru.mat`, `Rev6Ek4RoomMeshes.BuildCornerPipeMaterial`;
    K9 duvar borusu GLB'nin malzemesinde), rendering layer bit 5 (32).
  - **Rendering layer bitleri (DeskGame):** 0 Default, 1 `rackFill`, 2 `wallWash`, 3 K9 gölge katmanı (dolap ve son şalter), 4 son
    şalterin ışıkları, 5 köşe borusu, 6 `wallPatch` ve 7 `k9InnerFill` (E4C); sekiz bitin hepsi dolu. Maske renderer başına tektir: bir
    alt mesh başka katmana girecekse mesh bölünür.
  - **Üretilmiş harita:** `GeneratedMapLayout.Compute` her bölgeyi yerleştirir (son çare `Placement.Forced`, düşen parçalar `Dropped`),
    seyreltme `space.mapGen.thin`, MRV ve onarım (`Repairs`), lejant köşesi ve ölçeği (`LegendCorners`, `LegendScale`;
    `LiberationMapLayer.LateUpdate` taban ölçeğe göre denetler), S-07 piyon gölgesine konmaz (iki geçişli kural). ADAY ve YENİDEN İŞGAL
    damgaları satırın puntosunda (`map.smallText.*`, `LiberationRegionMarks`). Palet `colors.map.*`, `colors.mapLiberation.land`, kâğıt
    `Art/Siginak/Map/map_base_krem@2x.png`, okra tarama; lejantın işgal karesi `GeneratedMapRenderer.StyleLegend`. Kâğıdın kenar
    kararması `Liberation marks/Lamp` katmanından. `LiberationMapLayer.SetMap` aynı harita nesnesinde yeniden kurmaz. Raporların
    karartması `report.opDim` 0,81, `report.dim` 0,87.
  - **Oda malzemeleri ve dolgular:** üçüncü malzeme kökü `materials.room.e4` (`e4_*.mat`; `Rev6Ek4RoomMaterials.Build(TokenRootE4)`);
    kapsamlı dolgular `wallWash` (bit 2) ve `rackFill` (bit 1) poz 0'da, ampulle aynı kırpışma (`PoseLighting.bulbFillIds`); görünmez
    dolgular (`feltFill`, `drawerFill`, `belgeFill`, `signFill`) yalnız kendi pozlarında (`PoseLightRecipe`); kafes lambası
    `DoorProp.lampIntensity` 0,28 (`layout3d.door.knockLampIntensity`); çekmece × 0,93 (`admission.docDrawer.scale`).
  - **Kâğıtlar:** çift çizgi `report.head.rule.*` (`boxPerInkThin` 1,8; `HandoverSlipFace` oranları temadan okur);
    `ShelterEventPaperView` tepsiye ya da tablaya inince `shelterEvent.motion.crossfadeS` (0,3 s) çapraz geçiş yapar (örtücülük
    (1 − t/0,3)², sunucu ödülü de); tarif defterinin sayfası oda kopyası (Ek 5'te mesh ve dokusu yenilendi).
  - **K4:** pano gövdesi oda mesh'i `e4_k4_pano_govde` (çerçeve + mantar), çerez `e3_k4_pano_cerezi` (`Tools/ek4/k4_cerez.py`); kişi
    dosyasının sağ sayfası `DossierRows`, kademe satırı yalnız kurucu olmayanda.
  - **Kare zinciri (E4):** fikstürler K9t, KLSt, KLSa, KLSa-EN, KLSp (`Ek4Fixtures.FR3Until`); fare her pozda ekran dışına park edilir,
    üzerine gelme etiketleri yalnız `keepHover` adımlarında (M2, MS, K3a, K4m, K4n) açık.
- **Ek 4 · E4C: cevap turu (7–8 Aralık 2026; rapor `Docs/UI_Rev6/uygulama_ek4/raporlar/E4C/E4C_rapor.md`):** E4 maddesinden değişenler
  burada; çelişirse bu madde geçerli. Kural, simülasyon, kayıt ve çeviri değişmedi; yalnız sunum, tema ve bir test.
  - **Haritanın lamba dairesi:** `MapPaperShade.lamp` (`SadeMapCanvas/MapRoot/Liberation marks/Lamp`'a bağlı; olay tutanağı örneğinde
    boş) α'yı `map.paper.lampAlpha`'dan (0,25) `OnEnable`'da yazar; sahnedeki kayıtlı α da aynı. Okra tarama #C8743E
    (`colors.mapLiberation.occupiedHatch` / `frontHatch` / `freeGhost`; α'lar E4'ün × 0,65'i).
  - **K4 pano lambası:** #FFE6C4, poz 2'de 8,834 (`board.lamp.color`, `board.lamp.preview.K4`, `board.lamp.k4Recipe`); lambanın yandığı
    öbür pozlarda (3, 4, 5, 8, 9, 10, 11, 12) 0,83; sönük kayıtlı girişler poz 0 ve 6'da 0,83, poz 1 ve 7'de 0. `PoseLighting`
    yalnız şiddet yazar; renk sahnedeki ışıkta, rengi değiştiren iş sahneyi ve tokenı aynı turda değiştirir (`Rev6K4SceneTests`).
    Mantar atlası C\* × 1,92, kişi dosyası `materials.room.e3.k4Dosya` #F8EAC2.
  - **K9 dolabının içi:** kabin lambası 0,2273 (`k9.cabinet.lights.cabinetLamp`; menünün `menu.rev6.lights.cabinetLamp` 0,1337'si ayrı);
    gövdenin dört dB göstergesinin camı oda kopyası `Oda/K9/Materials/e4k9c_olcer_cami` (α 0,07, tasarımın değeri; E4D'den önce 0,105; `k9.materials.*`), bağ DeskGame'deki
    `SettingsCabinet` örneğinde geçersiz kılma (paylaşılan `e4k9_*` kaynakları ve prefab değişmez). Yerel sonda (`k9.env.probe`) yalnız
    dolabın gövdesini sarar (kapağın iç yüzü ve taban genel küpü alır); şiddet çarpanı `SiginakPosePost.probeIntensity`
    (`k9.env.probe.intensity` 2), genel yansıma `reflectionIntensity`'de kalır; sonda yalnız K9 karışımında açık. K9 pozunda üçüncü tarif
    ışığı `k9InnerFill` (`SiginakRoom/K9 inner fill`, `k9.cabinet.lights.innerFill`): kabin lambasının yerinde ve yönünde gölgesiz
    kapsamlı dolgu (#FFF1DC, 0,09; E4D'den önce 0,2), Light Layer bit 7 yalnız dört gösterge yüzünde (örnekte `m_RenderingLayerMask` 137 geçersiz kılması);
    tarifin 13 girişinde yalnız poz 6 açık; lambanın açılış ve dil kırpışmasını izlemez. Üstteki dört dB göstergesinin kasaları, bant
    kabloları ve havalandırma ızgarasının çubuğu (13 renderer, `k9.cabinet.noShadowCasters`) DeskGame'deki örnekte gölge düşürmez
    (`m_CastShadows` 0 geçersiz kılması, E4D; prefab ve Giris'in menü dolabı aynı; `Scene_E4D_K9_GaugeBand_NoShadowCasters`).
  - **Kabul tezgâhının keçesi:** DeskGame'deki `AdmissionCounter` örneğinde `e4_kece` (`materials.room.e4.kece`, #404A2E; feltBlotter'ın
    oda kopyası). Prefab ve `feltBlotter.mat` değişmedi.
  - **K1'in üçüncü kapsamlı dolgusu `wallPatch`** (`SiginakRoom/Pose lighting/Wall patch`, `lights.wallPatch`): gölgesiz, çerezli spot
    (`Art/Rev6/Ek4/Oda/Cookies/e4c_duvar_yama_cerezi.png`; iki leke: K1 bölge 2 (kenar 16 px) ve bölge 5 (serbest kenarlar 64 px)), Light
    Layer bit 6 yalnız arka duvarda (`SM_Wall4x4` örneğinde maske 69); tarifin 13 girişinde yalnız poz 0 açık (0,8); ampulle kırpışır
    (`BulbFlicker.fills`, `PoseLighting.bulbFillIds`). Poz 0'ın tavan dolgusu 1,87 → 1,3 (`lights.wallPatch.bulbFillK1`).
  - **Rendering layer bitleri (DeskGame), E4'ün listesinin yerine:** 0 Default, 1 `rackFill`, 2 `wallWash`, 3 K9 gölge katmanı, 4 son
    şalterin ışıkları, 5 köşe borusu, **6 `wallPatch`, 7 `k9InnerFill`**: sekiz bitin hepsi dolu. `PoseLightRecipe`'te 22 kimlik.
  - **Test:** `ShelterEventPlayTests.K8D_TakeFocusesDocRead_TextIs20px` renkleri mürekkepsiz kâğıt yamasının ortancasından,
    `AsyncGPUReadback` ile okur (yöntem GELISTIRME "Bilinen tuzaklar › Ek 4 · E4C'den").
- **Ek 5 · K4 panosu (Aşama F, 15–17 Aralık 2026; rapor `Docs/UI_Rev6/uygulama_ek5/raporlar/F/Ek5-F_rapor.md`):** yukarıdaki Ek 4 maddelerinden ve
  aşağıdaki "Kartlı pano"dan değişenler burada; çelişirse bu madde geçerli. Tasarımın kaynağı `kaynak/three/k4v8.js`, tokenlar
  `board.k4v8.*` (px, 1920 × 1080 karede; `BoardLayout.PxToMm` pano mm'sine çevirir) ve `board.layoutMm.*`.
  - **Kâğıt ve ışık:** K4 kâğıtları `Corrigible/K4/BoardPaper` shader'ında (malzemeler `e5_k4_*`). Pano lambası yeni kâğıtlarda çok dik bir
    dağılım verdiği için farkı kâğıdın albedosu taşır: iç alana yayılan ışık haritası kâğıdın yerinden örneklenir (`BoardPaper` bileşeni,
    hesabı `BoardPaperLight`). Eğik kâğıdın kenarı aynı shader'ın ikinci malzemesidir (`_Surface` 1, kapsam üssü `_EdgePower`); mesh'i
    `Rev6Ek5BoardParts.EdgedPaperMesh` kurar. Mantarın ve çerçevenin payı `BoardLit`, parlak uç ve duvardaki iz `BoardGlow`, çizilmiş gölge ve
    örtüler `BoardTint` (`_Under`, `_Above`, `_AboveInk`, `_Weight`).
  - **Yazı:** K4 kâğıdındaki her yazı `BoardInk` ister: `TMP_Text.color` tasarımın rengidir, köşe renkleri lambanın o noktadaki ışığına göre
    hesaplanır. Yalnız renk vermek yetmez. Kâğıtla taşınan yazıda izleme kipi (`follow`) açık olur; yeri sabit, karanlık uçtaki açık yazı
    yükseltilmiş yüz rengi olan malzemeyi alır (`board.k4v8.textMaterials`).
  - **Poz:** `BoardPoseBloom` K4'te parıltıyı kapatır (`Settings/RoomK4VolumeProfile.asset`); `BoardPoseLight` aynı ağırlıkla mantarın payını
    (genel shader değeri `_K4BoardLight`), duvardaki izi, HURDA'nın ve tarif defterinin çizilmiş gölgelerini açar; o sırada bu nesneler gerçek
    zamanlı gölge atmaz. Öbür pozlarda pano Ek 4'teki gibi çizilir.
  - **Kişi fişi:** `PersonCardFace` ad, CAN / HAR / GÜÇ ve saha cebinde rol diski yazar; meslek, ustalık ve görev üstüne gelme satırındadır
    (`PersonCardData.HoverLine`, `HoverSkills`). Kâğıt ve portre baskısı `Rev6Ek5PersonSlip` editör aracından (`PortraitLibrary.prints`: yeni portre
    eklenince araç yeniden koşar). Durumlar `CardStateOverlay`'de. Kartların yüzünde tuval yoktur, yazılar 3B TMP'dir; yalnız
    `RecipeCard.prefab` tuvallidir.
  - **Eşya:** `ItemCard.prefab`'ın iki yüzü vardır: kişinin altında kit kâğıdı (`ItemChipFace`; yerleri `KitPaperLayout.Stack`, en çok üç satır)
    ve depoda kit kartı (`ItemDepotFace`). Uzman ceplerinin boş kit yuvaları `BoardTopRowView.PlaceEmptySlots`. Depoda kit ve ekipman aynı
    banttadır (`BoardLayout.DepotStack(c, n)`: üçten çok türde ızgara); ekipmanın ayrı sırası yoktur.
  - **Yerleşim ve çizim sırası:** kartın çizim sırası panodan uzaklığındandır (`BoardCardView.DrawOrder`); pano üstüne eklenen saydam katman bu
    sıraya uyar. Üzerine gelme etiketi K4'te kâğıdın yanında, yazı örtmeyen en yakın yerde açılır (`BoardHoverPlace`, `board.k4v8.hover`). Yeni
    ürünün YENİ bilgisi bu etikettedir (`BoardUiState.NewItem`).
  - **Üst sıra ve GÖZETİM:** bantların sayıları `BoardTopRowView` (dolu / kapasite); GÖZETİM'in üç kutusu bulunulan bölgenin kanatlarıdır
    (`BoardSnapshot.WatchWings`: planı bilinen kanat dolu). Metinlerdeki pafta numarasının tek kaynağı `FacilityWatchText.Sheet`. Uzun başlığı
    `BoardView3D.SetHeaderText` ikiye böler (`board.k4.slate.text.twoLineScale`). Kilit çubuğunun yeri `board.k4.flap.lockRodLocal`.
  - **Bırakma yeri** cep ve adının yazdığı banttır (`BoardLayout.OverPocket`, `OverBosta`; GÖZETİM kapalıyken onun bandı BOŞTA sayılır); görünen
    hedef çerçevesi yalnız ceptir.
  - **BOŞTA destesi:** kapalıyken üç arka yüz ve kişi sayısı görünür (`BostaDeckView`; fişler `BoardCardView.Concealed`).
  - **İŞ EMRİ:** yuva `OrderSlotView` (kesik çerçeve; `Look`: Hidden, Empty, Missing, Target, Seated, Paid), dolu yuvanın kâğıdı
    `OrderSlotPaper` (hammadde fişinin yüzü de aynı kâğıt). Yerleşim dosyası `PlanningBoardLayoutStore` sürüm 6: eski dosyanın
    `production:` girdileri bir kez, `recipe:` girdileri her okumada atılır; tarif kartı formda tek yerde durur, yeri yazılmaz.
  - **Gelişim:** `DevelopmentBandView` yalnız iki kâğıdı çizer (`DevelopmentSlotView`: tuvalsiz, kâğıt üstünde 3B yazı); ipucu satırı ve pirinç
    bant yoktur, boş yuvada "kişi sürükle" yazar.
  - **Kişi dosyası:** panodaki kâğıt en çok dört satırdır (`PlanningBoardSnapshotBuilder.PaperDossier` → `FolderData.PaperRows`,
    `PersonFilePaperView`); ayrıntı okuma pozundaki dosyadadır (`DossierRows`, `PersonDossierFace`). Kefil iki yerde de `Vouched`'tan.
    KAYIPLAR zarfı yoktur, ölenler yalnız operasyon raporundadır.
  - **Nesneler:** mantarın dokusu ve duvar izi `Rev6Ek5BoardSurface`; defter, HURDA, üst levhalar ve dikmeler `Rev6Ek5BoardProps`; çerçevenin
    payı bant şeridinde (`Rev6Ek4RoomMeshes.K4FrameStripUv`). Kâğıt ve parça kurucuları `Rev6Ek5BoardPapers`, `Rev6Ek5BoardParts` (editör).
- **Kartlı pano (Revizyon 3 · Aşama 3; `Desk/Scripts/Runtime/PlanningBoard/Rev3`, `Bridge/Board3D`):** pano modelin
  (`SiginakRoom/Planning board`, `PlanningBoard` modeli) üstünde 3B kartlarla çizilir.
  - **Akış:** `PlanningBoardPresenter` simülasyondan `PlanningBoardSnapshotBuilder` ile yerelleştirilmiş bir `BoardSnapshot`
    kurar (RNG çekmez, komut yazmaz) ve `BoardView3D.Render`'a verir. Çizim yalnız değişimde (oyun `Changed`, yükleme, dil,
    poz, sürükleme sonu). Bırakma: `BoardDragController.DropRequested` → `BoardDropRules.CommandFor` (tek Core komutu) →
    `GameController.ExecuteBoardCommand` → `drag.Resolve(ok)`; önizleme `BoardPreviewText`. Seçim, defter açılımı ve fiş
    yerleri sunumdur (`BoardUiState`; `PlanningBoardLayoutStore`, `planning_board_layout.json`; sürümü ve atılan girdiler "Ek 5 · K4 panosu"nda).
  - **Geometri:** `BoardLayout` pano mm'sini (iç alanın sol üstü, y aşağı) model yereline çevirir (`MmToLocal`: x = −0,545 + mm/1000,
    y = 1,609 − mm/1000; yüz z −0,014, kartlar seviyeyle öne, `CardZ`). Ölçüler tema (`board.layoutMm`, `board.k4v8`); saf hesap, testten
    çağrılır. İç alan 1360 × 870 mm; kişi fişi 176,6 × 102,4 mm (`BoardLayout.PersonSizeMm`). `Slots` / `Jobs` altı görev ve iki gelişim cebi
    (`gelisim_har`, `gelisim_can`).
  - **Kartlar:** `Prefabs/Rev3Board/{PersonCard, ItemCard, MaterialCard, ChipCard, RecipeCard}` = `BoardCardView` (havuz Core kimliğiyle,
    `Place`/`MoveTo`/`ArcTo`, mıknatıs) + yüz. Yüzler (`PersonCardFace`, `ItemChipFace` ve `ItemDepotFace`, `MaterialCardFace`, `ChipCardFace`)
    yalnız değişince bağlar (`CardFace.ChangedBinds`). Kişi fişinin geometri ve renkleri `PersonCardLayout`'ta (statik, temadan;
    `board.k4v8.slip`). `CardStateOverlay` durum katmanlarını sürer: YATIŞ, KISITLI (kesik) ve TECRİT (çift çizgi) damgası, YENİ etiketi
    (`PersonStates.New`, bu vardiya kabul edilen), KAYIP ve seçim çerçevesi; hiçbiri durumu yalnız renkle taşımaz. Portre `PortraitLibrary`.
    Yaralının kalan süresi `PlanningBoardSnapshotBuilder.HurtLine` (S16, `BoardPreviewText.CloseHeal`).
  - **Pano parçaları:** `BostaDeckView`, `StoreView`, `WorkOrderView`, `DevelopmentBandView`, `PersonFolderView`, `HurdaBin`, `BoardMarks`;
    üzerine gelme etiketi `HoverTag` (bırakma önizlemesi `IHoverFrame` ile mavi/amber çerçeve). Sesler `BoardSound` → sunucu → `Sfx` (97–106).
  - **KARAKTER GELİŞTİRME (Rev6 A3, S25; kayıt 24):** `Planning board/Gelişim` altında `DevelopmentBandView` ve iki `DevelopmentSlotView`
    ([0] HAREKET `gelisim_har`, [1] CAN `gelisim_can`; değer önce → sonra, kapanış kutuları, el notu; boşken kesik kart yeri ve "kişi sürükle").
    Veri `BoardSnapshot.Development[2]` (`BoardDevelopmentData.cs`: `DevelopmentData`); saf kurucu `DevelopmentSlotsBuilder` (Core
    `AdvanceDevelopment` ile aynı formül). Kişi fişini cebe `BoardView3D` koyar. Bırakma `BoardDropRules` `Develop` →
    `DevelopResident(id, track)`; reddi `DevelopResidentCheck`.
  - **İş emri yuvaları (Rev6 A3, 3.24):** tarifin girdileri sırasıyla birim başına bir yuva, en çok `BoardLayout.OrderSlotCount` 4; damga ve
    emrin ilerlemesi (`OrderData.OutputLine`, tarif kartının üstüne gelince). Veri `OrderData.Slots` (`OrderSlotData`: tür, ad, oturan fiş, `Paid`;
    `OrderSlotState` Empty, Filled, Missing); saf kurucu `WorkOrderSlotsBuilder` (`PlanningBoardSnapshotBuilder` formu kurduktan sonra çağırır).
    `WorkOrderView`: `SetSeats`, `TrySeat`, `HighlightKind` (hammadde sürüklenirken türün ilk boş yuvası yeşil), yuvalı fiş
    `BoardLayout.ChipSeat`'e oturur. Kit türleri beş (`KitKinds`; bakım kiti kalktı).
  - **Girdi:** kartın ve pano parçalarının çarpıştırıcıları odanın `PhysicsRaycaster`'ıyla; boş pano tıklaması hiyerarşi
    boyunca `BoardDragController`'a çıkar. Sürükleme pano düzlemine ışınla; kamera girdisi bu sırada askıda.
    Esc/sağ tık/MASAYA DÖN `SiginakCameraRig.BackClicked` → sunucunun geri zinciri (açık dosya, deste, sonra masa).
  - **Sahne:** bileşenler ve bağları `DeskGame.unity`'de (tek seferlik `Rev3Stage3Board` kurdu, silindi). Eski uGUI pano
    tuvali ("Serbest pano kartları") Aşama 10'da (T1c) sahneden silindi: `PlanningBoardView` ve `PlanningBoardMotion` kökte kalır, tuvale bakan alanları boştur,
    public API'leri durur (`SetCamera`, `SetStatus` boş alanla güvenli; `Motion`'ın deste yolu kartlı oyunda çalışmaz). Kapının eski uGUI kabul penceresi Aşama 6'da silindi (`PlanningBoardView` kabul alanları
    boş, yerine kabul istasyonu), tarif defteri Aşama 5'ten beri 3B. Aşağıdaki üç madde eski uGUI panonun kodunu anlatır; sahnede karşılığı kalmadı.
- **Defter ve yedek eli:** `PlanningBoardMotion` sahneye kaydedilmiş kapak, iki sayfa, gezinme düğmeleri ve yedek elini unscaled zamanla hareket ettirir. Tarifler yalnız açık sayfada görünür; sürüklenen tarif kapanan defterden bağımsız kalır. Boşta kişiler kapalı deste/yan yana el arasında taşınır; ilk kişi en üstte çizilir ve kapalı desteden doğrudan sürüklenebilir. Yalnız tıklama üst karttan başlayarak eli açar; kişi alınırken diğerleri geri döner. Açık elde kart, boş görev alanı veya `PlanningBoardSurface.Clicked` eli kapatır. Başarılı Boşta bırakışında `AcceptReserveDrop`, kartın `KeepPosition` dönüş noktasını ve ilk deste yerleşimini korur; eski göreve sıçrama olmaz. Ek el paneli/başlığı/Topla düğmesi yoktur. `PlanningBoardCard` pointer-down ile tıklama durumunu sıfırlar ve sürüklemenin bırakılışını tıklama olarak iletmez. Açılış üstten, kapanış alttan 70 ms aralıkla 320 ms hareketleri başlatır. Geçiş başlangıcında konum/ölçek ve kart sırası yakalanır; yeniden çizim veya yön değişimi animasyonu eski konuma sıçratmaz. Konum/animasyon Core komutu değildir.
- **Güncel kutu oyunu tahtası:** dikey kişi kartları ve alanlar tek/emp/ana/craft/cook/rest, iki gelişim cebi (gelisim_har/gelisim_can; Rev6 A3) ve tesis kipinde Gözetim (watch). train 2026-11-24'te, care/gather kayıt 24'te Core'dan da kalktı; contact alanı kaldırıldı (KOS aşama 7: `watch`/`contact`'ın kabul bağları da söküldü; gözetmen yok). Eski kilitsiz plandaki bu görevler `PlanningBoardPresenter.RetireJobs` üzerinden kayıtlı AssignResident(rest) komutlarıyla bırakılır; kilitliyken kartlar Boşta gösterilip kapanış beklenir. Portreler sahnede stilize yer tutucudur.
- **Planlama panosu:** `PlanningBoardPresenter` (Bridge) → `GameController.ExecuteBoardCommand` → Core komutları.
  `PlanningBoardView`, `PlanningBoardCard`, `PlanningBoardSurface` ve `PlanningBoardDropZone` yalnız kartları çizer,
  seçme/sürükleme/bırakma olaylarını iletir. Her görev alanı `PlanningDropKind.Job` ve sabit Core görev kimliği taşır;
  kişi kartı bu alana bırakılınca `AssignResident` komuta gider (EĞİTİM alanı 2026-11-24'te kaldırıldı: `BoardLayout.PocketOpen("train")` hep false, `TrainingTopics` silindi; `TrainResident`/`board_train` kayıt 24'te Core'dan da silindi; eski kayıtlar yüklenmediği için train/care/gather işleri oyunda oluşmaz). Dolu alanın geçerli
  ataması iki kişinin görevini takas eder. Sürüklenirken kart ortak düzleme çıkar; Boşta kişileri ve depodaki teçhizat
  kaydırılan içeriğin altında maskelenir. Son konumlar görev alanlarının serileştirilmiş `CardAnchor` referanslarından
  ve Core durumundan hesaplanır. Eski serbest kişi konumları yüklenmez.
  Teçhizat kişi kartının üstüne bırakılınca `EquipResident` ile sahiplenilir; kişiyle taşınır. Ayrı `Inventory` alanı
  Depo'dur; buraya bırakmak sahipliği kaldırır. Tarif, girdi ve hurda hedefleri de açık tür/kimlik taşır. Boş panoya
  veya yanlış türde hedefe bırakmak komut üretmeden geri döner. Topluluk sicili ve pano üstünde vardiya kontrolü yoktur.
  Kişideki teçhizat sahnedeki `equipmentOffset` / `equipmentStackStep` ile üst üste yerleşir. Önceki serbest panonun
  `PlanningBoardLayoutStore` ve `planning_board_layout.json` verileri görev alanlı yerleşimi etkilemez; dosyadaki
  eski kişi/eşya ofsetleri okunmaz. Üretim kartları için `production:<kind>` anahtarları bırakılan serbest konumu saklar;
  stok ve rezervasyon bu dosyadan okunmaz. Dil/yeniden çizim ve kayıttan devamda bu konum kullanılır.
  Simülasyonun RNG veya komut geçmişi salt konum değişiminden etkilenmez.
  Drag sırasında `CanvasGroup.blocksRaycasts` kaldırılır ve kamera girdisi askıya alınır; bitince eski duruma döner.
  Bu uGUI kartları Aşama 10'da (T1c) silindi; çalışma anında hiyerarşi kurucu yoktur. Eski raf (`Shelf`) ve `Shelter controller` da silindi (T1a):
  `SiginakShelter` kodu durur, sahnede örneği yok; `CampaignWear.stages[0..2].objects` boş, `stages` dizisi kaymasın diye yerinde. Eski oda geliştirmeli TutorialFlow
  kapalıdır; ayarlar dolabı korunur.
- **Tarif defteri ve üretim (Revizyon 3 · Aşama 5, R18; karar D1-B):** tarifi oyuncu seçer. `RecipeBookView` (defter modeli; durum
  `BookState`: Closed, Opening, Open, Turning, Lowered, Closing) kancadan okuma pozuna gelir; sayfalar `RecipeBookPage` (World Space
  tuval, ışıksız TMP, içerik anlık görüntünün `Recipes`'inden). Açıkken `BoardView3D.SetBookMode(true)`: pano yüzü ve MASAYA DÖN dışındaki
  pano çarpıştırıcıları kapanır, tık defteri kapatır. Tarif kutusundan sürükleme `RecipeLifted` → sunucu kopyayı (`RecipeCardFace`)
  denetçiye verir; bırakma `BoardDropRules`: boş emre `board_queue`, dolu emre `board_cancel` + `board_queue`, formdaki kart dışarı
  `board_cancel`; hammadde fişi `board_reserve` ±1 (`ChipCount` ayrılanları sayar). Yetersiz stok: `CanPick` reddi → titreme + kırmızı.
  Form durumları ve not `ProductionForecast` (fişle aynı tahmin). Ürün kayışı `StoreView.SlideIn`; yeni ürün sunum durumudur
  (`BoardUiState.NewItem`, yerleşim dosyasında). Eski kayıttaki konmuş fişler devamda bir kez `board_stage(kind, 0)` ile stoka döner.
  Tesis aşama 9: defter `BoardRecipes`'in uzunluğunda (en çok 13 sayfa); açılmamış ekipman tarifleri kapalı sayfa (`RecipeData.Locked`;
  `RecipeBookView.RecipeZone` kutuyu `Page` sayar, sürüklenmez). Sayfada üç girdi satırı (`RecipeBookPage.InputRows`) ve erzak satırı,
  tarif kartında üç sütun ve üç kutu (`RecipeCardFace`). Depoda yedi ekipman (`BoardLayout.GearKinds`; `BoardSnapshot.Gear`,
  `BoardView3D.RenderStore`, `StoreView`) kitlerle aynı banttadır, yalnız tesis kipinde; defterdeki piktogram adla
  (`RecipeCardFace.GearPictogram`, `DeskSprites` `picto_<tür>`). Metinler `FacilityBoardText`; tahmin `ProductionForecast.NoSupplies` ve eksik
  kit (`KitFirst`).
- **Vardiya kapanışı (Revizyon 3 · Aşama 4, R19; kartlı oyun):** `SiginakShiftClose` (Bridge, `SiginakRoom/Shift controller`) akışın
  sahibidir; `SiginakShift` kartlı dalda ona devreder, eski yol (`ShiftSequence`, `Poses/K6a`) aynen kalır.
  - **Şalter:** `ShiftSwitch` R19 kipi (`shiftClose`; dolabın ve menünün şalterleri eski kipte): `ShiftPhase` (hazır · kapak kalkık · fiş
    bekliyor · kilitli · ret), süreler token'dan, `Advance(dt)` kendi saatiyle (EditMode testleri sürer). Plakanın 2. satırını ve üzerine
    gelme satırını yalnız `ShiftPlate` yazar. Kilit nedeni `SiginakShiftClose.LockReason` (saf): baskın > harekât bitti > belge açık > rapor
    açık > `BoardPlanCheck`.
  - **Fiş:** `ShiftReceiptMachine` kol inişini bekler, `ShiftReceiptPaper` (durumlar `Where`: Hidden, Feeding, Tongue, ToHand, Hand,
    Dragging, ToTray, Tray, Returning, Reading) `LateUpdate`'te yürür; el pozu canlı kameradan (`HandPose`, saf). `EvrakTray` hedef ışığını,
    bırakma pozunu ve dosyalanmış kopyayı tutar. Fiş yüzü `HandoverSlipFace` (World Space tuval, 1 birim = 1 mm, ışıksız TMP);
    veri `HandoverSlipFactsBuilder.Build(sim)` (saf, gizli gelecek okunmaz) → `HandoverSlipFacts` → `HandoverSlipFormat` (o anki dil).
  - **Rev6 Aşama 3 (K6, S35):** fiş yüzü dört bölüm (`HandoverSlipFormat`: GÖREVLER `GÖREVLER@@slip` (SAHA, ÜRETİM, MUTFAK, [GÖZETİM],
    BOŞTA; gelişimdekiler BOŞTA'da "X gelişimde · HAREKET"), ERZAK | İYİLEŞME (iki sütun), UYARILAR (tehdit öneki kırmızı, öbürü amber;
    kapıda aday varsa `SlipWarningKind.Door`)); veri `HandoverSlipFacts` (`heal`, `healKnown`, `watch*`; `training` kalktı, eski arşiv
    JSON'u okunur), saf kurucu `HandoverSlipFactsBuilder.FillWatch/FillHealing`. Elde (Hand), arşivden okunurken ve sürüklenirken dünya
    kâğıdı gizlenir, `SiginakHud/Held slip` (`HeldSlipOverlay`, `[DefaultExecutionOrder(110)]`) ekranın sol üstünde dik bir kâğıt gösterir
    (`shiftClose.slip.handPx` 580 × 740, `handAtPx` (30, 20), 1,5° dönük; içerik sığmazsa `handMaxPx` 1000'e uzar; yüzü `HeldSlipFace`
    prefab örneği, kâğıt dokusu `Art/Rev6/Textures/held_slip_paper.png`). Sürüklerken ×0,45 küçülüp imleci izler; tık ve sürükleme
    olaylarını `ShiftReceiptPaper`'a iletir, karar vermez (`ShiftReceiptPaper.ConfigureHeld`, `HandTarget` → `HeldSlipOverlay.AnchorPose`).
    EVRAK lambası: fiş eldeyken amber sabit, dikkat isteyen durumda yanıp söner (`EvrakTray.LampMode`, `SetReceiptHeld`;
    `ShiftReceiptMachine.HoldsSlip`). Sürüklenen fiş tepsinin üstündeyken `SiginakHud/Evrak drop frame` (`EvrakDropFrame`) tepsinin
    bırakma kutusunu mavi kesik çerçeve ve "EVRAK · BIRAK" sekmesiyle çevreler (yalnız sunum; renkler `shiftClose.evrakTarget.*`).
  - **Komutlar:** kolun ikinci tıkı `PrintBoardShift` (`board_print`); EVRAK'a kabul edilen bırakıştan sonra tam karanlıkta
    `FileBoardShift(id)` (`board_file`). Okuma, el ve geri dönüş komut yazmaz. Kayıttan devamda `GameLoaded` → basılı fiş dile, şalter
    bekleme hâline anında.
  - **Arşiv:** son 5 fişin facts'i `liberation_desk.json`'da (`SiginakDeskStore`); EVRAK'a tık son fişi salt okunur gösterir. Kartlı
    oyunda Revizyon 2 raporu EVRAK'a eklenmez.
  - **Kamera ve girdi:** `SiginakPose.ShiftClose` (K6). Eldeyken masa kilitli; Esc ve sağ tıkı `SiginakShiftClose.Update` kendisi okur
    (`DeskInput` ve rig o sırada ulaştırmaz). Sesler `ShiftSound` → `Sfx` 107–114.
- **Kapı ve kabul (Revizyon 3 · Aşama 6, R9 / R17; kartlı oyun):** `SiginakAdmission` (Bridge, `SiginakRoom/Admission controller`)
  akışın sahibidir; `SiginakDoor` kartlı oyunda ona devreder (`Delegated`), eski kapı yolu (`Sim.Board == null`) aynen kalır ve akış
  hiçbir görünümü bağlamaz.
  - **Veri akışı:** Core → `AdmissionSnapshotBuilder.Build(sim, ui)` (Bridge, saf; RNG çekmez, komut yazmaz) → yerelleştirilmiş
    `AdmissionSnapshot` (`CandidateGroupData`/`CandidateCardData`/`PerkRowData`/`ReplaceRowData`, `StampData`, `AdmissionWords`;
    `Runtime/Admission/AdmissionSnapshot.cs`) → `AdmissionStation.Bind(s, animate)` → `CandidateGroupView` (kartlar
    `CandidateCardFace`, grup fişi `CandidateGroupSlipFace`; `AdmissionPaperFace` tabanı: World Space tuval, 1 birim = 1 mm, ışıksız
    TMP) ve iki `StampDecision`. `Runtime/Admission` `Loc` çağırmaz; metin anlık görüntüyle gelir. Kilitler yalnız Core
    denetimlerinden (`CandidateChoiceCheck`, `CandidatePassCheck`). Kişi dosyası `PlanningBoardSnapshotBuilder.Folder` (KAYIT, KARAR,
    olay satırları, `TagText` → `FileTagView`).
  - **Akış:** görünüm olayları (`station.CounterClicked/PaperClicked/ReplaceClicked`, damgaların `Pressed`) → `PressStamp` → denetim
    null ise tek `ChooseCandidate(aday, yollanacak)` (`candidate_choose`) ya da `PassCandidates()` (`candidate_pass`)
    `GameController.ExecuteBoardCommand` üstünden; ret komutsuz `Deny`. Yollanacak kişinin işareti sunum durumudur (`AdmissionUi`,
    kayda ve yan dosyaya girmez). Komut sırasında gelen `Changed` ertelenir, akış kendi sırasıyla çizer. Vuruş canlı oyunda grup
    anahtarı değişince bir kez (`announcedKey`; `Restore`/yeni oyun eşitler). Karar dizisi `DecisionTimeline` (token'dan): KABUL'de
    kamera K8, tezgâh katlanır, kapı `DoorProp.SetOpen(…, admitWheelS, admitLeafS)` ile açılıp kapanır; GERİ ÇEVİR istasyonun
    dizisi. Dizide rig kilitli; Esc ve sürüklemesiz sağ tıkı akış kendisi okur ve diziyi sona atlatır. Teleks "KAPI" satırları
    kapanış teleksinden sonra (`SiginakDesk.ShiftFiling`). Sesler görünümlerin `Sound` olaylarından `CueOf` → `Sfx` 120–122,
    127–128 (yer tutucu; 123–126 aşama 7'de söküldü; damga 63, dönüş 99, ret 100, kapı 50/51/62).
  - **Pozlar ve geri:** `SiginakPose.Admission` 8 (K8A), `AdmissionRead` 10 (K8R: çapa `Poses/K8R` her okumada
    `station.ReadPose(kâğıt, sıra, admission.readDistanceM)` ile kâğıda göre kurulur). `BreathGlass` 9 (K8G) emeklidir: sayısı
    `PoseLightRecipe`'te ve çapası sahnede durur, hiçbir yol odaklamaz, K8 ailesinden çıktı. Geri zinciri: elde damga → dizi → ekran
    kartı ya da K8R → K8A → K8 → K1; MASA tuşu doğrudan K1. K8 ailesinde (`SiginakAdmission.InFamily`, K8D dahil) kapı hedefi
    `BlockedOverride` ile susar.
  - **Ekran kartı (Rev6 A3, S28):** aday kartına tık artık K8R'ye gitmez: `SiginakAdmission.OpenReadCard` kartı `CandidateReadCardView`
    (`Runtime/Admission`, `SiginakHud/Aday okuma kartı`; 700 × 640, karşı saat yönüne 0,7°, %58 karartma teleks şeridinin üstünde biter) ile açar, kamera
    K8A'da kalır (`ReadingCard`, `ReadingCandidateId`). Veri `AdmissionSnapshotBuilder.ReadCard(s, i, b)` → `CandidateReadCardData`
    (`ReadCardRow`: NEDEN = `Suspicion`, GETİRİ, BEDEL; meslek Core `Profession`'dan, kademe adları kartın `TierNames`'inden). Görünüm
    `Loc` çağırmaz, komut yazmaz: KABUL ve GERİ ÇEVİR düğmeleri `StampClicked` → `ReadStamp` → aynı `PressStamp` yolu; sağ tık ya da Esc
    `Dismissed`. Satırlar sığmazsa önce etkiler düşer (`Degraded`), yine sığmazsa `Overflowing`. Kart açıkken istasyonun girdisi kapalı,
    `ClickCounter`/`ClickReplace` etkisiz; poz değişince, `Leave`, `NewGame`, `Restore` ve `OnDisable` kartı kapatır. Grup fişi K8R'de okunur.
  - **Sahne:** `SiginakRoom/Admission station` (istasyon kökü; aday grubu ve damgalar onun altında, tıklar ata zincirinde
    istasyona/görünüme çıkar). Rev6 A3: istasyon z −0,86 (0,59 m sağa; `cameras.K8A`), raf iki yuvalı `StampRack2`
    (`Prefabs/Rev6/oda/StampRack2.prefab`, kök adı `DecisionStampRack`; KABUL `Slot1` mavi lastik, GERİ ÇEVİR `Slot2` siyah lastik, krem
    levhalar `TXT_Admit`/`TXT_Reject`; `AdmissionSnapshot.Stamps` dört yerli kaldı). Aday kartında KADEME üç renksiz kutu, etkin kutu
    mürekkepli ve mavi tikli (`CandidateCardFace.TierBox*`, `TierTick`, S29); grup fişinde iri yer sayısı (`CandidateGroupSlipFace.roomCount`). Kapıdaki buğu camı ve interkomun gövdesi durur,
    etkileşimleri (bileşen ve çarpıştırıcı) söküldü. Kâğıt prefab'ları `Prefabs/Rev3Admission/` (aday kartı, grup fişi). Bağlar
    `Configure*` ve `[SerializeField]`; kayıtlı hâl katlı tezgâh. `PlanningBoardPresenter.ShowAdmissions`/`CloseAdmissions` →
    `admission.Enter()`/`Leave()` (public API korundu).
- **Kapanış (eski açıklama; kartlı oyunda yukarıdaki akış):** `ShiftReceiptMachine`/`ShiftReceiptPaper` masadaki kapaklı vardiya şalterini (`Shift switch`) sürer.
  Kapağın kalkması basım değildir; kolun inmesi (`ShiftSwitch.Thrown`) `PrintBoardShift` ile fiş üretir ve fiziksel
  kâğıt teleks daktilosunun silindirinden basılır (kamera K1'e döner; önce teleksin o anki satırı biter: `ShiftReceiptMachine.FeedHold`,
  `SiginakShiftClose.HoldFeed`; tek kâğıt akışı: fiş beslenince o anki teleks kâğıdı düşer, fiş aynı yerden teleks kâğıdının boyunda (260 × 225 mm) çıkar ve dosyalanana dek silindiri tutar, `ShiftReceiptPaper.HoldsPlaten` → `TelexFeed.PlatenBusy`; o sırada gelen teleks satırları şeritte; yeni teleks satırında eski kâğıt düşer, yenisi alttan yazılarak çıkar, `Teleprinter`/`PlatenFeed`; K6'dan daktiloya dönerken kamera K1'e döner). Fiş beklenirken `ShiftSwitch.SetAwaitingReceipt` şalteri inik ve kilitli
  tutar; durum satırı şalterin pirinç plakasının ikinci satırıdır (`kapağı kaldır` / `fişi EVRAK'a koy`). Kâğıt mevcut `EvrakTray`
  kutusuna bırakılınca karartma sırasında `FileBoardShift` çağrılır. Gün Core'da bir kez ilerler; fiş kimliği ve plan
  kilidi kayıttan geri kurulur. Pano presenter'ı kapanış yapmaz. Kutunun eski arşiv eylemleri korunur. Kabul kapıdaki
  kabul istasyonundadır (aşağıda).
- **Ayarlar dolabı** (`Docs/AYARLAR-DOLABI-VE-MENU.md`; Runtime/Settings, prefab `Desk/Prefabs/Siginak/SettingsCabinet`):
  arka duvarın sağında, CRT masasının üstünde (K1'den görünür) çelik hat dolabı. `SettingsCabinet` kapağı (mandal 0,15 s, kanat 0,45 s), iç ampulü, kontrolleri ve
  `IDeskSettings` bağını yönetir; `CabinetFader` (kollu dikey sürgü: işaretçinin ışını panel düzlemine düşürülür, %5 adım,
  %10'da çentik, sayaç tekerleri, yaylı ibre, lamba; tekerlek ±%5, çift tık varsayılan), `CabinetToggle` (yarasa kollu
  sessiz mod anahtarı; kapağın iç yüzündeki ÇÖZÜNÜRLÜK anahtarı da odur), `CabinetSelector` (dil kademe anahtarı; TÜRKÇE / ENGLISH ve “DİL · LANGUAGE” çevrilmez), MENÜYE DÖN
  (`ShiftSwitch`, vardiya şalterinin bileşeni, eski kip; Rev6 Aşama 3'ten beri kol yerine kapaklı mantar düğme `CabMenuButton`:
  birinci tık şeffaf kapağı 60° kaldırır, ikinci tık düğmeyi 8 mm indirir; `cabinet.controls.menuButton`). Kontroller `DeskTarget`'tır (üzerine gelme etiketi, çeviri
  aracı başlıkları toplar) ama odanın kilidine değil dolabın açık olmasına bakar (`DeskTarget.BlockedOverride`); etiketin
  satırı değeri gösterir (`HoverTag` değişen satırı yeniler). Dolap Desk'te olduğu için ses çalmaz: `Sound` olayını
  bağlayıcı `Sfx`'e çevirir (`Cue.CabinetOpen` 89 … `SelectorClunk` 93). `SettingsCabinet.Instance.IsOpen` odanın beş
  kilidinde okunur (`LiberationDeskView.InputBlocked`, `CommandPostDesk`, eğitim, emir belgesi, `DeskInput`). Oda tarafı
  `SiginakCabinet`: dolaba tıklama (K1'den görünür) ve Esc `RequestOpen` → kamera K9'a (`SiginakPose.Cabinet`,
  dikey 24°, mesafe 2,115 m, çapa dolap yerelinde; Rev6 A3, önce 48°), kapak kamera varınca açılır; kapanınca önceki poz. Emir belgesi açıkken belge gizlenir
  (`BriefingView.SetVeiled`); dolapta gün 0'da dil değişirse oyun dolap kapanınca yeni dilde kurulur
  (`BridgeSettings.RebuildIfPending`). Aşama 8: model pivotları `PartDriver` üzerinden sürülür; menü dolabı ayrı
  `SettingsCabinetMenu` prefab'ıdır (kör kapak, MENÜYE DÖN yok). İki sahnedeki dolap da sahne override'larıyla aynı `SM_PowerBox1`
  kutusudur, kapak −118° (Rev6 Aşama 2; önce −160°). `LiberationDeskView.MenuExitBlocked` dolabın kendi
  odağı dışındaki kâğıt/işlem kilitlerini okur; `SiginakCabinet` menü düğmesine neden ve KİLİTLİ bandı uygular. Aşama 10: `SiginakCabinet.radio` K9'da gizlenir (anten açılan kanadın yayına giriyor), başka poza geçişin başında geri gelir.
  `ShiftSwitch.lockedFeedback` kilitli tıkı yalnız titreme ve sesle yanıtlar. MENÜYE DÖN: `SiginakCabinet.ReturnToMenu()` (public, bir kez):
  kayıt, `OpeningSequence.FadeOut`, `Giris` sahnesi (build'de yoksa çıkış). Son raporun MENÜYE DÖN'ü de onu çağırır (`SiginakFinal.cabinet`).
  **ÇÖZÜNÜRLÜK (Ek 5 · Y8, Ek5-S179 (b)):** iki dolabın da kapağında, solu 1×, sağı 2×. Yol: `CabinetToggle` → `SettingsCabinet` →
  `IDeskSettings.RaidDoubleScale` → `BridgeSettings` → `VideoPrefs.RaidDoubleScale` (`Assets/Corrigible/Game/VideoPrefs.cs`, PlayerPrefs
  `corrigible.video.raidDoubleScale`; kayda girmez, varsayılan kapalı). Baskında `RaidDataSource` değeri `RaidShadowQuality.SetDoubleScale`'e
  verir ("Baskın tahtası › Çözünürlük ve gölge"). Bu anahtarda `hoverLifts` kapalıdır; sürüklemede karar işaretçi öbür yana geçince
  verilir, SES anahtarı da böyledir.
- **Bağlayıcılar** (Bridge/Siginak): `SiginakDesk` (sayaçlar, anahtarlar, şalter, İFŞA panosu ve penceresi), `SiginakMap` (kâğıt harita, görev ve
  cephe fişleri, ekip figürü), `SiginakShelter` (eski maket ve oda kartları; Aşama 10'dan beri sahnede örneği yok, eski yol kodu olarak durur), `SiginakCrt` (telsiz hattı, `IRaidTransition`),
  `SiginakShift` (kartlı oyunda panoya/basıma yönlendirir; eski vardiya dizisi, vardiya raporu, evrak tepsisi, karşı saldırının alarm lambası ve harita ✕'i; raporu saf C#
  `ShiftReportBuilder` kurar, renk kuralı `ReportTones`), `SiginakBriefing` (açılış ve emir belgesi),
  `SiginakDoor` (kartlı oyunda kapıyı `SiginakAdmission`'a devreder: KAPI/4/K ve kapıya tık → `admission.Enter()`, K8 ailesinde kapı hedefi susar; eski kapıda vuruş, kamera, kâğıdın evreleri, `LiberationDeskView.AnswerDoor`; kâğıdı saf C# `DoorViewBuilder`
  kurar (kart → siluet tablosu da orada), `DoorCardView` çizer, kapıyı `DoorProp`, ziyaretçiyi `VisitorSilhouette`
  canlandırır; ölümcül kararda oda ışığını kırmızıya çevirir ve son raporu `DeskBridgeState.HoldEnding` ile kâğıt
  kapanana kadar bekletir),
  `SiginakTutorial` (kartlı başlangıç için `PlanningTutorialFlow`, eski oda yolu için `TutorialFlow`: sahne kökünde kendi tuvali `SiginakTutorial`, sıralama 70, baskın HUD'unun üstünde; odanın
  dışında olduğu için baskında da çalışır; adımlar saf C# `TutorialFlow`, not `TutorialNoteView`; senaryolu ilk baskın
  `TutorialRaid`, rehberi `RaidGuide` ve `RaidBoard3D.Marks.Guide` kayıt 21'de silindi: hiçbir kipte ulaşılamıyordu). Modelleri saf
  C# kurucular üretir (`LiberationMapBuilder`, `ShelterViewBuilder`, `CrtViewBuilder`, `ShiftReportBuilder`,
  `BriefingBuilder`); odanın bileşenleri (Runtime/Siginak) yalnız modeli çizer.
- `CommandPostDesk` masa kamerasının girdi kapısıdır: açık bir ekran kâğıdı ya da sunumun kilidi (`ExternalBlocked`)
  varken kamera girdisi kapalıdır. Kamerayı `SiginakCameraRig` sürer (K1 masa, K2/K3 harita, K4 raf, K5 CRT).
  Rev6 Aşama 3: `SiginakPose.DocRead` = 12 (K8D; sayılar asset'lerde saklı olduğu için sona eklendi; K8 ↔ K8D geçişi
  `admission.motion.readS`). `PoseSlot.nearClip` (yakın kesme düzlemi; 0 = 0,03 m): K4 (`Shelf`)
  0,05 m (`cameras.K4.nearM`; Ek 4 · E2 1a). Rev6 Aşama 3'teki 0,45 m'nin nedeni (geri çekilen kameranın önüne masadaki teleks kâğıdı
  giriyordu) pano sol duvara taşınınca kalktı: masa artık K4 kamerasının arkasında; 0,45'te açık tarif defteri yakın düzlemin içinde
  kalıyor, ışın deftere çarpmıyordu. Geçişte iki pozun değeri harmanlanır.
- **Ekran kâğıtları:** `SimDeskDataSource` GameController olaylarıyla kirlenir ve karede en çok bir kez
  `SimDeskBuilder.Build(sim, state)` çağırır: harekât bittiyse (kapının kâğıdı kapandıysa) son rapor
  (`FinalReportBuilder` → `FinalReportData`). `DeskPresenter` modeli `FinalReportView`'a dağıtır, YENİDEN BAŞLA'yı
  (`"Restart"`) `SimDeskCommands`'a iletir; `SiginakFinal` rapor açılınca kamerayı harita pozuna alır ve damganın sesini
  çalar. Rev6 Aşama 3 (S34): YENİDEN BAŞLA'nın solunda MENÜYE DÖN (`FinalReportData.MenuAction`, `FinalReportView.MenuClicked`) →
  `SiginakFinal` → `SiginakCabinet.ReturnToMenu()`; KAZANILDI damgası mavi (`stamp.won`, S22), KAYBEDİLDİ `stamp.lost`; ölçüt satırları
  dikey yığılır (düğmelerin üstünde kalır), gövde yazıları 18 px; karartmanın alt kenarı teleks şeridinin üstünde (59 px). Rapor (Revizyon 2 · S8; Ek 4 · E3'ten beri ızgara): işgal ızgarası `OccupationGrid` (`MaskableGraphic`; 12 bölge × vardiya ızgarası, verisi `OccupationGridBuilder`), eski şerit `OccupationChart` ve FIN'in kapalı göstergeleri Ek 4 · E4 adım 11'de silindi;
  kırılma anları sunumda türetilir (baskın kaydı, `S.Moments`, kapı kaydı). Ayarlar dolabı `IDeskSettings`
  (`BridgeSettings`: `AudioPrefs`, dil) ile çalışır; `DeskPresenter.settingsCabinet` bağlar.
- **Operasyon raporu** (Revizyon 2 · S7, `SiginakOperation` + `OperationReportBuilder` + `OperationReportView`,
  `SiginakHud › Operation report`): okunmamış baskın günlüğü (`LiberationDeskView.RaidReportPending`) baskın sahnesi
  kapanınca açılır: kamera harita pozuna, kâğıt iner. Rev6 Aşama 3 (OP): harita %55 kararır (`colors.report.opDim`; teleks şeridi
  karartmanın üstünde), yatay kâğıt 1060 × 600 @ (430, 65) (`space.opReport`); tek damga (SEKTÖR GERİ ALINDI mavi çift
  `stamp.sectorRetaken`, İŞGAL ALTINDA / KANAT DÜŞTÜ kırmızı çift `stamp.lost`), KAZANÇ / BÖLGE / YZ blokları (`OperationBlock`),
  KİŞİLER (en çok 4 yuva, `OperationPerson`: rol yuvarlağı, sonuç, amber yara satırı `InjuryLine` (S16), deneyim, yeni unvan ve
  KAYBEDİLDİ damgaları; yaralı satırı uzar, satırlar `rowsBottom` 514'te biter), not ve dipnot (`contentBottom` 590), MASAYA DÖN.
  Model `OperationReportData` (`Region`, `Subtitle`, `Stamp`, `Blocks`, `People`, `Note`, `Footnote`); kurucu önce `Structure`'ı yazar,
  eski alanlar (SONUÇLAR çıktısı) aynen. İplik ve halka (`SiginakMap.SetReportString`) kalktı; `Release` iplik kalıntısını temizler. Sayaçlar o ana kadar bekler (`SiginakOperation.HoldCounters`), sonra döner; başarılıda ± fişleri ve
  sektör işaretinin mavi onayı (`LiberationRegionMarks.AnimateRetaken`). Enter/Esc/düğme tepsiye dosyalar ve
  `LiberationDeskView.MarkRaidReportSeen` raporu okundu sayar. Açıkken masa kilitli (`InputBlocked`).
- **Sunucu ödülü** (tesis aşama 9; `SiginakServerReward`, `Desk/Scripts/Bridge/Siginak/`; veri `FacilityRewardText`): bölgeyi
  tamamlayan baskının raporu dosyalanınca (`SiginakOperation` → `Present`) ödül kâğıdı kapıdan gelir: kapının yanındaki panoya iner
  ve kapı vurur (`Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md` §A; olay tutanağı da aynı yoldan gelir; bugün panoya değil belge
  çekmecesine, aşağıda). Kâğıt sığınak olayı tutanağının
  görünümünün (`ShelterEventPaper.prefab`, `ShelterEventPaperView`) DeskGame'deki ikinci örneğidir ("Sunucu ödülü", EVRAK tepsisinin
  ikinci çapasında); denetleyici "Sunucu ödülü denetleyicisi" nesnesinde, `LiberationDeskView`, `SiginakDesk` ve `SiginakOperation`'a
  `serverReward` ile bağlı. Karar tek komuttur: `GameController.ExecuteBoardCommand(s => s.ChooseServerReward(bölge, seçim))`
  (`server_reward`). 2026-11-23'ten beri kâğıt kapının yanındaki çift taraflı belge çekmecesine gelir (`SiginakRoom/Belge çekmecesi`,
  `PassDrawer` + köprüsü `SiginakPassDrawer`; tasarım §A.0): çekmece açılınca tabladaki kâğıt alınır, Esc tablaya geri koyar, karar
  verilince kâğıt tablaya konur (`ShelterEventPaperView.Where.Outbox`) ve şalter çekilince gizlenir (yalnız sunum, kayda girmez). Yeni
  belge çekmece kapalı ve boşken gelir (`RequestDelivery`). Çapasız sahnede eski tepsi yolu sürer. Kayıttan devamda kâğıt animasyonsuz
  çekmecededir, çekmece kapalıdır (`Where.Door`). Eldeyken masa
  kilitli (`LiberationDeskView.RewardBusy`).
  **Rev6 Aşama 3 (tasarım §A.0a):** çekmece `DocDrawer6` modelidir (`Prefabs/Rev6/oda`, kalıcı kurucu `Rev6RoomModels`; sahnedeki
  `Belge çekmecesi`, `Tabla` ve çapalar aynı adla korundu), kapı ile kabul tezgâhının arasında (kök 2,2 · 0,97 · −0,10). Beş durum
  (`DocDrawerState`: Empty, DocWaiting, Open, DecisionReady, Sending; `PassDrawer.SetState`, `SiginakPassDrawer.StateOf`), iç saatli
  yanıp sönme (`Advance`, döngü 0,8 s), lambanın gölgesiz nokta ışığı; değerler `admission.docDrawer.*`. Tavanda gölgeli `drawerSpot`
  (R10, `lights.drawerSpot`). Çekmeceden alınan kâğıt kamerayı K8D okuma pozuna götürür: `DocReadFocus` (Bridge, düz sınıf; iki belge
  köprüsünde birer örnek: `Take` sonrası `Enter`, `Update` sonunda `Sync`, `Restore`/`OnDisable` başında `Leave`) kâğıdı ekranın soluna
  alır (`ShelterEventPaperView.SetHandLayout`, `shelterEvent.hand.k8d`) ve kâğıt elden çıkınca kamerayı geldiği poza döndürür; yalnız K8
  ailesinden girilir, poz yoksa eski davranış. Tutanak yüzü (`ShelterEventPaperFace`) 240 × 148 mm, üç sütun SEÇENEK | BEDEL | RİSK,
  puntolar K8D pikselinden; risk tonu ve kesik KAPALI izi `ShelterEventPaperData.RiskTone`/`ClosedAi`'den (S30), onlar da Core'un salt
  okunur `ShelterEventOption.RiskAi`/`ClosedAi` bayraklarından (`ShelterRiskTouchesAi`, `ShelterClosedByAi`; komut değil, RNG yok). Bekleyen ödül kilidinin bütün yüzeyleri (`RaidPaperFacts.DisabledReason`,
  `TelexReasons`, `CrtViewBuilder`, `RadioLogBuilder`, `OperationReportBuilder`) tek yardımcıyı okur: `FacilityRewardText.Pending`
  (bayrak, kartlı oyun, `Ending == null`, baskın yok).
- `DeskInput` klavyenin tek sahibidir: ayarlar dolabı açıkken Esc (dolabın kendi Tab/okları ayrıca); son raporda Enter; aksi hâlde 3 planlama, Esc
  ayarlar/geri. Odanın anahtarları (`StationKeyRail`: SIĞINAK, KAPI, MASA; üst kenar şeridi `EdgeLine` Rev6 Aşama 3'te kalktı, S26;
  AYARLAR çipi yok: ayarlar odadaki dolapta, sağ üstteki plaka yalnız dizilerde ATLA), vardiya raporu ve operasyon raporu kendi tuşlarını dinler. DeskGame klavye tuşu **yazmaz**: tuş
  fişi, “Enter/Esc/Home” ipucu ve üzerine gelme etiketinde kısayol yok (`IHoverSource` yalnız başlık ve satır); her
  kısayolun tıklanan bir karşılığı vardır (kapı kâğıdının alt satırı `DoorCardView.Dismissed`). Tek istisna aday ekran kartının alt
  satırı "sağ tık / ESC: kartı bırak" (karedeki gibi; ACIK_SORULAR S79). Tuş başlıklarında istasyon simgeleri (`tx_key_*`,
  `SiginakTextureBaker.KeyIcons`; başlıkta aydınlatılan saydam dörtgen `Key icon *.mat`). Baskın tahtası (Baskin) kendi kısayol ipuçlarını gösterir.

## Menü sahnesi (`Desk/Scenes/Giris.unity`)

Sığınak 07'nin kapısız sahanlığı (Rev6 Aşama 2, kartlar M0–M3; yerleşim `Docs/UI_Rev6/uygulama/.../kaynak/three/rmenu2.js`).
Ek 4 · E1'den (1 Aralık 2026) beri modelleri Ek 4 paketinin GLB'leri, görünüşü paketin tasarım karelerine kalibre (ayrıntı
`Docs/UI_Rev6/uygulama_ek4/raporlar/E1/E1_rapor.md`). Build listesinde ilk; oyun buradan açılır. Sahne tek seferlik betiklerle
kuruldu (kalıcı kurucu yok); dünya koordinatları DeskGame'inkilerle aynı. Duvara takılı her şey `Entrance/Menu wall` çerçevesinde:
kök (2,2; 0; 0,25), dönüş (0, −90, 0); yerel +x ekranda sağ, −z kameraya; rmenu2'nin (x, y, z) noktası bu çerçevede (x, y, −z)
(tokens › `menu.rev6.origin`).

```
EventSystem          [InputSystemUIInputModule]
Entrance             Menu wall: GLB_kok (Y180; Ek 4 GLB varyantları: duvar, puantaj_saati, kart_rafi_V014/V001, buat, boru_kablo,
                     lamba_sol/sag, dört levha, cikis_govde), Pivot_ibreler (akrep, yelkovan), Saat yazıları (üç pencere, PUANTAJ),
                     Pivot_kol (Kol telafi → cikis_kol), Pivot_dil (Dil yönü/Dil → cikis_dil), ÇIKIŞ yazıları (DİKKAT, CAUTION
                     kutusu), EN genişlemeleri (LocVariant), Kart rafı · DEVAM (ShiftCard, Kepenk), Kart rafı · YENİ HAREKÂT
                     (BlankDeck: boş V.001 kartı), PunchClock, SettingsCabinet (SettingsCabinetMenu: kapalı GLB + Interior),
                     ÇIKIŞ (ShiftSwitch, DeskTarget), Lamba · sol/sağ (spot + yakın dolgu), Işıklar (Başlık lekesi, Uzak dolgu;
                     Levha dolgusu kapalı), 4 × Levha (TXT_Main, TXT_Sub; DeskTarget), Title root (TXT_Title, 2. geçiş,
                     Damlalar · TR/EN, TXT_Subtitle); Rev6 Aşama 2'nin modelleri kapalı (silinmedi);
                     Time clock (TimeClock), Poses (M0 overview, M2 clock, MS son şalter, M1 ayarlar; her biri Rev6Son poz adıyla),
                     Main Camera (EntranceCamera, Rev6SonDriver, PhysicsRaycaster; fiziksel kamera, renderer 1, AA yok),
                     Menu volume (yalnız bu sahnenin hacmi: Art/Rev6/MenuVolumeProfile)
EntranceUI           Overlay 45: HoverTag (Rev6Menu düzeni: Shadow, Fill, Edge, üçgen Pointer), Fade (Overlay 100, #050505 örtü;
                     çocuğu Hayalet başlık)
Audio                AudioDirector (game boş)
Entrance controller  EntranceController, BridgeSettings (veri kaynağı yok), EntranceInstruments
```

- `EntranceController` (Bridge/Entrance): karanlıktan açılış (lambalar iki kırpışmayla), kayıt özeti
  (`SaveStore.Load` → `BriefingBuilder.Summarize`, arka iş parçacığında) karta yazılır; kayıt yoksa DEVAM rafının kepengi iner
  (`TimeClock.shutter`, boy ölçeği) ve kart, saat ve DEVAM levhası tıklanmaz. Pozlar `MenuPose` (çapa, dikey FOV, lens
  kaydırması, Rev6Son poz adı `sonPose`); kamera fizikseldir (`EntranceCamera`, sensör 36 × 20,25, M0 lensShift.y 0,0912; S8).
  Levhalar: DEVAM ve YENİ HAREKÂT M2'ye, AYARLAR dolaba, ÇIKIŞ şalterin ilk adımına götürür. Karta ya da saate tık kayıttan devam,
  boş deste yeni harekât (kayıt varsa kıskaç iki adım, İPTAL EDİLİR fişi; S5).
- **Görüntü hattı (Ek 4 · E1 5):** menü kamerası `PC_RPAsset`'in ikinci renderer'ını kullanır: `Assets/Settings/PC_Renderer_Menu.asset`
  (indeks 1; PC_Renderer'ın kopyası, farkı menünün SSAO'su: 0,08 m, şiddet 1,0, doğrudan 0,9, After Opaque). İndeks 0
  (`PC_Renderer`) varsayılandır; oda indeks 2'yi (`PC_Renderer_Oda`; "DeskGame sahnesi › Ek 4 · E2"), baskın indeks 4'ü
  (`PC_Renderer_Baskin`; "Baskın tahtası") kullanır. URP varlığında MSAA 4×;
  menü kamerasında TAA yok, kenarlar MSAA'dan. DeskGame ve Baskin kameralarında da
  `allowMSAA` açık, AA None. Hacim `MenuVolumeProfile`: ACES, pozlama 0,737, bloom (eşik 0,95, şiddet
  0,55, saçılma 0,75); URP vinyeti, greni, mercek bozulması ve renk saçılması 0. Vinyet, gren ve mercek `Rev6Son` geçişindedir
  (Ek 4 · E0: `Runtime/Graphics/Rev6Son*`; `Rev6SonFeature` varlığın her renderer'ında, After Rendering Post Processing; yalnız
  `Rev6SonDriver`'ın sürdüğü kamerada koşar, değerler kamera başına). `EntranceCamera.Go(MenuPose, s)` pozun `sonPose` adını
  sürücüye verir (`post.rev6Son.poses`: M0, M1, M2, MS; geçişte 0,25 s karışım). Gökyüzü `Art/Rev6/Ek4/Env/Rev6Env_R90` (roomenv
  HDR'si 90° döndürülmüş; K21), ortam ve yansıma Skybox ×1, pişirilmiş `Scenes/Giris/LightingData.asset` (`Giris.lighting`'te
  Baked ve Realtime GI kapalı). Spotlar PROMPT tablosundan: three şiddeti ÷ π, çerezler `Art/Rev6/Ek4/Cookies`, Custom gölge
  çözünürlüğü, `normalBias` 0 (URP spot sapmasını menzille büyütüyor); değerler `menu.rev6.lights`, `Rev6Ek4MenuTests` sahne = token
  sınar. Dolap açıkken (M1) `EntranceController.shadowOffInCabinet` (Başlık lekesi) gölgesiz: kabin lambasıyla gölgeli ışık en çok 4
  (K23).
- **M3 (giriş dizisi; Ek 4 · E1 7 ve 8d):** yükleme tıkla başlar (`allowSceneActivation` false). t = 0 damga anı (`TimeClock.Stamped`,
  `GameLaunch.StampedAt`). Kart M2'de basıldıysa kamera 0,4 s'de M0'a döner (K36), M0'da basıldıysa kıpırdamaz. Anlar
  `motion.entrance.m3.*`'ta: zil (`Cue.ClockBell`, eski DoorBuzzer numarası 95) 0,05; sağ lamba 0,10, sol lamba 0,30, uzak dolgu
  0,40'ta kırpışarak söner (`lampOffS` 0,08); camlar ışıktan yavaş, `glassOffAtS`'e (0,75) dek düz çizgiyle. Ortam ışığı ve yansıma
  (`RenderSettings.ambientProbe`, `reflectionIntensity`) üçünün en yükseğiyle söner, başlık lekesi yandıkça `ambientFloor` ×
  seviyesinin altına inmez; yalnız menü sahnesi etkin sahneyken yazılır, `OnDisable` ve `OnDestroy` tabanı geri yazar. Başlık lekesi
  sol lambadan 0,6'ya dek `titleHalfLevel`'e (1,1; tasarım karesi kazandı) çıkar, 0,75'te 0,2 s içinde söner. Gösterge lambaları
  `EntranceInstruments.SetIndicators` ile: ÇIKIŞ'ınkiler lambalarla söner, dolabınkiler başlık yandıkça `cabinetIndicatorFloor`
  (0,3) seviyesinde kalır. Örtü (#050505) 0,6'dan 0,35 s'de kapanır; çocuğu "SON ŞALTER" hayaleti (K37) aynı aralıkta `ghostAlpha`'ya
  (0,02; doğrusal uzayın alfası) çıkar. Örtünün tuvalinde `vertexColorAlwaysGammaSpace` açık (kapalıyken #050505 8 bit doğrusalda
  0 oluyordu). `blackHoldS` (0,05) sonra örtü hayaletle `EntranceVeil`'e geçer ve DeskGame etkinleşir. Zımbanın amber lambası giriş
  bitene dek yanık kalır. Yeni harekâtta da menü adımları aynı; DeskGame'de emir belgeli açılış değişmez (S6).
- **Sahneler arası örtü (`EntranceVeil`, Bridge/Entrance; 8d tur 25):** sahnede durmaz, çalışma anında kurulur. M3'ün sonunda
  `EntranceController` `HandOver(fade)` çağırır: örtü (Fade) ve çocuğu hayalet, `DontDestroyOnLoad` yeni bir Overlay tuvaline taşınır
  (en üst sıra; ölçekleyici menünün kök tuvalinden kopya). DeskGame'de `SiginakBriefing.OpenReturn` örtüyü masa lambasının anına
  bırakır (`ReleaseAt`), `OpenOpening` hemen kaldırır (`Release`). Örtüyü kimse almazsa yeni sahnenin üçüncü karesinde kendiliğinden
  kalkar (menüsüz akış ya da hata siyahta kalmaz). Oyun durumuna dokunmaz.
- **ÇIKIŞ (MS):** `ShiftSwitch` (eski kip): ilk tık sarı kilit dilini 68,75° (1,2 rad) kaldırır, kamera MS'e gider, etiket üç satır
  (ÇIKIŞ / kol serbest: aşağı çek / vazgeç: başka yere bas); ikinci tık kolu −126°'ye indirir, lambalar söner, `Application.Quit`.
  Başka yere sol tık, sağ tık ya da Esc dili indirir ve M0'a döner. Ek 4 · E1'den beri gövde, kol ve dil paketin GLB'leri
  (`cikis_govde`, `cikis_kol`, `cikis_dil`): `ShiftSwitch.lever` = `Menu wall/Pivot_kol` → `Kol telafi` (Rx +18,3°) → `cikis_kol`, dil
  `Pivot_dil` → `Dil yönü` (Y270) → `Dil` → `cikis_dil`. Çarpıştırıcı gövde, kol ve kalkık dilin köşe noktalarının kutusu. Eski gövde
  (`PowerBox3Body_SM`), kol, dil zinciri ve DİKKAT plakası kapalı.
- **Işıyan parçalar (`EntranceInstruments`, Runtime/Entrance):** iki lambanın camı (`lamba_sol`/`lamba_sag` Node-1), ÇIKIŞ'ın üç
  gösterge lambası (`exitLamps`: `cikis_govde` Node-3/5/7) ve kapalı dolabın gösterge lambaları (`cabinetLamps`: `ayarlar_dolabi`
  Node-3/5/7; `OnEnable`'da seviye 1). Hepsi URP/Lit ışıması: malzemenin `_EmissionColor`'ı × seviye, renderer başına
  MaterialPropertyBlock (`SetColor`); paylaşılan malzemeye dokunulmaz (MAT16/17/18 ÇIKIŞ ile dolabın kanal lambalarında ortak, K43).
  `SetLamp`, `SetPower` (açılış, kapanış), `SetExitIndicators`, `SetIndicators(exitLevel, cabinetLevel)` (M3). Eski `_Emissive_Power`
  yolu kalktı. **K29 notu:** malzemenin HDR `_EmissionColor`'u GPU'ya sRGB → doğrusal çevrilmeden gidiyor,
  `MaterialPropertyBlock.SetColor` çeviriyor (Play'de kanıtlandı). Ek 4 kurucusu (`Rev6Ek4MenuGlb`) ışımayı gama yazdığı için
  malzemeyle yanan lamba soluk ve beyazımsı kalır; dolabın lambaları bu yüzden blok yolundan yanar. Açık dolabın yeşil lambaları ve
  kabin lambası şeridi hâlâ malzeme yolunda. Kök düzeltme (kurucu doğrusal yazar, blok `SetVector` kullanır) M1'in dengesini değiştirir;
  geliştiricinin kararı.
- **Puantaj saati ve kartlar (Ek 4 · E1 3a–3b; S1, S2, K9, K10):** `TimeClock.windows` üç pencereye vardiya numarasını birer rakamla
  yazar (14 → "0 1 4"); `stampRows` kartın sekiz damga satırına bitmiş son sekiz vardiyayı yazar (`V.{0:000}`, eskiden yeniye);
  `freshRow` damgada boş kartın ilk satırına "V.001" basar. Eski delikler (`punches`) ile rol ve sığınak satırları ("KOMUTAN /
  SIĞINAK 07") kalktı. Akrep ve yelkovan `Menu wall/Pivot_ibreler` altında GLB düğümlerinin kopyaları; yelkovan
  `Time.unscaledTime / 60` ve basış sayısıyla döner.
- **Dolap (Ek 4 · E1 3c):** Giris'e özel `Siginak/SettingsCabinetMenu.prefab`'ta kapalı ve açık dolap iki ayrı GLB. `CabinetClosedModel`
  (Runtime/Settings, iç kökte) iç kök açılınca kapalı modeli gizler, kapanınca geri açar; ortak `SettingsCabinet` değişmedi, odadaki
  dolapta bu bileşen yok. Kapak `Interior/Pivot_kapak` +118°. Kabin lambasının şiddeti `SettingsCabinet.bulbIntensityKey`'den (Giris
  `menu.rev6.lights.cabinetLamp`, oda varsayılanı `cabinet.bulbIntensity`). Dolap sesleri `EntranceController.cabinetSoundAt`'tan
  panlanır (dolap kökü artık Menu wall'un orijininde).
- **Yazılar (Ek 4 · E1 4 ve 8d):** menünün bütün yazıları 3B `TextMeshPro`: lossy ölçek 1, punto = em × 10, `Baseline`, yüzeyden
  0,5 mm önde, otomatik boyut kapalı. Harf aralığı 0 değilse `fontFeatures`'tan `kern` çıkar (tasarımın tarayıcı tuvali harf aralıklı
  yazıda kern uygulamaz). Malzemeler `Art/Siginak/Materials/Text/` altında, shader `TextMeshPro/SRP/TMP_SDF-URP Lit EnvK`: TMP'nin
  ışıklı grafiğinin proje kopyası (`Art/Rev6/Ek4/Menu/TMP_SDF-URP Lit EnvK.shadergraph`), Occlusion ← `_EnvK`, Smoothness ←
  `_Smoothness`. Değerler `menu.rev6.textEnvK` (duvar 0,08, yüzey 0,12, etiket 0,28) ve `menu.rev6.textSmoothness`; test malzeme =
  token sınar. 3rdParty'deki `TMP_SDF-URP Lit.shadergraph` değişmedi: TMP paketi güncellenirse kopya elle eşitlenmeli. DeskGame'in de
  kullandığı `BSS-ExtraBold SDF URP Lit` ve `CP-Bold SDF URP Lit` değişmedi. EN'de punto küçülmez, yüzey genişler (`LocVariant`,
  aşağıda "Lokalizasyon").
- **Geri adım:** Esc ve sürüklemesiz sağ tık bir seviye: dolap → kıskaç → kilit dili → yakın poz → M0; oyundan çıkarmaz.
- **Üzerine gelme (M2/MS):** `DeskTarget.tagAnchor` doluysa `HoverTag` kâğıdı imleç yerine çapanın yanında, boş duvarda açar
  (`IHoverAnchor`). Giris'teki örnek `Layout.Rev6Menu` düzenindedir (Ek 4 · E1 6; odanınki `Classic` kaldı): kâğıt düzen grubuyla değil
  kodla kurulur, ölçüler `menu.rev6.hoverTag.*`'tan (w = en geniş satır + 36, h = 30 + 28 × satır, çapadan 26 px; işaretçi
  `UIPolygonGraphic` üçgeni). Gölge önceden bulanıklaştırılmış 9 dilimli doku (`Art/Rev6/Ek4/UI/e4u_hover_golge.png`,
  `Tools/ek4/hover_golge.py`). Arayüz doğrusal karıştığı için doku ve Image alfası tasarımın gama karışımına pişirilir
  (`shadow.linearK` 1,55; Image alfası 1 − (1 − α)^k). k zeminin tonuna bağlı (menünün koyu duvarı); etiket açık zeminde açılırsa
  yeniden bakılmalı. Kart üzerine gelince 45 mm kalkar, 8 mm öne gelir, −0,035 rad döner (`TimeClock.cardHover`).
- **Modeller ve dokular:** Ek 4 · E1'den beri görünen modeller paketin GLB'leri (glTFast; `Art/Rev6/Ek4/Menu/Glb`).
  `Tools/ek4/menu_glb.py` GLB'lerden dokuları ve `menu_glb_malzeme.json`'u çıkarır. `Rev6Ek4MenuGlb` ("Corrigible/Rev6/Ek 4/Menü GLB
  setini kur") dokuların içe aktarma ayarını, 81 URP/Lit malzemeyi (`Menu/Materials/e4m_*`, envK `Rev6EnvK.Apply` ile) ve 18 prefab
  varyantını (`Prefabs/Rev6Ek4/Menu`: düğüm başına malzeme, gizlilik, gölge) kurar. Kalıcı ve idempotenttir, sahne kurmaz; varyantların
  geçersiz kılmaları düğüm kimliklerine bağlı olduğu için GLB yeniden alınırsa araç yeniden koşulur. Sahneye yerleştirme tek seferlik
  betiklerle yapıldı (`Rev6SceneRefs.RefsInto` dış bağları sayar, `PlaceLike` dünya pozunu kopyalar). Rev6 Aşama 2'nin üreticileri
  `Rev6MenuModels` ve `Rev6MenuWallBaker` yerinde (`Rev6MeshKit` yordamsal mesh yardımcısı); `Rev6MenuModels`'in ÇIKIŞ mesh'leri
  (`MenuExitLever_SM`, `MenuExitLatch_SM`, `MenuCaution_SM`, `PowerBox3Body_SM`) menüde artık kullanılmıyor.
- **DeskGame açılışı:** `LiberationDeskView.Start` `GameLaunch.Take()`'i okur. Devam: `SiginakBriefing.OpenReturn` — menüden
  gelindiyse (`GameLaunch.TakeStampedAt`) masa lambası damgadan `deskLampAtS` (1,2 s) sonra yanar; menünün örtüsü o ana dek açılışı
  örter (`EntranceVeil.ReleaseAt`). Oda ampulü masa lambasının anından `motion.opening.returnS` (0,6 s) içinde kırpışmadan, düz
  çizgiyle yanar (`OpeningSequence.Play(..., deskLampAt)`); kamera K1, teleks KAYITTAN DEVAM · V.nnn. Yeni: açılış + emir belgesi
  (damga anı yok sayılır, örtü hemen kalkar). Niyet yoksa (DeskGame doğrudan açıldı: editör, testler, görüntü seti) bugünkü açılış.

## Baskın sahnesi (`Scenes/Baskin.unity`)

```
Raid Camera        ortografik, indeks 4; SadeRaidCameraFraming, Rev6SonDriver, RaidPieceTextWeight
Desk Lamp          anahtar ışık; RaidShadowQuality (gölge kopyası, iki kat çözünürlük)
Top Spot           gölgesiz tepe spotu (Cool Fill kapalı)
Raid Volume        post (öncelik 20); Raid Ambient [RaidAmbient] ortam sondası
SteelTable         çelik masa
SteelBoard         [RaidSteelBoard] çelik pafta: pafta_bos prefab'ı, Body (çalışma anı gövdesi)
Board              [RaidBoard3D] Tiles / Pieces / Marks (Settings/RaidPieceLibrary)
WorldLabels        ekran etiketleri (Overlay, sıra 10)
RaidOutcomeCanvas  [RaidOutcomeDim] baskın bitince karartma (sıra 8); Shade [RaidOutcomeShade]
RaidIntentCanvas   IntentLayer [RaidIntentLayer] niyet ve kural okları (sıra 9)
RaidHUDCanvas      LiveRaidDataSource, RaidCommands, RaidPreviewOverlay; RaidHud.prefab
RaidPanelCanvas    RaidPanels.prefab: kurallar, duraklatma, sonuç kartı
RaidEventSystem    [RaidEventSystemGate] ana EventSystem varken yereli kapatır
                   BoardBase ve BoardBackground (keçe) Ek 4 · E5'ten beri kapalı
```

- **Rehberin işaretçisi (2026-11-24):** `TutorialTargets.For(adım, bağlam, baskın, seçili)` (Bridge, saf) adımın hedefini seçer:
  sahnedeki `TutorialAnchor` kimliği (DeskGame'de 9 masa hedefi; `RaidHud.prefab`/`RaidPanels.prefab`'ta 6 baskın hedefi; kimlik
  listesi `TutorialTargets.DeskAnchors/RaidAnchors`), pano alanı (`BoardView3D.PocketCorners`: görev cebi, "bosta" tepsisi, "depot"
  satırları; pano dünyada dönük olduğu için dört köşe izdüşürülür) ya da baskın karesi (`MoveHint`, `GateTile`, `CrateTile`,
  `IntentTile`; tahtanın kamerası, `RaidDataSource.Board`). `SiginakTutorial.UpdatePointer` dikdörtgeni `TutorialPointerView`'e
  verir (rehber tuvalinde, notun altında; dört kenar ve kâğıt etiket, `ui.focusRing`; ışın almaz). Not hedefin üstüne düşerse
  `TutorialNoteView.SetLeft` karşı köşeye kaçar (masada). Baskında tahtanın karesini tahta kendi çizer: `SiginakTutorial.UpdatePointer` →
  `RaidBoard3D.SetGuideTile(kare, yazı)` (rehber karesi ve sekmesi); HUD hedeflerinde çerçeve yine `TutorialPointerView`'dedir. "İlk kez" notları `PlanningTutorialFlow.FirstNotes` (konu koşullu; görülenler
  `Corrigible.PlanningTutorialFirstNotes`). Adım `Corrigible.PlanningTutorialStepId` ile kimlikle saklanır. İlk baskın bitene dek
  `SiginakTutorial.SealsShift` vardiya şalterini mühürler (`SiginakShiftClose.LockReason(…, tutorialSeal)`, masa üzerinden
  `SiginakDesk.Tutorial`).
- **Kartlı başlangıç rehberi:** `SiginakTutorial`'ın serileştirilmiş `planningBoard`, `shiftClose` ve (KOS aşama 8) `shelterEvent`
  bağları. Aşama 8'de akışa konu adımları eklendi (`PlanningTutorialStep.Topic`): ilk vardiyadan sonra `PlanningTutorialFlow`
  bekleme adımında durur, kapıda grup ya da açık tutanak belirince onun adımını seçer; "bir kez karara bağlandı" bilgisi
  kayıttan türetilir (`Admission.Passed`/kurucu olmayan dosya, `event_decide` komutu), devamda da doğrudur. Yer tutuculu
  metinler (`BodyText`, `GoalLine`) simülasyonu yalnız okur. `SiginakLastSwitch` rehber sürerken `Active`'i okuyup mühürler. Konu bölümünde not sayacı "REHBER · KONU" yazar. Yeni,
  salt okunur
  `PlanningTutorialContext` → `PlanningTutorialFlow` → mevcut `TutorialNoteView`. `GameController.NewGameStarted` yeni akışı,
  `GameLoaded` yalnız aynı tohumun kayıtlı rehberini açar. İlk `Start` bir kare bekler: menünün DEVAM kararı ve tüm Start'lar
  işlenir. Rehber tercihi ancak emir belgesi kapandıktan sonra yazılır. İlerleme ayrı PlayerPrefs anahtarlarıdır; rehber
  komut yazmaz, `GameRecord`'a girmez. `FixedSquad` yalnız eski oyun yolundadır. Panel
  yalnız SONRAKİ/EĞİTİMİ BİTİR düğmelerinde ışın alır; metin ve zemin alttaki masanın tıklarını yutmaz. İçerik aynıysa
  her kare metin/boy yeniden yazılmaz. Geçiş, açılış, dolap ve dosyalama sırasında gizlenir. Baskında masanın
  notu gizlidir, notu baskının HUD'u gösterir (`RaidHudView.GuideNote`, `RaidGuideNoteView`; bağ `SiginakTutorial.Bind`): sol altta, orası
  doluyken sağ altta (`NoteOnRight`); emrin onayı ya da KURALLAR açıkken gizlenir (`NoteHidden`). `TutorialNoteView`'in eski baskın görünüşü
  (`raidLook`) durur, kullanılmaz.

- `RaidLauncher` (DeskGame'de, Game nesnesi): `S.Raid` oluşunca önce kamerayı CRT'ye daldırır, sonra sahneyi
  `LoadSceneMode.Additive` ile yükler; odanın kamera, dinleyici, canvas ve girdilerini kapatır (`hideDuringRaid`: nesneler
  değil bileşenler). Sahne kapanınca önceki `enabled` durumlarını geri yükler. Yolu `IRaidTransition` kancası sürer
  (`SiginakCrt.Approach` → `SiginakCameraRig.BeginDive`): kamera geri çekilme pozuna (`Poses/CrtBack`) doğru çıkar, CRT'ye
  döner ve `CrtDive`'a yaklaşır; tek kesintisiz hareket (`motion.crtDiveS`), vuruşlar yolun kesirleri olarak üst üste biner
  (`diveBackSpan/diveTurnSpan/divePushSpan`, smootherstep ağırlıklar; yol ortasında durma yok). Dönüşte
  kamera monitörde kalmıştır: `Depart` → `BeginReturn` aynı yolu tersinden yürür (`crtReturnDelayS` bekleyip), bitene kadar
  `IsTransitioning` doğrudur (masa kilitli, operasyon raporu kamera varınca iner). Boşluk ya da tık dalışı ve CRT dizisini,
  dönüşte de kamera yolunu atlar. Kanca yoksa eski düz yaklaşma ve anında dönüş.
- `LiveRaidDataSource`, DeskGame'deki `GameController` ile emrin oda oturumunu kurar (aşağıda). Oyuncu sonuçtan rapora
  geçtiğinde `GameController.ResolveRaid` çalışır ve sahne kapanır. Baskın boyunca odanın `DeskInput`'u askıya alınır. Sahne
  tek başına açılırsa `Baskin.Create` ile örnek bir sunucu baskını kurulur (MapSeed 0, `Layouts`, varsayılan kit).
- **Tesis baskınının sunumu (tek oda; `Docs/TESIS-BASKINLARI-TASARIMI.md` §11.5; Ek 5 · A7):** emirde kanadın tek odası, saldırı odası
  yazılıdır (`FacilityRaidSession.Applies`; değilse hata ve sahne kapanır). `LiveRaidDataSource` bir `FacilityRaidSession` kurar (Bridge,
  UnityEngine'siz): odayı `Simulation.OpenRaidRoom` ile açar, biten odanın raporunu kurucuya verilen `advance` ile dosyalar (oyunda
  `GameController.AdvanceRaidRoom` → `raid_room`), sonucu rapordan okur; kendi durumu yalnız açılan oda ve açılıştaki kırılan sivil
  toplamıdır (güven çift sayılmasın), gerisi simülasyondan. Oyuncu metinleri saf `FacilityRaidText`'te (gözcü raporu, oda kapanışı,
  düşenler, temiz oda, yürüyerek çıkış, amaç ve geçit satırları). `RaidDataSource` odanın bitebildiği her yerde (hamle, yetenek, kapıya
  giriş, makine evresi, geri çekilme) `CheckRoomEnd` çağırır: rapor dosyalanır ve sonuç kartı gösterilir. Rapor reddedilirse baskın durur,
  Enter yeniden dener. Kayıttan devam odayı baştan açar; sonuç kartında çıkılmışsa kart gösterilmez, `ResolveClosedRaid` sonucu yazar.
  Üçlü baskından kalan oda geçişi (GEÇ, paftanın kayması, sıradaki oda) koddan silindi. `RaidBoard3D` kapıdaki birimi çizmez, donanımı
  `RaidPieceLibrary.fusePanel/antenna/valve` ve PANO/ANTEN/VANA etiketiyle çizer. Örnek tahtada (sahne tek başına) oturum yoktur ve her
  tesis dalı kapalıdır (`Session == null`, `State.Room == null`).
- **Tesis bina planı (aşama 5; §7, §11.5):**
  - **Core:**
    - `LiberationCampaignState.Facility` (`FacilityState`: `Known`, `Intel`).
    - Teyp `AdvanceRaidRoom`'da, evrak `ResolveLiberationRaidCore`'da.
    - Dinleme `AdvanceFacilityIntel` (`AdvancePlanningBoard` içinde) ve `SpendFacilityIntel`
      (`SelectLiberationRegion` de çağırır).
    - Okumalar: `FacilityKnown`, `FacilityIntelTarget`, `FacilityPlanCells` (odanın makinesiz plan tahtasının kopyası).
    - Hiçbiri RNG çekmez ve komut eklemez.
  - **Görev fişinin yanındaki pafta** (Ek 5'ten beri tek: kanadın saldırı odası, PAFTA 1; sahnedeki üç yuvadan ilki dolar):
    `FacilityPlanBuilder` (Bridge, saf) → `FacilityPlanData` (Runtime) →
    `FacilityPlanSheets` (fişle kayar ve kapanır; Rev6 Aşama 3'ten beri fişin karşı alt köşesinde, `FacilityPlanBandLayout`) → `FacilityPlanSheet` (altı `UILineGraphic` katmanı; aşama 10'da
    yedincisi `counter`, önlemlerin kırmızı kalemi, `plan.counter`;
    geometri `FacilityPlanSketch`'te). Sahnede `SiginakHud › Facility plan`, kadro raporunun önünde; bağ `SiginakMap.plans`.
  - **Gözetim cebi:**
    - `BoardLayout.WatchJob/PocketOpen/BostaZone`, `BoardSnapshot.WatchOpen`, `BoardView3D.watchParts`.
    - Deste bayrağa bağlı: `BoardLayout.Deck(watchOpen)`, `DeckClosed`, `HandOpen` ve `DeckMotion` aynı parametreyi alır; `BoardView3D` her çizimde `BostaDeckView.WatchOpen`'ı yazar ve tepsinin
      çarpıştırıcısını (`deckTray`) kaydırır. Sahne cepsiz yerde kayıtlı; kayıt 21'den beri oyunda değer hep açık (cepsiz
      geometrinin sadeleştirmesi ertelendi).
    - `BoardDropRules.WatchOpen` (`sim?.B != null`; denge yokken "watch"a komut yok, `PlanningBoardPresenter.RetiredJob`'ın
      "watch" kolu oyunda artık çalışmaz); metinler `FacilityWatchText`.
    - Sahnede `PlanningBoard/Body` altında `Slot_gozet` ve `TXT_P_gozet` (`watchParts` açıp kapatır). Üç kutu için bkz. "Ek 5 · K4
      panosu".
  - **Kayda geçen paftalar:** `RaidDataSource.TapeSheets()` bu baskında dosyalanan ve planı bilinen odayı verir (`vm.TapeSheets`). Baskın
    HUD'undaki telsiz masası (YAYINDA lambası, teyp) Ek 5'te kalktı.
  - **Tokenlar:** `tokens_siginak.json › colors.plan.*`, `stamp.noPlan`, `board.layoutMm.*.gozet`.
- **Tesis hamleleri (aşama 7; `Docs/TESIS-BASKINLARI-TASARIMI.md` §4 "Uygulanan hâl (aşama 7)"):** sahne ve prefab değişmedi;
  hamleler mevcut HUD'a çalışma anında bağlanır. Örnek tahtada (`State.Room == null`) her yeni dal kapalıdır.
  - **Girdi ve hamle kipi:** `IRaidCommands.ArmAction()` (E) ve `ChooseAction(int)` (kart satırı tıkı). `RaidHudView.LetterKeys`
    harf tuşlarının tek tablosudur: Q yetenek, **E hamle**, R ekipman, Z geri al, L günlük. Kip `RaidDataSource`'ta tutulur (`ActionKind`,
    `ActionOther`): E kullanılabilir seçeneklerde döner, sonuncudan sonra kapanır; Q, Esc, sağ tık, seçim, Z ve başarılı hamle
    kapatır.
  - **Model:** `RaidViewModel.ActionRows` (`RaidCardRow[]`), `ActionKey` (E'nin kuracağı satır, −1 yok), `ActionArmed`,
    `CargoOnFloor` (yük yerde). Örnek tahtada boş/−1/false.
  - **Kart:** satırlar `RaidPersonCardView`'de prefab'da hazırdır (`RaidPersonRowView` × 10; `RaidHudView.personCard`), fazlası kapanır;
    satıra basmak tuşuyla aynı komuttur.
  - **Kaynak (`RaidDataSource`):**
    - `ArmAction`, `ChooseAction`, `UseAction` (hedef tık → `Baskin.DoAction`) ve `ActionRoutine` (sürüklemede `AnimateWalk`,
      menfezde yakın uca yürüyüş, sonra `Animate`; kapı ya da çıkışta `AnimateLeave`). Yürüyüşte yük alımı `Carrier`
      farkından (`PickCargo`).
    - `MarksFor(vm)` public: tahtanın işaretleri görünüm modelinden kurulur; `DrawPreview` hamle önizlemesini çizer.
    - Yürüyüş yolu (2026-11-24): fare bir yürüyüş karesindeyken `Publish` `Baskin.MovePath` (Core; `WalkPath` + kişinin menzili,
      `Reachable` ile aynı kural, salt okuma) ile `vm.MovePath`'i doldurur; `DrawPreview` onu `RaidBoard3D.SetMovePath`'e verir (tasarımın
      kesik yolu, `RaidDesignMarkLayer`; yürüyen yolun bedava adımları ayrı ağda, `RaidInspectText.FreeSteps`).
      `Move` yolu `DoMove`'dan önce alır, `MoveRoutine` parçayı `AnimateWalk` ile aynı yoldan yürütür (duvarın içinden kaymaz).
    - `Machines`, ilk `ambush-hit`'te evreyi böler: saldırılar → `AnimateMachineMoves(after, alsoDead)` → `Animate(…, indexBase,
      total)`; iki parça da `EffectPlaying`'e tam listenin sırasını ve uzunluğunu bildirir.
    - `OnEffect`, `ambush-hit` ve `cargo-drop` için sunum kopyasını (`machineBefore`) günceller; evre içinde taşıyıcı, YERDE
      damgası ve amaç satırı bu kopyadan okunur.
    - Gövdeler: baskın biterken son nefesini veren ve sedyenin çıkardığı gövdelerin parçası ekiple kalkar (`BodiesLeave`;
      `RaidBoard3D.Marks.Gone`).
  - **Saf metin ve veri** (Bridge, UnityEngine'siz):
    - `FacilityMoveText`: seçenekler (`Options`, `Relevant`, `JointWorks`), ad, ayrıntı, neden, etki, hover (`BodyAt`, `TileTitle`,
      `TileRows`), gövde yardımcıları `Lying` (taşınmazsa ölecek gövde), `GoesWithTeam` (son nefes) ve `OnStretcher` (sedye).
    - `FacilityMoveView.Preview`: önizleme verisi (`MovePreview`: `MoveStroke` çizgileri kare koordinatında, renkler anlam
      anahtarı "good"/"ink"/"graphite"/"threat"; `MoveGhost`, `MoveLabel`, odak karesi).
    - `FacilityRaidText`: gözcü (`Spotter`), kapanış (`Closed`), amaç (`Goal`), kare notları (`BoardNotes`), kapı ve geride kalan
      satırları (`GateRow`, `LeftBehindRow`).
  - **Tahta (`RaidBoard3D`):**
    - `Marks.Ambush` (hat, sahibi tahtada değilse soluk), `Marks.Cargo`, `Marks.Focus`; `Sync` sonunda `SyncFacility` çizer.
    - `AddPreviewStroke`/`AddPreviewGhost` (`ClearPreview` siler).
    - On yeni Fx dalı (`ambush`, `ambush-hit`, `rush`, `drag`, `throw`, `hold`, `open`, `vent`, `cargo-pick`, `cargo-drop`),
      `AnimateWalk(id, path, followerId, followerEnd)`, `PickCargo`.
    - Test erişimcileri: `AmbushLineCount`, `CargoShown`, `FocusShown`, `PieceTile`.
    - `RaidPiece.Init()` tembeldir; düzenleme kipinde Awake çalışmaz.
  - **Operasyon raporu:** `RaidPaperFacts.MaterialGains` büyük sandığın ekini sayar; `OperationReportBuilder` sandık satırını
    sektör satırından sonra ekler; `OperationReportData.MaxResults` (7), sahnedeki `OperationReportView.rows` yuvasıyla aynıdır
    (sahne testi kilitler).
- **Tesis ekipmanı (aşama 9; `Docs/TESIS-BASKINLARI-TASARIMI.md` §5 "Uygulanan hâl (aşama 9)"):** örnek tahtada (`State.Room ==
  null`, `Class == null`) her yeni dal kapalı; kurallar Core'dan (`CanAction`, `ActionTargets`, `PreviewAction`, `DoAction`).
  - **Girdi:** `RaidHudView.LetterKeys`'te **R** ("gear" → `IRaidCommands.ArmGear`); `DigitKeys` 1–4 (kartın `UnitId > 0` ise
    `SelectUnitId`, değilse `SelectUnit`); Tab sıradaki kişi (`NextPersonKey`, `IRaidCommands.SelectNextUnit`). `IRaidCommands.SelectUnitId/ArmGear/ChooseGear` varsayılan gövdeli (eski sahteler derlenir).
    Kip `RaidDataSource`'ta: `GearArmed`/`GearKind`; hamle ve ekipman kipi `Kip`/`KipKind`/`KipOther` üzerinden aynı `UseAction`
    yolunu kullanır; tek kip açık (E ekipman kipini, R hamle kipini kapatır).
  - **Seçim:** uzman harfle (`Selected`), köpek ve tutsak birim kimliğiyle (`SelectedOther`, `SelectId(id, cycle)`); harf araması
    (`Unit(char)`) ve sayımlar `Baskin.IsSpecialist`. Aygıt seçilmez.
  - **Model ve kart:** `RaidViewModel.GearRows/GearKey/GearArmed`, `RaidTeamModel.UnitId/Dog`; kişi kartında önce ekipman satırı, sonra
    hamleler. Satırlar `MaxCardRows`'u aşınca kullanılamayan hamleler tek "Diğer" satırına iner (`actionRowMap`). Köpek ve tutsak aynı
    kartı alır; ayrı ekip kartları Ek 5'te kalktı.
  - **Saf metin ve veri** (Bridge): `FacilityGearText` (seçenekler `GearOptions`/`UnitKinds`, ad, ayrıntı, neden, etki, fiş, kalan tur
    `CaptiveLeft`/`DeviceTurnsText`, hover `UnitRows`/`ObjectRows`, `FreeFloor`), `FacilityGearView` (aygıt hatları `TurretLine`,
    `WinchLine`, `PullEnd`, `DecoyPath`, havlama erimi; Core'un private kuralının kopyası, `FacilityGearViewTests` Core'un makine
    evresiyle eşler). `FacilityMoveText`/`FacilityMoveView` ekipman ve birim türlerini bunlara devreder.
  - **Tahta (`RaidBoard3D`):** `Marks.Devices` (aygıt hattı), `DecoyPaths`, `Bark` (erim karoları), `Tags` (uzman olmayan birimin
    etiketi ve kırmızı bayrağı); kilitlenen makinenin KİLİTLİ notu `GearMarks`'ta (planı atlanan makinenin tahtada notu yok, inceleme
    kartında yazar). `Sync` yeni birimleri
    `RaidPieceLibrary`'nin kendi alanlarıyla kurar (`turret, decoy, winch, dog; wire, plank, scrap`; yoksa Teknisyen × 0,6 ya da enkaz),
    aygıtı `GadgetYaw(Dir)`'e çevirir, tesis odasında karo süslerini (`shutter`, `shutterOpen`, `crateNiche(Open)`, `holdJack`)
    koyar; kırılan engelin yerine enkaz koymaz. On altı Fx dalı `GearFx`'te; önizlemede `AddPreviewArea`. Çizgi kalınlığı ve alfa
    `RaidPieceLibrary`'de (`gearLinePx`, `decoyPathAlpha`, `barkAlpha`). Parça prefab'ları `Desk/Prefabs/Raid/Gear` (Analist
    mesh'leri + `Rev3MaterialLibrary`; yol E).
- **Önlem defterinin sunumu (aşama 10; `Docs/TESIS-BASKINLARI-TASARIMI.md` §6.3, §7.1, §7.3 "Uygulanan hâl (aşama 10)"):** bütün
  metinler saf `FacilityCounterText`'te (`Desk/Scripts/Bridge/Siginak/`; Core'un public okumalarından, kopya kural yok; defter kapalıyken
  hiçbir yüzey metin üretmez: `FacilityCounterText.On`).
  - **Görev fişi:** ÖNLEM satırı `SlipField.Alert` (kırmızı değer, mürekkep işareti); `LiberationMapBuilder.SlipFieldsMax` (5) dolunca
    KAZANIM ile birleşik satır (`MergeWithPerks`). Sahnede beş yuva kalır.
  - **Teleks:** ÖNLEM satırları `SiginakMap.PlayReveal` → `PostCountermeasures` ("BÖLGE ÖZGÜR"den sonra; `seenLearned` ilk bağlamada
    dolar, yalnız reveal sırasında ilerler). Sonuç teleksi `OperationReportBuilder.Telex`; `SiginakOperation`'ın yeni `[SerializeField]
    TelexFeed telex` bağı (= `SiginakMap.telex`), satır `Begin`'de kurulur, rapor inerken basılır (`telex != null` iken; kayıt 21'den beri ana bayrak koşulu yok).
    Telsiz günlüğü `RadioLogBuilder` "YZ önlemi · {ad}".
  - **Paftalar:** `FacilityPlanSheetData.Counters`/`CounterRange` (`FacilityPlanBuilder`), `FacilityPlanSketch.Counter`,
    `FacilityPlanSheet.counter` (üç paftada `drawing` altında `Counter`, `parts`'ın kardeşi).
  - **Baskın:** `RaidDataSource.GearMarks` CIVATALI etiketi; hover, neden ve gözcü satırları `FacilityCounterText`'ten; `FacilityGearView`
    vinç hattını Core'un `Baskin.WinchPulls`'undan, süreleri `DeviceTurnsFor/ClampTurnsFor`'dan okur. `RaidBoard3D` beş yeni Fx dalı
    (`bolted`, `unbolt`, `dwall`, `cut`, `jam`; yeni ses yok). Yayıcı parçası `RaidPieceLibrary.scentEmitter` (+ `emitterFallbackScale`)
    → `Desk/Prefabs/Raid/Gear/ScentEmitter.prefab` (kurgu, yol E); küçük resim `thumb_emitter` (`SiginakTextureBaker.PieceThumbSpecs`,
    `SiginakSpriteManifest`, `DeskSprites`).
  - **Defter ve ödül kâğıdı:** `RecipeData.Answer` (cevap sayfası, kimlik ve dizin temelin), `FacilityRewardText` cevap satırı ve
    `NewPageLine`; `BaseOf` kopyası kalktı (`FacilityGear.AnswerBases`).
- **Kalıcı tahta ve savunmanın sunumu (aşama 11; `Docs/TESIS-BASKINLARI-TASARIMI.md` §9 "Uygulanan hâl (aşama 11)"):** masa metinleri
  saf `FacilityDefenseText`'te (`Desk/Scripts/Bridge/Siginak/`), baskın sahnesininkiler `FacilityDefenseRaidText`'te (`Desk/Scripts/Bridge/`);
  ikisi de yalnız Core okuyucularından (dalga takvimi, süre, röle canı, kuşatma günlüğü, izler), savunma ve iz alt bayrakları kapalıyken
  hiçbir yüzey metin üretmez (`FacilityDefenseText.On`).
  - **Görev fişi:** `LiberationMapBuilder.SiegeSlip` (kuşatma kipi; `SlipData.Siege`, `HasYield/Yield/YieldCost/YieldEnabled/YieldReason`),
    sektör satırı `SlipSector.Siege`, kadro raporu `SquadReport(…, sectorId)`. Sahnede `OperationSlip.yieldAction/yieldLabel/yieldHover/
    yieldFill` (BIRAK; asıl düğmenin altında, kapalı kaydedildi; iki tık) → `IDeskSurface.YieldSector` → `GameController.YieldSector`; SAVUN
    `SiginakMap.SlipAction` → `ConfirmSquad` → `LiberationDeskView.DefendSector` → `GameController.DefendSector`. Kuşatma kipinde ödülsüz
    ÖDÜL satırı kalkar.
  - **Harita ve teleks:** `MapRegionState.Siege/SiegeDue`, `LiberationRegionMarks.SiegeMark` (nabız), `reoccStamp` "KUŞATMA"; `SiginakMap`
    kuşatma günlüğünü izler (kartlı oyunda "KARŞI SALDIRI BEKLİYOR" ve kendiliğinden bırakma teleksi birer kez; primed, kayıttan devam
    basmaz); kartsız vardiya raporu `ShiftReportInput.siege/siegeRegion/siegeFall/siegeFallRegion/siegeAuto`.
  - **Paftalar:** `FacilityPlanBuilder.Build(sim, regionId, sectorId)`; `FacilityPlanSheetData.Traces` (plana uygulanmış izler, kareye
    bakılarak), `FacilityPlanSketch.Traces` mürekkep (`lines`) katmanında, `PlanItem.Barrier/Scrap`.
  - **CRT, telsiz, devir fişi, pano:** `CrtViewBuilder`, `RadioLogBuilder`, `SlipWarningKind.Siege` (8; `HandoverSlipFacts.siegeTrust`),
    `SiginakDesk.PreCheck`/`SiginakShiftClose.PreCheck`, `PlanningBoardSnapshotBuilder.LockReason`. `RaidLog`'un savunma girdisi
    (`Mode == "defense"`) `OperationReportBuilder`, `ShiftReportBuilder.Ledger`, `FinalReportBuilder`, `RaidPaperFacts.MaterialGains`,
    `SiginakOperation`'da ayrılır.
  - **Baskın sahnesi:** `RaidViewModel.Defense/RetreatBody/RulesDefense`; `RaidDataSource` (`TimeoutEnd` savunmayı dışlar,
    `DefenseLastTurn`, `DefenseCard`, gelecek makinelerin işaretleri `DefenseIncoming`'den, dalga haberi `Announce` ile olay şeridine).
    Savunma da tek odadır (kanadın saldırı odası, süre `facilityDefenseTurns`); içeri çekilme yoktur. Tur hücrelerinin adımı tur sayısından
    (`RaidTurnPanelView`); kurallar `RaidRulesText`'te. `RaidBoard3D`: `wave` ve `relay-break` olayları, "GELDİ" etiketi, RÖLE etiketi;
    saha rölesi `RaidPieceLibrary.relay` (+ `relayFallbackScale`); küçük resim `thumb_relay`. Savunma odasında kapı modeli yoktur.
- **Katar ve Yalpa'nın sunumu (aşama 12; `Docs/TESIS-BASKINLARI-TASARIMI.md` §10 "Uygulanan hâl (aşama 12)"):** bütün metinler saf
  `FacilityConditionText`'te (`Desk/Scripts/Bridge/`; yalnız Core okuyucularından: `RegionEvent`, `RegionNote`, `FacilityRoomTurns`,
  `OpenEdgeRows`, `IsOpenEdge`, `TiltSchedule`, `Slides`, `Bolted`, `Hazards`; şart yoksa null).
  - **Masa:** `LiberationMapBuilder.Identity(…, sim)`/`Fields` fişin OLAY'ı `RegionEvent`'ten, bina hover'ı `RegionNote`'tan (kuşatma fişi
    `BuildingNote`); `FacilityPlanSheetData.OpenEdges` → `FacilityPlanSketch.DrawOpenEdges` (çerçeve açık kenarda çizilmez); paftanın
    hover'ı `PlanLine`; `OperationReportBuilder.TeamRows` kenardan düşeni `ReportOverboard(FallShifts(sim.B))` ile yazar.
  - **Baskın sahnesi:** `RaidDataSource` durum satırı, `OnEffect` `fall`/`slide`/`yalpa` ve düşme önizlemesi. Katar'da Teknisyen'in
    kartında AYIR satırı kapalı durur (`FacilityConditionText.DetachLabel`): tek odada ayrılacak vagon yoktur, hedefi ve komutu olmaz
    (Ek5-S5). `RaidBoard3D`: kenar şeridi zemin örtüsüdür (`brink`, `RaidFloorOverlays`), kayma ve yalpa okları `RaidIntentLayer`'da,
    `Sync`'te `Overboard` parçasız, `AddPreviewGhostAt` (kesirli kare), `Animate` `fall` ve `slide`, `EventFx` `yalpa` (`SlideFx`,
    `FallOffEdge`, `playedSlides`). Yatış turunda kamera `rules.yalpa.rollDeg` kadar yuvarlanır (`SadeRaidCameraFraming.RollDeg`,
    `TiltRoll`; HUD düz). Test okuyucusu `HazardShownCount`.
- `RaidDataSource` taktik komut/sunum sınırıdır: kurallar, hedefler ve önizleme Core'dan; görünür niyetler
  `Baskin.Intents` üzerinden gelir. UI kural, hasar ya da RNG hesaplamaz. `RaidHudView` klavyenin tek giriş noktasıdır
  (1 / 2 / 3 birim seçer, tesiste 4 köpek · Tab sıradaki kişi · Q yetenek · E hamle ve R ekipman (yalnız tesiste) · Z geri al · L saha
  günlüğü · ? kurallar · Alt ya da SIRA basılıyken bütün makinelerin sırası (`OrderKeys`, `OrdersHeldChanged`) · Enter emri ilet, Alt
  basılıyken değil (`SendsOrder`) · Esc vazgeç). 1–3 sırası baskının kadrosundan
  (`RaidParams.Roles`, yoksa `Squad`): Teknisyen ve seçilen iki uzman; yetenek satırı yeteneğin kimliğinden (`AbilityName`,
  `AbilityRange`; Madenci ve Sis uzmanında kalan hak).
- `RaidBoard3D`: kare (x, y) → dünya `(x − 3,5, 0, 3,5 − y)`. Bir eylem ya da tur bitince motor durumu anında değişir;
  tahta efektleri (`FxList`) sırayla oynatır, sonra `Sync` ile eşitlenir. Oynatma sırasında girdi kapalıdır (`Busy`).
  Makine evresinden sonra Core robotları yeni plana doğrudan taşır (efekt yok); tahta onları `AnimateMachineMoves` ile
  yeni sıralarıyla tek tek, kare kare yürütür (`MachinePath`: Core.Reachable'ın kuralıyla en kısa yol), uygulanan
  niyetlerin ok ve bayraklarını önce kaldırır, can etiketini robotla taşır. Süreler `RaidBoard3D`'nin alanlarında
  (`machineStepSeconds` 0,16 · `machinePauseSeconds` 0,08 · üst sınır `machineMovesMaxSeconds` 3); hızlı kipte ÷3,125.
  Can, sıra, bina ve hasar etiketleri `RaidScreenLabel` prefab'ıyla ayrı Overlay canvas'ta çizilir (`labels.ek5`); hangisinin ne zaman
  göründüğü "Baskın tahtası › Etiketler"de. Karolar durumdan kurulur:
  `Sync` her karonun türünü (`Cell.T`) karşılaştırır, Madenci'nin yıktığı duvar zemine döner, geri almada duvar geri gelir
  (`BuildTile`); yıkık duvarın yerinde alçak moloz (`BState.Rubble`). Duvar karesindeki hedef çerçevesi bloğun üstünde
  (`WallTop`). Sis (`Cell.Smoke`, yalnız bu turun makine evresinde) kare başına dört soluk küre ve SİS etiketiyle
  (`Marks.Smoke`, önizlemede `SmokePreview`); sise kesilen niyet gri kesik çizgi (`Marks.SmokedArrows`). Saldırı, kalkan ve
  kopya niyetlerinin okları ekran katmanında (`RaidIntentLayer`); 3B'de yalnız mühür, onarım ve patlama çizilir (`DrawIntent`,
  `OverlayKind`). Karo işaretleri `RaidDesignMarkLayer`'dadır; tasarımda karşılığı olmayan küme `Pencil marks.mat`'ta derinlik testli
  kalır (`RaidPieceLibrary.tileMarks`).
- **Bina kiti ve karo giydirme** (`Docs/BASKIN-MEKANLARI.md` Katman 3–5): `RaidRoomKit` (ScriptableObject,
  `Settings/Kits/Kit_<bölge>.asset`) duvarın, sütunun, kanal ve kuyu zemininin malzemelerini, duvar modellerini (`wallModel`,
  `pairModel`, `isolatedModel`, `bridgeModel`), kapılarını (`entryDoor`, `gateDoor`, `exitDoor`), gedik molozunu (`wallRubble`,
  `Prefabs/Rev6Ek4/Baskin/<TESİS>/gedik_molozu`), köprü bayrağını (`bridges`; köprünün yönünü koruması `bridgeKeepsYaw`, yalnız EDDY),
  kanalını (`channelStyle`, `channelMaterials`; ağı `RaidChannelMesh`), sivil ve kopya dolabını (`civilianModel`, `spawnerModel`) ve kare
  rengi paletini (`tilePalette`, `RaidTileColours`; girdi yalnız (x, y), yalnız `Kit_jk` ve `Kit_sea`) tutar. `RaidPieceLibrary.KitFor(bölge, MapSeed)` seçer (MapSeed 0 → `defaultKit`: örnek baskın, görüntü seti; tesis odasının
  `Params`'ı emrin kendisidir, MapSeed = harekât tohumu, `FacilityRaidSceneTests.FacilityRoom_UsesRegionKit` kilitler); `RaidDataSource.OpenState` `Build`'den önce `RaidBoard3D.SetDress` çağırır (`kitOverride` yalnız editörde). Karo
  hiç yeni nesne kurmaz: `RaidTileMask` komşulardan maskeyi (K=1 y−1, D=2, G=4, B=8), yalıtılmışlığı ve rafın ray yönünü
  çıkarır, `RaidTileSkin.Apply` yalnız çocukları açıp kapar ve `sharedMaterials` atar. Duvar (`Wall.prefab`): Body (tek
  `WallBlock` mesh, 3 alt mesh), komşu duvara BridgeE/N köprüleri (varsayılan kitte kapalı), kayar rafta ShelfGear (el
  çarkı ve teker; kare başına ≤3 renderer). Kanal (`Cable.prefab`): Hub (+Junction), dört Edge ve dört Arm, tek karede
  Single. `Build` bütün kareleri, `Sync` türü değişen karenin 3×3 komşuluğunu giydirir; raf ve dinamit canlandırmasında
  köprüler gizlenir (`HideBridges`), bitince yeniden giydirilir. Gedikte `RaidPieceLibrary.BreachRubble(kit)` (kitin molozu). Olay nesneleri kendi prefab'larıyla (`Tube`, `WeldArmBase`, `CeilingDebris`;
  `lib.tube/weldArm/debris`). Kitin adları `RaidKitText`'te (Bridge; inceleme kartının gri alt satırı ve KURALLAR lejantı).
  **Tel örgü düzlemleri** iki yüzlü ağ ve tek yandan çizilen malzeme (`e5_*_tek_yuz`) taşır; URP arkadan görünen yüzün normalini çevirmediği
  için iki yandan çizilen tek yüz puslu görünürdü. na, cn ve af'ta kitin pişmiş ağındadır (`isolatedModel`, `wallModel`, `isolatedModel`).
  EDDY'nin `duvar3`'ünde `Rev3Raid/Wall3_sea` prefabının geçersiz kılmasındadır: kitte `duvar3` yuvası yoktur, oyun onu çizmez; yalnız yer
  kartları (E1–E3, `RaidBoard3D.SetCardModels`) ve EK kit sayfası (`Rev6Ek5KitPages`) kurar. Bekçi `Haze_WirePlanes_TwoFaced_SingleSided`.
- **Baskın HUD'u (Ek 5 · E, çelik; `RaidHud.prefab`, `RaidHudView`):** görünümler yalnız `RaidViewModel`'i gösterir, kuralı bilmez.
  - **HUD kökü:** `Turn panel` (`RaidTurnPanelView`: tur, hücreler, evre çipi), `Top buttons` (`RaidTopButtonsView`: TELSİZ, KURALLAR, GERİ
    ÇEKİL, SIRA), `Inspect card` (`RaidInspectCardView`), `Guide note` (`RaidGuideNoteView`).
  - **`Corners`:** `Person card` (`RaidPersonCardView`, satırları `RaidPersonRowView`), `Command` (`RaidCommandView`: Geri al, EMRİ İLET,
    makine evresinde MAKİNELER OYNUYOR), `Field log` (`RaidFieldLogView`; satırlar `RaidFieldLogText`), `Event strip` (`RaidEventStripView`;
    haberler `RaidViewModel.Events` ve `EventHeld`, metin `RaidEventText`), `End confirm` ve `Retreat confirm` (`RaidConfirmPanelView`;
    satırlar `RaidConfirmText`, `RaidLastTurnText`).
  - **`RaidPanels.prefab`:** `Rules` (`RaidRulesCardView`, metni `RaidRulesText`; ikinci sayfası BU ODADA `RaidRoomRulesView`, bölümleri
    `RaidRoomRulesText.Groups`: savunmada işlemeyen özellik (`AttackOnly`) ve eski izlerin geri aldığı özellik (`Undone`) yazılmaz; açık sayfa
    `RaidDataSource.rulesRoom`, rehberin sürdüğü `SetGuide`), `Pause` (`RaidPauseView`; tek düğme
    Devam et), `Result card` (`RaidResultCardView`, metni `RaidResultText`). `RaidPanelsView` yalnız ilk ikisini bağlar.
  - **İnceleme kartı:** `RaidDataSource.Inspector` kartın kimin olduğunu seçer: kural o karede bir şey yapıyorsa kural kartı
    (`RaidRuleCardText.Acts`, `Card`), değilse birim, nesne ya da kare (`InspectRows`, `RaidInspectText`). Sayılar Core'un önizlemesinden;
    `RaidInspectText.ColdHit`, `FreeSteps` ve `MachineFalls` Core'u tahtanın kopyasında oynatır, durumu değiştirmez.
  - **Çizim:** paneller `SteelPanelGraphic`, parçalar `SteelPartGraphic` (ortak taban `SteelGraphic`, `SteelPanel.shader`, malzeme
    `RaidTheme.steelPanel`); tuvalde TexCoord1–3 kanalları açık olmalıdır. Yazının malzemesini `SteelTextInk` seçer (`RaidTheme.steelText`).
    Değerler `raid_tokens.json › hud.ek5.*`; sabit yerler ve fontlar prefab'da, aynı değerlerde. Yeni panel ya da uzun metin eklenince
    önce `RaidHudEk5LayoutTests` koşulur.
  - Renkler `RaidHudView.C(key)` ile Baskın → Masa → Sığınak temasından. Kadro raporu baskında değil, baskın emrinden önce masada (`SiginakHud › Squad report`, `SquadReportSlip`; `Simulation.LiberationSquadPreview` → `Baskin.SquadReport` → `LiberationMapBuilder.SquadReport`).
- **Kare adları:** kenar harf ve sayıları paftanın GLB'sindedir (güneyde A–H, batıda 1–8); adı `RaidBoard3D.CellName(x, y)` verir, saha
  günlüğü ve inceleme kartı onu yazar ("… · A6"). Türkçe ek `RaidCellText`'te.

### Baskın tahtası (Rev6, Ek 4 · E5 ve Ek 5)

Değerlerin kaynağı `Desk/Data/Sade/raid_tokens.json` (1.6); sahnedeki ve prefab'daki eşleri testler tokenla karşılaştırır. Aşama raporları
`Docs/UI_Rev6/uygulama_ek5/raporlar/<aşama>/`.

- **Kamera:** 45° / 45°, 1080p'de 114,905 px/birim, tahtanın merkezi ekranda (960; 532), uzaklık 20, yakın 0,1, uzak 200, zemin #0C0E0F
  (`camera.*`). `SadeRaidCameraFraming` kadrajı her `LateUpdate`'te yeniden yazar: boy = piksel yükseklik / ölçek / (2 × px/birim), ölçek
  CanvasScaler'ın Expand'ı (`ScreenScale`). `SadeTheme`'in `raid.camera`'sı yalnız DeskGame'in CRT dalış ızgarası içindir.
- **Görüntü hattı:** `PC_Renderer_Baskin` (indeks 4; SSAO), MSAA 4×, AA yok. `Raid Volume` (öncelik 20): ACES, pozlama +0,648 EV, bloom
  0,32 / saçılma 0,55 (`post`). Vinyet ve gren `Rev6SonDriver`'ın "raid" pozundan.
- **Ortam:** `AmbientMode.Custom`. Unity sondayı sahneye yazmaz; `RaidAmbient` (Runtime/Graphics) sahnesi etkin olunca
  `e5_baskin_ortam_sh.asset`'i `RenderSettings.ambientProbe`'a yazar. Yansıma baskının kendi küpü (`e5_baskin_kup.hdr`). Baskın malzemesi
  envK'yi Occlusion ile taşır (ortam tokenı ÷ 0,35): envK'sız yeni bir malzeme parlak çıkar. Kuralı `RaidMaterialEnvKTests` korur,
  kopyalar `Desk/Art/Rev6/Ek5/Baskin/Materials`'ta.
- **Çözünürlük ve gölge:** `RaidShadowQuality` yalnız Play'de etkin URP varlığının bellekteki kopyasını takar (gölge 4096, tek kademe, 30);
  varlıklar değişmez. Dolaptaki anahtar 2× iken `SetDoubleScale` çizim ölçeğini kamera başına uygular (`beginCameraRendering`):
  `ScaleFor` = max(1, min(`render.raid.maxScale`, `maxHeightPx` / ekran boyu)); ölçek `bloomQuarterFromScale`'i geçince bloom çeyrek boydan
  başlar. Yalnız ekrana çizimde.
- **Çelik pafta:** karma: plakalar, derzler ve çerçeve `pafta_bos` prefab'ından, kanal boşluklarını izleyen gövde
  `RaidSteelBoard.Build`'in çalışma anı ağından. Diziler kare sırasıyla (k = 8y + x). Zemin karosu çizilmez, çarpıştırıcısı seçim için
  kalır. Masa `SteelTable`.
- **Yer işaretleri:** `RaidDesignMarks` (ayarlar) ve `RaidDesignMarkLayer` (havuz; türler yürüyüş, üstüne gelinen, çıkış, hedef, gelen,
  köşe ayraçları, rehber, halka, seçim, menfez, hayalet; üstüne gelinen bina ya da nesne `hoverObj`, iptal edilen niyetin hedefi `targetX`). Unlit, saydam, derinliğe yazmaz, kuyruk 3002–3004, ton eşlemeli. Tehlike kareleri
  `RaidBoard3D.DangerTiles`. Kopya niyetinin hayaleti `SyncCloneGhosts`, modeli `CloneUnitType`'tan (Core'un uyandırdığı tür).
- **Parçalar:** GLB seti `Art/Rev6/Ek4/Baskin/` ve `Prefabs/Rev6Ek4/Baskin/` (`Tools/ek4/baskin_glb.py`, sonra `Rev6Ek4MenuGlb.StartBaskin`);
  prefab'da `Visual/GLB_kok/<ad>`, `Visual` yaw 0, `GLB_kok` 180. Yön tek kuraldadır (`UnitYaw`, `IntentYaw`, `ObjectYaw`); parçanın kendi
  çocuğu döndürülmez. Durum rengi `RaidPieceState` ile özellik bloğuna yazılır (`RaidPieceLibrary.pieceState`, token `pieceState`):
  makinenin halkası sırada parlar, oynamış piyonun ön yüzü grileşir. Taşınan yük `RaidPieceLibrary.carriedLoad`. Piyonda plaka ve hasar
  parçası yoktur, can ve plaka etikettedir. `e5b_makine_capa_robotu_m3` ve `_m4` malzemeleri dört makinede ortaktır.
- **Parçadaki yazı** modele basılmaz: prefab'da TMP 3B + `DeskLocText`, değerler `pieceText`, malzeme `e5_yazi_*`. Kalınlığı ekran ölçeğiyle
  azalır (`RaidPieceTextWeight`, shader değeri `_PieceTextThin`, `pieceText.thin`).
- **Tıklama kutusu** (kökteki tek BoxCollider) GLB'nin ana gövdesini sarar; arkadaki kare çaprazda en çok %45, yanda en çok %30 örtülür,
  görünen gövdenin en az %75'i kendi karesini seçer. Testler: `Pieces_VisibleBodyPicksItsOwnSquare`,
  `TallPieces_LeaveTheSquareBehindThemClickable`, `TallPieces_AwayFromTheEdge_LeaveTheSquareBehindClickable`.
- **Etiketler:** hangi etiketin ne zaman göründüğü saf `RaidLabelFocus`'tadır: HUD (`OrdersHeldChanged`) ve seçim →
  `RaidDataSource.LabelFocus` → `RaidBoard3D.SetLabelFocus` → `ApplyLabelFocus`. Türler `RaidScreenLabel.ShowPawn`, `ShowMachine`, `ShowOrder`
  (32 × 32 sıra kutusu), `ShowBuilding`, `ShowDamage`, `ShowGuideTab`; dokular 2× (`Tools/ek5/etiket_doku.py`), değerler `labels.ek5`.
  Etiket çapasında durur, kalabalıkta kaydırılmaz; parçayla yürür (`FollowUnits`). Sunumdur, komut ve kayıt üretmez.
- **Niyet ve kural okları:** `RaidIntentLayer` ekran katmanında (sıra 9, son işlemden geçmez, `intents.ek5`): saldırı, kalkan, kopya; kalkanın
  ve onarımın hedefini ok gösterir, karede çerçeve yoktur. Kuralın okları da oradadır (`RuleArrow`: düz, yay, dönüş, kenar; gruplar olay,
  önizleme, niyetin itmesi ayrı temizlenir).
- **Şart işaretleri:** döküm `RaidRuleMarkLayout` (Core'un `Baskin.Hazards`'ından, komşu kareler birleşir; türetilen `container`, `shove`,
  `anchor`), havuz `RaidRuleMarkLayer`, doku `RaidRuleMarkTexture` (çalışma anında üretilir, ilk kurulumda `WarmRuleMarks` ısıtır), ayarlar
  `RaidBoard3D.ruleMarks`. `RaidRuleMarks.Ready` false ise ya da `RaidRuleStyles.RequiredMarkTextureKeys`'ten biri eksikse vektör çizim.
  Kural hasarı kutusunun, kural etiketinin ve DÜŞER'in yeri `RaidRulePlacement`'ta; tahmin ve evre aynı işlevi okur.
- **Kural stili:** `raid_tokens.json › rules.*`'ı `RaidRuleStyles` (Bridge) okur ve `RaidRuleStyle`'ı (Game, tema erişimi yok) doldurur:
  ailenin renkleri (`rules.family`), hâllerin ölçüleri (`rules.state`), ortak düğümler `marks.texture`, `arrow`, `arc`, `turn`, `edgeArrow`,
  `damage`, `label`. Ortak düğümlerin kodda yedek değeri yoktur: gerekli yaprağı eksik düğüm null kalır, çizim eski yoluna düşer.
  Kural hasarının rengi ailededir (yazı `text`, parıltı `sh`, zemin `chipBg`, çerçeve `chipStroke`; kodda `DamageText`, `Glow`), kutusunun
  ölçüleri `rules.damage`'da. Türün kuralını `RuleKeyForKind`, hâlini `StateForKind` söyler. `StateForKind` nesnesi anlattığı için işareti olmayan
  kural türünde de (`container`, `nozzle`) null döner, yani null "kural değil" demek değildir. Etiket `StateForKind`'ı, düzlem
  `RaidRuleMarkLayout`'un kendi tablosunu okur.
- **Zemin örtüleri:** `RaidFloorOverlays` (`RaidPieceLibrary.floorOverlays`; türler `crane_rail`, `frost`, `brink`) ve
  `RaidFloorOverlayLayer`.
- **Kural nesneleri:** oluk, havuz, yürüyen yol, bulut ve memeler, asansör durakları, konteyner `RaidRuleModels`'ten; boyu değişenlerin ağı
  `RaidRuleMesh`, tek nesne `RaidRuleObject` (`ruleObjects`). Asansör arkasını örtünce saydamlaşır (`LiftHides` → `SetSeeThrough`). Künyesi
  olan nesne `RaidBoard3D.Tagged`. Varil, kereste, robot kol gibi dolu nesneler `RaidPieceLibrary`'den.
- **Oluktaki birim (Ek5-S199):** birimler olukta da yüzeyde durur. Orada duran bakım robotu kızgın görünüşe geçer
  (`RaidBoard3D.LookOf(BState, Unit)` → `Look.Burning` → `RaidPieceLibrary.maintenanceHot`, `Rev3Raid/MaintRobotHot.prefab`); parça o an
  yeniden kurulur ve `RaidPiece.Sink` yalnız gövdeyi (`sinking`) `ruleObjects.troughSinkU` kadar indirir, taban ve halka yerinde kalır.
  Makine yürüyüşü `Sync`'i beklemez: robot ilk adımda olağan modeline döner, oluğa varınca kızar (`Relook`). Önizlemenin hayaleti gideceği
  karenin görünüşündedir (`Ghost(source, look)`).
- **Kapı:** `RaidDoorState` kaçışta lambaları ve levhayı yeşile, yazıyı ÇIKIŞ'a çevirir (özellik bloğu; `pieceState.door`,
  `pieceText.doorPlate`). VERITY kitinde kapı değişir (`exitDoor`). Savunmada kapı modeli yoktur.
- **Ağ önbelleği:** kanal ve kural nesnesi ağları `RaidMeshCache`'te (`DontSave`); editörde domain reload'dan önce yok edilir, açık tahta için
  yeniden kurulur. Önbellekteki ağı dışarıdan silmek tahtayı bozar.
- **Sonuç:** baskın bitince `RaidOutcomeDim` tahtayı karartır, geçidin üstü açık kalır (`hud.ek5.outcomeDim`); etiketler ve oklar gizlenir.
- **K9 notu:** K9 pozunun yerel yansıma sondası, `RenderSettings`'in yansıması değişmeden önce kapanır.
- **Editör kancaları:** `OpenFacilityForValidation`, `SetCardTiles`, `SetCardYaws`, `SetCardFloor` ve `SetCardModels` yalnız kart yükleyicisi ve
  testler içindir; oyun çağırmaz.

## UI yaklaşımı ve tema

- **uGUI + TextMeshPro**; oda 3B, yazılar dünya ya da Overlay canvas'larda. Prefab ve sahne asıl kaynaktır.
- **Temalar** (ScriptableObject, `Desk/Resources`): `SiginakTheme` (oda), `SadeTheme` (harita, kâğıt), `RaidTheme`
  (baskın), `DeskTheme` (fontlar, ortak kâğıt renkleri). Token kaynakları `Desk/Data/*/tokens_*.json`,
  `Desk/Data/Sade/raid_tokens.json` ve `Docs/UI_C/spec/tokens.json`; içe aktarıcılar Corrigible menüsünde. Bileşenler renkleri anahtarla alır (`ThemeTint`).
- **Kâğıt bileşenleri:** `Desk/Prefabs/Components` (PaperPanel, DeskButton, KeyChip, RadioCheck) hiçbir sahneden erişilmediği için Aşama 10'da (T1b) silindi; yedek `UI_Siginak_Rev3/A10_silinenler.zip`. Özel Graphic'ler: `UILineGraphic`, `UIPolygonGraphic`, `SteelGraphic` ailesi ve
  `RaidOutcomeShade` (baskın),
  `RegionMeshGraphic` (harita bölgeleri: sahnede serileştirilmiş çokgenler ve tıklama testi). Çokgenler tasarım
  dikdörtgeninden (1920 × 1080) taşar; `SadeMapCanvas`'taki `RectMask2D` haritayı kâğıdın kenarında keser (testli).
- **Üretilmiş haritanın sunumu (anahtar 1):** `SiginakMap.Refresh` her yenilemede `LiberationMapLayer.SetMap(sim.Map)` çağırır;
  aynı harita için iş yapmaz, yeni harekâtta bir kez kurar, null ise sahnedeki dünya haritasına döner (çokgenler, etiketler,
  `teamAnchors`, S-07, lejant yeri sahneden geri gelir; sahne asset'i hiç değişmez).
  - `GeneratedMapGeometry` (düz sınıf, `Runtime/Sade/Map`): Core haritasının kopyası. Köşe kimliğinden tohumlanan köşe sapması,
    kenar başına 7 ara nokta ve iki uç kimliğinden tohumlanan üç harmonikli dalga; kıyı kenarı ve köşesi iç sınırdan hırçın
    (`space.mapGen.coastAmplitude/coastJitter` ↔ `edgeAmplitude/vertexJitter`). Kenar kanonik yönde bir kez hesaplanır, komşular
    aynı çizgiyi görür; taşıyan hücre merkezlerinden bakınca geri dönen kenarın dalgası yarıya iner (yıldız biçim koruması,
    yelpaze üçgenleme bozulmaz). Hücre çokgenleri, bölge/kıyı halkaları, sınır zincirleri, kablo eğrileri, içe kaydırılmış kontur,
    su çizgisi, kalem geçişi, `CellAt/RegionAt` (64 px kova, dizi üstünde çift-tek testi).
  - `GeneratedMapLayout` (düz sınıf, `Runtime/Siginak`): otomatik yerleşim; metni dışarıdan ölçer (`Measure`, TMP
    `GetPreferredValues`), iki dilin büyüğüyle ve iki dilde aynı konumla. Birinci tur adın ve altındakilerin kendi bölgesinde
    kalmasını ister (10 px ızgara, toplam alan tablosu), olmazsa ikinci tur yalnız çakışmasızlık; o da bitmezse üçüncü tur ikinci
    turun kuralını adın hücre merkezinden daha uzağa kayabildiği geniş seçeneklerle dener (`LabelOptions(wide: true)`; tek
    sözcüklü YZ adı iki satıra bölünemez). İlk iki turda biten yerleşim üçüncü turdan etkilenmez. Sabit kutular: S-07, lejant,
    kablo raptiyeleri, örtücüler (`space.mapGen.occluderTypewriter/occluderPencil`: K2'de daktilo ve kalemin altı). Cephe bloğu
    başka bölgenin karasına ve kendi konturunun üstüne düşmemeye, figür tabanı (`FigureBase`, `figureOwnShare`) kendi karasında
    ve kablo raptiyesinden uzak durmaya puanlanır. `Exclusive` hangi iki kutunun aynı anda görünebildiğini söyler. Karargâh
    önce yerleşir ve birinci turda kademelidir (`HqFull` figür + bütün blok + raptiye kendi karasında, `HqFigure` figür +
    raptiye, `HqFigureOnly` yalnız figür, `HqLoose` genel kural; `Placement.HqStrict`). Raptiyenin yanı `Placement.PinRight` (`LiberationRegionMarks` aynı
    yana çizer); "karada" ölçüsü başın konturun içinde kalması (`PinInside`, `PinClearance` 19 px; kontur sınırın 5 px
    içinde); sıkı kademelerde figür tabanı `HqFigurePad` 6 px büyütülerek ölçülür;
    karargâhın adı kendi bölgesinde sayılmak için kutusu `HqLabelPad` 3 px büyütülünce de karargâhta kalmalı. Karargâhın komşusu gevşemeden önce karargâh `HqFull`'dan iner; lejant yeri bitmezse aynı yerde `HqLoose` ile bir
    kez daha. S-07 adayları (`ShelterSpots`) konturdan pay (`ShelterContourPad`), aday okları (`FrontierArrows`,
    `GeneratedMapGeometry.MiddleEdge` ile `SetFrontier`'la aynı) ve kablo ipi kuralına göre işaretlenir; `ChooseShelter`
    önce S-07'siz yerleşimin boş bıraktığı uyan adayı, yoksa karargâhı her adayla yeniden yerleştirip en iyisini seçer.
  - `GeneratedMapRenderer` (MonoBehaviour, "Liberation marks" üstünde): katmanları açar/kapar (`worldLayers` = map_base/map_lines,
    `generatedLayers` = GenPaper, GenHalo, GenLines, lejantın "kablo hattı" satırı), çizer (hale, su çizgileri, sınır, kıyı, kalem,
    kablo ipi, raptiye katmanları) ve yerleşimi `LiberationRegionMarks.SetGenerated`'e verir; adaylara oklar (`SetFrontier`).
    `BuildGeometry` ve `Names` (her dil, `Loc.Languages`) testlerle ortak.
  - `LiberationMapLayer`: ekip noktası yerleşimden (`team_anchors.json` yalnız anahtar 0), S-07 yerleşimin seçtiği yere
    taşınır (`GeneratedMapLayout.ShelterPoint`: karargâhın iç hücreleri ve küçük kaymalarından, karargâhın adı, ilk cephe
    bloğu ve figürüyle birlikte en iyi sığanı; `ChooseShelter`), lejant
    seçilen köşeye (sağ yarıda sağ kenarından tutulur). `SiginakMap.SlipOnRight`: anahtar 1'de etiket sol yarıdaysa fiş sağda,
    anahtar 0'da eski "na"/"sa" kuralı.
  - Adlar sunumun her yerinde `Simulation.RegionName/RegionSourceName/Links`'ten (telsiz ve CRT kısa adı harita başına tekil:
    çakışan kısaltma tam yazılır). Harekâtsız örnekler (editör araçları, tek açılan Baskin) `Bridge/SampleMap` (tohum 79,
    Core önbelleğine girmez). Renkler `colors.map.*`, `colors.mapLiberation.*`; ölçüler `space.mapGen.*` (`tokens_siginak.json`).
- **Biçim:** `DeskFormat` (sayı, yüzde, vardiya kodu), `DeskText` (tr-TR büyük harf), `TrNumber` (Türkçe ekler),
  `DeskMath`.
- **Sprite'lar ve fontlar:** `Desk/Art` (Sprite Atlas V2, `DeskSpriteImporter` ayarları `sprites.json`'dan), fontlar
  `Desk/Resources/Fonts & Materials` (statik SDF + dinamik kardeş + DejaVu sembol yedeği). `DeskFont` 14 değerdir; IBM Plex Mono'nun
  400, 500, 600 ve 700'ü kurulu (baskın HUD'u, tahta etiketleri 600, parça yazıları, K4).

## Lokalizasyon (Türkçe kaynak, İngilizce çeviri)

Unity Localization paketi kullanılmadı: metinlerin bir kısmı motordan bağımsız Core'da üretiliyor ve Core
`UnityEngine`'e bağlanamaz. Bunun yerine gettext tarzı hafif bir sistem var:

- **`Core/Loc.cs`:** kaynak dil Türkçe; koddaki Türkçe metin anahtardır. `Loc.T(src)` çevirir, `Loc.F(src, args)`
  çevirip dilin sayı biçimiyle biçimler, `Loc.N(src)` yalnızca işaretler (statik tablolarda; gösterimde `Loc.T`).
  Tabloda olmayan metin kaynak hâliyle gösterilir ve `Loc.Missing` tetiklenir.
- **Tablo:** `Resources/Localization/strings.txt`, sekmeyle ayrılmış `tr<TAB>en`; `\n`, `\t`, `\\` kaçış dizileri; `#`
  satırları yorum (kaynağın geldiği dosya).
- **Sahne/prefab:** sabit yazılarda `DeskLocText` bileşeni kaynağı saklar ve Play'de çevirir.
- **Dile göre yüzey (`LocVariant`, `Desk/Scripts/Runtime/Localization`; Ek 4 · E1, K16):** İngilizce metin Türkçesinden uzunsa punto
  küçülmez, yazının durduğu yüzey genişler. Her girdi bir düğümün yerel ölçeğini (TR ↔ EN), bir renderer'ın malzemesini (3 dilimli EN
  dokusu: perçin ve kenar gerilmez) ya da yalnız bir dilde görünen nesneyi (CAUTION kutusu, başlık damlaları) değiştirir. Değerler
  sahnede ve prefab'ta durur, belgesi `menu.rev6.en` tokenıdır. Awake'te ve `DeskLoc.Changed`'de uygulanır; editörde çalışmaz (kayıtlı
  hâl Türkçe). Menüde 10 girdi (sahnede 4, dolap prefab'ında 6). Yazıyı yine `DeskLocText` çevirir.
- **Bağlamlı çeviri (Aşama 10):** `DeskLoc.Instance.Ctx("bağlam", "KAYNAK")` aynı Türkçe kaynağa yere göre ayrı EN verir (KABUL damgada ADMIT, tezgâh şablonunda ADMISSION). Tablo anahtarı `kaynak@@bağlam`;
  satır yoksa düz `Loc.T` gibi davranır, Türkçede kaynağın kendisidir. İki argüman da dizgi sabiti olmalı (`LocalizationTool` toplar). Desk katmanındadır, Core kullanmaz.
- **Zaten çevrilmiş değerler:** `RegionDef.Name` ve `EndingDef.Title/Text` çevrilmiş döner; ikinci `Loc.T` EN'de `Loc.Missing` tetikler. Türkçe sayıya uyumlu ayrılma eki `TrNumber.WithAblative`; tahtadaki kare adının eki `RaidCellText`.
- **Kısa HUD metinleri (Ek 5 · E):** baskın HUD'unun metinleri tek satırlık kısa biçimdedir; hangi metnin neden böyle yazıldığı
  `Docs/UI_Rev6/uygulama_ek5/raporlar/E/metin_karari.md`'de.
- **Dil seçimi:** `Game/Localization/Localization.cs`: sahne yüklenmeden önce PlayerPrefs `corrigible.language`'dan,
  yoksa sistem diline göre. Masa ve menü (`DeskLoc`) ayarlar dolabının kademe anahtarından dili sahneyi yeniden yüklemeden
  değiştirir; `DeskLoc` statik olduğu için menüde seçilen dil DeskGame'e taşınır.
- **Araç:** `Editor/LocalizationTool.cs` (menü **Corrigible > Lokalizasyon**): kaynakları koddan (`Loc.T/F/N("...")`) ve
  prefab/sahnelerdeki `DeskLocText`'lerden ve odadaki `DeskTarget`'ların üzerine gelme başlığı ve satırından toplar, tabloyu günceller (yeni satırlar boş çeviriyle; kullanılmayanlar önce
  dosya sonunda yorum olarak durur, sonraki güncellemede düşer),
  doğrular (eksik çeviri, `{n}` yer tutucu ve `<b>` gibi etiket uyumu).
- **Testler** (`LocalizationTests`): tablo tam mı; rastgele oynanan harekâtlar ve baskınlar İngilizce oynanınca hiç
  eksik çeviri ya da Türkçe metin çıkmıyor mu; dil oyunun sonucunu değiştiriyor mu.

## Ses (`Game/Audio`)

- **`AudioDirector`** (DeskGame'de `Audio` nesnesi): simülasyonu yalnızca okur; rastgelelik `UnityEngine.Random`.
  Müzik katmanları: drone her zaman, warm işgal oranıyla, grit dünyanın uğultusu; hepsi alçak geçiren filtreyle
  "duvarın ardından". Bölge özgürleşince alarm, harekât bitince kapanış; baskında müzik kısılır, telsiz hışırtısı
  (`LoopCue.RadioHiss`) ve binanın sesi girer.
- **Baskın yeri** (`Docs/BASKIN-MEKANLARI.md` Katman 7–8): `RaidDataSource.OpenState` → `Sfx.RaidSite(bölge, ayrıntılar)` →
  `AudioDirector.SetRaidSite`. Bölgenin ortam yatağı `SoundBank.sites` (`RaidSite`: bölge, yatak, `bedVolume`, ayrıntılar,
  `detailVolume`, `detailGap`) iki kaynakta (Bed A/B) çalar: yeni yatak sessiz olanda döngünün rastgele bir yerinden başlar,
  öbürü söner; aynı yatak çalıyorsa baştan başlamaz. Yatağı olan bölgede genel bina uğultusu (`LoopCue.RaidAmbience`) susar,
  yatağı yoksa yedek olarak çalar. Seyrek ayrıntılar (Bed Detail) son 0,4 sn'de bir saha sesi ya da gözcü bildirimi
  başladıysa atlanır. Baskın kapanınca yer unutulur. Yeni `LoopCue` eklenmez (her değeri hep
  çalan bir kaynak olur).
- **Telsiz:** saha görülmez, telsizden duyulur. Baskın sahnesi açıkken saha sesleri (`Cue.RaidStep` … `RaidSpawn`) ve bina
  uğultusu ses kaynağındaki yüksek ve alçak geçiren filtreyle telsiz bandından çalar (`SoundBank.fieldThroughRadio`,
  `radioLowCut` 450 Hz, `radioHighCut` 3000 Hz); arayüz sesleri düz kalır. `RadioTune` 53 (hat açılırken, `SiginakCrt`),
  `RadioSend` 54 (EMRİ İLET, `RaidDataSource.Machines`), `RadioReport` 55 (gözcü her makine hamlesini ve uyanmayı
  bildirirken, hat kapanırken).
- **Tek seferlik sesler:** `Sfx.Play(Cue.X, volume, pan, pitch)` (kapı: `DoorKnock` 50, `DoorOpen` 51, `DoorShot` 52;
  yer tutucular `Audio/Placeholder/CueDoor*.wav` ve `CueRadio*.wav`, `LoopRadioHiss.wav` kodla sentezlendi); klipler `Settings/SoundBank.asset` → `cues`
  (`Cue` enum'ı asset'te sayı olarak saklandığı için her üyenin sayısı sabittir). Baskın tahtası efektleri ekran
  konumuna göre sağ-sol çalar. Bölge olaylarının sesleri `Cue.EvCo2Burst` 67 … `EvOilSlide` 88 (`RaidBoard3D.EventFx`);
  `FromField` 31–49 ve 67–88'i telsiz bandından geçirir. Klipler yer tutucudur (`Audio/Placeholder`; yataklar ve olay sesleri
  `Tools/Audio/raid_site_audio.py` ile sentezlendi).
- **Ayarlar** (ayarlar dolabı, `AudioPrefs`, PlayerPrefs `corrigible.audio.*`): genel, müzik, ortam, efekt, sessiz mod, dil.
- **Menü sahnesi:** aynı `AudioDirector` `game` boşken yalnız drone ve dünyanın uğultusunu çalar; dolabın, saatin ve son
  şalterin sesleri `Cue` 89–96 (yer tutucular `Tools/Audio/cabinet_audio.py` ile sentezlendi).
  AudioMixer yok; karışım `AudioDirector`'da ses düzeyi ve `AudioLowPassFilter`'la.
- **Revizyon 3 ipuçları:** `Cue` 56–66 ve 97–128'in (109 hariç) 42 yer tutucusu `Tools/Audio/rev3_placeholder_audio.py` ile sentezlendi (A10-D5), `Audio/Placeholder`'da durur ve `SoundBank`'a bağlıdır.
  Vardiya kolu (109) `SwitchClack` kliplerini kullanır.

## Kalıcılık ve platform

- `persistentDataPath` (`SaveStore`): `liberation_savegame.json`, `liberation_desk.json`. PlayerPrefs: `corrigible.language`,
  `corrigible.audio.*`, `corrigible.video.raidDoubleScale` (`VideoPrefs`).
- `Platform.Current` (`IPlatformServices`): varsayılan `LocalPlatform` başarımları konsola yazar. `Corrigible.Steam`
  derlenince `SteamPlatform` kendini `RuntimeInitializeOnLoadMethod` ile kaydeder. Steam Cloud için
  `persistentDataPath` Steamworks'te Auto-Cloud'a eklenir (kod gerekmez).

## Editör araçları

- `CorrigibleDebug` (`Editor/CorrigibleDebug.cs`): `Capture(path)` (önce ana kamera, sonra Overlay canvas'lar dik izdüşümlü ayrı bir
  arayüz kamerasıyla saydam dokuya; edit ve Play modda), `Status()` (harekât özeti). Ek 4 · E1'den beri kare ekranın aynısı
  (`ScreenCapture`'la en çok 1 düzey fark, birkaç yazı kenarı pikselinde 2–3): ana kameranın dokusu ekrandaki renk biçimini (`ScreenColorFormat`; menüde HDR
  B10G11R11) ve MSAA'yı (`ScreenMsaa`) taşır, sonra sRGB 8 bite iner; arayüz ekrandaki gibi ön çarpımlı ve doğrusal uzayda birleşir
  (`Over`). Kilit `Rev6Ek4BaseTests.Capture_CompositesAndRendersLikeTheScreen` (test asmdef'i bu yüzden `Corrigible.Editor`'a başvurur).
  Ek 4 · E2 8d: etkin `RenderTexture` `Blit`'ten önce saklanır (sonradan saklanınca sonda etkin dokuyu `Release` edip "Releasing render
  texture that is set to be RenderTexture.active!" uyarısı veriyordu; kare aynı).
- **Ek 4 araçları** (`Desk/Scripts/Editor/Rev6`; kullanım GELISTIRME "Ek 4 karelerini çekmek ve karşılaştırmak"): `Rev6Ek4Capture`
  (kare zinciri: kart → Rev3 setinin adımı `Rev6CardMap`'ten, Rev3 seti `Temp/ek4_rev3`'e yalıtılır), `Rev6Ek4Assets` (temel varlıklar:
  çerezler, ortam haritası, gökyüzü malzemeleri `Rev6Env_R{0,90,270}`, her renderer'a `Rev6SonFeature`), `Rev6EnvLighting` (sahnenin
  Lighting ayarı, ortam denetimi), `Rev6EnvK`, `Rev6Ek4MenuGlb`, `Rev6SceneRefs`, `Rev6Paths` (çıktı yolları; `Guard` Revizyon 3 kanıt
  köklerine yazmayı engeller); Ek 4 · E2: `Rev6Ek4RoomMaterials` ve `Rev6Ek4RoomMeshes` (odanın malzeme kopyaları ve mesh'leri; "DeskGame
  sahnesi › Ek 4 · E2"); Ek 4 · E3: `HeldSlipPaperBaker` (devir fişinin ekran kâğıdı, tokendan), `Rev6MeshKit.Reserve`, oda mesh'leri
  yöntemi ve yeni fikstür adımları ("DeskGame sahnesi › Ek 4 · E3"); `Rev6Paths.Evidence` (`Rev3CaptureSet.Start`'ın sert koruması).
  Ölçüm betikleri `Tools/ek4/` altında.
- **Baskın ve Ek 5 araçları** (aynı klasör; kullanım GELISTIRME "Ek 5 kareleri ve ölçümü"):
  - `Rev6Ek4RaidScenes`: baskın kartlarının sahneleri (R01–R10 ve Ek 5'in on beş yer kartı). Yalnız editörde; kendi fikstür
    simülasyonuyla `RaidDataSource.OpenFacilityForValidation` yolunu kullanır, `GameController`'ın simülasyonuna ve kayda yazmaz.
  - `Rev6Ek4Capture.StartEk5`: Ek 5 paketinin kartları (menü "Corrigible/Rev6/Kareleri çek (Ek 5)", çıktı `Rev6Paths.Ek5FramesDir`).
    `Rev6HudTextDump` kareyle birlikte `<kart>_yazi.json` yazar.
  - Kit sayfaları: `Rev6Ek5KitPages` (AK1, AK2, TK, EK; tokenlar `kitPages.ek5`) ve `Rev6Ek4KitDesignPage` (Baskin-ortamlari; değerleri
    `kitPages.ek4Frozen`, eksik anahtar hatadır). Dizindeki ad ile paketteki ad ayrıysa `Rev6CardMap`'te `IndexCard`.
  - `Rev6ColorGate`'in iki kipi: "Corrigible/Rev6/Renk kapısı" (`Docs/UI_Rev6/rapor/renk_kapisi.md`) ve "… (Rev9)"
    (`Docs/UI_Rev6/uygulama_ek5/raporlar/G/renk_kapisi_rev9.md`).
  - `Rev6Ek4MenuGlb.StartBaskin("<grup>")`: baskının GLB setini kurar (tek grup verilebilir). Malzemenin ışığa göre ayarı
    `Tools/ek4/baskin_glb.py`'nin tablolarındadır (`COLOR_FIT`, `SMOOTH_FIT`, `METAL_FIT`, `PALETTE_FIT`), `.mat`'a elle yazılmaz.
  - K4 kurucuları: `Rev6Ek5BoardPapers`, `Rev6Ek5BoardParts`, `Rev6Ek5PersonSlip`, `Rev6Ek5BoardProps`, `Rev6Ek5BoardSurface` (menü
    "Corrigible/Rev6/Ek 5/…").
  - `Rev6Paths`: Ek 5 kökleri `Ek5Root`, `Ek5Package`, `Ek5FramesDir`, `Ek5ReportsDir`; iki tasarım paketi de `Protected`'tadır, araçlar
    oraya yazamaz.
- Oda araçları (`Desk/Scripts/Editor/Siginak`): `Rev3CaptureSet` (Aşama 10 tam görüntü ve dil/punto seti: oturumlar `menu`, `k1`, `k4`, `k6`, `k8`,
  `hover`, `raid`; tohum 79, 1920×1080, TR ve EN → `Docs/UI_Siginak_Rev3/screens_unity_rev3/A10_*`, `Isolate(klasör)` ile yalıtılınca oraya; `EditorApplication.update` üstünde yürür, yeni MonoBehaviour yok;
  Ek 4 · E1: menü adımları kareden önce menünün durulmasını bekler (`MenuSettled`), M3 adımı M3-1'i tıktan önce çeker (8d tur 17), MS adımı
  ÇIKIŞ'ın etiketini üzerine gelerek açar; Ek 4 · E2: `K1e` (K1, K1-EN: 13. gün fikstürü, fiş yalnız sunumla daktiloda), `K1r` (K1-rehber;
  altı rehber anahtarı `TutorialPrefsScope` ile geri yüklenir), M3 adımının dördüncü karesi `M3d` (gerçek kısa dönüş; fikstür kaydı
  kareden sonra silinir), `K3b` (K23) kendi fikstürünü kurar), `SiginakCapture`
  (`Render(poz)`: Overlay'siz 3B görüntü, `SiginakPose` adıyla; Ek 4 · E2'den beri ekranın HDR ve MSAA yolunda), `SiginakFixtures` (V014, V031, K6, V019, injured, V015ca),
  `SiginakTextScan` (punto taraması: oda, CRT, eğitim notu, DeskUI, Baskin sahnesi, devir fişi, defter ve kabul kâğıtları
  ("KAPI VE KABUL", K8R okuma pozunda); rapor `Docs/UI_Siginak_Rev3/punto_taramasi.txt`; canlı tarama `ScanLiveAll(cam, tag)` durum başına satır yazar, `ResetLiveAll`/`WriteLiveAll` →
  `Docs/UI_Siginak_Rev3/A10_dil_olcumleri.json`), `AdmissionFixtures` (kabul sunum
  fikstürleri `present`…`inspect_en`, düz kâğıt çizimi), `HandoverSlipFixtures`, `SiginakFontPreview`, `SiginakTextureBaker`,
  token içe aktarıcı.
- **Rev6 kalıcı üreticiler** (`Desk/Scripts/Editor/Rev6`; sahne kurmazlar, idempotent): `Rev6MenuModels` ve `Rev6MenuWallBaker`
  (menü, Aşama 2); `Rev6RoomModels` ("Corrigible/Rev6/Oda modellerini üret", Aşama 3: belge çekmecesi `DocDrawer6` ve iki yuvalı damga
  rafı `StampRack2`; mesh'ler `Art/Rev6/SceneMeshes/Room`, malzemeler `m6r_*`, prefab'lar `Prefabs/Rev6/oda`; hareketli parçalar sahnedeki
  var olan nesnelere tek seferlik script'le takıldı, bağlar korunur); `HeldSlipPaperBaker` ("Corrigible/Rev6/Elde devir fişi kâğıdını
  üret": `Art/Rev6/Textures/held_slip_paper.png`, 604 × 764, deterministik); `HeldSlipScan` (elde fişin punto taraması). Dolabın kapaklı
  mantar düğmesi `Prefabs/Rev6/cabinet/CabMenuButton.prefab` (mesh'ler `Art/Rev6/SceneMeshes/Cabinet/CabMenuButton*_SM`, malzeme
  `m6_coverClear`) Aşama 3'ün tek seferlik script'iyle kuruldu. `Rev3BoardTextureBaker.BakeSprites(params string[] only)` adla süzer
  (argümansız hepsi). Aşama 3'ün tek seferlik sahne script'leri (`Rev6A3*Once`) koşulup silindi.
- Varlık hattı (`Desk/Scripts/Editor/Import`): sprite içe aktarıcı ve kaydı, atlas, font asset'leri (tek font için
  `DeskFontSetup.BuildOne`), tema içe aktarıcıları (sığınak token'ının kaldırılmış düğümleri `_was_1_3`'ten korunur).
- **Revizyon 3 model hattı** (`Desk/Scripts/Editor/Rev3`; Docs/UI_Siginak_Rev3/PROMPT §4). Kalıcı bir asset hattıdır,
  sahne kurmaz.
  - **Kaynak:** `Rev3Manifest` paketteki manifesti okur (`Docs/UI_Siginak_Rev3/modeller`, 198 model). Projede 102'si durur
    (`LoadActive`); baskının eski üç ailesinden 96'sı Ek 4 · E6'da silindi (`Retired`), içe aktarıcı onları kurmaz.
  - **İçe aktarma:** `Rev3ModelImporter` (Corrigible › Revizyon 3 › Modelleri içe aktar) OBJ'yi `Art/Rev3/Models/<aile>`'ye
    kopyalar; ayarı `Rev3ModelPostprocessor` kilitler (ölçek 1, dönüşüm yok, normaller dosyadan).
  - **Prefab:** `Prefabs/Rev3/<aile>/<Model>.prefab` kurulur. Kökte `Rev3Model`; altında `Body` ve manifestteki parçalar
    (`parent`, `pivotLocal`; hareketlide `PartDriver`, dinlenme pozunda).
  - **Yazı yuvası:** `TXT_*` → 3B TMP + `Rev3TextSlot`. Punto `capMm` ve fontun büyük harf oranından; şablon rolü Big
    Shoulders. Yüz yuvası TMP'siz bir dikdörtgendir.
  - **Çapa ve ışık:** çapalar boş nesne; ışık noktaları kapalı `Light`.
  - **Malzeme:** `Rev3MaterialSetup` her anahtar için URP Lit kurar (manifest + token 1.3, aynı değerli anahtarlar paylaşır)
    → `Art/Rev3/Materials/Rev3MaterialLibrary.asset`.
  - **Görüntü:** `Rev3ModelSheet` model sayfası ve aile görüntüsü çizer (boş, kaydedilmeyen sahnede).
  - **Rapor:** `Docs/UI_Siginak_Rev3/model_import_report.txt`.
  - Çalışma anı tarafı (`Desk/Scripts/Runtime/Rev3`): `PartDriver` pozu uygular (`Set`, `AnimateTo`, `SetSwap`,
    `SetVisible`); mantık görünümdedir.
  - **Odada (Aşama 2):** modeller sahnede prefab örneği olarak durur; sunum bileşenleri model parçalarına bağlanır
    (`CounterWheel.drum`, `StationKey.cap/jewel`, `ShiftSwitch.coverHinge/lever/lockBand`, `Teleprinter.frontCode…frontPrev`,
    `DoorProp.leaf/wheel/peepCover`, `RadioLogBook.page`…). Parçayı bileşen sürer (`localRotation`, `sharedMaterial`);
    aynı parçada `PartDriver.AnimateTo` ya da `Rev3Model.ResetPose` çağrılmaz. Sahneye özel dokulu malzemeler (metre
    cinsinden UV'li kadran, gösterge) `Art/Rev3/SceneMaterials/`'da; kitaplık yeniden kurulunca etkilenmez.
- **Poz ışığı** (`Runtime/Rev3/PoseLighting`, `PoseLightRecipe` → `Desk/Data/Rev3/PoseLightRecipe.asset`): rig'in
  `PoseChanged`'inde tarifteki ışıkların taban şiddeti geçiş boyunca karışır; gölge geçişin başında açılır, sonunda kapanır,
  sönecek ışık sonunda kapanır. Ampul ve dolgusu `BulbFlicker.BaseIntensity` / `SetFillBase` üzerinden (kırpışma ve vardiya
  karartması üstüne çarpar). Ortam: sahnenin üç renkli ortamı × poz çarpanı × `ShiftSequence.AmbientScale`, yalnız DeskGame
  etkin sahneyken. Bir pozda en çok 4 gölgeli ışık (`Rev3RoomTests`; K8A/K8R (ve emekli K8G) tam 3: ampul spotu, masa lambası, `counterSpot`;
  `counterSpot` K8 ailesi dışında tarifte açıkça kapalı). Rev6 Aşama 3: K8 (kapı) ve K8D tam 4: üçüne belge çekmecesinin tavan spotu
  `drawerSpot` eklendi (R10; `lights.drawerSpot`: 52°/20,8°, #FFE2B8, URP 9, gölgeli; öbür pozlarda sönük; kapı kanadı açıkken de ≤ 4,
  `Rev3AdmissionSceneTests`). Tarifte K8D (`DocRead`) girişi kapının `drawerSpot`'lu kopyasıdır, tek bilinçli farkı `envFill` 0,4 açık
  olmasıdır (elde tutulan tutanak kapı pervazının gölgesinde simsiyah kalıyordu). Tarifte olmayan ışıklara (kapı, koridor, dolap,
  şalterin amber ışığı, umut ışığı) sahipleri dokunur. İki pozda aynı kalan şiddet yazılmaz. `cameraFill` (tarifte
  `envFill`) kamerayı izleyen gölgesiz geniş spottur: three.js referansının ortam haritasının karşılığı; odanın içinde durur,
  baskında oda gizlenince söner.
- **Gölge kuralları (Aşama 10, `Rev3RoomTests`):** DeskGame ve Giris'te gölgeli her `Light` Spot'tur, kapalı olanlar dahil (Point gölge 6 atlas dilimi yer; koridor lambası bu yüzden Spot 110°,
  `CeilingBulb/BulbLight` gölgesiz). Üç ana ışık (`bulbSpot`, `deskLamp`, `boardLamp`; `PoseLighting` bağlamaları) Custom kademede `shadowResolution` 2048 ister (sahne override'ı): URP bu kademede
  `m_CustomResolution`'ı değil `Light.shadowResolution`'ı okur, −1 atlası küçültür. `counterSpot` Yüksek kademede (1024). Ölçülen atlas: K1 3 × 2048, K4 2048, K8A 2048 + 1024,
  K8 kapı açık 2048, 2048, 1024, 1024. Yönlü ışık ve `m_MainLightShadowmapResolution` yalnız Baskin'i etkiler (DeskGame ve Giris'te Directional yok).
- Bina kiti araçları (`Desk/Scripts/Editor/Raid`): `RaidKitTextureBaker` (Corrigible › Baskın › Kit dokularını üret: 12
  kitin dokuları, malzemeleri ve `Kit_<bölge>.asset`'leri; motifler `RaidKitTextureBaker.Motifs*.cs`'te), `RaidKitGate`
  (okunabilirlik kapısı, iki kip: eski Rev6 kapısı yalnız `Kit_default` ve baker için; on iki bölge kitini GLB parçalarıyla Rev9 kapısı
  ölçer, `Rev9Surfaces`, eşikler ve istisnalar `kits.gate.rev9`; kabul testi `RaidRoomKitTests.Rev9Gate_EveryKitPasses`.
  `Rev9TablePath` `raporlar/C/rev9_malzeme.tsv`'yi okur: dosya taşınırsa iki okuyucu birlikte güncellenir),
  `RaidKitPreview` (Corrigible › Baskın › Kit önizleme sayfası: gerçek prefab ve giydirme koduyla 12 kit, gri tonlu kopya).
  Baskın parçalarının küçük resimleri `SiginakTextureBaker.PieceThumbs` (Corrigible › Sığınak › Baskın parçalarının küçük
  resimlerini üret).
