using System;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Rev6 · Ek 4 son işlem geçişinin değerleri (PROMPT_rev6_ek4 §2.6). Geçiş, URP renderer'ındaki Full Screen Pass'tir
    /// (shader <c>Rev6/Son</c>, After Rendering Post Processing): mercek, renk saçılması, siyah kalkması, kenar yumuşaması,
    /// vinyet ve gren. Değerler malzemeye değil, global shader özelliklerine yazılır: malzeme varlığı oyunda kirlenmez ve
    /// sürücü yokken her şey sıfırdır (geçiş görüntüyü değiştirmez). Poz başına değerler tokenlarda
    /// (<c>post.rev6Son.poses.&lt;poz&gt;</c>); karışımı <see cref="Rev6SonDriver"/> yapar.
    /// </summary>
    public static class Rev6Son
    {
        public const string TokenRoot = "post.rev6Son";

        public static readonly int KId = Shader.PropertyToID("_Rev6Son_K");
        public static readonly int CaId = Shader.PropertyToID("_Rev6Son_CA");
        public static readonly int LiftId = Shader.PropertyToID("_Rev6Son_Lift");
        public static readonly int EdgeBlurId = Shader.PropertyToID("_Rev6Son_EdgeBlur");
        public static readonly int VigId = Shader.PropertyToID("_Rev6Son_Vig");
        public static readonly int GrainId = Shader.PropertyToID("_Rev6Son_Grain");
        public static readonly int SeedId = Shader.PropertyToID("_Rev6Son_Seed");

        /// <summary>Bir pozun değerleri. Hepsi sıfırsa geçiş görüntüyü değiştirmez.</summary>
        [Serializable]
        public struct Values : IEquatable<Values>
        {
            /// <summary>Mercek fıçı bozulması (0 = kapalı).</summary>
            public float k;
            /// <summary>Kenarlarda renk saçılması.</summary>
            public float ca;
            /// <summary>Siyahlarda kalkma, sRGB 0–255 ölçeğinde.</summary>
            public float lift;
            /// <summary>Kenar yumuşaması: 0 ya da 1 (yalnız <see cref="k"/> &gt; 0 iken çalışır).</summary>
            public float edgeBlur;
            /// <summary>Vinyet alfası.</summary>
            public float vig;
            /// <summary>Gren alfası (overlay, durağan desen).</summary>
            public float grain;
            /// <summary>Gren deseninin tohumu; karışmaz, hedefinki geçerlidir.</summary>
            public float seed;

            public bool IsIdentity => k == 0 && ca == 0 && lift == 0 && vig == 0 && grain == 0;

            /// <summary>Doğrusal karışım. Kenar yumuşaması anahtarı uçlarda kendi ucununki, arada ikisinden biri açıksa açık; tohum t &gt; 0 iken hedefinki.</summary>
            public static Values Lerp(Values a, Values b, float t)
            {
                t = Mathf.Clamp01(t);
                return new Values
                {
                    k = Mathf.Lerp(a.k, b.k, t),
                    ca = Mathf.Lerp(a.ca, b.ca, t),
                    lift = Mathf.Lerp(a.lift, b.lift, t),
                    edgeBlur = t <= 0 ? a.edgeBlur : t >= 1 ? b.edgeBlur : Mathf.Max(a.edgeBlur, b.edgeBlur),
                    vig = Mathf.Lerp(a.vig, b.vig, t),
                    grain = Mathf.Lerp(a.grain, b.grain, t),
                    seed = t <= 0 ? a.seed : b.seed,
                };
            }

            public bool Equals(Values o) =>
                k == o.k && ca == o.ca && lift == o.lift && edgeBlur == o.edgeBlur && vig == o.vig && grain == o.grain && seed == o.seed;
            public override bool Equals(object obj) => obj is Values v && Equals(v);
            public override int GetHashCode() => (k, ca, lift, edgeBlur, vig, grain, seed).GetHashCode();
            public override string ToString() => $"k {k} · ca {ca} · lift {lift} · kenar {edgeBlur} · vinyet {vig} · gren {grain}";
        }

        /// <summary>Son uygulanan değerler.</summary>
        public static Values Current { get; private set; }

        /// <summary>Değerleri global shader özelliklerine yazar.</summary>
        public static void Apply(Values v)
        {
            Shader.SetGlobalFloat(KId, v.k);
            Shader.SetGlobalFloat(CaId, v.ca);
            Shader.SetGlobalFloat(LiftId, v.lift);
            Shader.SetGlobalFloat(EdgeBlurId, v.edgeBlur);
            Shader.SetGlobalFloat(VigId, v.vig);
            Shader.SetGlobalFloat(GrainId, v.grain);
            Shader.SetGlobalFloat(SeedId, v.seed);
            Current = v;
        }

        /// <summary>Hepsini sıfırlar: geçiş görüntüyü değiştirmez.</summary>
        public static void Reset() => Apply(default);

        /// <summary>Pozun değerleri (<c>post.rev6Son.poses.&lt;poz&gt;</c>); poz tokenlarda yoksa false ve sıfır değerler.</summary>
        public static bool TryFromTheme(SiginakTheme theme, string pose, out Values values)
        {
            values = default;
            if (theme == null || string.IsNullOrEmpty(pose)) return false;
            string p = TokenRoot + ".poses." + pose + ".";
            if (!theme.TryNumber(p + "vig", out _) && !theme.TryNumber(p + "k", out _)) return false;
            values = new Values
            {
                k = theme.Number(p + "k"),
                ca = theme.Number(p + "ca"),
                lift = theme.Number(p + "lift"),
                edgeBlur = theme.Number(p + "edgeBlur"),
                vig = theme.Number(p + "vig"),
                grain = theme.Number(p + "grain"),
                seed = theme.Number(TokenRoot + ".seed"),
            };
            return true;
        }

        /// <summary>Poz geçişindeki karışım süresi (s).</summary>
        public static float BlendSeconds(SiginakTheme theme) => theme != null ? Mathf.Max(0f, theme.Number(TokenRoot + ".blendSec")) : 0f;

        /// <summary>Editörde Play'den çıkınca ya da etki alanı yeniden yüklenince global değerler sıfırdan başlasın.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnLoad() => Reset();
    }
}
