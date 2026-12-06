using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using K = Corrigible.Desk.Tests.KosDeskKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// KOS aşama 6 (sunum · ifşa): İFŞA şeridi (<see cref="ExposurePanel"/>), üzerine gelme satırı, teleksin ifşa satırları (günlük
    /// toplamıyla), CRT ipucunun önceliği, devir fişinin İFŞA ve SIĞINAK EKSİK kutuları ve kâğıttaki EŞİK etiketi. Hepsi Core'un public
    /// durumundan, saf okuma.
    /// </summary>
    public sealed class Rev3ExposurePanelTests
    {
        readonly List<Object> made = new List<Object>();

        [SetUp] public void Turkish() => DeskLoc.Instance.SetLanguage(DeskLang.Tr);

        [TearDown]
        public void Clean()
        {
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
        }

        // ---------------------------------------------------------------- şerit

        [Test]
        public void CellsFor_ClipsAtThreshold_AndScalesWhenThresholdDiffers()
        {
            Assert.AreEqual(0, ExposurePanel.CellsFor(0, 6, 6));
            Assert.AreEqual(3, ExposurePanel.CellsFor(3, 6, 6));
            Assert.AreEqual(6, ExposurePanel.CellsFor(6, 6, 6));
            Assert.AreEqual(6, ExposurePanel.CellsFor(8, 6, 6), "sayaç tavansız; şerit eşikte kırpılır");
            Assert.AreEqual(2, ExposurePanel.CellsFor(1, 4, 6), "eşik 4: orantı yukarı yuvarlanır");
            Assert.AreEqual(6, ExposurePanel.CellsFor(4, 4, 6));
            Assert.AreEqual(1, ExposurePanel.CellsFor(1, 10, 6));
            Assert.AreEqual(6, ExposurePanel.CellsFor(9, 10, 6), "9/10: 5,4 yukarı yuvarlanır");
            Assert.AreEqual(5, ExposurePanel.CellsFor(8, 10, 6));
            Assert.AreEqual(0, ExposurePanel.CellsFor(3, 0, 6), "eşik kapalı");
            Assert.AreEqual(0, ExposurePanel.BeaconFor(5, 6, false));
            Assert.AreEqual(1, ExposurePanel.BeaconFor(6, 6, false));
            Assert.AreEqual(2, ExposurePanel.BeaconFor(6, 6, true));
        }

        ExposurePanel Panel(out Renderer[] cells, out Renderer lamp, out Material[] mats)
        {
            var root = new GameObject("Exposure test");
            made.Add(root);
            cells = new Renderer[6];
            for (int i = 0; i < 6; i++) cells[i] = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<Renderer>();
            lamp = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<Renderer>();
            foreach (var c in cells) { c.transform.SetParent(root.transform); }
            lamp.transform.SetParent(root.transform);
            mats = Enumerable.Range(0, 6).Select(i => new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color")) { name = "m" + i }).ToArray();
            made.AddRange(mats);
            var p = root.AddComponent<ExposurePanel>();
            var so = new SerializedObject(p);
            var arr = so.FindProperty("cells");
            arr.arraySize = 6;
            for (int i = 0; i < 6; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = cells[i];
            so.FindProperty("cellEmpty").objectReferenceValue = mats[0];
            so.FindProperty("cellEmptyHigh").objectReferenceValue = mats[1];
            so.FindProperty("cellLow").objectReferenceValue = mats[2];
            so.FindProperty("cellHigh").objectReferenceValue = mats[3];
            so.FindProperty("lampOn").objectReferenceValue = mats[4];
            so.FindProperty("lampOff").objectReferenceValue = mats[5];
            so.FindProperty("beacon").objectReferenceValue = lamp;
            so.ApplyModifiedPropertiesWithoutUndo();
            return p;
        }

        [Test]
        public void Show_CreamBelowAlarmAt_RedFromIt_AndBeaconLevels()
        {
            var p = Panel(out var cells, out var lamp, out var m);
            p.Show(2, 6, 3, false, true, "x");
            Assert.AreEqual(2, p.LitCount, "Edit modda canlandırma yok: anında");
            Assert.AreSame(m[2], cells[0].sharedMaterial, "1. hücre krem");
            Assert.AreSame(m[2], cells[1].sharedMaterial, "2. hücre krem");
            Assert.AreSame(m[1], cells[2].sharedMaterial, "3. hücre boş ve kırmızı bölgede (kesik kenar)");
            Assert.AreSame(m[1], cells[5].sharedMaterial, "eşik hücresi boş: kesik kırmızı kenar");
            Assert.AreEqual(0, p.BeaconLevel);
            Assert.AreSame(m[5], lamp.sharedMaterial, "KONUM lambası sönük");

            p.Show(4, 6, 3, false, true, "x");
            Assert.AreSame(m[3], cells[2].sharedMaterial, "alarmAt (3) ve üstü kırmızı");
            Assert.AreSame(m[3], cells[3].sharedMaterial);

            p.Show(6, 6, 3, false, false, "x");
            Assert.AreEqual(6, p.LitCount);
            Assert.AreEqual(1, p.BeaconLevel, "eşikte lamba yanık");
            Assert.AreSame(m[4], lamp.sharedMaterial);
            p.Show(8, 6, 3, true, false, "x");
            Assert.AreEqual(6, p.LitCount, "tavansız sayaç kırpılır");
            Assert.AreEqual(2, p.BeaconLevel, "son vardiya: yanıp söner");
        }

        [Test]
        public void Hint_ThreeStates_NumbersFromBalance([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = K.New(tweak: b => { b.exposureThreshold = 7; b.exposureWarnAt1 = 3; b.exposureWarnAt2 = 5; b.exposureAlarmAt = 4; });
            var B = sim.B;
            Assert.IsTrue(ShelterEventSnapshotBuilder.ExposureVisible(sim));
            string low = ShelterEventSnapshotBuilder.ExposureHint(sim);
            Assert.AreEqual(Loc.F("İfşa {0}. Görmezden gelinen iz {1}, sabotaj {2}, sorgu {3}. Teleks uyarısı: {4} ve {5}. Eşik {6}: konum çözülür; izle varılırsa {9} vardiyan, sabotajla bir vardiyan kalır. {7} ve üstünde alarm her vardiya {8} fazla artar.",
                Loc.F("{0}/{1}", 0, 7), DeskFormat.Signed(B.exposureIgnoredTrace, 0), DeskFormat.Signed(B.exposureSabotage, 0), DeskFormat.Signed(B.exposureInterrogation, 0),
                3, 5, 7, 4, DeskFormat.Signed(B.exposureAlarmBonus, 1), B.exposureDecisionWarnShifts), low);
            StringAssert.Contains("7", low, "eşik Balance'tan");
            sim.Shelter.Exposure = 7;
            Assert.AreEqual(Loc.F("İfşa {0}: eşikte. Bu kapanışta konum çözülür; sonraki kapanışa kadar ifşa düşmezse sığınak düşer.", Loc.F("{0}/{1}", 7, 7)),
                ShelterEventSnapshotBuilder.ExposureHint(sim));
            Assert.AreEqual(1, ShelterEventSnapshotBuilder.ExposureLevel(sim));
            sim.Shelter.Exposure = 9;
            StringAssert.Contains(Loc.F("{0} (eşik {1})", 9, 7), ShelterEventSnapshotBuilder.ExposureHint(sim), "eşiği aşınca gerçek değer");
            sim.Shelter.FallPending = true;
            // Mars finali: son şalter tahliye değil; KONUM ÇÖZÜLDÜ metni onu seçenek olarak hiç önermez
            Assert.AreEqual(Loc.T("KONUM ÇÖZÜLDÜ · bu vardiya son vardiya: son baskın ya da sorgu."), ShelterEventSnapshotBuilder.ExposureHint(sim));
            sim.S.Day = 4;
            Assert.AreEqual(Loc.T("KONUM ÇÖZÜLDÜ · bu vardiya son vardiya: son baskın ya da sorgu."), ShelterEventSnapshotBuilder.ExposureHint(sim),
                "sonraki vardiyalarda da son şalter önerilmez");
            Assert.AreEqual(2, ShelterEventSnapshotBuilder.ExposureLevel(sim));
            if (lang == DeskLang.En) Assert.IsFalse(ShelterEventSnapshotBuilder.ExposureHint(sim).Any(c => "çğışÇĞİŞ".IndexOf(c) >= 0), "İngilizcede Türkçe harf yok");

            // İkinci tur kararı: kararla varılan eşikte uyarı iki vardiya (FallGrace); metinler kalan vardiyayı söyler
            sim.Shelter.FallGrace = 1;
            Assert.AreEqual(2, sim.FallShiftsLeft);
            Assert.AreEqual(Loc.F("KONUM ÇÖZÜLDÜ · bu vardiya dahil {0} vardiya: son baskın ya da sorgu.", 2), ShelterEventSnapshotBuilder.ExposureHint(sim));
            Assert.AreEqual(Loc.F("KONUM ÇÖZÜLDÜ · {0} VARDİYA KALDI", 2), ShelterEventSnapshotBuilder.CrtHint(sim));
            sim.Shelter.FallPending = false;
            Assert.AreEqual(Loc.F("İfşa {0}: eşikte. Bu kapanışta konum çözülür; ifşa düşmezse sığınak ondan {1} kapanış sonra düşer.", Loc.F("{0} (eşik {1})", 9, 7), 2),
                ShelterEventSnapshotBuilder.ExposureHint(sim));
            if (lang == DeskLang.En) Assert.IsFalse(ShelterEventSnapshotBuilder.ExposureHint(sim).Any(c => "çğışÇĞİŞ".IndexOf(c) >= 0), "İngilizcede Türkçe harf yok");
        }

        /// <summary>
        /// A4 kabul ölçütü: kâğıttaki "İfşa +n" bedeli şeridin değeriyle satırda okunur (kâğıt elde şeridi örttüğü için): "İfşa 2/6 → 3/6.",
        /// alarm ara bedelinin sınırı geçilirse alarm satırı, sorguda iniş ve bedelin kalkması; ifşayı değiştirmeyen seçenekte yok.
        /// </summary>
        [Test]
        public void Preview_OnPaperRow_FromToAndAlarmCrossing([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = K.New();
            var B = sim.B;
            string V(int e) => e <= B.exposureThreshold ? Loc.F("{0}/{1}", e, B.exposureThreshold) : Loc.F("{0} (eşik {1})", e, B.exposureThreshold);
            sim.Shelter.Exposure = B.exposureAlarmAt - B.exposureIgnoredTrace;
            int e0 = sim.Shelter.Exposure, e1 = e0 + B.exposureIgnoredTrace;
            Assert.AreEqual(Loc.F("{0} Alarm her vardiya {1}.", Loc.F("İfşa {0} → {1}.", V(e0), V(e1)), DeskFormat.Signed(B.exposureAlarmBonus, 1)),
                ShelterEventSnapshotBuilder.ExposurePreview(sim, "yoksay"), "alarm sınırını geçen iz");
            sim.Shelter.Exposure = 0;
            Assert.AreEqual(Loc.F("İfşa {0} → {1}.", V(0), V(B.exposureIgnoredTrace)), ShelterEventSnapshotBuilder.ExposurePreview(sim, "yoksay"));
            Assert.AreEqual(Loc.F("İfşa {0} → {1}.", V(0), V(0)), ShelterEventSnapshotBuilder.ExposurePreview(sim, "sorgula"), "sıfırın altına inmez");
            sim.Shelter.Exposure = B.exposureAlarmAt;
            Assert.AreEqual(Loc.F("{0} Alarm ara bedeli kalkar.", Loc.F("İfşa {0} → {1}.", V(B.exposureAlarmAt), V(B.exposureAlarmAt + B.exposureInterrogation))),
                ShelterEventSnapshotBuilder.ExposurePreview(sim, "sorgula"));
            Assert.IsNull(ShelterEventSnapshotBuilder.ExposurePreview(sim, "tecrit"), "ifşayı değiştirmeyen seçenek");
            Assert.IsNull(ShelterEventSnapshotBuilder.ExposurePreview(K.New(tweak: b => b.exposureThreshold = 0), "yoksay"), "şerit yokken önizleme yok");
            if (lang == DeskLang.En)
                Assert.IsFalse(ShelterEventSnapshotBuilder.ExposurePreview(sim, "sorgula").Any(c => "çğışÇĞİŞ".IndexOf(c) >= 0));
        }

        /// <summary>"Konum çözüldü" teleksi son şalteri hiç önermez (Mars finali: şalter tahliye değil, son hattı açar); süre günlüğün miktarından.</summary>
        [Test]
        public void LocationTelex_NeverOffersLastSwitch([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = K.New();
            var g = new ShelterEventLogEntry { Shift = sim.S.Day, Kind = "konum" };
            Assert.AreEqual(Loc.T("YZ sığınağın yerini buldu. Bu vardiya son: son baskın ya da sorgu."), ShelterEventSnapshotBuilder.TelexLine(sim, g).Value.Message);
            sim.S.Day = 4;
            Assert.AreEqual(Loc.T("YZ sığınağın yerini buldu. Bu vardiya son: son baskın ya da sorgu."), ShelterEventSnapshotBuilder.TelexLine(sim, g).Value.Message,
                "sonraki vardiyalarda da aynı");
            // Kararla varılan eşik: günlüğün miktarı uyarının süresi
            g.Amount = 2;
            Assert.AreEqual(Loc.F("YZ sığınağın yerini buldu. {0} vardiyan var: son baskın ya da sorgu.", 2), ShelterEventSnapshotBuilder.TelexLine(sim, g).Value.Message);
            g.Amount = 1;
            Assert.AreEqual(Loc.T("YZ sığınağın yerini buldu. Bu vardiya son: son baskın ya da sorgu."), ShelterEventSnapshotBuilder.TelexLine(sim, g).Value.Message);
            Assert.AreEqual(Loc.T("KONUM ÇÖZÜLDÜ"), ShelterEventSnapshotBuilder.TelexLine(sim, g).Value.Status);
            foreach (var amount in new[] { 0, 1, 2, 3 })
            {
                g.Amount = amount;
                StringAssert.DoesNotContain(lang == DeskLang.En ? "last switch" : "son şalter", ShelterEventSnapshotBuilder.TelexLine(sim, g).Value.Message.ToLowerInvariant(), "miktar " + amount);
            }
        }

        [Test]
        public void Hidden_WhenEventsOff_OrThresholdOff()
        {
            var off = K.New(tweak: b => b.shelterEventsEnabled = false);
            Assert.IsFalse(ShelterEventSnapshotBuilder.ExposureVisible(off));
            Assert.IsNull(ShelterEventSnapshotBuilder.ExposureHint(off));
            var noThreshold = K.New(tweak: b => b.exposureThreshold = 0);
            Assert.IsFalse(ShelterEventSnapshotBuilder.ExposureVisible(noThreshold));
            Assert.AreEqual(0, ShelterEventSnapshotBuilder.ExposureLevel(noThreshold));
            Assert.AreEqual((string.Empty, string.Empty), ShelterEventSnapshotBuilder.ExposureWindow(off), "olaylar kapalı: pencere boş");
            Assert.AreEqual((string.Empty, string.Empty), ShelterEventSnapshotBuilder.ExposureWindow(noThreshold), "eşik kapalı: pencere boş");
        }

        // ---------------------------------------------------------------- pencere (Rev6 Aşama 3 · S72)

        static void NoTurkishLetters((string Top, string Bottom) w, string what)
        {
            foreach (var s in new[] { w.Top, w.Bottom })
                Assert.IsFalse(s.Any(c => "çğışÇĞİŞÖÜöü".IndexOf(c) >= 0), what + ": İngilizcede Türkçe harf yok: " + s);
        }

        /// <summary>
        /// Pencerenin önceliği (S72): harekât boyunca üst boş, alt "İFŞA e/eşik" (tavansız); konum çözülünce "KONUM ÇÖZÜLDÜ" /
        /// "n VARDİYA KALDI", son vardiyada "SON VARDİYA". Sayılar Balance'tan.
        /// </summary>
        [Test]
        public void Window_Priority_LocationThenValue_NumbersFromBalance([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = K.New(tweak: b => b.exposureThreshold = 7);
            Assert.AreEqual((string.Empty, Loc.F("İFŞA {0}/{1}", 0, 7)), ShelterEventSnapshotBuilder.ExposureWindow(sim));
            K.Expose(sim, "iz", 2);
            Assert.AreEqual((string.Empty, Loc.F("İFŞA {0}/{1}", 2, 7)), ShelterEventSnapshotBuilder.ExposureWindow(sim));
            sim.Shelter.Exposure = 7;
            Assert.AreEqual((string.Empty, Loc.F("İFŞA {0}/{1}", 7, 7)), ShelterEventSnapshotBuilder.ExposureWindow(sim), "eşikte uyarı kurulmadan değer");
            sim.Shelter.Exposure = 9;
            Assert.AreEqual((string.Empty, Loc.F("İFŞA {0}/{1}", 9, 7)), ShelterEventSnapshotBuilder.ExposureWindow(sim), "tavansız değer");
            if (lang == DeskLang.En) NoTurkishLetters(ShelterEventSnapshotBuilder.ExposureWindow(sim), "değer");
            sim.Shelter.FallPending = true;
            sim.Shelter.FallGrace = 1;
            Assert.AreEqual((Loc.T("KONUM ÇÖZÜLDÜ"), Loc.F("{0} VARDİYA KALDI", 2)), ShelterEventSnapshotBuilder.ExposureWindow(sim), "kararla varılan eşik: iki vardiya");
            if (lang == DeskLang.En) NoTurkishLetters(ShelterEventSnapshotBuilder.ExposureWindow(sim), "kalan vardiya");
            sim.Shelter.FallGrace = 0;
            Assert.AreEqual((Loc.T("KONUM ÇÖZÜLDÜ"), Loc.T("SON VARDİYA")), ShelterEventSnapshotBuilder.ExposureWindow(sim), "son vardiya");
            if (lang == DeskLang.En) NoTurkishLetters(ShelterEventSnapshotBuilder.ExposureWindow(sim), "son vardiya");
        }

        /// <summary>Mars finali açıkken üst satır "AÇIK HAT · FİNAL", alt değer; konum çözülürse KONUM ÇÖZÜLDÜ yine önce gelir (S-ifsa).</summary>
        [Test]
        public void Window_FinalOpen_OpenLine_LocationStillFirst([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = K.New();
            foreach (var r in sim.S.Liberation.Regions) foreach (var s in r.Sectors) s.Captured = true;
            Assert.IsTrue(sim.AllRegionsFree, "kurulum: on iki bölge özgür");
            K.Expose(sim, "iz", 2);
            Assert.IsTrue(sim.PullLastSwitch().Ok, "son şalter");
            Assert.IsTrue(sim.MarsOpen, "final açık");
            int t = sim.B.exposureThreshold;
            Assert.AreEqual((Loc.T("AÇIK HAT · FİNAL"), Loc.F("İFŞA {0}/{1}", sim.Shelter.Exposure, t)), ShelterEventSnapshotBuilder.ExposureWindow(sim));
            Assert.AreEqual(2, sim.Shelter.Exposure, "son şalter ifşayı kendisi artırmaz (artış vardiya kapanışında)");
            if (lang == DeskLang.En) NoTurkishLetters(ShelterEventSnapshotBuilder.ExposureWindow(sim), "final");
            sim.Shelter.Exposure = t;
            sim.Shelter.FallPending = true;
            sim.Shelter.FallGrace = 1;
            Assert.AreEqual((Loc.T("KONUM ÇÖZÜLDÜ"), Loc.F("{0} VARDİYA KALDI", 2)), ShelterEventSnapshotBuilder.ExposureWindow(sim), "konum finalden önce");
        }

        /// <summary>
        /// Ek 4 · E2 2e (K29): İFŞA kutusunun sayı penceresi "e/eşik" (tavansız; eşik üstünde de aynı biçim); konum çözülünce ve Mars
        /// finalinde de değer; olaylar ya da eşik kapalıyken boş. Alt yuva <see cref="ShelterEventSnapshotBuilder.ExposureWindow"/>'da aynı
        /// kaldı (S-E2-2 varsayılanı). Sayılar Balance'tan, salt okuma.
        /// </summary>
        [Test]
        public void ExposureCount_States_NumbersFromBalance([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = K.New(tweak: b => b.exposureThreshold = 7);
            Assert.AreEqual(Loc.F("{0}/{1}", 0, 7), ShelterEventSnapshotBuilder.ExposureCount(sim), "olağan");
            K.Expose(sim, "iz", 2);
            Assert.AreEqual(Loc.F("{0}/{1}", 2, 7), ShelterEventSnapshotBuilder.ExposureCount(sim));
            Assert.AreEqual((string.Empty, Loc.F("İFŞA {0}/{1}", 2, 7)), ShelterEventSnapshotBuilder.ExposureWindow(sim), "alt yuva aynı (S-E2-2)");
            sim.Shelter.Exposure = 9;
            Assert.AreEqual(Loc.F("{0}/{1}", 9, 7), ShelterEventSnapshotBuilder.ExposureCount(sim), "eşik üstü: tavansız, aynı biçim");
            sim.Shelter.FallPending = true;
            sim.Shelter.FallGrace = 1;
            Assert.AreEqual(Loc.F("{0}/{1}", 9, 7), ShelterEventSnapshotBuilder.ExposureCount(sim), "konum çözüldü: değer (durum alt yuvada)");
            Assert.AreEqual(Loc.T("KONUM ÇÖZÜLDÜ"), ShelterEventSnapshotBuilder.ExposureWindow(sim).Top);
            Assert.IsFalse(ShelterEventSnapshotBuilder.ExposureCount(sim).Any(c => "çğışÇĞİŞÖÜöü".IndexOf(c) >= 0), "rakam ve /");

            var mars = K.New();
            foreach (var r in mars.S.Liberation.Regions) foreach (var sec in r.Sectors) sec.Captured = true;
            K.Expose(mars, "iz", 2);
            Assert.IsTrue(mars.PullLastSwitch().Ok, "son şalter");
            Assert.IsTrue(mars.MarsOpen, "final açık");
            Assert.AreEqual(Loc.F("{0}/{1}", 2, mars.B.exposureThreshold), ShelterEventSnapshotBuilder.ExposureCount(mars), "Mars: değer (AÇIK HAT alt yuvada)");

            Assert.AreEqual(string.Empty, ShelterEventSnapshotBuilder.ExposureCount(K.New(tweak: b => b.shelterEventsEnabled = false)), "olaylar kapalı: boş");
            Assert.AreEqual(string.Empty, ShelterEventSnapshotBuilder.ExposureCount(K.New(tweak: b => b.exposureThreshold = 0)), "eşik kapalı: boş");
        }

        /// <summary>
        /// Ek 4 · E2 2e (K30): hücre başına kare kapak; sönük hücrede kapak görünür, yanınca kalkar (mercek görünür); dikkat flaşının karanlık
        /// yarısında kapaklar geri gelir. Sayı penceresi <see cref="ExposurePanel.ShowCount"/> ile yazılır (null boş).
        /// </summary>
        [Test]
        public void Caps_HideOnLitCells_CountWindowWrites()
        {
            var p = Panel(out var cells, out _, out var m);
            var caps = new Renderer[6];
            for (int i = 0; i < 6; i++) { caps[i] = GameObject.CreatePrimitive(PrimitiveType.Cube).GetComponent<Renderer>(); caps[i].transform.SetParent(p.transform); }
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Corrigible/Desk/Resources/Fonts & Materials/CP-Bold SDF.asset");
            var go = new GameObject("TXT_Count", typeof(RectTransform));
            go.transform.SetParent(p.transform, false);
            var count = go.AddComponent<TextMeshPro>();
            count.font = font;
            count.fontSharedMaterial = font.material;
            var so = new SerializedObject(p);
            var arr = so.FindProperty("caps");
            arr.arraySize = 6;
            for (int i = 0; i < 6; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = caps[i];
            so.FindProperty("count").objectReferenceValue = count;
            so.ApplyModifiedPropertiesWithoutUndo();

            p.Show(2, 6, 3, false, false, "x");
            for (int i = 0; i < 6; i++) Assert.AreEqual(i >= 2, caps[i].enabled, "kapak " + (i + 1) + (i < 2 ? " yanık hücrede kalkar" : " sönük hücrede görünür"));
            Assert.AreSame(p.Cap(0), caps[0]);
            Assert.IsNull(p.Cap(6));
            p.Show(0, 6, 3, false, false, "x");
            Assert.IsTrue(caps.All(c => c.enabled), "0/6: bütün kapaklar");
            p.Show(6, 6, 3, false, false, "x");
            Assert.IsFalse(caps.Any(c => c.enabled), "eşikte kapak yok");

            p.ShowCount("2/6");
            Assert.AreEqual("2/6", count.text);
            Assert.AreSame(count, p.Count);
            p.ShowCount(null);
            Assert.AreEqual(string.Empty, count.text, "null boş");
        }

        /// <summary><see cref="ExposurePanel.ShowWindow"/>: iki satırı yazar, null boş satırdır, renk <c>exposure.window.ink</c>.</summary>
        [Test]
        public void ShowWindow_WritesLines_NullIsEmpty_InkFromToken()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Corrigible/Desk/Resources/Fonts & Materials/CP-Bold SDF.asset");
            Assert.IsNotNull(font, "CP-Bold SDF");
            var root = new GameObject("Exposure window test");
            made.Add(root);
            TextMeshPro Make(string n)
            {
                var go = new GameObject(n, typeof(RectTransform));
                go.transform.SetParent(root.transform, false);
                var t = go.AddComponent<TextMeshPro>();
                t.font = font;                       // önce font: varsayılan fontun yedeği kirlenmesin
                t.fontSharedMaterial = font.material;
                return t;
            }
            var top = Make("TXT_WindowTop");
            var bottom = Make("TXT_WindowBottom");
            var p = root.AddComponent<ExposurePanel>();
            var so = new SerializedObject(p);
            so.FindProperty("windowTop").objectReferenceValue = top;
            so.FindProperty("windowBottom").objectReferenceValue = bottom;
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.AreSame(top, p.WindowTop);
            Assert.AreSame(bottom, p.WindowBottom);

            p.ShowWindow(Loc.T("AÇIK HAT · FİNAL"), "İFŞA 4/6");
            Assert.AreEqual(Loc.T("AÇIK HAT · FİNAL"), top.text);
            Assert.AreEqual("İFŞA 4/6", bottom.text);
            p.ShowWindow(null, "x");
            Assert.AreEqual(string.Empty, top.text, "null boş satır");
            Assert.AreEqual("x", bottom.text);

            var th = SiginakTheme.Active;
            Color ink = th != null && th.TryGet("exposure.window.ink", out Color c) ? c : new Color32(0xFF, 0x3A, 0x22, 0xFF);
            foreach (var t in new[] { top, bottom })
                Assert.Less(Mathf.Abs(t.color.r - ink.r) + Mathf.Abs(t.color.g - ink.g) + Mathf.Abs(t.color.b - ink.b), 0.01f, t.name + ": renk exposure.window.ink");
        }

        // ---------------------------------------------------------------- teleks

        [Test]
        public void Telex_RunningSum_WarnLinesAndLocation([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = K.New();
            var T = sim.B.exposureThreshold;
            K.Expose(sim, "iz", 1);
            K.Expose(sim, "iz", 1);          // 2: warnAt1
            K.Expose(sim, "sabotaj", 2);     // 4: warnAt2
            K.Expose(sim, "sorgula", -1);    // 3
            K.Expose(sim, "iz", 1);          // 4 (yeniden warnAt2)
            K.Expose(sim, "sabotaj", 2);     // 6: eşik
            sim.ShelterEvents.Log.Add(new ShelterEventLogEntry { Shift = sim.S.Day, Kind = "konum" });
            K.Expose(sim, "sorgula", -1);
            sim.ShelterEvents.Log.Add(new ShelterEventLogEntry { Shift = sim.S.Day, Kind = "konum_kalkti" });
            var lines = ShelterEventSnapshotBuilder.TelexLines(sim, 0, out int next);
            Assert.AreEqual(sim.ShelterEvents.Log.Count, next);
            var msgs = lines.Select(l => l.Status + " | " + l.Message).ToList();
            Assert.AreEqual(9, lines.Count, string.Join("\n", msgs));
            Assert.AreEqual(Loc.F("{0} ({1} {2})", Loc.F("{0}/{1}", 1, T), Loc.T("görmezden gelinen iz"), DeskFormat.Signed(1, 0)), lines[0].Message);
            Assert.AreEqual(TelexKind.Info, lines[0].Kind);
            Assert.AreEqual(Loc.F("{0}: YZ dinleme istasyonları sığınağın yayınlarını arıyor.", Loc.F("{0}/{1}", 2, T)), lines[1].Message);
            Assert.AreEqual(TelexKind.Alarm, lines[1].Kind);
            Assert.AreEqual(Loc.F("{0}: arama daralıyor; {1}'da konum çözülür.", Loc.F("{0}/{1}", 4, T), T), lines[2].Message);
            Assert.AreEqual(Loc.F("{0} ({1} {2})", Loc.F("{0}/{1}", 3, T), Loc.T("sorgu"), DeskFormat.Signed(-1, 0)), lines[3].Message);
            Assert.AreEqual(TelexKind.Alarm, lines[4].Kind, "sorgudan sonra 3→4 yeniden çıkış uyarıyı yeniden basar");
            Assert.AreEqual(Loc.F("{0}: eşikte. Bu kapanışta konum çözülür.", Loc.F("{0}/{1}", 6, T)), lines[5].Message);
            Assert.AreEqual(Loc.T("KONUM ÇÖZÜLDÜ"), lines[6].Status);
            Assert.AreEqual(TelexKind.Alarm, lines[6].Kind);
            Assert.AreEqual(Loc.T("Sorgu izi sildi: ifşa eşiğin altında, konum uyarısı kalktı."), lines[8].Message);
            Assert.AreEqual(TelexKind.Done, lines[8].Kind);
            foreach (var l in lines) Assert.IsFalse(l.Message.Contains(sim.Board.People.First(p => p.Alive).Name), "ifşa satırı kişinin adını yazmaz");

            // Kalınan yerden devam da aynı değeri taşır
            var tail = ShelterEventSnapshotBuilder.TelexLines(sim, 5, out _);
            Assert.AreEqual(lines[5].Message, tail[0].Message, "günlük toplamı baştan sayılır");
        }

        // ---------------------------------------------------------------- CRT, fiş, kâğıt

        [Test]
        public void CrtHint_Priority_LocationThresholdShortThenBlackout()
        {
            var sim = K.New();
            Assert.IsNull(ShelterEventSnapshotBuilder.CrtHint(sim));
            K.Understaffed(sim, 2);
            Assert.AreEqual(Loc.F("SIĞINAK EKSİK {0}/{1}", sim.UnderstaffedAtClose, sim.B.abandonUnderstaffedShifts), ShelterEventSnapshotBuilder.CrtHint(sim));
            sim.Shelter.Exposure = sim.B.exposureThreshold;
            Assert.AreEqual(Loc.T("İFŞA EŞİKTE · KAPANIŞTA KONUM ÇÖZÜLÜR"), ShelterEventSnapshotBuilder.CrtHint(sim));
            sim.Shelter.FallPending = true;
            Assert.AreEqual(Loc.T("KONUM ÇÖZÜLDÜ · SON VARDİYA"), ShelterEventSnapshotBuilder.CrtHint(sim));
        }

        [Test]
        public void Slip_ExposureAndShelterShortBoxes_TrEn([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = K.New();
            var clean = HandoverSlipFactsBuilder.Build(sim);
            Assert.IsFalse(clean.warnings.Any(w => w.kind == SlipWarningKind.Exposure || w.kind == SlipWarningKind.ShelterShort));
            Assert.AreEqual(6, (int)SlipWarningKind.Exposure, "yeni tür sona eklendi (yan dosya sayıyla saklar)");
            Assert.AreEqual(7, (int)SlipWarningKind.ShelterShort);

            sim.Shelter.Exposure = sim.B.exposureThreshold;
            var warned = HandoverSlipFactsBuilder.Build(sim);
            Assert.IsTrue(warned.exposureWarned);
            Assert.IsFalse(warned.exposurePending);
            var lines = HandoverSlipFormat.Format(warned);
            var box = lines.Warnings.Single(b => b.Kind == SlipWarningKind.Exposure);
            Assert.AreEqual(Loc.T("İFŞA ·"), box.Prefix);
            Assert.AreEqual(Loc.T("eşikte · kapanışta konum çözülür"), box.Text);

            sim.Shelter.FallPending = true;
            K.Understaffed(sim, 2);
            var both = HandoverSlipFactsBuilder.Build(sim);
            var l2 = HandoverSlipFormat.Format(both);
            Assert.AreEqual(Loc.T("konum çözüldü · bu vardiya son"), l2.Warnings.Single(b => b.Kind == SlipWarningKind.Exposure).Text);
            var shortBox = l2.Warnings.Single(b => b.Kind == SlipWarningKind.ShelterShort);
            Assert.AreEqual(Loc.T("SIĞINAK EKSİK ·"), shortBox.Prefix, "baskın kadrosunun KADRO EKSİK'inden ayrı ad");
            Assert.AreEqual(Loc.F("{0}/{1}", sim.UnderstaffedAtClose, sim.B.abandonUnderstaffedShifts), shortBox.Text);
            int ie = l2.Warnings.FindIndex(b => b.Kind == SlipWarningKind.Exposure), isS = l2.Warnings.FindIndex(b => b.Kind == SlipWarningKind.ShelterShort);
            Assert.Less(ie, isS, "sıra: İFŞA, SIĞINAK EKSİK");
            Assert.IsFalse(string.Join(" ", l2.Warnings.Select(b => b.Prefix + b.Text)).Contains(Loc.T("KADRO EKSİK")), "fişte KADRO EKSİK geçmez");

            both.shelterShort = both.shelterShortMax;
            Assert.AreEqual(Loc.F("{0}/{1} · bu kapanışta boşalır", both.shelterShortMax, both.shelterShortMax), HandoverSlipFormat.ShelterShortText(both));

            // Kararla varılan eşiğin ilk uyarı vardiyası (ikinci tur kararı): kutu kalan vardiyayı yazar
            sim.Shelter.FallGrace = 1;
            var grace = HandoverSlipFactsBuilder.Build(sim);
            Assert.AreEqual(2, grace.exposureShiftsLeft);
            Assert.AreEqual(Loc.F("konum çözüldü · {0} vardiya kaldı", 2), HandoverSlipFormat.ExposureText(grace));
        }

        [Test]
        public void Paper_SafeTagBecomesThreshold_OnlyWhenIgnoringReachesIt()
        {
            var sim = K.New();
            var alive = sim.Board.People.Where(p => p.Alive).ToArray();
            sim.ShelterEvents.Pending = new ShelterEventInstance { Kind = "iz", OpenedShift = sim.S.Day, PersonId = alive[0].Id, Area = "uretim" };
            string Tag() => ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi()).Rows.FirstOrDefault(r => r.Id == "yoksay")?.SafeTag;
            var safe = Tag();
            if (safe == null) Assert.Inconclusive("iz kâğıdında 'yoksay' güvenli değil");
            Assert.AreEqual(Loc.T("GÜVENLİ"), safe);
            sim.Shelter.Exposure = sim.B.exposureThreshold - sim.B.exposureIgnoredTrace;
            Assert.AreEqual(Loc.T("EŞİK"), Tag(), "eşiğe vardıran 'görmezden gel'");
            Assert.IsTrue(ShelterEventSnapshotBuilder.Build(sim, new ShelterEventUi()).Rows.First(r => r.Id == "yoksay").SafeWarn);
            sim.Shelter.Exposure = sim.B.exposureThreshold;
            Assert.AreEqual(Loc.T("GÜVENLİ"), Tag(), "konum zaten çözülmüşse uyarı etiketi yok");
        }
    }
}
