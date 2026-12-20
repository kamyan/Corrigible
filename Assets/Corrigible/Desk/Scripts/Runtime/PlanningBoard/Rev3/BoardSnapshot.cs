using System.Collections.Generic;

namespace Corrigible.Desk
{
    /// <summary>
    /// Kartlı panonun bir anlık görüntüsü (Revizyon 3 · R15/R16): panoda görünen her şey, yerelleştirilmiş ve biçimlenmiş. Köprü
    /// (<c>PlanningBoardSnapshotBuilder</c>) simülasyondan kurar; görünüm (<see cref="BoardView3D"/>) yalnız bunu okur. İçinde Core
    /// nesnesi yoktur; kurulması RNG çekmez, komut yazmaz.
    /// </summary>
    public sealed class BoardSnapshot
    {
        public bool English;
        /// <summary>Tebeşir başlık: "V.001 · erzak 24 (−2,1) · 8/10 kişi".</summary>
        public string Header;
        public bool Locked;
        /// <summary>Kilit nedeni (etiketin 2. satırı); açıkken boş.</summary>
        public string LockReason;
        /// <summary>Kartlar sürüklenebilir mi (plan açık, girdi kilidi yok, hikâye beklemiyor).</summary>
        public bool Editable;
        /// <summary>Pano erişimi üzerine gelme satırı: "PLAN AÇIK · 8/10 kişi".</summary>
        public string EntryLine;
        /// <summary>Hurda üzerine gelme satırı: "1 eşya → 1 metal".</summary>
        public string HurdaLine;
        /// <summary>Hurda plakasının 2. satırı (dinamik; denge değerinden).</summary>
        public string HurdaPlateLine;
        /// <summary>
        /// GÖZETİM cebi açık (tesis aşama 5, <c>BoardDropRules.WatchOpen</c>; oyunda hep): plaka, pirinç bant ve şeritler görünür, cep bırakma ve
        /// klavye hedefidir. Kapalıyken o köşe boştur ve BOŞTA sayılır.
        /// </summary>
        public bool WatchOpen;
        /// <summary>
        /// GÖZETİM'in kutuları (Ek5-F5, Ek5-V261): bulunulan bölgenin kanatları, soldan sağa (bölgenin sektör sırası); true = kanadın planı biliniyor
        /// ya da kanat alınmış. Dosyanın damgası "GÖZETİM n/m" aynı sayıyı yazar (<see cref="WatchKnown"/> / <see cref="WatchTotal"/>).
        /// </summary>
        public readonly List<bool> WatchWings = new List<bool>();
        public int WatchKnown { get { int n = 0; foreach (bool known in WatchWings) if (known) n++; return n; } }
        public int WatchTotal => WatchWings.Count;

        public readonly List<PersonCardData> People = new List<PersonCardData>();
        /// <summary>Cepteki kişi: görev (tek, emp, ana, craft, cook, gelisim_har, gelisim_can; GÖZETİM açıkken watch) → kişi kimliği.</summary>
        public readonly Dictionary<string, string> PocketOccupant = new Dictionary<string, string>();
        /// <summary>Boşta destesi, üstten alta (0 = üst kart = ilk uygun kişi).</summary>
        public readonly List<string> DeckOrder = new List<string>();
        public readonly List<ItemCardData> Items = new List<ItemCardData>();
        /// <summary>Dört hammadde, sırayla metal, devre, kumaş, kimyasal.</summary>
        public readonly MaterialCardData[] Materials = new MaterialCardData[4];
        /// <summary>Beş kit yığını, <see cref="BoardLayout.KitKinds"/> sırasıyla (kayıt 24: bakım kiti kalktı).</summary>
        public readonly KitStackData[] Kits = new KitStackData[BoardLayout.KitKinds.Length];
        /// <summary>
        /// Tesis aşama 9: yedi ekipman yığını (<see cref="BoardLayout.GearKinds"/> sırası; depodaki ikinci sıra). Yalnız türün depoda
        /// kartı varken dolu; öbür yuvalar null (boş yığın gölgesi yok). Tesis durumu yokken hepsi null.
        /// </summary>
        public readonly KitStackData[] Gear = new KitStackData[7];
        public readonly List<ChipData> Chips = new List<ChipData>();
        /// <summary>Seçili kişinin dosyası; seçim yoksa null.</summary>
        public FolderData Folder;
        /// <summary>Dosya kapağının 2. satırı (seçili kişinin adı büyük harfle ya da "— kart seç —").</summary>
        public string FolderCoverLine;
        /// <summary>Ölenler ("Kayıp · V.nnn"). Ek5-S1: panoda KAYIPLAR nesnesi yok; kayıp yalnız operasyon raporunda (OP) görünür.</summary>
        public readonly List<LostEntry> Lost = new List<LostEntry>();
        public string SelectedId;
        /// <summary>Kartların sabit sözcükleri (bu dilde).</summary>
        public BoardWords Words = new BoardWords();

        // ------------------------------------------------------------------ tarif defteri ve üretim (Aşama 5 · R18, PLAN §3 W0)

        /// <summary>Defterin sayfaları, Core sırasıyla: armor, emp_cell, kit_tek, kit_emp, kit_ana (kayıt 24: bakım kiti kalktı), sonra
        /// tesisin açtığı tarifler (denge değerlerinden).</summary>
        public readonly List<RecipeData> Recipes = new List<RecipeData>();
        /// <summary>ÜRETİM · İŞ EMRİ formunun durumu ve TARİF kutusundaki kart.</summary>
        public OrderData Order = new OrderData();
        /// <summary>Son kapanışta depoya gelen yeni ürün (kayış ve üzerine gelme etiketinde YENİ); yoksa null.</summary>
        public NewItemData NewItem;
        /// <summary>Defter sayfalarının sabit sözcükleri (bu dilde).</summary>
        public BookWords Book = new BookWords();
        /// <summary>Kapalı defterin üzerine gelme etiketi: başlık ("TARİF DEFTERİ") ve satır ("6 tarif").</summary>
        public string BookTitle, BookLine;
        /// <summary>[B] Tarifler defterden iş emrine sürüklenebilir mi (<see cref="Editable"/>); [A] hep false.</summary>
        public bool RecipesDraggable;

        // ------------------------------------------------------------------ KARAKTER GELİŞTİRME (Rev6 A3 · K4, S25)

        /// <summary>KARAKTER GELİŞTİRME yuvaları: [0] HAREKET (gelisim_har), [1] CAN (gelisim_can). Kurucu doldurur; yoksa null.</summary>
        public readonly DevelopmentData[] Development = new DevelopmentData[2];

        public PersonCardData Person(string id)
        {
            foreach (var p in People) if (p.Id == id) return p;
            return null;
        }

        public ItemCardData Item(string id)
        {
            foreach (var i in Items) if (i.Id == id) return i;
            return null;
        }
    }

    /// <summary>Kart yüzlerinin dile bağlı sabit sözcükleri.</summary>
    public sealed class BoardWords
    {
        public string Injured = "YARALI", Bedridden = "YATIYOR", Restricted = "KISITLI", Lost = "KAYIP";
        /// <summary>Tecrit köşesinin sözcüğü (KOS aşama 4; kısıt köşesini kullanır).</summary>
        public string Isolated = "TECRİT";
        public string Kit = "KİT", Armor = "ZIRH", Aid = "YARDIMCI";
        /// <summary>Kişi fişinin YENİ etiketi (Rev6 3.23).</summary>
        public string New = "YENİ";
    }

    public sealed class PersonCardData
    {
        public string Id, Name, Job, PortraitKey;
        /// <summary>Core görevi: tek, emp, ana, craft, cook, gelisim_har, gelisim_can, watch (yalnız GÖZETİM açıkken), rest (emekli görevler rest sayılır).</summary>
        public string JobId;
        /// <summary>Beş konu harfi (kayıt 24; TR: T E A Ü M · EN: T E A P K) ve kademe 0–3. Yüz ilk <c>PersonCardFace.Rows</c> (5) öğeyi
        /// okur; uzunluk Rev3CaptureSet'in kopyası için 7.</summary>
        public readonly string[] MasteryLetters = new string[7];
        public readonly int[] MasteryTiers = new int[7];
        /// <summary>CAN/HAR/GÜÇ etiketleri ve değerleri ("2/3", "3", "1").</summary>
        public readonly string[] StatLabels = new string[3];
        public readonly string[] StatValues = new string[3];
        public bool Hurt;
        public string Strip;
        public StripTone StripTone;
        public bool Injured, Bedridden, Restricted, Lost;
        /// <summary>Tecritte (KOS aşama 4): kart kısıt köşesini <see cref="BoardWords.Isolated"/> sözcüğüyle taşır.</summary>
        public bool Isolated;
        /// <summary>Kabul edildiği vardiyada (Rev6 3.23): kartta mavi YENİ etiketi. Kurucu ve kayıp hiç.</summary>
        public bool IsNew;
        public bool Selected;
        public string HoverTitle, HoverLine;
        /// <summary>Meslek ve kademesi olan ustalıklar ("Elektrikçi · EMP 2"): üstüne gelme etiketinin ikinci satırı (Ek5-S2, S52: fişte yazmaz).</summary>
        public string HoverSkills;
    }

    public sealed class ItemCardData
    {
        public string Id, Kind, Name, UseLine;
        public ItemSlotKind Slot;
        /// <summary>Sahibi (kişi kimliği); depodaysa null.</summary>
        public string OwnerId;
        public string HoverTitle, HoverLine;
    }

    public sealed class MaterialCardData
    {
        public string Kind, Name;
        public int Stock, Free, Held;
        public string HoverTitle, HoverLine;
    }

    public sealed class KitStackData
    {
        public string Kind;
        public int Count;
        /// <summary>Çizilen en çok üç kart, alttan üste (en yeni üstte).</summary>
        public readonly List<string> TopIds = new List<string>();
        public string CountText;
    }

    public sealed class ChipData
    {
        /// <summary>"chip:metal:0" biçiminde; aynı türün sırası.</summary>
        public string Id, Kind, Name;
        public int Index;
    }

    /// <summary>Kişi dosyası: kapak ve iki sayfa satırları (eski kabulün sekmeleri ve künyesi aşama 7'de söküldü).</summary>
    public sealed class FolderData
    {
        public string PersonId, Name, PortraitKey;
        public PersonCardData Card;
        public string Profession, Trait, Job, Header;
        /// <summary>Sağ sayfanın üst satırı (soldaki <see cref="Header"/> hizasında): "KALICI KİŞİ DOSYASI". Çevrilmiş gelir.</summary>
        public string RightHeader;
        public readonly List<FolderLine> Mastery = new List<FolderLine>();
        public string[] Gear = new string[3];
        public readonly List<FolderLine> DossierRight = new List<FolderLine>();
        public readonly List<FolderLine> Left = new List<FolderLine>();
        public readonly List<FolderLine> Right = new List<FolderLine>();
        /// <summary>
        /// Dosyanın kıskaçlı etiketi (Aşama 6, R17f; <see cref="FileTagView"/>): "KISITLI · n V", "TECRİT", "İZ n" vb.; null = etiket yok.
        /// Çevrilmiş gelir.
        /// </summary>
        public string TagText;
        /// <summary>
        /// Panodaki kâğıdın satırları (Ek5-F7; <see cref="PersonFilePaperView"/>): etiket ve tek satırlık değer. Değeri null olan satır ustalıktır
        /// (<see cref="Skills"/>). Okuma pozunun tam dosyası <see cref="DossierRight"/>'ta.
        /// </summary>
        public readonly List<FolderLine> PaperRows = new List<FolderLine>();
        /// <summary>Kişinin sıfırdan büyük ustalıkları, yükseği önce.</summary>
        public readonly List<FolderSkill> Skills = new List<FolderSkill>();
        /// <summary>Panodaki kâğıdın damgası: <see cref="TagText"/>, yoksa gözetimdeki kişide "GÖZETİM n/m"; ikisi de yoksa null.</summary>
        public string Stamp;
    }

    public readonly struct FolderSkill
    {
        public readonly string Name;
        /// <summary>1–3 (eğitimli, deneyimli, usta).</summary>
        public readonly int Tier;

        public FolderSkill(string name, int tier) { Name = name; Tier = tier; }
    }

    public readonly struct FolderLine
    {
        public readonly string Label, Value;
        public readonly StripTone Tone;
        /// <summary>Bölüm başlığı (kırmızı çizgili etiket).</summary>
        public readonly bool Section;

        public FolderLine(string label, string value, StripTone tone = StripTone.Ink, bool section = false)
        {
            Label = label; Value = value; Tone = tone; Section = section;
        }
    }

    public sealed class LostEntry
    {
        public string Id, Name, Line;
    }

    // ---------------------------------------------------------------------- tarif defteri ve üretim (Aşama 5 · R18)

    /// <summary>
    /// Defterin bir sayfası (bir tarif; PLAN §1.5). <see cref="Index"/>: açılım <c>Index / 2</c>, sayfa <c>Index % 2</c>
    /// (0 sol, 1 sağ). Metinler çevrilmiş ve biçimlenmiştir; görünüm <c>Loc</c> çağırmaz.
    /// </summary>
    public sealed class RecipeData
    {
        /// <summary>Core tarif kimliği (armor, emp_cell, kit_tek, kit_emp, kit_ana; tesis tarifleri).</summary>
        public string Id;
        /// <summary>Tarifin adı (cümle düzeni) ve sayfa başlığı (büyük harf, <c>DeskText.Upper</c>).</summary>
        public string Name, Title;
        /// <summary>Tek kip: tarif kartının kısa adı (<see cref="RecipeCardData.ShortName"/>); yoksa null.</summary>
        public string ShortName;
        /// <summary>Sayfa künyesinin sağ yarısı ("TARİF 01").</summary>
        public string Number;
        /// <summary>Çıktının yuva sözcüğü ("zırh yuvası", "yardımcı yuvası", "kit yuvası").</summary>
        public string SlotWord;
        /// <summary>Çıktı satırının sayısı ("1 ×").</summary>
        public string OutLine;
        /// <summary>Süre ("1 vardiya", "2 vardiya").</summary>
        public string TurnsLine;
        /// <summary>El notu (kurşun kalem); yoksa boş.</summary>
        public string Note;
        /// <summary>Sayfa altı ("s. 3") ve açılım ("AÇILIM 2/3"; yalnız sağ sayfada çizilir).</summary>
        public string PageLabel, SpreadLabel;
        public int Turns, Index;
        /// <summary>
        /// Girdiler, Core sırasıyla (baştan açık tariflerde iki; tesis aşama 9: yemde üç). Erzak bedeli olan tarifte (köpek) son satır
        /// erzaktır (<see cref="RecipeInput.Supplies"/>).
        /// </summary>
        public readonly List<RecipeInput> Inputs = new List<RecipeInput>();
        /// <summary>Tesis aşama 9: tarif sunucu ödülüyle açıldı (<c>BoardRecipe.Reward</c>).</summary>
        public bool Reward;
        /// <summary>Tesis aşama 9: tarifi veren sunucunun YZ adı (ödül sayfası ve kapalı sayfa); yoksa boş.</summary>
        public string Source;
        /// <summary>Tesis aşama 9: erzak bedeli (köpek); yoksa 0.</summary>
        public int Supplies;
        /// <summary>
        /// Tesis aşama 9 (K22): kapalı sayfa (henüz açılmamış temel ekipman tarifi). Kutu yerine <see cref="LockedStamp"/> çizilir, tarif
        /// kutusu sürüklenmez (<see cref="BookZone.Page"/>); girdiler boş.
        /// </summary>
        public bool Locked;
        /// <summary>Kapalı sayfanın damgası: "KAPALI · VERITY sunucusundan" (çevrilmiş).</summary>
        public string LockedStamp;
        /// <summary>Tesis aşama 10 (K45): sayfa cevap tarifine dönüştü (Core <c>BoardRecipe.Answer</c>: sokum, delici, celik_tel,
        /// yedek_role, cift_zemberek); temel sayfada null. Kimlik ve dizin temelinkidir; ad, girdi ve el notu cevabın.</summary>
        public string Answer;
    }

    /// <summary>Tarifin bir girdisi: hammadde türü, adı, defterdeki ("× 2") ve karttaki ("×2") miktar yazısı.</summary>
    public sealed class RecipeInput
    {
        public string Kind, Name, BookQty, CardQty;
        public int Quantity;
        /// <summary>Tesis aşama 9: erzak bedeli satırı (hammadde değil; fiş ve ayırma yok; simgesi <c>icon_erzak</c>).</summary>
        public bool Supplies;
    }

    /// <summary>
    /// 112 × 80 mm tarif kartı (PLAN §1.6): defterden alınan kopya ya da iş emrinin TARİF kutusundaki kart. <see cref="Id"/> kartın
    /// kimliğidir (formdaki kartta iş emri kimliği, kopyada tarif kimliği); <see cref="Done"/> &lt; 0 ise ilerleme kutusu çizilmez.
    /// </summary>
    public sealed class RecipeCardData
    {
        public string Id, RecipeId, Name, IconKey, TurnsLine, OutLine, NeedsLabel;
        /// <summary>Tek kip: kısa kart adı (<c>PlanningBoardData.CardName</c>); tam ad yüzün ad alanına sığmazsa yazılır. Yoksa null.</summary>
        public string ShortName;
        public readonly List<RecipeInput> Inputs = new List<RecipeInput>();
        public int Turns;
        /// <summary>Biten vardiya sayısı ([B] başlamış emir); &lt; 0: kutu yok (tek vardiyalık tarif ya da [A]).</summary>
        public int Done = -1;
    }

    /// <summary>İş emri formunun durumu (PLAN §1.7): boş, tarif konmuş, girdisi eksik, tam, başlamış ([B]), durmuş (DURDU).</summary>
    public enum OrderState { Empty, Recipe, Missing, Full, Started, Stopped }

    /// <summary>ÜRETİM · İŞ EMRİ formunun dinamik yazıları ve TARİF kutusundaki kart.</summary>
    public sealed class OrderData
    {
        public OrderState State;
        /// <summary>[B] Core iş emri kimliği (is-N); emir yoksa null.</summary>
        public string OrderId;
        public string RecipeId;
        /// <summary>Durum satırı (formun üstüne gelince; Ek5-F6): "eksik: 1 kumaş", "zırh plakası · girdiler ayrıldı · üretici: Suna" …</summary>
        public string Status;
        /// <summary>Damganın sözcüğü (Ek5-F6): EKSİK (depoda serbesti olmayan girdi), HAZIR (girdiler ayrıldı), "n/m" (üretimde, biten / toplam vardiya),
        /// DURDU; damga yoksa boş.</summary>
        public string Stamp;
        /// <summary>
        /// Formun ipucu, üstüne gelince durumun altında (Rev6 A3 · K4: "tarifi defterden, hammaddeyi depodan sürükle"); yalnız düzenlenebilir boş form ve
        /// girdisi eksik taslakta dolu (<see cref="OrderState.Empty"/>, <see cref="OrderState.Recipe"/>, <see cref="OrderState.Missing"/>),
        /// öteki durumlarda boş. Çevrilmiş gelir.
        /// </summary>
        public string DropHint;
        /// <summary>Durma nedeni ("üretici yok", "açlık", "eşya deposu dolu"); durmuyorsa boş.</summary>
        public string StopReason;
        public bool Started;
        public int Turns, Done;
        /// <summary>Formdaki tarif kartı; null = tarif yok.</summary>
        public RecipeCardData Card;
        /// <summary>[B] Formdaki kart tutulabilir mi (<see cref="BoardSnapshot.Editable"/> ve kart var).</summary>
        public bool CardDraggable;

        // ------------------------------------------------------------------ Rev6 A3 · K4: girdi yuvaları

        /// <summary>Girdi yuvaları (en çok <see cref="BoardLayout.OrderSlotCount"/>), tarifin girdileri sırasıyla her birimi bir yuva.
        /// Emir yoksa boş.</summary>
        public readonly List<OrderSlotData> Slots = new List<OrderSlotData>();
        /// <summary>Emrin ilerlemesi ("1/3 hazır · DEVRE bekliyor", "üretimde · 1/2", durma nedeni): tarif kartının üstüne gelince; emir yoksa boş.</summary>
        public string OutputLine;
    }

    /// <summary>
    /// Son kapanışta depoya gelen yeni ürün (PLAN §1.11): eşya kimliği (esya-N), türü, kit yığını (0–4, <see cref="BoardSnapshot.Kits"/>
    /// sırası; tesis aşama 9: ekipmanda <see cref="Gear"/> ve <see cref="BoardSnapshot.Gear"/> dizini) ve günü (S.Day).
    /// </summary>
    public sealed class NewItemData
    {
        public string ItemId, Kind;
        public int Stack, Day;
        /// <summary>Tesis aşama 9: <see cref="Stack"/> ekipman sırasının dizini (<see cref="BoardSnapshot.Gear"/>), değilse kit sırası.</summary>
        public bool Gear;
    }

    /// <summary>
    /// Defter sayfalarının dile bağlı sabit sözcükleri. Alan ilkleyicisi yoktur (AGENTS kural 9): kurucu her birini <c>Loc.T</c> ile
    /// doldurur. <see cref="Header"/> künyenin sol yarısı ("KYGA · TARİF DEFTERİ"); <see cref="Tab"/> sayfa kenarındaki İŞ EMRİ sekmesi.
    /// </summary>
    public sealed class BookWords
    {
        public string Header, Output, Input, Time, Next, Prev, Tab;
    }
}
