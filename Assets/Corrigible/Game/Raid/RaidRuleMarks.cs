using System;
using TMPro;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Ek5-G4a · şart işareti düzlemleri (PROMPT_rev6_ek5.md §7.3; <c>aboard8.js</c> :152): her işaret w × d kareye oturan, dokusu
    /// <see cref="RaidRuleMarkTexture"/>'ın ürettiği düzlem. Malzeme URP Unlit Transparent, ZWrite kapalı, gölgesiz, kuyruk 3000 +
    /// <c>rules.marks.order</c> (<see cref="RaidDesignMarks"/>'ın kalıbı); doku işaret başına MaterialPropertyBlock'la verilir.
    /// Boyut, yükseklik ve sıra <c>rules.marks.{scale, y, order, heights.*}</c>; değerleri ve malzemeyi tek seferlik sahne betiği yazar
    /// (Ek5-G4b). Malzeme ya da harf fontu boşsa (<see cref="Ready"/> false) tahta bugünkü vektör çizimi kullanır.
    /// </summary>
    [Serializable]
    public sealed class RaidRuleMarks
    {
        [Tooltip("e5_sart_isaret: Unlit Transparent, ZWrite kapalı, kuyruk 3000 + rules.marks.order; doku işaret başına (MaterialPropertyBlock).")]
        public Material material;
        [Tooltip("Harf simgesinin fontu (kabin durağı, meme: A, B …): IBM Plex Mono 700'ün statik SDF atlası (okunabilir).")]
        public TMP_FontAsset letters;

        [Header("Düzlem (rules.marks)")]
        [Tooltip("Düzlemin kareye oranı (scale).")] [Min(0.1f)] public float scale = 0.985f;
        [Tooltip("Pafta üstünden yükseklik (y).")] public float y = 0.0055f;
        [Tooltip("Çizim sırası (order); malzemenin kuyruğu 3000 + order.")] public int order = 2;

        [Header("Ayrı yükseklikler (rules.marks.heights)")]
        [Tooltip("Yürüyen yol (belt).")] public float yBelt = 0.0058f;
        [Tooltip("Su havuzu (flood).")] public float yFlood = 0.012f;
        [Tooltip("Asansör durağının eşiği (stop).")] public float yStop = 0.05f;

        /// <summary>Düzlemler çizilebilir mi (malzeme ve harf fontu bağlı).</summary>
        public bool Ready => material != null && letters != null;
    }
}
