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
            [Header("Kit kapısı, kaçışta (Ek5-G2b; RaidDoorState)")]
            [Tooltip("Lambaların rengi ve ışıma rengi.")]
            [ColorUsage(false)] public Color doorExitLamp;
            [Tooltip("Lambanın ışıma çarpanı (tasarımın emissiveIntensity'si).")]
            [Min(0)] public float doorLampGlow;

            /// <summary>Token değerleri yazılmış mı; yazılmamışsa parça malzemesinin kendi rengiyle kalır.</summary>
            public bool Ready => machineNormal > 0;
        }

        [Tooltip("Makinenin ya da piyonun (köpeğin) taban halkası.")]
        [SerializeField] Part ring;
        [Tooltip("Piyon harfinin ön yüzü (makinede ve köpekte boş).")]
        [SerializeField] Part front;
        [Tooltip("Piyonun tabanındaki bant (makinede ve köpekte boş).")]
        [SerializeField] Part band;
        [Tooltip("Açık: makine (halka kırmızı, sırası gelince parlar). Kapalı: ekip (oynayınca grileşir).")]
        [SerializeField] bool machine;

        static readonly int Metallic = Shader.PropertyToID("_Metallic");
        static readonly int Smoothness = Shader.PropertyToID("_Smoothness");

        public Part Ring => ring;
        public Part Front => front;
        public Part Band => band;
        public bool Machine => machine;

        public bool Owns(Renderer r, int index) => ring.Is(r, index) || front.Is(r, index) || band.Is(r, index);

        /// <summary>
        /// Alt ağın durum rengi: <paramref name="color"/> ve <paramref name="emission"/> (doğrusal) malzemenin değerleriyle gelir, durumun
        /// değerleriyle döner; metal ve pürüzsüzlük bloğa yazılır (duruma göre ya da malzemeninki). Parça bu bileşenin değilse dokunmaz.
        /// </summary>
        public void Paint(Style style, Renderer r, int index, Material material, Turn turn, bool played, ref Color color, ref Vector4 emission, MaterialPropertyBlock block)
        {
            if (style == null || !style.Ready || !Owns(r, index)) return;
            float metallic = Value(material, Metallic), smoothness = Value(material, Smoothness);
            if (machine)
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
