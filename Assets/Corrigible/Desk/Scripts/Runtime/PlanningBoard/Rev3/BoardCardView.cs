using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Corrigible.Desk
{
    /// <summary>
    /// Kartlı panodaki bir kart (Revizyon 3 · R15/R16): kişi, eşya, hammadde, fiş ya da (Aşama 5) tarif. Prefab kökündedir (<c>Prefabs/Rev3Board/*Card</c>):
    /// altında iç içe kart modeli (<c>Model</c>) ve yüz tuvali (<c>Face</c>, <see cref="CardFace"/>). Kişi fişinde (Ek5-F3) model ve tuval yoktur: yüz
    /// ışıklı 3B kâğıt, yazı ve portre baskısıdır.
    /// <list type="bullet">
    /// <item><b>Kimlik:</b> havuzdan alınır, <c>Bind</c> ile Core kimliğine bağlanır (kişi <c>sakin-N</c>, eşya <c>esya-N</c>, hammadde
    /// türü, fiş <c>chip:tür:i</c>). Yüz yalnız değişen veride yeniden yazılır.</item>
    /// <item><b>Poz:</b> yerel konum ve z ekseni çevresinde açı (ebeveyn <c>Planning board/Kartlar</c>, model yereli). <see cref="Place"/>
    /// anında, <see cref="MoveTo"/> ve <see cref="ArcTo"/> o anki pozdan ara geçişle; kalkış (<see cref="SetLift"/>, kameraya doğru −z,
    /// düzlem içi eğim) ve ret sarsıntısı (<see cref="Shake"/>, yanal x) poza eklenir. Hepsi <c>Time.unscaledDeltaTime</c> ile ilerler.
    /// Öndeki kart arkadakilerden sonra çizilir (<see cref="DrawOrder"/>).</item>
    /// <item><b>Girdi:</b> kutu çarpıştırıcısı (kart mm × 4 mm, önde) mevcut PhysicsRaycaster'a görünür; işaretçi olayları
    /// <see cref="Controller"/>'a aktarılır, kart kendisi karar vermez.</item>
    /// <item><b>Görünüm:</b> türün ışık alan yüz malzemesi model gövdesinin <c>cardFace</c> yuvasına <c>Awake</c>'te yazılır (iç içe
    /// prefab'da geçersiz kılma olmasın diye); bugün yalnız tarif kartında var, yüzü 3B kâğıt olan öbür türlerde gövde gizli, alan boştur. Modelin <c>Tape</c> parçası hep
    /// gizli (YARALI bandı Rev6 3.23'te kalktı), <c>Flag</c> da hep gizli (eski İNCELE bayrağı, aşama 7'de söküldü), mıknatıs <see cref="SetMagnetVisible"/> ile.</item>
    /// </list>
    /// Sunum simülasyonu okumaz: veriler anlık görüntüden (<see cref="BoardSnapshot"/>) gelir, zaten çevrilmiştir.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BoardCardView : MonoBehaviour, IHoverSource, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler,
        IPointerUpHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] BoardCardKind kind;
        [SerializeField] Rev3Model model;
        [Tooltip("Model gövdesi (Body) ve yüz malzemesinin yuvası (cardFace).")]
        [SerializeField] MeshRenderer body;
        [SerializeField] int faceMaterialSlot = 1;
        [Tooltip("Tarif kartının ışık alan yüz malzemesi; gövdesi gizli ya da modelsiz türlerde boş.")]
        [SerializeField] Material faceMaterial;
        [SerializeField] CardFace face;
        [SerializeField] BoxCollider hit;
        [Tooltip("Modelin swap parçaları (fişte mıknatıs yok; bayrak ve bant yalnız kişide).")]
        [SerializeField] PartDriver magnet;
        [SerializeField] PartDriver flag, tape;
        [Tooltip("Kişi: fişteki portre baskısı (Ek5-F3; dokusu özellik bloğunda).")]
        [SerializeField] MeshRenderer portrait;
        [SerializeField] PortraitLibrary portraits;
        [Tooltip("Eşya kartı: sahibindeki yüzü, kit kâğıdı (Ek5-F4; 200 × 26 px). Sahibi olan eşyada açık (mıknatıs gizli, " +
                 "çarpıştırıcı kâğıt boyunda); depodaki eşyada kapalı. Boşsa kart hep depodaki yüzüyle.")]
        [SerializeField] ItemChipFace chipFace;
        [Tooltip("Eşya kartı: depodaki kit kartı yüzü (Ek5-F8; 140 × 76 px, çok türde daha küçük). Sahibi olmayan eşyada açık (mıknatıs " +
                 "gizli, çarpıştırıcı kit kartı boyunda).")]
        [SerializeField] ItemDepotFace depotFace;
        [Tooltip("Tarif kartı: formdaki yüzü, emrin çıktısı (Ek5-F6; 220 × 70 px). İş emrindeki kartta açık (SetFormMode); defterden alınan kopya kart boyunda.")]
        [SerializeField] RecipeStripFace stripFace;
        [Tooltip("Fiş, hammadde ve eşya kartı tasarımın düz kâğıdıyla (yüzdeki kâğıt); iç içe modelin gövdesi çalışma anında gizlenir (iç içe modelde " +
                 "geçersiz kılma yok).")]
        [SerializeField] bool designPaper;

        string id, hoverTitle, hoverLine, portraitKey;
        bool initialised, magnetWanted = true, chipMode, chipKnown, formMode;
        Material appliedFace;
        int drawOrder;

        // poz (ara geçişin çıktısı) ve hedefi
        Vector3 basePos, fromPos, targetPos;
        float baseAngle, fromAngle, targetAngle;
        bool tweening, arc, arcOwnsLift;
        float tweenElapsed, tweenSeconds, tweenDelay, arcLiftMm, arcLiftStart, arcTiltStart;
        CardEase tweenEase;

        // kalkış ve eğim (poza göre)
        float liftMm, tiltDeg, liftFrom, tiltFrom, liftTo, tiltTo, liftElapsed, liftSeconds;
        bool lifting;

        // ret sarsıntısı
        bool shaking;
        float shakeMm, shakeElapsed, shakeSeconds, shakeOffsetMm;

        static readonly int PrintId = Shader.PropertyToID("_DetailAlbedoMap");
        static MaterialPropertyBlock printBlock;
        static BoardWords localWords;
        static string localWordsLang;

        /// <summary>Bağlı Core kimliği (hammadde kartında tür).</summary>
        public string Id => id;
        public BoardCardKind Kind => kind;
        /// <summary>Sürükleme denetçisi (BoardView3D enjekte eder); işaretçi olayları ona gider, yoksa hiçbir şey olmaz.</summary>
        public BoardDragController Controller { get; set; }

        /// <summary>Portre kitaplığı (yalnız kişi kartı; BoardView3D enjekte eder).</summary>
        public PortraitLibrary Portraits
        {
            get => portraits;
            set { if (portraits != value) { portraits = value; portraitKey = null; } }
        }

        /// <summary>Kartların dile bağlı sözcükleri (anlık görüntünün <c>Words</c>'ü); verilmezse <see cref="DefaultWords"/>.</summary>
        public BoardWords Words { get; set; }

        /// <summary>Anlık görüntünün dili (EN değer hücreleri daha geniş); verilmezse oyunun dili.</summary>
        public bool? English { get; set; }

        /// <summary>Bir <see cref="MoveTo"/> ya da <see cref="ArcTo"/> sürüyor (bekleme dahil).</summary>
        public bool Moving => tweening;
        /// <summary>Süren ya da son ara geçişin bittiği konum (model yereli).</summary>
        public Vector3 Target => targetPos;
        public float TargetAngle => targetAngle;
        /// <summary>Şu anki kalkış (mm, kameraya doğru) ve düzlem içi eğim (derece).</summary>
        public float LiftMm => liftMm;
        public float TiltDeg => tiltDeg;
        /// <summary>Kartın pozuna eklenen kalkış ve sarsıntı (model yereli, metre).</summary>
        public Vector3 Offset => new Vector3(shakeOffsetMm * 0.001f, 0, -liftMm * 0.001f);
        public bool MagnetVisible => magnet != null && magnet.gameObject.activeSelf;
        /// <summary>Eşya kartı kit kâğıdı yüzünde mi (sahibi var; Ek5-F4).</summary>
        public bool ChipMode => chipMode;
        public ItemChipFace ChipFace => chipFace;
        /// <summary>Kit kâğıdının boyu, mm (üç kâğıtlı ve sıkışık dizide alçalır, iki satırlık adda uzar).</summary>
        public Vector2 ChipSizeMm => chipFace != null ? chipFace.SizePx / BoardLayout.PxPerMm : BoardLayout.ItemChipSizeMm;
        /// <summary>Eşya kartı depodaki kit kartı yüzünde mi.</summary>
        public bool DepotMode => depotFace != null && depotFace.gameObject.activeSelf;
        public ItemDepotFace DepotFace => depotFace;
        /// <summary>Kit kartının boyu, mm (çok türde küçülür).</summary>
        public Vector2 DepotSizeMm => depotFace != null ? depotFace.SizeMm : BoardLayout.ItemDepotSizeMm;
        /// <summary>Tarif kartı formdaki yüzünde mi (Ek5-F6).</summary>
        public bool FormMode => formMode;
        public RecipeStripFace StripFace => stripFace;
        /// <summary>Kart tasarımın düz kâğıdıyla mı (model gövdesi gizli).</summary>
        public bool DesignPaper => designPaper;

        public CardFace Face => face;
        public Rev3Model Model => model;
        public BoxCollider Collider => hit;
        public MeshRenderer Body => body;

        public string HoverTitle => hoverTitle;
        public string Line => string.IsNullOrEmpty(HoverExtra) ? hoverLine : string.IsNullOrEmpty(hoverLine) ? HoverExtra : Corrigible.Core.Loc.F("{0}\n{1}", hoverLine, HoverExtra);
        /// <summary>Üzerine gelme etiketinin ek satırı: kapalı destenin üst kartında altındaki kişilerin adları (<see cref="BostaDeckView"/>), depodaki yeni
        /// üründe YENİ, formdaki tarifte emrin ilerlemesi (<see cref="BoardView3D"/>).</summary>
        public string HoverExtra { get; set; }

        /// <summary>Kart çizilmiyor, ama nesnesi, yeri ve çarpıştırıcısı yerinde: kapalı destede yalnız destenin arka yüzleri görünür (Ek5-F5).</summary>
        public bool Concealed { get; private set; }

        /// <summary>Bir <see cref="MoveTo"/>/<see cref="ArcTo"/> bittiğinde (son karesinde ya da Place/gizleme onu kestiğinde).</summary>
        public event Action<BoardCardView> Arrived;

        /// <summary>
        /// Karta işaretçi girdi ya da tıklandı (denetçiye aktarılmadan önce). Aşama 5 (R18d, D9-A): yeni ürün ilk dokunuşta yeni olmaktan
        /// çıkar; <see cref="BoardView3D"/> dinler. Komut yazmaz.
        /// </summary>
        public event Action<BoardCardView> Touched;

        /// <summary>İşaretçi karttan çıktı (üzerine gelme etiketi kapandıktan sonra).</summary>
        public event Action<BoardCardView> Left;

        bool IsEnglish => English ?? Corrigible.Core.Loc.Lang == Corrigible.Core.Loc.English;

        /// <summary>
        /// Sözcükler verilmediğinde kullanılan, oyunun diline çevrilmiş varsayılanlar (<see cref="BoardWords"/>'ün Türkçe kaynakları).
        /// </summary>
        public static BoardWords DefaultWords
        {
            get
            {
                string lang = Corrigible.Core.Loc.Lang;
                if (localWords != null && localWordsLang == lang) return localWords;
                var tr = new BoardWords();
                localWords = new BoardWords
                {
                    Injured = Corrigible.Core.Loc.T(tr.Injured), Bedridden = Corrigible.Core.Loc.T(tr.Bedridden),
                    Restricted = Corrigible.Core.Loc.T(tr.Restricted), Isolated = Corrigible.Core.Loc.T(tr.Isolated),
                    Lost = Corrigible.Core.Loc.T(tr.Lost),
                    Kit = Corrigible.Core.Loc.T(tr.Kit), Armor = Corrigible.Core.Loc.T(tr.Armor), Aid = Corrigible.Core.Loc.T(tr.Aid),
                    New = Corrigible.Core.Loc.T(tr.New),
                };
                localWordsLang = lang;
                return localWords;
            }
        }

        void Awake() => EnsureInit();

        /// <summary>
        /// İlk kurulum (Awake'te; Awake çalışmamış kartta ilk çağrıda): poz dönüşümden okunur, bant ve bayrak gizlenir, yüz malzemesi
        /// gövdeye yazılır. Modelin swap parçaları prefab'da görünür gelir (C §8-12).
        /// </summary>
        void EnsureInit()
        {
            if (initialised) return;
            initialised = true;
            basePos = targetPos = transform.localPosition;
            baseAngle = targetAngle = SignedAngle(transform.localEulerAngles.z);
            if (tape != null) tape.SetVisible(false);
            if (flag != null) flag.SetVisible(false);
            if (designPaper && body != null) body.enabled = false;
            ApplyMagnet();
            SetFaceMaterial(faceMaterial);
        }

        // ------------------------------------------------------------------ bağlama

        public void Bind(PersonCardData d)
        {
            if (d == null || !Expect(BoardCardKind.Person)) return;
            EnsureInit();
            id = d.Id;
            hoverTitle = string.IsNullOrEmpty(d.HoverTitle) ? d.Name : d.HoverTitle;
            hoverLine = string.IsNullOrEmpty(d.HoverSkills) ? d.HoverLine : Corrigible.Core.Loc.F("{0}\n{1}", d.HoverLine, d.HoverSkills);
            if (face is PersonCardFace pf) pf.Bind(d, Words ?? DefaultWords, IsEnglish);
            BindPortrait(string.IsNullOrEmpty(d.PortraitKey) ? d.Name : d.PortraitKey);
        }

        public void Bind(ItemCardData d)
        {
            if (d == null || !Expect(BoardCardKind.Item)) return;
            EnsureInit();
            id = d.Id;
            hoverTitle = string.IsNullOrEmpty(d.HoverTitle) ? d.Name : d.HoverTitle;
            hoverLine = d.HoverLine;
            if (depotFace != null) depotFace.Bind(d);
            if (chipFace != null)
            {
                chipFace.Bind(d);
                SetChipMode(!string.IsNullOrEmpty(d.OwnerId));
            }
        }

        /// <summary>
        /// Depodaki kit kartı: <paramref name="filled"/> dolu yığına göre boyu (yüz ve çarpıştırıcı) ve yığının sayısı ("×n"; alttaki kartlarda boş).
        /// </summary>
        public void SetDepotStack(int filled, string count)
        {
            if (depotFace == null) return;
            depotFace.Fit(filled, count);
            if (!DepotMode || hit == null) return;
            var size = DepotSizeMm / 1000f;
            if (hit.size.x != size.x || hit.size.y != size.y) hit.size = new Vector3(size.x, size.y, hit.size.z);
        }

        /// <summary>
        /// Eşyanın iki yüzü: sahibi varken fişin altında kit kâğıdı (Ek5-F4), sahibi yokken depoda kit kartı (Ek5-F8). Mıknatıs gizlenir, kutu
        /// çarpıştırıcısı yüzün boyuna (<see cref="ChipSizeMm"/>, <see cref="DepotSizeMm"/>) geçer. Sürükleme ve bırakma aynı.
        /// </summary>
        void SetChipMode(bool on)
        {
            if (chipFace == null || (chipKnown && chipMode == on)) return;
            chipKnown = true;
            chipMode = on;
            if (chipFace.gameObject.activeSelf != on) chipFace.gameObject.SetActive(on);
            if (depotFace != null && depotFace.gameObject.activeSelf == on) depotFace.gameObject.SetActive(!on);
            if (hit != null)
            {
                var size = on ? ChipSizeMm : DepotSizeMm;
                hit.size = new Vector3(size.x / 1000f, size.y / 1000f, hit.size.z);
            }
            ApplyMagnet();
        }

        /// <summary>Kit kâğıdının dizideki boyu (px): yüz ve çarpıştırıcı. Depodaki eşyada bir şey yapmaz.</summary>
        public void SetChipHeight(float px)
        {
            if (chipFace == null || !chipMode) return;
            chipFace.SetHeight(px);
            float y = ChipSizeMm.y / 1000f;
            if (hit != null && hit.size.y != y) hit.size = new Vector3(hit.size.x, y, hit.size.z);
        }

        /// <summary>
        /// Tarif kartı iş emrinde form yüzüyle (220 × 70 px; Ek5-F6) durur: kart gövdesi, yüz tuvali ve mıknatıs gizlenir, kutu çarpıştırıcısı o
        /// boya geçer. Kapalıyken 112 × 80 kart (defterden alınan kopya). Form yüzü yoksa dokunmaz.
        /// </summary>
        public void SetFormMode(bool on)
        {
            if (stripFace == null || kind != BoardCardKind.Recipe) return;
            formMode = on;
            if (stripFace.gameObject.activeSelf != on) stripFace.gameObject.SetActive(on);
            if (face != null && face.gameObject.activeSelf == on) face.gameObject.SetActive(!on);
            if (body != null && body.enabled == on) body.enabled = !on;
            if (hit != null)
            {
                var size = on ? BoardLayout.RecipeStripSizeMm : BoardLayout.RecipeSizeMm;
                var want = new Vector3(size.x / 1000f, size.y / 1000f, hit.size.z);
                if (hit.size != want) hit.size = want;
            }
            ApplyMagnet();
        }

        public void Bind(MaterialCardData d)
        {
            if (d == null || !Expect(BoardCardKind.Material)) return;
            EnsureInit();
            id = d.Kind;
            hoverTitle = string.IsNullOrEmpty(d.HoverTitle) ? d.Name : d.HoverTitle;
            hoverLine = d.HoverLine;
            if (face is MaterialCardFace f) f.Bind(d);
        }

        public void Bind(ChipData d)
        {
            if (d == null || !Expect(BoardCardKind.Chip)) return;
            EnsureInit();
            id = d.Id;
            hoverTitle = d.Name;
            hoverLine = Corrigible.Core.Loc.T("depodan");
            if (face is ChipCardFace f) f.Bind(d);
        }

        /// <summary>Hammadde fişi <paramref name="used"/> girdili formun yuvası kadar (Ek5-F6): kâğıdı, adın puntosu (px) ve çarpıştırıcısı.</summary>
        public void FitChip(int used, float em)
        {
            if (!(face is ChipCardFace f)) return;
            f.Fit(used, em);
            var size = BoardLayout.OrderSlot(0, used).size / 1000f;
            if (hit != null && (hit.size.x != size.x || hit.size.y != size.y)) hit.size = new Vector3(size.x, size.y, hit.size.z);
        }

        /// <summary>
        /// Tarif kartı (Aşama 5 · R18b): defterden alınan kopya (kimlik = tarif) ya da iş emrinin TARİF kutusundaki kart (kimlik = iş
        /// emri). Üzerine gelme etiketi tarifin adı, vardiyası ve girdileri; formdaki kartta emrin ilerlemesi de (<see cref="HoverExtra"/>).
        /// </summary>
        public void Bind(RecipeCardData d)
        {
            if (d == null || !Expect(BoardCardKind.Recipe)) return;
            EnsureInit();
            id = d.Id;
            hoverTitle = d.Name;
            hoverLine = NeedsLine(d);
            if (face is RecipeCardFace f) f.Bind(d);
            if (stripFace != null) stripFace.Bind(d.Name);
        }

        /// <summary>Vardiya ve girdiler ("1 vardiya · Metal ×2, Kumaş ×1"); var olan "{0} · {1}" ve "{0} {1}" satırları.</summary>
        static string NeedsLine(RecipeCardData d)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (var input in d.Inputs)
                if (input != null && !string.IsNullOrEmpty(input.Name)) parts.Add(Corrigible.Core.Loc.F("{0} {1}", input.Name, input.CardQty));
            string inputs = string.Join(", ", parts);
            if (string.IsNullOrEmpty(d.TurnsLine)) return inputs;
            return string.IsNullOrEmpty(inputs) ? d.TurnsLine : Corrigible.Core.Loc.F("{0} · {1}", d.TurnsLine, inputs);
        }

        /// <summary>Havuza dönen kart: kimlik ve yüz önbelleği silinir (sonraki bağlama her şeyi yazar).</summary>
        public void Unbind()
        {
            id = null; hoverTitle = null; hoverLine = null; HoverExtra = null;
            SetConcealed(false);
            if (face != null) face.Invalidate();
            // Havuza dönen tarif kartı yeniden defter kopyası olabilir: kart yüzüne döner (form yeniden kendi yüzüne alır)
            if (formMode) SetFormMode(false);
        }

        bool Expect(BoardCardKind k)
        {
            if (kind == k) return true;
            Debug.LogError("[BoardCardView] " + name + ": " + kind + " kartına " + k + " verisi bağlanamaz.", this);
            return false;
        }

        void BindPortrait(string key)
        {
            if (portrait == null || portraits == null || key == portraitKey) return;
            portraitKey = key;
            var print = portraits.PrintFor(key);
            if (print == null) return;
            printBlock ??= new MaterialPropertyBlock();
            portrait.GetPropertyBlock(printBlock);   // ışık yeri BoardPaper'ın, KAYIP rengi CardStateOverlay'in
            printBlock.SetTexture(PrintId, print);
            portrait.SetPropertyBlock(printBlock);
        }

        void SetFaceMaterial(Material m)
        {
            if (m == null || body == null || m == appliedFace) return;
            var mats = body.sharedMaterials;
            if (faceMaterialSlot < 0 || faceMaterialSlot >= mats.Length) return;
            appliedFace = m;
            if (mats[faceMaterialSlot] == m) return;
            mats[faceMaterialSlot] = m;
            body.sharedMaterials = mats;
        }

        // ------------------------------------------------------------------ poz

        /// <summary>Kartı anında koyar (model yereli, z çevresinde açı). Süren ara geçiş kesilir ve <see cref="Arrived"/> çağrılır.</summary>
        public void Place(Vector3 local, float angleDeg)
        {
            EnsureInit();
            bool was = tweening;
            StopTween();
            basePos = targetPos = local;
            baseAngle = targetAngle = angleDeg;
            Apply();
            if (was) Arrived?.Invoke(this);
        }

        /// <summary>
        /// O anki pozdan hedefe <paramref name="seconds"/> içinde, <paramref name="delay"/> bekledikten sonra (deste açılışı) gider.
        /// Süren ara geçişi yerine geçer (onun için <see cref="Arrived"/> çağrılmaz). Süre ve bekleme 0 ise anında koyar ve hemen bildirir.
        /// </summary>
        public void MoveTo(Vector3 local, float angleDeg, float seconds, CardEase ease, float delay = 0f)
        {
            EnsureInit();
            if (arcOwnsLift) ReleaseArcLift(Mathf.Max(0, seconds) + Mathf.Max(0, delay));
            if (seconds <= 0 && delay <= 0)
            {
                StopTween();
                basePos = targetPos = local;
                baseAngle = targetAngle = angleDeg;
                Apply();
                Arrived?.Invoke(this);
                return;
            }
            StartTween(local, angleDeg, seconds, ease, delay, false, 0);
        }

        /// <summary>
        /// Yay: düzlemde in-out, z'de <paramref name="liftMm"/>·sin(πt) şişkinlik; o anki kalkış ve eğim sona doğru 0'a iner (geçersiz
        /// bırakmada 10 mm, takasta 6 mm). Kalkış süreklidir: tepe = en büyük(o anki kalkış, <paramref name="liftMm"/>).
        /// </summary>
        public void ArcTo(Vector3 local, float angleDeg, float seconds, float liftMm)
        {
            EnsureInit();
            if (seconds <= 0)
            {
                lifting = false; arcOwnsLift = false;
                this.liftMm = 0; tiltDeg = 0;
                MoveTo(local, angleDeg, 0, CardEase.Linear);
                return;
            }
            StartTween(local, angleDeg, seconds, CardEase.EaseInOut, 0, true, Mathf.Max(0, liftMm));
            arcLiftStart = this.liftMm;
            arcTiltStart = tiltDeg;
            arcOwnsLift = true;
            lifting = false;
        }

        /// <summary>Poza göre kalkış (mm, kameraya doğru −z) ve düzlem içi eğim (derece); ease-out ile <paramref name="seconds"/> içinde.</summary>
        public void SetLift(float mm, float tiltDegrees, float seconds)
        {
            EnsureInit();
            arcOwnsLift = false;
            if (seconds <= 0)
            {
                lifting = false;
                liftMm = mm; tiltDeg = tiltDegrees;
                Apply();
                return;
            }
            liftFrom = liftMm; tiltFrom = tiltDeg; liftTo = mm; tiltTo = tiltDegrees;
            liftElapsed = 0; liftSeconds = seconds;
            lifting = true;
        }

        /// <summary>Durduğu yerin açısını eğime katar: dönüş kesilmez, sonraki <see cref="SetLift"/> onu tutulan kartın eğimine götürür.</summary>
        public void FoldAngle()
        {
            EnsureInit();
            tiltDeg += baseAngle;
            baseAngle = targetAngle = 0;
            Apply();
        }

        /// <summary>Pano komut almazken ret: yanal x'te <paramref name="mm"/> genlikli üç yarım dalga, <paramref name="seconds"/> içinde.</summary>
        public void Shake(float mm, float seconds)
        {
            EnsureInit();
            if (seconds <= 0 || Mathf.Approximately(mm, 0)) return;
            shaking = true;
            shakeMm = mm; shakeElapsed = 0; shakeSeconds = seconds; shakeOffsetMm = 0;
        }

        void StartTween(Vector3 local, float angleDeg, float seconds, CardEase ease, float delay, bool isArc, float lift)
        {
            fromPos = basePos; fromAngle = baseAngle;
            targetPos = local; targetAngle = angleDeg;
            tweenSeconds = Mathf.Max(0, seconds); tweenDelay = Mathf.Max(0, delay); tweenElapsed = 0;
            tweenEase = ease;
            arc = isArc; arcLiftMm = lift;
            tweening = true;
        }

        void StopTween()
        {
            if (arcOwnsLift) { liftMm = 0; tiltDeg = 0; arcOwnsLift = false; }
            tweening = false;
            arc = false;
        }

        /// <summary>Yayın tuttuğu kalkış, yerine geçen hareketle birlikte 0'a iner.</summary>
        void ReleaseArcLift(float seconds)
        {
            arcOwnsLift = false;
            if (seconds <= 0) { lifting = false; liftMm = 0; tiltDeg = 0; return; }
            liftFrom = liftMm; tiltFrom = tiltDeg; liftTo = 0; tiltTo = 0;
            liftElapsed = 0; liftSeconds = seconds;
            lifting = true;
        }

        void Update()
        {
            if (!tweening && !lifting && !shaking) return;
            float dt = Time.unscaledDeltaTime;
            bool arrived = tweening && StepTween(dt);
            if (lifting) StepLift(dt);
            if (shaking) StepShake(dt);
            Apply();
            if (arrived) Arrived?.Invoke(this);
        }

        bool StepTween(float dt)
        {
            tweenElapsed += dt;
            float t = tweenElapsed < tweenDelay ? 0 : tweenSeconds > 0 ? Mathf.Clamp01((tweenElapsed - tweenDelay) / tweenSeconds) : 1;
            float e = CardEasing.Evaluate(tweenEase, t);
            basePos = Vector3.LerpUnclamped(fromPos, targetPos, e);
            baseAngle = Mathf.LerpAngle(fromAngle, targetAngle, e);
            if (arc && arcOwnsLift)
            {
                liftMm = Mathf.Max(arcLiftStart * (1 - e), arcLiftMm * Mathf.Sin(Mathf.PI * t));
                tiltDeg = arcTiltStart * (1 - e);
            }
            if (t < 1) return false;
            tweening = false;
            basePos = targetPos;
            baseAngle = targetAngle;
            if (arc && arcOwnsLift) { liftMm = 0; tiltDeg = 0; arcOwnsLift = false; }
            arc = false;
            return true;
        }

        void StepLift(float dt)
        {
            liftElapsed += dt;
            float t = liftSeconds > 0 ? Mathf.Clamp01(liftElapsed / liftSeconds) : 1;
            float e = CardEasing.Evaluate(CardEase.EaseOut, t);
            liftMm = Mathf.LerpUnclamped(liftFrom, liftTo, e);
            tiltDeg = Mathf.LerpUnclamped(tiltFrom, tiltTo, e);
            if (t >= 1) lifting = false;
        }

        /// <summary>
        /// Sarsıntının bir karede ilerleyebileceği en uzun süre (s). Ret anındaki uzun bir kare (editörde ≈ 0,6 s) <c>denyShakeS</c>'i
        /// (0,18 s) tek adımda bitirip sarsıntıyı hiç göstermemesin (Ek 4 · E2 adım 1; ProductionPlayTests.InsufficientStock_…).
        /// </summary>
        const float MaxShakeStepS = 1f / 30f;

        void StepShake(float dt)
        {
            shakeElapsed += Mathf.Min(dt, MaxShakeStepS);
            float u = shakeSeconds > 0 ? shakeElapsed / shakeSeconds : 1;
            if (u >= 1) { shaking = false; shakeOffsetMm = 0; return; }
            shakeOffsetMm = shakeMm * Mathf.Sin(3 * Mathf.PI * u);
        }

        void Apply()
        {
            var p = basePos;
            p.x += shakeOffsetMm * 0.001f;
            p.z -= liftMm * 0.001f;
            var t = transform;
            if (t.localPosition != p) t.localPosition = p;
            // == yaklaşık karşılaştırır (≈ 0,16°'nin altını eşit sayar): cep eğimleri 0,2–0,6° olduğu için son adım atlanıyordu (Ek5-F3)
            var r = Quaternion.Euler(0, 0, baseAngle + tiltDeg);
            if (!t.localRotation.Equals(r)) t.localRotation = r;
            int order = DrawOrder(p.z);
            if (order != drawOrder) SetDrawOrder(order);
        }

        /// <summary>
        /// Yerel <paramref name="z"/>'deki kartın çizim sırası: duran kâğıtlarda 0, panodan kalkan kartta (elde, üzerine gelince, yayda, açık elde)
        /// duran en öndeki kâğıttan (<see cref="BoardLayout.ChipLevel"/>) kaç mm önde olduğu. Saydam katmanlar kendi aralarında kuyrukla sıralanır:
        /// kartın gölgesi, altında kalan eğik kâğıdın daha sonra çizilen kenar şeridini karartamıyor, kenarda 1 px'lik açık çizgi kalıyordu (Ek5-F12b).
        /// </summary>
        public static int DrawOrder(float z) => Mathf.Max(0, Mathf.FloorToInt((BoardLayout.CardZ(BoardLayout.ChipLevel) - z) * 1000f));

        void SetDrawOrder(int order)
        {
            drawOrder = order;
            GetComponentsInChildren(true, renderers);
            foreach (var r in renderers) r.sortingOrder = order;
            renderers.Clear();
        }

        static float SignedAngle(float deg)
        {
            deg %= 360f;
            return deg > 180f ? deg - 360f : deg < -180f ? deg + 360f : deg;
        }

        // ------------------------------------------------------------------ durum

        /// <summary>Çarpıştırıcı (K4'e varınca açık; sürüklenen kartta kapalı).</summary>
        public void SetInteractive(bool on)
        {
            EnsureInit();
            if (hit != null && hit.enabled != on) hit.enabled = on;
        }

        /// <summary>
        /// Kartı gösterir ya da gizler. Gizlenen kart dinlenme pozuna döner (süren hareket hedefinde biter, kalkış, eğim ve sarsıntı 0);
        /// kesilen bir ara geçiş için <see cref="Arrived"/> çağrılır. Havuzdaki kart böylece eski bir hareketi sürdürmez.
        /// </summary>
        public void SetVisible(bool on)
        {
            EnsureInit();
            if (!on)
            {
                bool was = tweening;
                if (tweening) { basePos = targetPos; baseAngle = targetAngle; }
                tweening = false; arc = false; arcOwnsLift = false;
                lifting = false; liftMm = 0; tiltDeg = 0;
                shaking = false; shakeOffsetMm = 0;
                Apply();
                if (gameObject.activeSelf) gameObject.SetActive(false);
                if (was) Arrived?.Invoke(this);
                return;
            }
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }

        /// <summary>Kartın çizimini kapatır ya da açar (<see cref="Concealed"/>). <paramref name="refresh"/>: yüz yeniden bağlandı, sonradan eklenen
        /// çiziciler (yedek fontun alt mesh'leri) de katılsın.</summary>
        public void SetConcealed(bool on, bool refresh = false)
        {
            if (Concealed == on && !(on && refresh)) return;
            Concealed = on;
            GetComponentsInChildren(true, renderers);
            foreach (var r in renderers) r.forceRenderingOff = on;
            renderers.Clear();
        }

        static readonly System.Collections.Generic.List<Renderer> renderers = new System.Collections.Generic.List<Renderer>();

        /// <summary>Mıknatıs düğmesi: panoda görünür; arkaya sıkışan eşyada, elde ve dosyada gizli. Fişte mıknatıs yok.</summary>
        public void SetMagnetVisible(bool on)
        {
            magnetWanted = on;
            ApplyMagnet();
        }

        void ApplyMagnet()
        {
            // Çipte, depodaki kit kartında ve formdaki şeritte mıknatıs yok (kendi raptiyeleri ya da tasarımda yok)
            if (magnet != null) magnet.SetVisible(magnetWanted && !chipMode && !formMode && !DepotMode);
        }

        // ------------------------------------------------------------------ işaretçi (denetçiye aktarılır)

        public void OnPointerEnter(PointerEventData eventData)
        {
            Touched?.Invoke(this);
            if (Controller != null) Controller.OnCardPointerEnter(this, eventData);
        }
        public void OnPointerExit(PointerEventData eventData)
        {
            if (Controller != null) Controller.OnCardPointerExit(this, eventData);
            Left?.Invoke(this);
        }
        public void OnPointerDown(PointerEventData eventData) { if (Controller != null) Controller.OnCardPointerDown(this, eventData); }
        public void OnPointerUp(PointerEventData eventData) { if (Controller != null) Controller.OnCardPointerUp(this, eventData); }
        public void OnPointerClick(PointerEventData eventData)
        {
            Touched?.Invoke(this);
            if (Controller != null) Controller.OnCardClick(this, eventData);
        }
        public void OnBeginDrag(PointerEventData eventData) { if (Controller != null) Controller.OnCardBeginDrag(this, eventData); }
        public void OnDrag(PointerEventData eventData) { if (Controller != null) Controller.OnCardDrag(this, eventData); }
        public void OnEndDrag(PointerEventData eventData) { if (Controller != null) Controller.OnCardEndDrag(this, eventData); }
    }
}
