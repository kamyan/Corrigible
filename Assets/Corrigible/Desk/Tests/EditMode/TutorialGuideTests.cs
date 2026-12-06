using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rehberin "şuraya bas" katmanı (geliştirici, 2026-11-24: "tutorial ekleyelim başlangıca adım adım göstererek ilk baskın bitene kadar
    /// oyunu tanıtsın, şuraya bas şuraya bas gibi, ilk defa olan her şeyi tanıtsın"): baskın adımlarının ilerleyişe göre geçmesi, "ilk kez"
    /// notları, adım hedefleri (sahnedeki işaret, pano alanı, baskın karesi), vardiya şalterinin ilk baskın mührü ve sahne bağları.
    /// </summary>
    public sealed class TutorialGuideTests
    {
        static void At(PlanningTutorialFlow f, string id) => Assert.AreEqual(id, f.Current?.Id);

        /// <summary>Oyuncu rehberden hızlı giderse (ya da devamda baskın ilerlemişse) bilgi adımları da kendiliğinden geçer: ikinci paftaya
        /// varan oyuncu "ikinci pafta" notunda bulunur.</summary>
        [Test]
        public void RaidProgress_SkipsPastStepsIncludingInfo()
        {
            var f = new PlanningTutorialFlow();
            var c = new PlanningTutorialContext { RaidOrdered = true, RaidLoaded = true };
            f.Update(c); At(f, "raidBoard");
            c.RaidProgress = 2; f.Update(c); At(f, "raidMiddle");
            c.RaidProgress = 4; f.Update(c); At(f, "raidEscape");
            c.RaidProgress = 5; c.RaidOver = true; f.Update(c); At(f, "result");
        }

        /// <summary>Yetenek adımı isteğe bağlıdır: ilk turda hedef olmayabilir, SONRAKİ ile de geçilir.</summary>
        [Test]
        public void AbilityStep_CanBeAcknowledged()
        {
            var f = new PlanningTutorialFlow(PlanningTutorialFlow.IndexOf("raidAbility"));
            var c = new PlanningTutorialContext { RaidOrdered = true, RaidLoaded = true, RaidSelected = true, RaidMoved = true };
            f.Update(c); At(f, "raidAbility");
            Assert.IsTrue(f.Current.Info);
            f.Acknowledge(); f.Update(c); At(f, "raidTurn");
        }

        [Test]
        public void FirstNotes_AreUniqueTopicalAndSeparateFromSteps()
        {
            var ids = PlanningTutorialFlow.FirstNotes.Select(n => n.Id).ToList();
            CollectionAssert.AllItemsAreUnique(ids);
            CollectionAssert.IsEmpty(ids.Intersect(PlanningTutorialFlow.Steps.Select(s => s.Id)));
            foreach (var n in PlanningTutorialFlow.FirstNotes)
            {
                Assert.IsNotNull(n.Topic, n.Id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(n.Title) || string.IsNullOrWhiteSpace(n.Body), n.Id);
            }
            var c = new PlanningTutorialContext();
            Assert.IsFalse(PlanningTutorialFlow.FirstNotes.Any(n => n.Topic(c)), "boş bağlamda not yok");
            c.RaidLastTurn = true;
            Assert.AreEqual("firstLastTurn", PlanningTutorialFlow.FirstNotes.First(n => n.Topic(c)).Id);
            c.RaidDown = true;
            Assert.AreEqual("firstDown", PlanningTutorialFlow.FirstNotes.First(n => n.Topic(c)).Id, "öncelik: düşen uzman");
        }

        /// <summary>Her adımın hedefi bilinen bir sahne işaretidir (ya da pano alanı / baskın karesi); masa ve baskın adımlarının çoğu bir
        /// yer gösterir.</summary>
        [Test]
        public void EveryStepTarget_UsesAKnownAnchor()
        {
            var known = TutorialTargets.Anchors.ToList();
            int pointed = 0;
            var contexts = new[]
            {
                new PlanningTutorialContext(), new PlanningTutorialContext { BoardOpen = true }, new PlanningTutorialContext { SlipOpen = true },
                new PlanningTutorialContext { SquadOpen = true, SlipOpen = true },
            };
            foreach (var s in PlanningTutorialFlow.Steps)
            {
                bool any = false;
                foreach (var c in contexts)
                {
                    var spec = TutorialTargets.For(s, c, null, null);
                    if (spec == null) continue;
                    any = true;
                    if (spec.Anchor != null) CollectionAssert.Contains(known, spec.Anchor, s.Id);
                    Assert.IsFalse(string.IsNullOrEmpty(spec.Label), s.Id + ": etiket");
                }
                if (any) pointed++;
            }
            Assert.GreaterOrEqual(pointed, 18, "adımların çoğu bir yer gösterir");
            foreach (var id in new[] { "board", "person", "assign", "back", "slip", "order", "raidSelect", "raidTurn", "result", "report", "print", "file" })
                Assert.IsTrue(contexts.Any(c => TutorialTargets.For(PlanningTutorialFlow.Steps[PlanningTutorialFlow.IndexOf(id)], c, null, null) != null), id + " bir yer gösterir");
            var order = PlanningTutorialFlow.Steps[PlanningTutorialFlow.IndexOf("order")];
            Assert.AreEqual(TutorialTargets.SlipOrder, TutorialTargets.For(order, new PlanningTutorialContext { SlipOpen = true }, null, null).Anchor);
            Assert.AreEqual(TutorialTargets.SquadGo, TutorialTargets.For(order, new PlanningTutorialContext { SlipOpen = true, SquadOpen = true }, null, null).Anchor);
        }

        /// <summary>Baskın karelerinin hedefleri gerçek ilk kanattan seçilir: yürünecek kare seçili uzmanın ulaşabildiği ve kapıya
        /// yaklaştıran bir karedir; kapı karesi geçittendir; niyetli makine tahtadadır; kasa hedef odasındadır.</summary>
        [Test]
        public void RaidTargets_ComeFromTheRealBoard()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.StartFirst(sim);
            var B = RaidChain.Open(sim.B, sim.FacilityPlan, sim.S.Raid.Params, sim.S.Raid.Reports);
            var u = B.Units.First(v => Baskin.IsSpecialist(v));
            var hint = TutorialTargets.MoveHint(B, u);
            Assert.IsNotNull(hint);
            Assert.IsTrue(Baskin.Reachable(B, u).Any(p => p.X == hint.Value.X && p.Y == hint.Value.Y), "ulaşılabilir");
            var gates = Baskin.GateTiles(B);
            int Near(int x, int y) => gates.Min(g => System.Math.Abs(g.X - x) + System.Math.Abs(g.Y - y));
            Assert.LessOrEqual(Near(hint.Value.X, hint.Value.Y), Near(u.X, u.Y), "kapıya yaklaştırır");
            var gate = TutorialTargets.GateTile(B);
            Assert.IsTrue(gates.Any(g => g.X == gate.Value.X && g.Y == gate.Value.Y));
            var intent = TutorialTargets.IntentTile(B);
            if (intent.HasValue) Assert.IsTrue(B.Units.Any(m => m.Side == 'e' && !m.Dead && m.X == intent.Value.X && m.Y == intent.Value.Y), "niyetli makine");
            Assert.IsNull(TutorialTargets.CrateTile(B), "giriş odasında kasa yok");

            var move = PlanningTutorialFlow.Steps[PlanningTutorialFlow.IndexOf("raidMove")];
            var c = new PlanningTutorialContext { RaidLoaded = true };
            Assert.AreEqual(TutorialTargets.RaidTeam1, TutorialTargets.For(move, c, B, null).Anchor, "seçim yokken önce seç");
            Assert.AreEqual(hint, TutorialTargets.For(move, c, B, u).Tile);
            u.Moved = true;
            Assert.IsNull(TutorialTargets.MoveHint(B, u), "yürüdü: kare yok");
        }

        /// <summary>Önceki sürümün kaydı yalnız adım dizinini taşır: eski dizin eski tablodan kimliğe çevrilir (araya adım eklendi).</summary>
        [Test]
        public void LegacyIndex_MapsToTheSameStep()
        {
            Assert.AreEqual(PlanningTutorialFlow.IndexOf("rest"), PlanningTutorialFlow.FromLegacyIndex(14));
            Assert.AreEqual(PlanningTutorialFlow.IndexOf("print"), PlanningTutorialFlow.FromLegacyIndex(15));
            Assert.AreEqual(PlanningTutorialFlow.IndexOf("exposure"), PlanningTutorialFlow.FromLegacyIndex(23));
            Assert.AreEqual(PlanningTutorialFlow.IndexOf("raidBoard"), PlanningTutorialFlow.FromLegacyIndex(11), "eski tek baskın adımı");
            Assert.AreEqual(0, PlanningTutorialFlow.FromLegacyIndex(-1));
            Assert.AreEqual(0, PlanningTutorialFlow.FromLegacyIndex(999));
        }

        /// <summary>Pano kapanırsa pano adımları SIĞINAK tuşunu, pano açıkken masa adımları MASAYA DÖN'ü gösterir; ara oda bir bekleme
        /// adımıdır (SONRAKİ ile hedef odasının metnine atlanmaz).</summary>
        [Test]
        public void Targets_FollowWhereThePlayerIs()
        {
            PlanningTutorialStep S(string id) => PlanningTutorialFlow.Steps[PlanningTutorialFlow.IndexOf(id)];
            var closed = new PlanningTutorialContext();
            var open = new PlanningTutorialContext { BoardOpen = true };
            Assert.AreEqual(TutorialTargets.KeyShelter, TutorialTargets.For(S("person"), closed, null, null).Anchor);
            Assert.AreEqual(TutorialTargets.KeyShelter, TutorialTargets.For(S("assign"), closed, null, null).Anchor);
            Assert.AreEqual("cook", TutorialTargets.For(S("assign"), open, null, null).Pocket);
            foreach (var id in new[] { "order", "print", "file" })
                Assert.AreEqual(TutorialTargets.BoardBack, TutorialTargets.For(S(id), open, null, null).Anchor, id);
            Assert.IsFalse(S("raidMiddle").Info, "ara oda bekleme adımı");
        }

        /// <summary>Rehberin ilk baskını bitene dek vardiya şalteri mühürlüdür; baskın sürerken baskının nedeni önce gelir.</summary>
        [Test]
        public void ShiftLock_TutorialSealsUntilTheFirstRaid()
        {
            Loc.SetLanguage(Loc.Turkish);
            var (plate, line) = SiginakShiftClose.LockReason(false, false, false, false, false, null, null, true);
            Assert.AreEqual("rehber · önce baskın", plate);
            StringAssert.Contains("EĞİTİMİ BİTİR", line);
            Assert.AreEqual("baskın sürüyor", SiginakShiftClose.LockReason(true, false, false, false, false, null, null, true).plate);
            Assert.IsNull(SiginakShiftClose.LockReason(false, false, false, false, true, null, null, true).plate, "basılı fişte kilit yok");
            Assert.IsNull(SiginakShiftClose.LockReason(false, false, false, false, false, null, null, false).plate);
        }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
        static T Field<T>(object o, string n) => (T)o.GetType().GetField(n, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(o);

        /// <summary>
        /// Ek 4 · E2 adım 6c (K42): sahnedeki rehber notu masa kipinin tokenlarıyla (guide.note, type.guideHead / guideTitle / guideButton,
        /// type.trainingNote, space.trainingNoteW): sağ üst köşe, 376 px, saat yönü eğik düz kâğıt (tahıl ve gölge kapalı), bant, ok ve 1 px
        /// alt çizgiler; kâğıdın boyu 6 satırlık 'counters' metniyle tasarımın boyu. Baskın kipi (raidLook) Ek 4 öncesi notun aynısı
        /// (E5'e dek): sağ üstten (−20, −310), 338 px, Kalam-Bold 17 mavi metin, dolgu + tahıl + kenar + gölge, süs yok. İşaretçinin
        /// baskın değerleri sahne alanlarında bugünkü gibi; sayaç rafının hedef kutusu K1'de tasarımın dikdörtgenine izdüşer.
        /// </summary>
        [Test]
        public void Scene_DeskNoteAndPointer_FromTokens_RaidLookUnchanged()
        {
            var th = SiginakTheme.Active;
            var desk = DeskTheme.Active;
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Desk/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true)).ToArray();
                var note = all.OfType<TutorialNoteView>().Single();
                var rt = (RectTransform)note.transform;
                const string N = "guide.note.";
                // Masa: yer, boy, dönüş
                Assert.AreEqual(Vector2.one, rt.anchorMin); Assert.AreEqual(Vector2.one, rt.anchorMax); Assert.AreEqual(Vector2.one, rt.pivot, "sağ üst köşeden");
                Assert.AreEqual(th.Number(N + "anchorTopRight[0]"), rt.anchoredPosition.x, 1e-3f);
                Assert.AreEqual(th.Number(N + "anchorTopRight[1]"), rt.anchoredPosition.y, 1e-3f);
                Assert.AreEqual(th.Number("space.trainingNoteW"), rt.sizeDelta.x, 1e-3f, "376 px");
                var card = Field<RectTransform>(note, "card");
                Assert.AreEqual(th.Number(N + "rotDeg"), Mathf.DeltaAngle(0, card.localEulerAngles.z), 1e-3f, "kâğıdın eğikliği");
                // Kâğıt
                Assert.AreEqual(Hex(th.ColorOf(N + "paper")), Hex(Field<Image>(note, "fill").color));
                Assert.AreEqual(Hex(th.ColorOf(N + "edge")), Hex(Field<Image>(note, "edge").color));
                Assert.IsFalse(Field<Image>(note, "grain").gameObject.activeSelf, "tahıl yok");
                Assert.IsFalse(Field<Image>(note, "paperShadow").gameObject.activeSelf, "gölge yok");
                var tape = Field<Graphic>(note, "tape");
                Assert.IsTrue(tape.gameObject.activeSelf);
                Assert.AreEqual(Hex(th.ColorOf(N + "tape.color")), Hex(tape.color));
                Assert.AreEqual(th.Number(N + "tape.alpha"), tape.color.a, 1e-3f);
                Assert.AreEqual(new Vector2(th.Number(N + "tape.size[0]"), th.Number(N + "tape.size[1]")), tape.rectTransform.sizeDelta);
                Assert.AreEqual(th.Number(N + "tape.rotDeg"), Mathf.DeltaAngle(0, card.localEulerAngles.z + tape.rectTransform.localEulerAngles.z), 1e-2f, "bant ekranda");
                Assert.IsFalse(tape.raycastTarget);
                // Yazılar
                void Role(TMPro.TMP_Text t, string role, string ink)
                {
                    Assert.IsTrue(th.TryType(role, out var s), role);
                    Assert.AreEqual(desk.Font(s.font), t.font, t.name + " fontu (" + role + ")");
                    Assert.AreEqual(s.size, t.fontSize, 1e-3f, t.name + " punto");
                    Assert.AreEqual(s.letterSpacingEm * 100, t.characterSpacing, 1e-3f, t.name + " harf aralığı");
                    Assert.AreEqual(Hex(th.ColorOf(N + "ink." + ink)), Hex(t.color), t.name + " rengi");
                    Assert.AreEqual(TMPro.FontStyles.Normal, t.fontStyle, t.name + " stili (alt çizgi ayrı nesne)");
                }
                Role(Field<TMPro.TMP_Text>(note, "head"), "guideHead", "head");
                Role(Field<TMPro.TMP_Text>(note, "step"), "guideHead", "step");
                Role(Field<TMPro.TMP_Text>(note, "title"), "guideTitle", "title");
                var body = Field<TMPro.TMP_Text>(note, "body");
                Role(body, "trainingNote", "body");
                Assert.AreEqual(th.Number(N + "body.width"), body.rectTransform.rect.width, 1e-3f, "metin 333 px");
                Role(Field<TMPro.TMP_Text>(note, "okLabel"), "guideButton", "ok");
                Role(Field<TMPro.TMP_Text>(note, "skipLabel"), "guideButton", "skip");
                Assert.AreEqual(TMPro.TextAlignmentOptions.Right, Field<TMPro.TMP_Text>(note, "skipLabel").alignment, "EĞİTİMİ BİTİR sağa dayalı");
                var arrow = Field<TMPro.TMP_Text>(note, "okArrow");
                Assert.AreEqual("→", arrow.text, "ok işareti (sembol)");
                Assert.AreEqual("DejaVuSans SDF", arrow.font.name);
                Assert.AreEqual(th.Number(N + "arrow.px"), arrow.fontSize, 1e-3f);
                Assert.IsNull(arrow.GetComponent<DeskLocText>(), "çevrilmez");
                foreach (var (line, ink) in new[] { (Field<Graphic>(note, "okLine"), "ok"), (Field<Graphic>(note, "skipLine"), "skip") })
                {
                    Assert.AreEqual(th.Number(N + "underline.px"), line.rectTransform.sizeDelta.y, 1e-3f, line.name + " kalınlığı");
                    Assert.AreEqual(Hex(th.ColorOf(N + "ink." + ink)), Hex(line.color));
                    Assert.IsFalse(line.raycastTarget);
                }
                Assert.AreEqual(th.Number(N + "arrow.inkGap"), Field<float>(note, "arrowGap"), 1e-3f);
                Assert.AreEqual(th.Number(N + "underline.padLeft"), Field<float>(note, "lineLeftPad"), 1e-3f);
                Assert.AreEqual(th.Number(N + "underline.padRight"), Field<float>(note, "lineRightPad"), 1e-3f);
                // Kâğıdın boyu: 6 satırlık 'counters' metni + chromeHeight = tasarımın boyu
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                var counters = PlanningTutorialFlow.Steps[PlanningTutorialFlow.IndexOf("counters")];
                string text = PlanningTutorialFlow.BodyText(counters, null);
                float pref = body.GetPreferredValues(text, body.rectTransform.rect.width, 0).y;
                Assert.AreEqual(th.Number(N + "heightPx"), pref + Field<float>(note, "chromeHeight"), 0.5f, "kâğıt boyu (6 satır)");

                // Baskın kipi: Ek 4 öncesi not (E5'e dek)
                var raid = note.RaidLook;
                Assert.AreEqual(new Vector2(-20, -310), raid.offset, "raidOffset");
                Assert.AreEqual(338, raid.width, 1e-3f);
                Assert.AreEqual(146, raid.chromeHeight, 1e-3f);
                Assert.AreEqual(-1.5f, raid.rotation, 1e-3f);
                Assert.AreEqual("F2E9CC", Hex(raid.fill)); Assert.AreEqual("C8B996", Hex(raid.edge));
                Assert.IsTrue(raid.shadow && raid.grain && !raid.ornaments, "dolgu + tahıl + kenar + gölge, süs yok");
                Assert.AreEqual("Kalam-Bold SDF", raid.body.font.name); Assert.AreEqual(17, raid.body.size); Assert.AreEqual(-14, raid.body.lineSpacing);
                Assert.AreEqual("1A2F5A", Hex(raid.body.color), "mavi metin");
                Assert.AreEqual(new Vector2(0, -96), raid.body.rect.position); Assert.AreEqual(new Vector2(-36, 400), raid.body.rect.size);
                Assert.AreEqual("CP-Bold SDF", raid.head.font.name); Assert.AreEqual(14, raid.head.size); Assert.AreEqual(6, raid.head.spacing);
                Assert.AreEqual(new Vector2(18, -14), raid.head.rect.position);
                Assert.AreEqual(14, raid.step.size); Assert.AreEqual("1A4789", Hex(raid.step.color));
                Assert.AreEqual(18, raid.title.size); Assert.AreEqual(3, raid.title.spacing); Assert.AreEqual(new Vector2(18, -44), raid.title.rect.position);
                Assert.AreEqual("LF-Regular SDF", raid.ok.font.name); Assert.AreEqual(15, raid.ok.size); Assert.AreEqual(2, raid.ok.spacing);
                Assert.AreEqual("LF-Regular SDF", raid.skip.font.name); Assert.AreEqual(TMPro.FontStyles.Underline, raid.skip.style);
                Assert.AreEqual(new Vector2(18, 14), raid.okButton.position); Assert.AreEqual(new Vector2(110, 24), raid.okButton.size);
                Assert.AreEqual(new Vector2(140, 14), raid.skipButton.position); Assert.AreEqual(new Vector2(150, 24), raid.skipButton.size);

                // İşaretçi: baskın değerleri sahne alanlarında (bugünkü), masa süsleri bağlı
                var pointer = all.OfType<TutorialPointerView>().Single();
                Assert.AreEqual(8, Field<float>(pointer, "padding")); Assert.AreEqual(26, Field<float>(pointer, "arm"));
                Assert.AreEqual(1, Field<float>(pointer, "thickness")); Assert.AreEqual(0.45f, Field<float>(pointer, "outlineAlpha"), 1e-4f);
                Assert.AreEqual(new Vector2(180, 34), Field<RectTransform>(pointer, "tag").sizeDelta, "baskın sekmesi 180 × 34");
                var pin = Field<Graphic>(pointer, "tagPin");
                Assert.IsNotNull(pin); Assert.IsFalse(pin.raycastTarget);
                Assert.AreEqual(Hex(th.ColorOf("guide.tab.pin.color")), Hex(pin.color));
                Assert.IsNotNull(Field<Shadow>(pointer, "tagShadow"), "sekmenin gölgesi");

                // Sayaç rafının hedef kutusu: K1'de (cameras.K1, dönüşsüz) guide.frame.targetPx'e izdüşer
                var counter = all.OfType<TutorialAnchor>().Single(a => a.Id == "desk.counters");
                var (fc, fs) = counter.Frame;
                Assert.AreNotEqual(Vector3.zero, fs, "çerçeve kutusu var");
                var cam = new Vector3(th.Number("cameras.K1.pos[0]"), th.Number("cameras.K1.pos[1]"), th.Number("cameras.K1.pos[2]"));
                float f = 540f / Mathf.Tan(th.Number("cameras.K1.fovV") * 0.5f * Mathf.Deg2Rad), v0 = 540f + th.Number("cameras.K1.lensShiftY") * 1080f;
                var w0 = counter.transform.TransformPoint(fc - fs * 0.5f); var w1 = counter.transform.TransformPoint(fc + fs * 0.5f);
                Assert.AreEqual(th.Number("guide.frame.targetPx[0]"), 960 + f * (w0.x - cam.x) / (w0.z - cam.z), 0.5f, "sol");
                Assert.AreEqual(th.Number("guide.frame.targetPx[2]"), 960 + f * (w1.x - cam.x) / (w1.z - cam.z), 0.5f, "sağ");
                Assert.AreEqual(th.Number("guide.frame.targetPx[1]"), v0 - f * (w1.y - cam.y) / (w1.z - cam.z), 0.5f, "üst");
                Assert.AreEqual(th.Number("guide.frame.targetPx[3]"), v0 - f * (w0.y - cam.y) / (w0.z - cam.z), 0.5f, "alt");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Sahne bağları: DeskGame'de işaretçi rehbere bağlı, masa hedefleri sahnede; baskının hedefleri HUD ve panel prefab'larında.</summary>
        [Test]
        public void Scene_AnchorsAndPointerAreWired()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Desk/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true)).ToArray();
                var tutorial = all.OfType<SiginakTutorial>().Single();
                var so = new SerializedObject(tutorial);
                Assert.IsNotNull(so.FindProperty("pointer").objectReferenceValue, "işaretçi bağlı");
                Assert.IsNotNull(so.FindProperty("deskCamera").objectReferenceValue, "masa kamerası bağlı");
                var ids = all.OfType<TutorialAnchor>().Select(a => a.Id).ToList();
                foreach (var id in TutorialTargets.DeskAnchors) CollectionAssert.Contains(ids, id, "DeskGame: " + id);
                var pointer = all.OfType<TutorialPointerView>().Single();
                Assert.IsTrue(pointer.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).All(g => !g.raycastTarget), "işaretçi tıklamayı yutmaz");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
            var raid = new[] { "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab", "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidPanels.prefab" }
                .SelectMany(p => AssetDatabase.LoadAssetAtPath<GameObject>(p).GetComponentsInChildren<TutorialAnchor>(true)).Select(a => a.Id).ToList();
            foreach (var id in TutorialTargets.RaidAnchors) CollectionAssert.Contains(raid, id, "baskın: " + id);
        }
    }
}
