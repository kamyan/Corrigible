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
using UnityEngine.TestTools;
using UnityEngine.UI;
using K = Corrigible.Desk.Tests.FacilityPlayKit;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Telsiz kutusu oyunda (SonSalter_TelsizKonusmalari §9'un denetim listesi): kutunun altındaki kare gerçek fareyle tıklanır; makine evresinde
    /// kutu kapanıp açılmaz, satır sırası gelen makineyle aynı karede değişir, vuruş darbeyle gelir, ardından ekip konuşur; EMRİ İLET'ten sonra
    /// kısa bekleme, Boşluk'la yok; duraklatınca kutu donar; dönüşte satır kamera geri çekilirken gelir. Asset dengesi, tohum sabit.
    /// </summary>
    public sealed class RaidRadioPlayTests
    {
        [UnitySetUp] public IEnumerator Setup() { RaidRadioText.Reset(); yield return K.OpenRaid(); }
        [UnityTearDown] public IEnumerator Teardown() { yield return K.UnloadRaid(); yield return BoardPlayKit.TearDown(); }

        static RadioCaptionView Box => Object.FindFirstObjectByType<RaidHudView>().Radio;
        static Rect OnScreen(Component c) { var p = new Vector3[4]; ((RectTransform)c.transform).GetWorldCorners(p); return Rect.MinMaxRect(p[0].x, p[0].y, p[2].x, p[2].y); }

        /// <summary>Düz oda, ekip sol altta; ilk kişinin üç kare üstünde aşağı ateş eden dron (oynama sırası 1). Kurulum.</summary>
        static Baskin.Unit Shooter(LiveRaidDataSource src)
        {
            K.Calm(src); K.Floor(src); K.Park(src);
            var target = K.Standing(src.State)[0];
            target.Armor = 0; target.Ice = 0;   // vuruş plakada ya da buzda kalmasın: hasar sayısı darbeyle gelir
            var foe = K.AddMachine(src, "dron", target.X, target.Y - 3);
            foe.Order = 1; foe.Intent = new Baskin.Intent { Kind = "shoot", Dir = 2, Range = 8 };
            typeof(RaidDataSource).GetMethod("CaptureRoster", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(src, null);
            src.ClearHover();
            return foe;
        }

        static IEnumerator EndTurn(LiveRaidDataSource src, System.Action sample)
        {
            int turn = src.State.Turn;
            src.EndTurn();
            if (src.Current.EndConfirm) src.EndTurn();
            float until = Time.realtimeSinceStartup + 15f;
            while ((src.Executing || src.Busy || src.State.Turn == turn && src.State.Phase == "player") && Time.realtimeSinceStartup < until)
            {
                if (src.Executing) sample?.Invoke();
                yield return null;
            }
            Assert.IsFalse(src.Executing, "makine evresi bitmedi");
            yield return K.Settle(src, "makine evresi");
        }

        [UnityTest]
        public IEnumerator MachinePhase_HoldsTheBox_ChangesWithTheMachine_AndTheHitLandsWithTheStrike()
        {
            var src = K.Live; var foe = Shooter(src); var box = Box;
            yield return K.Settle(src, "kurulum");
            bool opened = false, blinked = false, lineOnAttack = false, hitEarly = false, hitOnDamage = false;
            RadioLine line = null;
            var trace = new System.Text.StringBuilder();
            void OnFx(Baskin.Fx fx, int i, int n)
            {
                var shown = box.Queue.Shown;
                trace.Append(" ").Append(i).Append(':').Append(fx.K).Append('/').Append(fx.Unit).Append(" kutu=").Append(shown?.Voice).Append(shown?.Hit != null ? "+vuruş" : "").Append(ReferenceEquals(shown, line) ? "=" : "");
                if (fx.K == "attack" && fx.Unit == foe.Id) { line = shown; lineOnAttack = shown != null && shown.Voice == RadioVoice.Machine; hitEarly = shown?.Hit != null; }
                if (fx.K == "dmg" && line != null && line.Hit != null && ReferenceEquals(box.Queue.Shown, line)) hitOnDamage = true;
            }
            src.Board.EffectPlaying += OnFx;
            try
            {
                yield return EndTurn(src, () => { if (box.Group.alpha >= .999f) opened = true; else if (opened) blinked = true; });
            }
            finally { src.Board.EffectPlaying -= OnFx; }
            Assert.IsTrue(opened, "evrede kutu açık");
            Assert.IsFalse(blinked, "makine evresinde kutu kapanıp açılmaz");
            Assert.IsTrue(lineOnAttack, "satır makinenin sırası geldiği karede değişti");
            Assert.IsFalse(hitEarly, "vuruş darbeden önce yazılmaz");
            Assert.IsTrue(hitOnDamage, "vuruş darbeyle geldi: " + line?.Text + " · vuruş " + line?.Hit + " ·" + trace);
            StringAssert.StartsWith("1 · ", line.Head);
            var radio = src.Current.Radio;
            int at = radio.IndexOf(line);
            Assert.AreEqual(RadioVoice.Order, radio[at - 1].Voice, "EMRİ İLET'in satırı makineden önce");
            yield return BoardPlayKit.WaitSeconds(1.2f);
            Assert.AreEqual(RadioVoice.Team, radio.Last().Voice, "evreden sonra ekip konuşur");
            Assert.AreSame(radio.Last(), box.Queue.Shown, "ekibin satırı ekranda");
        }

        [UnityTest]
        public IEnumerator TurnOver_WaitsALittle_ButNotInFastMode()
        {
            var src = K.Live; Shooter(src);
            yield return K.Settle(src, "kurulum");
            float start = 0, first = -1;
            void OnFx(Baskin.Fx fx, int i, int n) { if (fx.K == "attack" && first < 0) first = Time.realtimeSinceStartup; }
            src.Board.EffectPlaying += OnFx;
            try
            {
                start = Time.realtimeSinceStartup;
                yield return EndTurn(src, null);
                float normal = first - start;
                Assert.GreaterOrEqual(normal, .75f, "EMRİ İLET'ten sonra kısa bekleme (leadS 0,8)");
                Shooter(src);
                yield return K.Settle(src, "ikinci kurulum");
                first = -1; start = Time.realtimeSinceStartup;
                int turn = src.State.Turn;
                src.EndTurn(); if (src.Current.EndConfirm) src.EndTurn();
                yield return null;
                yield return BoardPlayKit.PressKey(Key.Space);
                yield return BoardPlayKit.WaitFor(() => first >= 0, 5, "makine oynamadı");
                Assert.Less(first - start, normal - .5f, "hızlı kipte bekleme yok: " + (first - start) + " / " + normal);
                yield return BoardPlayKit.WaitFor(() => !src.Executing && !src.Busy, 10, "evre bitmedi");

                // Hızlı kip baskın boyunca açık kalır: sonraki EMRİ İLET'in satırı yine söylenir (sesi RadioSpoken'la), ilk makine ezmez
                Assert.IsTrue(src.Current.FastMachines, "hızlı kip açık kaldı");
                Shooter(src);
                yield return K.Settle(src, "üçüncü kurulum");
                var spoken = new List<RadioLine>();
                void OnSpoken(RadioLine l) => spoken.Add(l);
                Box.Spoken += OnSpoken;
                try
                {
                    first = -1; start = Time.realtimeSinceStartup;
                    yield return EndTurn(src, null);
                }
                finally { Box.Spoken -= OnSpoken; }
                Assert.Less(first - start, normal - .5f, "hızlı kipte bekleme yok");
                var order = spoken.FirstOrDefault(l => l.Voice == RadioVoice.Order);
                Assert.IsNotNull(order, "hızlı kipte EMRİ İLET'in satırı ekrana geldi: " + string.Join(" | ", spoken.Select(l => l.Text)));
                Assert.Less(spoken.IndexOf(order), spoken.FindIndex(l => l.Voice == RadioVoice.Machine), "makineden önce");
            }
            finally { src.Board.EffectPlaying -= OnFx; }
        }

        [UnityTest]
        public IEnumerator TilesUnderTheBox_TakeRealClicks()
        {
            var src = K.Live; K.Calm(src); K.Floor(src); K.Park(src);
            yield return K.Settle(src, "kurulum");
            var box = Box;
            box.Say(new RadioLine { Voice = RadioVoice.Team, Head = "IRIS   /   GELEN", Text = new string('M', 60) });
            yield return BoardPlayKit.WaitSeconds(.3f);
            Assert.AreEqual(1f, box.Group.alpha, .01f, "kutu açık");
            var rect = OnScreen(box.Box);
            var B = src.State;
            // Kutunun içinden tahtaya inen ışının ilk karesi (tahtanın seçimi gibi karelerin çarpıştırıcıları): kutunun altında kalan kare ve o nokta
            Baskin.Pt tile = default; Vector2 p = default; bool found = false;
            for (float sy = rect.yMax - 4; sy > rect.yMin + 4 && !found; sy -= 4)
                for (float sx = rect.xMin + 8; sx < rect.xMax - 8 && !found; sx += 8)
                {
                    var hits = Physics.RaycastAll(src.Board.Camera.ScreenPointToRay(new Vector3(sx, sy, 0)), 200f).OrderBy(h => h.distance).ToArray();
                    var c = hits.Select(h => h.collider.GetComponentInParent<RaidCell>()).FirstOrDefault(r => r != null);
                    if (c == null || Baskin.IsGateTile(B, c.X, c.Y)) continue;
                    tile = new Baskin.Pt(c.X, c.Y); p = new Vector2(sx, sy - 3); found = true;   // kenarın biraz içi
                }
            Assert.IsTrue(found, "kutu tahtanın alt karelerinin üstünde: " + rect);
            // Kurulum: kare boş zemin olur, üstündeki kişi kenara çekilir
            var cell = Baskin.CellAt(B, tile.X, tile.Y);
            cell.T = "floor"; cell.O = null; cell.Vent = 0;
            foreach (var o in B.Units.Where(o => !o.Dead && !o.Out && o.X == tile.X && o.Y == tile.Y).ToList())
            {
                var away = K.FreeNeighbor(B, tile, false);
                var far = K.FreeNeighbor(B, away, false, tile);
                K.Put(o, far.X, far.Y);
            }
            var u = K.Standing(B)[0];
            var from = K.FreeNeighbor(B, tile, true);
            K.Put(u, from.X, from.Y); src.ClearHover();
            yield return K.Settle(src, "kişi yanında");
            src.Select(K.Letter(u));
            yield return null;
            Assert.IsTrue(rect.Contains(p), "tıklanan nokta kutunun içinde");
            yield return BoardPlayKit.MoveMouse(p);
            yield return null;
            Assert.AreEqual(((int, int)?)(tile.X, tile.Y), src.Board.PointerTile, "kutunun altındaki kare fareyle seçilir");
            Assert.IsFalse(BoardPlayKit.RaycastAll(p).Any(h => h.module is GraphicRaycaster), "kutu ışın tutmaz: " + BoardPlayKit.DescribeHits(p));
            yield return BoardPlayKit.LeftClick(p);
            yield return K.Settle(src, "yürüyüş");
            Assert.AreEqual((tile.X, tile.Y), (u.X, u.Y), "kutunun altındaki kareye yürüdü");
            Assert.AreEqual(RadioVoice.Order, box.Queue.Shown.Voice, "emir kutuda");
            yield return BoardPlayKit.PressKey(Key.Tab);
            Assert.AreNotEqual('\0', src.Selected, "kısayol çalışır");
        }

        [UnityTest]
        public IEnumerator Pause_FreezesTheBox()
        {
            var src = K.Live; K.Calm(src); K.Floor(src); K.Park(src);
            yield return K.Settle(src, "kurulum");
            var u = K.Standing(src.State)[0];
            src.Select(K.Letter(u));
            var to = K.FreeNeighbor(src.State, new Baskin.Pt(u.X, u.Y), true);
            src.Move(new Vector2Int(to.X, to.Y));
            yield return K.Settle(src, "yürüyüş");
            src.Undo();
            for (int i = 0; i < 6 && !src.Current.Paused; i++) src.Cancel();
            Assert.IsTrue(src.Current.Paused, "duraklatıldı");
            yield return null;
            var box = Box; var shown = box.Queue.Shown; float age = box.Queue.Age;
            Assert.AreEqual("Düzeltiyorum. Bekle.", shown?.Text);
            yield return BoardPlayKit.WaitSeconds(1f);
            Assert.AreEqual((age, shown), (box.Queue.Age, box.Queue.Shown), "duraklatınca kutu donar");
            src.Cancel();
            Assert.IsFalse(src.Current.Paused);
            yield return BoardPlayKit.WaitSeconds(.2f);
            Assert.Greater(box.Queue.Age, age, "sürdürünce kaldığı yerden");
        }

        [UnityTest]
        public IEnumerator Return_LineArrivesWhileTheCameraPullsBack()
        {
            var src = K.Live;
            yield return K.Escape(src);
            yield return K.WalkOut(src);
            yield return BoardPlayKit.WaitFor(() => src.Current.Finished, 5, "sonuç kartı");
            var line = RadioHandoff.Line;
            Assert.IsNotNull(line, "dönüşün satırı hazır");
            Assert.AreEqual(RadioVoice.Team, line.Voice);
            var crt = Object.FindFirstObjectByType<SiginakCrt>(FindObjectsInactive.Include);
            var rig = Object.FindFirstObjectByType<SiginakCameraRig>(FindObjectsInactive.Include);
            Assert.IsNotNull(crt.Caption, "komuta odasında kutu");
            yield return BoardPlayKit.WaitSeconds(.8f);
            src.Continue();
            bool diving = false, seen = false;
            float until = Time.realtimeSinceStartup + 25f;
            while (!seen && Time.realtimeSinceStartup < until)
            {
                if (rig.Diving) diving = true;
                if (rig.Diving && ReferenceEquals(crt.Caption.Queue.Shown, line)) seen = true;
                yield return null;
            }
            Assert.IsTrue(diving, "kamera geri çekildi");
            Assert.IsTrue(seen, "satır kamera geri çekilirken geldi");
            Assert.IsNull(RadioHandoff.Line, "satır bir kez söylenir");
            Assert.IsFalse(crt.Caption.Group.blocksRaycasts, "masaya tıklamayı engellemez");
            Assert.Less(crt.Caption.Covers.alpha, 1f, "teleks şeridi kutuyla söner");
        }
    }
}
