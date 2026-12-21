using System.Collections;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 · K4 (3.24, S25) gerçek sahnede: kişiyi KARAKTER GELİŞTİRME yuvasına sürüklemek tek <c>board_develop</c> yazar, kart yuvada
    /// oturur, kâğıt dolar; kapanışta sayaç ilerler. Hammadde kartı iş emrinin üstünde tutulurken türün ilk boş yuvası yeşil kesik yanar,
    /// bırakınca <c>board_reserve</c> ve fiş yuvasına oturur. Komutlar <see cref="BoardDragController"/> → sunucu → <c>BoardDropRules</c> →
    /// <c>GameController.ExecuteBoardCommand</c> zincirinden geçer; RNG çekilmez.
    /// </summary>
    public sealed class Rev6K4BoardPlayTests
    {
        static BoardView3D Board => BoardPlayKit.Board;
        static Simulation Sim => BoardPlayKit.Sim;
        static BoardDragController Drag => Board.Drag;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return BoardPlayKit.LoadDesk();
            Assert.IsNotNull(Board, "BoardView3D");
            Assert.IsNotNull(Board.DevelopBand, "BoardView3D.developBand (Rev6A3K4PanoOnce)");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return BoardPlayKit.TearDown();
        }

        static void Ok(ActResult r, string what) => Assert.IsTrue(r != null && r.Ok, what + ": " + r?.Msg);

        IEnumerator Arrive()
        {
            yield return BoardPlayKit.EnterBoard();
            yield return BoardPlayKit.WaitFor(() => !Drag.Busy, 2, "pano kart hareketinde");
            Assert.IsTrue(Board.Interactive, "K4'te pano girdisi açık");
            Assert.IsTrue(Drag.Editable, "plan açık");
        }

        /// <summary>Destenin üst kartı (gelişime girebilen) HAREKET yuvasına → tek <c>board_develop(kişi, har)</c>; kart yuvada, şeridi "Gelişimde".</summary>
        [UnityTest]
        public IEnumerator DragResident_ToDevelopSlot_RecordsBoardDevelop()
        {
            yield return Arrive();
            var before = Board.Last;
            string person = before.DeckOrder.FirstOrDefault(id => Sim.DevelopResidentCheck(id, "har") == null);
            Assert.IsNotNull(person, "destede gelişime girebilen biri var");
            Assert.IsTrue(before.Development[0] != null && before.Development[0].PersonId == null, "HAREKET yuvası boş başlar");
            var card = Board.CardFor(person);
            Assert.IsNotNull(card);
            var mark = ShiftPlayKit.Mark();
            yield return BoardPlayKit.Drag(card.gameObject, BoardPlayKit.BoardWorld(BoardLayout.CardCentre(PlanningBoardData.DevelopMove)), 12);
            yield return BoardPlayKit.WaitFor(() => !Drag.Busy && !card.Moving, 2, "kart yuvaya oturmadı");

            var got = ShiftPlayKit.Since(mark.commands);
            Assert.AreEqual(1, got.Count, "tek komut: " + ShiftPlayKit.Describe(got));
            Assert.AreEqual("board_develop", got[0].kind);
            Assert.AreEqual(person, got[0].a);
            Assert.AreEqual("har", got[0].b);
            Assert.AreEqual(mark.rng, BoardPlayKit.Snapshot().rng, "RNG çekilmez");
            Assert.AreEqual(PlanningBoardData.DevelopMove, Sim.Board.Person(person).Job);

            var after = Board.Last;
            Assert.AreEqual(person, after.PocketOccupant[PlanningBoardData.DevelopMove], "yuva cep");
            CollectionAssert.DoesNotContain(after.DeckOrder, person, "desteden çıktı");
            Assert.AreEqual("Gelişimde", after.Person(person).Strip);
            var seat = BoardLayout.MmToLocal(BoardLayout.CardCentre(PlanningBoardData.DevelopMove), BoardLayout.CardZ(BoardLayout.DevelopLevel));
            Assert.Less(Vector3.Distance(seat, card.Target), 1e-4f, "fiş yuvanın kart yerinde, kâğıdın önünde (1,0 mm; Ek5-V248)");
            var slot = Board.DevelopBand.Slots[0];
            Assert.AreEqual("HAR " + Sim.Board.Person(person).Move, slot.ValueFrom.text, "kâğıtta kişinin bugünkü HAR'ı");
            Assert.AreEqual("bu vardiya çalışmaz", slot.Note.text);
            Assert.IsFalse(slot.EmptyPlace.activeSelf, "boş yuvanın kesik kutusu gizli");
            Assert.AreEqual(0, slot.FilledBoxes);
        }

        /// <summary>Gelişimdeki kişi + vardiya kapanışı (komutla) → kâğıdın ilk kutusu dolu, şerit "Gelişimde" (Ek 4 · E3 11.10: sayaç kutularda).</summary>
        [UnityTest]
        public IEnumerator ShiftClose_DevelopCounterAdvances()
        {
            var game = BoardPlayKit.Game;
            string person = Sim.Board.People.First(p => p.Alive && Sim.DevelopResidentCheck(p.Id, "can") == null && p.Job == "rest").Id;
            Ok(game.ExecuteBoardCommand(s => s.DevelopResident(person, "can")), "board_develop");
            int day = Sim.S.Day;
            Ok(game.PrintBoardShift(), "board_print");
            Ok(game.FileBoardShift(Sim.Board.ReceiptId), "board_file");
            Assert.AreEqual(day + 1, Sim.S.Day);
            yield return BoardPlayKit.Frames(3);
            var pending = Sim.PendingShelterEvent;
            if (pending != null) Ok(game.ExecuteBoardCommand(s => s.DecideShelterEvent(ShelterEventData.SafeOption(pending.Kind))), "olay " + pending.Kind);
            yield return Arrive();
            Assert.AreEqual(PlanningBoardData.DevelopHp, Sim.Board.Person(person).Job, "bir kapanıştan sonra yuvada");
            var slot = Board.DevelopBand.Slots[1];
            Assert.AreEqual(1, slot.FilledBoxes, "bir kutu dolu");
            Assert.AreEqual("Gelişimde", Board.Last.Person(person).Strip);
        }

        /// <summary>KAYIPLAR panoda yok (Ek5-F10): kaybedilen kişinin kartı hemen kalkar, CAN +1 kâğıdının sağ yarısı (klasörün eski yeri) tıklamayı ve
        /// bırakmayı kendisi alır. Ölüm baskın koşmadan elle kurulur; komut yazılmaz.</summary>
        [UnityTest]
        public IEnumerator LostPerson_CardLeaves_AndHpPaperTakesTheDrop()
        {
            yield return Arrive();
            string dead = Board.Last.DeckOrder[0], person = Board.Last.DeckOrder.Last(id => id != dead && Sim.DevelopResidentCheck(id, "can") == null);
            Sim.Board.Person(dead).Alive = false;
            BoardPlayKit.Presenter.Refresh();
            yield return BoardPlayKit.Frames(2);
            Assert.AreEqual(1, Board.Last.Lost.Count, "kayıp listesi");
            Assert.IsNull(Board.CardFor(dead), "kaybedilen kişinin kartı panoda kalmaz");
            Assert.IsFalse(Board.transform.parent.GetComponentsInChildren<Transform>(true).Any(t => t.name.Contains("KAYIPLAR")), "panoda KAYIPLAR nesnesi yok");

            var right = BoardLayout.PxToMm(new Vector2(921 + 360, 792 + 150));
            Assert.IsTrue(BoardLayout.Pocket(PlanningBoardData.DevelopHp).Contains(right));
            string hits = BoardPlayKit.DescribeHits(BoardPlayKit.BoardScreen(right));
            StringAssert.DoesNotContain("Zarf", hits, "klasörün çarpıştırıcısı kâğıdın önünde değil");
            var card = Board.CardFor(person);
            yield return BoardPlayKit.Drag(card.gameObject, BoardPlayKit.BoardWorld(right), 12);
            yield return BoardPlayKit.WaitFor(() => !Drag.Busy && !card.Moving, 2, "kart yuvaya oturmadı");
            Assert.AreEqual(PlanningBoardData.DevelopHp, Sim.Board.Person(person).Job, "sağ yarıya bırakınca CAN gelişimi");
        }

        /// <summary>
        /// Üzerine gelme etiketi (Ek5-F10), TR ve EN: kâğıdın yanında, ekranın içinde (token <c>board.k4v8.hover</c>) ve başka kâğıdın yazısını örtmeden
        /// açılır, ayrılınca kapanır. Kaynaklar: altı cep, CAN gelişimi ve destenin üstündeki kişi; sahibindeki ve depodaki kitler; dört hammadde;
        /// defter, form, dosya ve HURDA. Bağışlanan tek örtme: sahibindeki kitin etiketi BASKIN KADROSU'nun sayısına gelebilir (EMP cebinin kitlerinde
        /// 300 px'lik boş yer yok; adim_Ek5-F10.md, H4'te bilgi). Kaynağın kendi kâğıdındaki yazı ölçülmez.
        /// </summary>
        [UnityTest]
        public IEnumerator HoverTag_StaysOnScreen_AndOffOtherPapersText()
        {
            var tag = ShiftPlayKit.Get<HoverTag>(Drag, "hoverTag");
            Assert.IsNotNull(tag.Placer, "etiketin yerini pano seçer");
            Assert.IsNull(tag.Placer(Board.Book, new Vector2(300, 64)), "masadan bakarken etiket imlecin yanında");
            string develop = Sim.Board.People.First(p => p.Alive && p.Job == "rest" && Sim.DevelopResidentCheck(p.Id, "can") == null).Id;
            Ok(BoardPlayKit.Game.ExecuteBoardCommand(s => s.DevelopResident(develop, "can")), "board_develop");
            string[] jobs = { "tek", "emp", "ana", "craft", "cook", "watch" };
            foreach (string job in jobs.Where(j => !Sim.Board.People.Any(p => p.Alive && p.Job == j)))
                Assert.IsTrue(Sim.Board.People.Where(p => p.Alive && p.Job == "rest").Any(p => BoardPlayKit.Game.ExecuteBoardCommand(s => s.AssignResident(p.Id, job)).Ok), job + ": atanabilen yok");
            foreach (string kind in new[] { "kit_tek", "armor" }) Sim.AddBoardEquipment(kind);   // test düzeni: yeni oyunun deposunda kit yok
            BoardPlayKit.Presenter.Refresh();
            yield return Arrive();

            foreach (var language in new[] { DeskLang.Tr, DeskLang.En })
            {
                DeskLoc.Instance.SetLanguage(language);
                yield return BoardPlayKit.Frames(3);
                Assert.AreEqual(Loc.T("KİŞİ DOSYASI"), Board.Folder.HoverTitle, language + ": kapalı dosyanın başlığı oyunun dilinde");
                var cards = Board.GetComponentsInChildren<BoardCardView>(false).Where(c => c.Collider.enabled && !string.IsNullOrEmpty(c.HoverTitle)).ToList();
                var people = jobs.Select(j => Sim.Board.People.First(p => p.Alive && p.Job == j).Id).Append(develop).Append(Board.Last.DeckOrder.Last()).ToList();
                CollectionAssert.IsSubsetOf(people, cards.Select(c => c.Id).ToList(), "sekiz yerin kişileri: " + string.Join(", ", cards.Select(c => c.Id)));
                Assert.AreEqual(4, cards.Count(c => c.Kind == BoardCardKind.Material), "dört hammadde");
                Assert.IsTrue(cards.Any(c => c.ChipMode) && cards.Any(c => c.DepotMode), "sahibinde ve depoda kit");
                var hurda = Board.Hurda.Front.GetComponentInParent<IHoverSource>() as Component;
                Assert.IsNotNull(hurda, "HURDA'nın üzerine gelme hedefi");
                foreach (var source in cards.Cast<Component>().Concat(new[] { Board.Book, Board.Order, Board.Folder, hurda }))
                    yield return HoverOne(tag, source, language + " · ");
            }
        }

        /// <summary>
        /// Ek5-F11 (PROMPT §2.5): dil oyun içinde değişince (ayarlar dolabının yolu: <see cref="DeskLoc.SetLanguage"/>) panodaki her yazı yeni dile
        /// geçer. Açık, açık elli ve fişi basılmış panoda: İngilizcede çevirisi ayrı bir Türkçe anahtar ya da Türkçe harf kalmaz (kişi adları dışında);
        /// mürekkebi ışığa göre boyanan yazının (<see cref="BoardInk"/>) köşe renkleri yeni yazınınki, yeniden boyanınca değişmez; Türkçeye dönünce
        /// bütün yazılar baştakiyle aynı.
        /// </summary>
        [UnityTest]
        public IEnumerator LanguageSwitch_LeavesNoOldLanguage_OnTheBoard()
        {
            string develop = Sim.Board.People.First(p => p.Alive && p.Job == "rest" && Sim.DevelopResidentCheck(p.Id, "har") == null).Id;
            Ok(BoardPlayKit.Game.ExecuteBoardCommand(s => s.DevelopResident(develop, "har")), "board_develop");
            foreach (string kind in new[] { "kit_tek", "armor" }) Sim.AddBoardEquipment(kind);   // test düzeni: yeni oyunun deposunda kit yok
            BoardPlayKit.Presenter.Refresh();
            yield return Arrive();
            foreach (string state in new[] { "açık", "el", "basılı" })
            {
                if (state == "el") Board.Deck.Open(false);
                if (state == "basılı")
                {
                    Board.Deck.Close(false);
                    Ok(BoardPlayKit.Game.PrintBoardShift(), "board_print");
                    BoardPlayKit.Presenter.Refresh();
                    yield return BoardPlayKit.WaitSeconds(1);
                }
                yield return BoardPlayKit.Frames(3);
                var before = Visible();
                Assert.Greater(before.Count, 60, state + ": görünen yazı");
                DeskLoc.Instance.SetLanguage(DeskLang.En);
                yield return BoardPlayKit.Frames(3);
                var names = Sim.Board.People.Select(p => p.Name).ToArray();
                int changed = 0;
                foreach (var pair in Visible())
                {
                    string text = pair.Value, who = state + " · " + pair.Key.name + " '" + text + "'";
                    foreach (string part in text.Split(new[] { " · ", ": ", "\n" }, System.StringSplitOptions.RemoveEmptyEntries))
                        Assert.AreEqual(part.Trim(), Loc.T(part.Trim()), who + ": Türkçe kaldı");
                    string rest = names.Aggregate(text, (s, name) => s.Replace(name, ""));
                    Assert.IsFalse(rest.Any(c => "çğışöüÇĞİŞÖÜı".IndexOf(c) >= 0), who + ": Türkçe harf");
                    if (before.TryGetValue(pair.Key, out string old) && old != text) changed++;
                    if (pair.Key.TryGetComponent(out BoardInk _)) SameInk(pair.Key, who);
                }
                Assert.Greater(changed, 20, state + ": İngilizceye geçen yazı");
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                yield return BoardPlayKit.Frames(3);
                var after = Visible();
                foreach (var pair in before)
                    Assert.AreEqual(pair.Value, after.TryGetValue(pair.Key, out string now) ? now : null, state + " · " + pair.Key.name + ": Türkçeye dönünce aynı yazı");
                Assert.AreEqual(before.Count, after.Count, state + ": yazı sayısı");
            }
        }

        static System.Collections.Generic.Dictionary<TMP_Text, string> Visible() => Board.GetComponentsInChildren<TMP_Text>(false)
            .Where(t => t.enabled && !string.IsNullOrWhiteSpace(t.text) && (!t.TryGetComponent(out MeshRenderer ink) || ink.enabled)).ToDictionary(t => t, t => t.text);

        /// <summary>Yazının köşe renkleri güncel: yazı baştan kurulunca aynı renkler çıkar.</summary>
        static void SameInk(TMP_Text text, string who)
        {
            Color32[] Ink() => text.textInfo.characterInfo.Take(text.textInfo.characterCount).Where(c => c.isVisible)
                .Select(c => text.textInfo.meshInfo[c.materialReferenceIndex].colors32[c.vertexIndex]).ToArray();
            var now = Ink();
            text.ForceMeshUpdate(true, true);
            var fresh = Ink();
            Assert.AreEqual(fresh.Length, now.Length, who + ": harf sayısı");
            for (int i = 0; i < now.Length; i++)
                Assert.LessOrEqual(Mathf.Max(Mathf.Abs(now[i].r - fresh[i].r), Mathf.Abs(now[i].g - fresh[i].g), Mathf.Abs(now[i].b - fresh[i].b)), 1, who + ": mürekkep " + i);
        }

        static IEnumerator HoverOne(HoverTag tag, Component source, string who)
        {
            var paper = ShiftPlayKit.Get<RectTransform>(tag, "paper");
            var canvas = ShiftPlayKit.Get<Canvas>(tag, "canvas");
            float edge = SiginakTheme.Active.NumberOf("board.k4v8.hover.edge", -1);
            var area = ((RectTransform)canvas.transform).rect.size;
            ExecuteEvents.Execute(source.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            yield return BoardPlayKit.WaitFor(() => tag.Visible && tag.Owner == (IHoverSource)source, 2, who + source.name + ": etiket açılmadı");
            yield return BoardPlayKit.Frames(1);
            var at = new Rect(paper.anchoredPosition, paper.rect.size);
            who += ((IHoverSource)source).HoverTitle + " " + at;
            Assert.IsTrue(at.xMin >= edge - 0.5f && at.yMin >= edge - 0.5f && at.xMax <= area.x - edge + 0.5f && at.yMax <= area.y - edge + 0.5f, who + ": ekranın içinde");
            bool ownedKit = source is BoardCardView card && card.ChipMode;
            foreach (var text in Board.GetComponentsInChildren<TMP_Text>(false))
            {
                if (text.transform.IsChildOf(source.transform) || string.IsNullOrWhiteSpace(text.text) || !text.enabled || (text.TryGetComponent(out MeshRenderer ink) && !ink.enabled)) continue;
                float covered = Covered(text, at, canvas.scaleFactor);
                if (ownedKit && text == Board.TopRow.SquadCount) continue;
                Assert.LessOrEqual(covered, 0.01f, who + ": '" + text.text + "' yazısını örtüyor");
            }
            ExecuteEvents.Execute(source.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
            Assert.IsFalse(tag.Visible, who + ": ayrılınca kapanır");
        }

        /// <summary>Yazının ekrandaki kutusunun <paramref name="tag"/> altında kalan payı (0–1; tuval birimi).</summary>
        static float Covered(TMP_Text text, Rect tag, float scale)
        {
            var b = text.textBounds;
            if (b.size.x <= 0 || b.size.x > 1e4f) return 0;   // görünen harfi yok
            Vector2 lo = Vector2.positiveInfinity, hi = Vector2.negativeInfinity;
            for (int i = 0; i < 4; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3(i % 2 * 2 - 1, i / 2 * 2 - 1));
                Vector2 p = Camera.main.WorldToScreenPoint(text.transform.TransformPoint(corner)) / scale;
                lo = Vector2.Min(lo, p);
                hi = Vector2.Max(hi, p);
            }
            float w = Mathf.Min(hi.x, tag.xMax) - Mathf.Max(lo.x, tag.xMin), h = Mathf.Min(hi.y, tag.yMax) - Mathf.Max(lo.y, tag.yMin);
            return w <= 0 || h <= 0 ? 0 : w * h / ((hi.x - lo.x) * (hi.y - lo.y));
        }

        /// <summary>
        /// Zırh emri (komutla kuyruğa): METAL stok kartı iş emrinin üstünde tutulurken ilk boş METAL yuvası yeşil kesik
        /// (<see cref="OrderSlotView.Look.Target"/>); bırakınca tek <c>board_reserve(metal, 1)</c>, fiş ilk yuvaya oturur, vurgu söner.
        /// </summary>
        [UnityTest]
        public IEnumerator DragMaterial_ToOrder_FillsNextSlot_GreenWhileDragging()
        {
            var game = BoardPlayKit.Game;
            Ok(game.ExecuteBoardCommand(s => s.QueueProduction("armor")), "board_queue armor");
            yield return Arrive();
            Assert.AreEqual(3, Board.Last.Order.Slots.Count, "zırh: üç yuva");
            var slots = Board.Order.Slots;
            Assert.IsTrue(slots[0].gameObject.activeSelf && slots[2].gameObject.activeSelf && !slots[3].gameObject.activeSelf, "üç yuva açık");

            var stock = Board.CardFor("metal");
            Assert.IsNotNull(stock, "METAL stok kartı");
            var mark = ShiftPlayKit.Mark();
            var gesture = BoardPlayKit.PressOnly(stock.gameObject);
            yield return gesture.Move(BoardPlayKit.BoardScreen(BoardLayout.Order.center), 10);
            yield return gesture.Hold(3);
            Assert.AreEqual("metal", Board.Order.HighlightedKind, "sürüklenen tür vurgulu");
            Assert.AreEqual(OrderSlotView.Look.Target, slots[0].Shown, "ilk boş METAL yuvası yeşil");
            Assert.AreEqual(OrderSlotView.Look.Empty, slots[2].Shown, "KUMAŞ yuvası yeşil değil");
            gesture.Release();
            yield return BoardPlayKit.WaitFor(() => !Drag.Busy, 2, "bırakma bitmedi");
            Assert.IsNull(Board.Order.HighlightedKind, "bırakınca vurgu söner");

            var got = ShiftPlayKit.Since(mark.commands);
            Assert.AreEqual(1, got.Count, "tek komut: " + ShiftPlayKit.Describe(got));
            Assert.AreEqual("board_reserve", got[0].kind);
            Assert.AreEqual("metal", got[0].a);
            Assert.AreEqual("1", got[0].b);
            yield return BoardPlayKit.Frames(2);
            var chip = Board.CardFor(BoardUiState.ChipId("metal", 0));
            Assert.IsNotNull(chip, "metal fişi");
            yield return BoardPlayKit.WaitFor(() => !chip.Moving, 2, "fiş yuvasına oturmadı");
            Assert.IsTrue(Board.Order.TrySeat(chip.Id, out int seat));
            Assert.AreEqual(0, seat, "ilk yuva");
            Assert.Less(Vector2.Distance(BoardLayout.LocalToMm(chip.Target), BoardLayout.ChipSeat(0, 3)), 0.5f, "fiş yuvanın ortasında");
            Assert.AreEqual(OrderSlotView.Look.Seated, slots[0].Shown, "dolu yuva fişin kâğıdı");
            Assert.AreEqual(OrderSlotState.Filled, Board.Last.Order.Slots[0].State);
            Assert.AreEqual(OrderSlotState.Empty, Board.Last.Order.Slots[1].State, "ikinci metal depodan alınabilir");
        }

        /// <summary>
        /// Ek 5 · F4: cepteki eşya kit kâğıdıyla durur (çarpıştırıcı <c>cards.sizesMm.itemChip</c>, fişin altında
        /// <c>board.layoutMm.itemColumn</c>). TEKNİSYEN'in kit kâğıdını DEPO'ya sürüklemek tek <c>board_equip(eşya, —)</c> yazar: eşya
        /// sahipsiz, kit kartı yüzüne döner (Ek 4 · E3 11.9: 122 × 70 mm), DEPO bandında oturur. Sahibin kartına geri sürüklemek tek <c>board_equip(eşya, kişi)</c>:
        /// çip yüzü ve kit satırı geri gelir. RNG çekilmez.
        /// </summary>
        [UnityTest]
        public IEnumerator ItemChip_ToDepotAndBack_FaceFollowsOwner()
        {
            yield return Arrive();
            var s = Board.Last;
            Assert.IsTrue(s.PocketOccupant.TryGetValue("tek", out var owner) && !string.IsNullOrEmpty(owner), "TEKNİSYEN cebi dolu");
            var kit = s.Items.FirstOrDefault(it => it.OwnerId == owner && it.Slot == ItemSlotKind.Kit);
            Assert.IsNotNull(kit, "teknisyenin kiti");
            var chip = Board.CardFor(kit.Id);
            var ownerCard = Board.CardFor(owner);
            Assert.IsNotNull(chip, "kitin görünümü");
            Assert.IsNotNull(ownerCard, "sahibin kartı");
            AssertChipFace(chip, ownerCard, true, "başta");

            var mark = ShiftPlayKit.Mark();
            var depot = BoardLayout.Depot;
            yield return BoardPlayKit.Drag(chip.gameObject, BoardPlayKit.BoardWorld(new Vector2(depot.center.x + 150, depot.center.y)), 12);
            yield return BoardPlayKit.WaitFor(() => !Drag.Busy && !chip.Moving, 3, "depoya bırakma bitmedi");
            var got = ShiftPlayKit.Since(mark.commands);
            Assert.AreEqual(1, got.Count, "tek komut: " + ShiftPlayKit.Describe(got));
            Assert.AreEqual("board_equip", got[0].kind);
            Assert.AreEqual(kit.Id, got[0].a);
            Assert.IsTrue(string.IsNullOrEmpty(got[0].b), "sahipsiz: " + got[0].b);
            Assert.AreEqual(mark.rng, BoardPlayKit.Snapshot().rng, "RNG çekilmez");
            Assert.IsNull(Sim.Board.EquipmentItem(kit.Id).OwnerId, "eşya depoda");
            AssertChipFace(chip, ownerCard, false, "depoda");

            mark = ShiftPlayKit.Mark();
            yield return BoardPlayKit.Drag(chip.gameObject, ownerCard.transform.position, 12);
            yield return BoardPlayKit.WaitFor(() => !Drag.Busy && !chip.Moving, 3, "kişiye bırakma bitmedi");
            got = ShiftPlayKit.Since(mark.commands);
            Assert.AreEqual(1, got.Count, "tek komut: " + ShiftPlayKit.Describe(got));
            Assert.AreEqual("board_equip", got[0].kind);
            Assert.AreEqual(kit.Id, got[0].a);
            Assert.AreEqual(owner, got[0].b);
            Assert.AreEqual(mark.rng, BoardPlayKit.Snapshot().rng, "RNG çekilmez");
            Assert.AreEqual(owner, Sim.Board.EquipmentItem(kit.Id).OwnerId, "eşya sahibinde");
            AssertChipFace(chip, ownerCard, true, "geri");
        }

        /// <summary>
        /// Ek 4 · E3 11.11 (K4-S9): HURDA cephane kutusuna bırakma. TEKNİSYEN'in kit çipi kutunun ön yüzüne (gerçek ışın; bırakma hedefi kutunun
        /// hacmi, ön yüzü z −0,168) sürüklenince tek <c>board_scrap(eşya)</c> yazılır: kapak 28°'ye açılır, kart kapaktaki yarığa iner ve gizlenir,
        /// kapak kapanır; eşya Core'dan çıkar, metal <c>boardScrapMetal</c> kadar artar. RNG çekilmez.
        /// </summary>
        [UnityTest]
        public IEnumerator Item_ToHurdaBox_Swallowed_OneScrap()
        {
            yield return Arrive();
            var s = Board.Last;
            Assert.IsTrue(s.PocketOccupant.TryGetValue("tek", out var owner) && !string.IsNullOrEmpty(owner), "TEKNİSYEN cebi dolu");
            var kit = s.Items.FirstOrDefault(it => it.OwnerId == owner && it.Slot == ItemSlotKind.Kit);
            Assert.IsNotNull(kit, "teknisyenin kiti");
            var card = Board.CardFor(kit.Id);
            Assert.IsNotNull(card, "kitin görünümü");
            var hurda = Board.Hurda;
            var front = (BoxCollider)hurda.Front;
            Assert.IsTrue(front.enabled, "K4'te HURDA hedefi açık");
            var face = front.transform.TransformPoint(front.center - new Vector3(0f, 0f, front.size.z / 2f));
            var slot = (Transform)typeof(HurdaBin).GetField("slot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hurda);
            int metalBefore = Sim.Board.Material("metal")?.Quantity ?? 0;

            var mark = ShiftPlayKit.Mark();
            yield return BoardPlayKit.Drag(card.gameObject, face, 12);
            bool sawOpen = false;
            // Yarık kartın hedefinden okunur: son kare yarığa 2 cm'den uzakta yakalanabiliyordu (kare sınırı 60 ve 71; Ek5-S128 (b))
            Assert.IsTrue(hurda.Swallowing, "bırakınca kutu yutmaya başladı");
            var parent = card.transform.parent;
            Assert.IsNotNull(slot, "HurdaBin.slot");
            Assert.Less(Vector3.Distance(parent.TransformPoint(card.Target), slot.position), 0.001f, "kartın hedefi kapaktaki yarık (Hurda_Slot ± 1 mm)");
            bool sawHidden = false;
            float until = Time.unscaledTime + 2f;
            while (Time.unscaledTime < until && (Drag.Busy || hurda.Swallowing || hurda.Lid.Value > 0.5f))
            {
                if (hurda.Lid.Value > 20f) sawOpen = true;
                if (!card.gameObject.activeInHierarchy) sawHidden = true;
                yield return null;
            }
            yield return BoardPlayKit.WaitFor(() => !Drag.Busy && !hurda.Swallowing, 3, "yutma bitmedi");
            var got = ShiftPlayKit.Since(mark.commands);
            Assert.AreEqual(1, got.Count, "tek komut: " + ShiftPlayKit.Describe(got));
            Assert.AreEqual("board_scrap", got[0].kind);
            Assert.AreEqual(kit.Id, got[0].a);
            Assert.AreEqual(mark.rng, BoardPlayKit.Snapshot().rng, "RNG çekilmez");
            Assert.IsNull(Sim.Board.EquipmentItem(kit.Id), "eşya hurdaya ayrıldı");
            int metalAfter = Sim.Board.Material("metal")?.Quantity ?? 0;
            Assert.GreaterOrEqual(metalAfter, metalBefore, "metal azalmaz (tavana dek boardScrapMetal kadar artar)");
            Assert.IsTrue(sawOpen, "yutarken kapak açıldı (> 20°)");
            Assert.IsTrue(sawHidden || !card.gameObject.activeInHierarchy, "kart yarıkta gizlendi");
            Assert.AreEqual(0f, hurda.Lid.Value, 0.5f, "kapak kapandı");
            Assert.IsFalse(hurda.Targeted, "bırakmadan sonra kapak aralık değil");
        }

        /// <summary>
        /// Ek5-G7 (Ek5-S138 (b)): HURDA'nın üstüne sürüklenen kit kutunun önüne alınır: kutunun hacminin kameraya en yakın yüzünün
        /// <c>cards.heldLiftMm</c> önünde, çizim sırası kutunun parçalarından sonra, kameradan kartın ortasına inen ışın önce kartı bulur (adı
        /// okunur); kapak yine aralanır. Kutudan çıkınca eski derinlik (<c>cards.heldLiftMm</c>); yeniden üstüne gelip bırakınca komut aynı
        /// (tek <c>board_scrap</c>).
        /// </summary>
        [UnityTest]
        public IEnumerator Item_OverHurdaBox_InFront_DepthReturns_DropSame()
        {
            yield return Arrive();
            var s = Board.Last;
            Assert.IsTrue(s.PocketOccupant.TryGetValue("tek", out var owner) && !string.IsNullOrEmpty(owner), "TEKNİSYEN cebi dolu");
            var kit = s.Items.FirstOrDefault(it => it.OwnerId == owner && it.Slot == ItemSlotKind.Kit);
            Assert.IsNotNull(kit, "teknisyenin kiti");
            var card = Board.CardFor(kit.Id);
            var hurda = Board.Hurda;
            var front = (BoxCollider)hurda.Front;
            var face = front.transform.TransformPoint(front.center - new Vector3(0f, 0f, front.size.z / 2f));
            float heldLift = SiginakTheme.Active.NumberOf("cards.heldLiftMm", 10f); // tokens_siginak.json (10)
            var mark = ShiftPlayKit.Mark();

            var go = card.gameObject;
            Vector2 from = BoardPlayKit.ScreenPoint(go.transform.position), to = BoardPlayKit.ScreenPoint(face);
            var ped = BoardPlayKit.Pointer(go, from);
            ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(go, ped, ExecuteEvents.initializePotentialDrag);
            yield return null;
            IEnumerator MoveTo(Vector2 a, Vector2 b, int frames)
            {
                for (int i = 1; i <= frames; i++)
                {
                    var p = Vector2.Lerp(a, b, i / (float)frames);
                    ped.delta = p - ped.position; ped.position = p;
                    if (!ped.dragging) { ped.dragging = true; ped.pointerDrag = go; ped.eligibleForClick = false; ExecuteEvents.Execute(go, ped, ExecuteEvents.beginDragHandler); }
                    ExecuteEvents.Execute(go, ped, ExecuteEvents.dragHandler);
                    yield return null;
                }
                // kalkış (cardLiftS) ve kapağın aralanması otursun; imleç yerinde
                float until = Time.unscaledTime + 0.4f;
                while (Time.unscaledTime < until) { ped.delta = Vector2.zero; ExecuteEvents.Execute(go, ped, ExecuteEvents.dragHandler); yield return null; }
            }
            Transform frame = card.transform.parent;
            float FrontZ()
            {
                var b = front.bounds; float z = float.MaxValue;
                for (int i = 0; i < 8; i++)
                    z = Mathf.Min(z, frame.InverseTransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z)).z);
                return z;
            }
            int BoxOrder() => hurda.GetComponentsInChildren<Renderer>(true).Max(r => r.sortingOrder);
            int CardOrder() => card.GetComponentsInChildren<Renderer>(true).Min(r => r.sortingOrder);

            yield return MoveTo(from, to, 12);
            Assert.IsTrue(hurda.Targeted, "kutunun üstünde kapak aralık");
            Assert.Greater(hurda.Lid.Value, 0.5f, "kapak aralandı (board.hurdaAjarDeg)");
            Assert.Less(card.transform.localPosition.z, FrontZ() - 0.005f, "kart kutunun önünde (kameraya yakın)");
            Assert.AreEqual(Drag.HeldLiftMmNow, card.LiftMm, 0.5f, "kalkış oturdu");
            Assert.Greater(CardOrder(), BoxOrder(), "kart kutunun parçalarından sonra çizilir");
            // elde tutulan kartın collider'ı kapalı (BeginHold → SetInteractive(false)); kartın düzlemi ışında kutunun ilk yüzünden önce mi
            var ray = BoardPlayKit.View.ScreenPointToRay(BoardPlayKit.ScreenPoint(card.transform.position));
            Assert.IsTrue(new Plane(card.transform.forward, card.transform.position).Raycast(ray, out float cardDist), "ışın kartın düzlemini kesti");
            var boxHits = Physics.RaycastAll(ray, 50f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide).Where(h => h.collider.GetComponentInParent<HurdaBin>() == hurda).ToArray();
            float boxDist = boxHits.Length == 0 ? float.MaxValue : boxHits.Min(h => h.distance);
            Assert.Less(cardDist, boxDist, "kart kutudan önce (adı okunur): kart " + cardDist.ToString("0.0000") + " m, kutu " + boxDist.ToString("0.0000") + " m");

            yield return MoveTo(to, from, 8);
            Assert.IsFalse(hurda.Targeted, "kutudan çıkınca kapak kapanır");
            Assert.AreEqual(heldLift, Drag.HeldLiftMmNow, 0.01f, "kutudan çıkınca eski derinlik (cards.heldLiftMm)");
            Assert.AreEqual(heldLift, card.LiftMm, 0.5f, "kart eski derinliğe döndü");

            yield return MoveTo(from, to, 12);
            Assert.IsTrue(hurda.Targeted);
            ped.delta = Vector2.zero;
            ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(go, ped, ExecuteEvents.endDragHandler);
            ped.dragging = false; ped.pointerDrag = null;
            ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerExitHandler);
            Assert.IsTrue(hurda.Swallowing, "bırakınca kutu yutmaya başladı");
            bool sawOpen = false;
            float until = Time.unscaledTime + 2f;
            while (Time.unscaledTime < until && (Drag.Busy || hurda.Swallowing || hurda.Lid.Value > 0.5f))
            {
                if (hurda.Lid.Value > 20f) sawOpen = true;
                yield return null;
            }
            yield return BoardPlayKit.WaitFor(() => !Drag.Busy && !hurda.Swallowing, 3, "yutma bitmedi");
            var got = ShiftPlayKit.Since(mark.commands);
            Assert.AreEqual(1, got.Count, "tek komut: " + ShiftPlayKit.Describe(got));
            Assert.AreEqual("board_scrap", got[0].kind);
            Assert.AreEqual(kit.Id, got[0].a);
            Assert.IsNull(Sim.Board.EquipmentItem(kit.Id), "eşya hurdaya ayrıldı");
            Assert.IsTrue(sawOpen, "yutarken kapak açıldı (> 20°)");
            Assert.AreEqual(0f, hurda.Lid.Value, 0.5f, "kapak kapandı");
        }

        /// <summary>
        /// Ek 5 · F9b: TARİF DEFTERİ ile HURDA'nın çizilmiş gölgeleri pano lambasınındır. Masada (pano sola bakınca görünür) çizilmez, kutu, kapak, ip
        /// ve defter gerçek gölge atar; K4'te lambayla birlikte açılır ve aynı nesneler gerçek gölge atmaz; defter açılınca kendi gölgesini atar.
        /// </summary>
        [UnityTest]
        public IEnumerator PaintedShadows_OnlyAtTheBoard_RealShadowsElsewhere()
        {
            var light = BoardPlayKit.Find<BoardPoseLight>();
            var book = BoardPlayKit.Book;
            void At(bool board, string when)
            {
                Assert.AreEqual(board ? 1f : 0f, light.ShadowWeight, 1e-4f, when + ": ağırlık");
                Assert.AreEqual(light.ShadowWeight, book.ShadowWeight, when + ": defterin ağırlığı");
                foreach (var r in new[] { book.HungShadow, light.PaintedShadow }) Assert.AreEqual(board, r.enabled && r.gameObject.activeInHierarchy, when + ": " + r.name);
                var cast = board ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                foreach (var r in light.ShadowCasters.Concat(book.ShadowCasters)) Assert.AreEqual(cast, r.shadowCastingMode, when + ": " + r.name);
            }
            BoardPlayKit.Rig.Focus(SiginakPose.Desk, true);
            yield return BoardPlayKit.Frames(2);
            At(false, "masa");
            yield return Arrive();
            yield return BoardPlayKit.WaitFor(() => light.ShadowWeight >= 1, 2, "çizilmiş gölge lambayla açılmadı");
            At(true, "pano");
            book.Open();
            yield return BoardPlayKit.WaitFor(() => !book.Moving, 2, "defter açılmadı");
            foreach (var r in book.ShadowCasters) Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.On, r.shadowCastingMode, "açık defter: " + r.name);
            Assert.IsFalse(book.HungShadow.enabled, "açık defterin kancadaki gölgesi yok");
            Assert.IsTrue(light.PaintedShadow.enabled, "HURDA'nınki sürer");
            book.Close();
            yield return BoardPlayKit.WaitFor(() => book.State == BookState.Closed && !book.Moving, 2, "defter kapanmadı");
            At(true, "defter kapandı");
            BoardPlayKit.Rig.Focus(SiginakPose.Desk);
            yield return BoardPlayKit.WaitFor(() => !BoardPlayKit.Rig.InTransition, 2, "masaya dönüş");
            yield return BoardPlayKit.Frames(2);
            At(false, "yeniden masa");
        }

        /// <summary>
        /// Ek 5 · F9c: panonun, çerçevenin, üst sıranın ve dikmelerin ışık payı, duvardaki iz ve çizilmiş gölgeler yalnız K4 pozunda; öbür bütün pozlarda
        /// ağırlık 0, iz ve çizilmiş gölge kapalı.
        /// </summary>
        [UnityTest]
        public IEnumerator BoardShare_IsZeroInEveryOtherPose()
        {
            var light = BoardPlayKit.Find<BoardPoseLight>();
            yield return Arrive();
            yield return BoardPlayKit.WaitFor(() => light.WallWeight >= 1 && light.ShadowWeight >= 1, 2, "K4 payı açılmadı");
            Assert.AreEqual(1f, Shader.GetGlobalFloat(BoardPoseLight.WeightProperty), 1e-4f, "pano: pay");
            Assert.IsTrue(light.Wall.enabled, "pano: duvardaki iz");
            int seen = 0;
            foreach (SiginakPose pose in System.Enum.GetValues(typeof(SiginakPose)))
            {
                if (pose == SiginakPose.Shelf || !BoardPlayKit.Rig.TryGetPose(pose, out var at) || at.anchor == null) continue;
                BoardPlayKit.Rig.Focus(pose, true);
                yield return BoardPlayKit.Frames(2);
                Assert.AreEqual(0f, Shader.GetGlobalFloat(BoardPoseLight.WeightProperty), 1e-4f, pose + ": pay");
                Assert.AreEqual(0f, light.WallWeight, 1e-4f, pose + ": izin ağırlığı");
                Assert.IsFalse(light.Wall.enabled, pose + ": duvardaki iz");
                Assert.IsFalse(light.PaintedShadow.enabled, pose + ": çizilmiş gölge");
                seen++;
            }
            Assert.GreaterOrEqual(seen, 4, "öbür pozlar denendi");
            BoardPlayKit.Rig.Focus(SiginakPose.Desk, true);
            yield return BoardPlayKit.Frames(2);
        }

        /// <summary>Çip kipi (yüz, çarpıştırıcı boyu, yer): cepte sahibin kit satırında, depoda DEPO bandında.</summary>
        static void AssertChipFace(BoardCardView card, BoardCardView owner, bool chip, string when)
        {
            Assert.AreEqual(chip, card.ChipMode, when + ": çip kipi");
            Assert.IsNotNull(card.ChipFace, when + ": ItemCard'ın cep yüzü bağlı");
            Assert.AreEqual(chip, card.ChipFace.gameObject.activeSelf, when + ": çip yüzü");
            Assert.IsTrue(card.gameObject.activeInHierarchy, when + ": görünür");
            // Ek5-F8: depodaki eşya depo kâğıdında (üç türe dek 140 × 76 px, çok türde ızgara hücresi; ItemDepotFace)
            var size = chip ? BoardLayout.ItemChipSizeMm : card.DepotSizeMm;
            Assert.AreEqual(!chip, card.DepotMode, when + ": kit kartı yüzü");
            Assert.AreEqual(size.x, card.Collider.size.x * 1000f, 0.05f, when + ": çarpıştırıcı eni");
            Assert.AreEqual(size.y, card.Collider.size.y * 1000f, 0.05f, when + ": çarpıştırıcı boyu");
            var at = BoardLayout.LocalToMm(card.Target);
            if (chip)
            {
                // Ek5-F4: yuvadaki fiş kendi eğiminde dururken kâğıtlar altında düz dizilir, kendi küçük eğimleriyle
                var want = BoardLayout.LocalToMm(owner.Target) + BoardLayout.ItemOffsetMm(0);
                Assert.Less(Vector2.Distance(want, at), 0.2f, when + ": sahibin kit satırında " + at + " / " + want);
                Assert.AreEqual(KitPaperLayout.Angle("tek", 0), card.TargetAngle, 0.01f, when + ": kâğıdın eğimi");
                Assert.AreEqual(owner.Target.z, card.Target.z, 1e-5f, when + ": kâğıt fişin derinliğinde (0,5 mm)");
            }
            else Assert.IsTrue(BoardLayout.Depot.Contains(at), when + ": DEPO bandında " + at);
        }
    }
}
