using System.Globalization;
using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// KURALLAR kartı (Ek5-E12c; Ek5-S114 (a), Ek5-V233): sağ üstteki düğmelerin altında vidalı çelik panel. Saha günlüğünün başlığı, yanında tıklanınca kartı
    /// kapatan ? tuşu, simgeli kural satırları, ayırma çizgisi ve tahtada görünen işaretlerin lejantı. Boyu satırlarındandır, en uzun hâli bile
    /// EMRİ İLET'in üstünde biter. Yalnız gösterir; metinleri <see cref="RaidRulesText"/> kurar.
    /// <para>Ek5-I6a (Ek5-S117 (b)): başlık satırında iki sekme var; ikincisi BU ODADA sayfasını açar (<see cref="RaidRoomRulesView"/>).</para>
    /// <para>Değerler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.rules</c>, sekmeler <c>.tabs</c>); sabit yerler, fontlar ve işaretler RaidPanels.prefab'da, aynı değerlerde.</para>
    /// </summary>
    public sealed class RaidRulesCardView : MonoBehaviour
    {
        const string Key = "hud.ek5.rules.", Ink = "hud.ek5.ink.";

        [SerializeField] SteelPanelGraphic panel;
        [SerializeField] TMP_Text title;
        [Tooltip("? tuşu: kartı kapatır. Tıklama alanı başlığından büyüktür.")]
        [SerializeField] Button close;
        [SerializeField] TMP_Text closeText;
        [Header("Sekmeler")]
        [Tooltip("BU ODADA; ilk sekmenin yazısı başlığın kendisidir.")]
        [SerializeField] TMP_Text roomTitle;
        [Tooltip("Sekmelerin tıklama kutuları: KURALLAR KARTI, BU ODADA. Yerleri yazılarından.")]
        [SerializeField] Button rulesTab, roomTab;
        [SerializeField] SteelPartGraphic tabLine;
        [SerializeField] RaidRoomRulesView room;
        [Header("Satırlar (yukarıdan aşağı)")]
        [SerializeField] TMP_Text[] lines = System.Array.Empty<TMP_Text>();
        [SerializeField] Image[] icons = System.Array.Empty<Image>();
        [Header("Lejant")]
        [SerializeField] SteelPartGraphic divider;
        [Tooltip("Lejantın kökü satırların altına kayar; içindekilerin yeri sabittir.")]
        [SerializeField] RectTransform legend;
        [Tooltip("RaidRulesText.Legend'in sırasıyla.")]
        [SerializeField] TMP_Text[] names = System.Array.Empty<TMP_Text>();
        [SerializeField] Image wake;
        [SerializeField] Sprite wakeMark, arrivalMark;
        [SerializeField] TMP_Text orderDigit;

        public void Bind(IRaidCommands commands)
        {
            close.onClick.AddListener(commands.ToggleRules);
            rulesTab.onClick.AddListener(() => commands.TurnRules(false)); roomTab.onClick.AddListener(() => commands.TurnRules(true));
        }

        public void Unbind() { foreach (var b in new[] { close, rulesTab, roomTab }) b.onClick.RemoveAllListeners(); }

        public void Render(RaidViewModel vm)
        {
            var t = RaidTheme.Active;
            gameObject.SetActive(vm.RulesOpen && t != null);
            if (!gameObject.activeSelf) return;
            Tabs(t, vm.RulesRoom);
            t.steelText.Paint(closeText, t.Get(Ink + "mute"));

            room.gameObject.SetActive(vm.RulesRoom); divider.gameObject.SetActive(!vm.RulesRoom); legend.gameObject.SetActive(!vm.RulesRoom);
            if (vm.RulesRoom)
            {
                for (int i = 0; i < lines.Length; i++) { lines[i].gameObject.SetActive(false); icons[i].gameObject.SetActive(false); }
                panel.rectTransform.sizeDelta = new Vector2(t.Number(Key + "widthPx"), room.Render(t, vm.RoomRules));
                return;
            }

            Color ink = t.Get(Ink + "ink2");
            float down = Lines(t, RaidRulesText.Lines(vm), ink) + t.Number(Key + "divider.downPx");
            divider.rectTransform.anchoredPosition = new Vector2(divider.rectTransform.anchoredPosition.x, -down);
            down += t.Number(Key + "legend.downPx");
            legend.anchoredPosition = new Vector2(legend.anchoredPosition.x, -down);
            var words = RaidRulesText.Legend(vm);
            for (int i = 0; i < names.Length; i++) { names[i].text = words[i]; t.steelText.Paint(names[i], ink); }
            wake.sprite = RaidRulesText.ShowsArrival(vm) ? arrivalMark : wakeMark;
            t.steelText.Paint(orderDigit, t.Get("labels.ek5.tag.ai"));
            // Lejantın kökü ilk satırının tabanında durur; boyu tabanlar arasıdır
            panel.rectTransform.sizeDelta = new Vector2(t.Number(Key + "widthPx"), down + legend.sizeDelta.y + t.Number(Key + "legend.footPx"));
        }

        /// <summary>Kural satırlarını yazar; son satırın tabanını döndürür. Uzun yazı aynı adımla sarar, null satırın yeri kalmaz.</summary>
        float Lines(RaidTheme t, string[] text, Color ink)
        {
            float baseline = t.Number(Key + "line.baselinePx"), last = baseline;
            for (int i = 0; i < lines.Length; i++)
            {
                bool shown = !string.IsNullOrEmpty(text[i]);
                lines[i].gameObject.SetActive(shown); icons[i].gameObject.SetActive(shown);
                if (!shown) continue;
                last = Row(t, lines[i], icons[i], text[i], baseline, ink);
                baseline = Below(t, last);
            }
            return last;
        }

        /// <summary>Simgeli satırı tabanına yazar; son satırının tabanını döndürür (iki sayfanın ortak düzeni).</summary>
        internal static float Row(RaidTheme t, TMP_Text line, Image icon, string text, float baseline, Color ink)
        {
            float step = t.Number(Key + "line.stepPx"), width = t.Number(Key + "widthPx") - t.Number(Key + "line.xPx") - t.Number(Key + "line.rightPx");
            line.gameObject.SetActive(true); icon.gameObject.SetActive(true);
            line.rectTransform.anchoredPosition = new Vector2(line.rectTransform.anchoredPosition.x, -baseline);
            icon.rectTransform.anchoredPosition = new Vector2(icon.rectTransform.anchoredPosition.x, t.Number(Key + "line.icon.upPx") - baseline);
            line.text = "<line-height=" + step.ToString(CultureInfo.InvariantCulture) + ">" + text;
            t.steelText.Paint(line, ink); icon.color = ink;
            // Satır adımı yazının kendi boyundan büyük: n satırın boyu (n − 1) × adım + bir yazı boyu
            return baseline + (Mathf.CeilToInt(line.GetPreferredValues(line.text, width, float.PositiveInfinity).y / step) - 1) * step;
        }

        /// <summary>Son tabanı verilen satırın altındakinin tabanı.</summary>
        internal static float Below(RaidTheme t, float last) => last + t.Number(Key + "line.stepPx") + t.Number(Key + "line.gapPx");

        /// <summary>İki sekme: açık olanın yazısı parlak ve altı çizgili. Yerleri yazılarının eninden (dile göre değişir).</summary>
        void Tabs(RaidTheme t, bool second)
        {
            const string Tab = Key + "tabs.";
            title.text = Loc.T("KURALLAR KARTI"); roomTitle.text = Loc.T("BU ODADA");
            float first = title.rectTransform.anchoredPosition.x, x = first + Wide(title) + t.Number(Tab + "gapPx"), baseline = t.Number(Key + "title.baselinePx");
            roomTitle.rectTransform.anchoredPosition = new Vector2(x, -baseline);
            t.steelText.Paint(title, t.Get(Ink + (second ? "mute" : "ink"))); t.steelText.Paint(roomTitle, t.Get(Ink + (second ? "ink" : "mute")));
            Box(rulesTab, first, title); Box(roomTab, x, roomTitle);
            var line = tabLine.rectTransform; line.anchoredPosition = new Vector2(second ? x : first, -baseline - t.Number(Tab + "line.downPx"));
            line.sizeDelta = new Vector2(Wide(second ? roomTitle : title), t.Number(Tab + "line.heightPx")); tabLine.color = t.Get(Ink + "ink");

            // TMP'nin eni son harfin ardındaki harf aralığını saymaz
            float Wide(TMP_Text text) => Mathf.Ceil(text.GetPreferredValues(text.text).x);
            void Box(Button tab, float at, TMP_Text text)
            {
                float pad = t.Number(Tab + "hitPx[0]"); var r = (RectTransform)tab.transform;
                r.anchoredPosition = new Vector2(at - pad, t.Number(Tab + "hitUpPx") - baseline); r.sizeDelta = new Vector2(Wide(text) + 2 * pad, t.Number(Tab + "hitPx[1]"));
            }
        }
    }
}
