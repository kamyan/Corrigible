using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>İşaret nesnesinin kımıldayışı (tuş, iğne, kâğıt, düğme ortak): sönümlü salınım, süre ve hız <c>deskCue.shakeS</c>, <c>deskCue.shakeHz</c>.</summary>
    public static class CueShake
    {
        /// <summary>Kımıldamadan <paramref name="age"/> saniye sonraki sapma (−1 … 1); süre bitince 0 ve <paramref name="done"/>.</summary>
        public static float Wave(float age, out bool done)
        {
            var t = SiginakTheme.Active;
            float seconds = Mathf.Max(0.01f, t != null ? t.NumberOf("deskCue.shakeS", 0.6f) : 0.6f), hz = t != null ? t.NumberOf("deskCue.shakeHz", 9) : 9;
            done = age >= seconds;
            return done || age < 0 ? 0 : Mathf.Sin(age * hz * 2 * Mathf.PI) * (1 - age / seconds);
        }
    }
}
