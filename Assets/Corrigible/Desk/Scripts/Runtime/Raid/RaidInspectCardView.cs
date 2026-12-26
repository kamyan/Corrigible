using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Üstüne gelinen karenin kartı (Ek5-E6a; PROMPT_rev6_ek5.md §3.7 "Sağ alt · inceleme", tasarımın <c>ui7.js</c>'i): başlık (bakım robotunda
    /// anahtar, sivil sunucuda kendi simgesi; rengi türden), canı olanda CAN satırı, altında kısa yazı satırları. Kart alt kenarından büyür: boyu
    /// satır sayısına göredir; tek satıra sığmayan yazı aynı adımla sarar ve sardığı kadar satır sayılır. Kuralın karesinde sol şerit kuralın renginde.
    /// Emrin onayı sağ alttayken kart onun üstünde durur (<see cref="StandOnConfirm"/>).
    /// <para>Ölçü ve renkler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.inspect</c>; can kareleri ve kalkan <c>hud.ek5.card.pips</c>); sabit
    /// yerler ve fontlar prefab'da, aynı değerlerde. Yalnız <see cref="RaidInspectorModel"/>'i gösterir; kuralı bilmez.</para>
    /// </summary>
    public sealed class RaidInspectCardView : MonoBehaviour
    {
        const string Key = "hud.ek5.inspect.", Ink = "hud.ek5.ink.", Pip = "hud.ek5.card.pips.";

        [SerializeField] SteelPanelGraphic panel;
        [Header("Başlık")]
        [SerializeField] TMP_Text title;
        [SerializeField] Image wrench;
        [Tooltip("Telsiz istasyonunun başlık simgesi.")]
        [SerializeField, FormerlySerializedAs("civil")] Image station;
        [Tooltip("Kişinin (ve köpeğin) boyalı figürü, kartın sağ üstünde; öteki kartlarda gizli.")]
        [SerializeField] Image picture;
        [SerializeField] RaidThumbLibrary thumbs;
        [Header("CAN satırı (hep ilk satır)")]
        [SerializeField] TMP_Text healthLabel;
        [SerializeField] SteelPartGraphic[] pips = System.Array.Empty<SteelPartGraphic>();
        [Tooltip("Vuruş önizlemesi: okun sağındaki yeni can kareleri.")]
        [SerializeField] SteelPartGraphic[] pipsAfter = System.Array.Empty<SteelPartGraphic>();
        [SerializeField] Image arrow;
        [SerializeField] Image shield;
        [Header("Yazı satırları (yukarıdan aşağı)")]
        [SerializeField] TMP_Text[] rows = System.Array.Empty<TMP_Text>();
        [Tooltip("Satırdaki → (\"onarım → E4\"): her satırın çocuğu, yazıdaki yerine konur.")]
        [SerializeField] Image[] rowArrows = System.Array.Empty<Image>();

        /// <summary>
        /// Emrin onayının üstü (Ek5-E10; onay kapalıyken 0): kartın alt kenarının ekranın altından yüksekliği (px); kart kendi yerinden aşağı
        /// inmez (0: yerinde). Ek5-V207. Yükselen kart tahtanın sağ köşesindeki karelere binebilir: orada işaretçiyi tahtaya geçirir, yoksa üstüne
        /// gelinen kare kendi kartının altında kalır ve kart yanıp söner. Onayı HUD söyler.
        /// </summary>
        public void StandOnConfirm(float floorPx) { confirmFloor = floorPx; Stand(); }

        float confirmFloor;

        void Stand()
        {
            var t = RaidTheme.Active; var r = panel.rectTransform;
            if (t == null) return;
            float own = t.Number(Key + "atPx[1]"), floor = confirmFloor;
            r.anchoredPosition = new Vector2(r.anchoredPosition.x, Mathf.Max(floor, own));
            panel.raycastTarget = floor <= own;
        }

        public void Render(RaidInspectorModel model)
        {
            var t = RaidTheme.Active;
            gameObject.SetActive(model != null);
            if (model == null || t == null) return;
            Title(t, model);
            panel.Strip = model.Rule.HasValue ? SteelPanelGraphic.StripKind.Rule : SteelPanelGraphic.StripKind.None;
            if (model.Rule.HasValue) panel.StripColor = model.Rule.Value;
            int lines = Health(t, model);
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].gameObject.SetActive(i < model.Rows.Length);
                if (i < model.Rows.Length) lines += Row(t, rows[i], rowArrows[i], model.Rows[i], i == 0, lines);
            }
            panel.rectTransform.sizeDelta = new Vector2(t.Number(Key + "widthPx"), t.Number(Key + "headPx") + lines * t.Number(Key + "stepPx") + t.Number(Key + "footPx"));
        }

        void Title(RaidTheme t, RaidInspectorModel model)
        {
            bool isStation = model.Tone == RaidInspectTone.Station;
            Color ink = model.Tone switch
            {
                RaidInspectTone.Ai => t.Get(Key + "title.ai"), RaidInspectTone.Own or RaidInspectTone.Station => t.Get(Key + "title.ok"), _ => t.Get(Ink + "ink"),
            };
            wrench.gameObject.SetActive(model.Wrench && !isStation); wrench.color = ink;
            station.gameObject.SetActive(isStation); station.color = ink;
            float x = t.Number(Key + (model.Wrench || isStation ? "title.iconXPx" : "title.xPx"));
            // Ek5-G7 (sa8.js:85, ui7.js:66): kuralın kartında başlık kuralın uiText'i; simgeler tonun renginde kalır
            title.text = DeskText.Upper(model.Title); t.steelText.Paint(title, model.RuleTitle ?? ink);
            title.rectTransform.anchoredPosition = new Vector2(x, title.rectTransform.anchoredPosition.y);
            var figure = thumbs != null ? thumbs.Find(model.Thumb) : null;
            picture.gameObject.SetActive(figure != null); picture.sprite = figure;
            float right = figure != null ? t.Number(Key + "picture.rightPx") + t.Number(Key + "picture.sizePx[0]") + t.Number(Key + "picture.gapPx") : t.Number(Key + "title.rightPx");
            RaidPersonCardView.Fit(title, t.Number(Key + "title.font[2]"), t.Number(Key + "widthPx") - right - x);
        }

        /// <summary>CAN satırı; canı olmayan karede yok. Kaç satır tuttuğunu döndürür (0 ya da 1).</summary>
        int Health(RaidTheme t, RaidInspectorModel model)
        {
            bool shown = model.Max > 0, struck = shown && model.HpAfter >= 0;
            healthLabel.gameObject.SetActive(shown); arrow.gameObject.SetActive(struck); shield.gameObject.SetActive(shown && model.Armored);
            float x = t.Number(Key + "health.pips.xPx");
            x = Squares(t, pips, shown ? model.Max : 0, model.Hp, model.Tone, x);
            if (struck) arrow.rectTransform.anchoredPosition = new Vector2(x + t.Number(Key + "icons.arrow.atPx[0]"), arrow.rectTransform.anchoredPosition.y);
            x = Squares(t, pipsAfter, struck ? model.Max : 0, model.HpAfter, model.Tone, struck ? x + t.Number(Key + "health.nextPx") : x);
            if (!shown) return 0;
            healthLabel.text = Loc.T("CAN"); t.steelText.Paint(healthLabel, t.Get(Ink + "mute"));
            arrow.color = t.Get(Ink + "ink2");
            // Dokunun çizimi kutusunun ortasındadır (kişi kartındaki kalkan)
            shield.color = t.Get(Ink + "ink2");
            shield.rectTransform.anchoredPosition = new Vector2(x + t.Number(Pip + "shield.gapPx") - (shield.rectTransform.sizeDelta.x - t.Number(Pip + "sizePx")) / 2, shield.rectTransform.anchoredPosition.y);
            return 1;
        }

        /// <summary>Can kareleri <paramref name="x"/>'ten başlar; son kareden sonraki yeri döndürür.</summary>
        static float Squares(RaidTheme t, SteelPartGraphic[] squares, int max, int hp, RaidInspectTone tone, float x)
        {
            float step = t.Number(Pip + "sizePx") + t.Number(Pip + "gapPx");
            for (int i = 0; i < squares.Length; i++)
            {
                squares[i].gameObject.SetActive(i < max);
                if (i >= max) continue;
                squares[i].Kind = i >= hp ? SteelPartGraphic.PartKind.PipLost : tone is RaidInspectTone.Own or RaidInspectTone.Station ? SteelPartGraphic.PartKind.Pip : SteelPartGraphic.PartKind.PipAi;
                squares[i].rectTransform.anchoredPosition = new Vector2(x + i * step, squares[i].rectTransform.anchoredPosition.y);
            }
            return x + Mathf.Min(max, squares.Length) * step;
        }

        /// <summary>Yazı satırı, kartın <paramref name="line"/>. satırından başlar; sardığı satır sayısını döndürür.</summary>
        static int Row(RaidTheme t, TMP_Text text, Image arrow, RaidCardRow row, bool first, int line)
        {
            float step = t.Number(Key + "stepPx");
            string s = string.IsNullOrEmpty(row.Detail) ? row.Text : Loc.F("{0} · {1}", row.Text, row.Detail);
            text.fontSize = t.Number(Key + (first ? "row.font[2]" : "row.fontNext[2]"));
            t.steelText.Paint(text, t.Get(Ink + (first ? "ink" : "ink2")));
            string head = "<line-height=" + step.ToString(System.Globalization.CultureInfo.InvariantCulture) + ">";
            int at = s.IndexOf('→');
            text.text = head + (at < 0 ? s : s.Substring(0, at) + ArrowGap + s.Substring(at + 1));
            text.rectTransform.anchoredPosition = new Vector2(text.rectTransform.anchoredPosition.x, -(t.Number(Key + "row.baselinePx") + line * step));
            arrow.gameObject.SetActive(at >= 0);
            if (at >= 0) Arrow(t, text, arrow, head.Length + at + ArrowGap.Length);
            // Satır adımı yazının kendi boyundan büyük: n satırın boyu (n − 1) × adım + bir yazı boyu
            return Mathf.CeilToInt(text.GetPreferredValues(text.text, text.rectTransform.sizeDelta.x, float.PositiveInfinity).y / step);
        }

        /// <summary>Yazıda okun yeri: bir em boşluk. Libre Franklin'de → yok, yedeği (DejaVu) tasarımın ince okunun üç katı mürekkeple çizilir (Ek5-E6b).</summary>
        const string ArrowGap = "<space=1em>";

        /// <summary>Ok dokusu boşluğun başına konur; boşluk <paramref name="after"/>. dizgi karakterinin hemen solundadır.</summary>
        static void Arrow(RaidTheme t, TMP_Text text, Image arrow, int after)
        {
            text.ForceMeshUpdate();
            var info = text.textInfo; int i = 0;
            while (i < info.characterCount - 1 && info.characterInfo[i].index < after) i++;
            // Ölçüler ilk satırın boyunda; küçük satırda yazıyla küçülür. Yazının yerel ekseni: y yukarı, 0 kutunun solunda
            float k = text.fontSize / t.Number(Key + "row.font[2]"); const string A = Key + "icons.rowArrow.";
            arrow.color = text.color;
            arrow.rectTransform.sizeDelta = k * new Vector2(t.Number(A + "sizePx[0]"), t.Number(A + "sizePx[1]"));
            arrow.rectTransform.localPosition = new Vector3(Mathf.Round(info.characterInfo[i].origin - text.fontSize) + k * t.Number(A + "atPx[0]"), info.characterInfo[i].baseLine - k * t.Number(A + "atPx[1]"), 0);
        }
    }
}
