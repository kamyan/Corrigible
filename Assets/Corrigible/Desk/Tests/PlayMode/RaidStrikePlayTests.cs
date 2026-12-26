using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Audio;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using K = Corrigible.Desk.Tests.FacilityPlayKit;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Baskın canlandırmaları oyunda (geliştiricinin isteği, 25 Aralık 2026): dronun atışında efekt takımı çizer ve o sırada nişan hattı
    /// gizlidir, vurulan sarsılır; ekrana gelen telsiz satırı <see cref="SoundBank.raidVoices"/>'tan bir klip çalar. Dron ve niyeti test
    /// kurulumudur; tur sonu gerçek yoldan.
    /// </summary>
    public sealed class RaidStrikePlayTests
    {
        [UnitySetUp] public IEnumerator Setup() { yield return K.OpenRaid(); }
        [UnityTearDown] public IEnumerator Teardown() { yield return K.UnloadRaid(); yield return BoardPlayKit.TearDown(); }

        [UnityTest]
        public IEnumerator DroneShot_IsSeenFlying_VictimShakes_RadioTalks()
        {
            var src = K.Live;
            K.Calm(src); K.Floor(src); K.Park(src);
            var target = K.Standing(src.State)[0];
            target.Armor = 0; target.Ice = 0;
            var foe = K.AddMachine(src, "dron", target.X, target.Y - 3);
            foe.Order = 1; foe.Intent = new Baskin.Intent { Kind = "shoot", Dir = 2, Range = 8 };
            src.ClearHover();
            yield return K.Settle(src, "kurulum");
            var board = K.Board;
            Assert.Greater(board.IntentLayer.Count, 0, "nişan hattı çizili");
            var clips = Resources.FindObjectsOfTypeAll<SoundBank>().First().raidVoices;
            Assert.IsNotEmpty(clips, "telsiz klipleri");

            int drawn = 0; bool hidden = false, shaken = false, talked = false;
            int turn = src.State.Turn;
            src.EndTurn(); if (src.Current.EndConfirm) src.EndTurn();
            float until = Time.realtimeSinceStartup + 20f;
            while ((src.Executing || src.Busy || src.State.Turn == turn && src.State.Phase == "player") && Time.realtimeSinceStartup < until)
            {
                drawn = Mathf.Max(drawn, board.FxKit.Live);
                hidden |= board.FxKit.Live > 2 && Enumerable.Range(0, board.IntentLayer.Count).Any(i => board.IntentLayer[i].Hide);
                shaken |= board.UnitPiece(target.Id) != null && board.UnitPiece(target.Id).Knocked;
                talked |= Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Any(s => s.isPlaying && clips.Contains(s.clip));
                yield return null;
            }
            Assert.IsFalse(src.Executing, "makine evresi bitmedi");
            Assert.Greater(drawn, 5, "namlu, mermi ve isabet çizildi");
            Assert.IsTrue(hidden, "mermi uçarken nişan hattı gizli");
            Assert.IsTrue(shaken, "vurulan sarsıldı");
            Assert.IsTrue(talked, "telsiz satırı bir konuşma klibi çaldı");
        }

        /// <summary>
        /// Sis durumdan çizilir (SonSalter_BaskinYenileme): tahta yeniden kurulunca (yükleme, oda değişimi) efektler silinir ve yalnız
        /// durumdaki sis geri gelir; o da kalkınca tahtada efekt kalmaz.
        /// </summary>
        [UnityTest]
        public IEnumerator Fog_ComesBackFromTheState_AndLeavesNothingBehind()
        {
            var src = K.Live; var board = K.Board; var B = src.State;
            K.Calm(src); K.Floor(src); K.Park(src);
            void Draw() { board.Build(B); board.Sync(B, src.MarksFor(src.Current)); }
            Draw(); yield return null;
            Assert.AreEqual(0, board.FxKit.Live, "temiz tahta");
            B.Cells[3, 3].Smoke = true;
            Draw(); yield return null;
            Assert.IsTrue(board.FxKit.HasFog(3 * Baskin.N + 3), "sis durumdan");
            board.FxKit.BlastCross(RaidBoard3D.W(5, 5), new List<Vector3> { RaidBoard3D.W(5, 5) });
            Draw(); yield return null;
            Assert.IsTrue(board.FxKit.HasFog(3 * Baskin.N + 3), "kuruluştan sonra yine var");
            Assert.AreEqual(1, board.FxKit.Live, "patlama kuruluştan sonra kalmaz, yalnız sis");
            B.Cells[3, 3].Smoke = false;
            Draw(); yield return null;
            Assert.AreEqual(0, board.FxKit.Live, "sis kalkınca tahtada efekt yok");
            board.FxKit.Clear();
            Assert.AreEqual(0, board.FxKit.Live);
        }

        static T Get<T>(object on, string field) => (T)on.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(on);

        /// <summary>Sakin tahta: makine ve olay yok, ekip köşede, ortadaki kareler düz zemin (kepenk de).</summary>
        static Baskin.BState Empty(LiveRaidDataSource src)
        {
            var B = src.State;
            K.Calm(src); K.Floor(src); K.Park(src);
            B.Ev = null;
            for (int y = 1; y <= 5; y++) for (int x = 1; x <= 6; x++) B.Cells[y, x].T = "floor";
            return B;
        }

        /// <summary>
        /// Süren efektler durumdan önce bitmez, sonra da kalmaz: eski buz artısı, merkezi komşu artının koluyla buzlu kalsa da çözülür; geri
        /// alınan hamlenin patlaması ve sönük ışıkları hemen kalkar, durumdaki sis ve buz geri gelir; açılırken kalkan sisin açılışı da söner.
        /// </summary>
        [UnityTest]
        public IEnumerator ExpiredIce_UndoneMove_AndClearedFog_LeaveTheBoard()
        {
            var src = K.Live; var board = K.Board; var kit = board.FxKit;
            var B = Empty(src);
            var foe = K.AddMachine(src, "kirag", 6, 1);
            void Draw() { var m = src.MarksFor(src.Current); m.Hazards = Baskin.Hazards(B); board.Sync(B, m); }
            void Frost(int x, int y, int until) { foreach (var p in Baskin.BlastArea(x, y).Append(new Baskin.Pt(x, y))) B.Cells[p.Y, p.X].FrostUntil = Math.Max(B.Cells[p.Y, p.X].FrostUntil, until); }
            var crosses = Get<HashSet<int>>(board, "iceKeys");
            var ices = Get<Dictionary<int, RaidFxKit.Effect>>(kit, "ices");

            // 1 · iki artı yan yana: eskisinin merkezi yenisinin kolu
            int older = 3 * Baskin.N + 3, newer = 3 * Baskin.N + 4;
            Frost(3, 3, B.Turn); Frost(4, 3, B.Turn + 1);
            board.Build(B); Draw();
            CollectionAssert.AreEquivalent(new[] { older, newer }, crosses, "iki artı da çizili");
            var melting = ices[older]; var kept = ices[newer];
            B.Turn++;
            Draw();
            Assert.IsTrue(Baskin.Frosted(B, 3, 3), "kurulum: eski merkez hâlâ buzlu");
            CollectionAssert.AreEquivalent(new[] { newer }, crosses, "süresi dolan artı kalktı");
            CollectionAssert.AreEquivalent(new[] { newer }, ices.Keys);
            Assert.AreSame(kept, ices[newer], "süren artı yeniden kurulmaz");
            yield return BoardPlayKit.WaitFor(() => !melting.Alive, 3, "eski artı çözülmedi");

            // 2 · EMP yiyen makine sönükken hamle geri alınır
            B.Cells[1, 1].Smoke = true;
            var piece = board.UnitPiece(foe.Id);
            yield return board.Animate(B, new List<Baskin.Fx> { new Baskin.Fx { K = "emp", X = foe.X, Y = foe.Y } }, false);
            yield return BoardPlayKit.WaitFor(() => Get<float>(piece, "lights") < 0.1f, 3, "EMP ışıkları söndürmedi");
            kit.BlastCross(RaidBoard3D.W(5, 5), new List<Vector3> { RaidBoard3D.W(5, 5) });
            Assert.Greater(kit.Live, 5, "kurulum: süren efektler");
            board.ForgetWrecks();
            Assert.AreEqual(0, kit.Live, "geri alınan hamlenin efekti ve izi kalmaz");
            Assert.AreEqual(1f, Get<float>(piece, "lights"), "ışıklar hemen açılır");
            Draw();
            Assert.IsTrue(kit.HasFog(Baskin.N + 1), "sis durumdan geri gelir");
            CollectionAssert.AreEquivalent(new[] { newer }, crosses, "buz durumdan geri gelir");
            Assert.AreEqual(2, kit.Live, "yalnız durumdaki sis ve buz");
            yield return BoardPlayKit.WaitSeconds(0.3f);
            Assert.AreEqual(1f, Get<float>(piece, "lights"), "eski sönme sürmez");

            // 3 · sis açılırken kalkar
            int key = 5 * Baskin.N + 6;
            kit.Fog(RaidBoard3D.W(6, 5), key, true);
            var opening = Get<Dictionary<int, RaidFxKit.Effect>>(kit, "openings")[key];
            Assert.IsTrue(opening.Alive && kit.HasFog(key), "sis açılıyor");
            Assert.Less(Get<float>(opening, "FadeAt"), 0, "kurulum: açılış sönmüyor");
            kit.ClearFog(key);
            Assert.IsFalse(kit.HasFog(key));
            Assert.GreaterOrEqual(Get<float>(opening, "FadeAt"), 0, "açılış bulutu da söner");
            yield return BoardPlayKit.WaitFor(() => !opening.Alive, 3, "açılış bulutu kalkmadı");
        }

        /// <summary>
        /// Sızmacı insandır: düşer ve tahtadan kalkar, patlama ve yanık izi yoktur. Tutsak kilitleyicinin çenesi, makine niyetsiz kaldığı
        /// (<c>Idle</c>) sürece hedefin ayağında durur; robotun itme önizlemesindeki soluk kopyasında çene yuvasındadır.
        /// </summary>
        [UnityTest]
        public IEnumerator Turncoat_FallsWithoutABlast_CaptiveClampHolds_GhostKeepsItsJaw()
        {
            var src = K.Live; var board = K.Board; var kit = board.FxKit;
            var B = Empty(src);
            var foe = K.AddMachine(src, "bakim", 5, 3);
            var locker = K.AddMachine(src, "kilit", 2, 3);
            locker.Side = 'p'; locker.Class = Baskin.ClassCaptive; locker.Owner = 0; locker.Turns = 3;
            var mole = K.Standing(B).Last();
            mole.Side = 'e';
            Assert.IsTrue(Baskin.IsTurncoat(mole) && Baskin.IsCaptive(locker), "kurulum");
            void Draw() => board.Sync(B, src.MarksFor(src.Current));
            board.Build(B); Draw();
            yield return null;
            Assert.AreEqual(0, kit.Live, "temiz tahta");

            // Sızmacının düşüşü
            var body = board.UnitPiece(mole.Id);
            mole.Hp = 0; mole.Dead = true;
            bool done = false, gone = false, down = false; int most = 0;
            IEnumerator Die()
            {
                yield return board.Animate(B, new List<Baskin.Fx> { new Baskin.Fx { K = "die", Unit = mole.Id, X = mole.X, Y = mole.Y } }, false);
                down = body.Down; gone = !body.gameObject.activeSelf; done = true;
            }
            board.StartCoroutine(Die());
            yield return BoardPlayKit.WaitFor(() => { most = Mathf.Max(most, kit.Live); return done; }, 5, "düşüş bitmedi");
            Assert.AreEqual(0, most, "patlama ve yanık izi yok");
            Assert.IsTrue(down, "insan gibi düştü");
            Assert.IsTrue(gone, "tahtadan kalktı");

            // Tutsağın kilidi: Core hedefi Idle yapar, Locked değil
            var piece = board.UnitPiece(locker.Id); var target = board.UnitPiece(foe.Id);
            var home = piece.Jaw.localPosition; var turn = piece.Jaw.localRotation;
            float Off() { var d = piece.Jaw.position - target.transform.position; d.y = 0; return d.magnitude; }
            foe.Idle = true;
            yield return board.Animate(B, new List<Baskin.Fx>
            {
                new Baskin.Fx { K = "command", X = foe.X, Y = foe.Y, Unit = locker.Id, Obj = "kilit" },
                new Baskin.Fx { K = "lock", X = foe.X, Y = foe.Y, Unit = foe.Id },
            }, false);
            Draw();
            yield return BoardPlayKit.Frames(2);
            var clamps = Get<IDictionary>(board, "clamps");
            Assert.IsTrue(clamps.Contains(foe.Id), "kilit eşitlemeden sonra da sürer");
            Assert.Less(Off(), 0.05f, "çene hedefin ayağında");

            // Çenesi dışarıdaki robotun itme önizlemesi
            board.SetPreview(Array.Empty<(float, float, string, Color)>(), new[] { (locker.X, locker.Y, locker.X, locker.Y + 1) });
            var ghost = Get<List<GameObject>>(board, "ghosts")[0].GetComponent<RaidPiece>();
            Assert.Greater(Vector3.Distance(piece.Jaw.position, piece.Jaw.parent.TransformPoint(home)), 1, "robotun kendi çenesi dışarıda");
            Assert.Less(Vector3.Distance(ghost.Jaw.localPosition, home), 1e-4f, "soluk kopyanın çenesi yuvasında");
            Assert.Less(Quaternion.Angle(ghost.Jaw.localRotation, turn), 0.1f);
            board.ClearPreview();

            foe.Idle = false;
            Draw();
            Assert.AreEqual(0, clamps.Count, "kilit bitince çene döner");
            Assert.Less(Vector3.Distance(piece.Jaw.localPosition, home), 1e-4f, "çene yuvasında");
        }
    }
}
