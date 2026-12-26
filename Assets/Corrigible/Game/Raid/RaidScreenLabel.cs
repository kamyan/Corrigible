using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Dünya çapalı ekran etiketi (Revizyon 2 · S6): can etiketi (tür işareti 18 px → zırh → 11 px pipler; kaybedilen pip
    /// kırmızı kenarlı boş), sıra sayısı ya da kısa yazı. Görsel hiyerarşi prefab'dadır.
    /// <see cref="RaidLabelStyle.Ready"/> ise çelik görünüş (Ek 5 · Ek5-D2a, D2b; tasarımın <c>sr7.js</c> tag / orderBox / label / dmg çizimi):
    /// düz koyu yüzey (SonSalter_BaskinYenileme PROMPT §5: parçada yazı yok). Türleri: <see cref="ShowPawn"/> (solda yeşil çizgi, can, zırh, yük), <see cref="ShowMachine"/>
    /// (kırmızı can), <see cref="ShowOrder"/> (44 × 44 kırmızı sıra kutusu; etikete yapışık ya da tek başına), <see cref="ShowBuilding"/> (bina ve yer),
    /// <see cref="ShowDamage"/> (kırmızı damga; canlandırması <see cref="StampAt"/>), <see cref="ShowGuideTab"/> (rehber sekmesi), Ek5-G6: <see cref="ShowRule"/> (kural etiketi) ve
    /// <see cref="ShowRuleDamage"/> (kural hasarı, şeridin renginde).
    /// Kutu, çapanın ekran noktasına göre <see cref="SetScreenOffset"/> ile kayar (y yukarı).
    /// </summary>
    public sealed class RaidScreenLabel : MonoBehaviour
    {
        /// <summary>Yer etiketinin türü (tasarımın label kind'ı): renk, kenar ve simge.</summary>
        public enum Kind { None, Plain, Gate, Ai, Relay, Warn, Crate, Civ, Copy }
        /// <summary>Sıra kutusunun durumu (tasarımın orderBox st'si: bekliyor, sırası, oynadı).</summary>
        public enum Order { Normal, Active, Done }

        [SerializeField] RectTransform root;
        [SerializeField] Image paper, target, armor;
        [SerializeField] Outline border;
        [SerializeField] TMP_Text caption;
        [SerializeField] Image[] pips;
        [SerializeField] Sprite fullPip, emptyPip;
        [SerializeField] float pipSize = 11, gap = 3, healthHeight = 24, padding = 5;
        [SerializeField] float nameFontPixels = 14;
        [Tooltip("Tür işaretinin ve zırh simgesinin boyu (px); işaretle pipler arası.")]
        [SerializeField] float glyphSize = 18, glyphGap = 4;
        [Tooltip("Kâğıt görünüşte sıra sayısının puntosu.")]
        [SerializeField] float flagFontPixels = 20;
        [Tooltip("Etiketteki zırh / plaka kalkanının rengi (labels.hpTag.armorIcon.color).")]
        [SerializeField] Color edgeArmor = new Color32(0x46, 0x3F, 0x34, 0xFF);
        [Header("Ek 5: çelik etiket (raid_tokens labels.ek5)")]
        [SerializeField] RaidLabelStyle steel = new RaidLabelStyle();
        [Tooltip("Gölge ya da parıltı (kutunun arkasında).")]
        [SerializeField] Image shade;
        [Tooltip("Kutunun kenarı (yuvarlak kenar, sıra kutusunun ya da hasar kutusunun çerçevesi).")]
        [SerializeField] Image edgeLine;
        [Tooltip("Oynamış sıra kutusunun rakamının çizgisi.")]
        [SerializeField] Image strikeLine;
        [Tooltip("Yük çantası (yükü taşıyan uzmanın etiketinde).")]
        [SerializeField] Image loadIcon;
        [Tooltip("Kökün saydamlığı (sönen yazı); çelikte renkler yerleşimde verilir.")]
        [SerializeField] CanvasGroup fade;

        Camera view;
        Canvas canvas;
        Vector3 position, lastPosition;
        Matrix4x4 lastCamera;
        float lastScale, opacity = 1;
        float requestedFontPixels = 12, minimumFontPixels = 11;
        Vector2 lastPixels;
        Color ink, paperColor, edge, loss;
        Sprite targetSprite;
        bool dirty = true, iconMode;
        string healthName;
        // Çelik görünüş: kip ve kutunun çapaya göre yeri
        enum Mode { Text, Order, Icon, Health, Place, Damage, Guide, Rule, RuleDamage }
        Mode mode;
        // Ek5-G6: kural etiketinin ve kural hasarının şeridi (rules.family.*), hasar kutusunun durduğu zemin (parıltının üssü)
        RaidRuleStyle rule;
        RaidRuleStyle.DamageGround damageGround;
        Kind kind;
        Order order;
        Vector2 screenOffset, screenPivot = new Vector2(.5f, .5f);
        Color pipFill, pipEmpty, edgeInk;
        int placePips, placeMax;
        bool healthLoad, styled;
        // Etiketin sahibi ekipten: solunda çizgi
        bool team;
        // Yazının tabanı kutunun ortasının ne kadar altında (px, tasarımın değeri); ekrandaki yerini SnapBaseline verir
        float captionDrop;

        public bool IsHealth { get; private set; }
        public int Health { get; private set; }
        public int Maximum { get; private set; }
        /// <summary>Etikette yazılı can: can etiketinin ya da pipli yer etiketininki.</summary>
        public int ShownHealth => IsHealth ? Health : placePips;
        public bool HasTarget => target.gameObject.activeSelf;
        public bool HasArmor => armor.gameObject.activeSelf;
        /// <summary>Çelik görünüş açık mı.</summary>
        public bool Steel => steel != null && steel.Ready && shade != null && edgeLine != null && strikeLine != null && loadIcon != null && fade != null;
        /// <summary>Çelik görünüşün değerleri (testler ve tahta okur).</summary>
        public RaidLabelStyle Style => steel;
        /// <summary>Kutunun çapaya göre kayması (1080p px, y yukarı) ve kutunun o noktadaki dayanağı (0,5; 0,5 orta).</summary>
        public Vector2 ScreenOffset => screenOffset;
        /// <summary>Kutunun boyu (1080p px).</summary>
        public Vector2 Size { get { Refresh(position); return root.sizeDelta; } }
        /// <summary>Kutunun sol ve sağ kenarı çapaya göre (1080p px).</summary>
        public float Left => screenOffset.x - Size.x * screenPivot.x;
        public float Right => Left + Size.x;
        public Rect ScreenBounds
        {
            get
            {
                Refresh(position);
                float s = canvas.scaleFactor;
                var center = (Vector2)view.WorldToScreenPoint(position) + screenOffset * s;
                var size = root.rect.size * s;
                return new Rect(center - Vector2.Scale(size, screenPivot), size);
            }
        }

        public void Configure(Camera camera, Canvas layer, TMP_FontAsset font, float minimumPixels = 11)
        {
            view = camera; canvas = layer; caption.font = Steel ? steel.font : font; minimumFontPixels = minimumPixels; dirty = true;
            if (Steel && !styled)
            {
                styled = true;
                // Kâğıdın gölgesi ve kenarı çelikte ayrı görüntülerde
                foreach (var s in paper.GetComponents<Shadow>()) s.enabled = false;
                caption.fontStyle = FontStyles.Normal;
                caption.textWrappingMode = TextWrappingModes.NoWrap;
                caption.overflowMode = TextOverflowModes.Overflow;
            }
        }

        /// <summary>Kutunun çapadan kayması (1080p px, y yukarı) ve kutunun o noktaya oturan dayanağı.</summary>
        public void SetScreenOffset(Vector2 offset, Vector2? pivot = null)
        {
            var at = pivot ?? new Vector2(.5f, .5f);
            if (screenOffset == offset && screenPivot == at) return;
            screenOffset = offset; screenPivot = at; dirty = true;
        }

        public void SetPaperColor(Color color) { paperColor = color; dirty = true; }
        public void SetOpacity(float value) { opacity = value; dirty = true; }

        public void ShowText(string value, Color textInk, Color edgeInk, float pixels)
        {
            if (Steel) { ShowSteelText(value, Kind.None, SteelInk(textInk, false), SteelInk(edgeInk, true), 0, 0); return; }
            IsHealth = false; iconMode = false; ink = textInk; edge = edgeInk;
            caption.gameObject.SetActive(true); target.gameObject.SetActive(false); armor.gameObject.SetActive(false);
            caption.rectTransform.anchorMin = caption.rectTransform.anchorMax = caption.rectTransform.pivot = new Vector2(.5f,.5f);
            caption.rectTransform.anchoredPosition = Vector2.zero;
            foreach (var pip in pips) pip.gameObject.SetActive(false);
            caption.text = value;
            requestedFontPixels = pixels;
            caption.fontSize = Mathf.Max(pixels, minimumFontPixels / Mathf.Max(.01f, canvas.scaleFactor));
            root.sizeDelta = caption.GetPreferredValues(value) + new Vector2(10, 6);
            gameObject.SetActive(true); dirty = true; Refresh(position);
        }

        /// <summary>
        /// Bina ve yer etiketi. Canı olan binada yalnız can kareleri (adı inceleme kartında); canı olmayan yerde (çıkış, UYANDI, KİLİTLİ) 32 px düz
        /// yüzey, solda türün rengi, Plex 600 16 px yazı ve türün simgesi. Çelik değilse düz yazı.
        /// </summary>
        public void ShowBuilding(string value, Kind labelKind, int hp = 0, int max = 0)
        {
            if (!Steel) { ShowText(max > 0 ? value + " " + hp + "/" + max : value, edgeArmor, edgeArmor, 14); return; }
            var s = steel;
            Color text = labelKind switch { Kind.Gate => s.ok, Kind.Ai => s.ai, Kind.Civ => s.civ, Kind.Copy => s.copyInk, Kind.None => s.ink2, _ => s.ink };
            Color line = labelKind switch { Kind.Gate => s.ok, Kind.Ai => s.ai, Kind.Civ => s.civ, Kind.Copy => s.copyEdge, _ => s.edgeColor };
            ShowSteelText(value, labelKind, text, line, hp, max);
        }

        void ShowSteelText(string value, Kind labelKind, Color text, Color line, int hp, int max)
        {
            mode = Mode.Place; kind = labelKind; IsHealth = false; iconMode = false;
            ink = text; edgeInk = line; placePips = Mathf.Max(0, hp); placeMax = Mathf.Clamp(max, 0, pips.Length);
            caption.text = value;
            gameObject.SetActive(true); dirty = true; Refresh(position);
        }

        /// <summary>
        /// Kâğıt görünüşte sıra sayısı: 20 px rakam (çizik ya da kırmızı zemin durumları metin ve kâğıt rengiyle). Çelikte bekleyen
        /// sıra kutusu.
        /// </summary>
        public void ShowFlag(string value, Color textInk, Color edgeInk)
        {
            if (Steel) { ShowOrder(value, Order.Normal); return; }
            ShowText(value, textInk, edgeInk, flagFontPixels);
        }

        /// <summary>
        /// Sıra kutusu: 44 × 44 kırmızı kare, Plex 700 25 koyu rakam. Sırası gelende parıltı; oynamışta soluk, rakam çizik. Yeri <see cref="PlaceOrder"/>. Çelik değilse kâğıt
        /// sıra sayısı.
        /// </summary>
        /// <param name="attached">Makinenin görünen etiketi (kutu ona bitişir); yoksa null.</param>
        public void ShowOrder(string number, Order state, RaidScreenLabel attached = null)
        {
            if (!Steel) { ShowFlag(state == Order.Done ? "<s>" + number + "</s>" : number, edgeArmor, edgeArmor); return; }
            mode = Mode.Order; order = state; IsHealth = false; iconMode = false;
            caption.text = number;
            PlaceOrder(attached);
            gameObject.SetActive(true); dirty = true; Refresh(position);
        }

        /// <summary>Sıra kutusunun yeri: etiketi açık makinede etiketin soluna yapışık, aynı satırda (aynı çapa); etiketsizken (Alt) etiketin yerinde tek
        /// başına, çapanın <see cref="RaidLabelStyle.orderLift"/> üstünde.</summary>
        public void PlaceOrder(RaidScreenLabel tag)
        {
            if (!Steel) return;
            SetScreenOffset(tag == null ? new Vector2(0, steel.orderLift) : new Vector2(tag.Left - steel.orderSide, tag.screenOffset.y));
        }

        /// <summary>Kutuyu aynı çapadaki etiketin soluna, <see cref="RaidLabelStyle.labelGap"/> boşlukla dayar (UYANDI / GELDİ; tasarımda yok).</summary>
        public void PlaceBefore(RaidScreenLabel other)
        {
            if (Steel && other != null) SetScreenOffset(new Vector2(other.Left - steel.labelGap, other.screenOffset.y), new Vector2(1, .5f));
        }

        /// <summary>Rehber sekmesi (tasarımın tab'ı): sarı, keskin köşeli 32 px kutu, Plex 600 16 koyu yazı, harf aralığı 1,5; sol kenarı çapanın
        /// 6 px sağında, ortası 20 px üstünde. Rehberin adımına <see cref="RaidBoard3D.SetGuideTile"/> bağlar (Ek5-D6).</summary>
        public void ShowGuideTab(string value)
        {
            if (!Steel) { ShowText(value, edgeArmor, edgeArmor, 16); return; }
            mode = Mode.Guide; IsHealth = false; iconMode = false;
            caption.text = value;
            SetScreenOffset(steel.guideOffset, new Vector2(0, .5f));
            gameObject.SetActive(true); dirty = true; Refresh(position);
        }

        /// <summary>Hasar damgası: kırmızı kutu, açık çerçeve, Plex 700 40 beyaz sayı; ortası çapanın <see cref="RaidLabelStyle.damageOffset"/> üstünde.
        /// Oturmuş hâliyle açılır, canlandırmayı <see cref="StampAt"/> yürütür.</summary>
        public void ShowDamage(string value)
        {
            if (!Steel) { ShowText(value, edgeArmor, edgeArmor, 16); return; }
            mode = Mode.Damage; IsHealth = false; iconMode = false;
            caption.text = value;
            SetScreenOffset(steel.damageOffset);
            gameObject.SetActive(true); dirty = true; Refresh(position);
        }

        /// <summary>Damganın <paramref name="seconds"/> anındaki boyu, yükselişi ve saydamlığı (büyüyerek çarpar, oturur, yükselerek söner). Ömrü bitince false.</summary>
        public bool StampAt(float seconds)
        {
            if (!Steel || mode != Mode.Damage) return false;
            var s = steel;
            float scale = seconds < s.damagePopSeconds ? Mathf.Lerp(s.damageStart, s.damagePeak, seconds / Mathf.Max(.001f, s.damagePopSeconds))
                : Mathf.Lerp(s.damagePeak, 1, (seconds - s.damagePopSeconds) / Mathf.Max(.001f, s.damageSettleSeconds - s.damagePopSeconds));
            root.localScale = new Vector3(scale, scale, 1);
            SetScreenOffset(s.damageOffset + Vector2.up * (s.damageRise * Mathf.Clamp01(seconds / s.damageSeconds)));
            SetOpacity(Mathf.Clamp01((s.damageSeconds - seconds) / Mathf.Max(.001f, s.damageFadeSeconds)));
            return seconds < s.damageSeconds;
        }

        /// <summary>
        /// Ek5-G6 · kural etiketi (tasarımın label kind 'rule', sa8.js; PROMPT §7.2): bina etiketinin ölçüsünde 32 px yuvarlak kutu, zemin şeridin
        /// chipBg'si, kenarı chipStroke (rules.label.edgePx), gölgesi siyah rules.label.shadowAlpha; solda ▲ (ui; doku <see cref="RaidLabelStyle.rule"/>), yazı chipText, Plex 16, harf
        /// aralığı 1. Yalnız üstüne gelince görünür (tahta <see cref="RaidLabelFocus"/> ile). Çelik değilse ya da stil yoksa düz yazı.
        /// </summary>
        public void ShowRule(string value, RaidRuleStyle style)
        {
            if (!Steel || style == null || style.Label == null) { ShowText(value, style != null ? style.ChipText : edgeArmor, style != null ? style.ChipStroke : edgeArmor, 14); return; }
            mode = Mode.Rule; rule = style; IsHealth = false; iconMode = false;
            caption.text = value;
            gameObject.SetActive(true); dirty = true; Refresh(position);
        }

        /// <summary>
        /// Ek5-G6 · kural hasarı (tasarımın rdmg'si, sa8.js; PROMPT §7.2): keskin köşeli kutu, en yazı + rules.damage.padPx, boy heightPx; zemin
        /// chipBg, kenar chipStroke, yazı şeridin text rengi, parıltı şeridin sh'si. Parıltının doğrusal karışım üssü ve dokusu kutunun durduğu zemine göre
        /// (<paramref name="ground"/>: açık plaka, orta, çok koyu; rules.damage.glowLinearK; <see cref="RaidLabelStyle.ruleGlowLight"/> / <see cref="RaidLabelStyle.ruleGlowMid"/> /
        /// <see cref="RaidLabelStyle.ruleGlowDark"/>; Ek5-G7). Kutunun ortası çapadan <paramref name="offset"/> (tasarımın d'si, y
        /// aşağı) kayık ve liftPx yukarıda. Makinenin hasarı kırmızı kalır (<see cref="ShowDamage"/>).
        /// </summary>
        public void ShowRuleDamage(string value, RaidRuleStyle style, RaidRuleStyle.DamageGround ground, Vector2 offset)
        {
            if (!Steel || style == null || style.Damage == null) { ShowText(value, style != null ? style.DamageText : edgeArmor, style != null ? style.ChipStroke : edgeArmor, 16); return; }
            mode = Mode.RuleDamage; rule = style; damageGround = ground; IsHealth = false; iconMode = false;
            caption.text = value;
            SetScreenOffset(new Vector2(offset.x, -offset.y + style.Damage.Lift));
            gameObject.SetActive(true); dirty = true; Refresh(position);
        }

        /// <summary>Kural hasarının kutusunun zemini (parıltının üssü ve dokusu; tahta karenin zeminine göre verir).</summary>
        public RaidRuleStyle.DamageGround Ground => damageGround;
        /// <summary>Kural hasarının kutusu açık zeminde mi.</summary>
        public bool LightGround => damageGround == RaidRuleStyle.DamageGround.Light;
        /// <summary>Ek5-G6 (testler): kural etiketi ya da kural hasarı kutusu çiziliyor; kutunun yazısı.</summary>
        public bool ShowsRule => mode == Mode.Rule;
        public bool ShowsRuleDamage => mode == Mode.RuleDamage;
        public string CaptionText => caption != null ? caption.text : null;

        /// <summary>Yalnız simge (niyet rozeti): kâğıtsız, verilen boyda (px).</summary>
        public void ShowIcon(Sprite icon, float size, Color tint)
        {
            mode = Mode.Icon;
            IsHealth = false; ink = tint; edge = new Color(0, 0, 0, 0); paperColor = new Color(0, 0, 0, 0);
            caption.gameObject.SetActive(false); armor.gameObject.SetActive(false);
            foreach (var pip in pips) pip.gameObject.SetActive(false);
            if (Steel) { shade.gameObject.SetActive(false); edgeLine.gameObject.SetActive(false); strikeLine.gameObject.SetActive(false); loadIcon.gameObject.SetActive(false); paper.gameObject.SetActive(false); }
            if (targetSprite == null) targetSprite = target.sprite;
            target.gameObject.SetActive(true); target.sprite = icon; target.preserveAspect = true;
            target.rectTransform.anchorMin = target.rectTransform.anchorMax = new Vector2(0, .5f); target.rectTransform.pivot = new Vector2(0, .5f);
            target.rectTransform.sizeDelta = Vector2.one * size; target.rectTransform.anchoredPosition = Vector2.zero;
            root.sizeDelta = Vector2.one * size;
            iconMode = true;
            gameObject.SetActive(true); dirty = true; Refresh(position);
        }

        /// <summary>Uzmanın, köpeğin ve aygıtın etiketi: solda yeşil çizgi, can kareleri, zırh kalkanı, yük çantası. <paramref name="note"/>: aygıtın
        /// kalan turu (başka yerde yazmaz; tasarımda yok).</summary>
        public void ShowPawn(int hp, int max, bool armor = false, bool load = false, string note = null)
        {
            team = true;
            WriteHealth(hp, max, edgeArmor, false, armor, null, null, note, false, load);
        }

        /// <summary>Makinenin etiketi: kırmızı can kareleri. Zırh ve <paramref name="note"/> (CIVATALI, tutsağın kalan turu) tasarımda yok; tutsak
        /// (<paramref name="ours"/>) ekibin rengindedir.</summary>
        public void ShowMachine(int hp, int max, bool armor = false, string note = null, bool ours = false)
        {
            team = ours;
            WriteHealth(hp, max, edgeArmor, false, armor, null, null, note, !ours, false);
        }

        /// <summary>Nesnenin can etiketi (dolap, engel) ve kâğıt görünüşte her birimin etiketi.</summary>
        /// <param name="glyph">Makine türünün işareti (önce gelir); uzmanda null.</param>
        /// <param name="lossInk">Kaybedilen pipin kenarı (kırmızı); verilmezse <paramref name="color"/>.</param>
        /// <param name="machine">Çelikte dolu pipler kırmızı (makine ve nesne; tasarımın pip: C.ai), değilse yeşil (#3DD68C).</param>
        /// <param name="load">Çelikte yük çantası (yükü taşıyan uzman; tasarımın load'u).</param>
        public void ShowHealth(int hp, int max, Color color, bool isTarget, bool isArmored, Sprite glyph = null, Color? lossInk = null, string personName = null,
            bool machine = false, bool load = false)
        {
            team = !machine;
            WriteHealth(hp, max, color, isTarget, isArmored, glyph, lossInk, personName, machine, load);
        }

        void WriteHealth(int hp, int max, Color color, bool isTarget, bool isArmored, Sprite glyph, Color? lossInk, string personName, bool machine, bool load)
        {
            // Kenar her etikette nötr (#463F34); renk piplerde ve işarette
            mode = Mode.Health;
            iconMode = false;
            IsHealth = true; Health = Mathf.Clamp(hp, 0, max); Maximum = max; ink = color; edge = edgeArmor; loss = lossInk ?? color;
            if (targetSprite == null) targetSprite = target.sprite;
            healthName = personName;
            caption.gameObject.SetActive(!string.IsNullOrEmpty(healthName));
            target.gameObject.SetActive(isTarget || glyph != null); armor.gameObject.SetActive(isArmored);
            target.sprite = glyph != null ? glyph : targetSprite;
            target.preserveAspect = true;
            if (Steel)
            {
                pipFill = machine ? steel.machineColor : steel.teamColor; pipEmpty = steel.unitEmpty; healthLoad = load;
                gameObject.SetActive(true); dirty = true; Refresh(position);
                return;
            }
            target.rectTransform.sizeDelta = Vector2.one * glyphSize;
            armor.rectTransform.sizeDelta = new Vector2(pipSize, pipSize * 1.14f);
            ArrangeHealth();
            gameObject.SetActive(true); dirty = true; Refresh(position);
        }

        /// <summary>Yazılı canı ve plakayı yerinde değiştirir (Ek5-D4: darbe oynadığı an); harf, simge, kenar ve görünürlük olduğu gibi kalır.
        /// Canı olmayan etikette bir şey yapmaz.</summary>
        public void SetHealth(int hp, bool armored)
        {
            if (IsHealth)
            {
                Health = Mathf.Clamp(hp, 0, Maximum); armor.gameObject.SetActive(armored);
                if (!Steel) ArrangeHealth();
            }
            else if (Steel && mode == Mode.Place && placeMax > 0) placePips = Mathf.Clamp(hp, 0, placeMax);
            else return;
            dirty = true;
            if (gameObject.activeInHierarchy) Refresh(position);
        }

        void ArrangeHealth()
        {
            float x = padding;
            if (!string.IsNullOrEmpty(healthName))
            {
                caption.fontSize = Mathf.Max(nameFontPixels,14/Mathf.Max(.01f,canvas.scaleFactor));
                caption.text = healthName;
                caption.rectTransform.anchorMin = caption.rectTransform.anchorMax = caption.rectTransform.pivot = new Vector2(0,.5f);
                caption.rectTransform.anchoredPosition = new Vector2(x,0);
                float width = caption.GetPreferredValues(healthName).x;
                caption.rectTransform.sizeDelta = new Vector2(width,healthHeight);
                x += width + glyphGap;
            }
            void Icon(Image image, float after)
            {
                if (!image.gameObject.activeSelf) return;
                image.rectTransform.anchoredPosition = new Vector2(x, 0);
                x += image.rectTransform.sizeDelta.x + after;
            }
            // Sıra: tür işareti → zırh → pipler; uzmanda (işaretsiz) plaka piplerden sonra
            bool plateAfter = !target.gameObject.activeSelf;
            Icon(target, glyphGap);
            if (!plateAfter) Icon(armor, glyphGap);
            for (int i = 0; i < pips.Length; i++)
            {
                var pip = pips[i]; pip.gameObject.SetActive(i < Maximum);
                if (i >= Maximum) continue;
                pip.sprite = i < Health ? fullPip : emptyPip;
                pip.rectTransform.sizeDelta = Vector2.one * pipSize;
                pip.rectTransform.anchoredPosition = new Vector2(x, 0); x += pipSize + gap;
            }
            if (plateAfter && armor.gameObject.activeSelf) { x += glyphGap - gap; Icon(armor, gap); }
            root.sizeDelta = new Vector2(x - gap + padding, healthHeight);
        }

        // ---------- Çelik yerleşim (Ek 5 · Ek5-D2a, D2b; ölçüler steel'de) ----------

        /// <summary>Çocuğu kutunun sol ortasına göre yerleştirir (merkez x, y; boy).</summary>
        static void At(Graphic g, float cx, float cy, float w, float h)
        {
            var r = g.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0, .5f); r.pivot = new Vector2(.5f, .5f);
            r.anchoredPosition = new Vector2(cx, cy); r.sizeDelta = new Vector2(w, h);
        }

        static void Stretch(Graphic g, float margin, float dy)
        {
            var r = g.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(.5f, .5f);
            r.sizeDelta = Vector2.one * (2 * margin); r.anchoredPosition = new Vector2(0, dy);
        }

        void Caption(float pixels, float spacing, TextAlignmentOptions align, float x, float baseline, float width, Color color, TMP_FontAsset bold = null)
        {
            caption.gameObject.SetActive(true);
            caption.font = bold != null ? bold : steel.font;
            caption.fontSize = Mathf.Max(pixels, minimumFontPixels / Mathf.Max(.01f, canvas.scaleFactor));
            caption.characterSpacing = spacing;
            caption.alignment = align;
            var r = caption.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0, .5f);
            r.pivot = new Vector2(align == TextAlignmentOptions.BaselineLeft ? 0 : .5f, .5f);
            // Taban çizgisi dikdörtgenin ortasında (TMP Baseline); kutu yüksekliğinde
            r.anchoredPosition = new Vector2(x, -baseline); r.sizeDelta = new Vector2(width, steel.height);
            captionDrop = baseline;
            caption.color = color;
            // Çelikte koyu yazı yalnız sarı rehber sekmesinde ve kırmızı sıra kutusunda
            var material = bold != null ? (color != steel.orderInk && steel.boldLightText != null ? steel.boldLightText : bold.material) : mode == Mode.Guide || steel.lightText == null ? steel.font.material : steel.lightText;
            if (caption.fontSharedMaterial != material) caption.fontSharedMaterial = material;
        }

        /// <summary>
        /// Yazının tabanını tam piksele oturtur (en çok yarım piksel), tasarımın tuvali gibi: kutu çapasıyla ara pikselde durabilir, ama ara pikseldeki
        /// harfin yatay kolları bir satır fazla boyanır ve yazı tasarımdan kalın çıkar. Yarım piksel aşağı yuvarlanır (tuvalin kuralı).
        /// </summary>
        void SnapBaseline(RectTransform layer)
        {
            float y = (layer.InverseTransformPoint(root.TransformPoint(root.rect.center)).y - captionDrop - layer.rect.yMin) * canvas.scaleFactor;
            var r = caption.rectTransform;
            r.anchoredPosition = new Vector2(r.anchoredPosition.x, (Mathf.Ceil(y - .5f) - y) / canvas.scaleFactor - captionDrop);
        }

        float TextWidth(string value, float pixels, float spacing)
        {
            caption.font = steel.font; caption.fontSize = pixels; caption.characterSpacing = spacing;
            return caption.GetPreferredValues(value).x;
        }

        /// <summary>Kutu: zemin, kenar (dokusu kutudan <see cref="RaidLabelStyle.edgeMargin"/> taşar) ve arkasında gölge ya da parıltı.</summary>
        void Box(float width, float height, Sprite fillSprite, Color fill, Sprite line, Color lineColor, Sprite shadeSprite, Color shadeColor, float margin, float dy)
        {
            root.sizeDelta = new Vector2(width, height);
            paper.gameObject.SetActive(true); paper.sprite = fillSprite; paper.type = fillSprite != null ? Image.Type.Sliced : Image.Type.Simple; paper.color = fill;
            Stretch(paper, 0, 0);
            if (border != null) border.enabled = false;
            edgeLine.gameObject.SetActive(line != null); if (line != null) { edgeLine.sprite = line; edgeLine.pixelsPerUnitMultiplier = 1; edgeLine.type = Image.Type.Sliced; edgeLine.color = lineColor; Stretch(edgeLine, steel.edgeMargin, 0); }
            shade.gameObject.SetActive(shadeSprite != null); if (shadeSprite != null) { shade.sprite = shadeSprite; shade.type = Image.Type.Sliced; shade.color = shadeColor; Stretch(shade, margin, dy); }
        }

        /// <summary>Simgenin tuval boyu: dokusu kendi çözünürlüğünde (PPU 100 = 1 kat).</summary>
        static float Natural(Sprite s) => s.rect.width * 100 / s.pixelsPerUnit;

        /// <summary>Etiketin solundaki 5 px çizgi (ekibin ya da yerin rengi); kenar yok.</summary>
        void SideLine(float height, Color color)
        {
            edgeLine.gameObject.SetActive(true); edgeLine.sprite = null; edgeLine.type = Image.Type.Simple; edgeLine.color = color;
            At(edgeLine, steel.unitLine / 2, 0, steel.unitLine, height);
        }

        void Pips(float x0, float size, float step, int filled, int count, Color full, Color empty)
        {
            var s = steel;
            for (int i = 0; i < pips.Length; i++)
            {
                var pip = pips[i]; pip.gameObject.SetActive(i < count);
                if (i >= count) continue;
                bool on = i < filled;
                pip.sprite = on ? null : s.frame; pip.pixelsPerUnitMultiplier = FrameStroke / s.unitPipStroke; pip.type = on ? Image.Type.Simple : Image.Type.Sliced; pip.color = on ? full : empty;
                pip.preserveAspect = false;
                At(pip, x0 + i * step + size / 2, 0, size, size);
            }
        }

        void LayoutSteel()
        {
            var s = steel;
            strikeLine.gameObject.SetActive(false); loadIcon.gameObject.SetActive(false);
            if (mode != Mode.Health) { target.gameObject.SetActive(false); armor.gameObject.SetActive(false); }
            if (mode != Mode.Health && mode != Mode.Place) foreach (var pip in pips) pip.gameObject.SetActive(false);
            caption.fontStyle = FontStyles.Normal;
            switch (mode)
            {
                case Mode.Health: LayoutUnit(team ? s.unitLine : 0); break;
                case Mode.Place:
                {
                    armor.gameObject.SetActive(false);
                    if (placeMax > 0)
                    {
                        // Canı olan bina: parça etiketi gibi, yazısız (adı inceleme kartında)
                        caption.gameObject.SetActive(false); target.gameObject.SetActive(false);
                        Color own = kind == Kind.Relay || kind == Kind.Civ || kind == Kind.Gate ? s.teamColor : s.machineColor;
                        float step = s.unitPip + s.unitPipGap;
                        Pips(s.unitLine + s.unitPad, s.unitPip, step, placePips, placeMax, own, s.unitEmpty);
                        Box(s.unitLine + s.unitPad + placeMax * step + s.unitTail, s.unitHeight, null, s.unitFill, null, default, null, default, 0, 0);
                        SideLine(s.unitHeight, own);
                        break;
                    }
                    bool icon = kind == Kind.Warn || kind == Kind.Crate || kind == Kind.Relay || kind == Kind.Civ;
                    float spacing = RaidLabelStyle.Em(s.letterSpacing, s.placePixels);
                    float tw = TextWidth(caption.text, s.placePixels, spacing);
                    float tx = s.unitLine + s.placePad + (icon ? s.placeIcon : 0);
                    Pips(0, s.placePip, s.placePipStep, 0, 0, s.ai, s.mute);
                    Caption(s.placePixels, spacing, TextAlignmentOptions.BaselineLeft, tx, s.placeBaseline, tw + 2, ink);
                    var sprite = kind switch { Kind.Warn => s.warn, Kind.Crate => s.crate, Kind.Civ => s.civil, Kind.Relay => s.relay, _ => null };
                    target.gameObject.SetActive(sprite != null);
                    if (sprite != null)
                    {
                        target.sprite = sprite; target.preserveAspect = true; target.type = Image.Type.Simple;
                        target.color = kind switch { Kind.Warn => Color.white, Kind.Crate => s.ink2, Kind.Civ => s.civ, _ => s.ok };
                        At(target, s.unitLine + s.placeIconCenter, 0, Natural(sprite), Natural(sprite));
                    }
                    Box(tx + tw + s.placePad, s.height, null, s.unitFill, null, default, null, default, 0, 0);
                    SideLine(s.height, edgeInk);
                    break;
                }
                case Mode.Order:
                {
                    bool active = order == Order.Active, done = order == Order.Done;
                    float b = s.orderBox;
                    // Sırası gelen kutu parlar; oynamış kutu zemine yakın tonda (doğrusal karışımda da tasarımın alfası), rakamı çizik
                    Box(b, b, null, done ? RaidLabelStyle.Linear(Alpha(s.unitFill, s.doneBoxAlpha), s.doneLinearK) : s.machineColor, null, default,
                        active ? s.orderGlow : null, RaidLabelStyle.Linear(s.orderGlowColor, s.glowLinearK), s.orderGlowMargin, 0);
                    Caption(s.orderPixels, 0, TextAlignmentOptions.Baseline, b / 2, s.orderBaseline, b + 10, done ? Alpha(s.mute, s.doneTextAlpha) : s.orderInk, s.boldFont);
                    if (done)
                    {
                        // Çizginin uçları iki yanda yarım kalınlık taşar
                        strikeLine.gameObject.SetActive(true); strikeLine.sprite = null; strikeLine.type = Image.Type.Simple; strikeLine.color = s.mute;
                        At(strikeLine, b / 2 + (s.strike.x + s.strike.y) / 2, -s.strikeY, s.strike.y - s.strike.x + s.strikeWidth, s.strikeWidth);
                    }
                    break;
                }
                case Mode.Damage:
                {
                    var size = s.damageBox;
                    Box(size.x, size.y, null, s.damageFill, s.frame, s.damageFrame, null, default, 0, 0);
                    Stretch(edgeLine, 0, 0); edgeLine.pixelsPerUnitMultiplier = FrameStroke / s.damageFramePixels;
                    Caption(s.damagePixels, 0, TextAlignmentOptions.Baseline, size.x / 2, s.damageBaseline, size.x + 20, s.damageInk, s.boldFont);
                    break;
                }
                case Mode.Rule:
                {
                    // Bina etiketinin ölçüleri (labels.ek5.place); tasarımın k.meas'ı son harfin aralığını da sayar (rehber sekmesi gibi)
                    float spacing = RaidLabelStyle.Em(s.letterSpacing, s.placePixels);
                    float tw = TextWidth(caption.text, s.placePixels, spacing);
                    float w = tw + s.letterSpacing + 2 * s.placePad + s.placeIcon;
                    Caption(s.placePixels, spacing, TextAlignmentOptions.BaselineLeft, s.placePad + s.placeIcon, s.placeBaseline, tw + 2, rule.ChipText);
                    // ▲ dokusu Tools/ek5/etiket_doku.py'den (rules.label.iconPx / iconHalfPx; labels.ek5.unity.sprites.rule)
                    var icon = s.rule;
                    target.gameObject.SetActive(icon != null);
                    if (icon != null)
                    {
                        target.sprite = icon; target.preserveAspect = true; target.type = Image.Type.Simple; target.color = rule.Ui;
                        At(target, s.placeIconCenter, 0, Natural(icon), Natural(icon));
                    }
                    armor.gameObject.SetActive(false);
                    foreach (var pip in pips) pip.gameObject.SetActive(false);
                    // Kenar 2,2 px: en yakın doku seçili kenarın 2,4'ü (yoksa 1,5)
                    var line = s.edgeSelected != null ? s.edgeSelected : s.edge;
                    Box(w, s.height, s.fill, rule.ChipBg, line, rule.ChipStroke, s.shadow,
                        RaidLabelStyle.Linear(new Color(0, 0, 0, rule.Label.ShadowAlpha), s.shadowLinearK), s.shadowMargin, -s.shadowOffsetY);
                    break;
                }
                case Mode.RuleDamage:
                {
                    var d = rule.Damage;
                    float w = TextWidth(caption.text, d.FontPixels, 0) + d.Pad;
                    Color glow = RaidLabelStyle.Linear(rule.Glow, d.GlowLinearK(damageGround));
                    // Parıltı tasarımın bulanıklığıyla (rules.damage.glowBlurPx 12; yatay dilimli doku, zeminin üssüyle pişmiş); doku yoksa makinenin
                    // kutusununki (bulanıklık 14)
                    var glowSprite = damageGround == RaidRuleStyle.DamageGround.Light ? s.ruleGlowLight : damageGround == RaidRuleStyle.DamageGround.Mid ? s.ruleGlowMid : s.ruleGlowDark;
                    if (glowSprite == null) glowSprite = s.damageGlow;
                    Box(w, d.Height, null, rule.ChipBg, s.damageEdge, rule.ChipStroke, glowSprite, glow, s.damageGlowMargin, 0);
                    if (s.damageEdge == null) { edgeLine.gameObject.SetActive(true); edgeLine.sprite = s.frame; edgeLine.type = Image.Type.Sliced; edgeLine.color = rule.ChipStroke; Stretch(edgeLine, 0, 0); }
                    Caption(d.FontPixels, 0, TextAlignmentOptions.Baseline, w / 2, d.Baseline, w + 20, rule.DamageText);
                    break;
                }
                case Mode.Guide:
                {
                    float spacing = RaidLabelStyle.Em(s.guideSpacing, s.guidePixels);
                    float tw = TextWidth(caption.text, s.guidePixels, spacing);
                    Caption(s.guidePixels, spacing, TextAlignmentOptions.BaselineLeft, s.guidePad, s.guideBaseline, tw + 2, s.guideInk);
                    // Tasarımın ölçüsü (k.meas) son harfin aralığını da sayar, TMP saymaz: kutu o kadar geniş (Ek5-D6)
                    Box(tw + s.guideSpacing + 2 * s.guidePad, s.guideHeight, null, s.guideColor, null, s.edgeColor, s.orderShadow, ShadowInk(1), s.orderShadowMargin, 0);
                    break;
                }
            }
        }

        /// <summary>Çerçeve dokusunun kendi kalınlığı (px; labels.ek5.tag.pipFrameStrokePx): başka kalınlık dilimin ölçeğiyle.</summary>
        const float FrameStroke = 2;

        /// <summary>Parçanın etiketi: (ekipte sol çizgi,) kalan tur yazısı, can kareleri, zırh, yük.</summary>
        void LayoutUnit(float line)
        {
            var s = steel;
            float x = line + s.unitPad, step = s.unitPip + s.unitPipGap;
            target.gameObject.SetActive(false);
            if (string.IsNullOrEmpty(healthName)) caption.gameObject.SetActive(false);
            else
            {
                float nw = TextWidth(healthName, s.leadPixels, 0);
                caption.text = healthName;
                Caption(s.leadPixels, 0, TextAlignmentOptions.BaselineLeft, x, s.leadBaseline, nw + 2, s.ink);
                x += Mathf.Ceil(nw) + s.nameGap;
            }
            Pips(x, s.unitPip, step, Health, Maximum, pipFill, pipEmpty);
            x += Maximum * step;
            if (armor.gameObject.activeSelf)
            {
                armor.sprite = s.shield != null ? s.shield : armor.sprite; armor.preserveAspect = false; armor.type = Image.Type.Simple; armor.color = s.unitShield;
                At(armor, x + s.unitArmor.x / 2, 0, s.unitArmor.x, s.unitArmor.y);
                x += s.unitArmorWidth;
            }
            if (healthLoad && s.brief != null)
            {
                loadIcon.gameObject.SetActive(true); loadIcon.sprite = s.brief; loadIcon.preserveAspect = true; loadIcon.color = s.obj;
                At(loadIcon, x + s.unitLoadPixels / 2, 0, s.unitLoadPixels, s.unitLoadPixels);
                x += s.unitLoadWidth;
            }
            Box(x + s.unitTail, s.unitHeight, null, s.unitFill, null, default, null, default, 0, 0);
            if (line > 0) SideLine(s.unitHeight, s.teamColor);
        }

        static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);

        /// <summary>Kutunun gölgesi, doğrusal karışımın alfasıyla.</summary>
        Color ShadowInk(float alpha) => RaidLabelStyle.Linear(Alpha(steel.shadowColor, alpha), steel.shadowLinearK);

        /// <summary>
        /// Kâğıt mürekkebinin çelikteki karşılığı (düz yazı çağıranları için): kırmızı mürekkep tasarımın kırmızısı (#EF4B3C), koyu
        /// mürekkep (grafit) açık gri yazı (#AEB8BC) ya da nötr kenar (#5B6469); açık ve doygun renkler (olay çipleri) aynen.
        /// </summary>
        public Color SteelInk(Color c, bool line)
        {
            if (!Steel) return c;
            bool red = c.r > 0.35f && c.r > c.g * 1.6f && c.r > c.b * 1.6f;
            if (red) return new Color(steel.ai.r, steel.ai.g, steel.ai.b, c.a);
            float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            if (lum < 0.35f) { var o = line ? steel.edgeColor : steel.ink2; return new Color(o.r, o.g, o.b, c.a); }
            return c;
        }

        public void Refresh(Vector3 worldPosition)
        {
            position = worldPosition;
            if (view == null || canvas == null) return;
            var pixels = new Vector2(view.pixelWidth, view.pixelHeight);
            var matrix = view.projectionMatrix * view.worldToCameraMatrix;
            if (!dirty && lastPosition == position && lastCamera == matrix && lastScale == canvas.scaleFactor && lastPixels == pixels) return;
            bool relayout = dirty || lastScale != canvas.scaleFactor;
            lastPosition = position; lastCamera = matrix; lastScale = canvas.scaleFactor; lastPixels = pixels; dirty = false;
            bool steelOn = Steel && !iconMode;
            if (steelOn)
            {
                if (relayout) LayoutSteel();
            }
            else if (!IsHealth && !iconMode)
            {
                caption.fontSize = Mathf.Max(requestedFontPixels, minimumFontPixels / Mathf.Max(.01f, canvas.scaleFactor));
                root.sizeDelta = caption.GetPreferredValues(caption.text) + new Vector2(10, 6);
                caption.rectTransform.sizeDelta=root.sizeDelta-new Vector2(8,4);
            }
            else if (IsHealth && !string.IsNullOrEmpty(healthName)) ArrangeHealth();
            Vector3 screen = view.WorldToScreenPoint(position);
            var layer = (RectTransform)canvas.transform;
            Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (Steel) root.pivot = screenPivot;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, uiCamera, out var point)) root.anchoredPosition = point + (Steel ? screenOffset : Vector2.zero);
            if (steelOn)
            {
                // Damganın yazısı kutusuyla birlikte büyür ve yükselir: piksele oturtulursa titrer
                if (caption.gameObject.activeSelf && mode != Mode.Damage) SnapBaseline(layer);
                // Saydamlık kök grubunda: çelik renkleri yerleşimde verildi
                if (fade != null) fade.alpha = opacity;
                return;
            }
            Color Fade(Color c) => new Color(c.r, c.g, c.b, c.a * opacity);
            paper.color = Fade(paperColor); border.effectColor = Fade(edge); caption.color = Fade(ink);
            target.color = Fade(ink);
            armor.color = Fade(IsHealth ? edgeArmor : ink);
            for (int i = 0; i < pips.Length; i++) pips[i].color = Fade(!IsHealth || i < Health ? ink : loss);
        }
    }
}
