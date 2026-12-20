using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// KURALLAR kartının ikinci sayfası BU ODADA (Ek5-I6a; Ek5-S117 (b)): başlıklı bölümler, altlarında simgeli satırlar. Satırlar ilk sayfanınkiyle aynı
    /// düzendedir (<see cref="RaidRulesCardView.Row"/>). Yalnız gösterir; metinleri veri kaynağı kurar (<see cref="RaidViewModel.RoomRules"/>).
    /// <para>Değerler raid_tokens <c>hud.ek5.rules.room</c> ve <c>.line</c>; fontlar RaidPanels.prefab'da, aynı değerlerde.</para>
    /// </summary>
    public sealed class RaidRoomRulesView : MonoBehaviour
    {
        const string Key = "hud.ek5.rules.room.", Ink = "hud.ek5.ink.";

        [SerializeField] TMP_Text[] heads = System.Array.Empty<TMP_Text>();
        [Header("Satırlar (bütün bölümlerin, yukarıdan aşağı)")]
        [SerializeField] TMP_Text[] lines = System.Array.Empty<TMP_Text>();
        [SerializeField] Image[] icons = System.Array.Empty<Image>();
        [Tooltip("RaidRoomRuleIcon'un sırasıyla.")]
        [SerializeField] Sprite[] marks = System.Array.Empty<Sprite>();

        /// <summary>Bölümleri yazar; sayfanın boyunu döndürür.</summary>
        public float Render(RaidTheme t, RaidRoomRuleGroup[] groups)
        {
            Color ink = t.Get(Ink + "ink2"), mute = t.Get(Ink + "mute");
            float last = 0; int used = 0;
            for (int g = 0; g < heads.Length; g++)
            {
                bool shown = g < groups.Length;
                heads[g].gameObject.SetActive(shown);
                if (!shown) continue;
                float baseline = last + t.Number(Key + (g == 0 ? "headPx[0]" : "headPx[1]"));
                heads[g].rectTransform.anchoredPosition = new Vector2(heads[g].rectTransform.anchoredPosition.x, -baseline);
                heads[g].text = groups[g].Head; t.steelText.Paint(heads[g], mute);
                last = baseline + t.Number(Key + "downPx");
                for (int i = 0; i < groups[g].Rows.Length; i++)
                {
                    var row = groups[g].Rows[i];
                    if (i > 0) last = RaidRulesCardView.Below(t, last);
                    icons[used].sprite = marks[(int)row.Icon];
                    last = RaidRulesCardView.Row(t, lines[used], icons[used], row.Text, last, ink);
                    used++;
                }
            }
            for (; used < lines.Length; used++) { lines[used].gameObject.SetActive(false); icons[used].gameObject.SetActive(false); }
            return last + t.Number(Key + "footPx");
        }
    }
}
