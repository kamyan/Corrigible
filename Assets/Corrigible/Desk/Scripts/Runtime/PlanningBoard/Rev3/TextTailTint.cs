using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Ek 4 · E3 11.3: iki tonlu tek satır (K4 başlık kâğıdının alt satırı "kartı cebe sürükle · boştakiler destede bekler"; tasarımda ilk parça
    /// koyu, ikincisi açık). Metin tek çeviri satırıdır (<see cref="DeskLocText"/>); ayırıcıdan (<see cref="separator"/>) sonraki karakterlerin
    /// köşe renkleri <see cref="tailColor"/> olur (metne etiket eklenmez). Metin değişince (dil) yeniden boyar. Ayırıcı yoksa tek ton.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class TextTailTint : MonoBehaviour
    {
        [SerializeField] string separator = "·";
        [SerializeField] Color tailColor = new Color32(0x8A, 0x80, 0x70, 0xFF);

        TMP_Text text;
        bool applying;

        public Color TailColor => tailColor;
        public string Separator => separator;

        void OnEnable()
        {
            text = GetComponent<TMP_Text>();
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
            if (text != null) { text.ForceMeshUpdate(); Apply(); }
        }

        void OnDisable() => TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);

        void OnTextChanged(Object o)
        {
            if (o == text && !applying) Apply();
        }

        /// <summary>Ayırıcıdan sonraki görünen karakterlerin köşe renklerini kuyruk rengine çevirir.</summary>
        void Apply()
        {
            if (text == null || string.IsNullOrEmpty(separator)) return;
            var info = text.textInfo;
            if (info == null || info.characterCount == 0) return;
            char sep = separator[0];
            int from = -1;
            for (int i = 0; i < info.characterCount; i++)
                if (info.characterInfo[i].character == sep) { from = i + 1; break; }
            if (from < 0) return;
            // TMP doğrusal renk uzayında köşe renklerini doğrusala çevirerek yazar (#2B2722 → (6, 5, 4)): kuyruk da aynı dönüşümle
            var head = info.characterInfo[0];
            var headColors = info.meshInfo[head.materialReferenceIndex].colors32;
            Color32 own = text.color;
            bool linear = headColors != null && head.isVisible && !headColors[head.vertexIndex].Equals(own) && QualitySettings.activeColorSpace == ColorSpace.Linear;
            Color32 c = linear ? tailColor.linear : tailColor;
            c.a = (byte)Mathf.RoundToInt(tailColor.a * text.color.a * 255f);
            bool changed = false;
            for (int i = from; i < info.characterCount; i++)
            {
                var ch = info.characterInfo[i];
                if (!ch.isVisible) continue;
                var colors = info.meshInfo[ch.materialReferenceIndex].colors32;
                if (colors == null) continue;
                for (int v = 0; v < 4; v++) colors[ch.vertexIndex + v] = c;
                changed = true;
            }
            if (!changed) return;
            applying = true;
            try { text.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32); }
            finally { applying = false; }
        }
    }
}
