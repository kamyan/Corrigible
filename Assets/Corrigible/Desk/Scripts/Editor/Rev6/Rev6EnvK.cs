using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// envK kuralı (PROMPT_rev6_ek4 §2.5): tasarımda her malzeme ortam haritasını kendi envMapIntensity değeriyle (envK) alır;
    /// bu hem dolaylı dağınık ışığı hem yansımayı ölçekler. URP Lit'te Occlusion ikisini birden çarpar: envK &lt; 1 olan malzemeye
    /// siyah Occlusion Map (<see cref="Rev6Ek4Assets.BlackOcclusionPath"/>) ve Occlusion Strength = 1 − envK. envK ≥ 1 (cam
    /// kapaklar 1,5–1,6) için Occlusion yok; Occlusion 1'in üstüne çıkamaz, fark cam parlamasında kalır (VARSAYIM V4).
    /// </summary>
    public static class Rev6EnvK
    {
        static readonly int OcclusionMapId = Shader.PropertyToID("_OcclusionMap");
        static readonly int OcclusionStrengthId = Shader.PropertyToID("_OcclusionStrength");
        const string OcclusionKeyword = "_OCCLUSIONMAP";

        /// <summary>envK'dan Occlusion Strength: envK &lt; 1 için 1 − envK, envK ≥ 1 için 0 (harita yok).</summary>
        public static float Strength(float envK) => envK >= 1f ? 0f : Mathf.Clamp01(1f - envK);

        /// <summary>
        /// Malzemeye envK'yı uygular (URP/Lit ya da Occlusion'lı başka shader). Değiştiyse true; malzemeyi kirli işaretler.
        /// Siyah doku verilmezse projedekini yükler.
        /// </summary>
        public static bool Apply(Material m, float envK, Texture2D black = null)
        {
            if (m == null || !m.HasProperty(OcclusionMapId) || !m.HasProperty(OcclusionStrengthId)) return false;
            black ??= AssetDatabase.LoadAssetAtPath<Texture2D>(Rev6Ek4Assets.BlackOcclusionPath);
            Texture map = envK >= 1f ? null : black;
            float strength = envK >= 1f ? 1f : Strength(envK);
            bool changed = m.GetTexture(OcclusionMapId) != map || !Mathf.Approximately(m.GetFloat(OcclusionStrengthId), strength) ||
                           m.IsKeywordEnabled(OcclusionKeyword) != (map != null);
            if (!changed) return false;
            m.SetTexture(OcclusionMapId, map);
            m.SetFloat(OcclusionStrengthId, strength);
            if (map != null) m.EnableKeyword(OcclusionKeyword);
            else m.DisableKeyword(OcclusionKeyword);
            EditorUtility.SetDirty(m);
            return true;
        }

        /// <summary>Malzemede uygulanmış envK (Occlusion haritası siyahsa 1 − Strength, yoksa 1).</summary>
        public static float Read(Material m, Texture2D black = null)
        {
            if (m == null || !m.HasProperty(OcclusionMapId)) return 1f;
            black ??= AssetDatabase.LoadAssetAtPath<Texture2D>(Rev6Ek4Assets.BlackOcclusionPath);
            var map = m.GetTexture(OcclusionMapId);
            return map != null && map == black ? 1f - m.GetFloat(OcclusionStrengthId) : 1f;
        }
    }
}
