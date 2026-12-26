using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// 25 Aralık 2026 · Kişi kartında üstünde durulan hamlenin penceresi (<see cref="RaidMovePopupView"/>): her hamlenin kimliği, metni ve
    /// canlandırması var; pencere kısa bekleyişle açılır, kartın üstünde durur, tahtaya değmez, ışın tutmaz ve iki dilde taşmaz. Sahnesiz.
    /// </summary>
    public sealed class RaidMovePopupTests
    {
        const string LibraryPath = "Assets/Corrigible/Settings/RaidMoveClips.asset";
        static readonly string[] Abilities = { "sabotaj", "emp", "kanca", Baskin.CrateAbility };
        static readonly string[] Moves = { Baskin.ActAmbush, Baskin.ActRush, Baskin.ActCarry, Baskin.ActDrop, Baskin.ActThrow, Baskin.ActJoint, Baskin.ActVent, Baskin.ActBark, Baskin.ActFetch, Baskin.ActCommand };

        static RaidMoveClipLibrary Library => AssetDatabase.LoadAssetAtPath<RaidMoveClipLibrary>(LibraryPath);
        static float N(string key) => RaidTheme.Active.Number("hud.ek5.move." + key);
        /// <summary>Tahtanın karelerinin ekrandaki sol köşesi (1080p): orta − 4 kare köşegeni.</summary>
        static float BoardLeft => RaidTheme.Active.Number("camera.framing.boardCenterAt1080[0]") - Baskin.N / 2 * RaidTheme.Active.Number("camera.tileDiamondPx[0]");

        /// <summary>Kampanyada kartta görünebilen her hamlenin satırı.</summary>
        static IEnumerable<RaidCardRow> Rows()
        {
            var u = new Baskin.Unit { Type = Baskin.FieldType, Side = 'p', Hp = 3, Max = 3 };
            var B = RaidBoardForText();
            yield return RaidMoveInfoText.TagExit(new RaidCardRow());
            foreach (bool loot in new[] { false, true }) foreach (var a in Abilities) yield return RaidMoveInfoText.TagAbility(new RaidCardRow { Text = a }, u, a, loot);
            foreach (var m in Moves.Where(m => m != Baskin.ActAmbush)) yield return RaidMoveInfoText.TagMove(new RaidCardRow { Text = m }, B, u, m);
            // Pusunun canlandırması kişinin kitiyle
            foreach (var kit in new[] { "sabotaj", "emp", "kanca" }) yield return RaidMoveInfoText.TagMove(new RaidCardRow { Text = Baskin.ActAmbush }, B, B.Units.First(p => Baskin.AmbushKit(p) == kit), Baskin.ActAmbush);
            foreach (var g in Baskin.GearActionKinds) yield return RaidMoveInfoText.Tag(new RaidCardRow(), g, FacilityGearText.Name(g), FacilityGearText.Effects(B, u, g).Texts);
        }

        static Baskin.BState RaidBoardForText()
        {
            var sim = FacilityDeskKit.New(); FacilityDeskKit.StartFirst(sim);
            return new FacilityRaidSession(sim, null).Open();
        }

        [Test]
        public void EveryMove_HasIdTitleLinesAndClip()
        {
            var lib = Library; Assert.IsNotNull(lib, LibraryPath);
            foreach (var row in Rows())
            {
                Assert.IsNotEmpty(row.Move); Assert.IsNotEmpty(row.MoveTitle, row.Move);
                Assert.IsTrue(row.MoveLines.Length >= 1 && row.MoveLines.All(l => !string.IsNullOrEmpty(l)), row.Move + " etkileri");
                var clip = lib.Find(string.IsNullOrEmpty(row.MoveClip) ? row.Move : row.MoveClip); Assert.IsNotNull(clip, row.Move + " canlandırması yok (Corrigible > Baskın > Hamle canlandırmalarını çek)");
                Assert.Greater(clip.frames, 7, row.Move);
                int lines = (clip.frames + clip.columns - 1) / clip.columns;
                Assert.AreEqual((lib.frame.x * clip.columns, lib.frame.y * lines), (clip.atlas.width, clip.atlas.height), row.Move + " atlası");
                Assert.LessOrEqual(clip.atlas.height, 2048 + lib.frame.y); Assert.IsFalse(clip.atlas.isReadable, row.Move);
                for (int i = 0; i < clip.frames; i++) { var uv = lib.Uv(clip, i); Assert.IsTrue(uv.xMin >= -1e-4f && uv.yMin >= -1e-4f && uv.xMax <= 1.0001f && uv.yMax <= 1.0001f, row.Move + " kare " + i); }
            }
            Assert.AreEqual(lib.clips.Length, lib.clips.Select(c => c.id).Distinct().Count(), "kimlikler tek");
            Assert.AreEqual(N("picturePx[0]") / N("picturePx[1]"), (float)lib.frame.x / lib.frame.y, .001f, "resmin oranı karenin oranı");
        }

        [Test]
        public void Allowed_OnlyInThePlayersOpenTurn()
        {
            RaidViewModel Vm(Action<RaidViewModel> set = null) { var vm = RaidPanelsRig.Vm(); vm.UnitCard = vm.Team[0]; set?.Invoke(vm); return vm; }
            Assert.IsTrue(RaidMovePopupView.Allowed(Vm(), false));
            Assert.IsFalse(RaidMovePopupView.Allowed(Vm(), true), "giriş geçişi");
            Assert.IsFalse(RaidMovePopupView.Allowed(null, false));
            foreach (var set in new Action<RaidViewModel>[] { v => v.Phase = "enemy", v => v.Locked = true, v => v.Paused = true, v => v.Finished = true, v => v.UnitCard = null, v => v.OpenPanel = "rules", v => v.EndConfirm = true, v => v.RetreatArmed = true, v => v.FieldLog = new RaidFieldLogModel() })
                Assert.IsFalse(RaidMovePopupView.Allowed(Vm(set), false));
        }

        [Test]
        public void Frames_LoopWithARestAtTheEnd()
        {
            Assert.AreEqual(0, RaidMovePopupView.FrameAt(0, 24, 12, .5f)); Assert.AreEqual(12, RaidMovePopupView.FrameAt(1.01f, 24, 12, .5f));
            Assert.AreEqual(23, RaidMovePopupView.FrameAt(1.99f, 24, 12, .5f)); Assert.AreEqual(23, RaidMovePopupView.FrameAt(2.4f, 24, 12, .5f), "sonda durur");
            Assert.AreEqual(0, RaidMovePopupView.FrameAt(2.51f, 24, 12, .5f), "baştan"); Assert.AreEqual(0, RaidMovePopupView.FrameAt(5, 1, 12, 0));
        }

        [Test]
        public void Popup_OpensAboveTheCard_FitsAndHolds([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            RaidPanelsRig.With(r =>
            {
                DeskLoc.Instance.SetLanguage(lang);
                var popup = r.Hud.MovePopup; Assert.IsNotNull(popup, "HUD'a bağlı"); Assert.AreSame(Library, popup.Clips);
                foreach (var g in popup.GetComponentsInChildren<Graphic>(true)) Assert.IsFalse(g.raycastTarget, g.name + " ışın tutmaz");
                var card = PersonCardProbe.Card(r.Hud);
                Assert.Greater(BoardLeft, card.Panel.anchoredPosition.x, "tahtanın yeri token'dan okunur");
                foreach (int rows in new[] { 1, 4, 8, RaidDataSource.MaxCardRows })
                    foreach (var row in Rows())
                    {
                        string at = lang + " " + row.Move + " · " + rows + " kutu";
                        var vm = RaidPanelsRig.Vm(); vm.UnitCard = vm.Team[0]; vm.UnitRows = Enumerable.Range(0, rows).Select(_ => row).ToArray();
                        r.Hud.Render(vm); popup.Hide();
                        popup.Step(row, card.Panel, .01f); Assert.IsNull(popup.Shown, at + ": hemen açılmaz");
                        popup.Step(row, card.Panel, 1); Assert.AreEqual(row.Move, popup.Shown, at);
                        var box = r.Box(popup); var under = r.Box(card);
                        Assert.AreEqual(under.x, box.x, .1f, at); Assert.AreEqual(under.yMin - N("gapPx"), box.yMax, .1f, at + ": kartın üstünde");
                        Assert.GreaterOrEqual(box.yMin, N("topPx") - .1f, at + ": sol üst panellerin altında"); Assert.LessOrEqual(box.xMax, BoardLeft, at + ": tahtanın karelerinin solunda");
                        Assert.IsTrue(popup.Picture.gameObject.activeSelf, at);
                        foreach (var t in popup.GetComponentsInChildren<TMP_Text>())
                        {
                            float w = t.GetPreferredValues(t.text).x; Assert.LessOrEqual(w, N("widthPx") - 2 * N("padPx") + .5f, at + ": " + t.text);
                            Assert.GreaterOrEqual(t.fontSize, 14, at + ": " + t.text + " okunur punto");
                        }
                    }
                // Pencere açıkken başka kutunun hamlesi beklemeden gelir; kutudan çıkınca kapanır
                var two = Rows().Take(2).ToArray(); popup.Hide(); popup.Step(two[0], card.Panel, 1); popup.Step(two[0], card.Panel, 1); popup.Step(two[1], card.Panel, .01f);
                Assert.AreEqual(two[1].Move, popup.Shown); popup.Step(null, card.Panel, .01f); Assert.IsNull(popup.Shown);
            });
        }

        /// <summary>Kutular ekranda aralıklı durur ama ışını tuttukları alanlar yanda ve altta birbirine değer: imleç kutudan kutuya geçerken pencere
        /// kapanıp yeniden beklemez.</summary>
        [Test]
        public void Rows_LeaveNoGapForThePointer()
        {
            RaidPanelsRig.With(r =>
            {
                var row = Rows().First(); var vm = RaidPanelsRig.Vm(); vm.UnitCard = vm.Team[0]; vm.UnitRows = Enumerable.Range(0, 6).Select(_ => row).ToArray();
                r.Hud.Render(vm);
                var faces = PersonCardProbe.Rows(PersonCardProbe.Card(r.Hud)).Select(x => x.Face).ToArray(); Assert.AreEqual(6, faces.Length); Assert.IsTrue(faces.All(f => f.raycastTarget));
                // raycastPadding: x sol, y alt, z sağ, w üst; eksi değer alanı büyütür
                var boxes = faces.Select(f => { var b = r.Box(f); var pad = f.raycastPadding; return Rect.MinMaxRect(b.xMin + pad.x, b.yMin + pad.w, b.xMax - pad.z, b.yMax - pad.y); }).ToArray();
                int most = Mathf.RoundToInt(RaidTheme.Active.Number("hud.ek5.card.maxBoxes")); Assert.That(most, Is.InRange(2, 5), "altı kutu iki satır");
                for (int i = 1; i < boxes.Length; i++)
                {
                    if (i % most != 0) { Assert.AreEqual(boxes[i - 1].xMax, boxes[i].xMin, .05f, i + ". kutu soldakine değer"); Assert.AreEqual(boxes[i - 1].yMin, boxes[i].yMin, .05f, i + ". kutu soldakiyle aynı satırda"); }
                    if (i >= most) { Assert.AreEqual(boxes[i - most].yMax, boxes[i].yMin, .05f, i + ". kutu üsttekine değer"); Assert.AreEqual(boxes[i - most].xMin, boxes[i].xMin, .05f, i + ". kutu üsttekiyle aynı sütunda"); }
                }
            });
        }

        /// <summary>Kaynağın verdiği kart satırlarının hepsi hamlesini taşır (kullanılamayan satırlar da).</summary>
        [Test]
        public void Source_TagsEveryRow()
        {
            var go = new GameObject("kaynak");
            try
            {
                var src = go.AddComponent<LiveRaidDataSource>(); var B = RaidBoardForText();
                src.OpenForValidation(B); B = src.State; var u = B.Units.First(Baskin.IsSpecialist); u.Gear = FacilityGear.Wire; u.GearLeft = 2; src.Select(Baskin.UnitKey(B, u));
                var vm = src.Current; Assert.IsNotNull(vm.UnitCard); var rows = vm.UnitRows.Concat(vm.GearRows).Concat(vm.ActionRows).ToArray();
                Assert.Greater(rows.Length, 2); foreach (var row in rows) { Assert.IsNotEmpty(row.Move ?? "", row.Text); Assert.IsNotEmpty(row.MoveTitle ?? "", row.Text); }
                Assert.IsTrue(rows.Any(x => x.Move == Baskin.ActWire), "örme seti: tel");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
