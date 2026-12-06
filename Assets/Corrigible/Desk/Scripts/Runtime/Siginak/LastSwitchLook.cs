using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Son şalterin görünüşü (Ek 4 · E4 adım 4b; E4_plan §5 4b, salter_kls.md §2.3): KİLİTLİ bandı (takılı / düşmüş / yok), mühür
    /// (sağlam / kesik / yok), lamba camı (sönük / amber / kırmızı) ve lambanın nokta ışığı, finalde levhanın asma kilidi. Bunları
    /// yalnız bu bileşen sürer: <see cref="ShiftSwitch"/>'in <c>lockBand</c> ve <c>readyLamp</c> alanları son şalterde boştur (iki bileşen
    /// aynı nesneye yazmasın). Durumu köprü (<c>SiginakLastSwitch</c>) her karede verir; bileşen simülasyonu görmez, kayda girmez,
    /// kayıttan yüklenince görünüş sim'den yeniden türer.
    /// <para>
    /// <see cref="Resolve"/> saf öncelik tablosudur (ilk tutan kazanır): final (<c>MarsOpen</c>) &gt; on iki bölge özgür değil &gt;
    /// bekleyen karar (kuşatma ya da sunucu ödülü; tasarımın KLSP'si: bant ve mühür takılı) &gt; sunum kilidi (mühür kesik, bant yok,
    /// lamba sönük) &gt; çekilebilir; çekilebilirde şalterin evresi: hazırken bant düşmüş, kapak kalkık / kol inik / ret sürerken bant yok,
    /// damga basılırken lamba kırmızı.
    /// </para>
    /// </summary>
    public sealed class LastSwitchLook : MonoBehaviour
    {
        public enum Band { None, On, Fallen }
        public enum Seal { None, Intact, Cut }
        public enum Lamp { Off, Amber, Red }

        /// <summary>Bir durumun görünüşü.</summary>
        public struct Look
        {
            public Band Band;
            public Seal Seal;
            public Lamp Lamp;
            /// <summary>Levhanın asma kilidi (yalnız final; <c>lastSwitch.plate.padlockInFinal</c>).</summary>
            public bool Padlock;

            public override string ToString() => Band + "/" + Seal + "/" + Lamp + (Padlock ? "/kilit" : "");
        }

        /// <summary>Görünüşün girdileri (köprünün okuduğu sim ve sunum durumu).</summary>
        public struct Inputs
        {
            /// <summary>Kayıtta son şalter var (kartlı oyun ve final yolu).</summary>
            public bool HasSwitch;
            public bool MarsOpen;
            public bool AllRegionsFree;
            /// <summary>Bekleyen karar: kuşatma ya da sunucu ödülü (<c>LastSwitchViewBuilder.DecisionPending</c>).</summary>
            public bool DecisionPending;
            /// <summary>Şalterin evresi (kilitliyse <see cref="ShiftPhase.Locked"/>).</summary>
            public ShiftPhase Phase;
            /// <summary>BAĞLANTI EMRİ damgası basılıyor.</summary>
            public bool Stamping;
        }

        [Header("Parçalar (GLB örnekleri; açılıp kapanır)")]
        [SerializeField] GameObject[] band = new GameObject[0];
        [SerializeField] GameObject[] bandFallen = new GameObject[0];
        [SerializeField] GameObject[] seal = new GameObject[0];
        [Tooltip("Kesik mühür; kapaktaki tel ucu kapağın menteşesine taşındı, o da burada.")]
        [SerializeField] GameObject[] sealCut = new GameObject[0];
        [SerializeField] GameObject padlock;
        [Header("Lamba")]
        [SerializeField] Renderer lampGlass;
        [SerializeField] Material lampOff, lampAmber, lampRed;
        [Tooltip("salter.js PointLight(lampColor, 0,35, 0,45, 2): yalnız lamba yanarken açık; rengi lastSwitch.lamp.amber/red.")]
        [SerializeField] Light lampLight;

        bool shown;

        /// <summary>Son gösterilen görünüş.</summary>
        public Look Current { get; private set; }

        /// <summary>Öncelik tablosu (E4_plan §5 4b). Saf: yalnız girdilere bakar.</summary>
        public static Look Resolve(Inputs i)
        {
            if (i.HasSwitch && i.MarsOpen) return new Look { Band = Band.None, Seal = Seal.None, Lamp = Lamp.Red, Padlock = PadlockInFinal };
            if (!i.HasSwitch || !i.AllRegionsFree || i.DecisionPending) return new Look { Band = Band.On, Seal = Seal.Intact, Lamp = Lamp.Off };
            if (i.Phase == ShiftPhase.Locked) return new Look { Band = Band.None, Seal = Seal.Cut, Lamp = Lamp.Off };
            if (i.Stamping) return new Look { Band = Band.None, Seal = Seal.Cut, Lamp = Lamp.Red };
            if (i.Phase == ShiftPhase.Ready) return new Look { Band = Band.Fallen, Seal = Seal.Cut, Lamp = Lamp.Amber };
            return new Look { Band = Band.None, Seal = Seal.Cut, Lamp = Lamp.Amber };
        }

        static bool PadlockInFinal => SiginakTheme.Active == null || SiginakTheme.Active.Bool("lastSwitch.plate.padlockInFinal", true);

        /// <summary>Girdilerden görünüşü kurar (her karede çağrılabilir; değişmeyene dokunmaz).</summary>
        public void Show(Inputs inputs) => Show(Resolve(inputs));

        public void Show(Look look)
        {
            if (shown && look.Band == Current.Band && look.Seal == Current.Seal && look.Lamp == Current.Lamp && look.Padlock == Current.Padlock) return;
            shown = true;
            Current = look;
            Set(band, look.Band == Band.On);
            Set(bandFallen, look.Band == Band.Fallen);
            Set(seal, look.Seal == Seal.Intact);
            Set(sealCut, look.Seal == Seal.Cut);
            if (padlock != null && padlock.activeSelf != look.Padlock) padlock.SetActive(look.Padlock);
            if (lampGlass != null)
            {
                var m = look.Lamp == Lamp.Red ? lampRed : look.Lamp == Lamp.Amber ? lampAmber : lampOff;
                if (m != null && lampGlass.sharedMaterial != m) lampGlass.sharedMaterial = m;
            }
            if (lampLight != null)
            {
                bool lit = look.Lamp != Lamp.Off;
                if (lit)
                {
                    var theme = SiginakTheme.Active;
                    if (theme != null) lampLight.color = theme.ColorOf(look.Lamp == Lamp.Red ? "lastSwitch.lamp.red" : "lastSwitch.lamp.amber");
                }
                if (lampLight.enabled != lit) lampLight.enabled = lit;
            }
        }

        static void Set(GameObject[] parts, bool on)
        {
            if (parts == null) return;
            foreach (var p in parts)
                if (p != null && p.activeSelf != on) p.SetActive(on);
        }

        /// <summary>Tek seferlik sahne/prefab script'i bağlar.</summary>
        public void Configure(GameObject[] bandParts, GameObject[] fallenParts, GameObject[] sealParts, GameObject[] cutParts, GameObject padlockObject,
                              Renderer glass, Material off, Material amber, Material red, Light light)
        {
            band = bandParts; bandFallen = fallenParts; seal = sealParts; sealCut = cutParts; padlock = padlockObject;
            lampGlass = glass; lampOff = off; lampAmber = amber; lampRed = red; lampLight = light;
            shown = false;
        }

        // Testler ve ölçüm için salt okunur erişim
        public GameObject[] BandParts => band;
        public GameObject[] FallenParts => bandFallen;
        public GameObject[] SealParts => seal;
        public GameObject[] CutParts => sealCut;
        public GameObject Padlock => padlock;
        public Renderer LampGlass => lampGlass;
        public Light LampLight => lampLight;
    }
}
