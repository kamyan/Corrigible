using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Ek 4 · E3 11a (k4.md §4.2–§4.5; cevap Q11): K4 panosunun üst sırasının anlık görüntüye bağlı süsleri. <see cref="BoardView3D"/> her
    /// çizimde <see cref="Render"/>'ı çağırır; görünüm yalnız okur, komut yazmaz.
    /// <list type="bullet">
    /// <item>BOŞTA bandının yazısı: "BOŞTA — {0} kişi" (destedeki kişi sayısı); tek kişide ayrı satır "BOŞTA — 1 kişi" (EN "IDLE — 1 person",
    /// tasarımın K4 fikstürü; Türkçede iki satır aynı okunur, İngilizcede tekil/çoğul ayrılır; <see cref="BostaLine"/>).</item>
    /// <item>GÖZETİM'in PAFTA çipi: "PAFTA {0}/{1}" (nöbetin açacağı pafta; <see cref="BoardSnapshot.WatchSheet"/>); açılacak plan yoksa
    /// yazı gizli. Çip ve "kapanışta" satırı GÖZETİM parçasıdır (cep kapalıyken görünmez).</item>
    /// <item>Boş yuvaların sekme harfleri (kit, zırh, yardımcı sözcüklerinin ilk harfi; anlık görüntünün dilinde).</item>
    /// <item>Gelişim hayaletleri (K4-S5): KARAKTER GELİŞTİRME'deki her kişi için BOŞTA panelinde kesik çerçeveli kâğıt ("Margot ↓ gelişimde");
    /// ikincisi <c>board.k4.ghost.stepMm</c> sağa kayar.</item>
    /// </list>
    /// </summary>
    public sealed class BoardTopRowView : MonoBehaviour
    {
        [Tooltip("TXT_P_bosta: BOŞTA bandının dinamik yazısı (DeskLocText yok).")]
        [SerializeField] TMP_Text bostaLabel;
        [Tooltip("PAFTA çipinin 1. satırı (dinamik); 2. satır 'kapanışta' sahnede DeskLocText ile.")]
        [SerializeField] TMP_Text sheetTitle;
        [SerializeField] GameObject sheetLine;
        [Tooltip("Boş yuvaların sekme harfleri: kit, zırh, yardımcı.")]
        [SerializeField] TMP_Text[] kitLetters = new TMP_Text[0], armorLetters = new TMP_Text[0], aidLetters = new TMP_Text[0];
        [Tooltip("Gelişim hayaletlerinin kökleri (sırayla) ve ad yazıları (ad + alt satırda ↓).")]
        [SerializeField] Transform[] ghosts = new Transform[0];
        [SerializeField] TMP_Text[] ghostNames = new TMP_Text[0];

        Vector3[] ghostHome;
        string lastBosta, lastSheet, lastLetters;

        public TMP_Text BostaLabel => bostaLabel;
        public TMP_Text SheetTitle => sheetTitle;
        public Transform[] Ghosts => ghosts;
        public TMP_Text[] GhostNames => ghostNames;

        public void Render(BoardSnapshot s)
        {
            if (s == null) return;
            string bosta = BostaLine(s.DeckOrder.Count);
            if (bostaLabel != null && bosta != lastBosta) { bostaLabel.text = bosta; lastBosta = bosta; }

            bool sheet = s.WatchSheet > 0 && s.WatchSheetCount > 0;
            string title = sheet ? Corrigible.Core.Loc.F("PAFTA {0}/{1}", s.WatchSheet, s.WatchSheetCount) : "";
            if (sheetTitle != null && title != lastSheet) { sheetTitle.text = title; lastSheet = title; }
            if (sheetTitle != null && sheetTitle.gameObject.activeSelf != sheet) sheetTitle.gameObject.SetActive(sheet);
            if (sheetLine != null && sheetLine.activeSelf != sheet) sheetLine.SetActive(sheet);

            var w = s.Words ?? BoardCardView.DefaultWords;
            string k = First(w.Kit), z = First(w.Armor), y = First(w.Aid);
            string letters = k + z + y;
            if (letters != lastLetters)
            {
                lastLetters = letters;
                Set(kitLetters, k); Set(armorLetters, z); Set(aidLetters, y);
            }
            RenderGhosts(s);
        }

        void RenderGhosts(BoardSnapshot s)
        {
            if (ghosts == null || ghosts.Length == 0) return;
            if (ghostHome == null || ghostHome.Length != ghosts.Length)
            {
                ghostHome = new Vector3[ghosts.Length];
                for (int i = 0; i < ghosts.Length; i++) if (ghosts[i] != null) ghostHome[i] = ghosts[i].localPosition;
            }
            float step = BoardViewUtil.Num("board.k4.ghost.stepMm", 8f) / 1000f;
            int shown = 0;
            for (int d = 0; d < s.Development.Length && shown < ghosts.Length; d++)
            {
                var dev = s.Development[d];
                if (dev == null || string.IsNullOrEmpty(dev.PersonId)) continue;
                var p = s.Person(dev.PersonId);
                string name = p != null ? p.Name : dev.Who;
                var g = ghosts[shown];
                if (g != null)
                {
                    if (!g.gameObject.activeSelf) g.gameObject.SetActive(true);
                    // İkinci hayalet adım kadar sağa ve biraz öne (ilkinin üstüne biner)
                    g.localPosition = ghostHome[0] + new Vector3(step * shown, 0, -0.0002f * shown);
                }
                // Ad ve alt satırında ok (çevrilmez); var olan "{0}\n{1}" satırıyla (kural 9: oyuncu metninde + birleştirme yok)
                if (shown < ghostNames.Length && ghostNames[shown] != null) ghostNames[shown].text = Corrigible.Core.Loc.F("{0}\n{1}", name, "↓");
                shown++;
            }
            for (int i = shown; i < ghosts.Length; i++)
                if (ghosts[i] != null && ghosts[i].gameObject.activeSelf) ghosts[i].gameObject.SetActive(false);
        }

        /// <summary>
        /// BOŞTA bandının yazısı. Tek kişide ayrı çeviri satırı (EN tekil "IDLE — 1 person"; tasarımın K4 fikstürü), başka sayılarda
        /// "BOŞTA — {0} kişi" (EN "IDLE — {0} people"). Kalıp <c>PlanningBoardSnapshotBuilder.TurnsLine</c>'ın ("1 vardiya") aynısı.
        /// </summary>
        public static string BostaLine(int count) =>
            count == 1 ? Corrigible.Core.Loc.T("BOŞTA — 1 kişi") : Corrigible.Core.Loc.F("BOŞTA — {0} kişi", count);

        static string First(string word) => string.IsNullOrEmpty(word) ? "" : word.Substring(0, 1);

        static void Set(TMP_Text[] texts, string value)
        {
            if (texts == null) return;
            foreach (var t in texts) if (t != null && t.text != value) t.text = value;
        }
    }
}
