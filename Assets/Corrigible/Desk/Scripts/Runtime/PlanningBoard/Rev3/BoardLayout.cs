using System.Collections.Generic;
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
    /// kuralının istisnası, adim_11a.md). Eşyalar kişi fişinin altında kit kâğıtları (<see cref="ItemOffsetMm"/>,
    /// <see cref="KitPaperLayout"/>; Ek5-F4).</para>
    /// <para>Ek 4 · E3 11b (k4.md §4.6–§4.9, k4b.js): KİŞİ DOSYASI panoda açık kâğıt (<see cref="Folder"/>); KARAKTER GELİŞTİRME bandı ve iki paneli tasarımın yerinde.</para>
    /// <para>Ek 5 · Ek5-F3: kişi kartı yatay fiş (200 × 116 px), cebinin eğimiyle (<see cref="CardAngle"/>) ve kâğıt derinliğinde
    /// (<see cref="PersonLevel"/>) durur. Ek5-F6: İŞ EMRİ tek kâğıt (668 × 154 px); üç girdiye kadar 104 × 70 px yuva, dört girdide 78 px
    /// (<see cref="OrderSlot(int, int)"/>), çıktı tarif kartının kendisi (<see cref="Recipe"/>, 220 × 70 px). Ek5-F8: DEPO'nun hammadde kartı 112 × 76 px, kit kartı 140 × 76 px; kit ve ekipman
    /// yığınları aynı alanda (<see cref="DepotStack"/>).</para>
    /// </summary>
    public static class BoardLayout
    {
        /// <summary>Pano yüzünün (baskı) model yerelindeki z'si.</summary>
        public const float FaceZ = -0.014f;
        public const float InnerLeft = -0.545f, InnerTop = 1.609f;
        public const float InnerWidthMm = 1360, InnerHeightMm = 870;
        /// <summary>
        /// Model çapalarının cep adları ve karşılık gelen Core görevleri (aynı sırayla). GÖZETİM (tesis aşama 5, dinleme nöbeti) yalnız
        /// cebi açıkken (<c>BoardDropRules.WatchOpen</c>; oyunda hep) görünür ve hedeftir (<see cref="WatchJob"/>, <see cref="PocketOpen"/>).
        /// Son ikisi KARAKTER GELİŞTİRME yuvaları (kayıt 24, Rev6 S25; <see cref="IsDevelopJob"/>): cep, kâğıdın tamamıdır, kişi
        /// fişi kâğıdın solundaki yuvaya oturur.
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
        /// Tesis aşama 9: ekipman türleri (yedi, Core sırası <c>FacilityGear.Kinds</c>); depoda kit yığınlarının ardından aynı ızgarada, yalnız
        /// türün depoda kartı varken (<see cref="BoardSnapshot.Gear"/>; Ek5-F8).
        /// </summary>
        public static readonly string[] GearKinds = Corrigible.Core.FacilityGear.Kinds;

        static float N(string key, float fallback)
        {
            var t = SiginakTheme.Active;
            return t != null ? t.NumberOf(key, fallback) : fallback;
        }

        // Yerler kart sürüklenirken her karede okunur: birleştirilen anahtarlar bir kez kurulur (Ek5-F3; bellek ayrılmasın)
        static readonly Dictionary<string, string[]> Elements = new Dictionary<string, string[]>();
        static readonly Dictionary<(string, string), string> Joined = new Dictionary<(string, string), string>();

        static string[] Of(string key)
        {
            if (!Elements.TryGetValue(key, out var k)) Elements[key] = k = new[] { key + "[0]", key + "[1]", key + "[2]", key + "[3]" };
            return k;
        }

        static string Key(string path, string name)
        {
            if (!Joined.TryGetValue((path, name), out var k)) Joined[(path, name)] = k = path + name;
            return k;
        }

        static Rect R(string key, float x, float y, float w, float h)
        {
            var k = Of(key);
            return new Rect(N(k[0], x), N(k[1], y), N(k[2], w), N(k[3], h));
        }

        static Vector2 P(string key, float x, float y)
        {
            var k = Of(key);
            return new Vector2(N(k[0], x), N(k[1], y));
        }

        // ---------------------------------------------------------------- dönüşüm

        public static Vector3 MmToLocal(Vector2 mm, float z) => new Vector3(InnerLeft + mm.x / 1000f, InnerTop - mm.y / 1000f, z);

        public static Vector2 LocalToMm(Vector3 local) => new Vector2((local.x - InnerLeft) * 1000f, (InnerTop - local.y) * 1000f);

        /// <summary>
        /// Ek 5 · K4 (Ek5-F1): kâğıdın pano yüzünden uzaklığı (token <c>board.layoutMm.paperLiftMm</c>, 0,5 mm) ve model yerelindeki z'si. Yeni kâğıtlar
        /// (F2–F9) ve Ek 4'ün kâğıt mesh'leri (<c>board.k4.z.paper</c>, Ek5-F2'den beri −0,0145) buna oturur.
        /// </summary>
        public static float PaperLiftMm => N("board.layoutMm.paperLiftMm", 0.5f);
        public static float PaperZ => FaceZ - PaperLiftMm / 1000f;

        /// <summary>
        /// Ek 5 · K4: tasarımın karesinde (1920 × 1080) 1 mm'nin pikseli ve iç alanın sol üst köşesi, kâğıt düzleminde (<see cref="PaperZ"/>)
        /// <c>Cam_K4</c>'ten ölçüldü (token <c>board.k4v8.pxPerMm</c>, <c>originPx</c>). <c>board.k4v8.px</c>'in ölçüleri bunlarla mm olur.
        /// </summary>
        public static float PxPerMm => N("board.k4v8.pxPerMm", 1.13234f);
        public static Vector2 OriginPx => P("board.k4v8.originPx", 190.014f, 30.449f);
        public static Vector2 PxToMm(Vector2 px) => (px - OriginPx) / PxPerMm;
        public static Rect PxToMm(Rect px) => new Rect(PxToMm(px.position), px.size / PxPerMm);
        public static Vector2 MmToPx(Vector2 mm) => OriginPx + mm * PxPerMm;

        /// <summary>
        /// Seviyedeki kartın kökünün z'si (seviye büyüdükçe öne). Ek 5 · Ek5-V248: dinlenen kâğıdın ön yüzü pano yüzünden <see cref="PaperLiftMm"/>
        /// önde durur, kâğıt üstündeki <c>board.k4v8.liftMm.onPaper</c>'da; kart seviyeleri (bugün 0,3–2,4 mm) parçayı yapan adımda (F3–F9) oraya iner.
        /// </summary>
        public static float CardZ(float level) => FaceZ - 0.0003f - 0.0007f * level;

        /// <summary>Ön yüzü panonun <paramref name="mm"/> önünde duran kartın seviyesi (<see cref="CardZ"/>'nin tersi).</summary>
        public static float LevelAt(float mm) => (mm - 0.3f) / 0.7f;

        /// <summary>Cepteki kişi fişinin seviyesi: bütün kâğıtlar gibi <see cref="PaperLiftMm"/> önde (Ek5-V248).</summary>
        public static float PocketLevel => LevelAt(PaperLiftMm);

        /// <summary>Gelişim yuvasındaki fişin seviyesi: panelin kâğıdının üstünde (<c>board.k4v8.liftMm.onPaper</c>, 1,0 mm; Ek5-V248).</summary>
        public static float DevelopLevel => LevelAt(N("board.k4v8.liftMm.onPaper", 1f));

        /// <summary>Görevin cebindeki kişi fişinin seviyesi.</summary>
        public static float PersonLevel(string job) => IsDevelopJob(job) ? DevelopLevel : PocketLevel;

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
            { 26.5f, 114.4f, 189, 194.3f }, { 224.3f, 114.4f, 189, 194.3f }, { 422.1f, 114.4f, 189, 194.3f },
            { 26.5f, 342.3f, 189, 113 }, { 224.3f, 342.3f, 189, 113 }, { 823.1f, 114.4f, 189, 171.3f },
            { 211.9f, 672.5f, 419.5f, 173.1f }, { 645.6f, 672.5f, 419.5f, 173.1f },
        };

        static readonly float[,] CentreFallback = { { 121, 174.5f }, { 318.8f, 174.5f }, { 516.6f, 174.5f }, { 121, 398.8f }, { 318.8f, 398.8f }, { 917.6f, 174.5f }, { 316.1f, 778.5f }, { 749.8f, 778.5f } };

        /// <summary>Uzman (saha) cebi mi: tek, emp, ana. Bu ceplerde kit kâğıtları yuvalarına göre sabit satırlardadır (<see cref="ItemRow"/>).</summary>
        public static bool IsFieldJob(string job) => job == "tek" || job == "emp" || job == "ana";

        /// <summary>Cep bu panoda açık mı: GÖZETİM yalnız <paramref name="watchOpen"/> iken (BoardDropRules.WatchOpen; oyunda hep), ötekiler
        /// (gelişim yuvaları dahil) her zaman.</summary>
        public static bool PocketOpen(string job, bool watchOpen) => SlotIndexOfJob(job) >= 0 && (watchOpen || job != WatchJob);

        /// <summary>KARAKTER GELİŞTİRME yuvasının görevi mi (gelisim_har, gelisim_can).</summary>
        public static bool IsDevelopJob(string job) => Corrigible.Core.PlanningBoardData.IsDevelop(job);

        /// <summary>Cep dikdörtgeni (Core görevine göre). Gelişim yuvasında kâğıdın tamamı (475 × 196 px; Ek5-F9).</summary>
        public static Rect Pocket(string job)
        {
            int i = SlotIndexOfJob(job);
            if (i < 0) return default;
            return R(Key("board.layoutMm.pockets.", Slots[i]), PocketFallback[i, 0], PocketFallback[i, 1], PocketFallback[i, 2], PocketFallback[i, 3]);
        }

        /// <summary>
        /// Cebin ya da BOŞTA'nın bandı (token <c>board.k4v8.px.band.*</c>). Ek5-F2'den beri bant cebin dışında, üstündedir; gelişim yuvasının bandı yok
        /// (başlığı <see cref="DevelopBand"/>, hedef değil).
        /// </summary>
        static Rect Band(string slot) => PxToMm(R(Key("board.k4v8.px.band.", slot), 0, 0, 0, 0));

        /// <summary>
        /// Nokta cebin bırakma yerinde mi: cep ya da adının yazdığı bant (eski cep bandı kapsıyordu; kart bandın üstüne bırakılınca da oturur).
        /// Görünen hedef çerçevesi yalnız ceptir (<see cref="Pocket"/>).
        /// </summary>
        public static bool OverPocket(string job, Vector2 mm) =>
            SlotIndexOfJob(job) >= 0 && (Pocket(job).Contains(mm) || Band(SlotOfJob(job)).Contains(mm));

        /// <summary>Nokta BOŞTA'nın bırakma yerinde mi: <see cref="BostaZone"/> ya da bandı (GÖZETİM kapalıyken onun bandı da).</summary>
        public static bool OverBosta(Vector2 mm, bool watchOpen) =>
            BostaZone(watchOpen).Contains(mm) || Band("bosta").Contains(mm) || (!watchOpen && Band(SlotOfJob(WatchJob)).Contains(mm));

        static readonly float[] TiltFallback = { -0.46f, 0.34f, -0.23f, 0.29f, -0.34f, 0.23f };

        /// <summary>
        /// Cepteki fişin açısı (Unity derecesi). Eğim cebe bağlıdır, kişiye değil (Ek5-F3; token <c>board.k4v8.tiltDeg.*</c>, gelişim yuvasında
        /// <c>develop</c>); tasarımda saat yönü artıdır, kamera −z'den baktığı için Unity'de işaret tersine döner.
        /// </summary>
        public static float CardAngle(string job)
        {
            int i = SlotIndexOfJob(job);
            if (i < 0) return 0f;
            return -(IsDevelopJob(job) ? N("board.k4v8.tiltDeg.develop", -0.57f) : N(Key("board.k4v8.tiltDeg.", Slots[i]), TiltFallback[i]));
        }

        /// <summary>Cepteki kişi kartının merkezi.</summary>
        public static Vector2 CardCentre(string job)
        {
            int i = SlotIndexOfJob(job);
            if (i < 0) return default;
            return P(Key("board.layoutMm.cardCentres.", Slots[i]), CentreFallback[i, 0], CentreFallback[i, 1]);
        }

        public static Rect Bosta => R("board.layoutMm.bosta", 625.2f, 114.4f, 189, 171.3f);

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
        /// <summary>İŞ EMRİ alanı (tarif ve hammadde bu alana bırakılır) ve form kâğıdı.</summary>
        public static Rect Order => R("board.layoutMm.order", 425.7f, 319.3f, 589.9f, 136);
        public static Rect Sheet => R("board.layoutMm.sheet", 425.7f, 319.3f, 589.9f, 136);
        /// <summary>Yuvaların kapsadığı alan (üç ve dört girdide aynı); yuvasız eski fişler buraya kırpılır.</summary>
        public static Rect Inputs => R("board.layoutMm.inputs", 446.8f, 377.6f, 293.2f, 61.8f);
        /// <summary>Formdaki tarif kartının merkezi (Order_Recipe çapası): kart hep burada durur.</summary>
        public static Vector2 Recipe => P("board.layoutMm.recipe", 897.2f, 408.5f);
        /// <summary>KİŞİ DOSYASI'nın panodaki kâğıdı (Ek5-F7: <c>board.k4v8.px.folder.paper</c>); tıklanınca dosya okuma pozunda açılır.</summary>
        public static Rect Folder => R("board.layoutMm.folder", 1029.7f, 96.7f, 309.1f, 358.5f);
        /// <summary>Kapalı dosya modelinin yüzü (Folder çapası): kâğıdın ortasında, yerindeyken gizli (okuma pozuna buradan çıkar).</summary>
        public static Rect FolderFace => R("board.layoutMm.folderFace", 1119.25f, 185.95f, 130, 180);
        /// <summary>HURDA kutusunun K4'teki izdüşümünün pano mm'si (sağ alt köşe, dirsek dahil; Ek 4 · E3 11.11'den beri pano düzleminin önünde
        /// zeytin cephane kutusu, çerçeveden taşar; kutunun 3B ölçüleri <c>board.k4.hurda</c>, bırakma hedefi ön yüz çarpıştırıcısı).</summary>
        public static Rect Hurda => R("board.layoutMm.hurda", 1122, 631, 276, 259);
        /// <summary>DEPO'nun bırakma alanı: bantların üstünden rafın dirseklerine (px y 600–740), panonun eninde; eşya buraya bırakılınca sahipsiz olur.
        /// Altındaki KARAKTER GELİŞTİRME bandı ve HURDA'nın kapağı DEPO sayılmaz.</summary>
        public static Rect Depot => new Rect(0, N("board.layoutMm.depotY", 503), InnerWidthMm, N("board.layoutMm.depotH", 124));
        /// <summary>DEPO'nun görünen yeri (iki bant, kartlar, raf): bırakma çerçevesi ve rehberin işareti; bırakma alanı daha geniş (<see cref="Depot"/>).</summary>
        public static Rect DepotFrame => Rect.MinMaxRect(MaterialBand.xMin, Depot.yMin, KitBand.xMax, Depot.yMax);
        /// <summary>HAMMADDE ve KİTLER bantları (Ek5-F8; <c>board.k4v8.px.band</c>).</summary>
        public static Rect MaterialBand => R("board.layoutMm.materialBand", 211.9f, 503, 422.1f, 26.5f);
        public static Rect KitBand => R("board.layoutMm.kitBand", 656.2f, 503, 422.1f, 26.5f);
        public static Rect Back => R("board.layoutMm.header.back", 26, 25, 178, 50);
        public static Rect Title => R("board.layoutMm.header.title", 214.6f, 26.1f, 421.4f, 55.5f);
        public static Rect Slate => R("board.layoutMm.header.slate", 639, 22, 457, 57);
        public static Rect Flap => R("board.layoutMm.header.flap", 1107, 28, 223, 45);

        // ---------------------------------------------------------------- iş emri yuvaları (Rev6 A3 · K4)

        /// <summary>İş emrindeki en çok girdi yuvası (tarifin Σ Quantity'si; bugünkü tarifler en çok dört).</summary>
        public const int OrderSlotCount = 4;

        /// <summary>
        /// <paramref name="used"/> girdili formun i. yuvası: üç girdiye kadar sol kenar <c>orderSlotsX[i]</c>, boy <c>orderSlotSize</c> (104 × 70 px, adım
        /// 114); dört girdide <c>orderSlotsX4[i]</c> × <c>orderSlotSize4</c> (78 × 70 px, aynı alanda; Ek5-V33). Üst <c>orderSlotY</c>.
        /// </summary>
        public static Rect OrderSlot(int i, int used)
        {
            float y = N("board.layoutMm.orderSlotY", 377.6f);
            if (used >= OrderSlotCount)
                return new Rect(N($"board.layoutMm.orderSlotsX4[{i}]", 446.8f + 74.77f * i), y, N("board.layoutMm.orderSlotSize4[0]", 68.9f), N("board.layoutMm.orderSlotSize4[1]", 61.8f));
            return new Rect(N($"board.layoutMm.orderSlotsX[{i}]", 446.8f + 100.7f * i), y, N("board.layoutMm.orderSlotSize[0]", 91.8f), N("board.layoutMm.orderSlotSize[1]", 61.8f));
        }

        /// <summary>Damganın kutusu (EKSİK, DURDU, HAZIR, ilerleme; merkez (1244, 421) px, eğimi token <c>board.k4v8.px.order.missing.deg</c>).</summary>
        public static Rect OrderMissing => R("board.layoutMm.orderMissing", 876, 329.9f, 109.5f, 30);
        /// <summary>KARAKTER GELİŞTİRME bandı (TXT_P_gelis), iki kâğıdın üstünde boydan boya.</summary>
        public static Rect DevelopBand => R("board.layoutMm.develop.band", 211.9f, 637.2f, 853.1f, 26.5f);

        /// <summary><paramref name="used"/> girdili formda i. yuvaya oturan fişin merkezi; fiş yuvanın kâğıdıdır, eğimsiz oturur.</summary>
        public static Vector2 ChipSeat(int slot, int used)
        {
            int i = Mathf.Clamp(slot, 0, OrderSlotCount - 1);
            return OrderSlot(i, Mathf.Max(used, i + 1)).center;
        }

        /// <summary>Kapalı defterin kapak merkezinin K4 izdüşümü (pano mm; Ek 4 · E3 11.11). Yalnız belge ve testlerin pano noktası; defter 3B.</summary>
        public static Vector2 Book => P("board.layoutMm.book", 88, 641);

        // ---------------------------------------------------------------- tarif kartı (Aşama 5 · R18b, [B])

        /// <summary>Tarif kartının boyu (token <c>cards.sizesMm.recipe</c>, 112 × 80 mm): defterden alınan kopya.</summary>
        public static Vector2 RecipeSizeMm => P("cards.sizesMm.recipe", 112, 80);
        /// <summary>Formdaki tarif kartı, emrin çıktısı (token <c>cards.sizesMm.recipeStrip</c>, 220 × 70 px; Ek5-F6).</summary>
        public static Vector2 RecipeStripSizeMm => P("cards.sizesMm.recipeStrip", 194.3f, 61.8f);

        /// <summary>İş emrindeki tarif kartının ve yuvalardaki fişlerin seviyesi: kâğıt üstünde duran kâğıt (<c>board.k4v8.liftMm.onPaper</c>, 1 mm).</summary>
        public static float RecipeLevel => ChipLevel;
        public static float ChipLevel => LevelAt(N("board.k4v8.liftMm.onPaper", 1f));

        // ---------------------------------------------------------------- deste

        /// <summary>
        /// Destenin yeri: üst kâğıdın ortası. GÖZETİM cebi açıkken (oyunda hep, <see cref="BoardSnapshot.WatchOpen"/>) <c>board.layoutMm.deck</c>,
        /// kapalıyken <c>board.layoutMm.deckNoWatch</c>; ikisi aynı yer.
        /// </summary>
        public static Vector2 Deck(bool watchOpen) =>
            watchOpen ? P("board.layoutMm.deck", 718, 172.7f) : P("board.layoutMm.deckNoWatch", 718, 172.7f);

        /// <summary>Kapalı destede görünen arka yüz sayısı (Ek5-V32: n ≥ 1'de hep üç) ve kâğıtların kayması (px, sağ-aşağı).</summary>
        public static int DeckSheets => Mathf.Max(1, Mathf.RoundToInt(N("board.k4v8.px.deck.count", 3)));
        static Vector2 DeckStepMm => P("board.k4v8.px.deck.step", 3, 3) / PxPerMm;

        /// <summary>Kapalı destede j. kâğıdın (0 = üst) yeri ve seviyesi: üstteki <see cref="PaperLiftMm"/>'de, alttakiler yığın adımıyla arkada
        /// (Ek5-V248). Sonraki kişiler en alttaki kâğıdın yerinde bekler (yüzleri gizli, <see cref="BostaDeckView"/>).</summary>
        public static Vector2 DeckClosed(int j, bool watchOpen) => Deck(watchOpen) + DeckStepMm * Mathf.Clamp(j, 0, DeckSheets - 1);
        public static float DeckClosedLevel(int j) => LevelAt(PaperLiftMm - N("board.k4v8.liftMm.stackStep", 0.15f) * Mathf.Clamp(j, 0, DeckSheets - 1));

        // ---------------------------------------------------------------- açık el (Ek5-F5; token board.k4v8.hand)

        /// <summary>Açık elin sol sütununun merkezi.</summary>
        public static float HandLeftX => N("board.layoutMm.handLeft", 121);
        static int HandColumns => Mathf.Max(2, Mathf.RoundToInt(N("board.k4v8.hand.columns", 4)));
        static int HandRows => Mathf.Max(1, Mathf.RoundToInt(N("board.k4v8.hand.rows", 2)));

        /// <summary>
        /// Açık elde j. kartın yeri; fişler ve kit kâğıtları örtüşmez. Üst kart destenin yerinde kalır, sıra sola gider (sütunlar destenin sütunundan
        /// <see cref="HandLeftX"/>'e eşit aralıklı), sonra alt sıra; ızgaradan artanlar destenin sağında, GÖZETİM sütununda (dokuzuncu ve onuncu kişi).
        /// </summary>
        public static Vector2 HandOpen(int j, bool watchOpen)
        {
            var d = Deck(watchOpen);
            int columns = HandColumns, rows = HandRows, grid = columns * rows;
            float rowMm = N("board.k4v8.hand.rowPx", 190) / PxPerMm;
            if (j >= grid) return d + new Vector2(N("board.k4v8.hand.sideMm", 199.6f) * (1 + (j - grid) / rows), rowMm * ((j - grid) % rows));
            return new Vector2(d.x - j % columns * (d.x - HandLeftX) / (columns - 1), d.y + rowMm * (j / columns));
        }

        /// <summary>Açık elde j. kartın seviyesi: panodaki her eşyanın önünde, üst kart en önde (yolda kartlar birbirinin içinden geçmez).</summary>
        public static float HandLevel(int j, int n) =>
            LevelAt(N("board.k4v8.hand.baseMm", 3) + N("board.k4v8.hand.stepMm", 1.4f) * Mathf.Max(0, n - 1 - j));

        public static float DeckPerCardS => N("motion.board.deckPerCardS", 0.32f);
        public static float DeckGapS => N("motion.board.deckGapS", 0.07f);

        /// <summary>Açılırken sıradaki kartın (0 = ilk hareket eden) başlangıcı ve bitişi, saniye.</summary>
        public static float DeckStart(int order) => order * DeckGapS;
        public static float DeckEnd(int order) => DeckStart(order) + DeckPerCardS;

        // ---------------------------------------------------------------- kart ölçüleri ve eşya yığını

        /// <summary>Kişi fişinin boyu (token <c>cards.sizesMm.person</c>, Ek5-F3: 176,6 × 102,4 mm = 200 × 116 px).</summary>
        public static Vector2 PersonSizeMm => P("cards.sizesMm.person", 176.6f, 102.4f);
        /// <summary>Depodaki kit kartı (token <c>cards.sizesMm.itemDepot</c>, 140 × 76 px; Ek5-F8); çok türde küçülür (<see cref="DepotStack"/>).</summary>
        /// <summary>Depodaki kit kartının boyu: kayıt 28'den beri kişinin altındaki kit kâğıdınınki (<see cref="ItemChipSizeMm"/>).</summary>
        public static Vector2 ItemDepotSizeMm => ItemChipSizeMm;
        /// <summary>Hammadde kartı (token <c>cards.sizesMm.material</c>, 112 × 76 px; Ek5-F8) ve seviyesi (Ek5-V248).</summary>
        public static Vector2 MaterialSizeMm => P("cards.sizesMm.material", 98.9f, 67.1f);
        public static float MaterialLevel => PocketLevel;
        /// <summary>Hammadde fişi, yuvanın dolu kâğıdı (token <c>cards.sizesMm.chip</c>, 104 × 70 px); dört girdide yuvayla daralır.</summary>
        public static Vector2 ChipSizeMm => P("cards.sizesMm.chip", 91.8f, 61.8f);
        /// <summary>Eski eşya şeridi (token <c>board.layoutMm.itemStripMm</c>, 14 mm). E3 11.5'ten beri yerleşimde kullanılmaz (belge kaydı).</summary>
        public static float ItemStripMm => N("board.layoutMm.itemStripMm", 14);
        /// <summary>Eşyanın sahibindeki yüzü: kit kâğıdı (token <c>cards.sizesMm.itemChip</c>, 176,6 × 23 mm = 200 × 26 px; Ek5-F4).</summary>
        public static Vector2 ItemChipSizeMm => P("cards.sizesMm.itemChip", 176.6f, 23);

        /// <summary>
        /// Kişinin eşyası fişin altında durur: <paramref name="row"/>. kit kâğıdının merkezi, fişin merkezine göre mm (y aşağı), token
        /// <c>board.layoutMm.itemColumn</c> [x, y, satır adımı]. Tasarımın iki satırı budur; üç kâğıt, sarmış ad ve dar yer için
        /// <see cref="KitPaperLayout.Stack"/>. Satır <see cref="ItemRow"/>'dan.
        /// </summary>
        public static Vector2 ItemOffsetMm(int row) =>
            new Vector2(N("board.layoutMm.itemColumn[0]", 0), N("board.layoutMm.itemColumn[1]", 68) + N("board.layoutMm.itemColumn[2]", 25.6f) * row);

        /// <summary>
        /// Eşyanın satırı: sahibin eşyaları arasındaki sıra (kitler, sonra zırh, sonra yardımcılar). Kayıt 28'den beri kadro cebinde de yuvalar
        /// türe bağlı değildir: üç satırın her biri herhangi bir eşya, boş kalan satırların kesik çerçevesi altta durur.
        /// </summary>
        public static int ItemRow(int compressedIndex) => Mathf.Clamp(compressedIndex, 0, KitPaperLayout.MaxRows - 1);
        /// <summary>Kit kâğıdının seviyesi: fiş gibi <see cref="PaperLiftMm"/> önde (Ek5-V248); sıkışık dizide alttakiler arkada (<see cref="KitRow.FrontMm"/>).</summary>
        public static float ItemLevel(int n) => PocketLevel;

        // ---------------------------------------------------------------- depo ve fişler

        public static Vector2 Material(int i) => new Vector2(N($"board.layoutMm.materialsX[{i}]", 264.9f + 106 * i), N("board.layoutMm.materialsY", 570.1f));

        /// <summary>
        /// Depoda <paramref name="n"/> dolu yığın varken c. kit kartının yeri (0 = ilk; önce kitler <see cref="KitKinds"/> sırasıyla, sonra ekipman).
        /// Kayıt 28: kart kişinin altındaki kit kâğıdının boyundadır (<see cref="ItemChipSizeMm"/>, 200 × 26 px); <c>depot.chip.max</c> türe kadar
        /// <c>depot.chip.columns</c> sütunda satır satır dizilir (<see cref="DepotArea"/>, KİTLER bandının altından). Daha çok türde kartlar aynı alanda
        /// üç sütunlu ızgaraya dizilir: örtüşmezler, rafı ve KİTLER bandının enini aşmazlar (token <c>board.k4v8.depot</c>; Ek5-S132).
        /// </summary>
        public static Rect DepotStack(int c, int n)
        {
            var area = DepotArea;
            if (n <= DepotChipMax)
            {
                var size = ItemChipSizeMm;
                var chipGap = P("board.k4v8.depot.chip.gap", 8, 2) / PxPerMm;
                return new Rect(area.position + Vector2.Scale(size + chipGap, new Vector2(c % DepotChipColumns, c / DepotChipColumns)), size);
            }
            int rows = DepotRows(n), columns = DepotColumns;
            var gap = P("board.k4v8.depot.gap", 5, 2) / PxPerMm;
            var cell = new Vector2((area.width - gap.x * (columns - 1)) / columns, (area.height - gap.y * (rows - 1)) / rows);
            return new Rect(area.position + Vector2.Scale(cell + gap, new Vector2(c % columns, c / columns)), cell);
        }

        /// <summary>Kit kartlarının alanı (mm, y aşağı): KİTLER bandının <c>depot.chip.top</c> px altından, tasarımın ilk kit kartının sol kenarından
        /// (<c>px.kit.card[0]</c>) bandın sağ payına (<c>depot.right</c>) dek; boyu satırlarca kit kâğıdı ve araları.</summary>
        public static Rect DepotArea
        {
            get
            {
                float left = PxToMm(new Vector2(N("board.k4v8.px.kit.card[0]", 938), 0)).x;
                float top = KitBand.yMax + N("board.k4v8.depot.chip.top", 2) / PxPerMm;
                float right = KitBand.xMax - N("board.k4v8.depot.right", 5) / PxPerMm;
                int rows = Mathf.CeilToInt(DepotChipMax / (float)DepotChipColumns);
                float height = ItemChipSizeMm.y * rows + P("board.k4v8.depot.chip.gap", 8, 2).y / PxPerMm * (rows - 1);
                return new Rect(left, top, right - left, height);
            }
        }

        static int DepotColumns => Mathf.Max(1, Mathf.RoundToInt(N("board.k4v8.depot.columns", 3)));
        static int DepotChipColumns => Mathf.Max(1, Mathf.RoundToInt(N("board.k4v8.depot.chip.columns", 2)));
        /// <summary>Kit kâğıdı boyunda dizilen en çok tür sayısı (ötesi ızgara).</summary>
        public static int DepotChipMax => Mathf.Max(1, Mathf.RoundToInt(N("board.k4v8.depot.chip.max", 6)));
        /// <summary>Depodaki kit kartlarının satır sayısı: kit kâğıdı boyunda 1–3, ızgarada 3–4 (en çok on iki tür).</summary>
        public static int DepotRows(int n) => n <= DepotChipMax ? (n + DepotChipColumns - 1) / DepotChipColumns : (n + DepotColumns - 1) / DepotColumns;
        /// <summary>Kartın boy biçimi (gölge mesh'inin sırası, <see cref="ItemDepotFace"/>): 0 kit kâğıdı boyu, sonra ızgaranın satır sayısına göre.</summary>
        public static int DepotShape(int n) => n <= DepotChipMax ? 0 : DepotRows(n) - DepotRows(DepotChipMax + 1) + 1;

        /// <summary>i. kit türünün yeri beş kit yığını da doluyken (ekipman yokken; Kit_0..4 çapaları).</summary>
        public static Vector2 Kit(int i) => DepotStack(i, KitKinds.Length).center;

        /// <summary>Yığında j. kart (0 = üst): alttakiler <c>stackMm</c> sağ-aşağı basamakta ve yığın adımıyla arkada (Ek5-V248: 0,5 / 0,35 / 0,20 mm).</summary>
        public static Vector2 DepotStackCard(int c, int n, int j) => DepotStack(c, n).center + N("board.k4v8.depot.stackMm", 0.9f) * j * Vector2.one;
        public static float KitLevel(int j) => LevelAt(PaperLiftMm - N("board.k4v8.liftMm.stackStep", 0.15f) * j);

        /// <summary>
        /// Yuvasız (eski) fişin kendiliğinden yeri (mm): yuvaların yerleri sırayla, dolunca 3 mm kayık üst üste. Fiş yuvasına oturur
        /// (<see cref="ChipSeat"/>); bu yer yalnız yuvası olmayan fiş için (girdi alanına kırpılır).
        /// </summary>
        public static Vector2 ChipSpot(int i, out float level)
        {
            int n = OrderSlotCount - 1, lap = i / n;
            level = ChipLevel + lap;
            return OrderSlot(i % n, n).center + new Vector2(3, 3) * lap;
        }

        // ---------------------------------------------------------------- isabet

        /// <summary>
        /// Pano yüzündeki noktanın bölgesi (sürüklenen kartın türüne göre geçerli olanlar): kişi için cepler ve BOŞTA (bantlarıyla), eşya ve fiş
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
                    foreach (var job in Jobs) if (PocketOpen(job, watchOpen) && OverPocket(job, mm)) return BoardTarget.Pocket(job);
                    if (OverBosta(mm, watchOpen)) return BoardTarget.Bosta();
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
