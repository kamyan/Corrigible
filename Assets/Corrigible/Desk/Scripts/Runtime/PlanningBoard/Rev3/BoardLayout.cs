using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Kartlı panonun bütün geometrisi (Revizyon 3 · R15, token <c>board.layoutMm</c>): pano mm'si iç alanın sol üst köşesinden,
    /// y aşağı. Model yereli metre: x = −0,580 + mm.x / 1000, y = 1,593 − mm.y / 1000; pano yüzü z −0,014, kartlar önünde (daha
    /// eksi z). Ölçüler temadan okunur; buradaki sayılar yalnız tema anahtarı yokken kullanılan token değerleridir. Saf hesap:
    /// sahneye dokunmaz, testlerden doğrudan çağrılır.
    /// <para>Rev6 A3 · K4 (S73): iç alan 1430 × 820 mm (orijin aynı; büyüme sağa ve aşağı). İŞ EMRİ 900 mm genişler ve dört girdi
    /// yuvası taşır (<see cref="OrderSlot"/>), KİŞİ DOSYASI sağ sütuna, HURDA sağ alt köşeye geçer; DEPO'nun altında KARAKTER GELİŞTİRME
    /// bandı ve iki yuvası (<see cref="Slots"/> sonu). EĞİTİM cebi ve konu satırları kalktı.</para>
    /// <para>Ek 4 · E3 11.1 (cevap Q1: C): pano × 0,918 (dış çerçeve 1388 × 924 mm), K4 kamerası 1,132 px/mm. İç alanın kökeni
    /// (−0,545; 1,609), iç alan 1360 × 870 mm: tasarımın mantar alanı (hedef karede 190–1730 × 31–1015 px). Bu dört sayı <c>const</c>
    /// (<c>Rev3BoardTextureBaker</c> bir <c>const</c> bildiriminde kullanıyor); <c>board.innerMm</c> belge kaydıdır ("her ölçü tokendadır"
    /// kuralının istisnası, adim_11a.md). Eşyalar kişi kartının sağında çip sütunu (<see cref="ItemOffsetMm"/>, token
    /// <c>board.layoutMm.itemColumn</c>).</para>
    /// <para>Ek 4 · E3 11b (k4.md §4.6–§4.9, k4b.js): KİŞİ DOSYASI panoda açık kâğıt (<see cref="Folder"/>), İŞ EMRİ tasarımın formu: üç girdiye
    /// kadar 102 × 62 mm yuvalar, dört girdide adım 92 mm (<see cref="OrderSlot(int, int)"/>), tarif kartı formda şerit (<see cref="RecipeStripSizeMm"/>);
    /// DEPO 504–605 mm, hammadde kartı 97 × 70, kit ve ekipman yığınları aynı bantta soldan sıkışık (<see cref="DepotStackCentre"/>); KARAKTER
    /// GELİŞTİRME bandı ve iki paneli tasarımın yerinde (kart −1,43°, <see cref="DevelopCardAngle"/>).</para>
    /// </summary>
    public static class BoardLayout
    {
        /// <summary>Pano yüzünün (baskı) model yerelindeki z'si.</summary>
        public const float FaceZ = -0.014f;
        public const float InnerLeft = -0.545f, InnerTop = 1.609f;
        public const float InnerWidthMm = 1360, InnerHeightMm = 870;
        /// <summary>Cepteki kişi kartının seviyesi (z = FaceZ − 0,0003 − 0,0007 · seviye).</summary>
        public const float PocketLevel = 3;

        /// <summary>
        /// Model çapalarının cep adları ve karşılık gelen Core görevleri (aynı sırayla). GÖZETİM (tesis aşama 5, dinleme nöbeti) yalnız
        /// cebi açıkken (<c>BoardDropRules.WatchOpen</c>; oyunda hep) görünür ve hedeftir (<see cref="WatchJob"/>, <see cref="PocketOpen"/>).
        /// Son ikisi KARAKTER GELİŞTİRME yuvaları (kayıt 24, Rev6 S25; <see cref="IsDevelopJob"/>): cep, kâğıt panelin tamamıdır, kişi
        /// kartı panelin sol yarısına oturur.
        /// </summary>
        public static readonly string[] Slots = { "tek", "emp", "ana", "uret", "mutf", "gozet", "gelis_har", "gelis_can" };
        public static readonly string[] Jobs = { "tek", "emp", "ana", "craft", "cook", "watch",
            Corrigible.Core.PlanningBoardData.DevelopMove, Corrigible.Core.PlanningBoardData.DevelopHp };
        /// <summary>GÖZETİM cebinin Core görevi.</summary>
        public const string WatchJob = "watch";
        /// <summary>Hammadde türleri (stok kartlarının sırası) ve kit yığınlarının türleri.</summary>
        public static readonly string[] MaterialKinds = { "metal", "devre", "kumas", "kimyasal" };
        public static readonly string[] KitKinds = { "kit_tek", "kit_emp", "kit_ana", "armor", "emp_cell" };
        /// <summary>
        /// Tesis aşama 9: depodaki ikinci sıranın türleri (yedi ekipman, Core sırası <c>FacilityGear.Kinds</c>); yalnız
        /// Türün depoda kartı varken çizilir (<see cref="BoardSnapshot.Gear"/>).
        /// </summary>
        public static readonly string[] GearKinds = Corrigible.Core.FacilityGear.Kinds;

        static float N(string key, float fallback)
        {
            var t = SiginakTheme.Active;
            return t != null ? t.NumberOf(key, fallback) : fallback;
        }

        static Rect R(string key, float x, float y, float w, float h) =>
            new Rect(N(key + "[0]", x), N(key + "[1]", y), N(key + "[2]", w), N(key + "[3]", h));

        static Vector2 P(string key, float x, float y) => new Vector2(N(key + "[0]", x), N(key + "[1]", y));

        // ---------------------------------------------------------------- dönüşüm

        public static Vector3 MmToLocal(Vector2 mm, float z) => new Vector3(InnerLeft + mm.x / 1000f, InnerTop - mm.y / 1000f, z);

        public static Vector2 LocalToMm(Vector3 local) => new Vector2((local.x - InnerLeft) * 1000f, (InnerTop - local.y) * 1000f);

        /// <summary>Seviyedeki kartın z'si (seviye büyüdükçe öne).</summary>
        public static float CardZ(float level) => FaceZ - 0.0003f - 0.0007f * level;

        // ---------------------------------------------------------------- cepler

        public static int SlotIndexOfJob(string job) => System.Array.IndexOf(Jobs, job);

        public static string JobOfSlot(string slot)
        {
            int i = System.Array.IndexOf(Slots, slot);
            return i < 0 ? null : Jobs[i];
        }

        public static string SlotOfJob(string job)
        {
            int i = SlotIndexOfJob(job);
            return i < 0 ? null : Slots[i];
        }

        static readonly float[,] PocketFallback =
        {
            { 27, 97, 171, 166 }, { 212, 97, 171, 166 }, { 398, 97, 171, 166 },
            { 28, 293, 170, 166 }, { 214, 293, 170, 166 }, { 844, 98, 170, 167 },
            { 214, 671, 300, 175 }, { 539, 671, 300, 175 },
        };

        static readonly float[,] CentreFallback = { { 74, 198 }, { 259, 198 }, { 446, 198 }, { 74, 393 }, { 259, 393 }, { 892, 196 }, { 273.6f, 778.6f }, { 598.6f, 778.6f } };

        /// <summary>Uzman (saha) cebi mi: tek, emp, ana. Bu ceplerde eşya çipleri yuvalarına göre sabit satırlardadır (<see cref="ItemRow"/>).</summary>
        public static bool IsFieldJob(string job) => job == "tek" || job == "emp" || job == "ana";

        /// <summary>Cep bu panoda açık mı: GÖZETİM yalnız <paramref name="watchOpen"/> iken (BoardDropRules.WatchOpen; oyunda hep), ötekiler
        /// (gelişim yuvaları dahil) her zaman.</summary>
        public static bool PocketOpen(string job, bool watchOpen) => SlotIndexOfJob(job) >= 0 && (watchOpen || job != WatchJob);

        /// <summary>KARAKTER GELİŞTİRME yuvasının görevi mi (gelisim_har, gelisim_can).</summary>
        public static bool IsDevelopJob(string job) => Corrigible.Core.PlanningBoardData.IsDevelop(job);

        /// <summary>Cep dikdörtgeni (Core görevine göre). Gelişim yuvasında kâğıt panelin tamamı (360 × 186).</summary>
        public static Rect Pocket(string job)
        {
            int i = SlotIndexOfJob(job);
            if (i < 0) return default;
            return R("board.layoutMm.pockets." + Slots[i], PocketFallback[i, 0], PocketFallback[i, 1], PocketFallback[i, 2], PocketFallback[i, 3]);
        }

        /// <summary>Gelişim yuvasındaki kişi kartının açısı (derece; Ek 4 · E3 11.10, k4b: −1,43°; token <c>board.k4.develop.cardAngleDeg</c>).</summary>
        public static float DevelopCardAngle => N("board.k4.develop.cardAngleDeg", -1.43f);

        /// <summary>Cepteki kişi kartının açısı: gelişim yuvasında <see cref="DevelopCardAngle"/>, öbür ceplerde 0.</summary>
        public static float CardAngle(string job) => IsDevelopJob(job) ? DevelopCardAngle : 0f;

        /// <summary>Cepteki kişi kartının merkezi.</summary>
        public static Vector2 CardCentre(string job)
        {
            int i = SlotIndexOfJob(job);
            if (i < 0) return default;
            return P("board.layoutMm.cardCentres." + Slots[i], CentreFallback[i, 0], CentreFallback[i, 1]);
        }

        public static Rect Bosta => R("board.layoutMm.bosta", 586, 98, 240, 167);

        /// <summary>
        /// BOŞTA'nın bırakma alanı: GÖZETİM açıkken <see cref="Bosta"/>; kapalıyken bandın sağındaki boş köşe de (GÖZETİM'in sağ
        /// kenarına kadar) BOŞTA sayılır: cep kapalıyken bırakma davranışı eski 770 mm'lik BOŞTA ile aynı kalır.
        /// </summary>
        public static Rect BostaZone(bool watchOpen)
        {
            var b = Bosta;
            if (watchOpen) return b;
            return Rect.MinMaxRect(b.xMin, b.yMin, Mathf.Max(b.xMax, Pocket(WatchJob).xMax), b.yMax);
        }
        /// <summary>İŞ EMRİ alanı (Ek 4 · E3 11.8: k4b'nin formu [398, 292, 621, 205]; tarif ve hammadde bu alana bırakılır).</summary>
        public static Rect Order => R("board.layoutMm.order", 398, 292, 621, 205);
        /// <summary>Form kâğıdı (<c>e3_k4_is_emri</c>; İŞ EMRİ alanıyla aynı).</summary>
        public static Rect Sheet => R("board.layoutMm.sheet", 398, 292, 621, 205);
        /// <summary>Üç girdiye kadar yuvaların kapsadığı alan; yuvasız eski fişler buraya kırpılır.</summary>
        public static Rect Inputs => R("board.layoutMm.inputs", 414, 396, 332, 62);
        /// <summary>Girdi alanı <paramref name="used"/> yuvalı düzende (dört girdide <c>inputs4</c>).</summary>
        public static Rect InputsFor(int used) => used >= OrderSlotCount ? R("board.layoutMm.inputs4", 414, 396, 361, 62) : Inputs;
        /// <summary>Formdaki tarif şeridinin merkezi (Order_Recipe çapası; k4b [483, 336, 284, 49]).</summary>
        public static Vector2 Recipe => P("board.layoutMm.recipe", 625, 360.5f);
        /// <summary>KİŞİ DOSYASI: panoda açık kâğıt (Ek 4 · E3 11.7, K4-S2); tıklanınca dosya okuma pozunda açılır.</summary>
        public static Rect Folder => R("board.layoutMm.folder", 1032, 119, 302, 375);
        /// <summary>Kapalı dosya modelinin yüzü (Folder çapası): Ek 4 · E3 11.7'den beri kâğıdın ortasında, yerindeyken gizli (okuma pozuna buradan çıkar).</summary>
        public static Rect FolderFace => R("board.layoutMm.folderFace", 1118, 216.5f, 130, 180);
        /// <summary>HURDA kutusunun K4'teki izdüşümünün pano mm'si (sağ alt köşe, dirsek dahil; Ek 4 · E3 11.11'den beri pano düzleminin önünde
        /// zeytin cephane kutusu, çerçeveden taşar; kutunun 3B ölçüleri <c>board.k4.hurda</c>, bırakma hedefi ön yüz çarpıştırıcısı).</summary>
        public static Rect Hurda => R("board.layoutMm.hurda", 1122, 631, 276, 259);
        /// <summary>DEPO bandı (hammadde ve kitler; eşya buraya bırakılınca sahipsiz olur). Rev6 A3 · K4: pano 820'ye uzadığı için
        /// yüksekliği token (<c>depotH</c>, 446–600); altındaki KARAKTER GELİŞTİRME bandı DEPO sayılmaz.</summary>
        public static Rect Depot => new Rect(0, N("board.layoutMm.depotY", 504), InnerWidthMm, N("board.layoutMm.depotH", 101));
        /// <summary>DEPO · HAMMADDE ve DEPO · KULLANILABİLİR KİTLER bantları (Ek 4 · E3 11.9; krem kâğıt).</summary>
        public static Rect MaterialBand => R("board.layoutMm.materialBand", 212, 504, 423, 22);
        public static Rect KitBand => R("board.layoutMm.kitBand", 656, 504, 423, 22);
        public static Rect Back => R("board.layoutMm.header.back", 26, 25, 178, 50);
        public static Rect Title => R("board.layoutMm.header.title", 214, 27, 422, 53);
        public static Rect Slate => R("board.layoutMm.header.slate", 639, 22, 457, 57);
        public static Rect Flap => R("board.layoutMm.header.flap", 1107, 28, 223, 45);

        // ---------------------------------------------------------------- iş emri yuvaları (Rev6 A3 · K4)

        /// <summary>İş emrindeki en çok girdi yuvası (tarifin Σ Quantity'si; bugünkü tarifler en çok dört).</summary>
        public const int OrderSlotCount = 4;

        /// <summary>
        /// <paramref name="used"/> girdili formun i. yuvası (Ek 4 · E3 11.8, k4b): üç girdiye kadar sol kenar <c>orderSlotsX[i]</c>, boy
        /// <c>orderSlotSize</c> (102 × 62, adım 115 mm); dört girdide <c>orderSlotsX4[i]</c> × <c>orderSlotSize4</c> (85 × 62, adım 92 mm). Üst <c>orderSlotY</c>.
        /// </summary>
        public static Rect OrderSlot(int i, int used)
        {
            float y = N("board.layoutMm.orderSlotY", 396);
            if (used >= OrderSlotCount)
                return new Rect(N($"board.layoutMm.orderSlotsX4[{i}]", 414 + 92 * i), y, N("board.layoutMm.orderSlotSize4[0]", 85), N("board.layoutMm.orderSlotSize4[1]", 62));
            return new Rect(N($"board.layoutMm.orderSlotsX[{i}]", 414 + 115 * i), y, N("board.layoutMm.orderSlotSize[0]", 102), N("board.layoutMm.orderSlotSize[1]", 62));
        }

        /// <summary>Tek dizinli yer (kayıtlı sahnenin çerçeveleri): 0–2 üç girdili düzende, 3 dört girdili düzende.</summary>
        public static Rect OrderSlot(int i) => OrderSlot(i, Mathf.Max(3, i + 1));

        /// <summary>Çıktı kutusu (ad ve "n/m hazır · TÜR bekliyor"); dört girdide sağa kayar (<c>orderOutput4</c>).</summary>
        public static Rect OrderOutput => R("board.layoutMm.orderOutput", 813, 396, 190, 62);
        public static Rect OrderOutputFor(int used) => used >= OrderSlotCount ? R("board.layoutMm.orderOutput4", 830, 396, 173, 62) : OrderOutput;
        /// <summary>EKSİK damgasının (ve aynı yerde DURDU damgasının) kutusu (merkez 948,6; 360,8; −2,86°).</summary>
        public static Rect OrderMissing => R("board.layoutMm.orderMissing", 897.35f, 344.9f, 102.5f, 31.8f);
        /// <summary>KARAKTER GELİŞTİRME bandı (TXT_P_gelis) ve sağındaki dinamik ipucu satırı (sağa yaslı).</summary>
        public static Rect DevelopBand => R("board.layoutMm.develop.band", 214, 636, 625, 24);
        public static Rect DevelopHint => R("board.layoutMm.develop.hint", 520, 636, 294.3f, 24);
        /// <summary>KAYIPLAR klasörünün merkezi (gelişim bandının sağı; Ek 4 · E3 11.11: manila klasör [858, 627, 189, 225]).</summary>
        public static Vector2 LostCentre => P("board.layoutMm.lostCentre", 952, 740);

        static readonly float[] SeatAngles = { -1.2f, 0.8f, -0.6f, 1.4f };

        /// <summary><paramref name="used"/> girdili formda i. yuvaya oturan fişin merkezi ve açısı (sabit, okunur; serbest poz yok).</summary>
        public static Vector2 ChipSeat(int slot, int used, out float angleDeg)
        {
            int i = Mathf.Clamp(slot, 0, OrderSlotCount - 1);
            angleDeg = SeatAngles[i];
            return OrderSlot(i, Mathf.Max(used, i + 1)).center;
        }

        /// <summary>Tek dizinli yer (<see cref="OrderSlot(int)"/> gibi): 0–2 üç girdili, 3 dört girdili düzende.</summary>
        public static Vector2 ChipSeat(int slot, out float angleDeg) => ChipSeat(slot, Mathf.Max(3, slot + 1), out angleDeg);
        /// <summary>Kapalı defterin kapak merkezinin K4 izdüşümü (pano mm; Ek 4 · E3 11.11). Yalnız belge ve testlerin pano noktası; defter 3B.</summary>
        public static Vector2 Book => P("board.layoutMm.book", 88, 641);

        // ---------------------------------------------------------------- tarif kartı (Aşama 5 · R18b, [B])

        /// <summary>Tarif kartının boyu (token <c>cards.sizesMm.recipe</c>, 112 × 80 mm): defterden alınan kopya.</summary>
        public static Vector2 RecipeSizeMm => P("cards.sizesMm.recipe", 112, 80);
        /// <summary>Formdaki tarif şeridi (Ek 4 · E3 11.8, K4-S7; token <c>cards.sizesMm.recipeStrip</c>, 284 × 49 mm).</summary>
        public static Vector2 RecipeStripSizeMm => P("cards.sizesMm.recipeStrip", 284, 49);

        /// <summary>İş emrindeki tarif kartının seviyesi (fişlerin 0–1 seviyesiyle aynı düzlem; kart girdi alanıyla çakışmaz).</summary>
        public const float RecipeLevel = 1;

        /// <summary>
        /// İş emri üstünde tarif şeridi merkezinin serbest olabileceği dikdörtgen: formun TARİF satırı (Ek 4 · E3 11b düzeltmesi; k4b'de şerit
        /// TARİF satırında durur, form alanının ortasına bırakılan şerit girdi yuvalarını ve çıktıyı örtüyordu). Yatayda merkez tasarımın yerinden
        /// (<see cref="Recipe"/>: şeridin sol kenarı TARİF yazısının sağında) şeridin sağ kenarı EKSİK damgasına (<see cref="OrderMissing"/>, kendi
        /// açısıyla) değene dek; dikeyde formun kalın çizgisinin (<c>board.k4.order.ruleThick</c>) altıyla girdi yuvalarının üst kenarı
        /// (<c>orderSlotY</c>) arasında. Şeridin eğikliği (<c>board.k4.order.strip.angleDeg</c>) payı köşeleri de satırda tutar. Ölçüler var olan
        /// tokenlardan; satır şeritten darsa merkez tasarımın yerine iner. Yerleşim dosyasındaki eski serbest pozlar gösterilirken buraya kırpılır.
        /// </summary>
        public static Rect RecipeOnOrder
        {
            get
            {
                var home = Recipe;
                var half = RecipeStripSizeMm * 0.5f;
                float a = Mathf.Abs(N("board.k4.order.strip.angleDeg", -0.8f)) * Mathf.Deg2Rad;
                float hx = half.x * Mathf.Cos(a) + half.y * Mathf.Sin(a), hy = half.x * Mathf.Sin(a) + half.y * Mathf.Cos(a);
                var missing = OrderMissing;
                float ma = Mathf.Abs(N("board.k4.order.missing.angleDeg", -2.86f)) * Mathf.Deg2Rad;
                float missingLeft = missing.center.x - (missing.width * 0.5f * Mathf.Cos(ma) + missing.height * 0.5f * Mathf.Sin(ma));
                float rule = N("board.k4.order.ruleThick[1]", 327.1f) + N("board.k4.order.ruleThick[3]", 1.9f);
                float x0 = home.x, x1 = missingLeft - hx, y0 = rule + hy, y1 = N("board.layoutMm.orderSlotY", 396) - hy;
                if (x1 < x0) x1 = x0;
                if (y1 < y0) y0 = y1 = home.y;
                return Rect.MinMaxRect(x0, y0, x1, y1);
            }
        }

        /// <summary>Tarif kartı merkezini <see cref="RecipeOnOrder"/> içine kırpar (içtekine dokunulmaz).</summary>
        public static Vector2 ClampRecipe(Vector2 mm)
        {
            var r = RecipeOnOrder;
            return new Vector2(Mathf.Clamp(mm.x, r.xMin, r.xMax), Mathf.Clamp(mm.y, r.yMin, r.yMax));
        }
        public static float LockY => N("board.layoutMm.lockY", 286);

        // ---------------------------------------------------------------- deste

        /// <summary>
        /// Destenin yeri. GÖZETİM cebi açıkken (oyunda hep, <see cref="BoardSnapshot.WatchOpen"/>) <c>board.layoutMm.deck</c>, kapalıyken
        /// <c>board.layoutMm.deckNoWatch</c>. Ek 4 · E3 11.6 (cevap Q11): ikisi de BOŞTA panelinin içinde (731; 197); deste yüzü açık kalır.
        /// </summary>
        public static Vector2 Deck(bool watchOpen) =>
            watchOpen ? P("board.layoutMm.deck", 731, 197) : P("board.layoutMm.deckNoWatch", 731, 197);
        public static float HandLeftX => N("board.layoutMm.handLeft", 214);

        /// <summary>Açık eldeki kart aralığı: min(82, (deste x − elin sol ucu) / (n − 1)) mm (E3 11.6: 731 − 214 = 517 mm).</summary>
        public static float HandStep(int n, bool watchOpen)
        {
            float max = N("board.deck.maxStepMm", 82);
            return n <= 1 ? max : Mathf.Min(max, (Deck(watchOpen).x - HandLeftX) / (n - 1));
        }

        /// <summary>Kapalı destede j. kart (0 = üst): her alttaki 1 mm sağ-aşağı.</summary>
        public static Vector2 DeckClosed(int j, bool watchOpen) => Deck(watchOpen) + new Vector2(j, j);
        public static float DeckClosedLevel(int j, int n) => PocketLevel + (n - 1 - j) * 1.6f;

        /// <summary>Açık elde j. kart: üst kart destede kalır, diğerleri sola.</summary>
        public static Vector2 HandOpen(int j, int n, bool watchOpen)
        {
            var d = Deck(watchOpen);
            return new Vector2(d.x - j * HandStep(n, watchOpen), d.y);
        }
        public static float HandLevel(int j, int n) => PocketLevel + (n - 1 - j) * 2f;

        public static float DeckPerCardS => N("motion.board.deckPerCardS", 0.32f);
        public static float DeckGapS => N("motion.board.deckGapS", 0.07f);

        /// <summary>Açılırken sıradaki kartın (0 = ilk hareket eden) başlangıcı ve bitişi, saniye.</summary>
        public static float DeckStart(int order) => order * DeckGapS;
        public static float DeckEnd(int order) => DeckStart(order) + DeckPerCardS;

        // ---------------------------------------------------------------- kart ölçüleri ve eşya yığını

        /// <summary>Kişi kartının boyu (token <c>cards.sizesMm.person</c>, Rev6 3.23: 84 × 128 mm).</summary>
        public static Vector2 PersonSizeMm => P("cards.sizesMm.person", 84, 128);
        /// <summary>Eşya kartının boyu (token <c>cards.sizesMm.item</c>, 80 × 50 mm).</summary>
        public static Vector2 ItemSizeMm => P("cards.sizesMm.item", 80, 50);
        /// <summary>Depodaki eşyanın kit kartı yüzü (Ek 4 · E3 11.9; token <c>cards.sizesMm.itemDepot</c>, 122 × 70 mm).</summary>
        public static Vector2 ItemDepotSizeMm => P("cards.sizesMm.itemDepot", 122, 70);
        /// <summary>Hammadde stok kartı (Ek 4 · E3 11.9; token <c>cards.sizesMm.material</c>, 97 × 70 mm).</summary>
        public static Vector2 MaterialSizeMm => P("cards.sizesMm.material", 97, 70);
        /// <summary>Hammadde fişi (Ek 4 · E3 11.8; token <c>cards.sizesMm.chip</c>, 95 × 55 mm).</summary>
        public static Vector2 ChipSizeMm => P("cards.sizesMm.chip", 95, 55);
        /// <summary>Eski eşya şeridi (token <c>board.layoutMm.itemStripMm</c>, 14 mm). E3 11.5'ten beri yerleşimde kullanılmaz (belge kaydı).</summary>
        public static float ItemStripMm => N("board.layoutMm.itemStripMm", 14);
        /// <summary>Eşyanın cepteki yüzü: çip (token <c>cards.sizesMm.itemChip</c>, 72 × 26,5 mm; Ek 4 · E3 11.5, K4-S3).</summary>
        public static Vector2 ItemChipSizeMm => P("cards.sizesMm.itemChip", 72, 26.5f);

        static readonly float[] ItemLevels = { 2f, 1.1f, 0.2f };

        /// <summary>
        /// Ek 4 · E3 11.5 (K4-S3): kişinin eşyası kartın sağında çip sütunudur. <paramref name="row"/>. satırdaki çipin merkezi kişi
        /// merkezine göre mm (y aşağı): (itemColumn[0]; itemColumn[1] + itemColumn[2] · satır), token <c>board.layoutMm.itemColumn</c>
        /// [86, −49, 32,5]. Satır <see cref="ItemRow"/>'dan.
        /// </summary>
        public static Vector2 ItemOffsetMm(int row) =>
            new Vector2(N("board.layoutMm.itemColumn[0]", 86), N("board.layoutMm.itemColumn[1]", -49) + N("board.layoutMm.itemColumn[2]", 32.5f) * row);

        /// <summary>
        /// Eşyanın çip satırı: uzman ceplerinde (<see cref="IsFieldJob"/>) yuvasına göre sabit (kit 0, zırh 1, yardımcı 2; boş yuvanın
        /// kesik çerçevesi o satırda kalır), başka yerde (üretim, mutfak, deste, GÖZETİM, gelişim) sahibin eşyaları arasındaki sıkıştırılmış sıra.
        /// </summary>
        public static int ItemRow(string ownerJob, ItemSlotKind slot, int compressedIndex) =>
            IsFieldJob(ownerJob) ? Mathf.Clamp((int)slot, 0, 2) : Mathf.Clamp(compressedIndex, 0, 2);
        public static float ItemLevel(int n) => ItemLevels[Mathf.Clamp(n, 0, 2)];

        // ---------------------------------------------------------------- depo ve fişler

        public static Vector2 Material(int i) => new Vector2(N($"board.layoutMm.materialsX[{i}]", 263 + 105 * i), N("board.layoutMm.materialsY", 571));
        /// <summary>i. kit türünün yeri beş kit yığını da doluyken (ekipman yokken; kitsX, Kit_0..4 çapaları); depo yığınları her çizimde
        /// <see cref="DepotStackCentre"/> ile sıkıştırılır.</summary>
        public static Vector2 Kit(int i) => new Vector2(N($"board.layoutMm.kitsX[{i}]", 721 + 74.25f * i), N("board.layoutMm.kitsY", 571));

        /// <summary>
        /// Ek 4 · E3 11.9 (K4-S6): depodaki dolu yığınların c. sırasının (0 = en sol; önce kitler <see cref="KitKinds"/> sırasıyla, sonra ekipman)
        /// merkezi, <paramref name="n"/> dolu yığın varken: x = kitsX[0] + c · adım, adım = min(kitStepMax, (kitBand sağ kenarı − kit kartı/2 −
        /// kitsX[0]) / (n − 1)); y = kitsY. Boş yığın çizilmez.
        /// </summary>
        public static Vector2 DepotStackCentre(int c, int n)
        {
            float x0 = N("board.layoutMm.kitsX[0]", 721);
            float step = N("board.layoutMm.kitStepMax", 132);
            if (n > 1) step = Mathf.Min(step, (KitBand.xMax - ItemDepotSizeMm.x / 2f - x0) / (n - 1));
            return new Vector2(x0 + step * c, N("board.layoutMm.kitsY", 571));
        }

        /// <summary>Sıkıştırılmış yığında j. kart (0 = üst), 0,9 mm sağ-aşağı basamak.</summary>
        public static Vector2 DepotStackCard(int c, int n, int j) => DepotStackCentre(c, n) + new Vector2(0.9f * j, 0.9f * j);
        /// <summary>Kit yığınında j. kart (0 = en alttaki çizilen), seviye 2 − j.</summary>
        public static Vector2 KitCard(int kit, int j) => Kit(kit) + new Vector2(0.9f * j, 0.9f * j);
        public static float KitLevel(int j) => 2 - j;
        /// <summary>×n etiketinin yeri (kit merkezinin sağ altı).</summary>
        public static Vector2 KitCount(int kit) => Kit(kit) + new Vector2(26, 34);

        static readonly float[] GearXFallback = { 424, 506, 588, 670, 752, 834, 916 };

        /// <summary>
        /// Tesis aşama 9 (K18): ekipman yığınının çapası, kit sırasının altında ikinci sıra (token <c>board.layoutMm.gearX/gearY</c>; kart
        /// 80 × 50 mm, y 546–596, x 419–991: hammadde kartlarının, kit sayaçlarının (y ≈ 536) ve hurda kutusunun dışında).
        /// </summary>
        public static Vector2 Gear(int i) =>
            new Vector2(N($"board.layoutMm.gearX[{i}]", GearXFallback[Mathf.Clamp(i, 0, GearXFallback.Length - 1)]), N("board.layoutMm.gearY", 587));
        /// <summary>Ekipman yığınında j. kart (0 = üst), kit yığınıyla aynı kayma.</summary>
        public static Vector2 GearCard(int gear, int j) => Gear(gear) + new Vector2(0.9f * j, 0.9f * j);

        // Ek 4 · E3 11.8: yuvasız (eski) fişin yerleri yeni girdi alanında (414–746 × 396–458)
        static readonly Vector3[] ChipSpots = { new Vector3(465, 425, -4), new Vector3(580, 432, 3), new Vector3(695, 425, -2), new Vector3(522, 440, 5) };

        /// <summary>
        /// Yuvasız (eski) fişin kendiliğinden yeri (mm) ve açısı (derece); dört yer döner, seviye i % 2. Rev6 A3 · K4'ten beri fiş
        /// yuvasına oturur (<see cref="ChipSeat"/>); bu yer yalnız yuvası olmayan fiş için (girdi alanına kırpılır).
        /// </summary>
        public static Vector2 ChipSpot(int i, out float angleDeg, out float level)
        {
            var s = ChipSpots[i % ChipSpots.Length];
            int lap = i / ChipSpots.Length;
            angleDeg = s.z;
            level = (i % 2) + lap * 0.7f;
            return new Vector2(s.x + lap * 3, s.y + lap * 3);
        }

        // ---------------------------------------------------------------- isabet

        /// <summary>
        /// Pano yüzündeki noktanın bölgesi (sürüklenen kartın türüne göre geçerli olanlar): kişi için cepler ve BOŞTA, eşya ve fiş
        /// için DEPO bandı, stok kartı için İŞ EMRİ. Hurda ve kişi kartı hedefleri çarpıştırıcıyla çözülür (çıkıntılı), burada yok.
        /// Tarif kartı (Aşama 5 · [B]): İŞ EMRİ içi <see cref="BoardTargetKind.Order"/>, dışı her yer <see cref="BoardTargetKind.Book"/>
        /// (deftere dön: kopya için komutsuz dönüş, formdaki kart için iptal).
        /// <paramref name="watchOpen"/> yanlışsa GÖZETİM cebi yoktur, yeri BOŞTA'dır (<see cref="BostaZone"/>).
        /// </summary>
        public static BoardTarget ZoneAt(Vector2 mm, BoardCardKind dragged, bool watchOpen = true)
        {
            switch (dragged)
            {
                case BoardCardKind.Person:
                    foreach (var job in Jobs) if (PocketOpen(job, watchOpen) && Pocket(job).Contains(mm)) return BoardTarget.Pocket(job);
                    if (BostaZone(watchOpen).Contains(mm)) return BoardTarget.Bosta();
                    return BoardTarget.None;
                case BoardCardKind.Item:
                case BoardCardKind.Chip:
                    return Depot.Contains(mm) ? BoardTarget.Store() : BoardTarget.None;
                case BoardCardKind.Material:
                    return Order.Contains(mm) ? BoardTarget.Order() : BoardTarget.None;
                case BoardCardKind.Recipe:
                    return Order.Contains(mm) ? BoardTarget.Order() : BoardTarget.Book();
                default:
                    return BoardTarget.None;
            }
        }
    }
}
