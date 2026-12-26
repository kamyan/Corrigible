using System;
using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// İnceleme kartının kişi resimleri (SonSalter_InsanFigurleri PROMPT §8): ad (<c>figur_hazel</c>, adsız uzmanda <c>figur_tek</c>, köpekte
    /// <c>figur_kopek</c>; <see cref="RaidInspectorModel.Thumb"/>) → resim. <b>Corrigible › Rev6 › Figür takımını kur</b> doldurur.
    /// Listede olmayan ad resimsiz kalır.
    /// </summary>
    [CreateAssetMenu(menuName = "Corrigible/Raid Thumb Library", fileName = "RaidThumbLibrary")]
    public sealed class RaidThumbLibrary : ScriptableObject
    {
        [Tooltip("160 × 224 resimler; anahtarı sprite'ın adı.")]
        public Sprite[] sprites = Array.Empty<Sprite>();

        Dictionary<string, Sprite> index;

        void OnEnable() => index = null;
        void OnValidate() => index = null;

        /// <summary>Adın resmi; yoksa null.</summary>
        public Sprite Find(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (index == null)
            {
                index = new Dictionary<string, Sprite>(StringComparer.Ordinal);
                foreach (var s in sprites) if (s != null) index[s.name] = s;
            }
            return index.TryGetValue(key, out var found) ? found : null;
        }
    }
}
