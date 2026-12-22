using System;
using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>Belge çekmecesinin ses olayları (köprü var olan cue'lara eşler).</summary>
    public enum PassDrawerSound { Open, Close, Switch, Deny }

    /// <summary>
    /// Belge çekmecesinin beş durumu (Rev6 TABLOLAR Durum-oda): lamba, tabla ve kol bunlardan çizilir. Boş: lamba sönük. Belge var
    /// (kapalı): amber yanıp söner. Açık: amber sabit. Karar hazır: yeşil yanıp söner. Gönderiliyor: lamba söner (kol çekildi).
    /// </summary>
    public enum DocDrawerState { Empty, DocWaiting, Open, DecisionReady, Sending }

    /// <summary>
    /// Kapının yanındaki çift taraflı belge çekmecesi (Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md §A): duvarı geçen bir çekmece, dış
    /// kapağı sığınağın dışında. Dışarıdan gelen belge (olay tutanağı, sunucu ödülü) çekmecenin tablasına konur ve lamba amber yanar;
    /// oyuncu çekmeceyi açıp belgeyi alır. Karar verilen belge yeniden tablaya konur, lamba yeşil yanıp söner; yanındaki şalter
    /// çekilince çekmece kapanır ve belge duvarın öbür yanına geçer.
    /// <para>Rev6 Aşama 3 (3.15): beş durum (<see cref="DocDrawerState"/>, <see cref="SetState"/>); süreler, kol açıları, lamba
    /// renkleri ve lambanın gölgesiz nokta ışığı <c>admission.docDrawer.*</c> tokenlarından (eski <c>passDrawer.*</c> okunmaz).
    /// Yanıp sönme iç saatle (<see cref="Advance"/>): bir döngü <c>blinkS</c>, ikinci yarısı sönük; edit modda ölçülür.</para>
    /// <para>
    /// Yalnız çizer ve olay yayar (<see cref="DrawerClicked"/>, <see cref="SwitchClicked"/>, <see cref="Sound"/>): belgeleri, komutları ve
    /// simülasyonu bilmez; durumu köprü (<c>SiginakPassDrawer</c>) her karede yazar. Parçalar <see cref="PartDriver"/>'dır: çekmece
    /// tablası kayar (dinlenme kapalı), lamba malzeme değiştirir (0 sönük, 1 amber, 2 yeşil), şalter kolu döner.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PassDrawer : MonoBehaviour
    {
        [Tooltip("Çekmecenin tablası (Slide; dinlenme kapalı, aralığın öbür ucu tam açık). Belge çapaları bunun çocuğudur.")]
        [SerializeField] PartDriver drawer;
        [Tooltip("Lamba (Swap: 0 sönük, 1 amber, 2 yeşil).")]
        [SerializeField] PartDriver lamp;
        [Tooltip("Şalter kolu (Rotate; dinlenme yukarıda, aralığın öbür ucu çekilmiş).")]
        [SerializeField] PartDriver lever;
        [Tooltip("Çekmecenin önü: tık çekmeceyi açar ya da kapar.")]
        [SerializeField] DeskTarget drawerTarget;
        [Tooltip("Şalter: tık belgeyi duvarın öbür yanına bildirir.")]
        [SerializeField] DeskTarget switchTarget;
        [Tooltip("Lambanın nokta ışığı (gölgesiz; admission.docDrawer.lampLight / lampRangeM). Lamba yanarken ve yanıp sönmenin açık yarısında yanar.")]
        [SerializeField] Light lampLight;
        [Tooltip("Yalnız çekmece kapalı değilken etkin nesneler (kayıt 28: drawerSpot ve BELGE levhası dolgusu). Tam kapanınca kapanır; " +
            "ışıklarını PoseLighting yakar, burası yalnız nesneyi açar ya da kapar.")]
        [SerializeField] GameObject[] openOnly = new GameObject[0];

        public enum Lamp { Off = 0, Amber = 1, Green = 2 }

        bool open;
        Lamp lampState;
        bool blink;
        float pullTimer = -1f;
        DocDrawerState state;
        /// <summary>Yanıp sönmenin iç saati (<see cref="Advance"/> sürer; durum ya da yanıp sönme değişince sıfırlanır).</summary>
        float blinkClock;

        /// <summary>Çekmecenin önüne tıklandı.</summary>
        public event Action DrawerClicked;
        /// <summary>Şaltere tıklandı.</summary>
        public event Action SwitchClicked;
        public event Action<PassDrawerSound> Sound;

        /// <summary>Çekmece açık (ya da açılıyor).</summary>
        public bool IsOpen => open;
        /// <summary>Çekmece tam açık ve duruyor: içindeki belge tıklanabilir.</summary>
        public bool FullyOpen => open && drawer != null && !drawer.Moving && Mathf.Approximately(drawer.Value, OpenValue) || open && drawer == null;
        /// <summary>Çekmece tam kapalı ve duruyor.</summary>
        public bool FullyClosed => !open && (drawer == null || !drawer.Moving && Mathf.Approximately(drawer.Value, drawer.Rest));
        /// <summary>Çekmece ya da şalter hareket ediyor.</summary>
        public bool Moving => drawer != null && drawer.Moving || lever != null && lever.Moving || pullTimer >= 0f;
        /// <summary>Şalter çekiliyor (kol aşağıda ya da dönüyor).</summary>
        public bool Pulling => pullTimer >= 0f;
        public Lamp LampState => lampState;
        public bool Blinking => blink;
        /// <summary>Son <see cref="SetState"/> (TABLOLAR Durum-oda).</summary>
        public DocDrawerState State => state;
        public Light LampLight => lampLight;
        public PartDriver Drawer => drawer;
        public PartDriver LampPart => lamp;
        public PartDriver Lever => lever;
        public DeskTarget DrawerTarget => drawerTarget;
        public DeskTarget SwitchTarget => switchTarget;

        float OpenValue => drawer == null ? 0f : Mathf.Approximately(drawer.Rest, drawer.RangeFrom) ? drawer.RangeTo : drawer.RangeFrom;
        float PulledValue => lever == null ? 0f : Mathf.Approximately(lever.Rest, lever.RangeFrom) ? lever.RangeTo : lever.RangeFrom;

        static float Num(string key, float fallback) => SiginakTheme.Active != null ? SiginakTheme.Active.NumberOf(key, fallback) : fallback;
        static Color Col(string key, Color fallback) => BoardViewUtil.Col(key, fallback);
        /// <summary>Bir tam yanıp sönme döngüsü (s; ikinci yarısı sönük).</summary>
        public static float BlinkS => Mathf.Max(0.05f, Num("admission.docDrawer.blinkS", 0.8f));
        /// <summary>Tablanın açılış süresi (s).</summary>
        public static float TrayOutS => Num("admission.docDrawer.trayOutS", 0.45f);
        /// <summary>Tablanın kapanış süresi (s).</summary>
        public static float TrayInS => Num("admission.docDrawer.trayInS", 0.6f);
        /// <summary>Kolun inişi ve dönüşü (s).</summary>
        public static float LeverS => Num("admission.docDrawer.leverS", 0.15f);
        /// <summary>Kolun aşağıda bekleyişi (s).</summary>
        public static float LeverHoldS => Num("admission.docDrawer.leverHoldS", 0.12f);
        /// <summary>Lambanın nokta ışığının şiddeti ve menzili (m).</summary>
        public static float LampLightIntensity => Num("admission.docDrawer.lampLight", 0.8f);
        public static float LampRangeM => Num("admission.docDrawer.lampRangeM", 1.3f);

        /// <summary>Lamba durumunun rengi (token <c>admission.docDrawer.lamp.*</c>).</summary>
        public static Color LampColor(Lamp l) => l == Lamp.Amber ? Col("admission.docDrawer.lamp.amber", new Color32(0xFF, 0xB0, 0x60, 0xFF))
            : l == Lamp.Green ? Col("admission.docDrawer.lamp.green", new Color32(0x7F, 0xE0, 0x8F, 0xFF))
            : Col("admission.docDrawer.lamp.off", new Color32(0x3A, 0x2A, 0x12, 0xFF));

        /// <summary>Bağlar (tek seferlik sahne script'i ve testler); <paramref name="light"/> lambanın nokta ışığı (isteğe bağlı).</summary>
        public void Configure(PartDriver drawerPart, PartDriver lampPart, PartDriver leverPart, DeskTarget drawerHit, DeskTarget switchHit,
            Light light = null)
        {
            drawer = drawerPart; lamp = lampPart; lever = leverPart; drawerTarget = drawerHit; switchTarget = switchHit; lampLight = light;
        }

        void OnEnable()
        {
            if (drawerTarget != null) drawerTarget.Clicked += OnDrawerClicked;
            if (switchTarget != null) switchTarget.Clicked += OnSwitchClicked;
            ApplyOpenOnly();
        }

        void OnDisable()
        {
            if (drawerTarget != null) drawerTarget.Clicked -= OnDrawerClicked;
            if (switchTarget != null) switchTarget.Clicked -= OnSwitchClicked;
        }

        void OnDrawerClicked() => DrawerClicked?.Invoke();
        void OnSwitchClicked() => SwitchClicked?.Invoke();

        /// <summary>Testler: tıkları sentetik verir.</summary>
        public void ClickDrawer() => OnDrawerClicked();
        public void ClickSwitch() => OnSwitchClicked();

        /// <summary>Çekmece açılır (açıksa bir şey olmaz).</summary>
        public void Open()
        {
            if (open) return;
            open = true;
            if (drawer != null) drawer.AnimateTo(OpenValue, TrayOutS);
            Sound?.Invoke(PassDrawerSound.Open);
        }

        /// <summary>Çekmece kapanır (kapalıysa bir şey olmaz).</summary>
        public void Close()
        {
            if (!open) return;
            open = false;
            if (drawer != null) drawer.AnimateTo(drawer.Rest, TrayInS);
            Sound?.Invoke(PassDrawerSound.Close);
        }

        /// <summary>Animasyonsuz açık ya da kapalı (yükleme, testler); şalter dinlenmeye döner.</summary>
        public void SetOpenNow(bool on)
        {
            open = on;
            pullTimer = -1f;
            if (drawer != null) drawer.Set(on ? OpenValue : drawer.Rest);
            if (lever != null) lever.Set(lever.Rest);
        }

        /// <summary>
        /// Beş durumdan biri (köprü her karede yazar): boş → sönük; belge var → amber yanıp söner; açık → amber sabit; karar hazır →
        /// yeşil yanıp söner; gönderiliyor → sönük.
        /// </summary>
        public void SetState(DocDrawerState s)
        {
            state = s;
            switch (s)
            {
                case DocDrawerState.DocWaiting: SetLamp(Lamp.Amber, true); break;
                case DocDrawerState.Open: SetLamp(Lamp.Amber, false); break;
                case DocDrawerState.DecisionReady: SetLamp(Lamp.Green, true); break;
                default: SetLamp(Lamp.Off, false); break;
            }
        }

        /// <summary>Lamba: durum ve yanıp sönme (yanıp sönerken döngünün ikinci yarısı sönük; durum değişince döngü baştan).</summary>
        public void SetLamp(Lamp lampValue, bool blinking)
        {
            bool b = blinking && lampValue != Lamp.Off;
            if (lampValue != lampState || b != blink) blinkClock = 0f;
            lampState = lampValue;
            blink = b;
            ApplyLamp();
        }

        /// <summary>Şalter kolu çekilir: aşağı iner, kısa bekler ve geri kalkar (ses bir kez).</summary>
        public void PullSwitch()
        {
            if (pullTimer >= 0f) return;
            pullTimer = LeverS + LeverHoldS;
            if (lever != null) lever.AnimateTo(PulledValue, LeverS);
            Sound?.Invoke(PassDrawerSound.Switch);
        }

        /// <summary>Şaltere boşuna tık: kol kıpırdamaz, ret sesi.</summary>
        public void Deny() => Sound?.Invoke(PassDrawerSound.Deny);

        void Update() => Advance(Time.unscaledDeltaTime);

        /// <summary>Şalterin dönüşünü ve lambanın yanıp sönmesini ilerletir (edit modda testler sürer; parçalar kendi Update'inde).</summary>
        public void Advance(float dt)
        {
            ApplyOpenOnly();
            blinkClock += Mathf.Max(0f, dt);
            if (pullTimer >= 0f)
            {
                pullTimer -= Mathf.Max(0f, dt);
                if (pullTimer < 0f)
                {
                    pullTimer = -1f;
                    if (lever != null) lever.AnimateTo(lever.Rest, LeverS);
                }
            }
            ApplyLamp();
        }

        /// <summary>Çekmece kapalı değilken (açık, açılıyor ya da kapanıyor) etkin nesneler; tam kapalıyken kapalı.</summary>
        public IReadOnlyList<GameObject> OpenOnly => openOnly;

        void ApplyOpenOnly()
        {
            if (openOnly == null) return;
            bool on = !FullyClosed;
            foreach (var go in openOnly)
                if (go != null && go.activeSelf != on) go.SetActive(on);
        }

        void ApplyLamp()
        {
            int s = (int)lampState;
            // Yanıp sönme: döngünün (blinkS) ikinci yarısı sönük; saat 0'da açık yarıdadır
            if (blink && Mathf.Repeat(blinkClock / BlinkS, 1f) >= 0.5f) s = 0;
            if (lamp != null && lamp.SwapState != s) lamp.SetSwap(s);
            if (lampLight == null) return;
            bool on = s != 0;
            if (lampLight.enabled != on) lampLight.enabled = on;
            if (!on) return;
            lampLight.color = LampColor((Lamp)s);
            lampLight.intensity = LampLightIntensity;
            lampLight.range = LampRangeM;
        }
    }
}
