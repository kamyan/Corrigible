using System.Collections.Generic;
using Corrigible.Core;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Revizyon 3 · Aşama 5 · W2 (PLAN §1.7, §1.11, §1.12): iş emri formunun çizimi (yuvalar, damga, üstüne gelme, tarif kartının tek yeri;
    /// Ek5-F6), [B] defterden alınan kopyanın form kartı olması, ürünün depoya kayması (ilk K4 varışında bir
    /// kez, <c>motion.board.productToStoreS</c>, ease-out), YENİ levhası (yalnız yeni üründe, ilk dokunuşta söner, boyut TR/EN) ve
    /// defter kipinin çarpıştırıcıları. Sahne gerekmez: pano görünümü bellekte kurulur, kartlar bellekteki şablonlardan çoğalır.
    /// Görünüm komut yazmaz; burada simülasyon yoktur.
    /// </summary>
    public class Rev3WorkOrderViewTests
    {
        const string FontDir = "Assets/Corrigible/Desk/Resources/Fonts & Materials/";
        const float MmTol = 1f;

        readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = spawned.Count - 1; i >= 0; i--) if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);
            spawned.Clear();
            Loc.SetLanguage(Loc.Turkish);
        }

        // ================================================================== form: yuvalar, damga, üstüne gelme

        /// <summary>Her durumda yuvaların görünüşü, ok, boş tarif yeri ve damga: EKSİK ile DURDU turuncu, HAZIR ile ilerleme yeşil.</summary>
        [Test]
        public void WorkOrder_States_DrawSlotsAndStamp()
        {
            var rig = Build();
            Color orange = ThemeColour("board.k4v8.colors.missing", Color.magenta), green = ThemeColour("board.k4v8.colors.ok", Color.magenta);
            Assert.AreNotEqual(orange, green);
            foreach (OrderState state in System.Enum.GetValues(typeof(OrderState)))
            {
                var d = Sheet(state, false);
                rig.Order.SetSheet(d);
                string n = state + ": ";
                bool empty = state == OrderState.Empty, stamped = !string.IsNullOrEmpty(d.Stamp);
                Assert.AreEqual(!empty, rig.Order.Arrow.activeSelf, n + "ok yalnız emirle");
                Assert.AreEqual(empty, rig.Order.RecipePlace.activeSelf, n + "boş tarif yeri yalnız boş formda");
                Assert.AreEqual(stamped, rig.Order.Stamped, n + "damga");
                Assert.AreEqual(d.Stamp ?? "", rig.Order.StampText.text, n + "damganın sözcüğü");
                if (stamped)
                {
                    bool done = state == OrderState.Full || state == OrderState.Started;
                    Assert.AreEqual(done ? green : orange, rig.Order.StampText.color, n + "damganın rengi");
                    Assert.AreSame(done ? rig.Done : rig.Short, rig.Order.StampFrame.sharedMesh, n + "damganın çerçevesi");
                }
                for (int i = 0; i < 4; i++)
                {
                    var slot = rig.Order.Slots[i];
                    var want = i == 3 ? OrderSlotView.Look.Hidden
                        : state == OrderState.Started ? OrderSlotView.Look.Paid
                        : state == OrderState.Full || state == OrderState.Stopped ? OrderSlotView.Look.Seated
                        : state == OrderState.Missing && i == 0 ? OrderSlotView.Look.Seated
                        : state == OrderState.Missing && i == 2 ? OrderSlotView.Look.Missing : OrderSlotView.Look.Empty;
                    Assert.AreEqual(want, slot.Shown, n + "yuva " + i);
                    Assert.AreEqual(want != OrderSlotView.Look.Hidden, slot.gameObject.activeSelf, n + "yuva " + i + " açık mı");
                    if (want == OrderSlotView.Look.Hidden) continue;
                    Near(BoardLayout.MmToLocal(BoardLayout.OrderSlot(i, 3).center, 0), slot.transform.localPosition, 1e-6f, n + "yuva " + i + " yeri");
                    Assert.AreEqual(empty || want == OrderSlotView.Look.Seated || want == OrderSlotView.Look.Paid ? "" : d.Slots[i].KindLabel, slot.NameText.text,
                        n + "yuva " + i + " adı (boş form yazısız; dolu yuvada ad kâğıtta)");
                    if (want == OrderSlotView.Look.Missing) Assert.AreEqual(orange, slot.NameText.color, n + "eksik ad turuncu");
                    if (want == OrderSlotView.Look.Paid) Assert.AreEqual(d.Slots[i].KindLabel, slot.Paper.NameText.text, n + "ödenen yuvanın kâğıdı");
                }
            }
        }

        /// <summary>Formdan kalkan durum satırı ve sürükleme ipucu üstüne gelince okunur (Ek5-S2); kart eldeyken ve çarpıştırıcı kapalıyken etiket yok.</summary>
        [Test]
        public void WorkOrder_Hover_StatusThenDropHint()
        {
            var rig = Build();
            var go = Track(new GameObject("Etiket"));
            var tag = go.AddComponent<HoverTag>();
            rig.Order.Tag = tag;
            var d = Sheet(OrderState.Missing, false);
            d.DropHint = "tarifi defterden, hammaddeyi depodan sürükle";
            rig.Order.SetSheet(d);
            Assert.AreEqual("İŞ EMRİ", rig.Order.HoverTitle);
            Assert.AreEqual("eksik: 1 kumaş\ntarifi defterden, hammaddeyi depodan sürükle", rig.Order.Line);
            rig.Order.OnPointerEnter(null);
            Assert.AreSame(rig.Order, tag.Owner, "etiketi form ister");
            rig.Order.OnPointerExit(null);
            Assert.IsNull(tag.Owner, "çıkınca kapanır");
            rig.Order.SetSheet(Sheet(OrderState.Full, false));
            Assert.AreEqual("zırh plakası · girdiler ayrıldı · üretici: Suna", rig.Order.Line);
            rig.Order.Hit.enabled = false;
            rig.Order.OnPointerEnter(null);
            Assert.IsNull(tag.Owner, "girdi kapalıyken etiket yok");
        }

        // ================================================================== formdaki tarif kartı

        [Test]
        public void WorkOrder_RecipeCard_AtOrderRecipe_1mm()
        {
            var rig = Build();
            var s = Snapshot();
            s.Order = Sheet(OrderState.Recipe, false);
            s.Order.OutputLine = "0/3 hazır · METAL + KUMAŞ bekliyor";
            rig.View.Render(s, false);
            var card = rig.View.OrderRecipeCard;
            Assert.IsNotNull(card, "formda kart");
            Assert.AreEqual(BoardCardKind.Recipe, card.Kind);
            Assert.AreEqual("is-1", card.Id, "form kartının kimliği iş emri");
            Assert.IsTrue(card.gameObject.activeSelf, "kart görünür");
            NearMm(BoardLayout.Recipe, card, "çıktının yeri");
            Assert.AreEqual(BoardLayout.CardZ(BoardLayout.RecipeLevel), card.transform.localPosition.z, 1e-5f, "kart seviyesi");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0, card.transform.localEulerAngles.z), 0.05f, "eğimsiz");
            StringAssert.EndsWith(s.Order.OutputLine, card.Line, "emrin ilerlemesi kartın üstüne gelince");

            // çapa sahnede nereye konduysa kart oraya oturur (token değil)
            var anchorMm = new Vector2(660, 362);
            rig.RecipeHome.localPosition = BoardLayout.MmToLocal(anchorMm, 0);
            s.Order.OrderId = "is-2"; s.Order.Card.Id = "is-2";
            rig.View.Render(s, false);
            Assert.AreSame(card, rig.View.OrderRecipeCard, "havuzdaki tek form kartı yeniden bağlanır");
            Assert.AreEqual("is-2", card.Id);
            NearMm(anchorMm, card, "taşınan çapa");

            // emir kalkınca yer boşalır, kart havuza döner
            s.Order = Sheet(OrderState.Empty, false);
            rig.View.Render(s, false);
            Assert.IsNull(rig.View.OrderRecipeCard, "boş formda kart yok");
            Assert.IsFalse(card.gameObject.activeSelf, "kart gizlendi");
        }

        [Test]
        public void RecipeCopy_BecomesFormCard_GlidesHome()
        {
            var rig = Build();
            var s = Snapshot();
            rig.View.Render(s, false);
            var recipe = new RecipeData { Id = "armor", Name = "Zırh plakası", Turns = 1, TurnsLine = "1 vardiya" };
            recipe.Inputs.Add(new RecipeInput { Kind = "metal", Name = "Metal", Quantity = 2, CardQty = "×2" });
            recipe.Inputs.Add(new RecipeInput { Kind = "kumas", Name = "Kumaş", Quantity = 1, CardQty = "×1" });

            var copy = rig.View.AcquireRecipeCopy(recipe);
            Assert.IsNotNull(copy, "kopya");
            Assert.AreEqual(BoardCardKind.Recipe, copy.Kind);
            Assert.AreEqual("armor", copy.Id, "kopyanın kimliği tarif");
            Assert.IsFalse(copy.gameObject.activeSelf, "kopya gizli başlar (sunucu konumlar)");
            Assert.IsFalse(copy.Collider.enabled, "kopyanın çarpıştırıcısı kapalı");
            Assert.AreSame(copy, rig.View.CardFor("armor"), "CardFor kopyayı bulur");

            // bırakma kabul edildi: kopya bırakıldığı yerden formdaki tek yerine süzülür
            var dropMm = new Vector2(660, 362);
            copy.Place(BoardLayout.MmToLocal(dropMm, BoardLayout.CardZ(BoardLayout.RecipeLevel)), -4f);
            copy.SetVisible(true);
            s.Order = Sheet(OrderState.Recipe, false);
            rig.View.Render(s, true);
            Assert.AreSame(copy, rig.View.OrderRecipeCard, "kopya form kartı olur (ikinci kart açılmaz)");
            Assert.AreEqual("is-1", copy.Id);
            Assert.IsTrue(copy.Moving, "süzülür, sıçramaz");
            NearMm(dropMm, copy, "bırakıldığı yerden başlar");
            Near(BoardLayout.MmToLocal(BoardLayout.Recipe, BoardLayout.CardZ(BoardLayout.RecipeLevel)), copy.Target, 1e-5f, "hedef çıktının yeri");
            Assert.AreEqual(0f, copy.TargetAngle, 1e-4f, "eğimsiz oturur");

            // reddedilen bırakma: kopya havuza döner (form kartı olan kopyada etkisiz)
            rig.View.ReleaseRecipeCopy(copy);
            Assert.AreSame(copy, rig.View.OrderRecipeCard, "form kartı bırakılmaz");
            var other = rig.View.AcquireRecipeCopy(recipe);
            Assert.IsNotNull(other);
            Assert.AreNotSame(copy, other);
            other.SetVisible(true);
            rig.View.ReleaseRecipeCopy(other);
            Assert.IsFalse(other.gameObject.activeSelf, "dönen kopya gizlenir");
            Assert.IsNull(rig.View.CardFor("armor"), "dönen kopya artık bulunmaz");
        }

        // ================================================================== ürünün depoya kayması

        [Test]
        public void Store_SlideIn_Token_EaseOut()
        {
            float seconds = Theme("motion.board.productToStoreS", -1f);
            Assert.AreEqual(0.3f, seconds, 1e-4f, "motion.board.productToStoreS (tema)");

            var rig = Build();
            var card = Object.Instantiate(rig.ItemTemplate, rig.Cards, false);
            spawned.Add(card.gameObject);
            var sounds = new List<BoardSound>();
            var finished = new List<BoardCardView>();
            rig.Store.Sound += sounds.Add;
            rig.Store.SlideFinished += finished.Add;
            var from = BoardLayout.MmToLocal(BoardLayout.Recipe, BoardLayout.CardZ(2));
            var to = BoardLayout.MmToLocal(BoardLayout.Kit(3), BoardLayout.CardZ(BoardLayout.KitLevel(0)));

            rig.Store.SlideIn(card, from, to, seconds);
            CollectionAssert.AreEqual(new[] { BoardSound.ProductSlide }, sounds, "başta bir kez \"şık\"");
            Assert.AreSame(card, rig.Store.Sliding);
            Assert.IsTrue(card.gameObject.activeSelf);
            Near(from, card.transform.localPosition, 1e-5f, "tarif kartının yerinden başlar");

            rig.Store.Advance(seconds / 2f);
            float k = Vector3.Distance(from, card.transform.localPosition) / Vector3.Distance(from, to);
            Assert.AreEqual(CardEasing.Evaluate(CardEase.EaseOut, 0.5f), k, 1e-3f, "yarı sürede ease-out ilerleme");
            Assert.GreaterOrEqual(k, 0.6f, "ease-out: yarı sürede yolun ≥ %60'ı");
            Assert.IsEmpty(finished, "yarıda bitmedi");

            rig.Store.Advance(seconds / 2f + 0.001f);
            Near(to, card.transform.localPosition, 1e-5f, "yığının üst kart yerinde biter");
            Assert.IsNull(rig.Store.Sliding);
            CollectionAssert.AreEqual(new[] { card }, finished, "SlideFinished bir kez");
            Assert.AreEqual(1, sounds.Count, "ses tekrar etmez");
        }

        [Test]
        public void NewItem_WaitsInRecipeBox_SlidesOnFirstK4Arrival_Once()
        {
            var rig = Build();
            bool slid = false;
            var slidEvents = new List<NewItemData>();
            rig.View.NewItemPending = d => !slid;
            rig.View.NewItemSlid += d => { slid = true; slidEvents.Add(d); };
            var sounds = new List<BoardSound>();
            rig.View.Sound += sounds.Add;

            var s = WithNewItem(Snapshot());
            rig.View.Render(s, false);   // K1'den bakış / kayıttan devam: K4 dışında
            var card = rig.View.NewItemCard;
            Assert.IsNotNull(card, "yeni ürün kartı");
            Assert.AreEqual("esya-12", card.Id);
            Assert.IsTrue(rig.View.NewItemWaiting, "K4'e gelmeden tarif kartının yerinde bekler");
            NearMm(BoardLayout.Recipe, card, "tarif kartının yerinde");
            Assert.IsNull(rig.Store.Sliding, "K4 dışında kayış yok");

            rig.View.Render(s, true);    // başka bir değişim: hâlâ bekler
            Assert.IsTrue(rig.View.NewItemWaiting);

            rig.View.SetInteractive(true);   // ilk K4 varışı
            Assert.IsTrue(rig.View.NewItemSliding, "varışta kayış başlar");
            Assert.AreSame(card, rig.Store.Sliding);
            Assert.Contains(BoardSound.ProductSlide, sounds, "ProductSlide sesi BoardView3D.Sound'dan");

            rig.Store.Advance(Theme("motion.board.productToStoreS", 0.3f) + 0.01f);
            Assert.IsFalse(rig.View.NewItemSliding);
            Assert.AreEqual(1, slidEvents.Count, "NewItemSlid bir kez");
            Assert.AreEqual("esya-12", slidEvents[0].ItemId);
            NearMm(StoreView.StackCard(s, 0, 3, 0), card, "zırh yığınının üst kart yeri");

            // sonraki çizimler ve ikinci varış kayışı yeniden oynatmaz
            rig.View.Render(s, true);
            rig.View.SetInteractive(false);
            rig.View.SetInteractive(true);
            rig.View.Render(s, true);
            Assert.IsFalse(rig.View.NewItemWaiting || rig.View.NewItemSliding, "kayış bir kez");
            Assert.AreEqual(1, slidEvents.Count);
            NearMm(StoreView.StackCard(s, 0, 3, 0), card, "yığında kalır");

            // kayıttan devam: kayış oynamışsa (sunum durumu) kart doğrudan yığında
            var rig2 = Build();
            rig2.View.NewItemPending = d => false;
            var s2 = WithNewItem(Snapshot());
            rig2.View.Render(s2, false);
            Assert.IsFalse(rig2.View.NewItemWaiting, "oynamış kayış beklemez");
            NearMm(StoreView.StackCard(s2, 0, 3, 0), rig2.View.NewItemCard, "doğrudan yığında");
        }

        // ================================================================== YENİ: üzerine gelme satırı

        /// <summary>Ek5-F8: depoda YENİ levhası yok; dokunulmamış yeni ürünün üzerine gelme etiketinde YENİ satırı var. İlk dokunuşta satır
        /// okunur, işaretçi çıkınca kalkar ve dönmez (D9-A).</summary>
        [Test]
        public void NewTag_OnlyOnNewItem_FallsOnTouch()
        {
            var rig = Build();
            bool touched = false;
            var touchEvents = new List<NewItemData>();
            rig.View.NewItemPending = d => false;
            rig.View.NewItemTagged = d => !touched;
            rig.View.NewItemTouched += d => { touched = true; touchEvents.Add(d); };

            var s = WithNewItem(Snapshot());
            rig.View.Render(s, false);
            var card = rig.View.NewItemCard;
            var old = rig.View.CardFor("esya-3");
            Assert.IsNotNull(card);
            Assert.IsNotNull(old, "aynı yığında eski kart");
            Assert.AreSame(card, rig.View.NewItemMark, "YENİ yalnız yeni kartta");
            Assert.AreEqual("YENİ", card.Line, "yeni ürünün satırı");
            Assert.That(old.Line, Is.Null.Or.Empty, "eski kartta YENİ yok");
            Loc.SetLanguage(Loc.English, new Dictionary<string, string> { ["YENİ"] = "NEW" });
            rig.View.Render(s, false);
            Assert.AreEqual("NEW", card.Line, "dil değişince satır da değişir");
            Loc.SetLanguage(Loc.Turkish);
            rig.View.Render(s, false);

            rig.View.SetInteractive(true);
            old.OnPointerEnter(null);
            old.OnPointerExit(null);
            Assert.AreEqual("YENİ", card.Line, "başka karta dokunmak YENİ'yi düşürmez");
            Assert.IsEmpty(touchEvents);

            card.OnPointerEnter(null);   // ilk dokunuş: işaretçi girişi (D9-A)
            Assert.AreEqual(1, touchEvents.Count, "NewItemTouched bir kez");
            rig.View.Render(s, true);
            Assert.AreEqual("YENİ", card.Line, "işaretçi karttayken satır okunur");
            card.OnPointerExit(null);
            Assert.IsNull(rig.View.NewItemMark, "işaretçi çıkınca kalkar");
            Assert.That(card.Line, Is.Null.Or.Empty);
            card.OnPointerClick(null);
            Assert.AreEqual(1, touchEvents.Count, "ikinci dokunuş olay yaymaz");
            rig.View.Render(s, true);
            Assert.IsNull(rig.View.NewItemMark, "dokunulmuş ürüne YENİ dönmez");

            // yeni ürün yoksa YENİ yok
            var rig2 = Build();
            rig2.View.Render(Snapshot(), false);
            Assert.IsNull(rig2.View.NewItemMark);
            Assert.IsNull(rig2.View.NewItemCard);
        }

        // ================================================================== defter kipi (§1.12)

        [Test]
        public void BookMode_DisablesBoardColliders_KeepsFaceBackSignPages()
        {
            var rig = Build();
            var s = Snapshot();
            s.Order = Sheet(OrderState.Recipe, false);
            rig.View.Render(s, false);
            rig.View.SetInteractive(true);

            Assert.IsFalse(rig.Entry.enabled, "K4'te Pano erişimi kapalı");
            Assert.IsTrue(rig.Face.enabled && rig.Back.enabled && rig.Tray.enabled, "K4'te sabit hedefler açık");
            var material = rig.View.CardFor("metal");
            var recipe = rig.View.OrderRecipeCard;
            Assert.IsTrue(material.Collider.enabled, "stok kartı tıklanır");
            Assert.IsTrue(recipe.Collider.enabled, "form kartı tıklanır");

            rig.View.SetBookMode(true);
            Assert.IsTrue(rig.View.BookMode);
            Assert.IsTrue(rig.Face.enabled, "Pano yüzü açık kalır (defter dışına tık ona düşer)");
            Assert.IsTrue(rig.Back.enabled, "MASAYA DÖN açık kalır");
            Assert.IsFalse(rig.Tray.enabled, "deste tepsisi kapalı");
            Assert.IsFalse(material.Collider.enabled, "kartlar kapalı");
            Assert.IsFalse(recipe.Collider.enabled, "form kartı kapalı");
            Assert.IsFalse(rig.Entry.enabled, "Pano erişimi kapalı kalır");
            Assert.IsTrue(rig.PageLeft.enabled && rig.PageRight.enabled, "defterin sayfa çarpıştırıcılarına dokunulmaz");

            rig.View.Render(s, true);
            Assert.IsFalse(material.Collider.enabled, "çizim defter kipini bozmaz");

            rig.View.SetBookMode(false);
            Assert.IsTrue(rig.Tray.enabled && material.Collider.enabled && recipe.Collider.enabled, "defter kapanınca geri açılır");

            rig.View.SetBookMode(true);
            rig.View.SetInteractive(false);
            Assert.IsFalse(rig.View.BookMode, "K4'ten çıkış defter kipini bitirir");
            Assert.IsTrue(rig.Entry.enabled, "uzakta Pano erişimi açık");
            rig.View.SetInteractive(true);
            Assert.IsTrue(rig.Tray.enabled && material.Collider.enabled, "dönüşte defter kipi kapalı başlar");
        }

        // ================================================================== kurulum

        sealed class Rig
        {
            public BoardView3D View;
            public Transform Cards, RecipeHome;
            public WorkOrderView Order;
            public StoreView Store;
            public Mesh Short, Done;
            public BoardCardView ItemTemplate;
            public BoxCollider Entry, Face, Back, Tray, PageLeft, PageRight;
        }

        Rig Build()
        {
            var rig = new Rig();
            var root = Track(new GameObject("Planning board"));
            rig.View = root.AddComponent<BoardView3D>();
            rig.Cards = Child(root.transform, "Kartlar");

            // iş emri formu
            var order = Child(root.transform, "İş emri");
            rig.Order = order.gameObject.AddComponent<WorkOrderView>();
            rig.RecipeHome = Child(rig.Cards, "Order_Recipe");
            rig.RecipeHome.localPosition = BoardLayout.MmToLocal(BoardLayout.Recipe, 0);
            rig.Short = new Mesh { name = "kısa" };
            rig.Done = new Mesh { name = "tamam" };
            spawned.Add(rig.Short);
            spawned.Add(rig.Done);
            var stamp = Child(order, "Damga");
            Set(rig.Order, ("recipeHome", rig.RecipeHome), ("recipePlace", Child(order, "Tarif yeri").gameObject), ("arrow", Child(order, "Ok").gameObject),
                ("stamp", stamp.gameObject), ("stampFrame", Child(stamp, "Çerçeve").gameObject.AddComponent<MeshFilter>()), ("stampShort", rig.Short),
                ("stampDone", rig.Done), ("stampText", Text3D(stamp, "Yazı")), ("hit", Box(order, "Çarpıştırıcı")));
            var slots = new SerializedObject(rig.Order);
            var array = slots.FindProperty("slots");
            array.arraySize = BoardLayout.OrderSlotCount;
            for (int i = 0; i < array.arraySize; i++)
            {
                var at = Child(order, "Yuva " + i);
                var slot = at.gameObject.AddComponent<OrderSlotView>();
                var paper = Child(at, "Kâğıt").gameObject.AddComponent<OrderSlotPaper>();
                Set(paper, ("nameText", Text3D(paper.transform, "Ad")));
                Set(slot, ("nameText", Text3D(at, "Ad")), ("paper", paper), ("frame", Child(at, "Çerçeve").gameObject.AddComponent<MeshFilter>()));
                array.GetArrayElementAtIndex(i).objectReferenceValue = slot;
            }
            slots.ApplyModifiedPropertiesWithoutUndo();

            rig.Store = Child(root.transform, "Depo").gameObject.AddComponent<StoreView>();

            // sabit hedefler
            rig.Entry = Box(root.transform, "Pano erişimi");
            rig.Face = Box(root.transform, "Pano yüzü");
            rig.Back = Box(root.transform, "BackSign");
            rig.Back.gameObject.AddComponent<DeskTarget>();
            rig.Tray = Box(root.transform, "Deste tepsisi");
            rig.PageLeft = Box(root.transform, "Sayfa L çarpıştırıcı");
            rig.PageRight = Box(root.transform, "Sayfa R çarpıştırıcı");

            // kart şablonları (sahne dışında, pasif)
            var recipeT = Template(BoardCardKind.Recipe, new Vector2(112, 80));
            rig.ItemTemplate = Template(BoardCardKind.Item, new Vector2(80, 50));
            var materialT = Template(BoardCardKind.Material, new Vector2(80, 56));

            var so = new SerializedObject(rig.View);
            so.FindProperty("cardRoot").objectReferenceValue = rig.Cards;
            so.FindProperty("recipePrefab").objectReferenceValue = recipeT;
            so.FindProperty("itemPrefab").objectReferenceValue = rig.ItemTemplate;
            so.FindProperty("materialPrefab").objectReferenceValue = materialT;
            so.FindProperty("order").objectReferenceValue = rig.Order;
            so.FindProperty("store").objectReferenceValue = rig.Store;
            so.FindProperty("boardEntry").objectReferenceValue = rig.Entry;
            so.FindProperty("boardFace").objectReferenceValue = rig.Face;
            so.FindProperty("backTarget").objectReferenceValue = rig.Back.GetComponent<DeskTarget>();
            var statics = so.FindProperty("staticColliders");
            var list = new Collider[] { rig.Face, rig.Back, rig.Tray };
            statics.arraySize = list.Length;
            for (int i = 0; i < list.Length; i++) statics.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return rig;
        }

        BoardCardView Template(BoardCardKind kind, Vector2 mm)
        {
            var go = Track(new GameObject(kind + "Card"));
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(mm.x / 1000f, mm.y / 1000f, 0.004f);
            box.center = new Vector3(0, 0, -0.002f);
            var view = go.AddComponent<BoardCardView>();
            var so = new SerializedObject(view);
            so.FindProperty("kind").intValue = (int)kind;
            so.FindProperty("hit").objectReferenceValue = box;
            so.ApplyModifiedPropertiesWithoutUndo();
            go.SetActive(false);
            return view;
        }

        /// <summary>Boş pano: dört hammadde, beş boş yığın, boş form.</summary>
        static BoardSnapshot Snapshot()
        {
            var s = new BoardSnapshot { Editable = true, RecipesDraggable = true };
            for (int i = 0; i < 4; i++)
                s.Materials[i] = new MaterialCardData { Kind = BoardLayout.MaterialKinds[i], Name = BoardLayout.MaterialKinds[i], Stock = 3, Free = 3 };
            // Kayıt 24: beş yığın türü (bakım kiti yok); dizinin altıncı yuvası kurucudaki gibi boş kalır
            for (int k = 0; k < BoardLayout.KitKinds.Length; k++) s.Kits[k] = new KitStackData { Kind = BoardLayout.KitKinds[k], CountText = "×0" };
            s.Order = Sheet(OrderState.Empty, false);
            return s;
        }

        /// <summary>Zırh yığınında eski bir kart (esya-3) ve son kapanışın yeni ürünü (esya-12, üstte).</summary>
        static BoardSnapshot WithNewItem(BoardSnapshot s)
        {
            foreach (var id in new[] { "esya-3", "esya-12" })
                s.Items.Add(new ItemCardData { Id = id, Kind = "armor", Name = "Zırh plakası", Slot = ItemSlotKind.Armor });
            var kit = s.Kits[3];
            kit.TopIds.Add("esya-3");
            kit.TopIds.Add("esya-12");
            kit.Count = 2;
            kit.CountText = "×2";
            s.NewItem = new NewItemData { ItemId = "esya-12", Kind = "armor", Stack = 3, Day = 1 };
            return s;
        }

        /// <summary>Kurucunun (W4) her durum için verdiği form verisinin biçimi.</summary>
        static OrderData Sheet(OrderState state, bool english)
        {
            var d = new OrderData { State = state };
            if (state == OrderState.Empty) return d;
            foreach (var (kind, name) in new[] { ("metal", "METAL"), ("metal", "METAL"), ("kumas", "KUMAŞ") })
            {
                int i = d.Slots.Count;
                bool paid = state == OrderState.Started, seated = state == OrderState.Full || state == OrderState.Stopped || state == OrderState.Missing && i == 0;
                d.Slots.Add(new OrderSlotData
                {
                    Kind = kind, KindLabel = name, Paid = paid, ChipId = seated ? "chip:" + kind + ":" + (kind == "metal" ? i : 0) : null,
                    State = paid || seated ? OrderSlotState.Filled : state == OrderState.Missing && i == 2 ? OrderSlotState.Missing : OrderSlotState.Empty,
                });
            }
            d.Stamp = state == OrderState.Missing ? "EKSİK" : state == OrderState.Full ? "HAZIR" : state == OrderState.Started ? "1/2" : state == OrderState.Stopped ? "DURDU" : "";
            d.OrderId = "is-1";
            d.RecipeId = "armor";
            d.Turns = 1;
            d.Card = new RecipeCardData { Id = "is-1", RecipeId = "armor", Name = english ? "Armour plate" : "Zırh plakası", IconKey = "armor", Turns = 1 };
            switch (state)
            {
                case OrderState.Recipe: d.Status = english ? "missing: 2 metal + 1 cloth" : "eksik: 2 metal + 1 kumaş"; break;
                case OrderState.Missing: d.Status = english ? "missing: 1 cloth" : "eksik: 1 kumaş"; break;
                case OrderState.Full: d.Status = english ? "armour plate · inputs held · maker: Suna" : "zırh plakası · girdiler ayrıldı · üretici: Suna"; break;
                case OrderState.Started:
                    d.Started = true; d.Turns = 2; d.Done = 1; d.RecipeId = "emp_cell";
                    d.Card = new RecipeCardData { Id = "is-1", RecipeId = "emp_cell", Name = "EMP hücresi", IconKey = "emp_cell", Turns = 2, Done = 1 };
                    d.Status = english ? "EMP cell · inputs paid · 1/2 · maker: Suna" : "emp hücresi · girdiler ödendi · 1/2 · üretici: Suna";
                    break;
                case OrderState.Stopped:
                    d.StopReason = english ? "starvation" : "açlık";
                    d.Status = (english ? "armour plate · " : "zırh plakası · ") + d.StopReason;
                    break;
            }
            return d;
        }

        // ------------------------------------------------------------------ yardımcılar

        GameObject Track(GameObject go)
        {
            spawned.Add(go);
            return go;
        }

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static BoxCollider Box(Transform parent, string name) => Child(parent, name).gameObject.AddComponent<BoxCollider>();

        static TMP_Text Text3D(Transform parent, string name) => Child(parent, name).gameObject.AddComponent<TextMeshPro>();

        static void Set(Object owner, params (string field, Object value)[] values)
        {
            var so = new SerializedObject(owner);
            foreach (var (field, value) in values)
            {
                var p = so.FindProperty(field);
                Assert.IsNotNull(p, owner.GetType().Name + "." + field);
                p.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static float Theme(string key, float fallback)
        {
            var t = SiginakTheme.Active;
            return t != null ? t.NumberOf(key, fallback) : fallback;
        }

        static Color ThemeColour(string key, Color fallback)
        {
            var t = SiginakTheme.Active;
            return t != null && t.TryGet(key, out var c) ? c : fallback;
        }

        static void NearMm(Vector2 expected, BoardCardView card, string what)
        {
            Assert.IsNotNull(card, what + ": kart");
            var mm = BoardLayout.LocalToMm(card.transform.localPosition);
            Assert.IsTrue(Mathf.Abs(mm.x - expected.x) <= MmTol && Mathf.Abs(mm.y - expected.y) <= MmTol,
                what + ": beklenen " + expected.ToString("F2") + " mm, olan " + mm.ToString("F2"));
        }

        static void Near(Vector3 expected, Vector3 actual, float tol, string what) =>
            Assert.IsTrue(Vector3.Distance(expected, actual) <= tol, what + ": beklenen " + expected.ToString("F5") + ", olan " + actual.ToString("F5"));
    }
}
