using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game;
using Corrigible.Game.Raid;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Ek 4 · E5 adım B1, Ek 5 · Ek5-A8a (raporlar/plan/E5_Ek5_plan.md §2 "Ek5-A8"): baskın kartlarının (R01–R10) senaryo yükleyicisi.
    /// Tasarım paketinin <c>kaynak/three/b7/states7.js</c> durumlarını (:9–25 <c>ROOM</c>, <c>ROOMS</c>; :63–118 kartlar; PROMPT §3.1, §3.9)
    /// oyunun gerçek sahnesinde kurar: atılacak bir fikstür simülasyonu yalnız public API ile kanadın tek odasını (saldırı odası; R10'da
    /// savunmanın odası) açar, oda <see cref="LiveRaidDataSource.OpenFacilityForValidation"/> ile açılır, odanın tahtası
    /// (<see cref="Baskin.BState"/>; public ve değişebilir) tasarımın yerleşimine göre yazılır ve sunum yeniden kurulur. Editör klasöründedir,
    /// yayın derlemesine girmez. Sınıf adı Ek 4'ten kalır (Ek5-V13).
    /// <list type="bullet">
    /// <item><b>Core'a dokunmaz:</b> fikstür simülasyonu oyuncunun simülasyonu değildir, kaydedilmez; tahtaya yazmak RNG tüketmez, yeni komut ve
    /// <c>Rec</c> yoktur. Canlı oyunun <c>GameController</c>'ı değişmez; <c>LiveRaidDataSource</c>'un <c>game.Sim</c>'den okuduğu satırlar
    /// (bölge adı, güven payı, kasa, ekipman, sonuç yeri) karşılaştırmada veri farkıdır (Ek4-V163).</item>
    /// <item><b>Tek oda (Ek 5 §0.3):</b> baskın doğrudan saldırı odasında başlar ve biter; giriş ve ara oda, GEÇİT, oda geçişi (Ek 4'ün R05
    /// kayması) ve döndürülmüş oda yoktur. Odanın tek kapısı kuzeyde D8/E8'dir (Core'un <see cref="FacilityRoom.West"/>'i, Ek5-V12): kaçıştan
    /// önce GİRİŞ, kasa açılınca ÇIKIŞ. Savunma da tek odadır (Ek5-S8 a): R10 <c>DefendSector</c>'dan sonra açılan tek odada kurulur.</item>
    /// <item><b>Yerleşim:</b> kare (u, v) = Core (x, y) (plan/kamera.md); veri bloğu → duvar (bitişik bloklar köprülü), hendek → kablo
    /// (yatay, sboard.js <c>channelOf</c>), nesneler Core türleriyle (cool, civ, vana, spawner, hedef kasa, role, kereste), palet w × d duvar
    /// (Ek4-V161). Saldırı odasının menfezi ve iç kepengi (Ek5-S71 b) tasarımda yoktur, tahtaya konmaz (kare = tasarım; oyunda veri farkı).
    /// Makine türü Rev6-S37'ye göre: robot ve kaldırıcı bakım robotu, dron dron, havan bölgenin imza makinesi (VERITY zdron, HEADWATER bomba;
    /// Ek4-S153). Yürüme niyeti yazılmaz (Ek5-S23); saldırı niyetinin yönü Core'un hedef kuralıyla tasarımın hedefine en yakın yön (Ek4-V160).</item>
    /// <item><b>Özel kartlar:</b> R06 kasa açık ve boş, yük Walter'da, kapı ÇIKIŞ, dört makine UYANDI; R07 kaçış, yük Walter'da; R08 tur 8,
    /// Walter (yük) ve Agnes kapı karesinde (S7 c'de oyunda oluşmayan an, Ek5-V42), Quinn B5'te hareketi kullanılmış; R09 kapıdaki ekip
    /// <see cref="ExitAtTheDoor"/> ile çıkar, baskın kazanılır (sonuç kartı); R10 HEADWATER savunmasının tek odası, GELDİ etiketleri ve halkaları.</item>
    /// <item><b>Denetim:</b> <see cref="Check"/> tahtayı tasarımın kare listeleriyle karşılaştırır (kare adlarıyla): <c>Hard</c> yükleyicinin
    /// yazamadığı (0 olmalı), <c>Data</c> Core'un verdiği ve yükleyicinin bilerek değiştirmediği farklar, sınıflarıyla (Rev6-S37, Ek4-S153,
    /// Ek5-V36, Ek5-V42 …; <see cref="Report.AddData"/>).</item>
    /// </list>
    /// Kullanım: kare zinciri (<c>Rev3CaptureSet</c> S01–S10), EditMode testi (<c>Rev6Ek4RaidScenesTests</c>) ve eval'den <see cref="CheckAll"/>.
    /// <para><b>Yer kartları (Ek 5 · Ek5-G8a, plan §2 "Ek5-G8"):</b> <c>kaynak/three/b8/astates8.js</c>'in ilk sekiz durumu (<see cref="PlaceIds"/>:
    /// A1, A2, A3, A4, A5, A7, A8, A9). Kit bölge kodudur (fikstür o bölgeye komutlarla varır, <see cref="PlaceFixture"/>). Kartın şart evresi
    /// (<see cref="Baskin.BState.Ev"/>) ve kare bayrakları durumdan yazılır, işaretleri Core verir (<see cref="Baskin.Hazards"/>). Nesne ve makine
    /// yönü durumun <c>r</c>'sinden (Unity Y = −r × 180/π; açık <c>r</c>'li makinede niyeti olsa da, C4 devri); duvar, duvar2 ve köprüler kartın
    /// giydirmesiyle (<see cref="RaidBoard3D.SetCardTiles"/>), zemin örtüleri <see cref="Spec.Floor"/> ile (<see cref="RaidBoard3D.SetCardFloor"/>).</para>
    /// </summary>
    public static class Rev6Ek4RaidScenes
    {
        /// <summary>
        /// Tasarım karesinin harfi (T, E, A) bu uzman mı. Kayıt 28 (21 Aralık 2026): roller kalktı; kadro tek türdür (<see cref="Baskin.FieldType"/>)
        /// ve kareler cep sırasıyla okunur: T 1. cep (Levye), E 2. cep (EMP kiti), A 3. cep (Kanca). Eski türlerde türün kısa harfi.
        /// </summary>
        public static bool Is(Baskin.Unit x, char letter) =>
            x != null && (x.Type == Baskin.FieldType ? x.Slot >= 0 && x.Slot == "TEA".IndexOf(letter) : Baskin.UnitTypes[x.Type].Short[0] == letter);

        /// <summary>Kare zincirinin tohumu (Rev3CaptureSet ile aynı).</summary>
        public const uint Seed = 79;
        /// <summary>R10'un bölgesi: HEADWATER (Core/GameData.cs <c>sa</c>).</summary>
        public const string DefenseRegion = "sa";
        public static readonly string[] CardIds = { "R01", "R02", "R03", "R04", "R05", "R06", "R07", "R08", "R09", "R10" };
        /// <summary>Ek5-G8a / G8b: yer kartları (astates8.js :60–248; A6 yok, E2'nin takma adı). İlk sekizi G8a'nın, A10–A12 ve E1–E3 G8b'nin.</summary>
        public static readonly string[] PlaceIds = { "A1", "A2", "A3", "A4", "A5", "A7", "A8", "A9", "A10", "A10B", "A11", "A12", "E1", "E2", "E3" };

        // Veri farkı sınıfları (CheckAll'un "veri farkı" sütunu; plan §0.3 "Kararlı farklar")
        /// <summary>Makine ikamesi: tasarımın robotu, kaldırıcısı ve havanı yerine oyunun makinesi (bakım robotu, bölgenin imza makinesi).</summary>
        public const string MachineSwap = "Rev6-S37";
        /// <summary>R10'un havanı: HEADWATER'ın imza makinesi (bomba; tesis tahtasının imzası alev).</summary>
        public const string HeadwaterMortar = "Ek4-S153";
        /// <summary>Fikstür farkları: kısa nöbette 8 ↔ 7 tur (A10, A10B; öbür saldırı odaları Ek5-S78'den beri tasarımın 8'i), R10 dalga 2/4 ↔ 3 dalga, A1 gelişi, röle 2 × 2 ↔ tek kare, vana CAN 3/3 ↔ 1.</summary>
        public const string FixtureDiff = "Ek5-V36";
        /// <summary>R08: kapı karesindeki uzman çıkmamış. 22 Aralık 2026'dan beri bu an oyunda da var: kapıya basan kapıda durur, kartın Çık
        /// satırıyla çıkar (S7 c'de basınca hemen çıkardı).</summary>
        public const string DoorMoment = "Ek5-V42";
        /// <summary>Saldırı niyetinin hedefi Core'un hedef kuralından.</summary>
        public const string IntentRule = "Ek4-V160";
        /// <summary>Bölge olayı fikstürde kapalı (tasarımın R kareleri bölge kuralını çizmez).</summary>
        public const string EventOff = "Ek4-V174";
        /// <summary>Kapı kareleri Core'un planından (D8/E8).</summary>
        public const string DoorPlan = "Ek5-V12";
        /// <summary>Ek5-G8a: tasarımın çizdiği şart işaretini ya da hasarını Core kartın turunda vermez (A9: sıradaki bulut 4. turda; Core sıradaki
        /// dolumu yalnız dolum turunda, tek turlarda gösterir. A1: vincin Walter'a −1'i; Core'da zırh plakası karşılar). Kural değişmez.</summary>
        public const string EventGap = "Ek5-V371";
        /// <summary>Ek5-G8a düzeltmesi: tasarımda seçili uzmanın yeteneği kurulu (satırı <c>on</c>; A3 EMP, A9 Sabotaj). Yükleyici kartın durumunu
        /// kurar, yetenek kurmaz: kurmak kartın etkileşimidir (R03'te çekim düzeneği <c>Arm</c>'ı çağırır). Denetim Core'da kurulabildiğini sınar.</summary>
        public const string ArmedGap = "Ek5-V373";
        /// <summary>Ek5-G8b düzeltmesi (Ek5-S161; önceki Ek5-V376'nın yerine): tasarımın rehber kartının (A1 "İlk kez · VİNÇ KARELERİ · ANLADIM")
        /// oyundaki karşılığı rehberin İLK KEZ notu "BÖLGE OLAYI" (<c>PlanningTutorialFlow.FirstNotes</c>, <c>firstHazard</c>; rehberli ilk
        /// vardiyada kural karesi görününce açılır); başlık ve metin veri. Tasarım notu sol altta çizer; oyunun kuralı İLK KEZ notunu sağ alta koyar
        /// ve inceleme kartını üstüne kaldırır (Ek5-V27, Ek5-V207, <c>SiginakTutorial.NoteOnRight</c>). Varsayılan: yükleyici açmaz (karar H4'ün).</summary>
        public const string GuideGap = "Ek5-S161";
        /// <summary>Ek5-G8b: inceleme kartının sınıfları. Kural karesinde kuralın kartı; karede birim ya da makine duruyorsa yalnız kural bu tur
        /// orada işliyorsa (Ek5-S154 d, Ek5-V386; Ek5-V374'ün ve Ek5-S160'ın yerine: tasarımın E2'si bant karesindeki ÇOĞALTICI'nın makine
        /// kartı); kural kartının satırı kalıbın dışında (Ek5-V375: lejant ya da Core'un metni); makine kartı (Ek5-S117, bu işin dışında);
        /// yürüme önizlemesinin kartı (Ek5-S156, H1b).</summary>
        public const string RuleCardTile = "Ek5-V386", RuleCardRow = "Ek5-V375", MachineCard = "Ek5-S117", WalkCard = "Ek5-S156";
        /// <summary>Ek5-H1b: bandı geçerek çıkışa varanın ikinci satırı Core'un bitiş kuralından (Ek5-S7 c): tasarımın "yük kapıda: baskın biter"i
        /// yalnız yükü taşıyan son uzmanda doğru; E3'te Agnes ve Walter tahtada, satır "yük kapıda: tahtada kalan 2" (Ek5-S168 varsayılanı).</summary>
        public const string ExitLine = "Ek5-S168";
        /// <summary>Ek5-G8b: kitte olmayan duvar bloğu (tasarımın <c>wall3</c>'ü; EDDY'de <c>Rev3Raid/Wall3_sea</c>, G2b devri) kartın modeliyle
        /// (<see cref="RaidBoard3D.SetCardModels"/>); oyunun kitinde yuvası yok.</summary>
        public const string Wall3Model = "Ek5-V377";
        /// <summary>EDDY'nin duvar3 modeli (G2b: kök → GLB_kok yaw 180 → EDDY/duvar3; kare ortasında, yaw 0).</summary>
        public const string Wall3SeaPath = "Assets/Corrigible/Desk/Prefabs/Rev3Raid/Wall3_sea.prefab";

        // ---------------------------------------------------------------- tasarım verisi (states7.js)

        /// <summary>
        /// Ekip üyesi: harf (T, E, A), kare, tasarımın canı, kullanılmış hareket ve yetenek, yük. <see cref="Played"/>: "oynadı" (Ek5-V16; tasarımın
        /// <c>done</c>'ı, halka sönük): Core'da hareket ve eylem bitti (<c>Moved</c> ve <c>Acted</c>); yükleyici ikisini yazar, denetim okur.
        /// </summary>
        public sealed class Mate
        {
            public char Letter; public int U, V, Hp, Max; public bool Moved, Acted, Load, Played;
            /// <summary>Ek5-G8a: makinenin kilidi (<c>Baskin.Unit.Locked</c>; A7'nin KİLİTLİ damgası, Ek5-E5b). Core'da kilitli uzmanın hareketi
            /// tur başında biter (<see cref="Moved"/> da yazılır).</summary>
            public bool Locked;
        }

        /// <summary>
        /// Makine: tasarımın türü (robot, drone, mortar, lift), kare, can, bayrak sırası, saldırı hedefi (−1 yok: yürüme ya da niyetsiz),
        /// etiket (UYANDI / GELDİ; null yok). <see cref="Played"/> "oynadı" ve <see cref="Active"/> "sırada" (Ek5-V16; tasarımın <c>st</c>'si):
        /// yalnız makine evresinde vardır, Core'da alanı yoktur. Yükleyici tahtaya yazmaz (kare adımı evreyi EMRİ İLET'le başlatır); denetim
        /// tahtanın niyet sırasıyla tutarlılığını sınar: sıradaki makine niyet sırasının ilkidir, oynamışlar ondan önce gelir ve niyetsizdir.
        /// <see cref="LookU"/>, <see cref="LookV"/>: saldırı hedefi olmayan makinenin baktığı kare (yürüyeceği ya da iptal edilen niyetinin karesi).
        /// </summary>
        public sealed class Machine
        {
            public string Design; public int U, V, Hp, Max, Order, ToU = -1, ToV = -1, LookU = -1, LookV = -1; public string Label; public bool Played, Active;
            /// <summary>Niyeti kartta iptal edilmiş (states7.js <c>cancel</c>): okunda çarpı, karesinde <c>targetX</c>. Yalnız sunum: Core'da EMP niyeti
            /// silmez (B5 devri). <see cref="Moment"/> çizer; kare saldırı hedefi, yoksa baktığı kare.</summary>
            public bool Cancelled;
            /// <summary>Ek5-G8a (C4 devri): durum dosyasının açık yönü (astates8.js <c>mc(…, { r })</c>, three radyanı); yoksa null. Varsa kök yaw
            /// −r × 180/π, niyeti olsa da (<see cref="Forced"/>; <see cref="RaidBoard3D.SetCardYaws"/>'in <c>forced</c>'ı).</summary>
            public float? R;
            /// <summary>Kartın yönü niyetine baskın: durum dosyasında açık <c>r</c> var.</summary>
            public bool Forced => R.HasValue;

            /// <summary>Tasarımın yönü (states7.js / astates8.js <c>face()</c>: açık <c>r</c>, yoksa ilk niyetin karesine, niyetsiz 135), Unity Y derecesi.</summary>
            public float Yaw => R.HasValue ? ThreeYaw(R.Value)
                : ToU >= 0 ? RaidBoard3D.FacingYaw(ToU - U, ToV - V) : LookU >= 0 ? RaidBoard3D.FacingYaw(LookU - U, LookV - V) : RaidBoard3D.DefaultMachineYaw;

            internal Machine Looks(int u, int v) { LookU = u; LookV = v; return this; }
            internal Machine Cancel() { Cancelled = true; return this; }
        }

        /// <summary>three'nin Y açısı (radyan) → Unity Y derecesi (PROMPT §7.0: −r × 180/π), (−180, 180] aralığında.</summary>
        public static float ThreeYaw(float r) => Mathf.DeltaAngle(0f, -r * Mathf.Rad2Deg);

        /// <summary>Nesne: tasarımın türü, kare ve yönü (Unity Y derecesi = −r × 180/π, PROMPT §7.0; <see cref="Present"/> tahtaya verir). Core türü
        /// <see cref="KindOf"/>.</summary>
        public sealed class Item { public string Design; public int U, V; public float Yaw; }

        public sealed class Spec
        {
            public string Card, Region = "weu";
            public bool Defense, Escape, CrateOpen;
            /// <summary>R09: baskın bitti, kazanıldı (sonuç kartı); kapıdaki ekip <see cref="ExitAtTheDoor"/> ile çıkar.</summary>
            public bool Won;
            /// <summary>Tasarımın turu (−1: tasarımın son turu, <see cref="Turns"/>). Oyunda tur sınırı yoktur (20 Aralık 2026); sayı yalnız tasarımındır.</summary>
            public int Turn = 1, Turns = 8;
            public int DesignTurn => Turn < 0 ? Turns : Turn;
            public readonly List<(int U, int V)> Walls = new List<(int U, int V)>(), Cables = new List<(int U, int V)>();
            /// <summary>Tasarımın tek kapısı (kuzey kenar D8/E8; kaçıştan önce GİRİŞ, kaçışta ÇIKIŞ); Core'un kapısıyla karşılaştırılır.</summary>
            public readonly List<(int U, int V)> Gate = new List<(int U, int V)>();
            /// <summary>Halkalar (R10: GELDİ makinelerinin kareleri) ve gelecek tur gelecek makinelerin tasarım kareleri (veri).</summary>
            public readonly List<(int U, int V)> Rings = new List<(int U, int V)>(), Incoming = new List<(int U, int V)>();
            public readonly List<Item> Items = new List<Item>();
            public readonly List<Mate> Team = new List<Mate>();
            public (int U, int V)? Dog;
            public readonly List<Machine> Machines = new List<Machine>();
            /// <summary>Kare anında sıradaki makinenin 1 hasar verdiği uzmanın karesi (states7.js <c>dmg</c>; R04); <see cref="Moment"/> oynatır.
            /// Uzmanın <see cref="Mate.Hp"/>'si darbeden sonraki canıdır.</summary>
            public (int U, int V)? Hit;
            /// <summary>Yetenek kuruluyken köşe parantezli kareler (states7.js <c>brackets</c> ve <c>bracketHot</c>; R03); sıcak olan imlecin karesi.
            /// Yalnız sunum: Core'da EMP düz hatta 2–5 kareye atılır, R03'ün F4'ü ile G6'sı Walter'ın hattında değildir. <see cref="Moment"/> çizer.</summary>
            public readonly List<(int U, int V)> Brackets = new List<(int U, int V)>();
            /// <summary>Tasarımın saha rölesinin canı (R10: 3/4); oyunda telsiz istasyonudur. −1 yok.</summary>
            public int RelayHp = -1, RelayMax = -1;
            /// <summary>Görev formundaki donanımın tasarım canı (R01–R09 "Ana vana · H1" 3/3, states7.js <c>MI.hw</c>); −1 yok. Oyunda
            /// <c>facilityValveHp</c> (Ek5-V36).</summary>
            public int DeviceHp = -1, DeviceMax = -1;

            // ---- Ek5-G8a: yer kartları (astates8.js)
            /// <summary>Kartın şart evresinin Core kimliği (<see cref="Baskin.EvState.Id"/>: istif, kereste, oluk, varil, kabin, bolme, koridor,
            /// bulut); null: R kartı (olay kapalı, Ek4-V174).</summary>
            public string Event;
            /// <summary>Yer kartı: şart evresi durumdan yazılır.</summary>
            public bool Place => Event != null;
            /// <summary>Evrenin iki yeri (istif: iniş yerleri, konteyner P'de başlar; kabin: A ve B durakları; bulut: A ve B memeleri) ve kipi.</summary>
            public (int U, int V)? P, Q;
            public int Mode;
            /// <summary>Bulutun A (P) ve B (Q) alanları.</summary>
            public readonly List<(int U, int V)> Area = new List<(int U, int V)>(), Area2 = new List<(int U, int V)>();
            /// <summary>Kare bayrakları: döküm oluğu, su, soğuk koridor, dolu bulut; buz (kırağının <c>FrostUntil</c>'i, kartın turu).</summary>
            public readonly List<(int U, int V)> Melt = new List<(int U, int V)>(), Flood = new List<(int U, int V)>(), Cold = new List<(int U, int V)>(),
                Cloud = new List<(int U, int V)>(), Frost = new List<(int U, int V)>();
            /// <summary>Fitiller (varil ve kereste: bütün yığınlar; Due 0 tutuşmadı, yoksa yanacağı / patlayacağı tur).</summary>
            public readonly List<(int U, int V, int Due)> Fuses = new List<(int U, int V, int Due)>();
            /// <summary>Tasarımın duvar2 kareleri (<see cref="Walls"/>'ta da; Core'da duvar, sunumda kitin ayrık bloğu).</summary>
            public readonly List<(int U, int V)> Wall2 = new List<(int U, int V)>();
            /// <summary>Tasarımın açık köprüleri (astates8.js <c>bx</c>, <c>bz</c>): bitişik iki duvar karesi.</summary>
            public readonly List<((int U, int V) A, (int U, int V) B)> Bridges = new List<((int U, int V) A, (int U, int V) B)>();
            /// <summary>Core'un vermesi beklenen şart işaretleri (tür, kare; tasarımın <c>hl.rule</c>'ü Core türleriyle).</summary>
            public readonly List<(string Kind, int U, int V)> Marks = new List<(string Kind, int U, int V)>();
            /// <summary>Core'un vermesi beklenen şart hatları (tür, kareden kareye, isabet; istifin itme oku).</summary>
            public readonly List<(string Kind, int U, int V, int U2, int V2, bool Hit)> Lines = new List<(string Kind, int U, int V, int U2, int V2, bool Hit)>();
            /// <summary>Tasarımın çizip Core'un kartın turunda vermediği işaretler (tür, kare, veri farkı sınıfı, not).</summary>
            public readonly List<(string Kind, int U, int V, string Class, string Note)> MarkGaps = new List<(string Kind, int U, int V, string Class, string Note)>();
            /// <summary>Tasarımın çizip Core'un öngörüsünde olmayan hatlar (tür, kareden kareye, veri farkı sınıfı, not; Ek5-Y3).</summary>
            public readonly List<(string Kind, int U, int V, int U2, int V2, string Class, string Note)> LineGaps = new List<(string Kind, int U, int V, int U2, int V2, string Class, string Note)>();
            /// <summary>Tasarımın şart hasarları (kare, hasar; tasarımın "−1" kutusu): Core'un evre sonu uyarısı (<see cref="Baskin.HazardView.Warnings"/>)
            /// o karedeki birime aynı hasarı vermeli; vermiyorsa veri farkı (sınıf, not).</summary>
            public readonly List<(int U, int V, int Damage, string Class, string Note)> Hurts = new List<(int U, int V, int Damage, string Class, string Note)>();
            /// <summary>Ek5-G8a düzeltmesi: tasarımın "+1" kural kutusu (astates8.js <c>rdmg</c>; soğuk koridor, A8 Quinn D4). Sunum +1'i soğuk
            /// karede duran, ayakta, hasarsız uyarısı olan ve bir niyetin vurduğu birime yazar (<c>RaidBoard3D.SyncRuleDamage</c>, Ek5-V357;
            /// kareler <see cref="RaidBoard3D.DangerTiles"/>); tutmazsa veri farkı (sınıf, not), sınıfsızsa sapma.</summary>
            public readonly List<(int U, int V, string Class, string Note)> Boosts = new List<(int U, int V, string Class, string Note)>();
            /// <summary>Ek5-G8a düzeltmesi: tasarımda seçili uzmanın kurulu yeteneği (satırı <c>on</c>; astates8.js <c>AB</c>): tasarımın satır
            /// adı ve not; Row null yok. Yükleyici kurmaz (<see cref="ArmedGap"/>).</summary>
            public (string Row, string Note) Armed;
            /// <summary>Seçili uzmanın harfi (tasarımın <c>sel</c>'i); '\0' yok. <see cref="Present"/> seçer.</summary>
            public char Selected;
            /// <summary>Kartın zemin örtüleri (sarı-siyah hat gibi; Ek5-S39 a). <see cref="Present"/> <see cref="RaidBoard3D.SetCardFloor"/>'a verir;
            /// G8a'nın kartlarında boş (vinç gölgesi, raylar ve buz Core'un işaretinden).</summary>
            public readonly List<RaidFloorOverlays.Card> Floor = new List<RaidFloorOverlays.Card>();

            // ---- Ek5-G8b: kalan yer kartları (astates8.js :145–248)
            /// <summary>Tasarımın duvar3 kareleri (<see cref="Walls"/>'ta da; Core'da duvar, sunumda kartın modeli: <see cref="Wall3Model"/>).</summary>
            public readonly List<(int U, int V)> Wall3 = new List<(int U, int V)>();
            /// <summary>Yürüyen yolun bant kareleri ve okun yönü (<see cref="Baskin.Dirs"/> dizini; Core <c>Cell.Belt</c> = yön + 1).</summary>
            public readonly List<(int U, int V, int Dir)> Belts = new List<(int U, int V, int Dir)>();
            /// <summary>Core'un vermesi beklenen şart kenarları (tür, kare; Katar'ın <c>brink</c>'i, Yalpa'nın <c>tilt</c>'i).</summary>
            public readonly List<(string Kind, int U, int V)> Edges = new List<(string Kind, int U, int V)>();
            /// <summary>Tasarımın tur şeridindeki olay turları (astates8.js <c>MI(turn, ev)</c>); null: listesiz (hep açık kural ya da kuralsız).</summary>
            public int[] EventTurns;
            /// <summary>İnceleme kartının karesi (tasarımın <c>cursor</c>'ı; kural kartında kuralın karesi, makine kartında makinenin); null yok.</summary>
            public (int U, int V)? Inspect;
            /// <summary>Tasarımın inceleme kartı (astates8.js <c>INS</c>): başlık, iki satır, kural kartı mı (<c>rule: true</c>).</summary>
            public string InspectTitle, InspectLine1, InspectLine2;
            public bool InspectRule;
            /// <summary>Tasarımın rehber kartı (A1: "İlk kez · VİNÇ KARELERİ · ANLADIM"); null yok. Oyundaki karşılığı İLK KEZ · BÖLGE OLAYI, yükleyici
            /// açmaz (<see cref="GuideGap"/>).</summary>
            public string Guide;
        }

        static readonly Dictionary<string, Spec> specs = new Dictionary<string, Spec>();

        /// <summary>Kartın tasarım durumu (R01–R10, A kartları); bilinmeyen kartta ArgumentException.</summary>
        public static Spec SpecOf(string card)
        {
            if (specs.Count == 0) foreach (var s in BuildSpecs().Concat(BuildPlaces())) specs[s.Card] = s;
            if (card != null && specs.TryGetValue(card, out var spec)) return spec;
            throw new ArgumentException("senaryo yok: " + card);
        }

        static Spec New(string card, int turn, int turns = 8) => new Spec { Card = card, Turn = turn, Turns = turns };
        static void Walls(Spec s, params (int, int)[] at) { foreach (var p in at) s.Walls.Add(p); }
        static void Trench(Spec s, int u, int v, int len) { for (int i = 0; i < len; i++) s.Cables.Add((u + i, v)); }
        static void Put(Spec s, string design, int u, int v, float yaw = 0f) => s.Items.Add(new Item { Design = design, U = u, V = v, Yaw = yaw });
        static void Pallet(Spec s, int u, int v, int w, int d) { for (int a = 0; a < w; a++) for (int b = 0; b < d; b++) s.Walls.Add((u + a, v + b)); }
        static void Mates(Spec s, params Mate[] team) => s.Team.AddRange(team);
        static Mate M(char letter, int u, int v, int hp, int max, bool moved = false, bool acted = false, bool load = false, bool played = false) =>
            new Mate { Letter = letter, U = u, V = v, Hp = hp, Max = max, Moved = moved || played, Acted = acted || played, Load = load, Played = played };
        static Machine E(string design, int u, int v, int hp, int max, int order, int toU = -1, int toV = -1, string label = null, bool played = false, bool active = false) =>
            new Machine { Design = design, U = u, V = v, Hp = hp, Max = max, Order = order, ToU = toU, ToV = toV, Label = label, Played = played, Active = active };

        // Tasarımın ekibi (states7.js AG, WA, QU: Agnes 2/2, Walter 4/4, Quinn 4/4)
        static Mate Agnes(int u, int v, bool played = false) => M('T', u, v, 2, 2, played: played);
        static Mate Walter(int u, int v, int hp = 4, bool moved = false, bool load = false) => M('E', u, v, hp, 4, moved: moved, load: load);
        static Mate Quinn(int u, int v, int hp = 4, bool moved = false, bool played = false) => M('A', u, v, hp, 4, moved: moved, played: played);
        // Tasarımın makineleri (states7.js :61–62 ROBOT F4 → E4 sıra 1, DRONE C3 → D4 sıra 2, MORTAR G6 → E7 sıra 3; havan 3/3, öbürleri 2/2)
        static Machine Robot(int toU = 4, int toV = 4, int hp = 2, bool played = false) => E("robot", 5, 4, hp, 2, 1, toU, toV, played: played);
        static Machine Drone(int toU = 3, int toV = 4, bool active = false) => E("drone", 2, 5, 2, 2, 2, toU, toV, active: active);
        static Machine Mortar(int toU = 4, int toV = 1) => E("mortar", 6, 2, 3, 3, 3, toU, toV);

        /// <summary>
        /// VERITY · banka veri merkezi · kontrol odası (states7.js :11–21 <c>ROOM</c>, PROMPT §3.1): yedi veri bloğu (A2, B2, G3, G2, C5, D5,
        /// C6; bitişikler köprülü: A2–B2, C5–D5, C5–C6, G3–G2), kablo kanalı E3–F3, soğutma F6, üç sivil sunucu (B1, B6, G7), iki kopya dolabı
        /// (A4; H5 90°), ikmal kasası D2 (−90°), ana vana H1 (180°; Ek5-S9 a: donanım odada), tek kapı D8/E8.
        /// </summary>
        static void RoomV(Spec s)
        {
            Walls(s, (0, 6), (1, 6), (6, 5), (6, 6), (2, 3), (3, 3), (2, 2));
            Trench(s, 4, 5, 2);
            Put(s, "cond", 5, 2);
            Put(s, "civil", 1, 7); Put(s, "civil", 1, 2); Put(s, "civil", 6, 1);
            Put(s, "copy", 0, 4); Put(s, "copy", 7, 3, 90f);
            Put(s, "crate", 3, 6, -90f);
            Put(s, "valve", 7, 7, 180f);
            s.Gate.AddRange(new[] { (3, 0), (4, 0) });
            s.DeviceHp = 3; s.DeviceMax = 3;
        }

        /// <summary>HEADWATER · kereste fabrikası, savunmanın odası (states7.js :22 <c>ROOMS</c>): saha rölesi (oyunda telsiz istasyonu) E5, üç palet, tomruk B2, soğutma C3.</summary>
        static void RoomS(Spec s)
        {
            Put(s, "relay", 4, 3);
            Pallet(s, 6, 1, 2, 2); Pallet(s, 1, 0, 2, 2); Pallet(s, 6, 5, 2, 2);
            Put(s, "logs", 1, 6); Put(s, "cond", 2, 5);
        }

        static IEnumerable<Spec> BuildSpecs()
        {
            // R01: tur 1/8, rehberin MAKİNELERİN NİYETİ adımı (robotun üstüne gelinmiş: kare adımı); Agnes E7, Walter E8, Quinn D8
            var r01 = New("R01", 1); RoomV(r01);
            Mates(r01, Agnes(4, 1), Walter(4, 0), Quinn(3, 0));
            r01.Machines.AddRange(new[] { Robot(), Drone(), Mortar() });
            yield return r01;

            // R02 (ve R02-EN): tur 1/8, köpek C8, Agnes seçili ve F5'in üstünde (E7 → E6 → E5 → F5; kare adımı), havan → E8
            var r02 = New("R02", 1); RoomV(r02);
            Mates(r02, Agnes(4, 1), Walter(4, 0), Quinn(3, 0));
            r02.Dog = (2, 0);
            r02.Machines.AddRange(new[] { Robot(), Drone(), Mortar(4, 0) });
            yield return r02;

            // R03: tur 2/8, Walter E5 seçili (hareket kullanıldı; EMP kare adımında kurulur, robotun niyeti iptal görünür, parantezler F4 ve G6),
            // Agnes F5 ve Quinn D7 oynadı; havan → E5
            var r03 = New("R03", 2); RoomV(r03);
            Mates(r03, Agnes(5, 3, played: true), Walter(4, 3, moved: true), Quinn(3, 1, played: true));
            r03.Machines.AddRange(new[] { Robot().Cancel(), Drone(), Mortar(4, 3) });
            r03.Brackets.AddRange(new[] { (5, 4), (6, 2) });
            yield return r03;

            // R04: tur 2/8, makine evresi: robot oynadı (EMP'lendi, 1/2, niyeti silindi), dron sırada ve Walter'ı (E5) vuruyor, havan → D7; Walter 3/4
            var r04 = New("R04", 2); RoomV(r04);
            Mates(r04, Agnes(5, 3), Walter(4, 3, 3), Quinn(3, 1));
            r04.Machines.AddRange(new[] { E("robot", 5, 4, 1, 2, 1, played: true).Looks(4, 4).Cancel(), Drone(4, 3, active: true), Mortar(3, 1) });
            r04.Hit = (4, 3);
            yield return r04;

            // R05: tur 3/8, Alt basılı (bütün sıra kutuları) ve sivil sunucu G7'nin üstünde (kare adımı); robot 1/2 → E4, dron C4 → D4, havan → E5
            var r05 = New("R05", 3); RoomV(r05);
            Mates(r05, Agnes(3, 4), Walter(4, 3, 3), Quinn(3, 2));
            r05.Machines.AddRange(new[] { Robot(hp: 1), E("drone", 2, 4, 2, 2, 2, 3, 4), Mortar(4, 3) });
            yield return r05;

            // R06: tur 5/8, kasa açık ve boş, kapı ÇIKIŞ; Walter D3 seçili ve yüklü, Agnes C4, Quinn E5; dört makine UYANDI ("4 MAKİNE UYANDI"):
            // robot C2 → D3 (1), dron B4 → C4 (2), havan G6 → E5 (3), dron A7 yürür (4; niyet yok, Ek5-S23)
            var r06 = New("R06", 5); RoomV(r06);
            r06.Escape = true; r06.CrateOpen = true;
            Mates(r06, Walter(3, 5, load: true), Agnes(2, 4), Quinn(4, 3));
            r06.Machines.Add(E("robot", 2, 6, 2, 2, 1, 3, 5, "UYANDI"));
            r06.Machines.Add(E("drone", 1, 4, 2, 2, 2, 2, 4, "UYANDI"));
            r06.Machines.Add(E("drone", 0, 1, 2, 2, 4, label: "UYANDI").Looks(1, 1));
            r06.Machines.Add(E("mortar", 6, 2, 3, 3, 3, 4, 3, "UYANDI"));
            yield return r06;

            // R07: tur 7/8, kaçış; Walter E5 seçili ve yüklü, Agnes D4 ve Quinn E7 oynadı; robot F4 → E5 (1), dron C4 → D4 (2), havan → E7 (3)
            var r07 = New("R07", 7); RoomV(r07);
            r07.Escape = true; r07.CrateOpen = true;
            Mates(r07, Walter(4, 3, load: true), Agnes(3, 4, played: true), Quinn(4, 1, played: true));
            r07.Machines.AddRange(new[] { Robot(4, 3), E("drone", 2, 4, 2, 2, 2, 3, 4), Mortar() });
            yield return r07;

            // R08: tur 8, Walter (yük) E8'de ve Agnes D8'de kapı karesinde (Ek5-V42), Quinn B5 seçili, hareketi kullanıldı (tasarımın
            // AB.A({ mv: 'used' })'u; yürüyüş alanı yok); onay kare adımında;
            // robot E5 yürür (niyet yok), dron A5 → B5 (2), havan → D8 (3)
            var r08 = New("R08", -1); RoomV(r08);
            r08.Escape = true; r08.CrateOpen = true;
            Mates(r08, Walter(4, 0, load: true), Agnes(3, 0), Quinn(1, 3, moved: true));
            r08.Machines.Add(E("robot", 4, 3, 2, 2, 1).Looks(4, 2));
            r08.Machines.Add(E("drone", 0, 3, 2, 2, 2, 1, 3));
            r08.Machines.Add(Mortar(3, 0));
            yield return r08;

            // R09: baskın bitti (tur 8); kapıdaki ekip (Agnes D8, Walter E8 yüklü, Quinn D7 3/4) ExitAtTheDoor ile çıkar, sonuç kartı;
            // robot E5 1/2, niyetsiz
            var r09 = New("R09", -1); RoomV(r09);
            r09.Escape = true; r09.CrateOpen = true; r09.Won = true;
            Mates(r09, Agnes(3, 0), Walter(4, 0, load: true), Quinn(3, 1, 3));
            r09.Machines.Add(E("robot", 4, 3, 1, 2, 1));
            yield return r09;

            // R10: HEADWATER savunması, tek oda (Ek5-S8 a), tur 4/10; havan → bomba (Ek4-S153); GELDİ iki makine, halkaları; röle 3/4
            var r10 = New("R10", 4, 10); RoomS(r10);
            r10.Region = DefenseRegion; r10.Defense = true;
            Mates(r10, M('T', 3, 2, 2, 2), M('A', 2, 4, 4, 4), M('E', 4, 5, 4, 4));
            r10.Machines.Add(E("drone", 6, 0, 2, 2, 4, 4, 3));
            r10.Machines.Add(E("robot", 7, 4, 2, 2, 2, 6, 4, "GELDİ"));
            r10.Machines.Add(E("drone", 0, 3, 2, 2, 1, label: "GELDİ").Looks(1, 3));
            r10.Machines.Add(E("mortar", 4, 7, 3, 3, 3, 4, 5));
            r10.Rings.AddRange(new[] { (7, 4), (0, 3) });
            r10.Incoming.AddRange(new[] { (3, 0), (0, 7) });
            r10.RelayHp = 3; r10.RelayMax = 4;
            yield return r10;
        }

        // ---------------------------------------------------------------- yer kartları (astates8.js, Ek5-G8a)

        const float PI = Mathf.PI;

        /// <summary>Tasarımın kare adı → (u, v) (astates8.js <c>S</c>: u A..H, v = 8 − satır).</summary>
        static (int U, int V) At(string n) => ("ABCDEFGH".IndexOf(n[0]), 8 - (n[1] - '0'));
        static void Wl(Spec s, params string[] ns) { foreach (var n in ns) s.Walls.Add(At(n)); }
        static void W2(Spec s, params string[] ns) { foreach (var n in ns) { s.Walls.Add(At(n)); s.Wall2.Add(At(n)); } }
        /// <summary>astates8.js <c>bx(x, z)</c>: x yönünde köprü, (x − 1, z) ile (x, z) kareleri arasında.</summary>
        static void Bx(Spec s, float x, float z) { int u = Mathf.RoundToInt(x), v = Mathf.FloorToInt(z); s.Bridges.Add(((u - 1, v), (u, v))); }
        /// <summary>astates8.js <c>bz(x, z)</c>: z yönünde köprü, (x, z − 1) ile (x, z) kareleri arasında.</summary>
        static void Bz(Spec s, float x, float z) { int u = Mathf.FloorToInt(x), v = Mathf.RoundToInt(z); s.Bridges.Add(((u, v - 1), (u, v))); }
        static void Tr(Spec s, string n, int len) { var p = At(n); Trench(s, p.U, p.V, len); }
        static void Ob(Spec s, string design, string n, float yaw = 0f) { var p = At(n); Put(s, design, p.U, p.V, yaw); }
        /// <summary>astates8.js <c>crate(n)</c>: ikmal kasası, r = π/2 → Unity −90.</summary>
        static void Crate(Spec s, string n) => Ob(s, "crate", n, ThreeYaw(PI / 2));
        static void Fuse(Spec s, string n, int due) { var p = At(n); s.Fuses.Add((p.U, p.V, due)); }
        static void Mark(Spec s, string kind, params string[] ns) { foreach (var n in ns) { var p = At(n); s.Marks.Add((kind, p.U, p.V)); } }
        static void Hurt(Spec s, string n, int damage, string cls = null, string note = null) { var p = At(n); s.Hurts.Add((p.U, p.V, damage, cls, note)); }
        static void Boost(Spec s, string n, string cls = null, string note = null) { var p = At(n); s.Boosts.Add((p.U, p.V, cls, note)); }
        /// <summary>astates8.js <c>plus(u, v)</c>: kare ve dört komşusu (tahta içi).</summary>
        static IEnumerable<(int U, int V)> Plus(string n)
        {
            var p = At(n);
            return new[] { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1) }.Select(d => (U: p.U + d.Item1, V: p.V + d.Item2))
                .Where(q => q.U >= 0 && q.U < Baskin.N && q.V >= 0 && q.V < Baskin.N);
        }
        /// <summary>Düz dizi (oluk, koridor): x boyunca ya da <paramref name="south"/> ise v boyunca (astates8.js <c>dir: 'z'</c>).</summary>
        static IEnumerable<(int U, int V)> Line(string n, int len, bool south = false)
        {
            var p = At(n);
            for (int i = 0; i < len; i++) yield return south ? (p.U, p.V + i) : (p.U + i, p.V);
        }
        /// <summary>Dikdörtgen (havuz <c>w × d</c>): u boyunca w, v boyunca d.</summary>
        static IEnumerable<(int U, int V)> Pool(string n, int w, int d)
        {
            var p = At(n);
            for (int b = 0; b < d; b++) for (int a = 0; a < w; a++) yield return (p.U + a, p.V + b);
        }

        // Tasarımın ekibi (astates8.js AG, WA, QU: Agnes 2/2, Walter 4/4, Quinn 4/4)
        static Mate AG(string n, bool moved = false) { var p = At(n); return M('T', p.U, p.V, 2, 2, moved: moved); }
        static Mate WA(string n, bool moved = false, bool locked = false)
        {
            var p = At(n);
            var m = M('E', p.U, p.V, 4, 4, moved: moved || locked);
            m.Locked = locked;
            return m;
        }
        static Mate QU(string n, bool moved = false, bool load = false) { var p = At(n); return M('A', p.U, p.V, 4, 4, moved: moved, load: load); }
        static void W3(Spec s, params string[] ns) { foreach (var n in ns) { s.Walls.Add(At(n)); s.Wall3.Add(At(n)); } }
        /// <summary>astates8.js <c>{ t: 'walkway', u, v, len, flow, zdir: true }</c>: (u, v)'den güneye len kare; flow +1 güneye, −1 kuzeye akar.</summary>
        static void Walkway(Spec s, string n, int len, int flow) { var p = At(n); for (int i = 0; i < len; i++) s.Belts.Add((p.U, p.V + i, flow > 0 ? 2 : 0)); }
        /// <summary>Tasarımın inceleme kartı (astates8.js <c>INS</c>) ve <c>cursor</c>'ı.</summary>
        static void Ins(Spec s, string cursor, string title, string l1, string l2, bool rule)
        {
            s.Inspect = At(cursor);
            s.InspectTitle = title; s.InspectLine1 = l1; s.InspectLine2 = l2; s.InspectRule = rule;
        }
        /// <summary>Katar'ın açık kenarı: kuzey ve güney sıranın duvarsız kareleri (Core <c>brink</c>).</summary>
        static void Brinks(Spec s)
        {
            var walls = new HashSet<(int, int)>(s.Walls);
            foreach (int v in new[] { 0, Baskin.N - 1 }) for (int u = 0; u < Baskin.N; u++) if (!walls.Contains((u, v))) s.Edges.Add(("brink", u, v));
        }
        /// <summary>Yalpa'nın yatış kenarı: <paramref name="u"/> sütununun duvarsız kareleri (Core <c>tilt</c>).</summary>
        static void TiltEdge(Spec s, int u)
        {
            var walls = new HashSet<(int, int)>(s.Walls);
            for (int v = 0; v < Baskin.N; v++) if (!walls.Contains((u, v))) s.Edges.Add(("tilt", u, v));
        }

        /// <summary>Tasarımın makine canları (astates8.js <c>HP</c>; yoksa 2/2).</summary>
        static readonly Dictionary<string, int> DesignHp = new Dictionary<string, int>
        {
            ["mortar"] = 3, ["flamer"] = 3, ["shieldDrone"] = 2, ["copier"] = 3, ["locker2"] = 3, ["armorDrone"] = 3, ["buffer"] = 3,
            ["anchorBot"] = 3, ["assembler"] = 3, ["bomber"] = 1,
        };

        /// <summary>astates8.js <c>mc(t, n, num, intent, { r })</c>: saldırı (<paramref name="atk"/>) ya da kalkan (<paramref name="sh"/>)
        /// niyetinin karesi, yürüme niyetinin karesi (<paramref name="mv"/>; Core'da niyet yok, Ek5-S23, yalnız yön), açık yön (<paramref name="r"/>).</summary>
        static Machine Mc(string design, string n, int order, string atk = null, string mv = null, string sh = null, float? r = null, string cp = null, int hp = -1)
        {
            var p = At(n);
            int max = DesignHp.TryGetValue(design, out int h) ? h : 2;
            var m = new Machine { Design = design, U = p.U, V = p.V, Hp = hp > 0 ? hp : max, Max = max, Order = order, R = r };
            // Ek5-G8b: kopya niyeti (astates8.js cp; çoğaltıcının klonu, montajcının kurulumu) saldırı niyeti gibi karesine
            if (atk != null || sh != null || cp != null) { var t = At(atk ?? sh ?? cp); m.ToU = t.U; m.ToV = t.V; }
            if (mv != null) { var t = At(mv); m.Looks(t.U, t.V); }
            return m;
        }

        /// <summary>Yer kartı: bölge (kit), şart, tur; tek kapı D8/E8 (astates8.js <c>DOOR()</c>).</summary>
        static Spec Place(string card, string region, string ev, int turn)
        {
            var s = New(card, turn);
            s.Region = region;
            s.Event = ev;
            s.Gate.AddRange(new[] { (3, 0), (4, 0) });
            return s;
        }

        /// <summary>
        /// astates8.js'in ilk sekiz durumu (:60–143). Kare listeleri durumdan; Core türleri <see cref="KindOf"/> ve <see cref="TypeOf"/>. İşaretler
        /// Core'un (<see cref="Baskin.Hazards"/>) türleriyle: tasarımın <c>hl.rule</c>'ü (Ek5-G4b'nin düzlem tablosu).
        /// </summary>
        static IEnumerable<Spec> BuildPlaces()
        {
            // A1 · TESSEL (jk) · konteyner limanı · İSTİF, tur 4/8: konteyner C3'te, vinç bu tur sonunda F3'e indirir (VİNÇ 1); F3'teki Walter
            // −1 alır ve doğuya, G3'e itilir. Asılıyken C3 boş görünür (Ek5-V296); vincin gölgesi ve rayları crane_land'den (Ek5-G5)
            var a1 = Place("A1", "jk", "istif", 4);
            Wl(a1, "A8", "H8", "A6", "G6", "H4", "A2", "B2", "G1", "H1"); Bx(a1, 1.0f, 6.5f); W2(a1, "G7"); Tr(a1, "A1", 4); Crate(a1, "E2");
            a1.P = At("C3"); a1.Q = At("F3"); a1.Mode = 0;
            Mates(a1, AG("C4"), WA("F3"), QU("D4"));
            a1.Machines.Add(Mc("robot", "G4", 2, mv: "F4"));
            a1.Machines.Add(Mc("drone", "B6", 1, atk: "C4"));
            Mark(a1, "container", "C3"); Mark(a1, "crane_land", "F3");
            a1.Lines.Add(("shove", At("F3").U, At("F3").V, At("G3").U, At("G3").V, false));
            Hurt(a1, "F3", 1, EventGap, "tasarımda Walter −1; Core'da zırh plakası vincin darbesini karşılar (VİNÇ: buz ya da zırh karşılar)");
            a1.EventTurns = new[] { 2, 4, 6, 8 };
            Ins(a1, "F3", "VİNÇ · F3", "konteyner bu tur sonunda iner", "altındaki −1, doğuya itilir", true);
            a1.Guide = "İlk kez · VİNÇ KARELERİ · ANLADIM";
            yield return a1;

            // A2 · HEADWATER (sa) · kereste fabrikası · YANGIN, tur 5/8: Quinn'in siperi E5 tutuştu (YANAR 1, bu tur sonunda yanar); C3 ve F2
            // sönük; G4 geçen turlarda yanan yığının külü (Settle'da kalkar, sunum kül izini bırakır, Ek5-G2a)
            var a2 = Place("A2", "sa", "kereste", 5);
            Wl(a2, "A8", "B8", "G8", "H8", "H7", "A4", "A3", "H2", "G1", "H1"); Tr(a2, "C1", 4); Crate(a2, "B2");
            Ob(a2, "logs", "E5"); Ob(a2, "logs", "C3"); Ob(a2, "logs", "F2"); Ob(a2, "ash", "G4");
            Fuse(a2, "E5", 5); Fuse(a2, "C3", 0); Fuse(a2, "F2", 0);
            Mates(a2, AG("C2"), WA("C6"), QU("E4"));
            a2.Machines.Add(Mc("flamer", "E7", 1, atk: "E4"));
            a2.Machines.Add(Mc("robot", "G6", 2, mv: "F6"));
            Mark(a2, "lumber_lit", "E5"); Mark(a2, "lumber", "C3", "F2");
            a2.EventTurns = new[] { 5 };
            Ins(a2, "E5", "KERESTE · E5", "bu tur sonunda yanar, yok olur", "arkasındaki Quinn açıkta kalır", true);
            yield return a2;

            // A3 · CAIRN (af) · bakır izabe · DÖKÜM OLUĞU (hep açık), tur 3/8: oluk B5 6 kare ve G3 3 kare (güneye); havan G6 → F4 (r 1,05π),
            // kızgın bakım robotu D5 oluğun içinde, niyetsiz (r −π/2 + 0,3); Walter D4 seçili, hareketi kullanıldı
            var a3 = Place("A3", "af", "oluk", 3);
            Wl(a3, "A8", "B8", "H8", "H7", "A1"); W2(a3, "C7", "A2"); Crate(a3, "C2");
            a3.Melt.AddRange(Line("B5", 6)); a3.Melt.AddRange(Line("G3", 3, south: true));
            Mates(a3, AG("F4"), WA("D4", moved: true), QU("B3"));
            a3.Selected = 'E';
            a3.Armed = ("EMP darbesi", "astates8.js AB.E({ emp: 'on' }); satırın adı oyunda \"EMP atışı\" (E5a'nın metin kararı)");
            a3.Machines.Add(Mc("mortar", "G6", 1, atk: "F4", r: PI * 1.05f));
            a3.Machines.Add(Mc("hotRobot", "D5", 2, r: -PI / 2 + 0.3f));
            foreach (var p in a3.Melt) a3.Marks.Add(("melt", p.U, p.V));
            Hurt(a3, "D5", 1);
            Ins(a3, "D5", "DÖKÜM OLUĞU · D5", "tur sonunda içindeki −1", "geçilir, üstünde durulmaz", true);
            yield return a3;

            // A4 · EMBER (me) · akaryakıt deposu · VARİL, tur 6/8: G4 varili tutuştu (VARİL 1, bu tur sonunda patlar: F4, H4, G5, G3), B4 sönük;
            // Agnes D3 seçili, hareketi kullanıldı; robot G5 → D4, dron E7 → B6, patlayan robot G3 niyetsiz (r 1,1π)
            var a4 = Place("A4", "me", "varil", 6);
            Wl(a4, "A8", "G8", "H8", "H2"); W2(a4, "A4", "A3", "H3"); Tr(a4, "B1", 4); Crate(a4, "C2");
            Ob(a4, "barrel", "G4"); Ob(a4, "barrel", "B4");
            Fuse(a4, "G4", 6); Fuse(a4, "B4", 0);
            Mates(a4, AG("D3", moved: true), WA("B6"), QU("D4"));
            a4.Selected = 'T';
            a4.Machines.Add(Mc("robot", "G5", 1, atk: "D4"));
            a4.Machines.Add(Mc("drone", "E7", 2, atk: "B6"));
            a4.Machines.Add(Mc("bomber", "G3", 3, r: PI * 1.1f));
            Mark(a4, "barrel_hot", "G4"); Mark(a4, "barrel_blast", "F4", "H4", "G5", "G3");
            Hurt(a4, "G5", 1); Hurt(a4, "G3", 1);
            a4.EventTurns = new[] { 6 };
            Ins(a4, "G4", "VARİL · G4", "bu tur sonunda patlar", "dört yanındaki herkes −1", true);
            yield return a4;

            // A5 · SOLACE (in) · gökdelen · ASANSÖR (KABİN), tur 4/8: kabin A'da (B8), içinde kalkan dronu; tur sonunda B'ye (H3) iner. Durakların
            // yönü (A 0, B 90 = r −π/2) RaidRuleModels.LiftYaw'dan; kalkan B8 → E7 (r 0,25π), robot E7 → E6 (r 0,1π), robot G5 → F5 yürür
            var a5 = Place("A5", "in", "kabin", 4);
            Wl(a5, "A6", "A5", "F8", "G8", "H7"); W2(a5, "E3", "D3"); Crate(a5, "G2");
            a5.P = At("B8"); a5.Q = At("H3"); a5.Mode = 0;
            Mates(a5, WA("B7"), AG("E5"), QU("B2"));
            a5.Machines.Add(Mc("shieldDrone", "B8", 2, sh: "E7", r: PI * 0.25f));
            a5.Machines.Add(Mc("robot", "E7", 1, atk: "E6", r: PI * 0.1f));
            a5.Machines.Add(Mc("robot", "G5", 3, mv: "F5"));
            Mark(a5, "stop_cab", "B8"); Mark(a5, "stop", "H3");
            a5.EventTurns = new[] { 2, 4, 6, 8 };
            Ins(a5, "B8", "ASANSÖR · B8", "kabin bu tur sonunda B’ye iner", "kalkan dronu robottan kopar", true);
            yield return a5;

            // A7 · QUORUM (eeu) · denizaltı · SU BASMIŞ BÖLME (hep açık), tur 5/8: havuzlar C5 2 × 2 ve F6 2 × 3; Walter D5 suda, kilitli ve seçili
            // (KİLİTLİ damgası, satırlar off: Ek5-E5b, Ek5-V192); kilitleyici E5 → D5 (r 1,25π), robot G3 → E3 yürür (batıya, G4b devri)
            var a7 = Place("A7", "eeu", "bolme", 5);
            Wl(a7, "A8", "B8", "C8", "F8", "G8", "H8", "A1", "H1"); W2(a7, "B7", "C7", "F7", "G7", "B2", "C2", "F2", "G2"); Crate(a7, "H3");
            a7.Flood.AddRange(Pool("C5", 2, 2)); a7.Flood.AddRange(Pool("F6", 2, 3));
            Mates(a7, WA("D5", locked: true), AG("D3"), QU("B5"));
            a7.Selected = 'E';
            a7.Machines.Add(Mc("locker2", "E5", 1, atk: "D5", r: PI * 1.25f));
            a7.Machines.Add(Mc("robot", "G3", 2, mv: "E3"));
            foreach (var p in a7.Flood) a7.Marks.Add(("flood", p.U, p.V));
            Ins(a7, "D5", "SU · D5", "suda: eylem yok, yalnız yürür", "kilitli: bu tur yürüyemez de", true);
            yield return a7;

            // A8 · BOREALIS (ru) · kutup veri merkezi · SOĞUK KORİDOR (hep açık), tur 6/8: iki sunucu rafı sırası (duvar2, B5–G5 ve B3–G3; ikincisi
            // arkası dönük, tasarımın back'i), aradaki koridor B4–G4 soğuk; buz C4, D4, E4 (kırağı); kırağı C7 → B7 yürür (r 0,7π), robot G4 → D4
            var a8 = Place("A8", "ru", "koridor", 6);
            W2(a8, "B5", "C5", "D5", "E5", "F5", "G5", "B3", "C3", "D3", "E3", "F3", "G3"); Tr(a8, "B1", 4); Wl(a8, "H8", "A2", "A1"); Crate(a8, "G2");
            a8.Cold.AddRange(Line("B4", 6)); a8.Frost.AddRange(new[] { At("C4"), At("D4"), At("E4") });
            Mates(a8, QU("D4"), WA("G6"), AG("B2"));
            a8.Machines.Add(Mc("frostDrone", "C7", 2, mv: "B7", r: PI * 0.7f));
            a8.Machines.Add(Mc("robot", "G4", 1, atk: "D4"));
            foreach (var p in a8.Cold) a8.Marks.Add(("cold", p.U, p.V));
            foreach (var p in a8.Frost) a8.Marks.Add(("frost", p.U, p.V));
            Boost(a8, "D4", IntentRule, "tasarımda robotun 1'i Quinn'e 2 vurur (koridorda darbe +1); Core'un hedef kuralıyla robot D4'e nişan almayınca sunum +1'i çizmez (Ek5-V357)");
            Ins(a8, "D4", "SOĞUK KORİDOR · D4", "koridorda darbe +1", "robotun 1’i Quinn’e 2 vurur", true);
            yield return a8;

            // A9 · VERITY (weu) · banka veri merkezi · SÖNDÜRME BULUTU, tur 4/8: A bulutu (D5 memesi) dolu, B (F2) sıradaki; Agnes E5 bulutta,
            // seçili, hareketi kullanıldı (sabotaj panoya); zırhlı dron G7 → E5 (r 0,85π, nişan yok), robot G3 → E3 yürür
            var a9 = Place("A9", "weu", "bulut", 4);
            Wl(a9, "A8", "B8"); Bx(a9, 1.0f, 0.5f); W2(a9, "F8"); Wl(a9, "G8", "H8", "H7"); Bz(a9, 7.5f, 1.0f); Wl(a9, "H3", "H2", "A1");
            Ob(a9, "pano", "F5"); Crate(a9, "B2");
            a9.P = At("D5"); a9.Q = At("F2");
            a9.Area.AddRange(Plus("D5")); a9.Area2.AddRange(Plus("F2")); a9.Cloud.AddRange(a9.Area);
            Mates(a9, AG("E5", moved: true), WA("B4"), QU("C2"));
            a9.Selected = 'T';
            a9.Armed = ("Sabotaj · panoya 2", "astates8.js AB.Tsab, hedef F5 (bracketHot; PROMPT §7 A9 \"Sabotaj açık\"); oyunda ikmal görevinde teknisyenin satırı \"İkmal alma\" (RaidDataSource.AbilityName; Ek5-S159)");
            a9.Machines.Add(Mc("armorDrone", "G7", 1, atk: "E5", r: PI * 0.85f));
            a9.Machines.Add(Mc("robot", "G3", 2, mv: "E3"));
            foreach (var p in a9.Cloud) a9.Marks.Add(("cloud", p.U, p.V));
            Mark(a9, "nozzle", "D5", "F2");
            foreach (var p in a9.Area2)
                a9.MarkGaps.Add(("cloud_next", p.U, p.V, EventGap, "sıradaki bulut (B, F2) 4. turda: Core sıradaki dolumu yalnız dolum turunda (tek tur) gösterir"));
            a9.EventTurns = new[] { 1, 3, 5, 7 };
            Ins(a9, "G7", "ZIRHLI DRON", "nişan yok: Agnes bulutta", "bulut dağılınca ilk hedefi o", false);
            yield return a9;

            // ---- Ek5-G8b: astates8.js :145–248
            // A10 · WAYPOINT (na) · sevkiyat katarı · KATAR (kuzey ve güney kenarı açık), tur 3/8: Agnes F2 seçili, hareketi kullanıldı, sabotaj
            // Tampon'a (F1) kurulu ("−1, iter": güneye itilir, vagondan düşer; DÜŞER); kapı doğu kenarında (vagon geçişi, H5/H4)
            var a10 = Place("A10", "na", "katar", 3);
            WRoom(a10, exit: false);
            Mates(a10, AG("F2", moved: true), WA("B4"), QU("D3"));
            a10.Selected = 'T';
            a10.Armed = ("Sabotaj · −1, iter", "astates8.js AB.Tsab({ sab: '−1, iter' }), hedef F1 (bracketHot; push F1 → güney kenarı, DÜŞER); oyunda ikmal görevinde teknisyenin satırı \"İkmal alma\" (Ek5-S159)");
            a10.Machines.Add(Mc("buffer", "F1", 1, r: 0f));
            a10.Machines.Add(Mc("robot", "G6", 2, mv: "E6"));
            Brinks(a10);
            Ins(a10, "F1", "AÇIK KENAR · F1", "Tampon güneye itilir, vagondan düşer", "kural taraf seçmez: ekip de düşer", true);
            yield return a10;

            // A10B · WAYPOINT dönüş, tur 6/8: kasa açık ve boş, Quinn yükle F1'de (güney kenarı) seçili; Tampon F2 → F1 (Quinn'i güneye iter),
            // robot C6 → D6 yürür; kapı ÇIKIŞ (H5/H4)
            var a10b = Place("A10B", "na", "katar", 6);
            WRoom(a10b, exit: true);
            Mates(a10b, QU("F1", load: true), AG("G3"), WA("E2"));
            a10b.Selected = 'A';
            a10b.Machines.Add(Mc("buffer", "F2", 1, atk: "F1"));
            a10b.Machines.Add(Mc("robot", "C6", 2, mv: "D6"));
            Brinks(a10b);
            Ins(a10b, "F2", "TAMPON · F2", "Quinn’i güneye iter", "kenar açık: düşer, yaralı döner", false);
            yield return a10b;

            // A11 · HALCYON (oc) · yüzer maden platformu · YALPA, tur 4/8: güverte bu tur sonunda doğuya yatar (YALPA 1): Quinn B3 → C3 kayar;
            // Walter F4 (G4 duvar) ve robot D3 (E3 duvar2) çarpar, −1; çapa robotu F6 sabit (kaymaz). Ek5-Y3: oklar Core'un öngörüsünden. Çapa
            // robotu Agnes'i önce C6'dan E6'ya çeker, yatışta E6'dan ona çarpar (E6 → F6, robota −1); tasarımın C6 → D6'sı veri farkı
            var a11 = Place("A11", "oc", "yalpa", 4);
            Wl(a11, "A8", "B8"); W2(a11, "F8"); Wl(a11, "G8", "H8", "G4", "H2", "H1", "A1"); W2(a11, "E3"); Tr(a11, "C1", 3); Crate(a11, "B2");
            Mates(a11, AG("C6"), WA("F4"), QU("B3"));
            a11.Machines.Add(Mc("anchorBot", "F6", 1, atk: "C6", r: -PI / 2 - 0.4f));
            a11.Machines.Add(Mc("robot", "D3", 2, atk: "B3", r: -PI / 2 - 0.2f));
            foreach (var (from, to, hit) in new[] { ("E6", "F6", true), ("B3", "C3", false), ("F4", "G4", true), ("D3", "E3", true) })
                a11.Lines.Add(("slide", At(from).U, At(from).V, At(to).U, At(to).V, hit));
            a11.LineGaps.Add(("slide", At("C6").U, At("C6").V, At("D6").U, At("D6").V, EventGap, "tasarımda Agnes C6'dan kayar; Core'da çapa robotu onu yatıştan önce E6'ya çeker, Agnes E6'dan robota çarpar (ok E6 → F6)"));
            Hurt(a11, "F4", 1, EventGap, "tasarımda Walter −1; Core'da zırh plakası yatışın darbesini karşılar (YALPA: buz ya da zırh karşılar; A1'in vinci gibi)");
            Hurt(a11, "D3", 1);
            TiltEdge(a11, Baskin.N - 1);
            Mark(a11, "tilt", "H5");
            a11.EventTurns = new[] { 2, 4, 6 };
            Ins(a11, "F6", "ÇAPA ROBOTU", "sabit: yalpa onu itmez", "ona kayan çarpar: −1", false);
            yield return a11;

            // A12 · PARAGON (cn) · otomobil fabrikası · ROBOT KOL, tur 5/8: kol D5'te doğuya bakar (kaynak E5, KAYNAK), bu tur sonunda E5'teki robota
            // vurur (−1; robot 1/2, hurdaya döner), sonra güneye döner (D4); montajcı G3 hurdadan (G4) dron kurar (hayalet G4). Zemin: sarı-siyah hat
            var a12 = Place("A12", "cn", "robotkol", 5);
            Wl(a12, "A8", "B8"); W2(a12, "F8"); Wl(a12, "G8", "H8", "H7", "H3", "H2", "A1");
            for (int i = 0; i < 3; i++) a12.Cables.Add((At("A5").U, At("A5").V + i));
            Ob(a12, "robotArm", "D5"); Ob(a12, "scrap", "G4"); Crate(a12, "B2");
            a12.P = At("D5"); a12.Mode = 1;
            Mates(a12, AG("C5"), WA("D2"), QU("B3"));
            a12.Machines.Add(Mc("robot", "E5", 1, atk: "D2", r: PI * 0.1f, hp: 1));
            a12.Machines.Add(Mc("assembler", "G3", 2, cp: "G4", r: PI * 1.1f));
            Mark(a12, "weld", "E5"); Mark(a12, "weld_next", "D4");
            Hurt(a12, "E5", 1);
            // astates8.js hazard({ x: 0, z: 6.95, w: 5.6, d: 0.1 }), hazard({ x: 1.95, z: 0.5, w: 0.1, d: 2.4 }) (op 0,9; G5 devri: Yerler/A12_zemin_0n)
            a12.Floor.Add(new RaidFloorOverlays.Card { Texture = FloorImage("A12_zemin_01"), X = 0f, Z = 6.95f, W = 5.6f, D = 0.1f, Opacity = 0.9f });
            a12.Floor.Add(new RaidFloorOverlays.Card { Texture = FloorImage("A12_zemin_02"), X = 1.95f, Z = 0.5f, W = 0.1f, D = 2.4f, Opacity = 0.9f });
            a12.EventTurns = new[] { 1, 2, 3, 4, 5, 6, 7, 8 };
            Ins(a12, "D5", "ROBOT KOL · D5", "tur sonunda E5’e vurur: −1", "sonra güneye döner", true);
            yield return a12;

            // EDDY (sea) · havalimanı terminali · YÜRÜYEN YOL (hep açık): E1–E3 aynı odanın anları. E sütunu güneye (kasaya), D sütunu kuzeye
            // (kapıya) akar; uzak yarıda üç kopya dolabı (halkalar G2, B2, B4)
            // E1 · tur 2/8: Agnes E7 seçili (yürüme önizlemesi bandın ötesine, F2: H1b); robot B5 → C5, dron F3 → F4 yürür
            var e1 = Place("E1", "sea", "yuruyenyol", 2);
            ERoom(e1, exit: false);
            Mates(e1, AG("E7"), WA("D8"), QU("C7"));
            e1.Selected = 'T';
            e1.Machines.Add(Mc("robot", "B5", 1, mv: "C5"));
            e1.Machines.Add(Mc("drone", "F3", 2, mv: "F4", r: PI * 0.8f));
            Ins(e1, "F2", "F2", "3 adım: 1 + bant + 2", "bantta ok yönü bedava", true);
            yield return e1;

            // E2 · tur 4/8: çoğaltıcı D6 bandın ucunda, kopya niyeti D7'de (Quinn'in yanı; hayalet), robot D2 → D4 ve dron F2 → F3 yürür
            var e2 = Place("E2", "sea", "yuruyenyol", 4);
            ERoom(e2, exit: false);
            Mates(e2, AG("B7"), WA("F7"), QU("D8"));
            e2.Machines.Add(Mc("copier", "D6", 1, cp: "D7", r: PI));
            e2.Machines.Add(Mc("robot", "D2", 2, mv: "D4", r: PI));
            e2.Machines.Add(Mc("drone", "F2", 3, mv: "F3", r: PI * 0.8f));
            foreach (var n in new[] { "G2", "B2", "B4" }) e2.Rings.Add(At(n));
            Ins(e2, "D6", "ÇOĞALTICI", "kopya → D7 · tur sonunda", "bandı bedava geçti: 1 adımda 4 kare", false);
            yield return e2;

            // E3 · tur 6/8: kasa açık ve boş, Quinn yükle C3'te seçili (kuzeye akan bantla tek turda kapıya: yürüme önizlemesi D8, H1b);
            // robot D1 → D6 ve çoğaltıcı F3 → D5 aynı bandı kullanır; kapı ÇIKIŞ
            var e3 = Place("E3", "sea", "yuruyenyol", 6);
            ERoom(e3, exit: true);
            Mates(e3, AG("B7"), WA("F7"), QU("C3", load: true));
            e3.Selected = 'A';
            e3.Machines.Add(Mc("robot", "D1", 1, mv: "D6", r: PI));
            e3.Machines.Add(Mc("copier", "F3", 2, mv: "D5", r: -PI / 2));
            foreach (var n in new[] { "G2", "B2", "B4" }) e3.Rings.Add(At(n));
            Ins(e3, "D8", "D8 · ÇIKIŞ", "3 adım: 1 + bant + 2", "yük kapıda: baskın biter", true);
            yield return e3;
        }

        /// <summary>Kartın zemin örtüsünün dokusu (Ek5-G5'in yer görselleri, <c>Desk/Art/Rev6/Ek5/Baskin/Yerler</c>); yoksa hata.</summary>
        static Texture2D FloorImage(string name)
        {
            string path = "Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Yerler/" + name + ".png";
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path) ?? throw new InvalidOperationException("zemin görseli yok: " + path);
        }

        /// <summary>astates8.js <c>WROOM</c>: WAYPOINT'in vagonu. Kapı doğu kenarında (H5/H4, r −π/2); <paramref name="exit"/>: kasa açık ve boş,
        /// kaçış (ÇIKIŞ).</summary>
        static void WRoom(Spec s, bool exit)
        {
            Wl(s, "C5", "C4"); Bz(s, 2.5f, 4.0f); W2(s, "F7"); Wl(s, "F4", "G4"); Bx(s, 6.0f, 4.5f); W2(s, "A2"); Tr(s, "C8", 3); Crate(s, "B5");
            s.Gate.Clear(); s.Gate.AddRange(new[] { At("H5"), At("H4") });
            s.Escape = s.CrateOpen = exit;
        }

        /// <summary>astates8.js <c>EROOM</c>: EDDY terminali. Bantlar E6–E3 (güneye) ve D6–D3 (kuzeye); H7–H6 köprülü, H5 duvar2, H3 ve G6 duvar3
        /// (kartın modeli), sivil sunucu G5, kopya dolapları G1 ve B1 (r −π), A4 (r π/2); A8–A7 köprülü, A2 duvar2, A1; kasa E1. <paramref name="exit"/>:
        /// kasa açık ve boş, kaçış (ÇIKIŞ).</summary>
        static void ERoom(Spec s, bool exit)
        {
            Walkway(s, "E6", 4, 1); Walkway(s, "D6", 4, -1);
            Wl(s, "H7", "H6"); Bz(s, 7.5f, 2.0f); W2(s, "H5"); W3(s, "H3");
            Ob(s, "civilT", "G5"); Ob(s, "copyT", "G1", ThreeYaw(-PI)); Ob(s, "copyT", "B1", ThreeYaw(-PI)); Ob(s, "copyT", "A4", ThreeYaw(PI / 2));
            W3(s, "G6"); Wl(s, "A8", "A7"); Bz(s, 0.5f, 1.0f); W2(s, "A2"); Wl(s, "A1"); Crate(s, "E1");
            foreach (var b in s.Belts) s.Marks.Add((b.Dir == 2 ? "belt_s" : "belt_n", b.U, b.V));
            s.Escape = s.CrateOpen = exit;
        }

        /// <summary>Tasarımın nesne türü → Core nesnesi; hedef kasa null (odanın kendi hedef türü).</summary>
        public static string KindOf(string design) => design switch
        {
            "cond" => "cool", "civil" => Baskin.StationKind, "pano" => "pano", "antenna" => "anten", "valve" => "vana", "copy" => "spawner",
            "crate" => null, "relay" => Baskin.StationKind, "logs" => "kereste",
            // Ek5-G8a: varil; kül yanmış yığındır (Lay kereste koyar, Settle kaldırır: sunum yerinde kül izi bırakır)
            "barrel" => "varil", "ash" => "kereste",
            // Ek5-G8b: robot kolun kaidesi, hurda, kopya dolabı, telsiz istasyonu (tasarımda sivil sunucu)
            "robotArm" => "kol", "scrap" => "hurda", "copyT" => "spawner", "civilT" => Baskin.StationKind,
            _ => throw new ArgumentException("nesne türü: " + design),
        };

        /// <summary>Core nesnelerinin kurulum canı (Core/Baskin.Rooms.cs :44–50, Baskin.Lumber.cs :64); oda o türü taşıyorsa onunki kullanılır.
        /// Donanımların (pano, anten, vana) canı dengeden gelir (<see cref="DeviceMax"/>).</summary>
        static readonly Dictionary<string, int> FallbackHp = new Dictionary<string, int>
        {
            ["cool"] = 1, [Baskin.StationKind] = 3, ["spawner"] = 2, ["kereste"] = 1, ["node"] = 4, ["varil"] = 1,
            // Ek5-G8b: robot kolun kaidesi (SetupArm: NewObj("kol", 1)); hurdanın canı tahtanın kuralından (MoveRules.ScrapHp, Lay)
            ["kol"] = 1, ["hurda"] = 1,
        };

        /// <summary>Donanımın canı oyunun dengesinden (<c>facilityPanelHp</c>, <c>facilityAntennaHp</c>, <c>facilityValveHp</c>;
        /// <c>FacilityMaps</c> odanın donanımını bu değerlerle kurar). Oda o donanımı taşıyorsa onunki kullanılır.</summary>
        static int DeviceMax(string k)
        {
            var config = AssetDatabase.LoadAssetAtPath<BalanceConfig>(ProductionFixtures.BalancePath);
            var b = config != null ? config.CreateRuntimeCopy() : new Balance();
            return Math.Max(1, k == "pano" ? b.facilityPanelHp : k == "anten" ? b.facilityAntennaHp : b.facilityValveHp);
        }

        /// <summary>
        /// Tasarımın makinesi → Core türü (Rev6-S37): havan bölgenin imza makinesi (<see cref="RegionDef.Enemy"/>; VERITY zdron, HEADWATER bomba,
        /// Ek4-V160, Ek4-S153). Tesis tahtasının kendi imzası (<see cref="Baskin.BState.Signature"/>) farklı olabilir (HEADWATER savunmasında alev);
        /// denetim bunu veri farkı yazar. Ek5-G8a: imza makineleri kendi türleriyle (alev, patlayan robot, kalkan dronu, kilitleyici, kırağı,
        /// zırhlı dron); kızgın bakım robotu bakım robotudur (Core'da türü yok, Rev6-S37).
        /// </summary>
        public static string TypeOf(string design, Baskin.BState B) => design switch
        {
            "robot" => "bakim", "lift" => "bakim", "hotRobot" => "bakim", "drone" => "dron",
            "mortar" => GameData.Find(B?.Params?.Region)?.Enemy is string sig && Baskin.UnitTypes.ContainsKey(sig) ? sig : "havan",
            "flamer" => "alev", "bomber" => "bomba", "shieldDrone" => "kalkan", "locker2" => "kilit", "frostDrone" => "kirag", "armorDrone" => "zdron",
            // Ek5-G8b
            "copier" => "cogalt", "buffer" => "tampon", "anchorBot" => "capa", "assembler" => "montaj",
            _ => throw new ArgumentException("makine türü: " + design),
        };

        // ---------------------------------------------------------------- fikstür simülasyonu (public API)

        static void Ok(ActResult r, string what)
        {
            if (r == null || !r.Ok) throw new InvalidOperationException(what + ": " + (r?.Msg ?? "sonuç yok"));
        }

        /// <summary>Kartın fikstür simülasyonu: kanadın tek odası açılmaya hazır (<see cref="Simulation.RaidRoom"/> saldırı odası).</summary>
        public static Simulation Fixture(string card)
        {
            var s = SpecOf(card);
            return s.Defense ? DefenseFixture() : s.Place && s.Region != AttackRegion ? PlaceFixture(s) : AttackFixture(s);
        }

        /// <summary>Harekâtın başladığı bölge (tohum <see cref="Seed"/>): VERITY. R01–R09 ve A9 orada.</summary>
        public const string AttackRegion = "weu";

        /// <summary>
        /// Ek5-G8a: yer kartının fikstürü (<c>FacilityDeskKit.Reach</c>'in editör eşi; test derlemesi ayrı): yeni harekât (oyunun dengesi, kartlı
        /// oyun, sığınak olayları kapalı, alarm artışı kapalı: kuşatma gelmez) yalnız komutlarla kartın bölgesine varır. Bulunulan bölge
        /// tamamlanır (baskın emri, <see cref="RaidChainFixture.Win"/>, vardiya kapanışı), bekleyen sunucu ödülü seçilir, vardiya kapanır;
        /// sınırdan hedef, hedef sınırda değilse hedefe en az bağlantıyla (<see cref="Simulation.Links"/>) yaklaşan bölge seçilir. Varınca
        /// bölgenin ilk sektörüne baskın emri; kanadın tek odası (saldırı odası) açılmaya hazır.
        /// </summary>
        public static Simulation PlaceFixture(Spec s)
        {
            var config = AssetDatabase.LoadAssetAtPath<BalanceConfig>(ProductionFixtures.BalancePath);
            if (config == null) throw new InvalidOperationException("BalanceConfig yok: " + ProductionFixtures.BalancePath);
            var b = config.CreateRuntimeCopy();
            b.planningBoardEnabled = true;
            b.shelterEventsEnabled = false;
            b.liberationAlarmPerShift = 0;
            var sim = Simulation.NewGame(Seed, b);
            for (int guard = 0; ; guard++)
            {
                if (guard > 2 * GameData.Regions.Length) throw new InvalidOperationException(s.Card + ": " + s.Region + " bölgesine varılamadı");
                var lib = sim.S.Liberation;
                if (lib.CurrentRegion == s.Region && !sim.LiberationRegion(s.Region).Completed) break;
                if (sim.LiberationRegion(lib.CurrentRegion).Completed)
                {
                    var frontier = sim.LiberationFrontier.ToList();
                    if (frontier.Count == 0) throw new InvalidOperationException(s.Card + ": sınır boş");
                    string pick = frontier.Contains(s.Region) ? s.Region : frontier.OrderBy(r => Hops(sim, r, s.Region)).First();
                    Ok(sim.SelectLiberationRegion(pick), s.Card + " bölge seçimi " + pick);
                    continue;
                }
                string region = lib.CurrentRegion;
                for (int g = 0; g < 6 && !sim.LiberationRegion(region).Completed; g++)
                {
                    var sector = sim.NextLiberationSector(region);
                    Ok(sim.StartLiberationRaid(sector.Id), s.Card + " baskın emri " + sector.Id);
                    RaidChainFixture.Win(sim);
                    if (sim.LiberationRegion(region).Completed) break;
                    Ok(sim.PrintShift(), s.Card + " fiş");
                    Ok(sim.FileShift(sim.Board.ReceiptId), s.Card + " kapanış");
                }
                if (!sim.LiberationRegion(region).Completed) throw new InvalidOperationException(s.Card + ": " + region + " tamamlanmadı");
                RaidChainFixture.ChooseReward(sim);
                Ok(sim.PrintShift(), s.Card + " fiş");
                Ok(sim.FileShift(sim.Board.ReceiptId), s.Card + " kapanış");
            }
            var first = sim.NextLiberationSector(s.Region);
            Ok(sim.StartLiberationRaid(first.Id), s.Card + " baskın emri " + first.Id);
            OpenSingleRoom(sim, s.Card);
            return sim;
        }

        /// <summary>İki bölge arasındaki en az bağlantı sayısı (<see cref="Simulation.Links"/>; bağlantı yoksa int.MaxValue).</summary>
        static int Hops(Simulation sim, string from, string to)
        {
            var dist = new Dictionary<string, int> { [from] = 0 };
            var queue = new Queue<string>();
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                var at = queue.Dequeue();
                if (at == to) return dist[at];
                foreach (var l in sim.Links)
                {
                    string next = l.A == at ? l.B : l.B == at ? l.A : null;
                    if (next == null || dist.ContainsKey(next)) continue;
                    dist[next] = dist[at] + 1;
                    queue.Enqueue(next);
                }
            }
            return int.MaxValue;
        }

        /// <summary>Yeni harekât (tohum <see cref="Seed"/>, oyunun dengesi), VERITY'nin ilk sektörüne baskın emri; kanadın tek odası (saldırı
        /// odası, <see cref="FacilityMaps.AttackIndex"/>) açılmaya hazır. Oda yürütülmez.</summary>
        static Simulation AttackFixture(Spec s)
        {
            var sim = ProductionFixtures.NewSimulation(Seed);
            string region = sim.S.Liberation.CurrentRegion;
            if (region != s.Region) throw new InvalidOperationException(s.Card + ": harekât " + region + "'de başladı, beklenen " + s.Region);
            var sector = sim.NextLiberationSector(region);
            Ok(sim.StartLiberationRaid(sector.Id), s.Card + " baskın emri " + sector.Id);
            OpenSingleRoom(sim, s.Card);
            return sim;
        }

        /// <summary>Zincirin tek adımı kanadın saldırı odasının gidişi olmalı (Ek 5 tek oda; savunmada da, Ek5-S8 a).</summary>
        static void OpenSingleRoom(Simulation sim, string card)
        {
            var step = sim.RaidRoom ?? throw new InvalidOperationException(card + ": baskının odası yok");
            if (step.Room != FacilityMaps.AttackIndex)
                throw new InvalidOperationException(card + ": sıradaki oda " + step.Room + ", beklenen tek oda " + FacilityMaps.AttackIndex);
        }

        static List<Baskin.Unit> Standing(Baskin.BState B) =>
            B.Units.Where(u => Baskin.IsSpecialist(u) && Baskin.OnBoard(u)).OrderBy(u => u.Slot).ToList();

        /// <summary>
        /// R10'un fikstürü (FacilitySiegeDeskKit'in yolu, editör eşi): VERITY'nin ilk bölgesi kazanılır (vardiya kapanışlarıyla, alarm
        /// artışı kapalı), sunucu ödülü seçilir, HEADWATER'ın ilk sektörü alınır, alarm eşiğe çekilip vardiya kapanınca sektör kuşatılır;
        /// <c>DefendSector</c> (siege_defend). Ek5-S8 (a): savunma tek odadır, oda ilerletilmez (Ek 4'ün iki İÇERİ ÇEKİL'i kalktı); kanadın
        /// tek odası (saha rölesi) açılmaya hazırdır.
        /// </summary>
        static Simulation DefenseFixture()
        {
            var config = AssetDatabase.LoadAssetAtPath<BalanceConfig>(ProductionFixtures.BalancePath);
            if (config == null) throw new InvalidOperationException("BalanceConfig yok: " + ProductionFixtures.BalancePath);
            var b = config.CreateRuntimeCopy();
            b.planningBoardEnabled = true;
            b.shelterEventsEnabled = false;
            double threshold = b.liberationAlarmThreshold;
            b.liberationAlarmPerShift = 0;
            var sim = Simulation.NewGame(Seed, b);
            string first = sim.S.Liberation.CurrentRegion;
            for (int g = 0; g < 6; g++)
            {
                var sector = sim.NextLiberationSector(first);
                Ok(sim.StartLiberationRaid(sector.Id), "R10 baskın emri " + sector.Id);
                RaidChainFixture.Win(sim);
                if (sim.LiberationRegion(first).Completed) break;
                Ok(sim.PrintShift(), "R10 fiş");
                Ok(sim.FileShift(sim.Board.ReceiptId), "R10 kapanış");
            }
            RaidChainFixture.ChooseReward(sim);
            Ok(sim.PrintShift(), "R10 fiş");
            Ok(sim.FileShift(sim.Board.ReceiptId), "R10 kapanış");
            Ok(sim.SelectLiberationRegion(DefenseRegion), "R10 bölge seçimi");
            var held = sim.NextLiberationSector(DefenseRegion);
            Ok(sim.StartLiberationRaid(held.Id), "R10 baskın emri " + held.Id);
            RaidChainFixture.Win(sim);
            sim.B.liberationAlarmPerShift = threshold;
            Ok(sim.PrintShift(), "R10 fiş");
            Ok(sim.FileShift(sim.Board.ReceiptId), "R10 kapanış");
            if (sim.PendingSiege == null) throw new InvalidOperationException("R10: kuşatma yok");
            Ok(sim.DefendSector(), "R10 savunma");
            OpenSingleRoom(sim, "R10");
            return sim;
        }

        // ---------------------------------------------------------------- yerleşim

        /// <summary>Yükleyicinin denetimi: yazamadığı (Hard, 0 olmalı), Core'un verdiği farklar (Data, sınıflarıyla), tutanlar (Ok).</summary>
        public sealed class Report
        {
            public readonly string Card;
            public string Header = "";
            public readonly List<string> Hard = new List<string>(), Data = new List<string>(), Ok = new List<string>();
            /// <summary><see cref="Data"/>'nın satır satır sınıfı (Rev6-S37, Ek4-S153, Ek5-V36, Ek5-V42, Ek4-V160, Ek4-V174, Ek5-V12).</summary>
            public readonly List<string> DataClass = new List<string>();
            public Report(string card) { Card = card; }
            /// <summary>Veri farkı: satır ve sınıfı (satırın sonunda köşeli ayraçla).</summary>
            public void AddData(string cls, string line) { Data.Add(line + " [" + cls + "]"); DataClass.Add(cls); }
            /// <summary>Veri farklarının sınıf sayımı ("Rev6-S37 ×2, Ek5-V36 ×1"); yoksa "—".</summary>
            public string Classes => DataClass.Count == 0 ? "—" : string.Join(", ", DataClass.GroupBy(c => c).Select(g => g.Key + " ×" + g.Count()));
            public string Summary => Card + ": " + (Hard.Count == 0 ? "yerleşim tamam" : Hard.Count + " SAPMA") + " · " + Data.Count + " veri farkı (" + Classes + ") · " + Ok.Count + " tutan";
            public string Text
            {
                get
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("## " + Header);
                    foreach (var l in Hard) sb.AppendLine("  SAPMA " + l);
                    foreach (var l in Data) sb.AppendLine("  veri  " + l);
                    foreach (var l in Ok) sb.AppendLine("  tamam " + l);
                    return sb.ToString();
                }
            }
        }

        /// <summary>Kare adı (tasarımın <c>sq</c>'su: A..H, 8..1; öneksiz).</summary>
        public static string Sq(int x, int y) => RaidBoard3D.CellName(x, y);
        static string Sq((int U, int V) p) => Sq(p.U, p.V);
        static string Sqs(IEnumerable<(int U, int V)> ps) => string.Join(" ", ps.Select(Sq));

        /// <summary>
        /// Odanın tahtasını kartın tasarımına göre yazar (kasa açılmadan önceki hâl; açık kasa <see cref="Settle"/>'da, tahta kurulduktan
        /// sonra). Kareler sıfırlanır (zemin, kapı bayrağı kalır; menfez, kepenk, büyük sandık ve şart bayrakları kalkar: tasarımda yoklar,
        /// Ek5-S71 b), duvar, kablo ve nesneler yazılır; makineler, köpek ve aygıtlar kalkar, tasarımın makineleri yeni kimliklerle konur;
        /// uzmanlar tasarımın karesine, canı tasarımın eksiğiyle (Max − (tasarım Max − can)); "oynadı" uzmanın hareketi ve eylemi biter.
        /// </summary>
        public static void Lay(Baskin.BState B, Spec s, Report r = null)
        {
            if (B?.Room == null) throw new InvalidOperationException(s.Card + ": tesis odası yok");
            // Core nesnelerinin canları (türün ilk örneği) ve odanın hedef türü, sıfırlamadan önce
            var core = new Dictionary<string, Baskin.Obj>();
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (B.Cells[y, x].O is Baskin.Obj o && !core.ContainsKey(o.K)) core[o.K] = o.Clone();
            var target = Baskin.TargetsLeft(B).Select(t => t.O).FirstOrDefault();
            int vents = 0, shutters = 0;
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                {
                    if (B.Cells[y, x].Vent != 0) vents++;
                    if (B.Cells[y, x].Shutter) shutters++;
                    B.Cells[y, x] = new Baskin.Cell { T = "floor", Door = B.Cells[y, x].Door };
                }
            if (vents + shutters > 0)
                r?.Ok.Add("odanın menfezi (" + vents + " kare) ve iç kepengi (" + shutters + " kare) kalktı: tasarımda yok (Ek5-S71 b; kare = tasarım)");
            B.Rubble.Clear();
            B.Hist.Clear();
            B.FxList.Clear();
            // Bölge olayı (VERITY odalarında söndürme bulutu) fikstürde kapanır: alanı ve memeleri odanın planından gelir, o kareler
            // yukarıda tasarımın yerleşimiyle yeniden yazıldı; tasarımın R kareleri bölge kuralını çizmez (Ek4-V174; kural değişmez).
            // Yer kartında (Ek5-G8a) evre aşağıda durumdan yeniden yazılır (LayEvent)
            string roomEvent = B.Ev?.Id;
            if (B.Ev != null && !s.Place) r?.AddData(EventOff, "bölge olayı " + B.Ev.Id + " kapatıldı: oyunda odanın kuralı, tasarımın karesi çizmez (fikstür)");
            B.Ev = null;
            B.CargoX = B.CargoY = -1;
            B.HoldId = 0; B.HoldX = B.HoldY = -1;
            foreach (var w in s.Walls) Baskin.CellAt(B, w.U, w.V).T = "wall";
            foreach (var c in s.Cables) Baskin.CellAt(B, c.U, c.V).T = "cable";
            foreach (var it in s.Items)
            {
                Baskin.Obj o;
                if (it.Design == "crate") o = target != null ? target.Clone() : new Baskin.Obj { K = "node", Hp = FallbackHp["node"], Max = FallbackHp["node"] };
                else
                {
                    string k = KindOf(it.Design);
                    int max = core.TryGetValue(k, out var co) ? co.Max : Baskin.IsDevice(k) ? DeviceMax(k) : k == "hurda" ? Math.Max(1, B.Moves?.ScrapHp ?? FallbackHp[k]) : FallbackHp[k];
                    // Ek5-G8b: hurda makinenin kalıntısıdır (Core: MachineObject, MachineBuilt)
                    o = new Baskin.Obj { K = k, Hp = max, Max = max, MachineBuilt = k == "hurda" };
                    if (it.Design == "relay" && s.RelayMax > 0) o.Hp = Math.Max(1, max - (s.RelayMax - s.RelayHp));
                }
                if (it.Design == "crate") { o.Hp = o.Max; }
                Baskin.CellAt(B, it.U, it.V).O = o;
                if (Baskin.CellAt(B, it.U, it.V).Door != 0) r?.Hard.Add("nesne kapı karesinde: " + o.K + " " + Sq(it.U, it.V));
            }
            if (s.Place) LayEvent(B, s, roomEvent, r);

            // Birimler: uzmanlar kalır, öbürleri (makine, köpek, aygıt, tutsak) kalkar
            var specialists = B.Units.Where(Baskin.IsSpecialist).ToList();
            B.Units.RemoveAll(u => !Baskin.IsSpecialist(u));
            foreach (var m in s.Team)
            {
                var u = specialists.FirstOrDefault(x => Is(x, m.Letter))
                        ?? throw new InvalidOperationException(s.Card + ": kadroda " + m.Letter + " yok");
                u.X = m.U; u.Y = m.V;
                u.Dead = u.Out = u.Locked = u.Frozen = u.Cab = u.Breath = false;
                u.Hp = Math.Max(1, u.Max - (m.Max - m.Hp));
                u.Moved = m.Moved; u.Acted = m.Acted;
                // Ek5-G8a: makinenin kilidi (A7'nin KİLİTLİ damgası); Core'da kilitli uzmanın hareketi tur başında biter (Moved)
                u.Locked = m.Locked;
            }
            var load = s.Team.FirstOrDefault(m => m.Load);
            int loadId = load == null ? 0 : specialists.First(x => Is(x, load.Letter)).Id;
            B.Carrier = s.CrateOpen ? 0 : loadId;
            if (s.Dog.HasValue)
            {
                var dog = s.Dog.Value;
                int hp = B.Moves?.DogHp ?? Baskin.UnitTypes["kopek"].Hp;
                B.Units.Add(new Baskin.Unit
                {
                    Id = B.NextId++, Type = "kopek", Side = 'p', Class = Baskin.ClassDog, Owner = 0, X = dog.U, Y = dog.V, Hp = hp, Max = hp,
                });
            }
            var made = new List<(Baskin.Unit Unit, Machine Design)>();
            foreach (var m in s.Machines)
            {
                string type = TypeOf(m.Design, B);
                var T = Baskin.UnitTypes[type];
                int max = T.Hp + B.EnemyHp;
                var u = new Baskin.Unit
                {
                    Id = B.NextId++, Type = type, Side = 'e', X = m.U, Y = m.V, Max = max, Hp = Math.Max(1, max - (m.Max - m.Hp)), Armor = T.Armor,
                    Order = m.Order,
                };
                B.Units.Add(u);
                made.Add((u, m));
                if (type != Map(m.Design))
                {
                    bool headwater = m.Design == "mortar" && s.Defense;
                    r?.AddData(headwater ? HeadwaterMortar : MachineSwap, "makine #" + m.Order + " " + Sq(m.U, m.V) + ": tasarımın " + m.Design + "'ı → " + type
                        + (m.Design == "mortar" ? " (bölgenin imza makinesi; tahtanın imzası " + (B.Signature ?? "yok") + ")" : ""));
                }
            }
            // Saldırı niyeti: Core'un hedef kuralıyla (Baskin.Intents) tasarımın hedefine en yakın yön; yürüme ve niyetsiz makinede yok (Ek5-S23)
            foreach (var (u, m) in made)
            {
                if (m.ToU < 0) u.Intent = null;
                else Aim(B, u, m.ToU, m.ToV, s.Place);
            }

            B.Spawns.Clear();
            foreach (var p in s.Rings) B.Spawns.Add(new Baskin.Pt(p.U, p.V));
            B.Turn = Math.Max(s.DesignTurn, 1);
            B.Phase = "player";
            B.Escape = s.Escape;
            // Ek5-G8a: kırağının buzu bu tur (Core: FrostUntil ≥ Turn; kırağı geçen evrede bastı)
            foreach (var p in s.Frost) Baskin.CellAt(B, p.U, p.V).FrostUntil = B.Turn;
            // Savunma: gelmiş dalganın bekleyenleri (GELDİ makineleri) düşer; sıradaki dalganın ilk ikisi gelecek tur gelir (GELİYOR · +1 TUR)
            if (s.Defense)
            {
                B.Incoming.RemoveAll(i => i.Arrive <= B.Turn);
                for (int k = 0; k < s.Incoming.Count && k < B.Incoming.Count; k++) B.Incoming[k].Arrive = B.Turn + 1;
            }
        }

        /// <summary>Makineye, hedefi kareye en yakın düşen yönde (Core'un hedef kuralı) saldırı niyeti verir; eşitlikte yön sırasının ilki
        /// (K, D, G, B). <paramref name="lean"/> (Ek5-G8a, yalnız yer kartları; R kartlarının niyetleri ve kareleri değişmesin diye): eşitlikte
        /// tasarımın hedefine bakan yön (yön vektörüyle makineden hedefe vektörün açısı küçük olan; farkı 1'den küçük, sırayı bozmaz).</summary>
        static void Aim(Baskin.BState B, Baskin.Unit u, int x, int y, bool lean = false)
        {
            string kind = Baskin.UnitTypes[u.Type].Kinds[0];
            int bestDir = 0;
            double best = double.MaxValue;
            double tx = x - u.X, ty = y - u.Y, len = Math.Sqrt(tx * tx + ty * ty);
            for (int d = 0; d < 4; d++)
            {
                u.Intent = new Baskin.Intent { Kind = kind, Dir = d };
                var v = Baskin.Intents(B).FirstOrDefault(i => i.Unit == u.Id);
                int score = v == null || !v.HasTarget ? 1000 : Math.Abs(v.TargetX - x) + Math.Abs(v.TargetY - y) + (v.TargetNone ? 100 : 0);
                double facing = len > 0 ? (Baskin.Dirs[d][0] * tx + Baskin.Dirs[d][1] * ty) / len : 0;
                double total = score + (lean ? 0.001 * (1 - facing) : 0);
                if (total < best) { best = total; bestDir = d; }
            }
            u.Intent = new Baskin.Intent { Kind = kind, Dir = bestDir };
        }

        /// <summary>Tasarımın adı, ikamesiz (Rev6-S37 notu için): tasarımın makinesinin Core'daki karşılığı; karşılığı olmayan (kaldırıcı, kızgın
        /// robot) kendi adıyla kalır, ikame veri farkı yazılır.</summary>
        static string Map(string design) => design switch
        {
            "robot" => "bakim", "drone" => "dron", "mortar" => "havan",
            "flamer" => "alev", "bomber" => "bomba", "shieldDrone" => "kalkan", "locker2" => "kilit", "frostDrone" => "kirag", "armorDrone" => "zdron",
            "copier" => "cogalt", "buffer" => "tampon", "anchorBot" => "capa", "assembler" => "montaj",
            _ => design,
        };

        /// <summary>
        /// Ek5-G8a: yer kartının şart evresi durumdan (<see cref="Baskin.EvState"/>: kimlik, iki yer ve kip, bulut alanları, fitiller) ve kare
        /// bayrakları (oluk, su, soğuk koridor, dolu bulut; istifte konteyner Shelf bayraklı duvar, iniş yeri Shelf bayraklı zemin). Odanın planının
        /// olayı kartın olayıyla aynıysa yalnız yeri yeniden yazılır; değilse veri farkı. RNG yok, Core'un kuralı değişmez.
        /// </summary>
        static void LayEvent(Baskin.BState B, Spec s, string roomEvent, Report r)
        {
            var ev = new Baskin.EvState { Id = s.Event, Mode = s.Mode };
            if (s.P is (int pu, int pv)) ev.P = new Baskin.Pt(pu, pv);
            if (s.Q is (int qu, int qv)) ev.Q = new Baskin.Pt(qu, qv);
            ev.Area.AddRange(s.Area.Select(p => new Baskin.Pt(p.U, p.V)));
            ev.Area2.AddRange(s.Area2.Select(p => new Baskin.Pt(p.U, p.V)));
            foreach (var f in s.Fuses) ev.Fuses.Add(new Baskin.Fuse { X = f.U, Y = f.V, Due = f.Due });
            foreach (var p in s.Melt) Baskin.CellAt(B, p.U, p.V).Melt = true;
            foreach (var p in s.Flood) Baskin.CellAt(B, p.U, p.V).Flood = true;
            foreach (var p in s.Cold) Baskin.CellAt(B, p.U, p.V).Cold = true;
            foreach (var p in s.Cloud) Baskin.CellAt(B, p.U, p.V).Cloud = true;
            // Ek5-G8b: yürüyen yolun bantları (okun yönü + 1)
            foreach (var b in s.Belts) Baskin.CellAt(B, b.U, b.V).Belt = b.Dir + 1;
            if (s.Event == "istif" && s.P.HasValue && s.Q.HasValue)
            {
                var box = s.Mode == 0 ? s.P.Value : s.Q.Value;
                var land = s.Mode == 0 ? s.Q.Value : s.P.Value;
                var c = Baskin.CellAt(B, box.U, box.V);
                c.T = "wall"; c.Shelf = true;
                Baskin.CellAt(B, land.U, land.V).Shelf = true;
            }
            B.Ev = ev;
            if (roomEvent == s.Event) r?.Ok.Add("şart evresi " + s.Event + ": odanın olayı, yeri kartın durumundan");
            else r?.AddData(FixtureDiff, "odanın olayı " + (roomEvent ?? "yok") + ", kartın olayı " + s.Event + " (evre kartın durumundan yazıldı)");
        }

        /// <summary>Tahta kurulduktan sonraki durum (R06–R09): kasa alınır, yük Walter'da, kaçış (kapı ÇIKIŞ; sunumda açık kasa modeli kalır).</summary>
        public static void Settle(Baskin.BState B, Spec s)
        {
            // Ek5-G8a: tasarımın külü (A2 G4) yanmış yığındır: yığın ve fitili kalkar (EndLumber'ın sonucu), sunum yerinde kül izi bırakır
            foreach (var it in s.Items.Where(i => i.Design == "ash"))
            {
                if (Baskin.CellAt(B, it.U, it.V).O?.K == "kereste") Baskin.CellAt(B, it.U, it.V).O = null;
                B.Ev?.Fuses.RemoveAll(f => f.X == it.U && f.Y == it.V);
            }
            if (!s.CrateOpen) return;
            foreach (var t in Baskin.TargetsLeft(B)) Baskin.CellAt(B, t.X, t.Y).O = null;
            var load = s.Team.FirstOrDefault(m => m.Load);
            var u = load == null ? null : B.Units.FirstOrDefault(x => Baskin.IsSpecialist(x) && Is(x, load.Letter));
            B.Carrier = u?.Id ?? 0;
            B.Escape = true;
        }

        // ---------------------------------------------------------------- denetim

        /// <summary>
        /// Tahtayı kartın tasarımıyla karşılaştırır (kare adlarıyla). <paramref name="settled"/>: <see cref="Settle"/> uygulandı (R06–R09'da kasa
        /// boş, yük Walter'da).
        /// </summary>
        public static Report Check(Baskin.BState B, Spec s, bool settled, Report r = null)
        {
            r ??= new Report(s.Card);
            var room = B?.Room;
            if (room == null) { r.Hard.Add("tesis odası yok"); return r; }
            r.Header = s.Card + " · " + room.Id + " · " + room.NameKey + " · oda " + room.Index + (Baskin.IsAttackRoom(B) ? " (saldırı odası)" : "")
                       + (Baskin.IsDefense(B) ? " savunma" : "") + " · tur " + B.Turn + " · tohum " + B.Params?.MapSeed
                       + " · kapı " + Sqs(room.West.Select(p => (p.X, p.Y)));
            void Expect(bool ok, string good, string bad) { if (ok) r.Ok.Add(good); else r.Hard.Add(bad); }
            Expect(Baskin.IsAttackRoom(B) && room.Index == FacilityMaps.AttackIndex, "tek oda: kanadın saldırı odası (" + room.Index + ")",
                "oda " + room.Index + " saldırı odası değil (beklenen " + FacilityMaps.AttackIndex + ")");
            Expect(Baskin.IsDefense(B) == s.Defense, s.Defense ? "savunma tahtası" : "saldırı tahtası", "savunma " + Baskin.IsDefense(B));
            Expect(B.Params?.Region == s.Region, "bölge " + s.Region, "bölge " + B.Params?.Region + ", beklenen " + s.Region);

            void Cells(string what, IEnumerable<(int U, int V)> design, Func<Baskin.Cell, bool> has)
            {
                var want = new HashSet<(int, int)>(design.Select(p => (p.U, p.V)));
                var got = new HashSet<(int, int)>();
                for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (has(B.Cells[y, x])) got.Add((x, y));
                var missing = want.Where(p => !got.Contains(p)).ToList();
                var extra = got.Where(p => !want.Contains(p)).ToList();
                if (missing.Count == 0 && extra.Count == 0) r.Ok.Add(what + " " + want.Count + " kare: " + Sqs(want.OrderBy(p => p.Item2).ThenBy(p => p.Item1).Select(p => (p.Item1, p.Item2))));
                if (missing.Count > 0) r.Hard.Add(what + " eksik: " + Sqs(missing.Select(p => (p.Item1, p.Item2))));
                if (extra.Count > 0) r.Hard.Add(what + " fazla: " + Sqs(extra.Select(p => (p.Item1, p.Item2))));
            }
            // Yer kartında istifin konteyneri Shelf bayraklı duvardır (Core'un istif kuralı): duvar sayımına girmez, ayrı denetlenir
            Func<Baskin.Cell, bool> wall = s.Place ? c => c.T == "wall" && !c.Shelf : c => c.T == "wall";
            Cells("duvar", s.Walls, wall);
            Cells("kablo", s.Cables, c => c.T == "cable");
            Cells("menfez", Enumerable.Empty<(int, int)>(), c => c.Vent != 0);
            Cells("kepenk", Enumerable.Empty<(int, int)>(), c => c.Shutter);
            // Köprü: bitişik iki duvar (veri bloğunun köprüsü; sunum kitin köprüsüyle çizer)
            int bridges = 0;
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (wall(B.Cells[y, x]))
                    {
                        if (x + 1 < Baskin.N && wall(B.Cells[y, x + 1])) bridges++;
                        if (y + 1 < Baskin.N && wall(B.Cells[y + 1, x])) bridges++;
                    }
            Expect(bridges == Bridges(s), "köprü " + bridges + " (bitişik duvar çifti)", "köprü " + bridges + ", tasarım " + Bridges(s));
            if (s.Place)
            {
                // Yer kartı (Ek5-G8a): tasarım yalnız açık köprüleri çizer (bx, bz); duvar2 kitin ayrık bloğudur (kartın giydirmesi, SetCardTiles)
                foreach (var (a, b) in s.Bridges)
                    Expect(wall(B.Cells[a.V, a.U]) && wall(B.Cells[b.V, b.U]), "tasarımın köprüsü " + Sq(a) + "–" + Sq(b),
                        "tasarımın köprüsü " + Sq(a) + "–" + Sq(b) + ": iki ucu duvar değil");
                r.Ok.Add("tasarımın köprüsü " + s.Bridges.Count + ", öbür bitişik duvar çiftleri köprüsüz (kartın giydirmesi) · duvar2 " + s.Wall2.Count
                    + (s.Wall2.Count > 0 ? ": " + Sqs(s.Wall2) : ""));
                if (s.Wall3.Count > 0) r.AddData(Wall3Model, "duvar3 " + Sqs(s.Wall3) + ": kitte yuvası yok, kartın modeli (Rev3Raid/Wall3_sea, yaw 0; G2b devri)");
            }

            // Nesneler
            var expect = new Dictionary<(int, int), Item>();
            foreach (var it in s.Items) if (!(it.Design == "crate" && s.CrateOpen && settled) && !(it.Design == "ash" && settled)) expect[(it.U, it.V)] = it;
            int objects = 0;
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                {
                    var o = B.Cells[y, x].O;
                    if (o == null) continue;
                    if (!expect.TryGetValue((x, y), out var it)) { r.Hard.Add("fazla nesne " + o.K + " " + Sq(x, y)); continue; }
                    bool same = it.Design == "crate" ? Baskin.IsTarget(o.K) : KindOf(it.Design) == o.K;
                    if (!same) { r.Hard.Add("nesne " + Sq(x, y) + ": " + o.K + ", beklenen " + it.Design); continue; }
                    objects++;
                    if (it.Design == "relay" && s.RelayMax > 0)
                    {
                        Expect(o.Max - o.Hp == s.RelayMax - s.RelayHp, "telsiz istasyonu " + Sq(x, y) + " " + o.Hp + "/" + o.Max + " (tasarım " + s.RelayHp + "/" + s.RelayMax + ")",
                            "telsiz istasyonu " + o.Hp + "/" + o.Max + ", tasarım " + s.RelayHp + "/" + s.RelayMax);
                        r.AddData(FixtureDiff, "telsiz istasyonu tek kare " + Sq(x, y) + ", tasarımda 2 × 2 (Rev6-S38)");
                    }
                    if (Baskin.IsDevice(o.K) && s.DeviceMax > 0)
                    {
                        if (o.Hp == s.DeviceHp && o.Max == s.DeviceMax) r.Ok.Add("donanım " + o.K + " " + Sq(x, y) + " can " + o.Hp + "/" + o.Max);
                        else r.AddData(FixtureDiff, "donanım " + o.K + " " + Sq(x, y) + " can " + o.Hp + "/" + o.Max + ", tasarımın görev formu " + s.DeviceHp + "/" + s.DeviceMax + " (dengenin canı)");
                    }
                }
            foreach (var kv in expect) if (B.Cells[kv.Key.Item2, kv.Key.Item1].O == null) r.Hard.Add("eksik nesne " + kv.Value.Design + " " + Sq(kv.Key.Item1, kv.Key.Item2));
            if (objects == expect.Count) r.Ok.Add("nesne " + objects + ": " + string.Join(" ", expect.Select(kv => kv.Value.Design + " " + Sq(kv.Key.Item1, kv.Key.Item2))));
            if (s.CrateOpen && settled) Expect(Baskin.TargetsLeft(B).Count == 0, "kasa açık (hedef yok)", "kasa kapalı");

            // Ekip
            foreach (var m in s.Team)
            {
                var u = B.Units.FirstOrDefault(x => Baskin.IsSpecialist(x) && Is(x, m.Letter));
                if (u == null) { r.Hard.Add("uzman yok: " + m.Letter); continue; }
                string who = (u.PersonName ?? m.Letter.ToString()) + " " + Sq(m.U, m.V);
                Expect(Baskin.OnBoard(u) && u.X == m.U && u.Y == m.V, who, who + ": tahtada " + Sq(u.X, u.Y) + (Baskin.OnBoard(u) ? "" : " (tahtada değil)"));
                Expect(u.Max - u.Hp == m.Max - m.Hp, who + " can " + u.Hp + "/" + u.Max + " (tasarım " + m.Hp + "/" + m.Max + ")", who + " can " + u.Hp + "/" + u.Max + ", tasarım " + m.Hp + "/" + m.Max);
                Expect(u.Moved == m.Moved && u.Acted == m.Acted, who + " hareket " + (u.Moved ? "kullanıldı" : "var") + ", yetenek " + (u.Acted ? "kullanıldı" : "var"),
                    who + " hareket/yetenek " + u.Moved + "/" + u.Acted + ", tasarım " + m.Moved + "/" + m.Acted);
                if (m.Played) Expect(u.Moved && u.Acted, who + " oynadı (Ek5-V16)", who + ": oynadı değil (hareket/yetenek " + u.Moved + "/" + u.Acted + ")");
                if (s.Place) Expect(u.Locked == m.Locked, who + (u.Locked ? " kilitli (KİLİTLİ)" : " kilitsiz"), who + " kilit " + u.Locked + ", tasarım " + m.Locked);
                if (m.Load && (!s.CrateOpen || settled)) Expect(B.Carrier == u.Id, who + " yükte", who + ": yük " + B.Carrier + "'de");
                // Kaçışta kapı karesinde duran uzman çıkmamıştır; tasarımın R08'i onu kapıda çizer (Ek5-V42). 22 Aralık 2026: oyunda da kapıya
                // basan kapıda durur, kartın Çık satırıyla (EnterGate) çıkar
                if (Baskin.IsFinalExit(B) && Baskin.OnBoard(u) && Baskin.IsGateTile(B, u.X, u.Y))
                    r.AddData(DoorMoment, who + " kapı karesinde, çıkmadı (Çık satırı bekliyor)");
            }
            if (!s.Team.Any(m => m.Load) || s.CrateOpen && !settled) Expect(B.Carrier == 0, "yük yok", "yük " + B.Carrier + "'de, tasarımda yok");
            var dogs = B.Units.Where(Baskin.IsDog).ToList();
            if (s.Dog.HasValue)
            {
                var dog = s.Dog.Value;
                Expect(dogs.Count == 1 && dogs[0].X == dog.U && dogs[0].Y == dog.V && Baskin.OnBoard(dogs[0]), "köpek " + Sq(dog),
                    "köpek " + Sqs(dogs.Select(d => (d.X, d.Y))) + ", tasarım " + Sq(dog));
            }
            else Expect(dogs.Count == 0, "köpek yok", "fazla köpek " + Sqs(dogs.Select(d => (d.X, d.Y))));

            // Makineler
            var intents = Baskin.Intents(B);
            var machines = B.Units.Where(u => u.Side == 'e' && Baskin.OnBoard(u)).ToList();
            foreach (var m in s.Machines)
            {
                var u = machines.FirstOrDefault(x => x.X == m.U && x.Y == m.V);
                string what = "#" + m.Order + " " + m.Design + " " + Sq(m.U, m.V);
                if (u == null) { r.Hard.Add("makine yok: " + what); continue; }
                machines.Remove(u);
                string type = TypeOf(m.Design, B);
                Expect(u.Type == type, what + " → " + type, what + ": tür " + u.Type + ", beklenen " + type);
                Expect(u.Max - u.Hp == m.Max - m.Hp, what + " can " + u.Hp + "/" + u.Max, what + " can " + u.Hp + "/" + u.Max + ", tasarım " + m.Hp + "/" + m.Max);
                Expect(u.Order == m.Order, what + " sıra " + u.Order, what + " sıra " + u.Order);
                var iv = intents.FirstOrDefault(i => i.Unit == u.Id);
                if (m.ToU < 0) Expect(u.Intent == null, what + " niyetsiz (yürür ya da beklemede; Ek5-S23)", what + ": niyet " + u.Intent?.Kind);
                else if (iv == null || !iv.HasTarget) r.Hard.Add(what + ": saldırı niyeti yok");
                else if (iv.TargetX == m.ToU && iv.TargetY == m.ToV) r.Ok.Add(what + " niyet " + iv.Kind + " → " + Sq(iv.TargetX, iv.TargetY));
                else r.AddData(IntentRule, what + " niyet " + iv.Kind + " → " + Sq(iv.TargetX, iv.TargetY) + (iv.TargetNone ? " (boş)" : "") + ", tasarım → " + Sq(m.ToU, m.ToV) + " (Core'un hedef kuralı)");
            }
            foreach (var u in machines) r.Hard.Add("fazla makine " + u.Type + " " + Sq(u.X, u.Y));
            // Makine evresi (Ek5-V16): sıradaki makine niyet sırasının ilki (EMRİ İLET'te ilk oynayan); oynamışlar ondan önce gelir ve niyetsizdir
            var active = s.Machines.FirstOrDefault(m => m.Active);
            if (active != null)
            {
                var first = intents.OrderBy(i => i.Order).FirstOrDefault();
                Expect(first != null && first.Order == active.Order, "sırada #" + active.Order + " (niyet sırasının ilki; makine evresi kare adımında)",
                    "sırada #" + active.Order + ", niyet sırasının ilki #" + (first?.Order.ToString() ?? "yok"));
                foreach (var m in s.Machines.Where(m => m.Played))
                    Expect(m.Order < active.Order && m.ToU < 0, "oynadı #" + m.Order + " (sıradakinden önce, niyetsiz)", "oynadı #" + m.Order + " sıradakinden (#" + active.Order + ") sonra ya da niyetli");
            }

            // Bölge olayı ve işaretleri (bulut alanı, memeler): tasarımın kareleri çizmez (Ek4-V174)
            if (s.Place) CheckEvent(B, s, settled, r);
            else
            {
                var marks = Baskin.Hazards(B).Marks;
                Expect(B.Ev == null && marks.Count == 0, "bölge olayı ve işareti yok (Ek4-V174)",
                    "bölge olayı " + (B.Ev?.Id ?? "-") + " · işaret " + string.Join(" ", marks.Select(m => m.Kind + " " + Sq(m.X, m.Y))) + " (tasarımda yok)");
            }
            if (s.Armed.Row != null) CheckArmed(B, s, r);

            // Tur, kaçış, halkalar
            int turn = Math.Max(s.DesignTurn, 1);
            Expect(B.Turn == turn, "tur " + B.Turn, "tur " + B.Turn + ", beklenen " + turn);
            Expect(B.Escape == s.Escape, s.Escape ? "kaçış" : "kaçıştan önce", "kaçış " + B.Escape + ", beklenen " + s.Escape);
            // Ek5-G8b: evre (oyuncunun evresi; şartın bu turun sonunda işleyip işlemediği Core'un tur şeridinden, Baskin.Hazards.Next) ve
            // tasarımın tur şeridi (MI(turn, ev)): Core'un takvimi olan şartta kartın turunda ikisi uyuşmalı (sapma), sonraki turlardaki fark veri
            // farkı. Takvimsiz şart (Core'un şeridi boş: oluk, su, soğuk koridor, Katar, yürüyen yol, robot kol) hep açıktır; tasarım ona şerit
            // çizdiyse (A12) veri farkı
            {
                var hv = B.Ev == null ? null : Baskin.Hazards(B);
                string next = hv?.Next;
                var strip = hv == null ? new List<int>() : Enumerable.Range(1, s.Turns).Where(i => i < hv.Turns.Length && hv.Turns[i] != null).ToList();
                string phase = "evre " + B.Phase + " · tur " + B.Turn + (B.Ev == null ? " · şart yok"
                    : next != null ? " · bu tur sonunda " + next : strip.Count == 0 ? " · şartın takvimi yok (hep açık)" : " · şart bu tur sonunda işlemez")
                    + (strip.Count == 0 ? "" : " · Core'un şeridi " + string.Join(",", strip));
                Expect(B.Phase == "player", phase, phase + " (beklenen oyuncunun evresi)");
                if (s.EventTurns != null && hv != null && strip.Count == 0)
                    r.AddData(EventGap, "tur şeridi: tasarım " + string.Join(",", s.EventTurns) + ", Core'un şartı takvimsiz (hep açık; " + B.Ev.Id + " her tur işler, şeride olay yazmaz)");
                else if (s.EventTurns != null && hv != null)
                {
                    bool design = s.EventTurns.Contains(B.Turn);
                    Expect(design == (next != null), "evre: tasarımın şeridi bu tur " + (design ? "olaylı" : "olaysız") + ", Core'unki de",
                        "evre: tasarımın şeridi bu tur " + (design ? "olaylı" : "olaysız") + ", Core'un " + (next ?? "olaysız"));
                    var later = Enumerable.Range(B.Turn + 1, Math.Max(0, s.Turns - B.Turn)).Where(i => s.EventTurns.Contains(i) != strip.Contains(i)).ToList();
                    if (later.Count > 0) r.AddData(FixtureDiff, "tur şeridi: tasarım " + string.Join(",", s.EventTurns) + ", Core " + string.Join(",", strip) + " (sonraki turlar; Core'un takvimi)");
                }
            }
            var rings = B.Spawns.Select(p => (p.X, p.Y)).ToList();
            Expect(rings.Count == s.Rings.Count && s.Rings.All(p => rings.Contains((p.U, p.V))), "halka " + (rings.Count == 0 ? "yok" : Sqs(rings)),
                "halkalar " + Sqs(rings) + ", tasarım " + Sqs(s.Rings));
            if (s.Defense)
            {
                var tiles = FacilityDefenseRaidText.IncomingTiles(B).Select(p => (p.X, p.Y)).ToList();
                Expect(tiles.Count == s.Incoming.Count, "GELİYOR · +1 TUR " + tiles.Count + " kare: " + Sqs(tiles), "gelecek tur " + tiles.Count + " makine, tasarım " + s.Incoming.Count);
                if (!s.Incoming.All(p => tiles.Contains((p.U, p.V)))) r.AddData(FixtureDiff, "GELİYOR kareleri " + Sqs(tiles) + ", tasarım " + Sqs(s.Incoming) + " (Core'un geliş kuralı: kapıdan)");
                var waves = Baskin.DefenseWaves(B);
                r.AddData(FixtureDiff, "dalga takvimi: " + string.Join(", ", waves.Select(w => "dalga " + w.N + " tur " + w.Arrive + " (" + w.Count + ")")) + " (tasarımın \"dalga 2/4\"ü; S39: dalga n/3)");
            }

            // Kapı (Core'un planı): tek kapı D8/E8; kaçıştan önce kapı karesine basmak çıkarmaz (GateTiles boş), kaçışta GateTiles kapıdır (Ek5-S7 c)
            if (s.Gate.Count > 0)
            {
                var door = room.West.Select(p => (p.X, p.Y)).ToList();
                if (s.Gate.All(p => door.Contains((p.U, p.V))) && door.Count == s.Gate.Count) r.Ok.Add("tek kapı " + Sqs(door) + (B.Escape ? " (ÇIKIŞ)" : " (GİRİŞ)"));
                else r.AddData(DoorPlan, "kapı kareleri " + Sqs(door) + ", tasarım " + Sqs(s.Gate) + " (odanın planı)");
                var gates = Baskin.GateTiles(B).Select(p => (p.X, p.Y)).ToList();
                if (B.Escape) Expect(gates.Count == door.Count && gates.All(door.Contains), "kaçışta kapı tesisin çıkışı (GateTiles = kapı)", "kaçışta GateTiles " + Sqs(gates));
                else Expect(gates.Count == 0, "kaçıştan önce kapıya basmak çıkarmaz (GateTiles boş)", "kaçıştan önce GateTiles " + Sqs(gates));
            }
            return r;
        }

        /// <summary>
        /// Ek5-G8a: yer kartının şart evresi (kimlik, yerler, kip, bayraklar, fitiller) ve Core'un işaretleri (<see cref="Baskin.Hazards"/>):
        /// kartın beklediği her işaret Core'da olmalı (yoksa sapma); tasarımın çizip Core'un vermediği (<see cref="Spec.MarkGaps"/>) veri farkı;
        /// Core'un öbür işaretleri ve uyarıları tutan satırı.
        /// </summary>
        static void CheckEvent(Baskin.BState B, Spec s, bool settled, Report r)
        {
            void Expect(bool ok, string good, string bad) { if (ok) r.Ok.Add(good); else r.Hard.Add(bad); }
            var ev = B.Ev;
            if (ev == null || ev.Id != s.Event) { r.Hard.Add("şart evresi " + (ev?.Id ?? "yok") + ", beklenen " + s.Event); return; }
            r.Ok.Add("şart evresi " + ev.Id + " (" + Baskin.RegionEvents[ev.Id].Name + ")");
            if (s.P is (int pu, int pv)) Expect(ev.P.X == pu && ev.P.Y == pv, "P " + Sq(pu, pv), "P " + Sq(ev.P.X, ev.P.Y) + ", beklenen " + Sq(pu, pv));
            if (s.Q is (int qu, int qv)) Expect(ev.Q.X == qu && ev.Q.Y == qv, "Q " + Sq(qu, qv), "Q " + Sq(ev.Q.X, ev.Q.Y) + ", beklenen " + Sq(qu, qv));
            if (s.P.HasValue || s.Q.HasValue) Expect(ev.Mode == s.Mode, "kip " + ev.Mode, "kip " + ev.Mode + ", beklenen " + s.Mode);
            void Flag(string what, IEnumerable<(int U, int V)> design, Func<Baskin.Cell, bool> has)
            {
                var want = new HashSet<(int, int)>(design.Select(p => (p.U, p.V)));
                var got = new HashSet<(int, int)>();
                for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (has(B.Cells[y, x])) got.Add((x, y));
                if (want.Count == 0 && got.Count == 0) return;
                Expect(want.SetEquals(got), what + " " + want.Count + " kare: " + Sqs(want.OrderBy(p => p.Item2).ThenBy(p => p.Item1).Select(p => (p.Item1, p.Item2))),
                    what + " " + Sqs(got.Select(p => (p.Item1, p.Item2))) + ", tasarım " + Sqs(want.Select(p => (p.Item1, p.Item2))));
            }
            Flag("döküm oluğu", s.Melt, c => c.Melt);
            Flag("su", s.Flood, c => c.Flood);
            Flag("soğuk koridor", s.Cold, c => c.Cold);
            Flag("bulut", s.Cloud, c => c.Cloud);
            Flag("buz", s.Frost, c => c.FrostUntil >= B.Turn);
            // Ek5-G8b: bantlar (kare ve okun yönü)
            if (s.Belts.Count > 0 || Enumerable.Range(0, Baskin.N * Baskin.N).Any(k => B.Cells[k / Baskin.N, k % Baskin.N].Belt != 0))
            {
                var got = new List<(int, int, int)>();
                for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (B.Cells[y, x].Belt != 0) got.Add((x, y, B.Cells[y, x].Belt - 1));
                bool same = got.Count == s.Belts.Count && s.Belts.All(b => got.Contains((b.U, b.V, b.Dir)));
                string Text(IEnumerable<(int U, int V, int Dir)> bs) => string.Join(" ", bs.Select(b => Sq(b.U, b.V) + "kdgb"[b.Dir]));
                Expect(same, "bant " + s.Belts.Count + " kare: " + Text(s.Belts), "bant " + Text(got) + ", tasarım " + Text(s.Belts));
            }
            var fuses = s.Fuses.Where(f => !(settled && s.Items.Any(i => i.Design == "ash" && i.U == f.U && i.V == f.V))).ToList();
            if (fuses.Count > 0 || ev.Fuses.Count > 0)
                Expect(fuses.Count == ev.Fuses.Count && fuses.All(f => ev.Fuses.Any(x => x.X == f.U && x.Y == f.V && x.Due == f.Due)),
                    "fitil " + string.Join(" ", fuses.Select(f => Sq(f.U, f.V) + (f.Due == 0 ? " sönük" : " " + f.Due + ". tur"))),
                    "fitil " + string.Join(" ", ev.Fuses.Select(f => Sq(f.X, f.Y) + " " + f.Due)) + ", tasarım " + string.Join(" ", fuses.Select(f => Sq(f.U, f.V) + " " + f.Due)));

            var hv = Baskin.Hazards(B);
            var seen = new HashSet<Baskin.HazardMark>();
            foreach (var (kind, u, v) in s.Marks)
            {
                var m = hv.Marks.FirstOrDefault(x => x.Kind == kind && x.X == u && x.Y == v && !seen.Contains(x));
                if (m == null) { r.Hard.Add("işaret yok: " + kind + " " + Sq(u, v)); continue; }
                seen.Add(m);
            }
            if (s.Marks.Count > 0)
                r.Ok.Add("işaret " + s.Marks.Count + ": " + string.Join(", ", s.Marks.GroupBy(m => m.Kind).Select(g => g.Key + " " + Sqs(g.Select(m => (m.U, m.V))))));
            foreach (var g in s.MarkGaps.GroupBy(m => (m.Kind, m.Class, m.Note)))
            {
                var have = g.Where(m => hv.Marks.Any(x => x.Kind == m.Kind && x.X == m.U && x.Y == m.V)).ToList();
                if (have.Count == g.Count()) r.Ok.Add("işaret " + g.Key.Kind + " " + Sqs(g.Select(m => (m.U, m.V))) + " (Core veriyor)");
                else r.AddData(g.Key.Class, "işaret " + g.Key.Kind + " " + Sqs(g.Select(m => (m.U, m.V))) + " tasarımda var, Core'da yok: " + g.Key.Note);
                foreach (var m in have) seen.Add(hv.Marks.First(x => x.Kind == m.Kind && x.X == m.U && x.Y == m.V));
            }
            var rest = hv.Marks.Where(m => !seen.Contains(m)).ToList();
            if (rest.Count > 0)
                r.Ok.Add("Core'un öbür işaretleri: " + string.Join(", ", rest.Select(m => m.Kind + " " + Sq(m.X, m.Y) + (string.IsNullOrEmpty(m.Label) ? "" : " \"" + m.Label + "\""))));
            var labels = hv.Marks.Where(m => !string.IsNullOrEmpty(m.Label) && !rest.Contains(m)).ToList();
            if (labels.Count > 0) r.Ok.Add("etiket: " + string.Join(", ", labels.Select(m => m.Kind + " " + Sq(m.X, m.Y) + " \"" + m.Label + "\"")));
            foreach (var l in s.Lines)
            {
                var got = hv.Lines.FirstOrDefault(x => x.Kind == l.Kind && x.X == l.U && x.Y == l.V && x.X2 == l.U2 && x.Y2 == l.V2);
                Expect(got != null && got.Hit == l.Hit, "hat " + l.Kind + " " + Sq(l.U, l.V) + "→" + Sq(l.U2, l.V2) + (l.Hit ? " (çarpar)" : " (iter)"),
                    "hat " + l.Kind + " " + Sq(l.U, l.V) + "→" + Sq(l.U2, l.V2) + (got == null ? " yok" : " isabet " + got.Hit + ", beklenen " + l.Hit)
                    + " · Core: " + string.Join(" ", hv.Lines.Select(x => x.Kind + " " + Sq(x.X, x.Y) + "→" + Sq(x.X2, x.Y2))));
            }
            foreach (var l in s.LineGaps)
            {
                string what = "hat " + l.Kind + " " + Sq(l.U, l.V) + "→" + Sq(l.U2, l.V2);
                if (hv.Lines.Any(x => x.Kind == l.Kind && x.X == l.U && x.Y == l.V && x.X2 == l.U2 && x.Y2 == l.V2)) r.Ok.Add(what + " (Core veriyor)");
                else r.AddData(l.Class, what + " tasarımda var, Core'da yok: " + l.Note);
            }
            // Ek5-G8b: şart kenarları (Katar'ın açık kenarı, Yalpa'nın yatış kenarı)
            if (s.Edges.Count > 0)
            {
                var missing = s.Edges.Where(e => !hv.Edges.Any(x => x.Kind == e.Kind && x.X == e.U && x.Y == e.V)).ToList();
                var extra = hv.Edges.Where(x => !s.Edges.Any(e => x.Kind == e.Kind && x.X == e.U && x.Y == e.V)).ToList();
                Expect(missing.Count == 0, "kenar " + string.Join(", ", s.Edges.GroupBy(e => e.Kind).Select(g => g.Key + " " + g.Count() + " kare")),
                    "kenar eksik: " + string.Join(" ", missing.Select(e => e.Kind + " " + Sq(e.U, e.V))));
                if (extra.Count > 0) r.Ok.Add("Core'un öbür kenarları: " + string.Join(" ", extra.Select(x => x.Kind + " " + Sq(x.X, x.Y))));
            }
            else if (hv.Edges.Count > 0) r.Ok.Add("Core'un kenarları: " + string.Join(" ", hv.Edges.Select(x => x.Kind + " " + Sq(x.X, x.Y))));
            if (hv.Warnings.Count > 0)
                r.Ok.Add("uyarı: " + string.Join(", ", hv.Warnings.Select(w => "#" + w.Unit + " " + w.Text)));
            foreach (var h in s.Hurts)
            {
                var u = Baskin.UnitAt(B, h.U, h.V);
                var w = u == null ? null : hv.Warnings.FirstOrDefault(x => x.Unit == u.Id);
                int got = w?.Damage ?? 0;
                string what = "şart hasarı " + Sq(h.U, h.V) + (u == null ? "" : " (" + u.Type + ")");
                if (got == h.Damage) r.Ok.Add(what + " −" + got + (w != null && w.Down ? " · düşer" : ""));
                else if (h.Class != null) r.AddData(h.Class, what + " Core'da −" + got + ", tasarımda −" + h.Damage + ": " + h.Note);
                else r.Hard.Add(what + " Core'da −" + got + ", tasarımda −" + h.Damage);
            }
            // Ek5-G8a düzeltmesi: tasarımın "+1" kutusu (soğuk koridor). Sunumun koşulları (RaidBoard3D.SyncRuleDamage): koridor olayı, karede
            // soğuk, birimin hasarsız ve düşmeyen uyarısı, karesi bir niyetin vurduğu karelerde (DangerTiles; sunumun Danger kümesi)
            if (s.Boosts.Count > 0)
            {
                var intents = Baskin.Intents(B);
                var danger = new HashSet<int>(intents.SelectMany(RaidBoard3D.DangerTiles));
                foreach (var b in s.Boosts)
                {
                    var u = Baskin.UnitAt(B, b.U, b.V);
                    var w = u == null ? null : hv.Warnings.FirstOrDefault(x => x.Unit == u.Id);
                    bool cold = B.Cells[b.V, b.U].Cold, aimed = danger.Contains(b.V * Baskin.N + b.U);
                    string what = "kural kutusu +1 " + Sq(b.U, b.V) + (u == null ? "" : " (" + u.Type + ")");
                    string why = ev.Id != "koridor" ? "olay " + ev.Id : u == null ? "karede birim yok" : w == null ? "uyarı yok" : w.Damage > 0 || w.Down ? "uyarı −" + w.Damage + (w.Down ? ", düşer" : "")
                        : !cold ? "kare soğuk değil" : !aimed ? "niyetler bu kareyi vurmuyor (" + string.Join(", ", intents.Where(i => i.HasTarget && !i.TargetNone).Select(i => "#" + i.Unit + " " + i.Kind + " → " + Sq(i.TargetX, i.TargetY))) + ")" : null;
                    if (why == null) r.Ok.Add(what + ": soğuk karede, nişan alınmış");
                    else if (b.Class != null) r.AddData(b.Class, what + " tasarımda var, bizde yok: " + why + "; " + b.Note);
                    else r.Hard.Add(what + " yok: " + why);
                }
            }
        }

        /// <summary>
        /// Ek5-G8a düzeltmesi: tasarımda seçili uzmanın yeteneği kurulu (<see cref="Spec.Armed"/>). Yükleyici kurmaz (<see cref="ArmedGap"/>,
        /// veri farkı); Core'da kurulabilir olmalı (seçili uzman tahtada ve <see cref="Baskin.CanAct"/>; köprünün <c>Arm</c>'ı aynı koşula bakar),
        /// değilse sapma.
        /// </summary>
        static void CheckArmed(Baskin.BState B, Spec s, Report r)
        {
            var u = B.Units.FirstOrDefault(x => Baskin.IsSpecialist(x) && Baskin.OnBoard(x) && Is(x, s.Selected));
            string who = u == null ? s.Selected.ToString() : (u.PersonName ?? s.Selected.ToString()) + " " + Sq(u.X, u.Y);
            if (u == null || !Baskin.CanAct(B, u)) { r.Hard.Add("kurulu yetenek \"" + s.Armed.Row + "\": " + who + (u == null ? " tahtada seçili değil" : " eylem yapamaz")); return; }
            r.AddData(ArmedGap, who + " seçili, yeteneği tasarımda kurulu (\"" + s.Armed.Row + "\", satır on): yükleyici kurmaz, Core'da kurulabilir; " + s.Armed.Note);
        }

        /// <summary>Tasarımın köprüsü: bitişik iki duvar karesi (veri bloğunun köprüsü; palet de duvardır).</summary>
        static int Bridges(Spec s)
        {
            var w = new HashSet<(int, int)>(s.Walls);
            return s.Walls.Count(p => w.Contains((p.U + 1, p.V))) + s.Walls.Count(p => w.Contains((p.U, p.V + 1)));
        }

        /// <summary>
        /// R09'un sonu sahnesiz (Core): ayaktaki uzmanlar kadro sırasıyla kapıdan çıkar: kapı karesindeki <c>EnterGate</c> ile, öbürü kendi
        /// yürüyüşüyle boş bir kapı karesine (<c>DoMove</c>), sonra <c>EnterGate</c> (22 Aralık 2026: basan kendiliğinden çıkmaz). Son çıkan baskını bitirir.
        /// </summary>
        static void ExitCore(Baskin.BState B)
        {
            foreach (var u in Standing(B))
            {
                if (Baskin.IsGateTile(B, u.X, u.Y)) { if (!Baskin.EnterGate(B, u.Id)) throw new InvalidOperationException("kapıya girilemedi: " + u.Type); continue; }
                var to = Baskin.Reachable(B, u).Where(t => Baskin.IsGateTile(B, t.X, t.Y) && Baskin.UnitAt(B, t.X, t.Y) == null).ToList();
                if (to.Count == 0) throw new InvalidOperationException("kapıya yetişemiyor: " + u.Type + " " + Sq(u.X, u.Y));
                if (!Baskin.DoMove(B, u.Id, to[0].X, to[0].Y)) throw new InvalidOperationException("kapıya yürünemedi: " + u.Type);
                if (!Baskin.EnterGate(B, u.Id)) throw new InvalidOperationException("kapıdan çıkılamadı: " + u.Type);
            }
        }

        /// <summary>Bütün kartlar sahnesiz: fikstür, oda, yerleşim, açık kasa, denetim ve (R09) kapıdan çıkış. Başta özet tablosu ("veri
        /// farkı" sütunu sınıflarıyla: Rev6-S37, Ek4-S153, Ek5-V36 …), sonra kart kart döküm (eval ve günlük için).</summary>
        public static string CheckAll()
        {
            var rows = new StringBuilder();
            var detail = new StringBuilder();
            int hard = 0, failed = 0;
            foreach (var card in CardIds.Concat(PlaceIds))
            {
                try
                {
                    var s = SpecOf(card);
                    var sim = Fixture(card);
                    var B = sim.OpenRaidRoom();
                    var r = new Report(card);
                    Lay(B, s, r);
                    Settle(B, s);
                    Check(B, s, true, r);
                    if (s.Won)
                    {
                        ExitCore(B);
                        int all = B.Units.Count(u => Baskin.IsSpecialist(u) && !u.Dead);
                        int gone = B.Units.Count(u => Baskin.IsSpecialist(u) && u.Out && !u.Dead);
                        if (B.Phase == "won" && B.OutcomeSuccess && gone == all) r.Ok.Add("baskın bitti: kazanıldı, ekip kapıdan çıktı " + gone + "/" + all + " (Ek5-S7 c)");
                        else r.Hard.Add("R09 sonu: evre " + B.Phase + ", başarı " + B.OutcomeSuccess + ", çıkan " + gone + "/" + all);
                    }
                    hard += r.Hard.Count;
                    rows.AppendLine("| " + card + " | " + B.Room.Id + " | " + r.Hard.Count + " | " + r.Data.Count + " | " + r.Classes + " | " + r.Ok.Count + " |");
                    detail.AppendLine(r.Summary);
                    detail.Append(r.Text);
                }
                catch (Exception e)
                {
                    failed++;
                    rows.AppendLine("| " + card + " | — | HATA | — | — | — |");
                    detail.AppendLine(card + ": HATA " + e.GetType().Name + " " + e.Message);
                }
            }
            var sb = new StringBuilder();
            sb.AppendLine("# Rev6Ek4RaidScenes.CheckAll · tohum " + Seed + " · Hard " + hard + " · hata " + failed + " / " + (CardIds.Length + PlaceIds.Length));
            sb.AppendLine("| Kart | Oda | Sapma (Hard) | Veri farkı | Veri farkı sınıfları | Tutan |");
            sb.AppendLine("|---|---|---:|---:|---|---:|");
            sb.Append(rows);
            sb.AppendLine();
            sb.Append(detail);
            return sb.ToString();
        }

        // ---------------------------------------------------------------- sahnede açma ve sunum

        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        static object Get(object owner, string name)
        {
            for (var t = owner.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Members);
                if (f != null) return f.GetValue(owner);
                var p = t.GetProperty(name, Members);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(owner);
            }
            throw new MissingMemberException(owner.GetType().Name, name);
        }

        static object Invoke(object owner, string name, Type[] signature, params object[] args)
        {
            for (var t = owner.GetType(); t != null; t = t.BaseType)
            {
                var m = t.GetMethod(name, Members, null, signature, null);
                if (m != null) return m.Invoke(owner, args);
            }
            throw new MissingMethodException(owner.GetType().Name, name);
        }

        /// <summary>
        /// Kartı sahnede açar: fikstür → <see cref="LiveRaidDataSource.OpenFacilityForValidation"/> → <see cref="Lay"/> → sunumun yeniden
        /// kurulması ("kayıttan devam" satırı olmadan; tahta <c>ResetBoard</c> ile). <paramref name="present"/> true ise <see cref="Present"/>
        /// da (EditMode); Play'de kare adımı tahta oturunca çağırır.
        /// </summary>
        public static Report Apply(LiveRaidDataSource src, string card, bool present = true)
        {
            if (src == null) throw new ArgumentNullException(nameof(src));
            var s = SpecOf(card);
            var sim = Fixture(card);
            src.OpenFacilityForValidation(sim);
            var r = new Report(card);
            Lay(src.State, s, r);
            Refresh(src);
            if (present) Present(src, card);
            Check(src.State, s, present, r);
            if (present) CheckInspect(src, s, r);
            return r;
        }

        /// <summary>
        /// Ek5-G8b: kartın inceleme kartı (tasarımın <c>inspect</c>'i, <see cref="Present"/> karesinin üstüne gelir) ve rehber kartı. Başlık ve satırlar
        /// tasarımınkiyle aynıysa tutan; değilse veri farkı, sınıfı kartın türünden: kural kartı ama satırı kalıbın dışında (<see cref="RuleCardRow"/>;
        /// kural bu tur işlemiyor ya da kalıbın koşulu yükleyicinin kurmadığı yetenekte, <see cref="ArmedGap"/>), makine kartı (<see cref="MachineCard"/>),
        /// yürüme önizlemesi (<see cref="WalkCard"/>); soğuk koridorun ikinci satırı
        /// ("robotun 1’i Quinn’e 2 vurur") kareye nişanlı makine ister, Core'un niyeti başka kareyi vuruyorsa <see cref="IntentRule"/>; kartın sayısı
        /// Core'un uyarısından (Ek5-V378), karedeki şart hasarı Core'da tasarımınkinden farklıysa o hasarın sınıfı (<see cref="Spec.Hurts"/>; A1
        /// <see cref="EventGap"/>). Kartın hiç açılmaması sapma.
        /// </summary>
        static void CheckInspect(LiveRaidDataSource src, Spec s, Report r)
        {
            if (s.Guide != null) r.AddData(GuideGap, "rehber kartı \"" + s.Guide + "\": oyundaki karşılığı İLK KEZ · BÖLGE OLAYI (firstHazard; sağ altta, inceleme kartı üstünde), yükleyici açmaz");
            if (!(s.Inspect is (int iu, int iv))) return;
            var card = src.Current?.HoverCard;
            string where = "inceleme " + Sq(iu, iv);
            if (card == null) { r.Hard.Add(where + ": kart açılmadı"); return; }
            var rows = card.Rows ?? Array.Empty<RaidCardRow>();
            string Row(RaidCardRow x) => string.IsNullOrEmpty(x.Detail) ? x.Text : x.Text + " · " + x.Detail;
            string got = card.Title + " | " + string.Join(" | ", rows.Select(Row)) + (card.Rule.HasValue ? " (şerit)" : "") + (card.Max > 0 ? " (CAN)" : "");
            string want = s.InspectTitle + " | " + s.InspectLine1 + (s.InspectLine2 != null ? " | " + s.InspectLine2 : "");
            bool title = card.Title == s.InspectTitle, lines = rows.Length == (s.InspectLine2 != null ? 2 : 1) && Row(rows[0]) == s.InspectLine1
                && (s.InspectLine2 == null || Row(rows[1]) == s.InspectLine2);
            if (title && lines && card.Rule.HasValue == s.InspectRule) { r.Ok.Add(where + ": " + got); return; }
            var u = Baskin.UnitAt(src.State, iu, iv);
            bool walk = s.InspectRule && s.InspectTitle.StartsWith(Sq(iu, iv), StringComparison.Ordinal);
            bool aimed = Baskin.Intents(src.State).Any(i => i.HasTarget && !i.TargetNone && i.TargetX == iu && i.TargetY == iv);
            // Ek5-G8b düzeltmesi: kartın sayısı Core'un uyarısından (Ek5-V378); karedeki şart hasarı Core'da tasarımınkinden farklıysa (A1: Walter'ın
            // zırh plakası vincin darbesini karşılar) satır o hasarın veri farkıdır
            var warns = Baskin.Hazards(src.State).Warnings;
            var hurtGap = s.Hurts.FirstOrDefault(h => h.U == iu && h.V == iv && h.Class != null
                && (u == null ? 0 : warns.FirstOrDefault(w => w.Unit == u.Id)?.Damage ?? 0) != h.Damage).Class;
            bool exitLine = walk && title && rows.Length == 2 && Row(rows[0]) == s.InspectLine1 && card.Rule.HasValue
                && s.InspectTitle.EndsWith("ÇIKIŞ", StringComparison.Ordinal);
            string cls = exitLine ? ExitLine
                : walk ? WalkCard
                : s.InspectRule && s.InspectTitle.StartsWith("SOĞUK KORİDOR", StringComparison.Ordinal) && !aimed && title && Row(rows[0]) == s.InspectLine1 ? IntentRule
                : !s.InspectRule ? MachineCard
                : s.Armed.Row != null && s.InspectTitle.StartsWith("AÇIK KENAR", StringComparison.Ordinal) ? ArmedGap
                : s.InspectRule && title && hurtGap != null ? hurtGap : RuleCardRow;
            r.AddData(cls, where + ": " + got + ", tasarım " + want);
        }

        /// <summary>Sunumu yazılan tahtadan yeniden kurar: telsiz kaydı (dosyalanmış oda yok: tek oda) ve <c>ResetBoard(State)</c>.</summary>
        static void Refresh(RaidDataSource src)
        {
            var log = (IList)Get(src, "chainLog");
            log.Clear();
            Invoke(src, "ResetBoard", new[] { typeof(Baskin.BState) }, src.State);
        }

        /// <summary>
        /// Tahta kurulduktan sonraki sunum: açık kasa (R06–R09), UYANDI / GELDİ etiketleri (tahtanın uyanma kaydı, bu tur). Yer kartında
        /// (Ek5-G8a) kartın zemin örtüleri (<see cref="RaidBoard3D.SetCardFloor"/>; Build'den sonra, Sync'ten önce) ve duvar giydirmesi
        /// (<see cref="RaidBoard3D.SetCardTiles"/>). Sonra yayın; kartın seçili uzmanı (<see cref="Spec.Selected"/>) oyunun yolundan seçilir.
        /// </summary>
        public static void Present(LiveRaidDataSource src, string card)
        {
            var s = SpecOf(card);
            var B = src.State;
            Settle(B, s);
            var board = src.Board;
            if (board != null)
            {
                var woke = (Dictionary<int, int>)Get(board, "woke");
                foreach (var m in s.Machines.Where(m => m.Label != null))
                {
                    var u = B.Units.FirstOrDefault(x => x.Side == 'e' && Baskin.OnBoard(x) && x.X == m.U && x.Y == m.V);
                    if (u != null) woke[u.Id] = B.Turn;
                }
                SetYaws(board, s, B);
                if (s.Place)
                {
                    board.SetCardFloor(s.Floor);
                    board.SetCardTiles(CardTiles(s), B.Turn);
                    board.SetCardModels(CardModels(s), B.Turn);
                }
            }
            Invoke(src, "Publish", new[] { typeof(bool) }, true);
            // Kayıt 28: tasarım harfi (T/E/A) cep sırasına eşlenir; seçim tuşu Baskin.UnitKey ('1'+cep)
            if (s.Selected != '\0')
            {
                var sel = src.State.Units.FirstOrDefault(x => Baskin.IsSpecialist(x) && Baskin.OnBoard(x) && Is(x, s.Selected));
                if (sel != null) src.Select(Baskin.UnitKey(src.State, sel));
            }
            // Ek5-G8b: tasarımın inceleme kartı (cursor): kare üstüne gelinir, kart gecikmesiz açılır (Hover'ın gecikmesi geçmiş sayılır)
            if (s.Inspect is (int iu, int iv))
            {
                src.ClearHover();
                src.Hover(new Vector2Int(iu, iv));
                Set(src, "hoverVisible", true);
                Invoke(src, "Publish", new[] { typeof(bool) }, true);
            }
        }

        static void Set(object owner, string name, object value)
        {
            for (var t = owner.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Members);
                if (f != null) { f.SetValue(owner, value); return; }
            }
            throw new MissingMemberException(owner.GetType().Name, name);
        }

        /// <summary>Ek5-G8b: kartın duvar modelleri (<see cref="RaidBoard3D.SetCardModels"/>): duvar3 kareleri EDDY'nin <see cref="Wall3SeaPath"/>'i,
        /// yaw 0 (tasarımın <c>w3</c>'ü r'siz; G2b devri). Başka bölgenin duvar3'ü yok; prefab bulunamazsa hata.</summary>
        public static Dictionary<int, (GameObject Prefab, float Yaw)> CardModels(Spec s)
        {
            var models = new Dictionary<int, (GameObject, float)>();
            if (s.Wall3.Count == 0) return models;
            if (s.Region != "sea") throw new InvalidOperationException(s.Card + ": duvar3 yalnız EDDY'de (sea), bölge " + s.Region);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Wall3SeaPath) ?? throw new InvalidOperationException("duvar3 modeli yok: " + Wall3SeaPath);
            foreach (var (u, v) in s.Wall3) models[v * Baskin.N + u] = (prefab, 0f);
            return models;
        }

        /// <summary>Kartın yönleri (Ek5-C4; PROMPT §7.0): nesneler durum dosyasının r'siyle, makineler yönlü niyeti olmayınca
        /// <see cref="Machine.Yaw"/> ile (yürüyen, iptal edilen, niyetsiz; Core niyeti olan makine niyetine bakar, Ek4-V160). Ek5-G8a (C4 devri):
        /// durum dosyasında açık <c>r</c>'si olan makine niyeti olsa da kartın yönüyle (<see cref="Machine.Forced"/>).</summary>
        static void SetYaws(RaidBoard3D board, Spec s, Baskin.BState B)
        {
            var machines = new Dictionary<int, float>();
            var forced = new List<int>();
            foreach (var m in s.Machines)
            {
                var u = B.Units.FirstOrDefault(x => x.Side == 'e' && Baskin.OnBoard(x) && x.X == m.U && x.Y == m.V);
                if (u == null) continue;
                machines[u.Id] = m.Yaw;
                if (m.Forced) forced.Add(u.Id);
            }
            board.SetCardYaws(s.Items.ToDictionary(i => i.V * Baskin.N + i.U, i => i.Yaw), machines, B.Turn, forced);
        }

        /// <summary>
        /// Ek5-G8a: yer kartının duvar giydirmesi (<see cref="RaidBoard3D.SetCardTiles"/>). Tasarım duvarı tek tek dizer: duvar2 kitin ayrık
        /// bloğu (mask 0, ayrık); duvar yalnız açık köprüsü (<see cref="Spec.Bridges"/>) olan yana bağlı (mask biti), yan yana iki düz duvar
        /// kitin çift modeli (Rev6-S45, Ek4-V192: <see cref="RaidTileMask.Pair"/>'in kuralı, yalnız çift modelli kitte; köprüsüz). Bitişik olup köprüsü çizilmeyen
        /// duvarlar köprüsüz kalır (kitin kuralı onları bağlardı). İstifin konteyneri (Shelf) kuralla giydirilir.
        /// </summary>
        public static Dictionary<int, RaidTileMask.Dress> CardTiles(Spec s)
        {
            var tiles = new Dictionary<int, RaidTileMask.Dress>();
            // Ek5-G8b: duvar3 duvar2 gibi ayrık giydirilir (karonun gövdesini kartın modeli gizler)
            var wall2 = new HashSet<(int, int)>(s.Wall2.Concat(s.Wall3).Select(p => (p.U, p.V)));
            var plain = new HashSet<(int, int)>(s.Walls.Select(p => (p.U, p.V)).Where(p => !wall2.Contains(p)));
            bool Bridged((int, int) a, (int, int) b) => s.Bridges.Any(x => x.A == a && x.B == b || x.A == b && x.B == a);
            foreach (var (u, v) in s.Walls)
            {
                int k = v * Baskin.N + u;
                if (wall2.Contains((u, v))) { tiles[k] = new RaidTileMask.Dress(0, true, RaidTileMask.AxisNone, RaidTileMask.PairNone); continue; }
                int mask = 0;
                foreach (var (dx, dy, bit) in RaidTileMask.Sides) if (Bridged((u, v), (u + dx, v + dy))) mask |= bit;
                int pair = RaidTileMask.Pair((cx, cy) => plain.Contains((cx, cy)) ? "wall" : "floor", u, v);
                tiles[k] = new RaidTileMask.Dress(mask, false, RaidTileMask.AxisNone, pair);
            }
            return tiles;
        }

        /// <summary>Sunum değerleri: darbenin ağır çekimi ve parlamanın söndü sayıldığı kalan süre (sn, parlama 0,35).</summary>
        const float MomentScale = 0.05f, FlashLeft = 0.02f;

        /// <summary>
        /// Kartın anı (Ek5-D7a): tasarımın karesinde olup Core'un tahtada vermediği sunum, fikstürün verisinden (<see cref="Machine.Cancelled"/>,
        /// <see cref="Spec.Brackets"/>, <see cref="Spec.Hit"/>, <see cref="Spec.OnlyLate"/>). Kartın etkileşiminden sonra, kareden hemen önce çağrılır; Core ve kural değişmez.
        /// R03: köşe parantezleri Core'un hedefleri yerine fikstürün karelerinde (imlecin karesi sıcak), iptal edilen niyetin okunda çarpı,
        /// karesinde <c>targetX</c> (sonraki yayın hepsini siler). R04 (yalnız Play): EMRİ İLET'i oyunun kendi yolundan verir; robotun iptal
        /// edilen oku soluk durur, dronun atışı fikstürün efekt listesinde Walter'a yazılır (oku Core'un hedefini gösterir, kararlı fark). Darbenin
        /// parlaması sönünce, ışın ve "−1" dururken <c>Time.timeScale</c> 0 olur: geri çeviren çağırandır. An kurulamazsa hata atar. R06: olay
        /// şeridi evrede uyananları yazar (kartın tahtası evreden sonra kurulur, haber oynanmaz), sonraki yayına dek durur. R08: açık onayda yalnız
        /// yetişemeyenlerin satırı kalır. Öbür kartlarda iş yok.
        /// </summary>
        public static IEnumerator Moment(LiveRaidDataSource src, string card, float seconds = 20f)
        {
            if (src == null) throw new ArgumentNullException(nameof(src));
            var s = SpecOf(card);
            var B = src.State;
            var board = src.Board;
            Baskin.Unit At(Machine m) => B.Units.First(u => u.Side == 'e' && Baskin.OnBoard(u) && u.X == m.U && u.Y == m.V);
            var cancelled = s.Machines.Where(m => m.Cancelled).Select(m => (Unit: At(m), Design: m)).ToList();
            if (s.Hit == null)
            {
                if (s.Brackets.Count > 0)
                {
                    var marks = src.MarksFor(src.Current);
                    marks.Targets.Clear();
                    foreach (var b in s.Brackets) marks.Targets.Add(b.V * Baskin.N + b.U);
                    board.Sync(B, marks);
                }
                foreach (var c in cancelled) board.SetIntentPresentation(c.Unit.Id, "cancel");
                int woke = s.Machines.Count(m => m.Label == "UYANDI");
                if (woke > 0)
                {
                    src.Current.EventHeld = new RaidEventModel { Kind = RaidEventKind.Wake, Count = woke };
                    src.Current.EventHeld.Text = RaidEventText.Of(src.Current.EventHeld);
                    src.Hud.Render(src.Current);
                }
                yield break;
            }
            var shooter = At(s.Machines.Single(m => m.Active));
            var victim = Baskin.UnitAt(B, s.Hit.Value.U, s.Hit.Value.V) ?? throw new InvalidOperationException(card + ": vurulacak uzman yok");
            // Evreden önceki yayın için: Walter darbeden önceki canında, EMP'li robotun niyeti çizilsin diye durumda (yayından sonra silinir)
            victim.Hp++;
            foreach (var c in cancelled) Aim(B, c.Unit, c.Design.LookU, c.Design.LookV);
            bool drawn = false, staged = false, struck = false;
            void Published(RaidViewModel vm)
            {
                if (!src.Executing && !vm.EndConfirm && !drawn)
                {
                    drawn = true;
                    foreach (var c in cancelled)
                    {
                        c.Unit.Intent = null;
                        board.SetIntentPresentation(c.Unit.Id, "cancel");
                        board.SetIntentPresentation(c.Unit.Id, "done");
                    }
                }
                else if (src.Executing && !staged) { staged = true; StageHit(B, shooter, victim); }
            }
            void Played(Baskin.Fx f, int index, int count)
            {
                if (f.K == "dmg" && f.Unit == victim.Id) { struck = true; Time.timeScale = MomentScale; }
            }
            float until = Time.realtimeSinceStartup + seconds;
            src.Changed += Published;
            board.EffectPlaying += Played;
            try
            {
                src.EndTurn();
                if (!src.Executing) src.EndTurn();
                var piece = board.UnitPiece(victim.Id);
                while (!struck || (float)Get(piece, "flashUntil") - Time.time > FlashLeft)
                {
                    if (Time.realtimeSinceStartup > until) throw new TimeoutException(card + ": dronun atışı gelmedi");
                    yield return null;
                }
                Time.timeScale = 0;
            }
            finally { src.Changed -= Published; board.EffectPlaying -= Played; }
            if (board.IntentOverlay.TryGetValue(shooter.Id, out int arrow) && !board.IntentLayer[arrow].Beam) throw new InvalidOperationException(card + ": an kaçtı, dronun ışını söndü");
        }

        /// <summary>R04'ün darbesi: makinenin saldırısı uzmanın karesine, ardına 1 hasar; uzmanın canı da iner. Yalnız fikstürün durumu ve efekt
        /// listesi (<see cref="Baskin.EndTurn"/>'den sonra), Core'un kuralı değil.</summary>
        public static void StageHit(Baskin.BState B, Baskin.Unit shooter, Baskin.Unit victim)
        {
            int at = B.FxList.FindIndex(f => f.K == "attack" && f.Unit == shooter.Id);
            // Kayıt 27: hattında hedef olmayan makine ateşini tutar; kartın atışı o zaman fikstürün sırasına (sonraki makineden önce) eklenir
            if (at < 0)
            {
                at = B.FxList.FindIndex(f => f.K == "attack" && B.Units.Any(u => u.Id == f.Unit && u.Order > shooter.Order));
                if (at < 0) at = B.FxList.Count;
                B.FxList.Insert(at, new Baskin.Fx { K = "attack", Unit = shooter.Id });
            }
            (B.FxList[at].X, B.FxList[at].Y) = (victim.X, victim.Y);
            B.FxList.Insert(at + 1, new Baskin.Fx { K = "dmg", Unit = victim.Id, X = victim.X, Y = victim.Y, N = 1 });
            victim.Hp--;
        }

        /// <summary>
        /// R09 (Ek5-A8a): kapıdaki ekip tesisten çıkar, Ek5-S7 (c) giriş kuralıyla, köprünün public yöntemleriyle. Ayaktaki uzmanlar kadro
        /// sırasıyla: kapı karesinde duran <c>EnterGate</c> ile çıkar (tasarımın Agnes D8'i, Walter E8'i), kapının yanındaki kendi yürüyüşüyle
        /// boş bir kapı karesine basar, sonra kartın Çık satırıyla çıkar (Quinn D7 → D8; 22 Aralık 2026: basan kendiliğinden çıkmaz). Son çıkan baskını bitirir (yük çıktı: kazanıldı), sonuç kartı gelir (fikstürün
        /// simülasyonuna raid_room; RAPORA GEÇ tıklanmaz, Ek4-V163). Kapıya yetişemeyen olursa InvalidOperationException (ışınlama yok).
        /// EditMode'da eşzamanlı, Play'de her adımı bekler. Ek 4'ün <c>ExitTeam</c>'inin yerine (uzmanları geçide ışınlıyordu).
        /// </summary>
        public static IEnumerator ExitAtTheDoor(LiveRaidDataSource src, float seconds = 30f)
        {
            if (src == null) throw new ArgumentNullException(nameof(src));
            float until = Time.realtimeSinceStartup + seconds;
            var B = src.State;
            foreach (var u in Standing(B))
            {
                while (src.Busy)
                {
                    if (Time.realtimeSinceStartup > until) throw new TimeoutException("kapıdan çıkış bitmedi");
                    yield return null;
                }
                src.ClearHover();
                src.Select(Baskin.UnitKey(src.State, u));
                if (Baskin.IsGateTile(B, u.X, u.Y)) src.EnterGate();
                else
                {
                    var to = Baskin.Reachable(B, u).Where(t => Baskin.IsGateTile(B, t.X, t.Y) && Baskin.UnitAt(B, t.X, t.Y) == null).ToList();
                    if (to.Count == 0) throw new InvalidOperationException("kapıya yetişemiyor: " + u.Type + " " + Sq(u.X, u.Y));
                    src.Move(new Vector2Int(to[0].X, to[0].Y));
                    while (src.Busy)
                    {
                        if (Time.realtimeSinceStartup > until) throw new TimeoutException("kapıya yürüyüş bitmedi");
                        yield return null;
                    }
                    src.Select(Baskin.UnitKey(src.State, u));
                    src.EnterGate();
                }
                if (!u.Out) throw new InvalidOperationException("kapıdan çıkamadı: " + u.Type + " " + Sq(u.X, u.Y));
            }
            while (src.Busy || !(src.Current?.Finished ?? false))
            {
                if (Time.realtimeSinceStartup > until) throw new TimeoutException("sonuç kartı gelmedi");
                yield return null;
            }
        }
    }
}
