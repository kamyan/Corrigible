using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using K = Corrigible.Desk.Tests.FacilityPlayKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 5 · Ek5-D1a: etiket odağının oyundaki yolu (kuralın kendisi sahnesiz <c>RaidLabelFocusTests</c>'te). Alt gerçek klavye yolundan
    /// (<c>RaidHudView.Update</c>) basılı tutulur: odak veri kaynağından tahtaya ulaşır, bırakınca kapanır, komut ve kayıt üretmez.
    /// Makine evresinde sırası gelen makine ve vurulan birimler canlandırmanın efektlerinden okunur. Ek5-D1b: tahtanın etiketleri bu odakla
    /// açılır ve kapanır (<see cref="RaidBoard3D.VisibleLabels"/>); imleç kımıldamadan seçim değişince üstündeki makinenin etiketi açık kalır.
    /// </summary>
    public sealed class RaidLabelFocusPlayTests
    {
        [UnityTearDown] public IEnumerator Teardown()
        {
            InputSystem.QueueStateEvent(BoardPlayKit.TestKeyboard, new KeyboardState());
            yield return K.UnloadRaid();
            yield return BoardPlayKit.TearDown();
        }

        static LiveRaidDataSource Src => K.Live;

        /// <summary>Kadronun 1. cebindeki kişi. Kayıt 28: kampanya baskınında kadro tek türdür (<see cref="Baskin.FieldType"/>), kişiyi cep sırası
        /// (<c>Slot</c> 0, Levye ile başlar) belirler; eski yolda Teknisyen. Seçim tuşu <see cref="Baskin.UnitKey"/> (kampanyada '1', eski yolda 'T').</summary>
        static Baskin.Unit FirstSlot() => Src.State.Units.First(u => u.Side == 'p' && (u.Type == "tek" || u.Type == Baskin.FieldType && u.Slot == 0));

        /// <summary>Verilen tuşlar basılı kalır (boş: hepsi bırakılır); HUD'un bir karesi geçer.</summary>
        static IEnumerator Hold(params Key[] keys)
        {
            InputSystem.QueueStateEvent(BoardPlayKit.TestKeyboard, new KeyboardState(keys));
            yield return null;
            yield return null;
        }

        static void Orders(bool open, string what)
        {
            Assert.AreEqual(open, Src.LabelFocus.ShowAllOrders, what + " · veri kaynağı");
            Assert.AreEqual(open, K.Board.LabelFocus.ShowAllOrders, what + " · tahta");
        }

        /// <summary>
        /// Uzmanı bir atış niyetinin hedef karesine koyar ve niyeti döndürür. Makine yalnız ekibe ve telsiz istasyonlarına nişan alır (kayıt 27):
        /// hedef istasyonsa kalkar, başka uzmansa yer değiştirirler. O tur atış yoksa ateş eden ilk makine yanındaki boş kareye nişan alır.
        /// </summary>
        static Baskin.IntentView ShotAt(Baskin.BState B, Baskin.Unit victim)
        {
            Baskin.IntentView Aimed() => Baskin.Intents(B).Where(i => i.Kind == "shoot" && i.HasTarget && !i.TargetNone && Baskin.CellAt(B, i.TargetX, i.TargetY).T == "floor")
                .OrderBy(i => Baskin.UnitAt(B, i.TargetX, i.TargetY) == null ? 0 : 1).FirstOrDefault();
            var shot = Aimed();
            if (shot == null)
            {
                foreach (var m in B.Units.Where(u => u.Side == 'e' && Baskin.OnBoard(u) && Baskin.UnitTypes[u.Type].Kinds.Contains("shoot")))
                {
                    int dir = Enumerable.Range(0, 4).Where(d =>
                    {
                        int x = m.X + Baskin.Dirs[d][0], y = m.Y + Baskin.Dirs[d][1];
                        return x >= 0 && y >= 0 && x < Baskin.N && y < Baskin.N && Baskin.CellAt(B, x, y).T == "floor" && Baskin.CellAt(B, x, y).O == null && Baskin.UnitAt(B, x, y) == null;
                    }).DefaultIfEmpty(-1).First();
                    if (dir < 0) continue;
                    victim.X = m.X + Baskin.Dirs[dir][0]; victim.Y = m.Y + Baskin.Dirs[dir][1];
                    m.Intent = new Baskin.Intent { Kind = "shoot", Dir = dir };
                    if (m.Order == 0) m.Order = B.Units.Max(u => u.Order) + 1;
                    break;
                }
                shot = Aimed();
                Assert.IsNotNull(shot, "ateş edebilen makine yok");
                return shot;
            }
            var cell = Baskin.CellAt(B, shot.TargetX, shot.TargetY);
            cell.O = null;
            var other = Baskin.UnitAt(B, shot.TargetX, shot.TargetY);
            if (other != null && other != victim) { other.X = victim.X; other.Y = victim.Y; }
            victim.X = shot.TargetX; victim.Y = shot.TargetY;
            return shot;
        }

        /// <summary>İlk turda hiçbir makinenin hedefi yoksa (kimi odada ekip duvarların ardında başlar; üretici 18'den beri tohum 79 da öyle)
        /// bir makine uzmana nişan alır. Kurulum.</summary>
        static void AnIntent()
        {
            if (Baskin.Intents(Src.State).Count > 0) return;
            ShotAt(Src.State, FirstSlot());
            Src.ClearHover();
        }

        static void HoverIs((int, int)? tile, string what)
        {
            Assert.AreEqual(tile, Src.LabelFocus.HoverTile, what + " · veri kaynağı");
            Assert.AreEqual(tile, K.Board.LabelFocus.HoverTile, what + " · tahta");
        }

        /// <summary>İmleç gerçek fare yolundan (<c>RaidBoard3D.Update</c> ışını) bir karededir; pencere açıkken başka kareye geçer. Pencere
        /// açılınca odakta kare kalmaz, kapanınca fare kımıldamadan imlecin altındaki kare okunur.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator DimmingWindow_DropsTheHover_ClosingReadsTheTileUnderTheCursor()
        {
            yield return K.OpenRaid();
            yield return K.Unselect();
            // Boş zemin kareleri içinde ışının kendisini bulduğu ilk ikisi (panelin ya da duvarın örttüğü kare geçilir)
            var found = new List<((int x, int y) tile, Vector2 at)>();
            foreach (var cell in K.Board.GetComponentsInChildren<RaidCell>().Where(c => !c.Model).OrderBy(c => c.Y).ThenBy(c => c.X))
            {
                if (found.Count == 2) break;
                var c = Baskin.CellAt(Src.State, cell.X, cell.Y);
                if (c.T != "floor" || c.O != null || Baskin.UnitAt(Src.State, cell.X, cell.Y) != null) continue;
                Vector2 at = K.Board.Camera.WorldToScreenPoint(cell.GetComponentInChildren<Collider>().bounds.center);
                yield return BoardPlayKit.MoveMouse(at);
                yield return BoardPlayKit.Frames(2);
                if (K.Board.LabelFocus.HoverTile == (cell.X, cell.Y)) found.Add(((cell.X, cell.Y), at));
            }
            Assert.AreEqual(2, found.Count, "ışının bulduğu boş kare");
            var (a, b) = (found[0], found[1]);
            foreach (bool retreat in new[] { false, true })
            {
                string window = retreat ? "geri çekilme onayı" : "duraklatma";
                yield return BoardPlayKit.MoveMouse(a.at);
                yield return BoardPlayKit.Frames(2);
                HoverIs(a.tile, window + " öncesi");
                if (retreat) Src.Retreat(); else Src.Cancel();
                Assert.IsTrue(retreat ? Src.Current.RetreatArmed : Src.Current.Paused, window + " açılmadı");
                yield return BoardPlayKit.Frames(2);
                HoverIs(null, window);
                yield return BoardPlayKit.MoveMouse(b.at);
                yield return BoardPlayKit.Frames(2);
                HoverIs(null, window + ", imleç başka karede");
                Src.Cancel();
                Assert.IsFalse(Src.Current.RetreatArmed || Src.Current.Paused, window + " kapanmadı");
                yield return BoardPlayKit.Frames(3);
                HoverIs(b.tile, window + " kapandı, fare kımıldamadı");
                Assert.IsTrue(K.Board.InputEnabled, window + " kapandı: tahta tık alır");
            }
            Debug.Log("[Ek5-D1a] pencere: " + a.tile + " → " + b.tile);
        }

        static string[] Labels(int unit) => K.Board.VisibleLabels.Where(l => l.unit == unit).Select(l => l.name).OrderBy(n => n).ToArray();
        static readonly string[] Machine = { "Order flag", "Unit HP" };

        /// <summary>Ek5-D1b: boşta etiket yok; imleç (gerçek fare yolu) bir makinenin üstüne gelince etiketi ve sıra kutusu açılır, seçim ve kip
        /// değişirken (1, E, Q tuşları, seçimi bırakma) fare kımıldamadan her karede açık kalır, imleç ayrılınca kapanır. Alt basılıyken bütün
        /// niyetli makinelerin kutuları etiketsiz, bırakınca hiçbiri.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator HoveredMachine_KeepsItsLabel_WhileTheSelectionChanges()
        {
            // Geliştiricinin faresi HUD'un üstünde durabilir (sağ alttaki düğme); testin imlecini etkilemez (Ek5-Za: BoardPlayKit onu ekran dışına koyar)
            var hardware = InputSystem.devices.OfType<Mouse>().FirstOrDefault(m => m.native);
            if (hardware != null) InputState.Change(hardware.position, new Vector2(Screen.width * 0.8f, 20));
            yield return K.OpenRaid();
            yield return K.Unselect();
            var board = K.Board;
            yield return BoardPlayKit.MoveMouse(new Vector2(2, 2));
            yield return BoardPlayKit.Frames(2);
            CollectionAssert.IsEmpty(board.VisibleLabels.Select(l => l.name), "boşta etiket yok");
            AnIntent();
            yield return K.Settle(Src, "niyet");
            // Gövdesinin ortasında ışının kendisini bulduğu ilk niyetli makine
            Baskin.Unit under = null;
            foreach (var i in Baskin.Intents(Src.State))
            {
                var bounds = board.UnitPiece(i.Unit).GetComponentInChildren<Collider>().bounds;
                yield return BoardPlayKit.MoveMouse(board.Camera.WorldToScreenPoint(bounds.center));
                yield return BoardPlayKit.Frames(2);
                if (board.PointerTile != (i.FromX, i.FromY)) continue;
                under = Src.State.Units.Single(u => u.Id == i.Unit);
                break;
            }
            Assert.IsNotNull(under, "imlecin bulduğu makine yok");
            var tile = (under.X, under.Y);
            HoverIs(tile, "makinenin üstünde");
            CollectionAssert.AreEqual(Machine, Labels(under.Id), "makinenin etiketi ve sıra kutusu");
            Assert.IsTrue(board.VisibleLabels.All(l => (l.x, l.y) == tile), "başka etiket yok");

            int frames = 0;
            void Still(string when) { frames++; CollectionAssert.AreEqual(Machine, Labels(under.Id), when + ", kare " + frames); HoverIs(tile, when); }
            IEnumerator Watch(string when, System.Action act)
            {
                act(); Still(when + " (aynı an)");
                for (int f = 0; f < 4; f++) { yield return null; Still(when); }
            }
            var tek = FirstSlot();
            yield return Watch("seçim", () => Src.Select(Baskin.UnitKey(Src.State, tek)));
            CollectionAssert.IsEmpty(Labels(tek.Id), "seçim uzmanın etiketini açmaz: canı kişi kartında");
            yield return Watch("seçim bırakıldı", () => Src.ClearSelection());
            CollectionAssert.IsEmpty(Labels(tek.Id), "seçim kalkınca da kapalı");
            // Geliştiricinin faresi test sürerken oynasa da imleç testin faresinde kalır (Ek5-E5a: BoardPlayKit donanım faresini kapatır)
            foreach (var key in new[] { Key.Digit1, Key.E, Key.Q, Key.Digit2 })
            {
                if (hardware != null) InputSystem.QueueStateEvent(hardware, new MouseState { position = new Vector2(5, 5) });
                yield return BoardPlayKit.PressKey(key);
                Still(key + " tuşu");
            }
            Assert.AreNotEqual('\0', Src.Selected, "tuşlar uzmanı seçti");
            Src.ClearSelection();

            // Alt: bütün sıra kutuları; imlecin altındaki makine etiketiyle
            yield return BoardPlayKit.MoveMouse(new Vector2(2, 2));
            yield return BoardPlayKit.Frames(2);
            CollectionAssert.IsEmpty(board.VisibleLabels.Select(l => l.name), "imleç ayrılınca etiket yok");
            var ordered = Baskin.Intents(Src.State).Select(i => i.Unit).ToList();
            yield return Hold(Key.LeftAlt);
            CollectionAssert.AreEquivalent(ordered, board.VisibleLabels.Select(l => l.unit), "Alt: niyetli her makine");
            Assert.IsTrue(board.VisibleLabels.All(l => l.name == "Order flag"), "Alt: kutular etiketsiz");
            yield return Hold();
            CollectionAssert.IsEmpty(board.VisibleLabels.Select(l => l.name), "Alt bırakıldı");
            Debug.Log("[Ek5-D1b] imleç " + tile + ", " + under.Type + ", " + frames + " kare; Alt " + ordered.Count + " kutu");
        }

        /// <summary>Uyanan makinenin etiketleri gizliyken bekler; üstüne gelinen ilk kareden başlayarak hepsi tam boyda çizilir (UYANDI dahil).</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator WokenMachine_LabelsAreFullSize_FromTheFirstHoveredFrame()
        {
            yield return K.OpenRaid();
            yield return K.Unselect();
            var board = K.Board;
            yield return BoardPlayKit.MoveMouse(new Vector2(2, 2));
            AnIntent();
            var m = Src.State.Units.First(u => u.Side == 'e' && Baskin.OnBoard(u) && Baskin.Intents(Src.State).Any(i => i.Unit == u.Id));
            ((Dictionary<int, int>)typeof(RaidBoard3D).GetField("woke", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board))[m.Id] = Src.State.Turn;
            Src.ClearHover();
            yield return BoardPlayKit.Frames(20);
            CollectionAssert.IsEmpty(board.VisibleLabels.Select(l => l.name), "uyanınca etiket açılmaz");
            board.SetExternalHover((m.X, m.Y));
            int frames = 0;
            try
            {
                for (int f = 0; f < 10; f++)
                {
                    yield return null;
                    if (frames == 0 && Labels(m.Id).Length == 0) continue;
                    frames++;
                    CollectionAssert.AreEqual(new[] { "Order flag", "Unit HP", "Unit state" }, Labels(m.Id), "kare " + frames);
                    foreach (var box in Object.FindObjectsByType<RaidScreenLabel>(FindObjectsSortMode.None))
                        Assert.AreEqual(1f, box.transform.localScale.x, 1e-4f, box.name + ": görünen kare " + frames);
                }
            }
            finally { board.SetExternalHover(null); }
            Assert.Greater(frames, 5, "üstüne gelme tahtaya ulaşmadı");
        }

        /// <summary>Ek5-D1b (B5 devri): makine evresinde sırası gelenin etiketi ve kutusu açık; vurulan uzmanın etiketi açılır, uzman bu vuruşla
        /// düşerse etiketi düşüşle kalkar ve evrenin sonuna dek dönmez.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator FallenUnit_LosesItsLabelWithTheFall_InTheMachinePhase()
        {
            yield return K.OpenRaid();
            yield return BoardPlayKit.MoveMouse(new Vector2(2, 2));
            var B = Src.State;
            var board = K.Board;
            // Kurulum: 1 canlı, plakasız uzman (1. cep) bir atış niyetinin hedef karesinde
            var tek = FirstSlot();
            ShotAt(B, tek);
            tek.Hp = 1; tek.Armor = 0;
            Src.ClearHover();
            int victim = 0;
            bool shownWhenHit = false;
            int turns = 0, attached = 0, framesAfter = 0, leaked = 0;
            void OnFx(Baskin.Fx fx, int index, int count)
            {
                if (fx.K == "attack") { turns++; if (Labels(fx.Unit).SequenceEqual(Machine)) attached++; }
                if (fx.Unit != tek.Id) return;
                if (fx.K == "dmg") shownWhenHit = Labels(fx.Unit).Contains("Unit HP");
                if (fx.K == "die") victim = fx.Unit;
            }
            board.EffectPlaying += OnFx;
            try
            {
                Src.EndTurn();
                if (Src.Current.EndConfirm) Src.EndTurn();
                yield return null;
                for (float until = Time.realtimeSinceStartup + 20; (Src.Executing || Src.Busy) && Time.realtimeSinceStartup < until;)
                {
                    yield return null;
                    if (victim == 0 || !Src.Executing) continue;
                    framesAfter++;
                    if (Labels(victim).Length > 0) leaked++;
                }
            }
            finally { board.EffectPlaying -= OnFx; }
            Debug.Log("[Ek5-D1b] evre: " + turns + " hamle, " + attached + " bitişik; düşüşten sonra " + framesAfter + " kare, " + leaked + " etiketli");
            Assert.Greater(turns, 0);
            Assert.AreEqual(turns, attached, "sırası gelen her makine etiketi ve kutusuyla");
            Assert.AreNotEqual(0, victim, "uzman düşmedi (tohum 79 sabit; kurulum boşa düştü)");
            Assert.IsTrue(shownWhenHit, "vurulan uzmanın etiketi açık");
            Assert.Greater(framesAfter, 3, "düşüş izlenmedi");
            Assert.AreEqual(0, leaked, "düşen uzmanın etiketi boş karede kaldı");
        }

        /// <summary>Ek5-D4: vurulan uzmanın etiketi sıradaki makinenin hamlesine dek açık ve vuruşun çizilen ilk karesinden başlayarak yeni canı
        /// (plakalıda kırılan plakayı) gösterir; hasar damgası aynı karede vurulanın üstünde açılır (çapanın 27 px üstü), ömrü boyunca 26 px yükselir, yana
        /// kaymaz, tektir; plaka yazısı etiketi örtmez.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator HitPawn_LabelShowsTheBlow_ThroughTheMove([Values(0, 1)] int armor)
        {
            yield return K.OpenRaid();
            yield return BoardPlayKit.MoveMouse(new Vector2(2, 2));
            var B = Src.State;
            var board = K.Board;
            var tek = FirstSlot();
            var shot = ShotAt(B, tek);
            tek.Max = 4; tek.Hp = 4; tek.Armor = armor;
            Src.ClearHover();
            var layer = ((Canvas)typeof(RaidBoard3D).GetField("screenLabelCanvas", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board)).transform;
            float px = layer.GetComponent<Canvas>().scaleFactor;
            var owned = (Dictionary<int, RaidWorldLabel>)typeof(RaidBoard3D).GetField("damageBoxes", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board);
            int hp = 4, open = 0, boxed = 0, worded = 0, stale = 0, closed = 0, covered = 0, twice = 0, cardStale = 0;
            bool plated = armor > 0, hit = false, over = false;
            float off = 0, rise = 0, sunk = 0, openedAt = 0, closedAt = 0, held = 0;
            RaidWorldLabel stamp = null; float stampAt = 0;
            RaidIntentLayer.Arrow Shot() => board.IntentLayer[board.IntentOverlay[shot.Unit]];
            void OnFx(Baskin.Fx fx, int index, int count)
            {
                if (fx.K == "attack" && hit && !over) { over = true; closedAt = Time.time; }
                if (fx.Unit != tek.Id || over) return;
                if (fx.K == "dmg") hp -= fx.N; else if (fx.K == "plate") plated = false; else return;
                if (!hit) openedAt = Time.time;
                hit = true;
            }
            // Ölçüm tuval çizilirken: canlandırmaların ve LateUpdate'in ardından
            void Sample()
            {
                if (hit && held == 0 && board.IntentOverlay.ContainsKey(shot.Unit) && !Shot().Beam) held = Time.time - openedAt;
                if (owned.TryGetValue(tek.Id, out var own) && own != null)
                {
                    boxed++;
                    // Çapası karenin 1,1 yüksekliğinde; ortası oradan (0, 27) px ve yükselişi kadar (0 … 26 px). Ekranın üst kenarında kutu içeri çekilebilir:
                    // kayma çekilmiş yerinden ölçülür
                    var anchor = (Vector2)board.Camera.WorldToScreenPoint(RaidBoard3D.W(tek.X, tek.Y) + Vector3.up * 1.1f);
                    var from = (own.ScreenBounds.center - (Vector2)board.Camera.WorldToScreenPoint(own.transform.position)) / px;
                    float up = from.y - 27;
                    off = Mathf.Max(off, Mathf.Max(((Vector2)board.Camera.WorldToScreenPoint(own.Anchor) - anchor).magnitude / px, Mathf.Abs(from.x), -up, up - 26));
                    if (own != stamp) { stamp = own; stampAt = up; }
                    sunk = Mathf.Max(sunk, stampAt - up); stampAt = up; rise = Mathf.Max(rise, up);
                }
                // Evrede başka hedefler de vurulabilir (nesneler); üst üste binen iki kutu olmaz
                var at = Enumerable.Range(0, layer.childCount).Select(i => layer.GetChild(i).gameObject).Where(g => g.activeSelf && g.name == "Damage box").Select(g => g.GetComponent<RaidScreenLabel>().ScreenBounds.center).ToList();
                for (int i = 0; i < at.Count; i++) for (int j = 0; j < i; j++) if ((at[i] - at[j]).magnitude < 5 * px) twice++;
                if (!hit || over || !Src.Executing || board.LabelFocus.ActiveMachine == 0) return;
                RaidWorldLabel tag = null;
                foreach (var l in board.VisibleLabels) if (l.unit == tek.Id && l.name == "Unit HP") tag = l.label;
                if (tag == null) { closed++; return; }
                open++;
                if (tag.Health != hp || tag.Plated != plated) stale++;
                // Ek5-E5a: kişi kartının verisi de aynı karede (plaka kırıldığı karede kalkar, can düştüğü karede düşer)
                var person = Src.Current.Team.Single(t => t.Letter == Baskin.UnitKey(B, tek));
                if (person.Hp != hp || person.Armor > 0 != plated) cardStale++;
                for (int i = 0; i < layer.childCount; i++)
                {
                    var g = layer.GetChild(i).gameObject;
                    if (!g.activeSelf || g.name != "Effect popup") continue;
                    worded++;
                    if (g.GetComponent<RaidScreenLabel>().ScreenBounds.Overlaps(tag.ScreenBounds)) covered++;
                }
            }
            board.EffectPlaying += OnFx;
            Canvas.willRenderCanvases += Sample;
            try { yield return K.EndTurnConfirmed(Src); }
            finally { board.EffectPlaying -= OnFx; Canvas.willRenderCanvases -= Sample; }
            Debug.Log("[Ek5-D4] zırh " + armor + ": etiket " + open + " kare açık (" + (over ? closedAt - openedAt : 0).ToString("0.00") + " sn, sıradaki hamleye dek), can " + hp + (plated ? " plakalı" : "") +
                "; eski değer " + stale + ", kapalı " + closed + "; kutu " + boxed + " kare, en çok kayma " + off.ToString("0.000") + " px, yükseliş " + rise.ToString("0.0") + " px; yazı " + worded + " kare, etiketi örten " + covered + "; ışın ve kutu " + held.ToString("0.000") + " sn etkin");
            Assert.IsTrue(hit, "uzman vurulmadı (tohum 79 sabit; kurulum boşa düştü)");
            Assert.AreEqual(armor > 0 ? 4 : 3, hp, "plaka darbeyi karşılar");
            // Ek5-D7a: plakanın karşıladığı atış da hasardaki kadar etkin (0,6 sn × tahtanın adımı 0,24 / 0,32)
            Assert.AreEqual(0.45f, held, 0.1f, "darbeden sonra ışın ve sıra kutusu"); Assert.Greater(held, 0.44f);
            Assert.Greater(open, 5); Assert.AreEqual(0, closed, "hamle bitmeden kapandı"); Assert.AreEqual(0, stale, "eski can ya da plaka"); Assert.AreEqual(0, cardStale, "kartın verisi etiketten geri kaldı");
            Assert.AreEqual(0, covered, "yazı etiketi örttü"); Assert.AreEqual(0, twice, "iki kutu");
            if (armor == 0) { Assert.Greater(boxed, 5); Assert.Less(off, 0.1f, "damga tasarımın yerinde"); Assert.Greater(rise, 5, "damga yükselir"); Assert.Less(sunk, 0.1f, "damga geri inmez"); }
            else { Assert.AreEqual(0, boxed, "plaka karşıladı: hasar kutusu yok"); Assert.Greater(worded, 5, "PLAKA KIRILDI"); }
            var end = Src.State.Units.Single(u => u.Id == tek.Id);
            Assert.AreEqual((hp, plated), (end.Hp, end.Armor > 0), "etiketin yürüdüğü değer Core'un sonucuyla aynı");
            // Evre sonunda kart Core'un sonucunu yazar: canı ve zırh kalkanı
            Src.Select(Baskin.UnitKey(Src.State, end));
            yield return null;
            var card = Object.FindObjectsByType<RaidPersonCardView>(FindObjectsSortMode.None).Single();
            T Part<T>(string field) => (T)typeof(RaidPersonCardView).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(card);
            Assert.AreEqual(end.Hp, Part<SteelPartGraphic[]>("pips").Count(p => p.isActiveAndEnabled && p.Kind == SteelPartGraphic.PartKind.Pip), "dolu can kareleri");
            Assert.AreEqual(end.Armor > 0, Part<UnityEngine.UI.Image>("shield").gameObject.activeSelf, "zırh kalkanı");
        }

        static readonly FieldInfo Shade = typeof(RaidScreenLabel).GetField("shade", BindingFlags.Instance | BindingFlags.NonPublic);
        /// <summary>Makinenin görünen sıra kutusu parlıyor mu (sırası gelenin kırmızı parıltısı); kutusu görünmüyorsa null.</summary>
        static bool? Glows(int unit)
        {
            foreach (var l in K.Board.VisibleLabels)
                if (l.unit == unit && l.name == "Order flag") { var shade = (UnityEngine.UI.Image)Shade.GetValue(l.label.Box); return shade.gameObject.activeSelf && shade.sprite == l.label.Style.orderGlow; }
            return null;
        }

        /// <summary>Ek5-D2b: görünen etiket, yürüyen, itilen ve hamle yapan biriminin üstünde kalır (her çizilen karede, sıçraması hariç); makine
        /// evresinde sırası gelen makinenin sıra kutusu kırmızı parlar, evre bitince hiçbiri. Seçim etiketi açmadığından yürüyenin etiketi vurulmuş gibi açık
        /// tutulur (oyunda vurulup itilen).</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator VisibleLabel_StaysOverItsUnit_WalkingPushedAndActing()
        {
            yield return K.OpenRaid();
            var board = K.Board;
            yield return BoardPlayKit.MoveMouse(new Vector2(2, 2));
            var B = Src.State;
            // Ölçüm tuval çizilirken: canlandırmaların ve LateUpdate'in ardından
            int samples = 0, moving = 0;
            float worst = 0;
            string where = "";
            int kept = 0;
            void Sample()
            {
                if (kept != 0 && !board.LabelFocus.WasHit(kept)) { var f = board.LabelFocus; f.RecentHits = new[] { kept }; board.SetLabelFocus(f); }
                foreach (var l in board.VisibleLabels)
                {
                    var piece = l.unit == 0 ? null : board.UnitPiece(l.unit);
                    if (piece == null || !piece.gameObject.activeSelf) continue;
                    samples++;
                    Vector3 p = piece.transform.position, tile = RaidBoard3D.W(l.x, l.y), a = l.label.Anchor;
                    if (new Vector2(p.x - tile.x, p.z - tile.z).magnitude > .05f) moving++;
                    float off = new Vector2(a.x - p.x, a.z - p.z).magnitude;
                    if (off > worst) { worst = off; where = l.name + " " + l.unit + " " + p + " ↔ " + a; }
                }
            }
            void Check(string what, int minimum)
            {
                Debug.Log("[Ek5-D2b] " + what + ": " + samples + " örnek, " + moving + " yolda, en çok " + worst.ToString("0.0000") + " " + where);
                Assert.Less(worst, 1e-3f, what + ": etiket birimden ayrıldı, " + where); Assert.GreaterOrEqual(moving, minimum, what + ": yolda ölçülen kare");
                samples = moving = 0; worst = 0;
            }
            var glows = new List<bool>();
            void OnFx(Baskin.Fx fx, int index, int count) { if (fx.K == "attack" || fx.K == "flooded") acting = fx.Unit; }
            void Turn() { if (acting != 0 && Src.Executing) { if (Glows(acting) is bool lit) glows.Add(lit); } }
            Canvas.willRenderCanvases += Sample;
            Canvas.willRenderCanvases += Turn;
            board.EffectPlaying += OnFx;
            try
            {
                // Yürüyüş: seçili uzman en uzak kareye
                var tek = FirstSlot();
                Src.Select(Baskin.UnitKey(B, tek));
                kept = tek.Id;
                yield return BoardPlayKit.Frames(2);
                var goal = Baskin.Reachable(B, tek).OrderByDescending(p => Mathf.Abs(p.X - tek.X) + Mathf.Abs(p.Y - tek.Y)).First();
                CollectionAssert.Contains(Labels(tek.Id), "Unit HP");
                K.ClickTile(goal.X, goal.Y);
                yield return null;
                yield return K.Settle(Src, "yürüyüş");
                Assert.AreEqual((goal.X, goal.Y), (tek.X, tek.Y), "yürümedi");
                Check("yürüyüş", 5);
                // İtme: aynı uzman bir kare (Core'un push efektinin canlandırması)
                var to = K.FreeNeighbor(B, new Baskin.Pt(tek.X, tek.Y), true);
                var push = new Baskin.Fx { K = "push", Unit = tek.Id, X = tek.X, Y = tek.Y };
                tek.X = to.X; tek.Y = to.Y;
                yield return null;
                CollectionAssert.Contains(Labels(tek.Id), "Unit HP");
                yield return board.Animate(B, new List<Baskin.Fx> { push }, false);
                yield return null;
                Check("itme", 3);
                kept = 0;
                Src.ClearHover();
                // Makine evresi: sırası gelenlerin hamlesi
                AnIntent();
                yield return K.EndTurnConfirmed(Src);
                Check("makine evresi", 0);
            }
            finally { Canvas.willRenderCanvases -= Sample; Canvas.willRenderCanvases -= Turn; board.EffectPlaying -= OnFx; acting = 0; }
            Debug.Log("[Ek5-D2b] sırası gelenin kutusu: " + glows.Count(g => g) + " / " + glows.Count + " karede parlak");
            CollectionAssert.Contains(glows, true, "sırası gelen makinenin kutusu parlamadı");
            foreach (var u in B.Units.Where(u => u.Side == 'e' && Baskin.OnBoard(u)))
            {
                board.SetExternalHover((u.X, u.Y));
                yield return BoardPlayKit.Frames(2);
                CollectionAssert.Contains(Labels(u.Id), "Unit HP", "üstüne gelinen " + u.Type); Assert.AreNotEqual(true, Glows(u.Id), "evre bitti, " + u.Type);
            }
            board.SetExternalHover(null);
        }
        int acting;

        /// <summary>Ek5-S108 b: sol ve sağ Alt + Enter emri iletmez (onay açılmaz, açıksa onaylanmaz, tur bitmez) ama sıra kutularını açık tutar; Alt bırakılınca
        /// Enter yine önce sorar, sonra iletir. Gerçek klavye yolu (<c>RaidHudView.Update</c>).</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator AltEnter_DoesNotSendTheOrder_EnterAloneDoes()
        {
            yield return K.OpenRaid();
            yield return K.Settle(Src, "açılış");
            int commands = BoardPlayKit.Sim.Record.commands.Count;
            (int, string, int, bool, string) Now() => (Src.State.Turn, Src.State.Phase, Src.State.Log.Count, Src.Executing, Src.Current.OpenPanel);
            var before = Now();
            IEnumerator Both(Key alt, bool confirm)
            {
                string what = alt + " + Enter" + (confirm ? ", onay açıkken" : "");
                yield return Hold(alt);
                yield return Hold(alt, Key.Enter);
                Assert.IsTrue(Keyboard.current.enterKey.isPressed && Keyboard.current.altKey.isPressed, what + ": tuşlar basılı değil");
                Orders(true, what);
                yield return Hold(alt);
                yield return Hold();
                yield return BoardPlayKit.Frames(3);
                Assert.AreEqual(confirm, Src.Current.EndConfirm, what + ": onay");
                Assert.AreEqual(before, Now(), what + ": tur, evre, telsiz, makineler, panel");
                Orders(false, what + " bırakıldı");
            }
            foreach (var alt in new[] { Key.LeftAlt, Key.RightAlt }) yield return Both(alt, false);
            yield return Hold(Key.Enter);
            yield return Hold();
            Assert.IsTrue(Src.Current.EndConfirm, "Enter tek başına sorar (hakkı duran uzman var)");
            Assert.AreEqual(before, Now(), "soru turu bitirmez");
            foreach (var alt in new[] { Key.LeftAlt, Key.RightAlt }) yield return Both(alt, true);
            yield return Hold(Key.Enter);
            yield return Hold();
            Assert.IsTrue(Src.Executing || Src.State.Turn != before.Item1, "Enter onayı verir, emir gider");
            yield return K.Settle(Src, "makine evresi");
            Assert.AreEqual(before.Item1 + 1, Src.State.Turn, "tek tur ilerledi");
            Assert.AreEqual(commands, BoardPlayKit.Sim.Record.commands.Count, "kayda komut yazılmaz (oda raporu baskının sonunda)");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator AltHeld_ReachesTheBoard_MachinePhaseMarksTheTurn()
        {
            yield return K.OpenRaid();
            var hud = Object.FindFirstObjectByType<RaidHudView>();
            int commands = BoardPlayKit.Sim.Record.commands.Count, hist = Src.State.Hist.Count, log = Src.State.Log.Count;
            yield return Hold();
            Orders(false, "boşta");
            foreach (var alt in new[] { Key.LeftAlt, Key.RightAlt })
            {
                yield return Hold(alt);
                Assert.IsTrue(hud.OrdersHeld, alt + " basılı");
                Orders(true, alt + " basılı");
                yield return BoardPlayKit.Frames(5);
                Orders(true, alt + " basılı kaldıkça");
                yield return Hold();
                Orders(false, alt + " bırakıldı");
            }
            yield return Hold(Key.LeftAlt, Key.Tab);
            Orders(false, "Alt + Tab");
            // Seçim ve üstüne gelme Alt basılıyken de işler; duraklatma kapatır (Esc: önce seçim kalkar, sonra duraklar)
            yield return Hold(Key.LeftAlt);
            var tek = FirstSlot();
            Src.Select(Baskin.UnitKey(Src.State, tek));
            Src.Hover(new Vector2Int(6, 1));
            Assert.AreEqual(tek.Id, K.Board.LabelFocus.SelectedUnit, "seçili birim tahtada");
            Assert.AreEqual((6, 1), K.Board.LabelFocus.HoverTile, "üstüne gelinen kare tahtada");
            Orders(true, "seçimle birlikte");
            Src.ClearSelection();
            for (int i = 0; i < 3 && !Src.Current.Paused; i++) Src.Cancel();
            Assert.IsTrue(Src.Current.Paused, "duraklamadı");
            yield return BoardPlayKit.Frames(2);
            Orders(false, "duraklatma");
            Src.Cancel();
            yield return BoardPlayKit.Frames(2);
            Orders(true, "devam, Alt hâlâ basılı");
            yield return Hold();
            Orders(false, "bırakıldı");
            Assert.AreEqual(commands, BoardPlayKit.Sim.Record.commands.Count, "Alt kayda yazılmaz");
            Assert.AreEqual(hist, Src.State.Hist.Count, "hamle yok");
            Assert.AreEqual(log, Src.State.Log.Count, "telsiz satırı yok");

            // ---- makine evresi: sırası gelen makine ve vurulanlar (hasar ya da plaka), hamle bitince boş
            var turns = new List<(int fx, int focus)>();
            var hits = new List<(int unit, bool marked)>();
            var stages = new List<RaidLabelFocus.Stage>();
            void OnFx(Baskin.Fx fx, int index, int count)
            {
                var f = K.Board.LabelFocus;
                stages.Add(f.Phase);
                if (fx.K == "attack" || fx.K == "flooded") { turns.Add((fx.Unit, f.ActiveMachine)); Assert.IsFalse(f.RecentHits?.Length > 0, "yeni hamlede eski vuruş kalmaz"); }
                if ((fx.K == "dmg" || fx.K == "plate") && fx.Unit > 0) hits.Add((fx.Unit, f.WasHit(fx.Unit)));
            }
            // Kurulum: bir uzman, atış niyetinin hedef karesine konur (vuruş gelsin)
            ShotAt(Src.State, tek);
            Src.ClearHover();
            K.Board.EffectPlaying += OnFx;
            try { yield return K.EndTurnConfirmed(Src); }
            finally { K.Board.EffectPlaying -= OnFx; }
            Debug.Log("[Ek5-D1a] makine hamlesi " + turns.Count + ", vuruş " + hits.Count + ", tohum " + BoardPlayKit.Sim.S.Seed);
            Assert.IsNotEmpty(turns, "makine hamlesi gelmedi");
            foreach (var (fx, focus) in turns) Assert.AreEqual(fx, focus, "sırası gelen makine");
            Assert.IsNotEmpty(hits, "atış hedefindeki uzman vurulmadı (tohum 79 sabit; kurulum boşa düştü)");
            Assert.IsTrue(hits.All(h => h.marked), "vurulan birim odakta");
            Assert.IsTrue(stages.All(p => p == RaidLabelFocus.Stage.Machines), "evre");
            var after = K.Board.LabelFocus;
            Assert.AreEqual(0, after.ActiveMachine, "evre bitti: etkin makine yok");
            Assert.IsNull(after.RecentHits, "evre bitti: vuruş etiketi kalmaz");
            Assert.AreNotEqual(RaidLabelFocus.Stage.Machines, after.Phase);
            Assert.AreEqual(Src.LabelFocus, after, "tahtadaki odak kaynağınkiyle aynı");
        }
    }
}
