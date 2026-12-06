using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Görev fişi ve raporda aynı kişinin kimliği, değerleri ve üç eşya yuvası. Ek 4 · E3 4d (tasarım K23): görev fişindeki örnekler
    /// <see cref="inlineProfession"/> ile "ad · meslek" tek satırda (ad sığmazsa üç noktayla kısalır, tam ad üzerine gelmede), rol renkli
    /// disk ve sağa dayalı iki satır (<see cref="SlipLine"/>: "CAN 3/4", "HAR 2 · GÜÇ 1"). Kadro raporundaki örnekler (alanlar boş) eskisi
    /// gibi.
    /// </summary>
    public sealed class FieldMemberFace : MonoBehaviour
    {
        [SerializeField] TMP_Text personName, profession, stats, equipment, letter, status;
        [Tooltip("Ek 4 · E3 4d: meslek adın hemen sağında (\" · meslek\"); kapalıysa ayrı alan.")]
        [SerializeField] bool inlineProfession;
        [Tooltip("Ek 4 · E3 4d: rol diski (rengi role göre) ve sağa dayalı iki satır (CAN; HAR · GÜÇ).")]
        [SerializeField] Image disc;
        [SerializeField] TMP_Text hpLine, moveLine;
        [SerializeField] TMP_Text[] slots = Array.Empty<TMP_Text>();
        [SerializeField] Image[] slotFrames = Array.Empty<Image>(), health = Array.Empty<Image>();
        [SerializeField] Sprite occupiedFrame, emptyFrame;
        [SerializeField] Button select;
        [SerializeField] UiHoverTarget hover;
        string personId;
        public event Action<string> Clicked;
        void Awake()
        {
            if (select) { DeskUi.NoNavigation(select); select.onClick.AddListener(() => { if (!string.IsNullOrEmpty(personId)) Clicked?.Invoke(personId); }); }
        }
        public void Bind(string id, string name, string job, string values, string gear, string[] items, int hp, int maxHp, string hint, string role = null, string state = null, bool good = true)
        {
            personId = id;
            if (letter) letter.text = role ?? "";
            if (status) { status.text = state ?? ""; status.color = SiginakTheme.Active.ColorOf(good ? "stamp.teamReady" : "status.threat"); }
            if (personName) personName.text = name ?? "—";
            if (profession) profession.text = inlineProfession && !string.IsNullOrEmpty(job) ? Corrigible.Core.Loc.F("{0} · {1}", "", job) : job ?? "";
            if (stats) stats.text = values ?? "";
            if (equipment) equipment.text = string.IsNullOrEmpty(gear) ? "—" : gear;
            for (int i = 0; i < slots.Length; i++)
            {
                bool filled = items != null && i < items.Length && !string.IsNullOrEmpty(items[i]);
                slots[i].text = filled ? items[i] : "—";
                if (i < slotFrames.Length && slotFrames[i]) { slotFrames[i].sprite = filled ? occupiedFrame : emptyFrame; slotFrames[i].fillCenter = false; }
            }
            for (int i = 0; i < health.Length; i++) { health[i].gameObject.SetActive(i < maxHp); health[i].color = i < hp ? SiginakTheme.Active.ColorOf("ink") : SiginakTheme.Active.ColorOf("ink3"); }
            if (hover) { hover.Title = name; hover.Line = hint; }
            if (select) select.interactable = !string.IsNullOrEmpty(id);
            if (inlineProfession) LayoutNameLine();
        }

        /// <summary>
        /// Ek 4 · E3 4d: görev fişinin sağ sütunu ("CAN 3/4" canı eksikse <paramref name="hpColor"/>; altında "HAR 2 · GÜÇ 1") ve rol
        /// diskinin rengi. Satır düzeni değerlerin genişliğine göre yeniden kurulur.
        /// </summary>
        public void SlipLine(string hp, string move, Color discColor, Color letterColor, Color hpColor)
        {
            if (hpLine) { hpLine.text = hp ?? ""; hpLine.color = hpColor; }
            if (moveLine) { moveLine.gameObject.SetActive(!string.IsNullOrEmpty(move)); moveLine.text = move ?? ""; }
            if (disc) disc.color = discColor;
            if (letter) letter.color = letterColor;
            if (stats) stats.gameObject.SetActive(hpLine == null);
            if (inlineProfession) LayoutNameLine();
        }

        /// <summary>Ad ve meslek aynı satırda: meslek adın bittiği yerde; ikisi sağ sütunun 8 px soluna sığmazsa ad üç noktayla kısalır.</summary>
        void LayoutNameLine()
        {
            if (!personName || !profession) return;
            var row = (RectTransform)transform;
            var nr = personName.rectTransform;
            float x0 = nr.anchoredPosition.x, right = row.rect.width;
            foreach (var r in new[] { hpLine, moveLine })
                if (r && r.gameObject.activeSelf && !string.IsNullOrEmpty(r.text))
                    right = Mathf.Min(right, row.rect.width + r.rectTransform.anchoredPosition.x - r.GetPreferredValues(r.text).x - 8);
            float job = string.IsNullOrEmpty(profession.text) ? 0 : profession.GetPreferredValues(profession.text).x;
            float name = Mathf.Max(0, Mathf.Min(personName.GetPreferredValues(personName.text).x + 1, right - x0 - job));
            personName.textWrappingMode = TextWrappingModes.NoWrap;
            personName.overflowMode = TextOverflowModes.Ellipsis;
            nr.anchorMin = nr.anchorMax = nr.pivot = new Vector2(0, 1);
            nr.sizeDelta = new Vector2(name, nr.sizeDelta.y);
            var pr = profession.rectTransform;
            pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0, 1);
            pr.anchoredPosition = new Vector2(x0 + name, nr.anchoredPosition.y + profession.font.faceInfo.ascentLine / profession.font.faceInfo.pointSize * profession.fontSize
                - personName.font.faceInfo.ascentLine / personName.font.faceInfo.pointSize * personName.fontSize);
            pr.sizeDelta = new Vector2(job + 2, pr.sizeDelta.y);
            profession.textWrappingMode = TextWrappingModes.NoWrap;
        }
    }
}
