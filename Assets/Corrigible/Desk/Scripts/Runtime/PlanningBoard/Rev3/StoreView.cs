using System;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Panonun DEPO'su: dört hammadde kartı <c>Mat_*</c> çapalarında (sırayla metal, devre, kumaş, kimyasal; havuzdan çıkmaz) ve depodaki eşyanın
    /// yığınları. Yalnız dolu yığınlar çizilir: önce kitler, sonra ekipman (<see cref="StackCard"/>, <see cref="BoardLayout.DepotStack"/>; Ek5-F8). Yığında
    /// en çok üç kart çizilir: en yenisi üstte ve en önde, alttakiler 0,9 mm sağ-aşağıda ve arkada; yığının sayısı üst kartın yüzünde ("×n",
    /// <see cref="BoardCardView.SetDepotStack"/>). <c>TXT_Count_i</c> sayaçları boş kalır (sahnede kapalı).
    /// Reddedilen hazırlamada hammadde kartının sayısı 0,2 s kırmızı yanar (<see cref="DenyFlash"/>). Yeni ürün TARİF kutusundan yığına 0,3 s'de kayar
    /// (<see cref="SlideIn"/>; Aşama 5 · R18d). Kartları <see cref="BoardView3D"/> verir; sürükleme denetleyicisinin tuttuğu kart için null gelir ve
    /// dokunulmaz.
    /// </summary>
    public sealed class StoreView : MonoBehaviour
    {
        [Tooltip("TXT_Count_0..3 (dört kit yığınının ×n etiketi; dinamik, DeskLocText yok).")]
        [SerializeField] TMP_Text[] counts = new TMP_Text[4];

        readonly BoardCardView[] lastMaterials = new BoardCardView[4];
        readonly bool[] materialPlaced = new bool[4];
        readonly TMP_Text[] flashText = new TMP_Text[4];
        readonly BoardCardView[] flashOwner = new BoardCardView[4];
        readonly Color[] flashBase = new Color[4];
        readonly Color[] flashColour = new Color[4];
        readonly float[] flashUntil = new float[4];
        readonly bool[] flashing = new bool[4];
        Color[] countBase;
        int flashCount;

        void Awake() => CaptureCountColours();

        // ------------------------------------------------------------------ Aşama 5 (R18d; PLAN §1.11)

        /// <summary>Depo sesleri (ürün kayışının "şık"ı); BoardView3D toplar.</summary>
        public event Action<BoardSound> Sound;

        /// <summary>Ürün kayışı bitti (kart yığının üst kart yerinde); BoardView3D <c>NewItemSlid</c>'i yayar.</summary>
        public event Action<BoardCardView> SlideFinished;

        /// <summary>Kayan kart (yoksa null).</summary>
        public BoardCardView Sliding => slideCard;

        BoardSnapshot lastLayout;
        BoardCardView slideCard;
        Vector3 slideFrom, slideTo;
        float slideElapsed, slideSeconds;

        /// <summary>
        /// Yeni ürün kartı TARİF kutusundan (<paramref name="fromLocal"/>, model yereli) yığının üst kart yerine (son
        /// <see cref="Layout"/>'taki yığını; bulunamazsa olduğu yerde kalır) <paramref name="seconds"/> saniyede ease-out kayar ve
        /// <see cref="BoardSound.ProductSlide"/> yayar ("şık"). Kayan karta <see cref="Layout"/> dokunmaz (BoardView3D onu vermez).
        /// </summary>
        public void SlideIn(BoardCardView card, Vector3 fromLocal, float seconds)
        {
            if (card == null) return;
            SlideIn(card, fromLocal, TopSlotOf(card.Id, out var to) ? to : fromLocal, seconds);
        }

        /// <summary>Kayış, hedefi açıkça verilerek (test ve yığını önceden bilen çağıran için).</summary>
        public void SlideIn(BoardCardView card, Vector3 fromLocal, Vector3 toLocal, float seconds)
        {
            if (card == null) return;
            if (slideCard != null && slideCard != card) FinishSlide();
            slideCard = card;
            slideFrom = fromLocal;
            slideTo = toLocal;
            slideElapsed = 0;
            slideSeconds = Mathf.Max(0, seconds);
            card.SetMagnetVisible(true);
            card.Place(fromLocal, 0);
            card.SetVisible(true);
            Sound?.Invoke(BoardSound.ProductSlide);
            if (slideSeconds <= 0) FinishSlide();
        }

        /// <summary>Süren kayışı keser (kart hedefinde biter, <see cref="SlideFinished"/> yayılmaz).</summary>
        public void CancelSlide()
        {
            if (slideCard == null) return;
            slideCard.Place(slideTo, 0);
            slideCard = null;
        }

        /// <summary>Kartın yığındaki yeri (son düzenin yığını; en yeni = üst kart). Yoksa false.</summary>
        public bool TopSlotOf(string itemId, out Vector3 local)
        {
            local = default;
            var s = lastLayout;
            if (s == null || string.IsNullOrEmpty(itemId)) return false;
            for (int row = 0; row < 2; row++)
            {
                var stacks = row == 0 ? s.Kits : s.Gear;
                for (int k = 0; k < stacks.Length; k++)
                {
                    var kit = stacks[k];
                    if (kit == null) continue;
                    int m = kit.TopIds.Count;
                    for (int d = 0; d < m; d++)
                    {
                        if (kit.TopIds[d] != itemId) continue;
                        int j = m - 1 - d;
                        local = BoardLayout.MmToLocal(StackCard(s, row, k, j), BoardLayout.CardZ(BoardLayout.KitLevel(j)));
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Dolu yığın mı (çizilecek kartı var).</summary>
        static bool Filled(KitStackData k) => k != null && k.TopIds.Count > 0;

        /// <summary>
        /// Yığının (satır 0 kitler, 1 ekipman; k türün dizini) sırası ve dolu yığın sayısı: önce dolu
        /// kitler <see cref="BoardLayout.KitKinds"/> sırasıyla, sonra dolu ekipman. Boş yığında −1.
        /// </summary>
        public static int StackOrder(BoardSnapshot s, int row, int k, out int filled)
        {
            filled = 0;
            int at = -1;
            if (s == null) return -1;
            for (int r = 0; r < 2; r++)
            {
                var stacks = r == 0 ? s.Kits : s.Gear;
                for (int i = 0; i < stacks.Length; i++)
                {
                    if (!Filled(stacks[i])) continue;
                    if (r == row && i == k) at = filled;
                    filled++;
                }
            }
            return at;
        }

        /// <summary>Yığının j. kartının (0 = üst) pano mm merkezi (<see cref="BoardLayout.DepotStackCard"/>).</summary>
        public static Vector2 StackCard(BoardSnapshot s, int row, int k, int j)
        {
            int c = StackOrder(s, row, k, out int n);
            if (c < 0) { c = 0; n = Mathf.Max(1, n); }
            return BoardLayout.DepotStackCard(c, n, j);
        }

        /// <summary>Kayışı ilerletir (Edit modda testler, Play'de <c>Update</c>).</summary>
        public void Advance(float dt)
        {
            if (slideCard == null) return;
            slideElapsed += Mathf.Max(0, dt);
            float t = slideSeconds > 0 ? Mathf.Clamp01(slideElapsed / slideSeconds) : 1f;
            slideCard.Place(Vector3.LerpUnclamped(slideFrom, slideTo, CardEasing.Evaluate(CardEase.EaseOut, t)), 0);
            if (t >= 1f) FinishSlide();
        }

        void FinishSlide()
        {
            var c = slideCard;
            if (c == null) return;
            slideCard = null;
            c.Place(slideTo, 0);
            SlideFinished?.Invoke(c);
        }

        void CaptureCountColours()
        {
            if (countBase != null || counts == null) return;
            countBase = new Color[counts.Length];
            for (int i = 0; i < counts.Length; i++) countBase[i] = counts[i] != null ? counts[i].color : Color.black;
        }

        /// <summary>
        /// Depoyu dizer. <paramref name="itemCard"/> kimlikten eşya kartını verir (yoksa ya da tutuluyorsa null);
        /// <paramref name="materialCards"/> dört stok kartı (tutulan null). Hammadde kartlarının verisini burası bağlar.
        /// </summary>
        public void Layout(BoardSnapshot s, Func<string, BoardCardView> itemCard, BoardCardView[] materialCards, bool animate)
        {
            if (s == null) return;
            lastLayout = s;
            CaptureCountColours();
            float settle = BoardViewUtil.Num("motion.board.itemTuckS", 0.15f);
            float matLevel = BoardLayout.MaterialLevel;

            int matCount = Mathf.Min(4, s.Materials.Length);
            for (int i = 0; i < matCount; i++)
            {
                var card = materialCards != null && i < materialCards.Length ? materialCards[i] : null;
                if (card == null) continue;
                lastMaterials[i] = card;
                if (s.Materials[i] != null) card.Bind(s.Materials[i]);
                card.SetMagnetVisible(false);
                var target = BoardLayout.MmToLocal(BoardLayout.Material(i), BoardLayout.CardZ(matLevel));
                BoardViewUtil.Pose(card, target, 0, animate && materialPlaced[i], settle, CardEase.EaseOut);
                card.SetVisible(true);
                materialPlaced[i] = true;
            }

            int kitCount = s.Kits.Length;
            for (int k = 0; k < kitCount; k++)
            {
                var kit = s.Kits[k];
                if (kit != null && itemCard != null) LayoutStack(s, 0, k, kit, itemCard, animate, settle);
                SetCount(k, null);
            }

            // Tesis aşama 9: ekipman yığınları, kitlerle aynı alanda
            for (int k = 0; k < s.Gear.Length; k++)
            {
                var gear = s.Gear[k];
                if (gear == null || itemCard == null) continue;
                LayoutStack(s, 1, k, gear, itemCard, animate, settle);
            }
        }

        /// <summary>Yığının kartları yerinde (0 = üst, en yeni, en önde); üst kartın yüzünde yığının sayısı.</summary>
        static void LayoutStack(BoardSnapshot s, int row, int k, KitStackData stack, Func<string, BoardCardView> itemCard, bool animate, float settle)
        {
            int m = stack.TopIds.Count;
            StackOrder(s, row, k, out int filled);
            for (int d = 0; d < m; d++)
            {
                var card = itemCard(stack.TopIds[d]);
                if (card == null) continue;
                int j = m - 1 - d;   // 0 = üst (en yeni) ve en önde
                var target = BoardLayout.MmToLocal(StackCard(s, row, k, j), BoardLayout.CardZ(BoardLayout.KitLevel(j)));
                card.SetMagnetVisible(true);
                card.SetDepotStack(filled, j == 0 ? stack.CountText : "");
                card.SetVisible(true);
                BoardViewUtil.Pose(card, target, 0, animate, settle, CardEase.EaseOut);
            }
        }

        /// <summary>Eski "×n" sayacı (TXT_Count_i). Ek 4 · E3 11.9'dan beri sayı kit kartının yüzünde: sayaç boş yazılır (sahnede kapalı).</summary>
        void SetCount(int k, KitStackData kit)
        {
            if (counts == null || k >= counts.Length || counts[k] == null) return;
            var t = counts[k];
            BoardViewUtil.SetText(t, kit != null ? kit.CountText : "");
            var c = countBase != null && k < countBase.Length ? countBase[k] : t.color;
            float a = kit == null || kit.Count <= 0 ? BoardViewUtil.Num("board.depot.emptyCountAlpha", 0.35f) : 1f;
            var want = new Color(c.r, c.g, c.b, c.a * a);
            if (t.color != want) t.color = want;
        }

        /// <summary>
        /// Reddedilen hazırlama (yetersiz serbest stok): o hammaddenin kartındaki serbest sayı (<see cref="MaterialCardFace.FreeText"/>) 0,2 s
        /// kırmızı yanar.
        /// </summary>
        public void DenyFlash(string materialKind)
        {
            int i = Array.IndexOf(BoardLayout.MaterialKinds, materialKind);
            if (i < 0 || lastMaterials[i] == null) return;
            var card = lastMaterials[i];
            if (flashOwner[i] != card) { flashOwner[i] = card; flashText[i] = (card.Face as MaterialCardFace)?.FreeText; }
            var t = flashText[i];
            if (t == null) return;
            if (!flashing[i]) { flashBase[i] = t.color; flashing[i] = true; flashCount++; }
            flashColour[i] = BoardViewUtil.Col("cards.material.reservedRing", new Color32(0x9A, 0x1E, 0x14, 0xFF));
            t.color = flashColour[i];
            flashUntil[i] = Time.unscaledTime + BoardViewUtil.Num("motion.board.denyFlashS", 0.2f);
        }

        void Update()
        {
            Advance(Time.unscaledDeltaTime);
            if (flashCount == 0) return;
            float now = Time.unscaledTime;
            for (int i = 0; i < flashing.Length; i++)
            {
                if (!flashing[i] || now < flashUntil[i]) continue;
                flashing[i] = false;
                flashCount--;
                Restore(i);
            }
        }

        void OnDisable()
        {
            CancelSlide();   // olay yayılmaz; BoardView3D sonraki çizimde kayışı bitmiş sayar
            for (int i = 0; i < flashing.Length; i++)
            {
                if (!flashing[i]) continue;
                flashing[i] = false;
                Restore(i);
            }
            flashCount = 0;
        }

        /// <summary>Yanıp sönme biter: yazı hâlâ kırmızıysa eski rengine döner (bu arada yüz yeniden bağlanıp rengi değiştirdiyse dokunulmaz).</summary>
        void Restore(int i)
        {
            var t = flashText[i];
            if (t != null && t.color == flashColour[i]) t.color = flashBase[i];
        }
    }
}
