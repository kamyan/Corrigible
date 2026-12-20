using System;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Harita kâğıdının poz başına aydınlığı (Ek 4 · E3 4c; S13, K18, cevap Q3). Harita tuvali, ön fiş ve yaralı etiketi PostWorld
    /// katmanında (8; <c>PC_Renderer_Oda</c>, son işlemden sonra, ışıksız ve ton eşlemesiz) çizilir: kâğıt Neutral tavanında (L* ≈ 80)
    /// kırpılmaz, tasarımın parlaklığına çıkar. Işıksız yüzey pozdan bağımsız olacağı için her tuvalin son çocuğu olan siyah bir Image
    /// (<see cref="shades"/>) alfa = 1 − oda ışığı × kazanç(poz) ile sürülür; haritada ayrıca düşük frekanslı düşüş (pişmiş gradyan
    /// sprite'ı, <see cref="falloff"/>, alfa = düşüş(poz)). Kazanç ve düşüş <c>map.paper.poseShade.&lt;poz&gt;</c> tokenlarından
    /// (yoksa <c>default</c>); poz değişince rig'in geçiş süresi boyunca iki poz arasında yumuşak karışım (<see cref="PoseLighting"/>'in
    /// kalıbı). Oda ışığı (<see cref="TelexStrip.RoomLight"/>: açılış kırpışması, menüye dönüş karartması) örtüyü kendiliğinden koyulaştırır.
    /// <see cref="PostWorldRoomLight"/> burada kullanılmaz: haritanın renkleri çalışma anında yazılır (SadeMapView, LiberationMapLayer).
    /// Yalnız görünüş; tıklama ve simülasyon değişmez (örtüler raycast almaz). Edit modunda çalışmaz (sahnede alfa 0).
    /// <para>Ek 4 · E3 9c (K18, cevap Q3): olay tutanağı ve sunucu ödülü (<see cref="ShelterEventPaperFace"/>) aynı bileşenin ikinci
    /// örneğini taşır (düşüşsüz; tek örtü içerik kökünün son çocuğu): elde kâğıt PostWorld'de, örtü yalnız orada açık (yüz açar).</para>
    /// <para>Ek 4 · E3 9 düzeltmesi: kâğıt ele gelirken ve çekmeceye dönerken de PostWorld'dedir; görünüm (<see cref="ShelterEventPaperView"/>)
    /// pozun kazancının üstüne çekmecedeki ışıklı kâğıdın parlaklığını (<see cref="Hold"/>) hareketin ilerleyişiyle karıştırır: kâğıt
    /// yolda kararmadan geçer. Uçlarda (ışıklı Quad ↔ ışıksız PostWorld kâğıdı) tek karelik ton değişimi kalır (ΔE00 ≈ 10–13;
    /// E4'e devir, ölçüt uç karede ΔE00 ≤ 5).</para>
    /// <para>Ek 4 · E4 7b: örtücülük çarpanı (<see cref="SetOpacity"/>, varsayılan 1): görünüm inişte PostWorld kâğıdını alttaki ışıklı
    /// Quad'la çapraz geçirirken örtünün alfasını da aynı değerle çarpar. Haritanın örneği çağırmaz (davranışı aynı).</para>
    /// <para>Ek 4 · E4C C2b (Ek4-S122, geliştiricinin 7 Aralık cevabı 2 (b)): haritanın lamba dairesi katmanı
    /// (<c>Liberation marks/Lamp</c>, UI_Siginak'ın masa lambası dairesi; RawImage, <c>tx_lamp_desk_linear</c>) <see cref="lamp"/>'ta. Alfası
    /// <c>map.paper.lampAlpha</c> tokenından (<see cref="LampAlpha"/>; yoksa 1 = bugünkü görünüş) <c>OnEnable</c>'da yazılır; sahnedeki kayıtlı
    /// alfa da aynı değerdedir (düzenleme kareleri ile Play aynı). Olay tutanağının örneğinde bağ yoktur (davranışı aynı).</para>
    /// </summary>
    public sealed class MapPaperShade : MonoBehaviour
    {
        [Tooltip("Poz değişimini ve geçiş süresini veren kamera rig'i.")]
        [SerializeField] SiginakCameraRig rig;
        [Tooltip("Siyah örtüler: harita tuvalinin, ön fişin ve yaralı etiketinin son çocuğu (raycast kapalı).")]
        [SerializeField] Image[] shades = Array.Empty<Image>();
        [Tooltip("Haritanın düşük frekanslı düşüşü (pişmiş gradyan sprite'ı; harita tuvalinde örtünün hemen altında).")]
        [SerializeField] Image falloff;
        [Tooltip("Haritanın lamba dairesi katmanı (Liberation marks/Lamp): alfası map.paper.lampAlpha (Ek 4 · E4C C2b; yoksa 1). Boşsa dokunulmaz.")]
        [SerializeField] RawImage lamp;

        float gainFrom = 1, gainTo = 1, fallFrom, fallTo, blendStart, blendSeconds;
        float gain = 1, fall;
        float holdGain = 1, holdWeight;
        float laidAlpha = -1, laidFall = -1;
        float opacity = 1;
        bool hooked;

        /// <summary>Şu anki kazanç ve düşük frekanslı düşüşün alfası (testler ve ölçüm).</summary>
        public float Gain => gain;
        public float Falloff => fall;
        /// <summary>Örtüye uygulanan kazanç: pozun kazancı ile <see cref="Hold"/>'un değerinin karışımı.</summary>
        public float EffectiveGain => Mathf.Lerp(gain, holdGain, holdWeight);
        /// <summary><see cref="Hold"/>'un ağırlığı (0 = yalnız pozun kazancı).</summary>
        public float HoldWeight => holdWeight;
        /// <summary>Ek 4 · E4 7b: örtülerin alfasına çarpan (1 = bugünkü örtü).</summary>
        public float Opacity => opacity;
        public Image[] Shades => shades;
        public Image FalloffImage => falloff;
        /// <summary>Ek 4 · E4C C2b: haritanın lamba dairesi katmanı (bağsızsa null).</summary>
        public RawImage Lamp => lamp;

        /// <summary>Ek 4 · E4C C2b: lamba dairesi katmanının alfası, <c>map.paper.lampAlpha</c> (tema ya da token yoksa 1 = bugünkü görünüş).</summary>
        public static float LampAlpha
        {
            get
            {
                var t = SiginakTheme.Active;
                return t != null ? Mathf.Clamp01(t.NumberOf("map.paper.lampAlpha", 1f)) : 1f;
            }
        }

        /// <summary>Kurulum (tek seferlik editör kodu ve testler).</summary>
        public void Configure(SiginakCameraRig cameraRig, Image[] shadeImages, Image falloffImage)
        {
            rig = cameraRig;
            shades = shadeImages ?? Array.Empty<Image>();
            falloff = falloffImage;
        }

        /// <summary>Pozun kazancı ve düşüşü (tokendan; <c>map.paper.poseShade.&lt;poz&gt;.gain/falloff</c>, yoksa <c>default</c>).</summary>
        public static Vector2 Of(SiginakPose pose)
        {
            var t = SiginakTheme.Active;
            if (t == null) return new Vector2(1, 0);
            string key = "map.paper.poseShade." + pose;
            float g0 = t.NumberOf("map.paper.poseShade.default.gain", 1), f0 = t.NumberOf("map.paper.poseShade.default.falloff", 0);
            return new Vector2(t.NumberOf(key + ".gain", g0), t.NumberOf(key + ".falloff", f0));
        }

        /// <summary>
        /// Pozun kazancının üstüne karışan sabit kazanç (<paramref name="weight"/> 0 = yalnız pozun kazancı, 1 = yalnız
        /// <paramref name="value"/>). Olay tutanağının görünümü hareket boyunca yazar (çekmecedeki ışıklı kâğıdın parlaklığı,
        /// <c>shelterEvent.paper.drawerGain</c>); harita yazmaz.
        /// </summary>
        public void Hold(float value, float weight)
        {
            holdGain = value;
            holdWeight = Mathf.Clamp01(weight);
        }

        /// <summary>
        /// Ek 4 · E4 7b: örtülerin alfasına çarpan (0…1; varsayılan 1). Olay tutanağının görünümü çapraz geçişte kâğıdın örtücülüğüyle
        /// birlikte yazar; harita yazmaz.
        /// </summary>
        public void SetOpacity(float value) => opacity = Mathf.Clamp01(value);

        void OnEnable()
        {
            if (rig != null && !hooked) { rig.PoseChanged += OnPose; hooked = true; }
            var v = Of(rig != null ? rig.Current : SiginakPose.Desk);
            gain = gainFrom = gainTo = v.x;
            fall = fallFrom = fallTo = v.y;
            blendSeconds = 0;
            laidAlpha = laidFall = -1;
            if (lamp != null) { var c = lamp.color; c.a = LampAlpha; lamp.color = c; }
        }

        void OnDisable()
        {
            if (rig != null && hooked) rig.PoseChanged -= OnPose;
            hooked = false;
        }

        void OnPose(SiginakPose pose)
        {
            var v = Of(pose);
            gainFrom = gain; fallFrom = fall;
            gainTo = v.x; fallTo = v.y;
            blendStart = Time.unscaledTime;
            blendSeconds = rig != null ? rig.TransitionRemaining : 0;
        }

        void LateUpdate()
        {
            float p = blendSeconds <= 0 ? 1 : Mathf.Clamp01((Time.unscaledTime - blendStart) / blendSeconds);
            float k = p * p * (3 - 2 * p);
            gain = Mathf.Lerp(gainFrom, gainTo, k);
            fall = Mathf.Lerp(fallFrom, fallTo, k);
            Apply(Mathf.Clamp01(TelexStrip.RoomLight));
        }

        /// <summary>Örtülerin alfası (1 − <paramref name="room"/> × kazanç (<see cref="EffectiveGain"/>)) × <see cref="Opacity"/>, düşüşün alfası düşüş(poz); örtüler kendi tuvallerinin son çocuğu kalır.</summary>
        public void Apply(float room)
        {
            float a = Mathf.Clamp01(1 - room * EffectiveGain) * opacity;
            if (!Mathf.Approximately(a, laidAlpha))
            {
                laidAlpha = a;
                foreach (var s in shades) if (s != null) s.color = new Color(0, 0, 0, a);
            }
            if (falloff != null && !Mathf.Approximately(fall, laidFall))
            {
                laidFall = fall;
                falloff.color = new Color(0, 0, 0, Mathf.Clamp01(fall));
            }
            foreach (var s in shades)
                if (s != null && s.transform.parent != null && s.transform.GetSiblingIndex() != s.transform.parent.childCount - 1)
                    s.transform.SetAsLastSibling();
            // Düşüş haritanın örtüsünün hemen altında (harita kodu bir çocuğu öne alırsa yerine döner)
            if (falloff != null && shades.Length > 0 && shades[0] != null && falloff.transform.parent == shades[0].transform.parent)
            {
                int want = falloff.transform.parent.childCount - 2;
                if (falloff.transform.GetSiblingIndex() != want) falloff.transform.SetSiblingIndex(want);
            }
        }
    }
}
