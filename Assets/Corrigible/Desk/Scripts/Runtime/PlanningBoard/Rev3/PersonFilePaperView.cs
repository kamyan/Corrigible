using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// KİŞİ DOSYASI'nın panodaki kâğıdı (Ek 5 · Ek5-F7; kaynak/three/k4v8.js): seçili kişinin adı, mesleği, eğik fotoğrafı, damgası ve en çok dört
    /// satırı. Satırlar (<see cref="FolderData.PaperRows"/>) tek satırdır ve yukarıdan dolar: olmayan satırın yerine altındaki geçer. Değeri null olan
    /// satır ustalıktır: adlar ve üçer kutu (<see cref="FolderData.Skills"/>). Seçim yokken yalnız "— kart seç —".
    /// <para>Kısıt, olay notu, iz ayrıntısı ve kabul vardiyası okuma pozundaki tam dosyadadır (<see cref="PersonDossierFace"/>); tıklamayı
    /// <see cref="PersonFolderView"/>'in kapalı dosya çarpıştırıcısı alır. Ölçüler token <c>board.k4v8.px.folder</c> ve <c>type.folder*</c>.
    /// Saf sunum: veri anlık görüntüden çevrilmiş gelir, komut yazmaz, çalışma anında nesne yaratmaz.</para>
    /// </summary>
    public sealed class PersonFilePaperView : MonoBehaviour
    {
        /// <summary>Ustalığın en üst basamağı; kutu sayısı.</summary>
        public const int SkillTiers = 3;

        /// <summary>Ustalık satırının bir parçası: ad, üç kutu ve önündeki "·".</summary>
        [Serializable]
        public sealed class SkillSlot
        {
            public TMP_Text dot, name;
            public MeshFilter boxes;
        }

        [SerializeField] TMP_Text nameText, jobText, hintText;
        [Tooltip("Satırlar, yukarıdan aşağı; yerleri sahnede sabit.")]
        [SerializeField] TMP_Text[] labels = new TMP_Text[0], values = new TMP_Text[0];
        [SerializeField] SkillSlot[] skills = new SkillSlot[0];
        [Tooltip("Üç kutunun mesh'leri: bir, iki, üç dolu.")]
        [SerializeField] Mesh[] skillBoxes = new Mesh[SkillTiers];
        [Tooltip("Fotoğraf: gölge, beyaz pay ve portre; seçim yokken kapalı.")]
        [SerializeField] GameObject photo;
        [SerializeField] MeshRenderer portrait;
        [SerializeField] PortraitLibrary portraits;
        [SerializeField] GameObject stamp;
        [SerializeField] TMP_Text stampText;

        const string Px = "board.k4v8.px.folder.", Type = "board.k4v8.type.folder";
        static readonly int PrintId = Shader.PropertyToID("_DetailAlbedoMap");
        static MaterialPropertyBlock printBlock;

        FolderData bound;
        string boundHint;
        bool boundOnce;
        string portraitKey;

        public TMP_Text NameText => nameText;
        public TMP_Text JobText => jobText;
        public TMP_Text HintText => hintText;
        public IReadOnlyList<TMP_Text> Labels => labels;
        public IReadOnlyList<TMP_Text> Values => values;
        public IReadOnlyList<SkillSlot> Skills => skills;
        public GameObject Photo => photo;
        public MeshRenderer Portrait => portrait;
        public GameObject Stamp => stamp;
        public TMP_Text StampText => stampText;

        static float N(string key, float fallback) => BoardViewUtil.Num(key, fallback);

        /// <summary>Kâğıdı seçili kişinin dosyasıyla yazar (<paramref name="d"/> null: seçim yok, <paramref name="hint"/> yazılır). Aynıysa yazmaz.</summary>
        public void Bind(FolderData d, string hint)
        {
            if (boundOnce && ReferenceEquals(d, bound) && hint == boundHint) return;
            boundOnce = true;
            bound = d;
            boundHint = hint;
            BoardViewUtil.SetText(hintText, d == null ? hint : "");
            BoardViewUtil.SetText(nameText, d?.Name);
            BoardViewUtil.SetText(jobText, d?.Profession);
            BindPortrait(d == null ? null : string.IsNullOrEmpty(d.PortraitKey) ? d.Name : d.PortraitKey);
            BindStamp(d?.Stamp);
            BindRows(d);
        }

        /// <summary>Kişi fişindeki baskı, kendi ölçüsünde (malzeme ortak, doku özellik bloğunda).</summary>
        void BindPortrait(string key)
        {
            bool on = !string.IsNullOrEmpty(key) && portraits != null && portrait != null;
            Show(photo, on);
            if (!on || key == portraitKey) return;
            portraitKey = key;
            var print = portraits.PrintFor(key);
            if (print == null) return;
            printBlock ??= new MaterialPropertyBlock();
            portrait.GetPropertyBlock(printBlock);   // ışık yeri BoardPaper'ın
            printBlock.SetTexture(PrintId, print);
            portrait.SetPropertyBlock(printBlock);
        }

        /// <summary>Damganın sözcüğü tasarımın puntosunda; kutusuna sığmayan sözcük küçülür.</summary>
        void BindStamp(string word)
        {
            bool on = !string.IsNullOrEmpty(word);
            Show(stamp, on);
            if (!on || stampText == null) return;
            float em = N(Type + "Stamp.em", 15), room = N(Px + "stamp[2]", 150) - 2 * N(Type + "Stamp.pad", 6);
            float wide = OrderSlotPaper.Advance(word, stampText.font);
            stampText.fontSize = PersonCardLayout.FontSize(wide * em > room ? room / wide : em);
            BoardViewUtil.SetText(stampText, word);
        }

        void BindRows(FolderData d)
        {
            int mastery = -1;
            for (int i = 0; i < labels.Length; i++)
            {
                bool on = d != null && i < d.PaperRows.Count;
                BoardViewUtil.SetText(labels[i], on ? d.PaperRows[i].Label : "");
                BoardViewUtil.SetText(values[i], on ? d.PaperRows[i].Value : "");
                if (on && d.PaperRows[i].Value == null) mastery = i;
            }
            BindSkills(mastery < 0 ? null : d.Skills, mastery);
        }

        /// <summary>
        /// Ustalıklar yan yana, "·" ile ayrılır (tuvalin adımlarıyla). Kâğıdın payına sığmayan ustalık <c>skill.lineStep</c> aşağıdaki satıra geçer,
        /// başına "·" gelmez (Ek5-V270); punto küçülmez, ad kısalmaz.
        /// </summary>
        void BindSkills(IReadOnlyList<FolderSkill> list, int row)
        {
            float left = N(Px + "valueX", 1460), right = N(Px + "skill.right", 1696), y = N(Px + "rowY[" + row + "]", 0);
            float gap = N(Px + "skill.gap", 6), block = N(Px + "skill.block", 33), lead = N(Px + "skill.dotLead", 6), trail = N(Px + "skill.dotTrail", 14);
            float boxes = (SkillTiers - 1) * N(Px + "skill.boxStep", 11) + N(Px + "skill.box", 9), x = left;
            for (int i = 0; i < skills.Length; i++)
            {
                var slot = skills[i];
                bool on = list != null && i < list.Count;
                Show(slot.boxes.gameObject, on);
                float name = WriteAdvance(slot.name, on ? list[i].Name : "");
                bool dot = on && x > left;
                float dotWide = WriteAdvance(slot.dot, dot ? "·" : "") + trail;
                if (on)
                {
                    if (dot && x + dotWide + name + gap + boxes > right)
                    {
                        x = left;
                        y += N(Px + "skill.lineStep", 24);
                        dot = false;
                    }
                    if (dot)
                    {
                        Put(slot.dot.transform, x + lead, y);
                        x += dotWide;
                    }
                    Put(slot.name.transform, x, y);
                    x += name + gap;
                    Put(slot.boxes.transform, x, y);
                    x += block;
                    slot.boxes.sharedMesh = skillBoxes[Mathf.Clamp(list[i].Tier, 1, SkillTiers) - 1];
                }
                if (!dot) BoardViewUtil.SetText(slot.dot, "");
            }
        }

        /// <summary>Yazar ve yazının ilerlemesini verir (px; harf çiftleri dahil, tuvalin <c>measureText</c>'i).</summary>
        static float WriteAdvance(TMP_Text t, string value)
        {
            BoardViewUtil.SetText(t, value);
            if (string.IsNullOrEmpty(value)) return 0;
            t.ForceMeshUpdate(true);
            var info = t.textInfo;
            return (info.characterInfo[info.characterCount - 1].xAdvance - info.characterInfo[0].origin) / PersonCardLayout.Metre;
        }

        /// <summary>Tasarım pikselindeki yere koyar (taban), derinliği sahnedeki.</summary>
        static void Put(Transform t, float x, float y)
        {
            var at = BoardLayout.MmToLocal(BoardLayout.PxToMm(new Vector2(x, y)), t.localPosition.z);
            if (t is RectTransform r) r.anchoredPosition3D = at;
            else t.localPosition = at;
        }

        static void Show(GameObject o, bool on)
        {
            if (o != null && o.activeSelf != on) o.SetActive(on);
        }
    }
}
