using System;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Ek 5 · Ek5-D2b: tahta etiketlerinin bağlantı noktaları (PROMPT_rev6_ek5.md §3.6; tasarımın <c>sr7.js</c> / <c>sa8.js</c> TOP'u): kare
    /// merkezi, birimin türüne göre tepe yüksekliği, oradan etiketin ortasına ekran kayması. Ofsetler Unity ekranında (y yukarı; tasarımın
    /// −26'sı +26). Yükseklikler tasarımın sayılarıdır, modelin ölçülen boyu değil: etiketin altı birimlerin tepesinin üstünde kalır
    /// (<c>RaidLabelVisibilityTests.LabelAnchors_ClearTheRealModels</c>). Telsiz istasyonu bilerek istisnadır: etiketi tepe lambasının üstüne
    /// (<see cref="civilHeight"/> 1,20; SonSalter_TelsizIstasyonu PROMPT §3) bağlanır, anten çubuğunun ucu (1,41'e dek) etiketin arkasında
    /// kalır. Değerler raid_tokens <c>labels.ek5.anchors</c>'tan (sahne betiği yazar, test karşılaştırır).
    /// </summary>
    [Serializable]
    public sealed class RaidLabelPlacement
    {
        [Tooltip("Uzmanın, köpeğin, aygıtın ve tutsağın etiketi: tepe + bu (px).")] public Vector2 pawn = new Vector2(0, 26);
        [Tooltip("Makinenin etiketi; sıra kutusu açıkken ikisi birlikte bu noktada ortalanır (px).")] public Vector2 machine = new Vector2(0, 7);
        [Tooltip("Bina, nesne ve donanım etiketi: modelin tepesi + bu (px).")] public Vector2 building = new Vector2(0, 22);
        [Header("Tepe yükseklikleri (birim)")]
        [Tooltip("İnsan figürü: en uzun başın (Hugo, şapkalı) da üstü (SonSalter_InsanFigurleri PROMPT §3).")] public float pawnHeight = 1.2f;
        public float dogHeight = 0.72f;
        [Tooltip("Bakım robotu.")] public float robotHeight = 1.34f;
        [Tooltip("Güvenlik, kırağı ve itki dronu.")] public float droneHeight = 1.18f;
        [Tooltip("Zırhlı dron ve kalkan dronu.")] public float armoredDroneHeight = 1.2f;
        public float mortarHeight = 1.09f;
        [Tooltip("Çoğaltıcı.")] public float copierHeight = 1.26f;
        [Tooltip("Montaj robotu.")] public float assemblerHeight = 1.17f;
        [Tooltip("Öteki imza makineleri.")] public float machineHeight = 1.05f;
        [Tooltip("Telsiz istasyonu (kimliği civ, eski sivil sunucu): tepe lambasının üstü (SonSalter_TelsizIstasyonu PROMPT §3).")] public float civilHeight = 1.2f;
        [Tooltip("Hasar kutusunun çapası (karenin bu yüksekliği).")] public float damageHeight = 1.1f;

        /// <summary>Makinenin tepesi, türünden (<see cref="Corrigible.Core.Baskin.UnitTypes"/> kimliği).</summary>
        public float MachineTop(string type) => type switch
        {
            "bakim" => robotHeight,
            "dron" or "kirag" or "itki" => droneHeight,
            "zdron" or "kalkan" => armoredDroneHeight,
            "havan" => mortarHeight,
            "cogalt" => copierHeight,
            "montaj" => assemblerHeight,
            _ => machineHeight,
        };
    }
}
