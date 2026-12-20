using System.Collections.Generic;
using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Saha günlüğü (Ek5-E9; PROMPT_rev6_ek5.md §3.7 "Sol alt · saha günlüğü", tasarımın <c>ui7.js</c>'i): sol altta başlığı ve L tuşuyla çelik çekmece.
    /// Makine evresinde en çok üç kısa satır (şimdi, biten, sıradaki; Ek5-V214); oyuncunun sırasında TELSİZ ya da L ile bütün kayıt (Ek5-V215): satırlar
    /// sarar, en yenisi altta, sığmayanı tekerlekle kayar. Boyu satır sayısındandır, alt kenarından büyür. Yalnız gösterir: ne zaman açık olduğuna veri
    /// kaynağı karar verir (<see cref="RaidViewModel.FieldLog"/>).
    /// <para>Ölçü ve renkler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.log</c>); satırlar prefab'da hazırdır, fazlası kapanır.</para>
    /// </summary>
    public sealed class RaidFieldLogView : MonoBehaviour, IScrollHandler
    {
        const string Log = "hud.ek5.log.", Ink = "hud.ek5.ink.", Bar = Log + "scroll.";

        [SerializeField] SteelPanelGraphic panel;
        [SerializeField] TMP_Text title, keyText;
        [Tooltip("Görünen satırlar, yukarıdan aşağı.")]
        [SerializeField] TMP_Text[] lines = System.Array.Empty<TMP_Text>();
        [Tooltip("Evrenin ilk iki satırındaki → (şimdi oynayan, biten).")]
        [SerializeField] Image[] arrows = System.Array.Empty<Image>();
        [Tooltip("Biten makinenin satırının üstündeki çizgi.")]
        [SerializeField] SteelPartGraphic strike;
        [Header("Kaydırma izi (kayıt sığmayınca)")]
        [SerializeField] SteelPartGraphic track;
        [SerializeField] SteelPartGraphic thumb;

        /// <summary>Ekrandaki satırlar: kaydın sarılmış hâli.</summary>
        readonly List<(string text, RaidFieldLogTone tone)> rows = new List<(string, RaidFieldLogTone)>();
        int first; float wheel; bool open, record;

        /// <summary>Sarılmış satır sayısı, görünenlerin ilki ve görünen satır sayısı.</summary>
        public int Rows => rows.Count;
        public int First => first;
        public int Shown => Mathf.Min(rows.Count, lines.Length);

        public void Render(RaidFieldLogModel model)
        {
            var t = RaidTheme.Active;
            bool show = model != null && model.Lines.Length > 0 && t != null;
            gameObject.SetActive(show);
            if (!show) { open = false; return; }
            // Açılınca ve okuyan en alttayken en yeni satır görünür; yukarı kaydırdıysa yerinde kalır
            bool newest = !open || record != model.Record || first >= rows.Count - Shown;
            open = true; record = model.Record;

            title.text = DeskText.Upper(Loc.T("Saha günlüğü")); t.steelText.Paint(title, t.Get(Ink + "mute"));
            t.steelText.Paint(keyText, t.Get(Ink + "mute"));
            rows.Clear();
            foreach (var line in model.Lines)
                if (model.Record) Wrap(line.Text, Columns(t), row => rows.Add((row, line.Tone)));
                else rows.Add((line.Text, line.Tone));
            float height = t.Number(Log + "headPx") + Shown * t.Number(Log + "stepPx") + t.Number(Log + "footPx");
            panel.rectTransform.sizeDelta = new Vector2(t.Number(Log + "widthPx"), height);
            if (newest) wheel = 0;
            Show(t, newest ? rows.Count : first);
        }

        /// <summary>Tekerlek: yukarı daha eski satırlar.</summary>
        public void OnScroll(PointerEventData e)
        {
            var t = RaidTheme.Active;
            if (t == null) return;
            wheel -= e.scrollDelta.y * t.Number(Bar + "linesPerDelta");
            int step = (int)wheel;
            if (step == 0) return;
            wheel -= step;
            Show(t, first + step);
        }

        /// <summary>Görünen satırları yazar; <paramref name="from"/> sınırlara çekilir.</summary>
        void Show(RaidTheme t, int from)
        {
            first = Mathf.Clamp(from, 0, rows.Count - Shown);
            strike.gameObject.SetActive(false);
            foreach (var arrow in arrows) arrow.gameObject.SetActive(false);
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i].gameObject.SetActive(i < Shown);
                if (i < Shown) Write(t, i, rows[first + i].text, rows[first + i].tone);
            }
            Scrollbar(t);
        }

        void Write(RaidTheme t, int i, string text, RaidFieldLogTone tone)
        {
            var line = lines[i];
            // Evrenin satırındaki ok dokudan gelir: tasarımın oku ince ve bir em geniş, Plex Mono'nunki kalın ve dar
            int at = record || i >= arrows.Length ? -1 : text.IndexOf('→');
            line.richText = at >= 0;
            line.text = at < 0 ? text : text.Substring(0, at) + "<space=1em>" + text.Substring(at + 1);
            line.font = DeskTheme.Active.Font(tone == RaidFieldLogTone.Now ? DeskFont.PlexMonoSemiBold : DeskFont.PlexMonoRegular);
            t.steelText.Paint(line, t.Get(tone switch
            {
                RaidFieldLogTone.Now or RaidFieldLogTone.Turn => Ink + "ink",
                RaidFieldLogTone.Done => Ink + "off",
                RaidFieldLogTone.Ai => "hud.ek5.inspect.title.ai",
                _ => Ink + "ink2",
            }));
            float size = t.Number(Log + "line.font[2]"), width = record ? 0 : RaidPersonCardView.Fit(line, size, t.Number(Log + "wrapPx"));
            if (at >= 0) Arrow(t, arrows[i], line, at, size);
            if (tone != RaidFieldLogTone.Done) return;
            strike.gameObject.SetActive(true);
            var r = strike.rectTransform;
            r.anchoredPosition = new Vector2(line.rectTransform.anchoredPosition.x - t.Number(Log + "strike.overPx"), line.rectTransform.anchoredPosition.y + t.Number(Log + "strike.upPx"));
            r.sizeDelta = new Vector2(width + 2 * t.Number(Log + "strike.overPx"), t.Number(Log + "strike.heightPx"));
        }

        /// <summary>Ok, satırın <paramref name="at"/>. harfinin yerindeki boşluğa konur; küçülen satırda yazıyla küçülür (<paramref name="full"/>: tam punto).</summary>
        static void Arrow(RaidTheme t, Image arrow, TMP_Text line, int at, float full)
        {
            float k = line.fontSize / full, x = line.rectTransform.anchoredPosition.x + at * LetterWidth(line);
            arrow.gameObject.SetActive(true); arrow.color = line.color;
            arrow.rectTransform.anchoredPosition = new Vector2(x + k * t.Number(Log + "arrow.atPx[0]"), line.rectTransform.anchoredPosition.y - k * t.Number(Log + "arrow.atPx[1]"));
            arrow.rectTransform.sizeDelta = k * new Vector2(t.Number(Log + "arrow.sizePx[0]"), t.Number(Log + "arrow.sizePx[1]"));
        }

        /// <summary>Bir harfin eni (Plex Mono eş aralıklıdır).</summary>
        static float LetterWidth(TMP_Text line) => line.GetPreferredValues("0000000000").x / 10;

        void Scrollbar(RaidTheme t)
        {
            bool scrolls = rows.Count > Shown;
            track.gameObject.SetActive(scrolls); thumb.gameObject.SetActive(scrolls);
            if (!scrolls) return;
            float top = t.Number(Bar + "topPx"), length = panel.rectTransform.sizeDelta.y - top - t.Number(Bar + "bottomPx");
            float size = Mathf.Max(t.Number(Bar + "minThumbPx"), Mathf.Round(length * Shown / rows.Count));
            Place(track, t.Get(Bar + "track"), top, length);
            Place(thumb, t.Get(Bar + "thumb"), top + Mathf.Round((length - size) * first / (rows.Count - Shown)), size);

            void Place(SteelPartGraphic part, Color colour, float down, float height)
            {
                part.color = colour;
                part.rectTransform.anchoredPosition = new Vector2(-t.Number(Bar + "rightPx"), -down);
                part.rectTransform.sizeDelta = new Vector2(t.Number(Bar + "widthPx"), height);
            }
        }

        /// <summary>Satıra sığan harf sayısı.</summary>
        int Columns(RaidTheme t)
        {
            var line = lines[0];
            line.font = DeskTheme.Active.Font(DeskFont.PlexMonoRegular); line.fontSize = t.Number(Log + "line.font[2]");
            return Mathf.FloorToInt(t.Number(Log + "wrapPx") / LetterWidth(line));
        }

        /// <summary>Metni boşluklardan en çok <paramref name="columns"/> harflik satırlara böler; daha uzun söz harften bölünür.</summary>
        public static void Wrap(string text, int columns, System.Action<string> add)
        {
            string line = string.Empty;
            foreach (var word in (text ?? string.Empty).Split(' '))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length <= columns) { line += " " + word; continue; }
                if (line.Length > 0) add(line);
                line = word;
                while (line.Length > columns) { add(line.Substring(0, columns)); line = line.Substring(columns); }
            }
            add(line);
        }
    }
}
