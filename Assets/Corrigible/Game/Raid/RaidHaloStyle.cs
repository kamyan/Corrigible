using System;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Parçanın altına yere serilen toplamalı hale (SonSalter_BaskinYenileme §1; raid_tokens <c>zeminHalesi</c>). Değerler
    /// <see cref="RaidPieceLibrary.halo"/>'da durur, tokenla eşitliği testle bağlıdır.
    /// </summary>
    [Serializable]
    public sealed class RaidHaloStyle
    {
        [Serializable]
        public struct Entry
        {
            public Color color;
            [Tooltip("Boy (birim).")] public float size;
            [Tooltip("Güç: toplamalı karışımın alfası.")] [Range(0, 1)] public float power;
        }

        [Tooltip("e5b_hale.mat (URP Unlit, saydam, Additive; doku hale.png). Boşsa hale yok.")]
        public Material material;
        [Tooltip("Zeminden yükseklik (birim).")]
        public float y = 0.003f;
        [Tooltip("Ekip: oynamamış ve ayakta olan.")]
        public Entry team;
        public Entry machine;
        [Tooltip("Makine evresinde sırası gelen.")]
        public Entry machineActive;
        [Tooltip("Kopya dolabı (spawner).")]
        public Entry spawner;
        [Tooltip("Telsiz istasyonu.")]
        public Entry station;
    }
}
