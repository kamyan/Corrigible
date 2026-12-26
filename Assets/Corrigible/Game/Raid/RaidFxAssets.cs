using System;
using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Baskın efektlerinin varlıkları (SonSalter_BaskinYenileme): gölgelendirici, katı parçaların malzemesi, dokular ve yaprakların tablosu.
    /// Dokular sRGB kapalı, mipmap kapalı, Clamp, Bilinear alınır (yalnız <c>ark</c> Repeat).
    /// </summary>
    [CreateAssetMenu(menuName = "Corrigible/Raid Fx Assets")]
    public sealed class RaidFxAssets : ScriptableObject
    {
        [Serializable] public struct Named { public string name; public Texture2D texture; }

        /// <summary>Bir doku yaprağı: kareler soldan sağa, yukarıdan aşağı.</summary>
        [Serializable]
        public sealed class Sheet
        {
            public string name;
            public int columns, rows, frames;
            public float fps, pixelsPerUnit, emission;
            public bool loop;
            /// <summary>Karenin boyu ve dünya noktasına oturan pikseli (karenin sol üstünden, y aşağı).</summary>
            public Vector2 framePixels, pivotPixels;
            /// <summary>Kare başına ışığın gücü (0-1) ve yüksekliği (birim); ışığı olmayan yaprakta boş.</summary>
            public float[] lightPower, lightHeight;
            public float Seconds => frames / fps;
        }

        [Serializable] sealed class Table { public Sheet[] sheets; }

        [Tooltip("Corrigible/RaidFx")] public Shader shader;
        [Tooltip("URP/Lit, GPU Instancing açık: mermi, kovan, enkaz, zincir.")] public Material solid;
        [Tooltip("yapraklar.json")] public TextAsset sheetTable;
        public Named[] textures = Array.Empty<Named>();

        Dictionary<string, Texture2D> byName;
        Dictionary<string, Sheet> sheets;

        public Texture2D Texture(string name)
        {
            if (byName == null) { byName = new Dictionary<string, Texture2D>(); foreach (var t in textures) byName[t.name] = t.texture; }
            return byName.TryGetValue(name, out var found) ? found : null;
        }

        public Sheet Find(string name)
        {
            if (sheets == null)
            {
                sheets = new Dictionary<string, Sheet>();
                if (sheetTable != null) foreach (var s in JsonUtility.FromJson<Table>(sheetTable.text).sheets) sheets[s.name] = s;
            }
            return sheets.TryGetValue(name, out var found) ? found : null;
        }

        void OnValidate() { byName = null; sheets = null; }
    }
}
