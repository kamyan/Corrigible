using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Corrigible.Desk.Tests.RaidPanelsRig;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-E12c · KURALLAR kartı (<see cref="RaidRulesCardView"/>, RaidPanels.prefab; Ek5-S114 (a), Ek5-V233) ve metinleri (<see cref="RaidRulesText"/>).
    /// Tasarımda çizilmemiş: yeri, başlığı ve tuşu kardeşi saha günlüğünden, beklenenler elle yazılı. Gerçek tuş ve tık kısa Play'de denendi. Sahnesiz.
    /// </summary>
    public sealed class RaidRulesCardTests
    {
        static readonly string[] Teams = { "TEA", "TEM", "TES", "TMS" }, Duties = { "sunucu", "ikmal", "savunma" };

        static RaidViewModel State(string duty, string team, string kit) { var vm = Vm("rules"); vm.Team = Team(team); vm.IsLootMission = duty == "ikmal"; vm.CableName = kit == null ? null : RaidKitText.Cable(kit); vm.RulesDefense = duty == "savunma" ? FacilityDefenseRaidText.Rules(10) : null; return vm; }

        static T Get<T>(RaidPanelsRig r, string field) where T : Object => PersonCardProbe.Get<T>(r.Panels.Rules, field);
        static T[] Pool<T>(RaidPanelsRig r, string field) where T : Object { var a = new SerializedObject(r.Panels.Rules).FindProperty(field); return Enumerable.Range(0, a.arraySize).Select(i => (T)a.GetArrayElementAtIndex(i).objectReferenceValue).ToArray(); }

        /// <summary>Kart SIRA'nın altında, EMRİ İLET'in sağ kenarında başlar; başlığı ve tuşu saha günlüğününki gibi, ? tuşu kapatır.</summary>
        [Test]
        public void Card_SitsUnderTheButtons_WithTheFieldLogsTitleAndKey()
        {
            With(r =>
            {
                var card = r.Panels.Rules; r.Hud.Render(Vm()); Assert.IsFalse(card.gameObject.activeSelf);
                r.Hud.Render(State("sunucu", "TEA", null)); Assert.IsTrue(card.gameObject.activeSelf);
                var box = r.Box(card); Assert.AreEqual((1284f, 132f, 1904f), (box.xMin, box.yMin, box.xMax)); Assert.AreEqual(10, box.yMin - r.Box(PersonCardProbe.Get<SteelPanelGraphic>(PersonCardProbe.Get<RaidTopButtonsView>(r.Hud, "topButtons"), "orders")).yMax, .01f, "SIRA açıkta");
                var panel = card.GetComponent<SteelPanelGraphic>(); Assert.AreEqual((SteelPanelGraphic.StripKind.None, true, true), (panel.Strip, panel.Screws, panel.raycastTarget), "vidalı, şeritsiz, tıkı tahtaya geçirmez");
                r.Text(Get<TMP_Text>(r, "title"), "KURALLAR KARTI", 1302, 162, DeskFont.PlexMonoSemiBold, 14, 2, Ink); // Ek5-I6a: başlık açık sekmedir, rengi Mute'tan Ink'e

                // ? tuşu: saha günlüğünün L'si gibi sağdan 44, üstten 12; tıklama kutusu 40 × 40
                var close = Get<Button>(r, "close"); var cap = Get<TMP_Text>(r, "closeText").transform.parent.GetComponent<SteelPartGraphic>(); Assert.AreEqual(SteelPartGraphic.PartKind.Key, cap.Kind);
                r.At(cap, 1860, 144, 24, 24); r.At(close, 1852, 136, 40, 40); r.Text(Get<TMP_Text>(r, "closeText"), "?", 1872, 161, DeskFont.PlexMonoSemiBold, 14, 0, Mute);
                Assert.AreEqual((Selectable.Transition.None, Navigation.Mode.None, true), (close.transition, close.navigation.mode, close.targetGraphic.raycastTarget)); CollectionAssert.AreEqual(new[] { close, Get<Button>(r, "rulesTab"), Get<Button>(r, "roomTab") }, card.GetComponentsInChildren<Button>(true), "? ve iki sekme (Ek5-I6a)");
                r.Panels.Bind(r.Pressed); close.onClick.Invoke(); Assert.AreEqual(1, r.Pressed.Rules); r.Panels.Unbind(); close.onClick.Invoke(); Assert.AreEqual(1, r.Pressed.Rules, "bağ çözülür");

                var rule = Get<SteelPartGraphic>(r, "divider"); Assert.AreEqual(SteelPartGraphic.PartKind.Rule, rule.Kind); Assert.AreSame(card.transform, rule.transform.parent, "çizginin rengi panelin geçişinden"); Assert.AreEqual((1302f, 584f, 1f), (r.Box(rule).x, r.Box(rule).width, r.Box(rule).height));
            });
        }

        /// <summary>
        /// Bütün hâllerde (iki dil, üç görev, kadroda Madenci ve Sis uzmanı, on iki kit) kart 620 px enindedir ve 960'ın altına inmez: EMRİ İLET ve Geri al
        /// hep açıktadır. Yazı en az 16 px, tabanlar tam pikselde, satırlar üst üste gelmez, hiçbir söz kesilmez; lejantın adı komşu işarete değmez.
        /// </summary>
        [Test]
        public void EveryState_EndsAboveTheOrderButton_AndCutsNothing()
        {
            With(r =>
            {
                var heights = new HashSet<float>(); var lines = Pool<TMP_Text>(r, "lines"); var names = Pool<TMP_Text>(r, "names"); var legend = Get<RectTransform>(r, "legend");
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                foreach (var duty in Duties)
                foreach (var team in Teams)
                foreach (bool stretcher in new[] { false, true })
                foreach (var kit in RaidKitText.KitIds.Append(null))
                {
                    DeskLoc.Instance.SetLanguage(lang); var vm = State(duty, team, kit); vm.Stretcher = stretcher; r.Panels.Render(vm); string at = lang + " " + duty + " " + team + " " + kit + (stretcher ? " sedye" : "");
                    var box = r.Box(r.Panels.Rules); Assert.AreEqual((1284f, 132f, 620f), (box.x, box.y, box.width), at); Assert.LessOrEqual(box.yMax, 960.01f, at); heights.Add(box.height);
                    float above = 162;
                    foreach (var t in lines.Where(t => t.gameObject.activeSelf).Concat(names))
                    {
                        t.ForceMeshUpdate(true, true); var info = t.textInfo; string what = at + ": " + t.text; float baseline = r.Point(t.transform.position).y;
                        Assert.AreEqual(Mathf.Round(baseline), baseline, .001f, what + " tabanı"); Assert.AreEqual(16, t.fontSize, what); Assert.AreEqual(TextOverflowModes.Overflow, t.overflowMode, what);
                        Assert.IsTrue(info.characterInfo.Take(info.characterCount).All(c => c.isVisible || char.IsWhiteSpace(c.character)), what + " kesilmez"); Assert.IsFalse(info.characterInfo.Take(info.characterCount).Any(c => c.character == '…'), what);
                        Assert.LessOrEqual(r.Point(t.transform.TransformPoint(t.textBounds.max)).x, 1904 - 18 + .5f, what + " sağ pay");
                        if (names.Contains(t)) continue;
                        Assert.AreEqual(above == 162 ? 194 : above + 32, baseline, .01f, what + " üstündekinden 32 px aşağıda"); above = baseline + (info.lineCount - 1) * 22;
                        Assert.AreEqual(above, baseline - (info.lineInfo[info.lineCount - 1].baseline - info.lineInfo[0].baseline), .01f, what + " satır adımı 22");
                    }
                    var rule = r.Box(Get<SteelPartGraphic>(r, "divider")); Assert.AreEqual(above + 17, rule.yMin, .01f, at); Assert.AreEqual(above + 17 + 27, r.Box(legend).yMin, .01f, at); Assert.AreEqual(r.Box(legend).yMax + 20, box.yMax, .01f, at);
                    // İki sütunlu satırlar: ad sağındaki işarete değmez
                    var marks = legend.Cast<RectTransform>().Where(m => m.GetComponent<Image>() != null).ToArray(); Assert.AreEqual(names.Length, marks.Length);
                    foreach (var name in names)
                    {
                        float right = r.Point(name.transform.position).x + name.preferredWidth, y = r.Point(name.transform.position).y - 6;
                        foreach (var m in marks) { var b = r.Box(m); if (Mathf.Abs(b.center.y - y) < 2 && b.xMin > r.Point(name.transform.position).x) Assert.Less(right + 8, b.xMin, at + ": " + name.text); }
                    }
                }
                Assert.AreEqual(816, heights.Max(), "en uzun hâl: İngilizce, Madenci ve Sis uzmanı"); Assert.Greater(heights.Count, 4, "boy yazıdan");
            });
        }

        // ---------- BU ODADA (Ek5-I6a; Ek5-S117 (b)) ----------
        static RaidViewModel Room(Baskin.BState B, bool guide) { var vm = Vm("rules"); vm.RulesRoom = true; vm.RoomRules = RaidRoomRulesText.Groups(B, B, guide); return vm; }

        /// <summary>İki sekme başlık satırında: açık olan parlak ve altı çizgili, öbürü soluk; tıklama kutuları 40 px, birbirine ve ? tuşuna binmez. Tık ve ok tuşları sayfayı çevirir.</summary>
        [Test]
        public void Tabs_ShowTheOpenPage_AndTurnIt()
        {
            With(r =>
            {
                var titles = new[] { Get<TMP_Text>(r, "title"), Get<TMP_Text>(r, "roomTitle") }; var tabs = new[] { Get<Button>(r, "rulesTab"), Get<Button>(r, "roomTab") }; var line = Get<SteelPartGraphic>(r, "tabLine"); var page = Get<RaidRoomRulesView>(r, "room");
                foreach (var (lang, names) in new[] { (DeskLang.Tr, new[] { "KURALLAR KARTI", "BU ODADA" }), (DeskLang.En, new[] { "RULES CARD", "IN THIS ROOM" }) }) foreach (bool second in new[] { false, true })
                {
                    DeskLoc.Instance.SetLanguage(lang); var vm = State("sunucu", "TEA", null); if (second) vm = Room(RaidRoomRulesTextTests.Board("weu", "sunucu", 2), false); r.Panels.Render(vm); string at = lang + " " + second; float x = 1302;
                    for (int i = 0; i < 2; i++)
                    {
                        bool open = second == (i == 1); r.Text(titles[i], names[i], x, 162, DeskFont.PlexMonoSemiBold, 14, 2, open ? Ink : Mute); titles[i].ForceMeshUpdate(true, true); float right = r.Point(titles[i].transform.TransformPoint(titles[i].textBounds.max)).x;
                        var hit = r.Box(tabs[i]); Assert.AreEqual((x - 14, 137f, 40f), (hit.x, hit.y, hit.height), at); Assert.AreEqual(right + 14, hit.xMax, 2, at); Assert.GreaterOrEqual(hit.width, 40);
                        if (open) { var u = r.Box(line); Assert.AreEqual((x, 169f, 2f), (u.x, u.y, u.height), at); Assert.AreEqual(right, u.xMax, 2, at + ": çizgi yazının eninde"); Assert.AreEqual(Ink, Hex(line.color)); Assert.AreEqual(SteelPartGraphic.PartKind.Underline, line.Kind); }
                        x = hit.xMax + 14;
                    }
                    Assert.LessOrEqual(r.Box(tabs[0]).xMax, r.Box(tabs[1]).xMin, at); Assert.Less(r.Box(tabs[1]).xMax, r.Box(Get<Button>(r, "close")).xMin, at);
                    Assert.AreEqual(second, page.gameObject.activeSelf, at); foreach (var first in Pool<TMP_Text>(r, "lines").Cast<Component>().Concat(Pool<Image>(r, "icons")).Append(Get<RectTransform>(r, "legend")).Append(Get<SteelPartGraphic>(r, "divider"))) if (second) Assert.IsFalse(first.gameObject.activeSelf, at + " " + first.name);
                }
                foreach (var tab in tabs) Assert.AreEqual((Selectable.Transition.None, Navigation.Mode.None, true), (tab.transition, tab.navigation.mode, tab.targetGraphic.raycastTarget));
                r.Panels.Bind(r.Pressed); tabs[1].onClick.Invoke(); tabs[0].onClick.Invoke(); CollectionAssert.AreEqual(new[] { true, false }, r.Pressed.Pages); Assert.AreEqual(0, r.Pressed.Rules); r.Panels.Unbind(); tabs[1].onClick.Invoke(); Assert.AreEqual(2, r.Pressed.Pages.Count, "bağ çözülür");

                Assert.IsTrue(RaidHudView.TurnsRules(Vm("rules"))); foreach (var vm in new[] { null, Vm(), Vm("log"), Vm("rules", paused: true), Vm("rules", over: true) }) Assert.IsFalse(RaidHudView.TurnsRules(vm), "ok tuşları yalnız kart açıkken");
            });
        }

        /// <summary>
        /// BU ODADA'nın bütün hâlleri: iki dil, üç görev, on iki bölge ve Mars, dört kademe, rehberli ve rehbersiz; tahtada bir odada birlikte durabilecek üç tür (dron, bakım
        /// robotu, imza makinesi), imzanın en uzun cümlelisi. Kartın altı 960'ı geçmez, hiçbir söz kesilmez, yazı en az 14 px, tabanlar tam pikselde, satırlar üst üste gelmez.
        /// </summary>
        [Test]
        public void RoomPage_EveryState_EndsAboveTheOrderButton_AndCutsNothing()
        {
            With(r =>
            {
                var page = Get<RaidRoomRulesView>(r, "room"); T[] Of<T>(string field) where T : Object { var a = new SerializedObject(page).FindProperty(field); return Enumerable.Range(0, a.arraySize).Select(i => (T)a.GetArrayElementAtIndex(i).objectReferenceValue).ToArray(); }
                var heads = Of<TMP_Text>("heads"); var lines = Of<TMP_Text>("lines"); var icons = Of<Image>("icons"); var marks = Of<Sprite>("marks"); CollectionAssert.AreEqual(new[] { "ic_flag_s", "ic_target_s", "ic_robot_s", "ic_eye_s" }, marks.Select(m => m.name)); Assert.AreEqual(2 + 7 + 8, lines.Length, "bölge, tahtanın en çok makinesi, dersler");
                int states = 0; float worst = 0; string worstAt = null; var longest = new Dictionary<string, float>();
                foreach (var duty in Duties) foreach (var place in RaidRoomRulesTextTests.Places) for (int tier = 1; tier <= 4; tier++)
                {
                    var B = RaidRoomRulesTextTests.Board(place, duty, tier); if (B == null) continue;
                    foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                    {
                        DeskLoc.Instance.SetLanguage(lang); var signature = Baskin.UnitTypes.Values.Where(t => t.Side == 'e' && t.Id != "dron" && t.Id != "bakim").OrderByDescending(t => (t.Name + t.Desc).Length).First().Id;
                        B.Units.RemoveAll(u => u.Side == 'e'); foreach (var type in new[] { "dron", "bakim", signature }) B.Units.Add(new Baskin.Unit { Id = 900 + B.Units.Count, Type = type, Side = 'e', Hp = 2, Max = 2 });
                        foreach (bool guide in new[] { false, true })
                        {
                            string at = lang + " " + duty + " " + place + " " + tier + (guide ? " rehber" : ""); var vm = Room(B, guide); r.Panels.Render(vm); states++;
                            var box = r.Box(r.Panels.Rules); Assert.AreEqual((1284f, 132f, 620f), (box.x, box.y, box.width), at); Assert.LessOrEqual(box.yMax, 960.01f, at); if (box.yMax > worst) { worst = box.yMax; worstAt = at; }
                            string kind = lang + " " + duty + (guide ? " rehber" : ""); longest[kind] = Mathf.Max(box.yMax, longest.TryGetValue(kind, out var l) ? l : 0);
                            float last = 132; int n = 0; Assert.AreEqual(vm.RoomRules.Length, heads.Count(h => h.gameObject.activeSelf), at); Assert.AreEqual(vm.RoomRules.Sum(g => g.Rows.Length), lines.Count(t => t.gameObject.activeSelf), at);
                            for (int g = 0; g < vm.RoomRules.Length; g++)
                            {
                                last += g == 0 ? 66 : 38; r.Text(heads[g], vm.RoomRules[g].Head, 1302, last, DeskFont.PlexMonoSemiBold, 14, 2, Mute);
                                for (int i = 0; i < vm.RoomRules[g].Rows.Length; i++, n++)
                                {
                                    var row = vm.RoomRules[g].Rows[i]; last += i == 0 ? 28 : 32; var t = lines[n]; string what = at + ": " + t.text; r.Text(t, row.Text, 1328, last, DeskFont.LfRegular, 16, 0, Ink2); r.At(icons[n], 1302, last - 14, 16, 16);
                                    Assert.AreSame(marks[(int)row.Icon], icons[n].sprite, what); Assert.AreEqual(Ink2, Hex(icons[n].color)); t.ForceMeshUpdate(true, true); var info = t.textInfo; Assert.AreEqual(TextOverflowModes.Overflow, t.overflowMode, what);
                                    Assert.IsTrue(info.characterInfo.Take(info.characterCount).All(c => c.isVisible || char.IsWhiteSpace(c.character)), what + " kesilmez"); Assert.LessOrEqual(r.Point(t.transform.TransformPoint(t.textBounds.max)).x, 1904 - 18 + .5f, what + " sağ pay");
                                    last += (info.lineCount - 1) * 22; Assert.AreEqual(Mathf.Round(last), last, .001f);
                                }
                            }
                            Assert.AreEqual(last + 20, box.yMax, .01f, at + ": alt pay");
                        }
                    }
                }
                TestContext.WriteLine(states + " hâl · en uzun alt kenar " + worst + " (" + worstAt + ")"); foreach (var kv in longest) TestContext.WriteLine(kv.Key + " " + kv.Value);
                Assert.Greater(states, 500);
            });
        }

        /// <summary>Satırlar görevin: ikmalde kasa, savunmada savunmanın bölümü ve yalnız oradaki doğrular, kadroda Madenci ve Sis uzmanının yeteneği.</summary>
        [Test]
        public void Lines_FollowTheMission_AndSayOnlyWhatIsTrue()
        {
            With(r =>
            {
                string[] Say(string duty, string team = "TEA") => RaidRulesText.Lines(State(duty, team, null));
                var server = Say("sunucu"); Assert.AreEqual(6, server.Length); StringAssert.Contains("SIRA düğmesi ya da Alt", server[0]); StringAssert.Contains("EMP ve dinamit işlemez", server[2]); StringAssert.Contains("+1 GÜVEN", server[4]); StringAssert.StartsWith("Kazan:", server[5]); StringAssert.Contains("giriş kapısından çıkarmazsa ölür", server[5]);
                foreach (var duty in Duties) foreach (var line in Say(duty, "TMS").Where(l => l != null)) StringAssert.DoesNotContain("bayra", line, "sıra bayrakta değil, kutuda");

                var loot = Say("ikmal"); StringAssert.StartsWith("Her uzman bitişik kasayı açar", loot[2]); StringAssert.StartsWith("İkmal görevi:", loot[5]); Assert.AreEqual(server[4], loot[4]);
                var defense = Say("savunma"); Assert.IsNull(defense[2], "savunmada hedef dolap yok"); StringAssert.DoesNotContain("+1", defense[4], "savunma güven kazandırmaz"); Assert.AreEqual(FacilityDefenseRaidText.Rules(10), defense[5]);

                // Süre dolunca tahtada kalan yalnız kaçışta düşer (Baskin.EndTurn); kaçıştan önce dolan süre baskını kaybettirir, kimseyi öldürmez
                foreach (var (lang, escape, left) in new[] { (DeskLang.Tr, "Kaçışta", "tahtada kalan"), (DeskLang.En, "During the escape", "left on the board") })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    foreach (var duty in new[] { "sunucu", "ikmal" }) { var said = Say(duty)[5].Split('\n')[0].Split(new[] { ". " }, System.StringSplitOptions.None).Where(c => c.Contains(left)).ToArray(); Assert.AreEqual(1, said.Length, duty); StringAssert.StartsWith(escape, said[0], lang + " " + duty); }
                }
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);

                StringAssert.DoesNotContain("Madenci:", server[1]); var team = Say("sunucu", "TMS")[1]; StringAssert.Contains("\nMadenci:", team); StringAssert.Contains("\nSis:", team); StringAssert.Contains("\nTesis hamleleri (E):", team);
                var sample = Vm("rules"); sample.BlueprintWing = 0; StringAssert.DoesNotContain("Tesis", RaidRulesText.Lines(sample)[1], "örnek tahta"); StringAssert.DoesNotContain("Düşen", RaidRulesText.Lines(sample)[5]);

                // Boş satırın yeri kalmaz, yazılanlar ekrandakiler
                r.Panels.Render(State("savunma", "TEA", null)); var shown = Pool<TMP_Text>(r, "lines"); var icons = Pool<Image>(r, "icons"); CollectionAssert.AreEqual(defense.Select(l => l != null), shown.Select(t => t.gameObject.activeSelf)); CollectionAssert.AreEqual(defense.Select(l => l != null), icons.Select(i => i.gameObject.activeSelf));
                CollectionAssert.AreEqual(defense.Where(l => l != null), shown.Where(t => t.gameObject.activeSelf).Select(Plain));
                for (int i = 0; i < 6; i++) if (shown[i].gameObject.activeSelf) { r.Text(shown[i], defense[i], 1328, r.Point(shown[i].transform.position).y, DeskFont.LfRegular, 16, 0, Ink2); r.At(icons[i], 1302, r.Point(shown[i].transform.position).y - 14, 16, 16); Assert.AreEqual(Ink2, Hex(icons[i].color)); Assert.IsNotNull(icons[i].sprite); }
            });
        }

        /// <summary>Lejant bugünkü işaretleri adlandırır; kanalın binadaki adı küçük harfle, bölünmeden (BASKIN-MEKANLARI Katman 6).</summary>
        [Test]
        public void Legend_NamesTodaysMarks_InBothLanguages()
        {
            With(r =>
            {
                var names = Pool<TMP_Text>(r, "names"); string[] Shown(RaidViewModel vm) { r.Panels.Render(vm); return names.Select(n => { n.ForceMeshUpdate(true, true); return n.GetParsedText(); }).ToArray(); }
                CollectionAssert.AreEqual(new[] { "Hareket", "Yetenek hedefi", "Robot bu kareyi vuracak", "Robot uyanacak", "Sıra: SIRA ya da Alt", "Zırh: ilk hasarı karşılar", "Elektrikli kanal", "Saldırı", "Onarım", "Kalkan", "Çoğaltma" }, Shown(State("sunucu", "TEA", null)));
                var wake = Get<Image>(r, "wake"); Assert.AreSame(Get<Sprite>(r, "wakeMark"), wake.sprite); Assert.AreEqual("Robot gelecek", Shown(State("savunma", "TEA", null))[3]); Assert.AreSame(Get<Sprite>(r, "arrivalMark"), wake.sprite); Shown(State("sunucu", "TEA", null)); Assert.AreSame(Get<Sprite>(r, "wakeMark"), wake.sprite, "sonraki baskında döner");
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang); var plain = Shown(State("sunucu", "TEA", null)); if (lang == DeskLang.En) CollectionAssert.IsEmpty(plain.Where(n => n.Any("ğüşıöçĞÜŞİÖÇ".Contains)), "çevrilmiş");
                    foreach (var kit in RaidKitText.KitIds) { var n = Shown(State("sunucu", "TEA", kit))[6]; Assert.AreEqual(plain[6] + " · " + DeskText.Lower(RaidKitText.Cable(kit), DeskFormat.Lang), n, lang + " " + kit); Assert.AreEqual(1, names[6].textInfo.lineCount, n); }
                }
            });
        }

        /// <summary>Lejantın işaretleri jetonun dokuları; renkleri tahtanın kendi işaretlerinin ve oklarının renkleri.</summary>
        [Test]
        public void LegendMarks_AreTheTokens_InTheBoardsColours()
        {
            With(r =>
            {
                var t = RaidTheme.Active; const string M = "hud.ek5.rules.legend.marks."; r.Panels.Render(State("sunucu", "TEA", null));
                var legend = Get<RectTransform>(r, "legend"); string Art(string node) => AssetDatabase.GetAssetPath(legend.Find(node).GetComponent<Image>().sprite);
                foreach (var (node, key) in new[] { ("Move", "move"), ("Target", "target"), ("Hit", "hit"), ("Wake", "wake"), ("Order", "order"), ("Channel", "channel"), ("Attack", "attack"), ("Repair", "repair"), ("Shield", "shield"), ("Copy", "copy") })
                { Assert.AreEqual(t.Text(M + "unity." + key), Art(node), node); Assert.AreEqual(Color.white, legend.Find(node).GetComponent<Image>().color, node + ": renkli doku"); }
                Assert.AreEqual(t.Text(M + "unity.arrival"), AssetDatabase.GetAssetPath(Get<Sprite>(r, "arrivalMark")));

                void Has(string path, string hex, string what) => Assert.IsTrue(Opaque(path).Any(p => Hex(p) == hex.TrimStart('#')), what + " " + hex);
                string Token(string key) => "#" + Hex(t.Get(key));
                // Oklar ve sıra kutusu: RaidIntentLayer'ın ve RaidScreenLabel'ın jetonları
                Has(Art("Attack"), Token("intents.ek5.attack.line"), "saldırı"); Has(Art("Shield"), Token("intents.ek5.shield.line"), "kalkan"); Has(Art("Copy"), Token("intents.ek5.copy.color"), "çoğaltma"); Has(Art("Order"), Token("labels.ek5.order.frame"), "sıra"); Has(Art("Order"), Token("labels.ek5.tag.fill"), "sıra kutusu");
                // Kareler: tahtanın dokusundaki renk, zeminin üstünde aynı saydamlıkla
                foreach (var (node, key, board) in new[] { ("Move", "move", "walk"), ("Hit", "hit", "target"), ("Target", "target", "brackets") })
                {
                    var edge = t.Get(M + key + ".edge"); Assert.IsTrue(Pixels(board).Any(p => Hex(p) == Hex(edge)), "tahtanın " + board + " dokusunda " + Hex(edge));
                    var want = Color.Lerp(t.Get(M + "tile.floor"), edge, edge.a); Assert.IsTrue(Opaque(Art(node)).Any(p => Mathf.Abs(p.r / 255f - want.r) < .01f && Mathf.Abs(p.g / 255f - want.g) < .01f && Mathf.Abs(p.b / 255f - want.b) < .01f), node + " kenarı " + want);
                }
                Assert.IsTrue(Pixels("incoming").Any(p => Hex(p) == Hex(t.Get(M + "arrival.edge"))), "gelecek makine");

                r.Text(Get<TMP_Text>(r, "orderDigit"), "1", 1322, r.Box(legend.Find("Order")).yMax - 6, DeskFont.PlexMonoSemiBold, 14, 0, "EF4B3C"); Assert.AreEqual(Hex(t.Get("labels.ek5.tag.ink2")), Hex(legend.Find("Armour").GetComponent<Image>().color)); Assert.AreEqual("ek5_simge_kalkan", legend.Find("Armour").GetComponent<Image>().sprite.name, "etiketin kalkanı");
            });
        }

        static Color32[] Pixels(string board)
        {
            var t = new Texture2D(2, 2);
            try { t.LoadImage(System.IO.File.ReadAllBytes("Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/Textures/isaret_" + board + ".png")); return t.GetPixels32(); }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>Kart açıkken sağ alttaki inceleme kartı ve rehber notu bütünüyle gizli, kapanınca yerindedir; sol alttaki not kalır.</summary>
        [Test]
        public void WhileOpen_TheInspectCardAndTheRightNoteAreHidden()
        {
            With(r =>
            {
                var inspect = PersonCardProbe.Get<RaidInspectCardView>(r.Hud, "inspectCard"); var vm = Vm(); vm.HoverCard = new RaidInspectorModel { Title = "x", Rows = new RaidCardRow[0] };
                r.Hud.Render(vm); Assert.IsTrue(inspect.gameObject.activeSelf, "kart kapalı"); vm.OpenPanel = "rules"; r.Hud.Render(vm); Assert.IsFalse(inspect.gameObject.activeSelf, "kart açık"); vm.OpenPanel = "log"; r.Hud.Render(vm); Assert.IsTrue(inspect.gameObject.activeSelf, "telsiz kaydı onu etkilemez");
                Assert.IsTrue(SiginakTutorial.NoteHidden(Vm("rules"), true), "sağdaki not"); Assert.IsFalse(SiginakTutorial.NoteHidden(Vm("rules"), false), "sol alttaki not kalır"); Assert.IsFalse(SiginakTutorial.NoteHidden(Vm("log"), true)); Assert.IsFalse(SiginakTutorial.NoteHidden(Vm("rules", over: true), true), "baskın bitti");
                r.Hud.Render(Vm("rules", over: true)); Assert.IsFalse(r.Panels.Rules.gameObject.activeSelf, "sonuçta açılmaz");
            });
        }

        /// <summary>Prefab'da kâğıttan bir şey kalmadı: yalnız çelik panel ve parçaları, Plex ile Libre Franklin, 14 px'ten büyük yazı; her çocuk bilinen bir parça.</summary>
        [Test]
        public void Prefab_HasNoPaperLeft()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab); var all = root.GetComponentsInChildren<Component>(true); CollectionAssert.AllItemsAreNotNull(all, "eksik betik");
            CollectionAssert.AreEqual(new[] { "PauseCurtain", "Rules", "Result card", "Pause" }, root.transform.Cast<Transform>().Select(c => c.name)); Assert.IsEmpty(all.OfType<Shadow>(), "kâğıdın gölgesi");
            foreach (var t in all.OfType<TMP_Text>()) { Assert.IsTrue(new[] { DeskFont.PlexMonoSemiBold, DeskFont.LfRegular, DeskFont.LfSemiBold, DeskFont.LfBold }.Any(f => DeskTheme.Active.Font(f) == t.font), t.name + " " + t.font.name); Assert.GreaterOrEqual(t.fontSize, 14, t.name); }
            foreach (var i in all.OfType<Image>().Where(i => i.sprite != null)) StringAssert.IsMatch("^(ek5_|ic_)", i.sprite.name, i.name);
            foreach (var view in new Component[] { root.GetComponent<RaidPanelsView>().Rules, root.GetComponent<RaidPanelsView>().Pause }) foreach (var g in view.GetComponentsInChildren<Graphic>(true))
                Assert.IsTrue(g is SteelPanelGraphic || g is SteelPartGraphic || g is TMP_Text || g is Image i && (i.sprite != null || i.color.a == 0), g.name);
        }
    }
}
