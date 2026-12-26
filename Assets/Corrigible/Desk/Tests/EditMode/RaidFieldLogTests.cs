using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Kit = Corrigible.Desk.Tests.FacilityMovesTestKit;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-E9 · saha günlüğü (<see cref="RaidFieldLogView"/>, RaidHud.prefab › Corners › Field log; PROMPT_rev6_ek5.md §3.7): sol altta tek çekmece,
    /// makine evresinde üç kısa satır (Ek5-V214), oyuncunun sırasında bütün kayıt (Ek5-V215). Beklenen yerler tasarımın çiziminden
    /// (<c>kaynak/three/b7/ui7.js</c>, R04) elle, panel yüzeyi ve renkler SonSalter_BaskinYenileme'nin
    /// <c>veri/hud_olculer.json</c>'undan yazılıdır. Oyun içindeki evre ve tekerlek kısa Play'de denendi (adım günlüğü).
    /// </summary>
    public sealed class RaidFieldLogTests
    {
        const string Ink = "F3EBE1", Second = "D9D3C8", Mute = "A9B3B2", Off = "6B7473", Ai = "FF7A69";
        static readonly Rect Widest = new Rect(16, 655, 420, 409);

        RectTransform screen; RaidHudView hud; RaidFieldLogView log;

        /// <summary>1920 × 1080'lik boş ekran, içinde HUD'un kopyası; dil sonra geri konur.</summary>
        void WithHud(Action body)
        {
            var canvas = new GameObject("Günlük tuvali", typeof(Canvas)); var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                screen = (RectTransform)new GameObject("Ekran", typeof(RectTransform)).transform; screen.SetParent(canvas.transform, false); screen.sizeDelta = new Vector2(1920, 1080);
                hud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab"), screen, false).GetComponent<RaidHudView>();
                log = PersonCardProbe.Get<RaidFieldLogView>(hud, "fieldLog");
                body();
            }
            finally { DeskLoc.Instance.SetLanguage(lang); Object.DestroyImmediate(canvas); }
        }

        /// <summary>HUD ve sahnesiz tesis odası (düz zemin, tek makine); komutlar gerçek yoldan.</summary>
        void WithRaid(Action<LiveRaidDataSource> body) => WithHud(() =>
        {
            var go = new GameObject("Baskın verisi"); go.SetActive(false);
            try
            {
                var source = go.AddComponent<LiveRaidDataSource>(); var sim = FacilityDeskKit.New(); FacilityDeskKit.StartFirst(sim); source.OpenFacilityForValidation(sim);
                FacilityDeskKit.Calm(source.State); Kit.Floor(source.State); Kit.Plain(source.State); Kit.Park(source.State); Kit.Republish(source);
                source.Changed += hud.Render; hud.Render(source.Current); body(source);
            }
            finally { Object.DestroyImmediate(go); }
        });

        TMP_Text[] Lines() { var p = new SerializedObject(log).FindProperty("lines"); return Enumerable.Range(0, p.arraySize).Select(i => (TMP_Text)p.GetArrayElementAtIndex(i).objectReferenceValue).ToArray(); }
        string[] Written() => Lines().Where(l => l.gameObject.activeSelf).Select(Plain).ToArray();
        /// <summary>Satırın okunan hâli: evredeki ok ayrı doku, yerinde bir em boşluk var.</summary>
        static string Plain(TMP_Text t) => t.text.Replace("<space=1em>", "→");
        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        Vector2 Point(Vector3 world) { Vector2 p = screen.InverseTransformPoint(world); return new Vector2(p.x - screen.rect.xMin, screen.rect.yMax - p.y); }
        Rect Box(Component on) { var c = new Vector3[4]; ((RectTransform)on.transform).GetWorldCorners(c); Vector2 a = Point(c[1]), b = Point(c[3]); return Rect.MinMaxRect(a.x, a.y, b.x, b.y); }

        void At(Component on, float x, float y, float w, float h)
        {
            var r = Box(on); string what = on.name + " " + r;
            Assert.AreEqual(x, r.x, .05f, what); Assert.AreEqual(y, r.y, .05f, what); Assert.AreEqual(w, r.width, .05f, what); Assert.AreEqual(h, r.height, .05f, what);
        }

        void Text(TMP_Text t, string s, float x, float baseline, DeskFont font, float px, float spacing, string hex)
        {
            var at = Point(t.transform.position); Assert.AreEqual(s, Plain(t)); Assert.AreEqual(x, at.x, .05f, s); Assert.AreEqual(baseline, at.y, .001f, s); Assert.AreEqual(px, t.fontSize, 1e-3f, s);
            Assert.AreEqual(spacing, t.characterSpacing * px / 100, 1e-3f, s); Assert.AreSame(DeskTheme.Active.Font(font), t.font, s); Assert.AreEqual(hex, Hex(t.color), s);
            Assert.AreSame(RaidTheme.Active.steelText.For(t.font, t.color), t.fontSharedMaterial, s);
        }

        static RaidFieldLogModel Phase(params (string text, RaidFieldLogTone tone)[] lines) => new RaidFieldLogModel { Lines = lines.Select(l => new RaidFieldLogLine { Text = l.text, Tone = l.tone }).ToArray() };
        static RaidFieldLogModel Record(int lines) => new RaidFieldLogModel { Record = true, Lines = Enumerable.Range(1, lines).Select(i => new RaidFieldLogLine { Text = "satır " + i, Tone = RaidFieldLogTone.Old }).ToArray() };

        /// <summary>R04: çekmece (16; 931) 420 × 133, başlık Plex 600 14, L tuşu (392; 943), satırlar Plex 15 (34; 991 + 23i); biten soluk ve üstü çizili.</summary>
        [Test]
        public void Phase_SitsWhereTheDesignDrawsIt()
        {
            WithHud(() =>
            {
                Assert.IsFalse(log.gameObject.activeSelf, "evre ya da kayıt yokken kapalı"); Assert.AreEqual("Corners", log.transform.parent.name, "baskın bitince köşelerle söner");
                log.Render(Phase(("2 · DRON → Walter −1", RaidFieldLogTone.Now), ("1 · ROBOT · iptal", RaidFieldLogTone.Done), ("3 · HAVAN · sırada", RaidFieldLogTone.Next)));
                At(log, 16, 931, 420, 133); var panel = PersonCardProbe.Get<SteelPanelGraphic>(log, "panel"); Assert.AreEqual((SteelPanelGraphic.StripKind.Neutral, Mute), (panel.Strip, Hex(panel.Line(RaidTheme.Active))), "soldaki çizgi gri"); Assert.IsTrue(panel.raycastTarget, "tık tahtaya sızmaz");
                Text(PersonCardProbe.Get<TMP_Text>(log, "title"), "SAHA GÜNLÜĞÜ", 34, 961, DeskFont.PlexMonoSemiBold, 14, 2, Mute);
                // Kayıt 28: tuş göstergeleri kalktı (RaidKeyCaps): L başlığı çizilmez, L tuşu yine çalışır
                var key = PersonCardProbe.Get<TMP_Text>(log, "keyText"); Assert.IsFalse(key.gameObject.activeInHierarchy, "L tuş başlığı gizli");
                var l = Lines();
                Text(l[0], "2 · DRON → Walter −1", 34, 991, DeskFont.PlexMonoSemiBold, 15, 0, Ink); Text(l[1], "1 · ROBOT · iptal", 34, 1014, DeskFont.PlexMonoRegular, 15, 0, Off); Text(l[2], "3 · HAVAN · sırada", 34, 1037, DeskFont.PlexMonoRegular, 15, 0, Second);
                var strike = PersonCardProbe.Get<SteelPartGraphic>(log, "strike"); Assert.AreEqual(SteelPartGraphic.PartKind.Strike, strike.Kind); float w = l[1].GetPreferredValues(l[1].text).x; At(strike, 32, 1009 - .9f, w + 4, 1.8f);
                var arrows = PersonCardProbe.All<Image>(log, "arrows"); Assert.AreEqual((2, true, false), (arrows.Length, arrows[0].gameObject.activeSelf, arrows[1].gameObject.activeSelf)); At(arrows[0], 116.9f, 985.3f, 11.3f, 6.2f); Assert.AreEqual(Ink, Hex(arrows[0].color));
                Assert.AreEqual(19 * 9 + 15, l[0].GetPreferredValues(l[0].text).x, .1f, "ok bir em: tasarımdaki gibi Walter x 139'da");
                Assert.IsFalse(PersonCardProbe.Get<SteelPartGraphic>(log, "track").gameObject.activeSelf, "kaydırma izi yok");
                Assert.IsFalse(log.GetComponentsInChildren<TMP_Text>(true).Any(t => t.raycastTarget), "tıkı panel tutar");
                log.Render(Phase(("1 · ROBOT · sırada", RaidFieldLogTone.Next))); Assert.IsFalse(strike.gameObject.activeSelf, "bitmiş satır yoksa çizgi yok"); At(log, 16, 977, 420, 87);
                log.Render(null); Assert.IsFalse(log.gameObject.activeSelf); log.Render(Phase()); Assert.IsFalse(log.gameObject.activeSelf, "satır yoksa boş çekmece açılmaz");
            });
        }

        /// <summary>Boy 54 + satır × 23 + 10, alt kenar hep 1064; en çok 15 satır (409 px) görünür, en yenisi altta; kalanı tekerlekle kayar, iz yerini gösterir.</summary>
        [Test]
        public void Record_GrowsToFifteenLines_ThenScrolls()
        {
            WithHud(() =>
            {
                Assert.AreEqual((int)RaidTheme.Active.Number("hud.ek5.log.maxLines"), Lines().Length, "sınır prefab'ın satır sayısıdır: jeton değişirse satırlar da değişmeli");
                var track = PersonCardProbe.Get<SteelPartGraphic>(log, "track"); var thumb = PersonCardProbe.Get<SteelPartGraphic>(log, "thumb");
                var wheel = new GameObject("Olaylar", typeof(EventSystem)); wheel.transform.SetParent(screen.parent, false);
                void Wheel(float y) => log.OnScroll(new PointerEventData(wheel.GetComponent<EventSystem>()) { scrollDelta = new Vector2(0, y) });
                foreach (int n in new[] { 1, 3, 8, 14, 15 })
                {
                    log.Render(null); log.Render(Record(n)); At(log, 16, 1064 - (54 + n * 23 + 10), 420, 54 + n * 23 + 10); Assert.IsFalse(track.gameObject.activeSelf, n + " satır sığar");
                    Assert.AreEqual(n, Written().Length); Assert.AreEqual(1064 - 10 - 17, Point(Lines()[n - 1].transform.position).y, .01f, "son satırın tabanı alt kenardan 27 px"); Wheel(4); Assert.AreEqual(0, log.First, "kayacak satır yok");
                }
                log.Render(null); log.Render(Record(40)); At(log, Widest.x, Widest.y, Widest.width, Widest.height); Assert.AreEqual((40, 25, 15), (log.Rows, log.First, log.Shown)); Assert.AreEqual("satır 40", Written().Last(), "en yenisi altta");
                Assert.IsTrue(track.gameObject.activeSelf && thumb.gameObject.activeSelf); var bar = Box(track); Assert.AreEqual(3, bar.width, .01f); Assert.AreEqual(bar.yMax, Box(thumb).yMax, .01f, "en altta"); Assert.Greater(bar.xMin, 34 + 380, "iz yazıya değmez"); Assert.Less(bar.xMax, 436);
                Wheel(2); Assert.AreEqual(24, log.First, "yukarı: daha eski"); Assert.AreEqual("satır 39", Written().Last()); Assert.Less(Box(thumb).yMax, bar.yMax);
                log.Render(Record(41)); Assert.AreEqual(24, log.First, "okuyan yukarıdayken yeni satır onu kaydırmaz");
                Wheel(1000); Assert.AreEqual(0, log.First); Assert.AreEqual("satır 1", Written()[0]); Assert.AreEqual(bar.yMin, Box(thumb).yMin, .01f, "en üstte"); Wheel(-1000); Assert.AreEqual(26, log.First);
                log.Render(Record(43)); Assert.AreEqual("satır 43", Written().Last(), "en alttayken yeni satır görünür"); Wheel(10); log.Render(null); log.Render(Record(43)); Assert.AreEqual(28, log.First, "yeniden açılınca en yenisinde");
            });
        }

        /// <summary>Kaydın uzun satırı boşluktan sarar (42 harf, 380 px), söz yitmez; tek söz sığmıyorsa harften bölünür. Yeni turun satırı ink, eskisi ink2,
        /// YZ'nin dinlediği satır kendi renginde; üstü çizili satır yok.</summary>
        [Test]
        public void Record_WrapsWholeText_AndColoursByTurn()
        {
            WithHud(() =>
            {
                string[] Rows(string s) { var rows = new List<string>(); RaidFieldLogView.Wrap(s, 42, rows.Add); return rows.ToArray(); }
                CollectionAssert.AreEqual(new[] { "kısa" }, Rows("kısa")); CollectionAssert.AreEqual(new[] { new string('a', 42), new string('a', 8) + " b" }, Rows(new string('a', 50) + " b"));
                string longest = Loc.F("Saha raporu · {0}: {1}", Loc.T(Baskin.RegionEvents["raf"].Name), Loc.T(Baskin.RegionEvents["raf"].Desc));
                var model = RaidFieldLogText.Record(new[] { new RaidLogModel { Text = longest, Kind = "sys" }, new RaidLogModel { Text = "eski", Kind = "us", Turn = 1 }, new RaidLogModel { Text = "dinlendi", Kind = "ai", Turn = 2 }, new RaidLogModel { Text = "yeni", Kind = "us", Turn = 2 } }, 2);
                log.Render(model); var l = Lines(); int n = log.Rows; Assert.Greater(n, 5); Assert.AreEqual(longest, string.Join(" ", Written().Take(n - 3)), "metin tam");
                foreach (var t in l.Take(n)) { Assert.LessOrEqual(t.GetPreferredValues(t.text).x, 380.1f, t.text); Assert.AreEqual(15, t.fontSize); Assert.AreSame(DeskTheme.Active.Font(DeskFont.PlexMonoRegular), t.font); }
                Assert.AreEqual((Second, Second, Ai, Ink), (Hex(l[0].color), Hex(l[n - 3].color), Hex(l[n - 2].color), Hex(l[n - 1].color)));
                Assert.IsFalse(PersonCardProbe.Get<SteelPartGraphic>(log, "strike").gameObject.activeSelf);
                Assert.AreEqual(RaidFieldLogTone.Turn, RaidFieldLogText.Record(new[] { new RaidLogModel { Text = longest, Kind = "sys" } }, 1).Lines[0].Tone, "açılışın satırı ilk turun sayılır");
            });
        }

        static RaidFieldLogText.Machine M(int order, RaidFieldLogText.Step step, string target = "Walter", int damage = 1) =>
            new RaidFieldLogText.Machine { Unit = order, Order = order, Name = "DRON", Target = target, Step = step, Damage = damage, Struck = damage > 0 };

        /// <summary>1–8 makine: evre ilerledikçe her adımda şimdi, en son biten, sıradaki; en çok üç satır. Oynamadan düşen "iptal" durur ve sıradaki olmaz.</summary>
        [Test]
        public void PhaseLines_FollowTheOrder_OneToEightMachines()
        {
            WithHud(() =>
            {
                for (int n = 1; n <= 8; n++)
                {
                    var all = Enumerable.Range(1, n).Select(i => M(i, RaidFieldLogText.Step.Waiting)).ToList();
                    CollectionAssert.AreEqual(new[] { "1 · DRON · sırada" }, RaidFieldLogText.Phase(all).Lines.Select(l => l.Text), "evre açılırken");
                    for (int k = 1; k <= n; k++)
                    {
                        if (k > 1) all[k - 2].Step = RaidFieldLogText.Step.Done; all[k - 1].Step = RaidFieldLogText.Step.Now; var p = RaidFieldLogText.Phase(all);
                        var want = new List<(string, RaidFieldLogTone)> { (k + " · DRON → Walter −1", RaidFieldLogTone.Now) }; if (k > 1) want.Add((k - 1 + " · DRON → Walter −1", RaidFieldLogTone.Done)); if (k < n) want.Add((k + 1 + " · DRON · sırada", RaidFieldLogTone.Next));
                        CollectionAssert.AreEqual(want, p.Lines.Select(l => (l.Text, l.Tone)), n + " makine, " + k + ". oynuyor"); log.Render(p); Assert.AreEqual(54 + want.Count * 23 + 10, Box(log).height, .05f);
                    }
                    RaidFieldLogText.Close(all); CollectionAssert.AreEqual(new[] { (n + " · DRON → Walter −1", RaidFieldLogTone.Done) }, RaidFieldLogText.Phase(all).Lines.Select(l => (l.Text, l.Tone)), "son hamle bitti");
                }
                var mixed = new List<RaidFieldLogText.Machine> { M(1, RaidFieldLogText.Step.Cancelled), M(2, RaidFieldLogText.Step.Now, damage: 0), M(3, RaidFieldLogText.Step.Cancelled), M(4, RaidFieldLogText.Step.Waiting) };
                CollectionAssert.AreEqual(new[] { "2 · DRON → Walter", "1 · DRON · iptal", "4 · DRON · sırada" }, RaidFieldLogText.Phase(mixed).Lines.Select(l => l.Text)); mixed[1].Cut = true; Assert.AreEqual("2 · DRON · iptal", RaidFieldLogText.Line(mixed[1]), "sise kesildi");
                Assert.IsEmpty(RaidFieldLogText.Phase(new List<RaidFieldLogText.Machine>()).Lines, "makine yok: günlük açılmaz");
            });
        }

        /// <summary>Core'un kendi evreleri, 12 bölgenin tek odasında ve örnek tahtada: her efektten sonra en çok üç satır, sırası artar; oynayan makinenin hedefi
        /// yazılı, vurduğu karedeki hasar efekti oynadığında −n yazılır; okumak tahtayı değiştirmez.</summary>
        [Test]
        public void Phase_ReadsCoresEffects_InEveryRegion()
        {
            var plan = FacilityMaps.For(79); int phases = 0, hits = 0, cut = 0; var lines = new SortedSet<string>(); var lang = DeskLoc.Instance.Lang;
            IEnumerable<Baskin.BState> Boards()
            {
                for (int seed = 1; seed <= 6; seed++)
                {
                    yield return Baskin.Create(new RaidParams { Seed = seed, Compute = 3 });
                    foreach (var def in GameData.Regions) yield return RaidChain.Open(FacilityDeskKit.Bal(), plan, Order(plan, def, seed), new List<RoomReport>());
                }
            }
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                foreach (var B in Boards())
                    while (B.Phase == "player")
                    {
                        var before = B.Clone(); var all = RaidFieldLogText.Open(B, Baskin.Intents(B)); CollectionAssert.IsOrdered(all.Select(m => m.Order)); Assert.AreEqual(all.Count, all.Select(m => m.Order).Distinct().Count(), "sıra numaraları tekil");
                        if (!Baskin.EndTurn(B)) break; phases++; var fx = B.FxList;
                        for (int i = 0; i < fx.Count; i++)
                        {
                            RaidFieldLogText.Play(all, fx, i, before, (x, y) => "E5"); var p = RaidFieldLogText.Phase(all).Lines; Assert.LessOrEqual(p.Length, 3);
                            CollectionAssert.IsOrdered(p.Select(l => (int)l.Tone).ToArray(), "şimdi, biten, sıradaki"); Assert.LessOrEqual(p.Count(l => l.Tone == RaidFieldLogTone.Now), 1);
                            foreach (var l in p) { Assert.IsFalse(l.Text.Contains("→ ·") || l.Text.EndsWith("→ ") || l.Text.Contains("→  "), l.Text); lines.Add(l.Text); }
                            var now = all.FirstOrDefault(m => m.Step == RaidFieldLogText.Step.Now);
                            if (now == null || i == 0 || fx[i].K != "dmg" || fx[i - 1].K != "attack" || fx[i - 1].X != fx[i].X || fx[i - 1].Y != fx[i].Y) continue;
                            hits++; StringAssert.EndsWith(" −" + fx[i].N, p[0].Text, "vuruşun hasarı efektiyle yazılır");
                        }
                        RaidFieldLogText.Close(all); Assert.IsFalse(RaidFieldLogText.Phase(all).Lines.Any(l => l.Tone != RaidFieldLogTone.Done)); cut += all.Count(m => m.Cut || m.Step == RaidFieldLogText.Step.Cancelled);
                    }
            }
            finally { DeskLoc.Instance.SetLanguage(lang); }
            Debug.Log(phases + " evre, " + hits + " vuruş, " + cut + " iptal, " + lines.Count + " ayrı satır: " + string.Join(" | ", lines.Select(l => l.Substring(4)).Distinct().OrderBy(l => l).Take(90)));
            Assert.Greater(phases, 100); Assert.Greater(hits, 20);
        }

        static RaidParams Order(FacilityPlan plan, RegionDef def, int seed)
        {
            var wing = plan.Wing(plan.Region(def.Id).First().SectorId);
            return new RaidParams
            {
                Seed = seed, Region = def.Id, SectorId = wing[0].SectorId, MissionKind = wing[0].Mission, Traits = new List<string> { def.Trait }, Signature = def.Enemy,
                Event = FacilityMaps.EventFor(def, FacilityRules.All), Tier = 1, RaidNumber = 1, Tactics = 1, MapSeed = 79, Rooms = wing.Select(r => r.Id).ToList(),
            };
        }

        /// <summary>Bütün makine türleri, niyetler, hedefler ve adlar iki dilde: evrenin satırı tek satır ve 380 px'in içinde. Türkçede hepsi 15 px'te sığar;
        /// İngilizcede en uzun birkaçı küçülür, 14 px'in altına inmez (<see cref="RaidPersonCardView.Fit"/>).</summary>
        [Test]
        public void PhaseLines_FitOneLine_TrEn()
        {
            WithHud(() =>
            {
                var probe = Lines()[0]; var report = new List<string>(); probe.gameObject.SetActive(true);
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang); probe.font = DeskTheme.Active.Font(DeskFont.PlexMonoSemiBold); probe.fontSize = 15; float widest = 0; string which = null; var small = new SortedSet<string>(); int count = 0;
                    var B = Baskin.Create(new RaidParams { Seed = 11, Compute = 3 }); var foe = B.Units.First(u => u.Side == 'e');
                    var machines = Baskin.UnitTypes.Keys.Where(k => !Baskin.UnitTypes[k].Side.Equals('p')).Select(k => { foe.Type = k; return RaidFieldLogText.NameOf(foe); }).Append("BERNARD").Distinct().ToArray();
                    var kinds = new[] { "shoot", "melee", "lob", "blast", "flame", "emp", "repair", "shield", "clone", "build", "seal", "lock", "frost", "ram", "pull", "thrust", "duman", "kanca", "sabotaj" }.Select(RaidInspectText.IntentName);
                    var targets = Baskin.ObjNames.Values.Select(n => Loc.T(n)).Append(Loc.T("İkmal kasası")).Concat(kinds).Concat(CandidateData.Names).Concat(CandidateData.Founders).Concat(Baskin.UnitTypes.Values.Select(u => u.Name)).Append("E5").Where(s => !string.IsNullOrEmpty(s)).Distinct().ToArray();
                    foreach (var name in machines) foreach (var target in targets)
                    {
                        var m = new RaidFieldLogText.Machine { Order = 8, Name = name, Target = target, Damage = 2, Struck = true, Step = RaidFieldLogText.Step.Now }; string s = RaidFieldLogText.Line(m); probe.fontSize = 15; float w = probe.GetPreferredValues(s).x + 6; count++; // ok 9 değil 15 px
                        if (w > widest) { widest = w; which = s; }
                        if (w > 380) { small.Add(name + " → " + target); log.Render(Phase((s, RaidFieldLogTone.Now))); Assert.LessOrEqual(probe.GetPreferredValues(probe.text).x, 380.1f, s); Assert.GreaterOrEqual(probe.fontSize, 14, s); }
                    }
                    report.Add(lang + " " + count + " satır, en geniş " + widest.ToString("0.0") + " px: " + which + ", küçülen " + small.Count + ": " + string.Join("; ", small)); if (lang == DeskLang.Tr) Assert.IsEmpty(small);
                }
                Debug.Log("en geniş evre satırı · " + string.Join(" | ", report));
            });
        }

        /// <summary>Sol altta tek panel, son istenen görünür (Ek5-V215): kayıt açılınca kart gizlenir ama seçim sürer, kapanınca döner; kişi seçmek ve hamle
        /// kurmak kaydı kapatır; rozet kayıt açılınca sıfırlanır.</summary>
        [Test]
        public void Record_AndPersonCard_ShareTheCorner()
        {
            WithRaid(source =>
            {
                // Kayıt 28: seçim anahtarı cep sırasıdır ('1'–'3', Baskin.UnitKey): 1. cep (Levye) ve 2. cep (EMP kiti)
                var card = PersonCardProbe.Card(hud); var (a, b) = (Kit.Letter(Kit.Team(source.State, "tek")), Kit.Letter(Kit.Team(source.State, "emp")));
                void Corner(bool record, bool person, string when) { Assert.AreEqual((record, person), (log.gameObject.activeSelf, card.gameObject.activeSelf), when); }
                Corner(false, false, "kimse seçili değil"); source.Panel("log"); Corner(true, false, "L"); Assert.IsTrue(source.Current.FieldLog.Record); Assert.AreEqual(source.Current.Log.Length, source.Current.FieldLog.Lines.Length); Assert.AreEqual(0, source.Current.LogUnreadCount, "okundu");
                source.Select(a); Corner(false, true, "kişi seçildi"); source.Panel("log"); Corner(true, false, "kayıt kartı gizler"); Assert.AreEqual(a, source.Selected, "seçim sürer"); Assert.IsNotNull(source.Current.UnitCard);
                source.Panel("log"); Corner(false, true, "kapanınca kart döner"); source.Panel("log"); source.Select(a); Corner(false, true, "aynı kişiye tık"); source.Panel("log"); source.SelectNext(); Corner(false, true, "Tab"); Assert.AreNotEqual(a, source.Selected);
                source.Select(b); source.Panel("log"); source.Arm(); Corner(false, true, "Q: yetenek kuruldu"); Assert.IsTrue(source.Armed); source.Panel("log"); Corner(true, false, "kip sürerken kayıt"); source.Cancel(); Assert.IsFalse(source.Armed, "Esc önce kipi kapatır (bugünkü sıra)"); Corner(true, false, "kayıt açık kalır");
                source.Cancel(); Assert.AreEqual('\0', source.Selected); Corner(true, false, "sonra seçimi"); source.Cancel(); Corner(false, false, "sonra kaydı");
                source.Panel("log"); source.Panel("rules"); Corner(false, false, "kurallar kaydın yerine açılır");
            });
        }

        /// <summary>Makine evresi: EMRİ İLET açık kaydı kapatır. SonSalter_TelsizKonusmalari'dan beri evreyi telsiz kutusu anlatır, günlük kendiliğinden
        /// açılmaz (<c>hud.ek5.radio.phaseLog</c> false); L yalnız o evre için açar ve kapatır, okundu saymaz.</summary>
        [Test]
        public void Phase_StaysClosedForTheRadio_AndLTogglesOnlyThatPhase()
        {
            WithRaid(source =>
            {
                var B = source.State; var foe = Kit.Machine(B, 4, 2); foe.Type = "dron"; foe.Order = 1; foe.Intent = new Baskin.Intent { Kind = "shoot", Dir = 2, Range = 8 };
                typeof(RaidDataSource).GetMethod("CaptureRoster", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(source, null);
                source.Panel("log"); Assert.IsTrue(log.gameObject.activeSelf); Say(B, "yeni satır"); typeof(RaidDataSource).GetField("unread", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(source, true); Kit.Republish(source); int unread = source.Current.LogUnreadCount; Assert.Greater(unread, 0);
                for (int i = 0; i < 2 && B.Phase == "player"; i++) source.EndTurn(); Assert.AreEqual("enemy", B.Phase);
                Assert.IsNull(source.Current.OpenPanel, "açık kayıt kapandı"); Assert.IsNull(source.Current.FieldLog, "telsiz varken evrenin günlüğü kendiliğinden açılmaz"); Assert.IsFalse(log.gameObject.activeSelf);
                source.Panel("log"); CollectionAssert.AreEqual(new[] { "1 · DRON · sırada" }, Written(), "L bu evre için açar"); Assert.IsFalse(source.Current.FieldLog.Record); Assert.AreEqual(unread, source.Current.LogUnreadCount, "evrenin günlüğü okundu saymaz");
                source.Panel("log"); Assert.IsFalse(log.gameObject.activeSelf, "L bu evre için kapatır"); source.Panel("log"); CollectionAssert.AreEqual(new[] { "1 · DRON · sırada" }, Written()); Assert.AreEqual(unread, source.Current.LogUnreadCount);
                B.Phase = "player"; Kit.Republish(source); Assert.IsFalse(log.gameObject.activeSelf, "evre bitince kapanır");
            });
        }

        static void Say(Baskin.BState B, string text) => B.Log.Add(new Baskin.LogLine { Text = text, Kind = "us", Turn = B.Turn });

        /// <summary>Ek5-B6b devri: bölge kuralının tam açıklaması kayıtta, 12 bölgenin 12'sinde, iki dilde ve sarılmış hâliyle eksiksiz.</summary>
        [Test]
        public void Record_HoldsTheRegionReport_InAllTwelveRegions()
        {
            WithHud(() =>
            {
                var plan = FacilityMaps.For(79); var go = new GameObject("Baskın verisi"); go.SetActive(false); var source = go.AddComponent<LiveRaidDataSource>(); var seen = new List<string>();
                try
                {
                    Assert.AreEqual(12, GameData.Regions.Length);
                    foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                    foreach (var def in GameData.Regions)
                    {
                        DeskLoc.Instance.SetLanguage(lang); string id = FacilityMaps.EventFor(def, FacilityRules.All);
                        source.OpenForValidation(RaidChain.Open(FacilityDeskKit.Bal(), plan, Order(plan, def, 5), new List<RoomReport>())); Assert.AreEqual(id, source.State.Ev?.Id, def.Id); source.Panel("log");
                        string report = Loc.F("Saha raporu · {0}: {1}", Loc.T(Baskin.RegionEvents[id].Name), Loc.T(Baskin.RegionEvents[id].Desc)); Assert.AreEqual(1, source.Current.FieldLog.Lines.Count(l => l.Text == report), def.Id + ": " + report);
                        log.Render(source.Current.FieldLog); var rows = new List<string>(); foreach (var line in source.Current.FieldLog.Lines) RaidFieldLogView.Wrap(line.Text, 42, rows.Add); Assert.AreEqual(rows.Count, log.Rows, def.Id); StringAssert.Contains(report, string.Join(" ", rows), def.Id);
                        if (lang == DeskLang.Tr) seen.Add(def.Id);
                    }
                    Assert.AreEqual(12, seen.Distinct().Count());
                }
                finally { Object.DestroyImmediate(go); }
            });
        }

        /// <summary>En uzun kayıt (420 × 409) hiçbir karenin üstüne gelmez: Baskın sahnesinin kendi kamerasından, 16:9.</summary>
        [Test]
        public void TallestRecord_CoversNoTile()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single(); var cam = board.Camera; cam.aspect = 16f / 9;
                Vector2 On(float x, float y) { var v = cam.WorldToViewportPoint(board.transform.TransformPoint(RaidBoard3D.W(x, y))); return new Vector2(v.x * 1920, (1 - v.y) * 1080); }
                // Kare eşkenar dörtgen: kutunun sağ üst köşesi tahtanın sol alt kenarının (A sütununun dışı) dışında kalıyorsa hiçbirine değmez
                var corner = new Vector2(Widest.xMax, Widest.yMin); Vector2 left = On(-.5f, -.5f), bottom = On(-.5f, 7.5f); float edge = Mathf.Lerp(left.y, bottom.y, (corner.x - left.x) / (bottom.x - left.x));
                Debug.Log("tahtanın sol alt kenarı x " + corner.x + "'de y " + edge.ToString("0.0") + "; çekmecenin üstü " + corner.y); Assert.Less(left.x, corner.x); Assert.Less(edge, corner.y, "tahta kenarı çekmecenin köşesinin üstünde");
                for (int x = 0; x < Baskin.N; x++) for (int y = 0; y < Baskin.N; y++) Assert.IsFalse(Widest.Contains(On(x, y)), x + "," + y); cam.ResetAspect();
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
