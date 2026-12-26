using System;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskın hamlelerinin kısa canlandırmaları (25 Aralık 2026): hamle kimliğine göre kare atlası. Kareler oyunun kendi tahtasından çekilir
    /// (editörde <c>RaidMoveClipBaker</c>, <b>Corrigible > Baskın > Hamle canlandırmalarını çek</b>); yazı taşımaz, iki dilde aynıdır.
    /// <see cref="RaidMovePopupView"/> oynatır.
    /// </summary>
    [CreateAssetMenu(menuName = "Corrigible/Raid Move Clip Library", fileName = "RaidMoveClips")]
    public sealed class RaidMoveClipLibrary : ScriptableObject
    {
        [Serializable] public sealed class Clip
        {
            [Tooltip("Hamlenin Core kimliği (sabotaj, emp, tasi, taret, …; Çık: cik).")]
            public string id;
            [Tooltip("Kareler soldan sağa, yukarıdan aşağı.")]
            public Texture2D atlas;
            public int columns = 1, frames = 1;
        }

        [Tooltip("Atlasın bir karesi (px).")]
        public Vector2Int frame = new Vector2Int(396, 252);
        [Tooltip("Saniyedeki kare sayısı.")]
        public float framesPerSecond = 12;
        public Clip[] clips = Array.Empty<Clip>();

        public Clip Find(string id)
        {
            if (!string.IsNullOrEmpty(id)) foreach (var c in clips) if (c != null && c.id == id && c.atlas != null) return c;
            return null;
        }

        /// <summary>Karenin atlastaki yeri (uv; sol alt köken).</summary>
        public Rect Uv(Clip clip, int index)
        {
            float w = (float)frame.x / clip.atlas.width, h = (float)frame.y / clip.atlas.height;
            int k = Mathf.Clamp(index, 0, Mathf.Max(0, clip.frames - 1));
            return new Rect(k % clip.columns * w, 1 - (k / clip.columns + 1) * h, w, h);
        }
    }
}
