using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Ek 4 · E3 11.7 (K4-S2, k4.md §4.6): KİŞİ DOSYASI'nın panodaki açık kâğıdı (<c>Planning board/Kişi dosyası kâğıdı</c>; mesh
    /// <c>e3_k4_dosya</c>: kâğıt, DOSYA sekmesi, iki raptiye; ataş ayrı mesh <c>e3_k4_dosya_atas</c>). Seçili kişinin künyesini yerinde yazar: ad,
    /// meslek, ataşlı portre ve <see cref="FolderData.DossierRight"/>'ın satırları (bölüm başlığı + çizgi; "ETİKET · değer"). Seçim yokken yalnız
    /// "— kart seç —" (portre ve ataşı gizli).
    /// Sığmayan satırlar yazılmaz, son satır "…" olur (dosyanın tamamı okuma pozunda; tık <see cref="PersonFolderView"/>'in kapalı dosya
    /// çarpıştırıcısıyla açar). İNCELE / KISITLA / YOLLA düğmeleri oyunda yok, eklenmez (K58). Satır yazıları önceden kurulmuş havuzdan
    /// (sahnede; çalışma anında nesne yaratılmaz). Saf sunum: veri anlık görüntüden, çevrilmiş gelir; komut yazmaz.
    /// </summary>
    public sealed class PersonFilePaperView : MonoBehaviour
    {
        [SerializeField] TMP_Text nameText, jobText, hintText;
        [Tooltip("Satır havuzu (3B TMP, kâğıdın yerelinde; sırayla doldurulur, fazlası boş).")]
        [SerializeField] TMP_Text[] rows = new TMP_Text[0];
        [Tooltip("Bölüm başlıklarının altındaki çizgiler (havuz; fazlası kapalı).")]
        [SerializeField] Renderer[] rules = new Renderer[0];
        [Tooltip("Ataşlı portre dörtgeni (kişi kartının portre ağı; malzemeyi PortraitLibrary verir).")]
        [SerializeField] MeshRenderer portrait;
        [Tooltip("Portrenin ataşı (mesh e3_k4_dosya_atas): portreyle birlikte açılır ve kapanır (seçim yokken kâğıtta tek başına ataş kalmaz).")]
        [SerializeField] Renderer portraitClip;
        [SerializeField] PortraitLibrary portraits;
        [Tooltip("Bölüm başlığı ve satır yazılarının fontu ve malzemesi (havuzdaki yazılara çalışma anında uygulanır).")]
        [SerializeField] TMP_FontAsset sectionFont, rowFont;
        [SerializeField] Material sectionMaterial, rowMaterial;

        FolderData bound;
        string boundHint;
        bool boundOnce;
        string portraitKey;

        public TMP_Text NameText => nameText;
        public TMP_Text JobText => jobText;
        public TMP_Text HintText => hintText;
        public IReadOnlyList<TMP_Text> Rows => rows;
        public IReadOnlyList<Renderer> Rules => rules;
        public MeshRenderer Portrait => portrait;
        public Renderer PortraitClip => portraitClip;

        /// <summary>Görünen satır sayısı (testler okur).</summary>
        public int VisibleRows { get; private set; }

        static float N(string key, float fallback) => BoardViewUtil.Num(key, fallback);
        static Color C(string key, Color fallback) => BoardViewUtil.Col(key, fallback);

        /// <summary>Kâğıdı seçili kişinin dosyasıyla yazar (<paramref name="d"/> null: seçim yok, <paramref name="hint"/> yazılır). Aynıysa yazmaz.</summary>
        public void Bind(FolderData d, string hint)
        {
            if (boundOnce && ReferenceEquals(d, bound) && hint == boundHint) return;
            boundOnce = true;
            bound = d;
            boundHint = hint;
            bool any = d != null;
            BoardViewUtil.SetText(hintText, any ? "" : hint);
            BoardViewUtil.SetText(nameText, any ? d.Name : "");
            BoardViewUtil.SetText(jobText, any ? d.Profession : "");
            BindPortrait(any ? (string.IsNullOrEmpty(d.PortraitKey) ? d.Name : d.PortraitKey) : null);
            LayoutRows(any ? (d.DossierRight.Count > 0 ? d.DossierRight : d.Right) : null);
        }

        /// <summary>Portre ve ataşı birlikte: kişi seçiliyse ikisi de görünür, değilse ikisi de gizli (tasarımda ataş hep fotoğrafla).</summary>
        void BindPortrait(string key)
        {
            if (portrait == null) return;
            bool on = !string.IsNullOrEmpty(key) && portraits != null;
            if (portrait.gameObject.activeSelf != on) portrait.gameObject.SetActive(on);
            if (portraitClip != null && portraitClip.gameObject.activeSelf != on) portraitClip.gameObject.SetActive(on);
            if (!on || key == portraitKey) return;
            var m = portraits.For(key);
            if (m != null && portrait.sharedMaterial != m) portrait.sharedMaterial = m;
            portraitKey = key;
        }

        /// <summary>
        /// Satırları kâğıda dizer (pano mm, taban; <c>board.k4.folder.layout</c>): ilk bölüm başlığı mesleğin <c>firstSectionMm</c> altında,
        /// satırdan sonraki başlık <c>sectionAfterRowMm</c>, başlıktan sonraki satır <c>rowAfterSectionMm</c>, satırlar arası <c>rowStepMm</c>;
        /// <c>bottomMm</c>'yi aşan yazılmaz (son satır "…").
        /// </summary>
        void LayoutRows(List<FolderLine> lines)
        {
            int used = 0, rulesUsed = 0;
            VisibleRows = 0;
            if (lines != null && rows != null)
            {
                float left = N("board.k4.folder.title.leftMm", 1050.1f);
                float y = N("board.k4.folder.job.baselineMm", 192.5f);
                float first = N("board.k4.folder.layout.firstSectionMm", 22.5f), afterRow = N("board.k4.folder.layout.sectionAfterRowMm", 26.9f);
                float afterSection = N("board.k4.folder.layout.rowAfterSectionMm", 19.3f), step = N("board.k4.folder.layout.rowStepMm", 16f);
                float bottom = N("board.k4.folder.layout.bottomMm", 482f);
                float ruleDy = N("board.k4.folder.section.ruleDyMm", 3.4f);
                bool prevSection = false, start = true;
                for (int i = 0; i < lines.Count && used < rows.Length; i++)
                {
                    var line = lines[i];
                    float next = y + (line.Section ? (start ? first : afterRow) : (start ? first : prevSection ? afterSection : step));
                    bool last = used == rows.Length - 1;
                    if (next > bottom || (last && i < lines.Count - 1))
                    {
                        // Sığmayan satırlar: son görünen satır "…" (dosyanın tamamı okuma pozunda)
                        if (next <= bottom) PutRow(rows[used++], left, next, "…", false, StripTone.Mute);
                        break;
                    }
                    y = next;
                    string text = line.Section ? (string.IsNullOrEmpty(line.Label) ? line.Value : line.Label)
                        : string.IsNullOrEmpty(line.Label) ? line.Value : Corrigible.Core.Loc.F("{0} · {1}", line.Label, line.Value);
                    PutRow(rows[used++], left, y, text, line.Section, line.Tone);
                    if (line.Section && rules != null && rulesUsed < rules.Length && rules[rulesUsed] != null)
                    {
                        var r = rules[rulesUsed++];
                        var t = r.transform;
                        var want = BoardLayout.MmToLocal(new Vector2(left + N("board.k4.folder.section.ruleWidthMm", 266f) / 2f, y + ruleDy), t.localPosition.z);
                        if ((t.localPosition - want).sqrMagnitude > 1e-10f) t.localPosition = want;
                        if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);
                    }
                    prevSection = line.Section;
                    start = false;
                }
            }
            VisibleRows = used;
            for (int i = used; rows != null && i < rows.Length; i++) BoardViewUtil.SetText(rows[i], "");
            for (int i = rulesUsed; rules != null && i < rules.Length; i++)
                if (rules[i] != null && rules[i].gameObject.activeSelf) rules[i].gameObject.SetActive(false);
        }

        void PutRow(TMP_Text t, float leftMm, float baselineMm, string text, bool section, StripTone tone)
        {
            if (t == null) return;
            var font = section ? sectionFont : rowFont;
            var mat = section ? sectionMaterial : rowMaterial;
            if (font != null && t.font != font) t.font = font;
            if (mat != null && t.fontSharedMaterial != mat) t.fontSharedMaterial = mat;
            float em = section ? N("board.k4.folder.section.emMm", 12.6f) : N("board.k4.folder.row.emMm", 12.4f);
            if (!Mathf.Approximately(t.fontSize, em / 100f)) t.fontSize = em / 100f;
            float spacing = section ? N("board.k4.folder.section.spacing", 8f) : 0f;
            if (!Mathf.Approximately(t.characterSpacing, spacing)) t.characterSpacing = spacing;
            Color ink = section ? C("board.k4.folder.section.ink", new Color32(0x96, 0x7D, 0x4C, 0xFF))
                : tone == StripTone.Red ? C("board.k4.folder.row.red", new Color32(0x8A, 0x2A, 0x1C, 0xFF))
                : tone == StripTone.Mute ? C("board.k4.folder.row.mute", new Color32(0x7A, 0x6A, 0x4A, 0xFF))
                : C("board.k4.folder.row.ink", new Color32(0x3C, 0x2E, 0x11, 0xFF));
            if (t.color != ink) t.color = ink;
            var tr = t.transform;
            var want = BoardLayout.MmToLocal(new Vector2(leftMm, baselineMm), tr.localPosition.z);
            if ((tr.localPosition - want).sqrMagnitude > 1e-10f) tr.localPosition = want;
            BoardViewUtil.SetText(t, text);
        }
    }
}
