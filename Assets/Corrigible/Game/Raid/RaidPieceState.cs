using System;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Parçanın durum malzemeleri (Ek 5 · Ek5-C3; PROMPT_rev6_ek5.md §4): makinenin taban halkası normalde az parlar, sırası gelince çok
    /// parlar, oynayınca söner; oynamış piyonun ön yüzü, bandı ve halkası grileşir. Model değişmez. Malzemeler ortaktır (halka ve bant
    /// köpekle, makine halkası bütün makinelerle), bu yüzden durum malzemeye değil <see cref="MaterialPropertyBlock"/>'a yazılır.
    /// Bileşen yalnız hangi alt ağın halka, ön yüz ve bant olduğunu bilir; rengi <see cref="Style"/> (<see cref="RaidPieceLibrary.pieceState"/>,
    /// kaynağı raid_tokens › pieceState), yazmayı <see cref="RaidPiece"/> yapar (vuruş parlamasıyla aynı blok).
    /// <para>Telsiz istasyonu (22 Aralık 2026; SonSalter_TelsizIstasyonu PROMPT §2): direğin lambaları da durum alt ağıdır. Kaçının yandığını
    /// <see cref="RaidStationLook"/> candan yazar (<see cref="LitLamps"/>); yanan lamba tasarımın yeşili ve ışıması, sönük lamba koyu ve ışımasız.</para>
    /// </summary>
    public sealed class RaidPieceState : MonoBehaviour
    {
        /// <summary>Makinenin makine evresindeki hâli (Ek5-V16): bekliyor, şu an oynuyor, bu evrede oynadı.</summary>
        public enum Turn { Waiting, Active, Done }

        /// <summary>Bir renderer'ın bir alt ağı (malzeme yuvası).</summary>
        [Serializable]
        public struct Part
        {
            public Renderer renderer;
            [Min(0)] public int index;
            public bool Is(Renderer r, int i) => renderer != null && renderer == r && index == i;
        }

        /// <summary>Durumların renkleri ve ışıma çarpanları. Renkler sRGB; ışıma doğrusal renk × çarpan olarak yazılır (Ek4-V220).</summary>
        [Serializable]
        public sealed class Style
        {
            [Header("Makinenin taban halkası")]
            public Color machineRing;
            [ColorUsage(false)] public Color machineGlow;
            [Tooltip("Işıma çarpanı: normal ve sırası gelince.")]
            [Min(0)] public float machineNormal, machineActive;
            [Tooltip("Oynamış makinenin halkası (ışımaz).")]
            public Color machineDone;
            [Range(0, 1)] public float machineDoneSmoothness;
            [Header("Oynamış piyon")]
            public Color pawnDoneFront;
            [Tooltip("Bant ve halka (ışımaz).")]
            public Color pawnDoneBand;
            [Range(0, 1)] public float pawnDoneBandMetallic, pawnDoneBandSmoothness;
            [Header("Taraf değiştiren (sızmacı)")]
            [Tooltip("Ceketi; halkası ve bandı makine halkasının renklerini alır.")]
            public Color pawnTurnedFront;
            [Header("Kit kapısı, kaçışta (Ek5-G2b; RaidDoorState)")]
            [Tooltip("Lambaların rengi ve ışıma rengi.")]
            [ColorUsage(false)] public Color doorExitLamp;
            [Tooltip("Lambanın ışıma çarpanı (tasarımın emissiveIntensity'si).")]
            [Min(0)] public float doorLampGlow;
            [Header("Telsiz istasyonunun lambaları (raid_tokens pieceState.station; RaidStationLook)")]
            [Tooltip("Yanan lambanın rengi.")]
            [ColorUsage(false)] public Color stationLampOn;
            [Tooltip("Yanan lambanın ışıma rengi.")]
            [ColorUsage(false)] public Color stationLampGlow;
            [Tooltip("Yanan lambanın ışıma çarpanı.")]
            [Min(0)] public float stationLampGlowK;
            [Tooltip("Sönük lambanın rengi (ışımaz).")]
            [ColorUsage(false)] public Color stationLampOff;

            /// <summary>Token değerleri yazılmış mı; yazılmamışsa parça malzemesinin kendi rengiyle kalır.</summary>
            public bool Ready => machineNormal > 0;
        }

        [Tooltip("Makinenin ya da piyonun (köpeğin) taban halkası.")]
        [SerializeField] Part ring;
        [Tooltip("Oynayınca grileşen yüz: figürün ve köpeğin ceketi, harf taşının ön yüzü (makinede boş).")]
        [SerializeField] Part front;
        [Tooltip("Piyonun tabanındaki bant (makinede ve köpekte boş).")]
        [SerializeField] Part band;
        [Tooltip("Açık: makine (halka kırmızı, sırası gelince parlar). Kapalı: ekip (oynayınca grileşir).")]
        [SerializeField] bool machine;
        [Tooltip("Telsiz istasyonu: direğin lambalarının ışıyan alt ağları, alttan üste (lamba_1_cam, lamba_2_cam, lamba_3_cam). Öteki parçalarda boş.")]
        [SerializeField] Part[] lamps = Array.Empty<Part>();

        /// <summary>Yanan lambalar: <see cref="Lamps"/>'ın sırasıyla bit maskesi (bit i = lamps[i]). Varsayılan hepsi yanık; görünüşü
        /// <see cref="RaidPiece.SetLamps"/> yazar.</summary>
        [NonSerialized] public int LitLamps = ~0;

        /// <summary>Kişi YZ'nin tarafına geçti: ceket <see cref="Style.pawnTurnedFront"/>, halka ve bant makine halkası gibi (sırası gelince
        /// parlar). Durumdan okunur, <see cref="RaidPiece.SetTurned"/> yazar.</summary>
        [NonSerialized] public bool Turned;

        static readonly int Metallic = Shader.PropertyToID("_Metallic");
        static readonly int Smoothness = Shader.PropertyToID("_Smoothness");

        public Part Ring => ring;
        public Part Front => front;
        public Part Band => band;
        public bool Machine => machine;
        public Part[] Lamps => lamps;

        public bool Owns(Renderer r, int index) => ring.Is(r, index) || front.Is(r, index) || band.Is(r, index) || Lamp(r, index) >= 0;

        /// <summary>Alt ağ bir lambaysa sırası, değilse −1.</summary>
        public int Lamp(Renderer r, int index)
        {
            for (int i = 0; i < lamps.Length; i++) if (lamps[i].Is(r, index)) return i;
            return -1;
        }

        /// <summary>
        /// Alt ağın durum rengi: <paramref name="color"/> ve <paramref name="emission"/> (doğrusal) malzemenin değerleriyle gelir, durumun
        /// değerleriyle döner; metal ve pürüzsüzlük bloğa yazılır (duruma göre ya da malzemeninki). Parça bu bileşenin değilse dokunmaz.
        /// </summary>
        public void Paint(Style style, Renderer r, int index, Material material, Turn turn, bool played, ref Color color, ref Vector4 emission, MaterialPropertyBlock block)
        {
            if (style == null || !style.Ready || !Owns(r, index)) return;
            float metallic = Value(material, Metallic), smoothness = Value(material, Smoothness);
            int lamp = Lamp(r, index);
            if (lamp >= 0)
            {
                bool lit = (LitLamps & (1 << lamp)) != 0;
                color = lit ? style.stationLampOn : style.stationLampOff;
                emission = lit ? Glow(style.stationLampGlow, style.stationLampGlowK) : Vector4.zero;
            }
            else if (Turned && front.Is(r, index)) color = style.pawnTurnedFront;
            else if (machine || Turned)
            {
                if (played || turn == Turn.Done) { color = style.machineDone; emission = Vector4.zero; smoothness = style.machineDoneSmoothness; }
                else { color = style.machineRing; emission = Glow(style.machineGlow, turn == Turn.Active ? style.machineActive : style.machineNormal); }
            }
            else if (played)
            {
                if (front.Is(r, index)) color = style.pawnDoneFront;
                else { color = style.pawnDoneBand; emission = Vector4.zero; metallic = style.pawnDoneBandMetallic; smoothness = style.pawnDoneBandSmoothness; }
            }
            block.SetFloat(Metallic, metallic);
            block.SetFloat(Smoothness, smoothness);
        }

        /// <summary>Tasarımın emissive × emissiveIntensity'si: doğrusal renk × çarpan.</summary>
        public static Vector4 Glow(Color color, float intensity)
        {
            var c = color.linear * intensity;
            return new Vector4(c.r, c.g, c.b, 1);
        }

        static float Value(Material m, int id) => m != null && m.HasProperty(id) ? m.GetFloat(id) : 0;
    }
}
