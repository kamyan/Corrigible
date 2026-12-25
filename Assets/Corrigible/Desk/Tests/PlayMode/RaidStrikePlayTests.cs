using System.Collections;
using System.Linq;
using Corrigible.Core;
using Corrigible.Game.Audio;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using K = Corrigible.Desk.Tests.FacilityPlayKit;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Baskın canlandırmaları oyunda (geliştiricinin isteği, 25 Aralık 2026): dronun mermisi izlenebilir sürede uçar ve o sırada nişan hattı
    /// mermiyi örtmez, vurulan sarsılır; ekrana gelen telsiz satırı <see cref="SoundBank.raidVoices"/>'tan bir klip çalar. Dron ve niyeti test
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

            float flown = 0, travelled = 0; bool covered = false, shaken = false, talked = false; Vector3? last = null;
            int turn = src.State.Turn;
            src.EndTurn(); if (src.Current.EndConfirm) src.EndTurn();
            float until = Time.realtimeSinceStartup + 20f;
            while ((src.Executing || src.Busy || src.State.Turn == turn && src.State.Phase == "player") && Time.realtimeSinceStartup < until)
            {
                var shot = board.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Shot");
                if (shot != null)
                {
                    flown += Time.deltaTime;
                    if (last.HasValue) travelled += Vector3.Distance(last.Value, shot.position);
                    last = shot.position;
                    covered |= !Enumerable.Range(0, board.IntentLayer.Count).Any(i => board.IntentLayer[i].Hide);
                }
                shaken |= board.UnitPiece(target.Id) != null && board.UnitPiece(target.Id).Knocked;
                talked |= Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Any(s => s.isPlaying && clips.Contains(s.clip));
                yield return null;
            }
            Assert.IsFalse(src.Executing, "makine evresi bitmedi");
            Assert.Greater(travelled, 1.5f, "mermi hedefe uçtu");
            Assert.Greater(flown, .4f, "mermi izlenebilir sürede uçar");
            Assert.IsFalse(covered, "mermi uçarken nişan hattı gizli");
            Assert.IsTrue(shaken, "vurulan sarsıldı");
            Assert.IsTrue(talked, "telsiz satırı bir konuşma klibi çaldı");
        }
    }
}
