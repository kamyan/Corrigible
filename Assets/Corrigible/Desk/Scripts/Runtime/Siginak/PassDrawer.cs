using System;
using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Belge çekmecesinin ses olayları (köprü var olan cue'lara eşler). <see cref="Switch"/>: kol indirilerek kapandı; <see cref="Nudge"/>:
    /// bekleyen belge tablayı kımıldattı.
    /// </summary>
    public enum PassDrawerSound { Open, Close, Switch, Nudge }

    /// <summary>
    /// Belge çekmecesinin beş durumu (Rev6 TABLOLAR Durum-oda): ışık bunlardan çizilir. Boş: sönük. Belge var (kapalı): cam amber, nabızla.
    /// Açık: içerideki ampul amber, sabit. Karar hazır: ampul sıcak beyaz, kolun arkasındaki oklar yeşil ve aşağı akar. Gönderiliyor:
    /// tabla girerken hepsi söner.
    /// </summary>
    public enum DocDrawerState { Empty, DocWaiting, Open, DecisionReady, Sending }

    /// <summary>
    /// Kapının yanındaki çift taraflı belge çekmecesi (Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md §A; model ve ışık:
    /// Docs/UI_Rev6/SonSalter_BelgeCekmecesi, 25 Aralık 2026). Kutu duvarın önündedir: arkası lastik perde, önü buzlu cam kapak. Kol
    /// çekmeceye bir mille bağlıdır: çekmece çıkınca kol kalkar, kol inince çekmece girer.
    /// <para>
    /// Yalnız çizer ve olay yayar (<see cref="DrawerClicked"/>, <see cref="SwitchClicked"/>, <see cref="Sound"/>): belgeleri, komutları ve
    /// simülasyonu bilmez; durumu köprü (<c>SiginakPassDrawer</c>) her karede yazar. Tek hareket tablanınkidir (<see cref="PartDriver"/>,
    /// Slide; dinlenme kapalı); kol ve kapak her karede onun yolundan (<see cref="Travel"/>) hesaplanır (<see cref="Advance"/>), bu yüzden
    /// yarıda kesilen açılışta da birliktedirler. Süreler, açılar, renkler ve şiddetler <c>admission.docDrawer.*</c>.
    /// </para>
    /// </summary>
    // Tablanın PartDriver'ı Update'te kayar; kol ve kapak aynı karede onu izlesin
    [DefaultExecutionOrder(10)]
    [DisallowMultipleComponent]
    public sealed class PassDrawer : MonoBehaviour
    {
        /// <summary>Çekmecenin parçaları (sahne bağlar).</summary>
        [Serializable]
        public struct Parts
        {
            [Tooltip("Çekmecenin tablası (Slide; dinlenme kapalı, aralığın öbür ucu tam açık). Belge çapaları bunun altındadır.")]
            public PartDriver drawer;
            [Tooltip("Kol (Rotate; aralık admission.docDrawer.lever: aşağıda kapalı, yukarıda açık). Tablayı izler.")]
            public PartDriver lever;
            [Tooltip("Buzlu cam kapak: kendi x ekseninde içeri katlanır. Tablayı izler.")]
            public Transform flap;
            [Tooltip("Kapağın camı ve içerideki ampul: ışımasını kod yazar.")]
            public Renderer glass, tube;
            [Tooltip("Kolun arkasındaki oklar, yukarıdan aşağı.")]
            public Renderer[] arrows;
            [Tooltip("Gölgesiz nokta ışıkları: kutunun içi, önü ve kol.")]
            public Light inside, front, leverLight;
            [Tooltip("Tablayla giden ön: tık çekmeceyi açar ya da kapar.")]
            public DeskTarget drawerTarget;
            [Tooltip("Kutunun kendisi: kapalıyken önle aynı tık. Çekmece açıkken alanı kapanır, içerideki belgenin üst kenarına tık belgeye gitsin.")]
            public DeskTarget boxTarget;
            [Tooltip("Kol: tık çekmeceyi kapar (karar hazırsa belge gider) ya da açar.")]
            public DeskTarget switchTarget;
        }

        [SerializeField] Parts parts;
        [Tooltip("Yalnız çekmece kapalı değilken etkin nesneler (kayıt 28: drawerSpot). Tam kapanınca kapanır; ışığını PoseLighting yakar, " +
            "burası yalnız nesneyi açar ya da kapar.")]
        [SerializeField] GameObject[] openOnly = new GameObject[0];

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        bool open, pulling;
        DocDrawerState state;
        /// <summary>Belgenin gelişinden, kararın konuşundan ve gönderilişten beri geçen süre (s).</summary>
        float pulseClock, arrowClock, sendClock;
        /// <summary>Kapı pozunda bekleyen belgenin süresi, sonraki kımıldayışın anı ve sürenin yaşı (−1: kımıldamıyor).</summary>
        float waited, nextNudge, nudge = -1f;
        MaterialPropertyBlock block;

        /// <summary>Çekmecenin önüne (ya da kutusuna) tıklandı.</summary>
        public event Action DrawerClicked;
        /// <summary>Kola tıklandı.</summary>
        public event Action SwitchClicked;
        public event Action<PassDrawerSound> Sound;

        PartDriver Slide => parts.drawer;

        /// <summary>Çekmece açık (ya da açılıyor).</summary>
        public bool IsOpen => open;
        /// <summary>Çekmece tam açık ve duruyor: içindeki belge tıklanabilir.</summary>
        public bool FullyOpen => open && (Slide == null || !Slide.Moving && Mathf.Approximately(Slide.Value, OpenValue));
        /// <summary>Çekmece kapalı ve duruyor (bekleyen belgenin kımıldayışı sayılmaz).</summary>
        public bool FullyClosed => !open && (Slide == null || Nudging || !Slide.Moving && Mathf.Approximately(Slide.Value, Slide.Rest));
        /// <summary>Belge gönderiliyor: tabla giriyor, kol iniyor.</summary>
        public bool Pulling => pulling;
        /// <summary>Bekleyen belge tablayı kımıldatıyor.</summary>
        public bool Nudging => nudge >= 0f;
        /// <summary>Kapı pozunda, oda boşta (köprü her karede yazar): bekleyen belge yalnız o zaman kımıldar.</summary>
        public bool CanNudge { get; set; }
        /// <summary>Son <see cref="SetState"/> (TABLOLAR Durum-oda).</summary>
        public DocDrawerState State => state;
        /// <summary>Tablanın yolu: 0 kapalı, 1 tam açık.</summary>
        public float Travel => Slide == null ? (open ? 1f : 0f) : Mathf.InverseLerp(Slide.Rest, OpenValue, Slide.Value);
        /// <summary>Camın ve okların o anki düzeyi (0 sönük; testler ve denetim kareleri).</summary>
        public float GlassLevel { get; private set; }
        public float ArrowLevel { get; private set; }
        public Parts Wired => parts;
        public PartDriver Drawer => parts.drawer;
        public PartDriver Lever => parts.lever;
        public DeskTarget DrawerTarget => parts.drawerTarget;
        public DeskTarget BoxTarget => parts.boxTarget;
        public DeskTarget SwitchTarget => parts.switchTarget;
        /// <summary>Çekmece kapalı değilken (açık, açılıyor ya da kapanıyor) etkin nesneler; tam kapalıyken kapalı.</summary>
        public IReadOnlyList<GameObject> OpenOnly => openOnly;

        float OpenValue => Slide == null ? 0f : Mathf.Approximately(Slide.Rest, Slide.RangeFrom) ? Slide.RangeTo : Slide.RangeFrom;

        // ------------------------------------------------------------------ tema

        const string Root = "admission.docDrawer.";
        static float Num(string key, float fallback) => SiginakTheme.Active != null ? SiginakTheme.Active.NumberOf(Root + key, fallback) : fallback;
        static Color Col(string key, Color fallback) => BoardViewUtil.Col(Root + key, fallback);
        /// <summary>Tablanın açılış ve kapanış süresi (s).</summary>
        public static float TrayOutS => Num("trayOutS", 0.45f);
        public static float TrayInS => Num("trayInS", 0.6f);
        /// <summary>Kolun açısı çekmece kapalıyken ve tam açıkken (derece).</summary>
        public static float LeverDownDeg => Num("lever.downDeg", -48f);
        public static float LeverUpDeg => Num("lever.upDeg", 62f);
        /// <summary>Kapağın katlanmış açısı (derece) ve tam katlandığı yol (tablanın yolunun payı).</summary>
        public static float FlapOpenDeg => Num("flap.openDeg", -78f);
        public static float FlapAt => Mathf.Max(0.01f, Num("flap.openAt", 0.22f));
        static Color Amber => Col("glow.color", new Color32(0xFF, 0xB0, 0x60, 0xFF));
        static Color Warm => Col("glow.tubeReady.color", new Color32(0xFF, 0xE7, 0xC4, 0xFF));

        /// <summary>Bekleyen belgenin nabzı (<c>deskCue</c> ile aynı biçim): belge gelince 1, sonra <c>glow.low</c> ile 1 arasında.</summary>
        public static float Pulse(float t)
        {
            float low = Num("glow.low", 0.25f);
            return low + (1 - low) * (0.5f + 0.5f * Mathf.Cos(2 * Mathf.PI * Num("glow.pulseHz", 0.5f) * t));
        }

        /// <summary><paramref name="i"/>. okun düzeyi (0 en üstteki): parlaklık yukarıdan aşağı akar.</summary>
        public static float ArrowAt(float t, int i)
        {
            float period = Mathf.Max(0.05f, Num("arrows.periodS", 1.3f)), low = Num("arrows.low", 0.22f), rise = Mathf.Max(0.01f, Num("arrows.riseS", 0.39f) / period);
            float f = Mathf.Repeat((t - i * Num("arrows.stepS", 0.143f)) / period, 1);
            return low + (Num("arrows.peak", 1.2f) - low) * Mathf.Max(0, 1 - Mathf.Abs(f - 0.18f) / rise);
        }

        // ------------------------------------------------------------------ kurulum ve tıklar

        /// <summary>Bağlar (tek seferlik sahne script'i ve testler).</summary>
        public void Configure(Parts wired, GameObject[] onlyWhileOpen = null)
        {
            parts = wired;
            if (onlyWhileOpen != null) openOnly = onlyWhileOpen;
            Link();
            Draw();
        }

        void OnEnable()
        {
            if (parts.drawerTarget != null) parts.drawerTarget.Clicked += ClickDrawer;
            if (parts.boxTarget != null) parts.boxTarget.Clicked += ClickDrawer;
            if (parts.switchTarget != null) parts.switchTarget.Clicked += ClickSwitch;
            ApplyOpenOnly();
        }

        void OnDisable()
        {
            if (parts.drawerTarget != null) parts.drawerTarget.Clicked -= ClickDrawer;
            if (parts.boxTarget != null) parts.boxTarget.Clicked -= ClickDrawer;
            if (parts.switchTarget != null) parts.switchTarget.Clicked -= ClickSwitch;
        }

        public void ClickDrawer() => DrawerClicked?.Invoke();
        public void ClickSwitch() => SwitchClicked?.Invoke();

        // ------------------------------------------------------------------ hareket

        /// <summary>Çekmece açılır (açıksa bir şey olmaz).</summary>
        public void Open()
        {
            if (open) return;
            open = true;
            pulling = false;
            nudge = -1f;
            if (Slide != null) Slide.AnimateTo(OpenValue, TrayOutS);
            Sound?.Invoke(PassDrawerSound.Open);
        }

        /// <summary>
        /// Çekmece kapanır (kapalıysa bir şey olmaz). <paramref name="byLever"/>: kol indirildi (sesi başka); <paramref name="sending"/>:
        /// tabladaki belge gidiyor, kapanana dek <see cref="Pulling"/>.
        /// </summary>
        public void Close(bool byLever = false, bool sending = false)
        {
            if (!open) return;
            open = false;
            pulling = sending;
            if (Slide != null) Slide.AnimateTo(Slide.Rest, TrayInS);
            Sound?.Invoke(byLever ? PassDrawerSound.Switch : PassDrawerSound.Close);
        }

        /// <summary>Animasyonsuz açık ya da kapalı (yükleme, testler); kol ve kapak da yerine geçer.</summary>
        public void SetOpenNow(bool on)
        {
            open = on;
            pulling = false;
            nudge = -1f;
            if (Slide != null) Slide.Set(on ? OpenValue : Slide.Rest);
            Link();
            Draw();
        }

        /// <summary>Beş durumdan biri (köprü her karede yazar).</summary>
        public void SetState(DocDrawerState s)
        {
            if (s == state) return;
            // Açılıp okunmadan kapanan çekmecede nabız kaldığı yerden sürer
            if (s == DocDrawerState.DocWaiting && state != DocDrawerState.Open) pulseClock = 0f;
            if (s == DocDrawerState.DecisionReady) arrowClock = 0f;
            if (s == DocDrawerState.Sending) sendClock = 0f;
            state = s;
            Draw();
        }

        void Update() => Advance(Time.unscaledDeltaTime);

        /// <summary>Kolu ve kapağı tablaya bağlar, saatleri ve ışığı ilerletir (edit modda testler sürer; tabla kendi Update'inde).</summary>
        public void Advance(float dt)
        {
            dt = Mathf.Max(0f, dt);
            pulseClock += dt;
            arrowClock += dt;
            sendClock += dt;
            Wait(dt);
            Link();
            ApplyOpenOnly();
            if (pulling && FullyClosed) pulling = false;
            Draw();
        }

        /// <summary>Kol ve kapak ayrı canlandırılmaz: ikisi de tablanın yolundan.</summary>
        void Link()
        {
            float k = Travel;
            if (parts.lever != null) parts.lever.Set(Mathf.Lerp(LeverDownDeg, LeverUpDeg, k));
            if (parts.flap != null) parts.flap.localRotation = Quaternion.Euler(FlapOpenDeg * Mathf.Clamp01(k / FlapAt), 0, 0);
        }

        /// <summary>Belge kapıda okunmadan beklerse tabla <c>nudge.moveM</c> çıkıp girer; <c>nudge.repeatS</c>'te bir yinelenir.</summary>
        void Wait(float dt)
        {
            if (state != DocDrawerState.DocWaiting || !CanNudge || !FullyClosed)
            {
                waited = 0f;
                nextNudge = Num("nudge.afterS", 20f);
                if (Nudging) EndNudge();
                return;
            }
            waited += dt;
            if (Nudging) nudge += dt;
            else if (waited >= nextNudge)
            {
                nudge = 0f;
                nextNudge = waited + Num("nudge.repeatS", 20f);
                Sound?.Invoke(PassDrawerSound.Nudge);
            }
            if (!Nudging || Slide == null) return;
            float seconds = Mathf.Max(0.01f, Num("nudge.forS", 0.6f));
            if (nudge >= seconds) { EndNudge(); return; }
            float move = Num("nudge.moveM", 0.008f) * (0.5f - 0.5f * Mathf.Cos(2 * Mathf.PI * Num("nudge.hz", 9f) * nudge)) * (1 - nudge / seconds);
            Slide.Set(Mathf.MoveTowards(Slide.Rest, OpenValue, move));
        }

        void EndNudge()
        {
            nudge = -1f;
            if (!open && Slide != null) Slide.Set(Slide.Rest);
        }

        void ApplyOpenOnly()
        {
            if (parts.boxTarget != null && parts.boxTarget.TryGetComponent<Collider>(out var box) && box.enabled == open) box.enabled = !open;
            if (openOnly == null) return;
            bool on = !FullyClosed;
            foreach (var go in openOnly)
                if (go != null && go.activeSelf != on) go.SetActive(on);
        }

        // ------------------------------------------------------------------ ışık

        /// <summary>
        /// Durumun ışığı. Cam yalnız kapak kapalıyken yanar: açılırken kapağın payıyla ampulün sabit ışığına devreder (ani sıçrama olmasın).
        /// </summary>
        void Draw()
        {
            float glass = 0, front = 0, inside = 0, tube = 0, arrows = 0;
            var bulb = Amber;
            switch (state)
            {
                case DocDrawerState.DocWaiting:
                case DocDrawerState.Open:
                    float p = Pulse(pulseClock), folded = Mathf.Clamp01(Travel / FlapAt);
                    glass = p * (1 - folded);
                    tube = Mathf.Lerp(p * Num("glow.tubeClosed", 30f), Num("glow.tubeOpen", 13f), folded);
                    front = Mathf.Lerp(p, Num("glow.openLight", 0.45f), folded);
                    inside = Mathf.Lerp(p, 1, folded);
                    break;
                case DocDrawerState.DecisionReady:
                case DocDrawerState.Sending:
                    bool sending = state == DocDrawerState.Sending;
                    bulb = Warm;
                    inside = sending ? Travel : 1;
                    tube = inside * Num("glow.tubeReady.value", 36f);
                    arrows = sending ? Mathf.Clamp01(1 - sendClock / Mathf.Max(0.01f, Num("arrows.fadeS", 0.4f))) : 1;
                    break;
            }
            GlassLevel = glass;
            Emit(parts.glass, Amber, glass * Num("glow.glass", 3.2f));
            Emit(parts.tube, bulb, tube);
            float sum = 0;
            int count = parts.arrows != null ? parts.arrows.Length : 0;
            var arrow = Col("arrows.color", new Color32(0x59, 0xE7, 0x7C, 0xFF));
            for (int i = 0; i < count; i++)
            {
                float level = arrows > 0 ? arrows * ArrowAt(arrowClock, i) : 0;
                sum += level;
                Emit(parts.arrows[i], arrow, level * Num("arrows.value", 1.5f));
            }
            ArrowLevel = count > 0 ? sum / count : 0;
            Shine(parts.front, "lights.amber", Amber, front);
            Shine(parts.leverLight, "lights.green", new Color32(0x7F, 0xE0, 0x8F, 0xFF), ArrowLevel);
            Shine(parts.inside, "lights.inside", bulb, inside);
        }

        /// <summary>Işıma HDR ve doğrusal yazılır (SetColor renk uzayı dönüştürürdü).</summary>
        void Emit(Renderer r, Color colour, float value)
        {
            if (r == null) return;
            block ??= new MaterialPropertyBlock();
            Vector4 v = colour.linear * value;
            r.GetPropertyBlock(block);
            if (block.GetVector(EmissionId) == v && !block.isEmpty) return;
            block.SetVector(EmissionId, v);
            r.SetPropertyBlock(block);
        }

        static void Shine(Light l, string key, Color fallback, float level)
        {
            if (l == null) return;
            bool on = level > 0;
            if (l.enabled != on) l.enabled = on;
            if (!on) return;
            l.color = Col(key + ".color", fallback);
            l.intensity = level * Num(key + ".intensity", 0.5f);
            l.range = Num(key + ".rangeM", 1f);
        }
    }
}
