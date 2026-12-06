using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Corrigible.Desk
{
    /// <summary>
    /// KAYIPLAR (D5): kapalı ikinci bir <c>PersonFolder</c> örneği; kayıp yoksa görünmez. Tıklayınca (sunucu <see cref="Open"/> der) dosya
    /// gibi okuma pozuna gelip açılır, sağ sayfada ad ve "Kayıp · V.nnn" listesi. Ölen kişinin kartı pano görünürken bu klasöre gider
    /// (<see cref="SlotWorld"/>), sonra havuza döner.
    /// <para>
    /// Ek 4 · E3 11.11 (k4.md §4.10, tasarım K4): dinlenmedeki görünüş manila klasördür (<see cref="face"/>: arka kapak, ön cep, etiket
    /// "KAYIPLAR / vardiya kayıpları / n kişi", çapraz yas bandı ve kayıp başına bir sekme: ad + meslek, siyah yas köşesi). Model
    /// (<see cref="body"/>) dinlenmede gizlidir; tıklanınca klasörün ortasından okuma pozuna çıkar, kapanınca geri iner ve gizlenir (11b'nin kişi
    /// dosyası gibi; <see cref="root"/> modelin kendisidir, klasör yerinde kalır). <see cref="face"/> bağlı değilse eski davranış (zarf şeridi).
    /// </para>
    /// </summary>
    public sealed class LostEnvelopeView : MonoBehaviour, IHoverSource, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerClickHandler
    {
        [Header("Model (PersonFolder)")]
        [Tooltip("Okuma pozuna giden kök (boşsa bu nesne).")]
        [SerializeField] Transform root;
        [SerializeField] PartDriver cover;
        [Tooltip("Pano modelinin kökü: okuma pozu (personFile.readPose) bu çerçevededir.")]
        [SerializeField] Transform frame;
        [Tooltip("Kayıp yokken gizlenen görsel kök (model gövdesi; bu bileşenin nesnesi olmamalı).")]
        [SerializeField] GameObject body;

        [Header("Kapak ve liste")]
        [Tooltip("Görünen şeritteki dikey yazı (\"KAYIPLAR · n\"; dinamik).")]
        [SerializeField] TMP_Text coverText;
        [Tooltip("Kapalı zarfın tıklama çarpıştırıcısı (bu nesnenin çocuğu, DeskTarget'sız).")]
        [SerializeField] Collider hit;
        [SerializeField] HoverTag hoverTag;
        [Tooltip("Liste sayfası (TXT_PageR yüzeyindeki dünya tuvali, 1 birim = 1 mm).")]
        [SerializeField] RectTransform page;
        [Tooltip("Sol sayfa (kapağın içi) başlığı; boşsa yok.")]
        [SerializeField] TMP_Text pageTitle;
        [Tooltip("Satır şablonu (TextMeshProUGUI, pasif, raycastTarget kapalı).")]
        [SerializeField] TMP_Text rowTemplate;
        [Tooltip("Ölen kartın gittiği nokta, kökün (root; boşsa bu nesne) yerelinde (Ek 4 · E3 11.11: klasörün cebi).")]
        [SerializeField] Vector3 slotLocal = new Vector3(0.105f, 0.09f, -0.003f);

        [Header("Ek 4 · E3 11.11: klasör yüzü (tasarım K4)")]
        [Tooltip("Dinlenmedeki görünüş: manila klasör, etiket, yas bandı ve sekmeler (kayıp varken etkin). Bağlıysa model (body) dinlenmede gizli.")]
        [SerializeField] GameObject face;
        [Tooltip("Etiketin sayı satırı (\"{0} kişi\"; dinamik).")]
        [SerializeField] TMP_Text countText;
        [Tooltip("Kayıp sekmelerinin kökleri (yerel köken kartın sol üst köşesi), soldan sağa; en çok bu kadar kayıp sekme alır.")]
        [SerializeField] Transform[] tabs = new Transform[0];
        [Tooltip("Sekmelerin ad ve meslek yazıları (tabs ile aynı sırada).")]
        [SerializeField] TMP_Text[] tabNames = new TMP_Text[0], tabJobs = new TMP_Text[0];

        FolderMotion motion;
        PageRows rows;
        bool open, interactive = true, hovered, shown = true;
        string coverLine;
        GameObject pressGo;

        public event Action Clicked;
        public bool IsOpen => open;
        public bool Visible => shown;
        /// <summary>Kapalı zarfın çarpıştırıcısı.</summary>
        public Collider Hit => hit;
        public HoverTag Tag { get => hoverTag; set => hoverTag = value; }
        public string HoverTitle => string.IsNullOrEmpty(coverLine) ? null : coverLine;
        public string Line => null;

        /// <summary>Ölen kişinin kartının zarfa girdiği nokta (dünya).</summary>
        public Vector3 SlotWorld => (root != null ? root : transform).TransformPoint(slotLocal);

        static Color Ink => BoardViewUtil.Col("ink", new Color32(0x1E, 0x1B, 0x16, 0xFF));
        static Color Mute => new Color32(0x5F, 0x57, 0x4A, 0xFF);

        void Awake()
        {
            EnsureMotion();
            if (rowTemplate != null) rowTemplate.gameObject.SetActive(false);
            SetPageActive(false);
            SetModelVisible(false);
            UpdateCollider();
        }

        /// <summary>Klasör yüzü bağlı mı (Ek 4 · E3 11.11): bağlıysa model dinlenmede gizlidir.</summary>
        public bool HasFace => face != null;
        /// <summary>Model (body) görünür mü.</summary>
        public bool ModelVisible => body == null || body.activeSelf;
        public GameObject Face => face;
        public IReadOnlyList<Transform> Tabs => tabs;

        /// <summary>Modelin görünürlüğü: yüz bağlıysa yalnız kayıp varken ve açıkken ya da hareket sürerken; değilse kayıp varken.</summary>
        void SetModelVisible(bool moving)
        {
            bool want = shown && (face == null || open || moving);
            if (body != null && body != gameObject && body.activeSelf != want) body.SetActive(want);
        }

        void EnsureMotion()
        {
            if (motion != null) return;
            motion = new FolderMotion(root != null ? root : transform, cover, frame);
            if (page != null && rowTemplate != null) rows = new PageRows(page, rowTemplate);
        }

        /// <summary>Şeridin yazısı ("KAYIPLAR · 2"); boşsa zarf gizlenir (açıksa anında kapanır).</summary>
        public void SetCover(string text)
        {
            coverLine = text;
            BoardViewUtil.SetText(coverText, text);
            BoardViewUtil.SetText(pageTitle, text);
            bool want = !string.IsNullOrEmpty(text);
            if (want == shown) return;
            shown = want;
            if (!want && open) Close();
            SetModelVisible(motion != null && motion.Moving);
            if (face != null && face.activeSelf != want) face.SetActive(want);
            // Ek 4 · E3 11.11: klasör yüzü bağlıyken modelin dikey şerit yazısı kapalı kalır (etiket ve sayfa başlığı taşır)
            if (face == null && coverText != null && coverText.gameObject.activeSelf != want) coverText.gameObject.SetActive(want);
            if (!want) EndHover();
            UpdateCollider();
        }

        /// <summary>
        /// Ek 4 · E3 11.11: klasörün sekmeleri ve sayı satırı. Kayıp başına bir sekme (ad, <paramref name="jobOf"/>'un verdiği meslek; yoksa boş),
        /// en çok <c>tabs.Length</c>; iki sekme yan yana (<c>board.k4.lost.tab.stepMm</c>), çoğu sağa doğru üst üste kayar (sonraki öndedir).
        /// Sayı satırı "{0} kişi" (tek kişide "1 kişi"; İngilizcede tekil). Yüz bağlı değilse yalnız sayı yazılır.
        /// </summary>
        public void BindLost(IReadOnlyList<LostEntry> list, Func<string, string> jobOf)
        {
            int count = list != null ? list.Count : 0;
            BoardViewUtil.SetText(countText, count > 0 ? CountLine(count) : string.Empty);
            if (tabs == null) return;
            float w = BoardViewUtil.Num("board.k4.lost.tab.sizeMm[0]", 84f);
            float left = BoardViewUtil.Num("board.k4.lost.tab.leftMm", 863.6f), right = BoardViewUtil.Num("board.k4.lost.tab.rightMm", 1042.2f);
            float top = BoardViewUtil.Num("board.k4.lost.tab.topMm", 627.6f), step = BoardViewUtil.Num("board.k4.lost.tab.stepMm", 92f);
            float z = BoardViewUtil.Num("board.k4.lost.z.tab", -0.0148f), dz = BoardViewUtil.Num("board.k4.lost.z.tabStep", -0.0002f);
            int n = Mathf.Min(count, tabs.Length);
            if (n > 1) step = Mathf.Min(step, (right - w - left) / (n - 1));
            for (int i = 0; i < tabs.Length; i++)
            {
                var tab = tabs[i];
                if (tab == null) continue;
                bool on = i < n;
                if (tab.gameObject.activeSelf != on) tab.gameObject.SetActive(on);
                if (!on) continue;
                var e = list[i];
                var local = BoardLayout.MmToLocal(new Vector2(left + i * step, top), z + i * dz);
                var world = frame != null ? frame.TransformPoint(local) : local;
                var parent = tab.parent;
                var p = parent != null ? parent.InverseTransformPoint(world) : world;
                if ((tab.localPosition - p).sqrMagnitude > 1e-12f) tab.localPosition = p;
                if (i < tabNames.Length) BoardViewUtil.SetText(tabNames[i], e != null ? e.Name : string.Empty);
                if (i < tabJobs.Length) BoardViewUtil.SetText(tabJobs[i], e != null && jobOf != null ? jobOf(e.Id) ?? string.Empty : string.Empty);
            }
        }

        /// <summary>Etiketin sayı satırı: "{0} kişi" (tek kişide ayrı satır "1 kişi"; EN "1 person", BOŞTA bandının kalıbı).</summary>
        public static string CountLine(int count) =>
            count == 1 ? Corrigible.Core.Loc.T("1 kişi") : Corrigible.Core.Loc.F("{0} kişi", count);

        /// <summary>Listeyi kurar ve zarfı açar; açıksa yalnız listeyi yeniler.</summary>
        public void Open(IReadOnlyList<LostEntry> list)
        {
            if (!shown) return;
            EnsureMotion();
            if (body != null && body != gameObject && !body.activeSelf) body.SetActive(true);   // Ek 4 · E3 11.11: model klasörün ortasından çıkar
            SetPageActive(true);
            Build(list);
            if (open) return;
            open = true;
            EndHover();
            motion.SetOpen(true);
            UpdateCollider();
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            EnsureMotion();
            motion.SetOpen(false);
            UpdateCollider();
        }

        /// <summary>K4'e varınca açık; başka pozlarda çarpıştırıcı kapalı.</summary>
        public void SetInteractive(bool on)
        {
            interactive = on;
            if (!on) EndHover();
            UpdateCollider();
        }

        void UpdateCollider()
        {
            if (hit != null) hit.enabled = interactive && shown && !open;
            // Liste sayfasının yüzeyleri yalnız açıkken (bkz. PersonFolderView.UpdateColliders)
            pageSurfaces ??= OtherColliders();
            foreach (var c in pageSurfaces) if (c != null) c.enabled = interactive && open;
        }

        Collider[] pageSurfaces;

        Collider[] OtherColliders()
        {
            var list = new System.Collections.Generic.List<Collider>();
            foreach (var c in GetComponentsInChildren<Collider>(true)) if (c != hit) list.Add(c);
            return list.ToArray();
        }

        void SetPageActive(bool on)
        {
            if (page != null && page.gameObject.activeSelf != on) page.gameObject.SetActive(on);
        }

        void Build(IReadOnlyList<LostEntry> list)
        {
            if (rows == null) return;
            float margin = BoardViewUtil.Num("personFile.page.marginMm", 8f);
            float bodyMm = BoardViewUtil.Num("personFile.page.bodyMm", 4.2f);
            float lineMm = BoardViewUtil.Num("personFile.page.labelMm2", 3.2f);
            float gap = BoardViewUtil.Num("personFile.page.gapMm", 1.4f);
            var desk = DeskTheme.Active;
            var fBold = desk != null ? desk.Font(DeskFont.LfBold) : null;
            var fMono = desk != null ? desk.Font(DeskFont.CpBold) : null;
            float width = rows.Width - 2 * margin, limit = rows.Height - margin;
            rows.Begin(margin);
            if (list != null)
                for (int i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    if (e == null) continue;
                    float h = rows.Put(e.Name, margin, width, bodyMm, Ink, fBold, FontStyles.Normal, false, limit);
                    if (h < 0f) break;
                    rows.Advance(h + 0.4f);
                    h = rows.Put(e.Line, margin, width, lineMm, Mute, fMono, FontStyles.Normal, true, limit);
                    if (h < 0f) break;
                    rows.Advance(h + gap * 2f);
                }
            rows.End();
        }

        // ------------------------------------------------------------------ işaretçi

        static bool Blocked => DeskTarget.Blocked != null && DeskTarget.Blocked();

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!interactive || open || !shown || Blocked) return;
            hovered = true;
            if (hoverTag != null) hoverTag.Show(this);
        }

        public void OnPointerExit(PointerEventData eventData) => EndHover();

        void EndHover()
        {
            if (!hovered) return;
            hovered = false;
            if (hoverTag != null) hoverTag.Hide(this);
        }

        public void OnPointerDown(PointerEventData eventData) => pressGo = eventData.pointerPressRaycast.gameObject;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || eventData.dragging || !interactive || open || !shown || Blocked) return;
            var go = eventData.pointerCurrentRaycast.gameObject;
            if (hit == null || go == null || go != pressGo || go != hit.gameObject) return;
            EndHover();
            Clicked?.Invoke();
        }

        void Update()
        {
            if (motion != null && motion.Tick(Time.unscaledDeltaTime) && !open) { SetPageActive(false); SetModelVisible(false); }
            if (hovered && (Blocked || !interactive || open)) EndHover();
        }

        void OnDisable() => EndHover();
    }
}
