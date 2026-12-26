using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Üstüne gelinen karenin kartı (SonSalter_BaskinYenileme PROMPT §5), EMRİ İLET'in üstünde: solda makinenin, nesnenin ya da kişinin küçük resmi,
    /// sağında adı ve can kareleri, altında en çok iki satır. Vuruş önizlemesinde gidecek can kareleri çizgilidir. Soldaki çizgi türün renginde
    /// (kuralın karesinde kuralın). Tek satıra sığmayan yazı önce küçülür, sonra sarar; kart yukarı uzar. Emrin onayı sağ alttayken kart onun
    /// üstünde durur (<see cref="StandOnConfirm"/>).
    /// <para>Ölçü ve renkler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.inspect</c>, <c>pips</c>); sabit yerler ve fontlar prefab'da, aynı
    /// değerlerde. Yalnız <see cref="RaidInspectorModel"/>'i gösterir; kuralı bilmez.</para>
    /// </summary>
    public sealed class RaidInspectCardView : MonoBehaviour
    {
        const string Key = "hud.ek5.inspect.", Ink = "hud.ek5.ink.";

        [SerializeField] SteelPanelGraphic panel;
        [Tooltip("Resmin arkasında, çizginin renginde yumuşak ışık.")]
        [SerializeField] SteelPlateGraphic glow;
        [SerializeField] Image picture;
        [SerializeField] RaidThumbLibrary thumbs;
        [SerializeField] TMP_Text title;
        [SerializeField] SteelPartGraphic[] pips = System.Array.Empty<SteelPartGraphic>();
        [SerializeField] Image shield;
        [Header("Yazı satırları (yukarıdan aşağı)")]
        [SerializeField] TMP_Text[] rows = System.Array.Empty<TMP_Text>();
        [Tooltip("Satırdaki → (\"Ateş → Agnes\"): her satırın çocuğu, yazıdaki yerine konur.")]
        [SerializeField] Image[] rowArrows = System.Array.Empty<Image>();
        [Tooltip("İlk satırın sonunda eksi can (−1).")]
        [SerializeField] TMP_Text damage;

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
            panel.Strip = model.Rule.HasValue ? SteelPanelGraphic.StripKind.Rule : model.Tone switch
            {
                RaidInspectTone.Ai => SteelPanelGraphic.StripKind.Alert, RaidInspectTone.Own or RaidInspectTone.Station => SteelPanelGraphic.StripKind.Team, _ => SteelPanelGraphic.StripKind.Neutral,
            };
            if (model.Rule.HasValue) panel.StripColor = model.Rule.Value;
            float x = Picture(t, model);
            Head(t, model, x);
            int lines = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                bool on = i < model.Rows.Length;
                rows[i].gameObject.SetActive(on);
                if (on) lines += Row(t, rows[i], rowArrows[i], model.Rows[i], i == 0, lines, x);
                else rowArrows[i].gameObject.SetActive(false);
            }
            damage.gameObject.SetActive(model.Rows.Length > 0 && !string.IsNullOrEmpty(model.Rows[0].Value));
            if (damage.gameObject.activeSelf)
            {
                damage.text = model.Rows[0].Value; t.steelText.Paint(damage, t.Get(Key + "damage.ink"));
                var first = rows[0].rectTransform.anchoredPosition;
                damage.rectTransform.anchoredPosition = new Vector2(first.x + rows[0].GetPreferredValues(rows[0].text).x + t.Number(Key + "damage.gapPx"), first.y);
            }
            panel.rectTransform.sizeDelta = new Vector2(t.Number(Key + "widthPx"), t.Number(Key + "heightPx") + Mathf.Max(0, lines - rows.Length) * t.Number(Key + "stepPx"));
        }

        /// <summary>Küçük resim ve ışığı; yazıların başladığı yeri döndürür.</summary>
        float Picture(RaidTheme t, RaidInspectorModel model)
        {
            var found = thumbs != null ? thumbs.Find(model.Thumb) : null;
            picture.gameObject.SetActive(found != null); glow.gameObject.SetActive(found != null);
            picture.sprite = found;
            if (found == null) return t.Number(Key + "bareXPx");
            var light = panel.Line(t); light.a = t.Number(Key + "picture.glowAlpha");
            glow.SetGlow(light, t.Number(Key + "picture.glowPx"));
            return t.Number(Key + "textXPx");
        }

        /// <summary>Ad ve sağında can kareleri; canı olmayan karede kare yok.</summary>
        void Head(RaidTheme t, RaidInspectorModel model, float x)
        {
            float size = t.Number(Key + "pips.sizePx"), gap = t.Number("hud.ek5.pips.gapPx"), next = t.Number(Key + "pips.nextPx");
            int max = Mathf.Min(Mathf.Max(0, model.Max), pips.Length);
            float squares = max > 0 ? next + max * (size + gap) - gap + (model.Armored ? 2 * gap + shield.rectTransform.sizeDelta.x : 0) : 0;
            title.text = model.Title; t.steelText.Paint(title, model.RuleTitle ?? t.Get(Ink + "ink"));
            float wide = RaidPersonCardView.Fit(title, t.Number(Key + "title.font[2]"), t.Number(Key + "widthPx") - t.Number(Key + "rightPx") - x - squares);
            title.rectTransform.anchoredPosition = new Vector2(x, title.rectTransform.anchoredPosition.y);

            bool ours = model.Tone is RaidInspectTone.Own or RaidInspectTone.Station;
            int left = model.HpAfter >= 0 ? Mathf.Min(model.HpAfter, model.Hp) : model.Hp;
            float at = x + wide + next;
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i].gameObject.SetActive(i < max);
                if (i >= max) continue;
                pips[i].Kind = i >= model.Hp ? SteelPartGraphic.PartKind.PipLost : i >= left ? SteelPartGraphic.PartKind.PipGoing : ours ? SteelPartGraphic.PartKind.Pip : SteelPartGraphic.PartKind.PipAi;
                pips[i].rectTransform.anchoredPosition = new Vector2(at + i * (size + gap), pips[i].rectTransform.anchoredPosition.y);
            }
            shield.gameObject.SetActive(max > 0 && model.Armored); shield.color = t.Get("hud.ek5.pips.shield");
            shield.rectTransform.anchoredPosition = new Vector2(at + max * (size + gap) + gap, shield.rectTransform.anchoredPosition.y);
        }

        /// <summary>Yazı satırı, kartın <paramref name="line"/>. satırından başlar; sardığı satır sayısını döndürür.</summary>
        static int Row(RaidTheme t, TMP_Text text, Image arrow, RaidCardRow row, bool first, int line, float x)
        {
            float step = t.Number(Key + "stepPx"), full = t.Number(Key + "row.font[2]"), least = t.Number(Key + "row.minFontPx");
            float room = t.Number(Key + "widthPx") - t.Number(Key + "rightPx") - x - (string.IsNullOrEmpty(row.Value) ? 0 : t.Number(Key + "damage.roomPx"));
            string s = string.IsNullOrEmpty(row.Detail) ? row.Text : Loc.F("{0} · {1}", row.Text, row.Detail);
            t.steelText.Paint(text, t.Get(Ink + (first ? "ink2" : "mute")));
            int at = s.IndexOf('→');
            string body = at < 0 ? s : s.Substring(0, at) + ArrowGap + s.Substring(at + 1);
            text.text = body; text.textWrappingMode = TextWrappingModes.NoWrap;
            RaidPersonCardView.Fit(text, full, room);
            bool wraps = text.fontSize < least;
            if (wraps) { text.fontSize = least; text.textWrappingMode = TextWrappingModes.Normal; }
            string head = "<line-height=" + step.ToString(System.Globalization.CultureInfo.InvariantCulture) + ">";
            text.text = head + body;
            text.rectTransform.sizeDelta = new Vector2(room, text.rectTransform.sizeDelta.y);
            text.rectTransform.anchoredPosition = new Vector2(x, -(t.Number(Key + "row.baselinePx") + line * step));
            arrow.gameObject.SetActive(at >= 0);
            if (at >= 0) Arrow(t, text, arrow, head.Length + at + ArrowGap.Length);
            // Satır adımı yazının kendi boyundan büyük: n satırın boyu (n − 1) × adım + bir yazı boyu
            return wraps ? Mathf.Max(1, Mathf.CeilToInt(text.GetPreferredValues(text.text, room, float.PositiveInfinity).y / step)) : 1;
        }

        /// <summary>Yazıda okun yeri: bir em boşluk. Libre Franklin'de → yok, yedeği (DejaVu) tasarımın ince okunun üç katı mürekkeple çizilir (Ek5-E6b).</summary>
        const string ArrowGap = "<space=1em>";

        /// <summary>Ok dokusu boşluğun başına konur; boşluk <paramref name="after"/>. dizgi karakterinin hemen solundadır.</summary>
        static void Arrow(RaidTheme t, TMP_Text text, Image arrow, int after)
        {
            text.ForceMeshUpdate();
            var info = text.textInfo; int i = 0;
            while (i < info.characterCount - 1 && info.characterInfo[i].index < after) i++;
            // Ölçüler satırın tam boyunda; küçülen satırda yazıyla küçülür. Yazının yerel ekseni: y yukarı, 0 kutunun solunda
            float k = text.fontSize / t.Number(Key + "row.font[2]"); const string A = Key + "icons.rowArrow.";
            arrow.color = text.color;
            arrow.rectTransform.sizeDelta = k * new Vector2(t.Number(A + "sizePx[0]"), t.Number(A + "sizePx[1]"));
            arrow.rectTransform.localPosition = new Vector3(Mathf.Round(info.characterInfo[i].origin - text.fontSize) + k * t.Number(A + "atPx[0]"), info.characterInfo[i].baseLine - k * t.Number(A + "atPx[1]"), 0);
        }
    }
}
