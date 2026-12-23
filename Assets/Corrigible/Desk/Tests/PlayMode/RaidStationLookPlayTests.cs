using System.Collections;
using System.Collections.Generic;
using Corrigible.Core;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using K = Corrigible.Desk.Tests.FacilityPlayKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Telsiz istasyonunun canlandırması oyunda (22 Aralık 2026; <c>Docs/UI_Rev6/SonSalter_TelsizIstasyonu/PROMPT.md</c> §2): tahtanın gerçek
    /// efekt oynatıcısı (<see cref="RaidBoard3D.Animate"/>) istasyonun karesine <c>dmg</c> ve <c>break</c> oynatır. Vuruşta kopan bölüm olağan
    /// hızda 0,35 s'de düşer, sonunda geri seker, sönen lamba düşerken kırpar; tahtanın eşitlemesi (<see cref="RaidStationLook.Show"/>) süren
    /// düşüşü son hâlde keser; hızlı makine evresinde düşüş kısalır ama kırpma atlanmaz. Yıkılmada bugünkü efektten sonra enkaz görünür,
    /// "İSTASYON YIKILDI" yazısıyla birlikte söner; Core nesneyi kaldırınca kare boştur, moloz yok. Tablonun açıları ve lambaları EditMode'da
    /// (RaidStationLookTests).
    /// </summary>
    public sealed class RaidStationLookPlayTests
    {
        [UnityTearDown] public IEnumerator Teardown()
        {
            yield return K.UnloadRaid();
            yield return BoardPlayKit.TearDown();
        }

        /// <summary>Menteşenin dinlenmeye göre yerel X açısı (derece).</summary>
        static float Angle(Transform t, Quaternion rest)
        {
            (Quaternion.Inverse(rest) * t.localRotation).ToAngleAxis(out float angle, out var axis);
            return angle < 1e-3f ? 0 : angle * Mathf.Sign(axis.x);
        }

        /// <summary>Bir vuruşun düşüşünü kare kare izler: süre, ara açılar, sekme ve sönen lambanın kırpması.</summary>
        sealed class FallTrace
        {
            public float Seconds, Peak;
            public bool Between, BouncedBack, DarkWhileFalling, LitAfterDark;
        }

        static IEnumerator TraceFall(RaidStationLook look, Transform hinge, Quaternion rest, float from, float to, int dyingBit, FallTrace trace)
        {
            float start = Time.time;
            bool dark = false;
            Assert.IsTrue(look.Falling, "vuruş düşüşü başlatır");
            while (look.Falling && Time.time - start < 3)
            {
                float a = Angle(hinge, rest);
                if (a > from + 5 && a < to - 5) trace.Between = true;
                trace.Peak = Mathf.Max(trace.Peak, a);
                if (trace.Peak >= to - 0.5f && a <= to - 2.5f) trace.BouncedBack = true;
                bool lit = (look.Piece.State.LitLamps & dyingBit) != 0;
                if (!lit) dark = trace.DarkWhileFalling = true;
                else if (dark) trace.LitAfterDark = true;
                yield return null;
            }
            trace.Seconds = Time.time - start;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator HitAndBreak_PlayTheStationsFallAndWreck()
        {
            yield return BoardPlayKit.LoadDesk();
            var sim = BoardPlayKit.Sim;
            var next = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
            Assert.IsTrue(BoardPlayKit.Game.StartLiberationRaid(next.Id).Ok, "baskın");
            yield return K.Source();
            var src = K.Live;
            var board = src.Board;
            var B = src.State;
            var (sx, sy, station) = Baskin.Stations(B)[0];
            // PROMPT'un tablosu 3 canla (bölgenin kuralı 2 ya da 4 verse de)
            station.Max = station.Hp = 3;
            FacilityMovesTestKitPlay.Republish(src);
            yield return null;
            var piece = board.ObjectPiece(sx, sy);
            var look = piece.GetComponent<RaidStationLook>();
            Assert.AreEqual(0, look.Shown, "tam can");
            Quaternion middleRest = look.Middle.localRotation, topRest = look.Top.localRotation;
            board.FastMachines = false;

            // Animate ilk beklemesine dek eşzamanlı koşar: vuruş bu çağrıda başlar
            void Play(Baskin.Fx f) => board.StartCoroutine(board.Animate(B.Clone(), new List<Baskin.Fx> { f }, false));

            // 3 → 2: üst bölüm 0,35 s'de düşer (olağan hız), 6° geri seker; üçüncü lamba düşerken kırpıp söner
            Play(new Baskin.Fx { K = "dmg", X = sx, Y = sy, N = 1 });
            var first = new FallTrace();
            yield return TraceFall(look, look.Top, topRest, 0, 122, 1 << 2, first);
            Assert.IsTrue(first.Between, "üst bölüm ara açılardan geçer (canlandırma)");
            Assert.IsTrue(first.BouncedBack, "düşüşün sonunda geri seker (en çok " + first.Peak + "°)");
            Assert.IsTrue(first.DarkWhileFalling && first.LitAfterDark, "sönen lamba düşerken kırpar");
            Assert.GreaterOrEqual(first.Seconds, look.Seconds * 0.9f, "düşüş ve sekme olağan hızda PROMPT'un süresi");
            Assert.LessOrEqual(first.Seconds, look.Seconds + 0.3f);
            Assert.AreEqual(1, look.Shown); Assert.AreEqual(3, look.Piece.State.LitLamps, "iki lamba yanık");
            Assert.AreEqual(122, Angle(look.Top, topRest), 0.01f, "üst bölüm 122°");
            yield return BoardPlayKit.WaitFor(() => !board.Busy, 3, "vuruşun sonu");

            // Eşitleme (Geri al, kayıttan dönüş) süren düşüşü son hâlde keser
            Play(new Baskin.Fx { K = "dmg", X = sx, Y = sy, N = 1 });
            yield return null;
            Assert.IsTrue(look.Falling, "ikinci vuruş düşer");
            look.Show(2, 3);
            Assert.IsFalse(look.Falling, "eşitleme düşüşü keser");
            Assert.AreEqual(1, look.Shown); Assert.AreEqual(0, Angle(look.Middle, middleRest), 0.01f); Assert.AreEqual(122, Angle(look.Top, topRest), 0.01f);
            Assert.AreEqual(3, look.Piece.State.LitLamps, "eşitlenen lambalar");
            yield return BoardPlayKit.WaitFor(() => !board.Busy, 3, "kesilen vuruşun sonu");

            // Hızlı makine evresi: 2 → 1 düşüşü kısalır, ikinci lamba yine kırpar
            board.FastMachines = true;
            Play(new Baskin.Fx { K = "dmg", X = sx, Y = sy, N = 1 });
            var fast = new FallTrace();
            yield return TraceFall(look, look.Middle, middleRest, 0, 112, 1 << 1, fast);
            board.FastMachines = false;
            Assert.Less(fast.Seconds, look.Seconds * 0.6f, "hızlı evrede düşüş kısa (" + fast.Seconds + " s)");
            Assert.IsTrue(fast.DarkWhileFalling, "hızlı evrede de sönen lamba kırpar");
            Assert.AreEqual(2, look.Shown); Assert.AreEqual(1, look.Piece.State.LitLamps, "bir lamba yanık");
            yield return BoardPlayKit.WaitFor(() => !board.Busy, 3, "hızlı vuruşun sonu");

            // Yıkılma: bugünkü efekt, ardından enkaz; enkaz yazıyla birlikte söner (yazı 0,93 s)
            Play(new Baskin.Fx { K = "break", X = sx, Y = sy, Obj = Baskin.StationKind });
            float start = Time.time;
            yield return BoardPlayKit.WaitFor(() => look.Wreck.activeSelf, 2, "enkaz görünür");
            float wreckAt = Time.time - start;
            Assert.IsTrue(piece.gameObject.activeSelf, "enkaz tahtada"); Assert.IsFalse(look.Standing.activeSelf, "istasyon gizli");
            Assert.AreEqual(0, look.Piece.State.LitLamps, "enkazda lamba yok");
            Assert.Greater(wreckAt, 0.15f, "enkaz yıkılma efektinden sonra (" + wreckAt + " s)");
            yield return BoardPlayKit.WaitFor(() => !piece.gameObject.activeSelf, 3, "enkaz söner");
            float goneAt = Time.time - start;
            Assert.AreEqual(0.93f, goneAt, 0.2f, "enkaz yazıyla birlikte söner");
            yield return BoardPlayKit.WaitFor(() => !board.Busy, 3, "yıkılmanın sonu");

            // Core nesneyi kaldırır: eşitleme parçayı kaldırır, kare boş, moloz yok
            Baskin.CellAt(B, sx, sy).O = null;
            FacilityMovesTestKitPlay.Republish(src);
            yield return null;
            Assert.IsNull(board.ObjectPiece(sx, sy), "yıkılan istasyon kalkar");
            Assert.IsFalse(board.RubbleAt(sx, sy), "yerinde moloz yok, kare yürünebilir");
        }
    }
}
