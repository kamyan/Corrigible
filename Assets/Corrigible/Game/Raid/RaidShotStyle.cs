using System;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Uzaktan hamlelerin, yakın vuruşun ve kitlerin görünüşü (25 Aralık 2026): atılan şeyin rengi, hızı ve kavisi; kancanın halatı; vurulanın
    /// sarsılması. Süreler saniye (kare başına olanlar uzaklıkla çarpılır); hızlı makine evresinde bölünür. Kural değil, yalnız sunum.
    /// </summary>
    [Serializable]
    public sealed class RaidShotStyle
    {
        [Header("Renkler")]
        [Tooltip("Dinamitin kuşağı ve izi.")]
        public Color charge = new Color(1f, 0.27f, 0.14f, 1f);
        [Tooltip("Atılan dinamitin gövdesi.")]
        public Color shell = new Color(0.16f, 0.15f, 0.14f, 1f);
        [Tooltip("Kancanın halatı.")]
        public Color rope = new Color(0.40f, 0.25f, 0.11f, 1f);
        [Tooltip("Kancanın ucu ve levye.")]
        public Color steel = new Color(0.80f, 0.83f, 0.86f, 1f);

        [Header("Atış (raid_tokens fx)")]
        [Tooltip("Makine evresinde nişan hattının saldırıdan önce göründüğü süre; saldırı başlayınca hat gizlenir.")]
        public float aimTime = 0.20f;
        [Tooltip("Aynı pay: dronların nişan ışını, havanın çömelmesi, patlayan robotun uyarısı.")]
        public float laserTime = 0.45f, crouchTime = 0.30f, warnTime = 0.90f;
        [Tooltip("Havan mermisinin uçuşu.")]
        public float mortarTime = 0.95f;
        [Tooltip("Atılan kapsülün sabit süresi, kare başına eki ve kavisinin yüksekliği.")]
        public float tossBase = 0.30f, tossPerTile = 0.11f, tossHeight = 0.75f;
        [Tooltip("Kamera sarsıntısının çarpanı; 0 kapatır.")]
        [Min(0)] public float shakeScale = 1;

        [Header("Kanca")]
        [Tooltip("Halatın uzaması: sabit süre ve kare başına ek.")]
        public float ropeBase = 0.14f, ropePerTile = 0.10f;
        [Tooltip("Kancayla çekilenin kare başına süresi.")]
        public float reelPerTile = 0.13f;
        [Tooltip("Halatın toplanma süresi ve kalınlığı (dünya birimi).")]
        public float ropeBack = 0.22f, ropeWidth = 0.065f;

        [Header("Yakın vuruş")]
        [Tooltip("Geri çekilme, hedef kareye atılma ve dönüş süreleri.")]
        public float strikeWind = 0.10f, strikeOut = 0.12f, strikeBack = 0.20f;
        [Tooltip("Dolu karede hedefin merkezine bu kadar kala durur (dünya birimi).")]
        public float strikeGap = 0.40f;
        [Tooltip("Vurulanın sarsılması: süre, uzaklık (dünya birimi) ve eğilme (derece).")]
        public float knockTime = 0.32f, knockDistance = 0.17f, knockTilt = 13f;
    }
}
