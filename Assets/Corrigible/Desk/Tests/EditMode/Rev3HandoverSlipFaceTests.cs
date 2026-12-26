using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Devir fişinin yüzü (Revizyon 3 · Aşama 4, PLAN W3; Rev6 · S35 dört bölüm ve K6 ekran kâğıdı): biçimleyicinin dört bölümü (GÖREVLER,
    /// ERZAK | İYİLEŞME, UYARILAR) TR ve EN, uyarıların tür başına birleşmesi, KAPI · aday bekliyor satırı, İYİLEŞME gruplaması, GÖZETİM
    /// ayrıntısı ve eski arşiv fişi; dünya ve ekran ölçüleri (token px / 4,8); ekran yüzünün (<c>HeldSlipFace</c>) yerleşimi, en kötü fişin
    /// 1000 px içinde kalması, dünya yüzünün alt bloğu aşan satırları gizlemesi, kıvrım ofseti, dil değişimi, iki prefab'ın kuralları.
    /// Prefab yoksa (tek seferlik kurulumlar yapılmamışsa) prefab testleri atlanır. Testler açık sahneye dokunmaz (yalnız örnek kurup
    /// siler).
    /// </summary>
    public class Rev3HandoverSlipFaceTests
    {
        const string PrefabPath = DeskSpriteManifest.Root + "/Prefabs/Siginak/HandoverSlipView.prefab";
        const string ScreenPrefabPath = DeskSpriteManifest.Root + "/Prefabs/Siginak/HeldSlipFace.prefab";
        const string MaterialPath = Rev3ModelImporter.ArtDir + "/SceneMaterials/Handover slip.mat";
        const string ModelGuid = "a2883c656ae81416a88818a1704ffc12";
        const string TablePath = "Assets/Corrigible/Resources/Localization/strings.txt";
        const float Px = 1f / 4.8f;   // 1080p'de 1 px (tasarım mm'si)
        /// <summary>Dünya yüzü: teleks kâğıdının boyu (260 × 225 mm = 832 × 720 px × 1,5). Ekran yüzü (Ek 4 · E3 7c): 560 × 731 px, en çok 987 px (teleks şeridinin üstü).</summary>
        const float WorldW = 832, WorldH = 720, ScreenW = 560, ScreenH = 731, ScreenMaxH = 987;
        const float Tol = 0.1f;       // mm (E14)
        const string Minus = "−";

        readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in spawned) if (o != null) Object.DestroyImmediate(o);
            spawned.Clear();
            Loc.SetLanguage(Loc.Turkish);
        }

        // ================================================================== biçim · S35 dört bölüm

        [Test]
        public void Format_V001_TrEn_FourSections()
        {
            var tr = HandoverSlipFormat.Format(V001());
            // Ek 4 · E3 7d (cevap Q8: tasarım): künye "KYGA · DEVİR FİŞİ", başlık iki alan ("V.001", " → V.002"), alt başlık yok
            Assert.AreEqual("KYGA · DEVİR FİŞİ", tr.HeaderLeft);
            Assert.AreEqual("No. 001/1", tr.HeaderRight);
            Assert.AreEqual("V.001", tr.Title);
            Assert.AreEqual(" → V.002", tr.TitleNext);
            Assert.AreEqual("", tr.Subtitle, "alt başlık gösterilmez (kişi ve erzak tavanı sayaçlarda)");
            Assert.AreEqual("GÖREVLER", tr.DutiesLabel);
            Duties(tr, "TR",
                (HandoverSlipLines.DutyKind.Field, "SAHA", "Cem, İpek, Zeynep", "Cem: kit · zırh; İpek: kit · zırh; Zeynep: kit"),
                (HandoverSlipLines.DutyKind.Craft, "ÜRETİM", "Suna", "iş emri yok · çıktı yok"),
                (HandoverSlipLines.DutyKind.Cook, "MUTFAK", "Deniz", ""),
                (HandoverSlipLines.DutyKind.Idle, "BOŞTA", "Eren, Nermin, Selin", "Selin gelişimde · HAREKET"));
            Assert.AreEqual("ERZAK", tr.RationsLabel);
            Assert.AreEqual("24,0 → 21,9", tr.RationsValue);
            Assert.AreEqual("beklenen değişim " + Minus + "2,1", tr.RationsDetail);
            Assert.AreEqual("İYİLEŞME", tr.HealingLabel);
            CollectionAssert.AreEqual(new[] { "yaralı yok" }, tr.Healing);
            Assert.AreEqual("UYARILAR", tr.WarningsLabel);
            Assert.IsEmpty(tr.Warnings);
            Assert.AreEqual("EVRAK tepsisine bırak: vardiya kapanır", tr.Footer, "Ek 4 · E3 7d: alt blok tek satır");
            Assert.AreEqual("", tr.Action, "eylem satırı fişte gösterilmez (tasarım)");

            UseEnglish();
            var en = HandoverSlipFormat.Format(V001());
            Assert.AreEqual("KYGA · HANDOVER SLIP", en.HeaderLeft);
            Assert.AreEqual("S.001", en.Title);
            Assert.AreEqual(" → S.002", en.TitleNext);
            Assert.AreEqual("", en.Subtitle);
            Assert.AreEqual("DUTIES", en.DutiesLabel, "GÖREVLER@@slip (düz GÖREVLER MISSIONS kalır; strings.txt birleşmesinden sonra)");
            Duties(en, "EN",
                (HandoverSlipLines.DutyKind.Field, "FIELD", "Cem, İpek, Zeynep", "Cem: kit · armour; İpek: kit · armour; Zeynep: kit"),
                (HandoverSlipLines.DutyKind.Craft, "PRODUCTION", "Suna", "no work order · no output"),
                (HandoverSlipLines.DutyKind.Cook, "KITCHEN", "Deniz", ""),
                (HandoverSlipLines.DutyKind.Idle, "IDLE", "Eren, Nermin, Selin", "Selin developing · MOVE"));
            Assert.AreEqual("RATIONS", en.RationsLabel);
            Assert.AreEqual("24.0 → 21.9", en.RationsValue);
            Assert.AreEqual("expected change " + Minus + "2.1", en.RationsDetail);
            Assert.AreEqual("HEALING", en.HealingLabel);
            CollectionAssert.AreEqual(new[] { "no injured" }, en.Healing);
            Assert.AreEqual("WARNINGS", en.WarningsLabel);
            Assert.AreEqual("Drop it in the PAPERS tray: the shift closes", en.Footer, "EN elle (Q8)");
            Assert.AreEqual("", en.Action);
        }

        [Test]
        public void Format_V031_TrEn_FourSections()
        {
            var tr = HandoverSlipFormat.Format(V031());
            Assert.AreEqual("No. 031/1", tr.HeaderRight);
            Assert.AreEqual("V.031", tr.Title);
            Assert.AreEqual(" → V.032", tr.TitleNext);
            Assert.AreEqual("", tr.Subtitle);
            Duties(tr, "TR",
                (HandoverSlipLines.DutyKind.Field, "SAHA", "Deniz, Cem, Zeynep", "Deniz: kit · zırh; Cem: kit · zırh · Örme seti; Zeynep: kit · Örme seti"),
                (HandoverSlipLines.DutyKind.Craft, "ÜRETİM", "Rauf", "Zırh plakası 0/1 → 1/1"),
                (HandoverSlipLines.DutyKind.Cook, "MUTFAK", "Nermin", ""),
                (HandoverSlipLines.DutyKind.Idle, "BOŞTA", "Selin, İpek, Aylin, Suna", "Selin yaralı · İpek yatıyor 2 · Aylin kısıtlı 2 · Suna gelişimde · CAN"));
            Assert.AreEqual("17,0 → 15,6", tr.RationsValue);
            Assert.AreEqual("beklenen değişim " + Minus + "1,4", tr.RationsDetail);
            CollectionAssert.AreEqual(new[] { "Selin, İpek +<b>1</b> can" }, tr.Healing, "Ek 4 · E3 7d: tutar kalın (argümanda; anahtar aynı)");
            Assert.AreEqual(2, tr.Warnings.Count, "KAPI (son vardiya) ve İFŞA; son vardiyada 'aday bekliyor' satırı eklenmez");
            Box(tr.Warnings[0], SlipWarningKind.DoorLastShift, "KAPI ·", "Son vardiya: karar verilmezse adaylar gider.");
            Box(tr.Warnings[1], SlipWarningKind.Exposure, "İFŞA ·", "eşikte · kapanışta konum çözülür");
            Assert.AreEqual("EVRAK tepsisine bırak: vardiya kapanır", tr.Footer);

            UseEnglish();
            var en = HandoverSlipFormat.Format(V031());
            Assert.AreEqual("S.031", en.Title);
            Assert.AreEqual(" → S.032", en.TitleNext);
            Assert.AreEqual("", en.Subtitle);
            Duties(en, "EN",
                (HandoverSlipLines.DutyKind.Field, "FIELD", "Deniz, Cem, Zeynep", "Deniz: kit · armour; Cem: kit · armour · Wire kit; Zeynep: kit · Wire kit"),
                (HandoverSlipLines.DutyKind.Craft, "PRODUCTION", "Rauf", "Armour plate 0/1 → 1/1"),
                (HandoverSlipLines.DutyKind.Cook, "KITCHEN", "Nermin", ""),
                (HandoverSlipLines.DutyKind.Idle, "IDLE", "Selin, İpek, Aylin, Suna", "Selin injured · İpek laid up 2 · Aylin restricted 2 · Suna developing · HP"));
            Assert.AreEqual("17.0 → 15.6", en.RationsValue);
            Assert.AreEqual("expected change " + Minus + "1.4", en.RationsDetail);
            CollectionAssert.AreEqual(new[] { "Selin, İpek +<b>1</b> HP" }, en.Healing);
            Box(en.Warnings[0], SlipWarningKind.DoorLastShift, "DOOR ·", "Last shift: the candidates leave if no decision is made.");
            Box(en.Warnings[1], SlipWarningKind.Exposure, "EXPOSURE ·", "at threshold · compromised at closing");
            Assert.AreEqual("Drop it in the PAPERS tray: the shift closes", en.Footer);
        }

        [Test]
        public void Format_WarningsOneBoxPerKind_FirstSeenOrder_RetiredKindsSkipped()
        {
            var f = V001();
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.DoorLastShift });
            f.warnings.Add(new SlipWarning { kind = (SlipWarningKind)1, name = "Rauf" });   // aşama 7'de sökülen tür (eski yan dosya)
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.ShelterShort });
            f.warnings.Add(new SlipWarning { kind = (SlipWarningKind)0 });
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.DoorLastShift });
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.Door });   // KAPI · aday bekliyor veriden değil, openApplications'tan
            f.shelterShort = 1; f.shelterShortMax = 3;
            var l = HandoverSlipFormat.Format(f);
            CollectionAssert.AreEqual(new[] { SlipWarningKind.DoorLastShift, SlipWarningKind.ShelterShort }, l.Warnings.Select(b => b.Kind).ToArray(),
                "tür başına bir kutu, verideki ilk görünüş sırası; eski yan dosyanın sökülmüş türleri (0–3) ve verideki Door yazılmaz");
            Box(l.Warnings[0], SlipWarningKind.DoorLastShift, "KAPI ·", "Son vardiya: karar verilmezse adaylar gider.");
            Box(l.Warnings[1], SlipWarningKind.ShelterShort, "SIĞINAK EKSİK ·", "1/3");
            Assert.IsFalse(l.Warnings.Any(b => b.Prefix == "DOSYA ·"), "DOSYA kutusu yok");
            Assert.IsFalse(l.Warnings.Any(b => b.Kind == SlipWarningKind.Door), "openApplications 0: KAPI · aday bekliyor yok");
        }

        [Test]
        public void Format_DoorWaiting_AddsKapiAfterSiege()
        {
            var f = V001();
            f.openApplications = 2;
            f.siegeTrust = 1;
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.Siege });
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.ShelterShort });
            f.shelterShort = 1; f.shelterShortMax = 3;
            var l = HandoverSlipFormat.Format(f);
            CollectionAssert.AreEqual(new[] { SlipWarningKind.Siege, SlipWarningKind.Door, SlipWarningKind.ShelterShort }, l.Warnings.Select(b => b.Kind).ToArray(),
                "KAPI · aday bekliyor KARŞI SALDIRI'dan sonra");
            Box(l.Warnings[1], SlipWarningKind.Door, "KAPI ·", "2 aday bekliyor");
            Assert.IsEmpty(l.Warnings[1].Names, "KAPI satırı ad taşımaz");

            f.warnings.RemoveAt(0);
            l = HandoverSlipFormat.Format(f);
            CollectionAssert.AreEqual(new[] { SlipWarningKind.Door, SlipWarningKind.ShelterShort }, l.Warnings.Select(b => b.Kind).ToArray(), "KARŞI SALDIRI yoksa başta");

            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.DoorLastShift });
            l = HandoverSlipFormat.Format(f);
            CollectionAssert.AreEqual(new[] { SlipWarningKind.ShelterShort, SlipWarningKind.DoorLastShift }, l.Warnings.Select(b => b.Kind).ToArray(),
                "grubun son vardiyasında yalnız KAPI (son vardiya)");

            // Önek rengi: kırmızı yalnız tehdit (S22/S27)
            Assert.IsTrue(HandoverSlipFormat.IsThreat(SlipWarningKind.Exposure));
            Assert.IsTrue(HandoverSlipFormat.IsThreat(SlipWarningKind.Siege));
            foreach (var k in new[] { SlipWarningKind.Door, SlipWarningKind.DoorLastShift, SlipWarningKind.Rations, SlipWarningKind.ShelterShort })
                Assert.IsFalse(HandoverSlipFormat.IsThreat(k), k + " amber");
            Assert.AreEqual("KAPI ·", HandoverSlipFormat.WarningPrefix(SlipWarningKind.Door));
            Assert.AreEqual("X", HandoverSlipFormat.WarningText(SlipWarningKind.Door, new[] { "X" }));

            UseEnglish();
            var en = V001();
            en.openApplications = 1;
            Box(HandoverSlipFormat.Format(en).Warnings.Single(), SlipWarningKind.Door, "DOOR ·", "1 candidates waiting");
        }

        [Test]
        public void Format_Heal_GroupsByAmount_HalfRation()
        {
            var f = V001();
            f.heal.Add(new SlipHeal { name = "A", amount = 2 });
            f.heal.Add(new SlipHeal { name = "B", amount = 1 });
            f.heal.Add(new SlipHeal { name = "C", amount = 1 });
            CollectionAssert.AreEqual(new[] { "A +<b>2</b> can", "B, C +<b>1</b> can" }, HandoverSlipFormat.Format(f).Healing, "tutara göre, büyükten küçüğe; adlar veri sırasıyla; tutar kalın (Ek 4 · E3 7d)");

            f.heal.Clear();
            f.halfRationLeft = 3;
            f.heal.Add(new SlipHeal { name = "A", amount = 0 });
            f.heal.Add(new SlipHeal { name = "D", amount = 1 });
            f.heal.Add(new SlipHeal { name = "B", amount = 0 });
            CollectionAssert.AreEqual(new[] { "D +<b>1</b> can", "A, B +0 · yarım tayın" }, HandoverSlipFormat.Format(f).Healing, "S16: yarım tayında ayaktaki +0");

            f.halfRationLeft = 0;
            CollectionAssert.AreEqual(new[] { "D +<b>1</b> can", "A, B +<b>0</b> can" }, HandoverSlipFormat.Format(f).Healing, "yarım tayın yokken 0 düz yazılır (kalın)");

            f.heal.Clear();
            CollectionAssert.AreEqual(new[] { "yaralı yok" }, HandoverSlipFormat.Format(f).Healing);
            f.healKnown = false;
            CollectionAssert.AreEqual(new[] { "—" }, HandoverSlipFormat.Format(f).Healing, "eski arşiv fişi: veri yok");

            UseEnglish();
            f.healKnown = true;
            f.halfRationLeft = 2;
            f.heal.Add(new SlipHeal { name = "A", amount = 0 });
            f.heal.Add(new SlipHeal { name = "D", amount = 2 });
            CollectionAssert.AreEqual(new[] { "D +<b>2</b> HP", "A +0 · half rations" }, HandoverSlipFormat.Format(f).Healing);
        }

        [Test]
        public void Format_Watch_LineFromData()
        {
            var f = V001();
            Assert.IsFalse(HandoverSlipFormat.Format(f).Duties.Any(d => d.Kind == HandoverSlipLines.DutyKind.Watch), "cep kapalı ve görevli yok: GÖZETİM yok");

            f.watchOpen = true;
            var empty = HandoverSlipFormat.Format(f).Duties.Single(d => d.Kind == HandoverSlipLines.DutyKind.Watch);
            Assert.AreEqual("GÖZETİM", empty.Label);
            Assert.AreEqual("—", empty.Names, "cep açık, görevli yok");
            Assert.AreEqual("", empty.Detail);
            CollectionAssert.AreEqual(new[] { HandoverSlipLines.DutyKind.Field, HandoverSlipLines.DutyKind.Craft, HandoverSlipLines.DutyKind.Cook,
                HandoverSlipLines.DutyKind.Watch, HandoverSlipLines.DutyKind.Idle }, HandoverSlipFormat.Format(f).Duties.Select(d => d.Kind).ToArray(), "sıra");

            f.shelter.Insert(2, new SlipShelterRow { name = "Kerem", job = "watch", state = SlipPersonState.Hurt });
            (int sheet, int sheets, int intel, int cost, int gain, string text)[] cases =
            {
                (2, 2, 0, 1, 2, "kapanışta PAFTA 2–3 çıkar"),
                (2, 1, 0, 1, 1, "kapanışta PAFTA 2 çıkar"),
                (2, 0, 0, 3, 1, "kapanışta dinleme 0/3 → 1/3"),
                (3, 0, 2, 3, 0, "kapanışta dinleme 2/3 → 2/3"),
                (0, 0, 1, 1, 1, "Dinleme · bitti"),
            };
            foreach (var c in cases)
            {
                f.watchSheet = c.sheet; f.watchSheets = c.sheets; f.watchIntel = c.intel; f.watchCost = c.cost; f.watchGain = c.gain;
                Assert.AreEqual(c.text, HandoverSlipFormat.WatchLine(f), c.text);
                var watch = HandoverSlipFormat.Format(f).Duties.Single(d => d.Kind == HandoverSlipLines.DutyKind.Watch);
                Assert.AreEqual("Kerem", watch.Names);
                Assert.AreEqual(c.text + " · Kerem yaralı", watch.Detail, "dinleme, sonra durum eki");
            }
            Assert.IsFalse(HandoverSlipFormat.Format(f).Duties.Single(d => d.Kind == HandoverSlipLines.DutyKind.Idle).Names.Contains("Kerem"));

            f.watchOpen = false;
            Assert.AreEqual("Kerem", HandoverSlipFormat.Format(f).Duties.Single(d => d.Kind == HandoverSlipLines.DutyKind.Watch).Names,
                "görevli varsa cep bayrağı olmasa da GÖZETİM satırı");

            UseEnglish();
            f.watchSheet = 2; f.watchSheets = 1; f.watchIntel = 0; f.watchCost = 1; f.watchGain = 1;
            var en = HandoverSlipFormat.Format(f).Duties.Single(d => d.Kind == HandoverSlipLines.DutyKind.Watch);
            Assert.AreEqual("WATCH", en.Label);
            Assert.AreEqual("SHEET 2 drawn at closing · Kerem injured", en.Detail);
        }

        [Test]
        public void Format_OldArchiveJson_Reads()
        {
            // Rev6'dan önceki EVRAK arşivi: training anahtarı, "train" işi, İYİLEŞME ve GÖZETİM alanları yok, sökülmüş uyarı türü
            const string json = "{\"receiptId\":\"vardiya-4\",\"shift\":5,\"copy\":1,\"alive\":8,\"capacity\":10,\"supplies\":20.0,\"suppliesCapacity\":60.0," +
                "\"suppliesAfter\":18.0,\"field\":[{\"role\":\"tek\",\"name\":\"Cem\",\"items\":[\"kit_tek\",\"armor\"]},{\"role\":\"emp\",\"name\":\"\",\"items\":[]}," +
                "{\"role\":\"ana\",\"name\":\"Zeynep\",\"items\":[\"kit_ana\"]}],\"shelter\":[{\"name\":\"Suna\",\"job\":\"craft\",\"subject\":\"\",\"state\":0,\"stateShifts\":0}," +
                "{\"name\":\"Selin\",\"job\":\"train\",\"subject\":\"tek\",\"state\":0,\"stateShifts\":0},{\"name\":\"Eren\",\"job\":\"rest\",\"subject\":\"\",\"state\":1,\"stateShifts\":0}]," +
                "\"production\":{\"kind\":0,\"itemType\":\"\",\"maker\":\"\",\"done\":0,\"after\":0,\"turns\":0},\"openApplications\":0," +
                "\"training\":{\"active\":true,\"name\":\"Selin\",\"subject\":\"tek\",\"xpBefore\":2,\"xpAfter\":4,\"tierBefore\":1,\"tierAfter\":1}," +
                "\"warnings\":[{\"kind\":1,\"name\":\"Rauf\"}],\"hungryStreak\":0,\"halfRationLeft\":0,\"blackout\":false,\"nextDeserter\":\"\"}";
            var f = JsonUtility.FromJson<HandoverSlipFacts>(json);
            Assert.IsNotNull(f);
            Assert.IsFalse(f.healKnown);
            CollectionAssert.IsEmpty(f.heal);
            Assert.IsFalse(f.watchOpen);
            HandoverSlipLines l = null;
            Assert.DoesNotThrow(() => l = HandoverSlipFormat.Format(f));
            Duties(l, "eski arşiv",
                (HandoverSlipLines.DutyKind.Field, "SAHA", "Cem, Zeynep", "Cem: kit · zırh; Zeynep: kit"),
                (HandoverSlipLines.DutyKind.Craft, "ÜRETİM", "Suna", "iş emri yok · çıktı yok"),
                (HandoverSlipLines.DutyKind.Cook, "MUTFAK", "—", ""),
                (HandoverSlipLines.DutyKind.Idle, "BOŞTA", "Selin, Eren", "Eren yaralı"));
            CollectionAssert.AreEqual(new[] { "—" }, l.Healing, "İYİLEŞME verisi yok");
            Assert.IsEmpty(l.Warnings, "sökülmüş tür yazılmaz");
            Assert.AreEqual("20,0 → 18,0", l.RationsValue);
        }

        [Test]
        public void Format_EdgeCases_EmptyPocketsNoOutputStates()
        {
            var none = HandoverSlipFormat.Format(null);
            Assert.AreEqual("", none.Title, "null veri → boş satırlar");
            Assert.IsEmpty(none.Duties);
            Assert.IsEmpty(none.Healing);
            Assert.IsEmpty(none.Warnings);

            var f = V001();
            f.field[2] = new SlipFieldRow { role = "ana", name = "" };   // JsonUtility null → "" (boş cep)
            f.production = new SlipProduction { kind = SlipProductionKind.NoOutput, itemType = "kit_tek" };
            f.shelter.Add(new SlipShelterRow { name = "Kerem", job = "rest", state = SlipPersonState.RestrictionEnded });
            f.shelter.Add(new SlipShelterRow { name = "Nil", job = "contact" });   // emekli görev BOŞTA'ya düşer
            f.shelter.Add(new SlipShelterRow { name = "Banu", job = "cook", state = SlipPersonState.Hurt });
            f.shelter.Add(new SlipShelterRow { name = "Oya", job = "rest", state = SlipPersonState.Isolated, stateShifts = 1 });
            f.shelter.Add(new SlipShelterRow { name = "Ece", job = "rest", state = SlipPersonState.Idle, stateShifts = 2 });
            var l = HandoverSlipFormat.Format(f);
            var field = l.Duties.Single(d => d.Kind == HandoverSlipLines.DutyKind.Field);
            Assert.AreEqual("Cem, İpek", field.Names, "boş cep adlarda yok");
            Assert.AreEqual("Cem: kit · zırh; İpek: kit · zırh", field.Detail);
            Assert.AreEqual("Levye · çıktı yok", l.Duties.Single(d => d.Kind == HandoverSlipLines.DutyKind.Craft).Detail);   // kayıt 28: kit_tek = Levye
            var cook = l.Duties.Single(d => d.Kind == HandoverSlipLines.DutyKind.Cook);
            Assert.AreEqual("Deniz, Banu", cook.Names);
            Assert.AreEqual("Banu yaralı", cook.Detail);
            var idle = l.Duties.Single(d => d.Kind == HandoverSlipLines.DutyKind.Idle);
            Assert.AreEqual("Eren, Nermin, Kerem, Nil, Oya, Ece, Selin", idle.Names, "Boşta'dakiler veri sırasıyla, sonra gelişimdekiler");
            Assert.AreEqual("Kerem kısıtlı · bitti · Oya tecritte 1 · Ece görev yok 2 · Selin gelişimde · HAREKET", idle.Detail);

            // Bütün saha cepleri boş: "—"
            foreach (var r in f.field) r.name = "";
            Assert.AreEqual("—", HandoverSlipFormat.Format(f).Duties[0].Names);
            Assert.AreEqual("", HandoverSlipFormat.Format(f).Duties[0].Detail);

            // Gelişimdeki kişinin durumu: "X gelişimde · CAN · yatıyor 2"
            f.shelter.Add(new SlipShelterRow { name = "Tan", job = PlanningBoardData.DevelopHp, state = SlipPersonState.Down, stateShifts = 2 });
            StringAssert.EndsWith("Tan gelişimde · CAN · yatıyor 2", HandoverSlipFormat.Format(f).Duties.Last().Detail);

            f.suppliesAfter = 26.35;   // artış: "+" işaretli fark; yuvarlanmış değerlerden
            var up = HandoverSlipFormat.Format(f);
            Assert.AreEqual("24,0 → 26,4", up.RationsValue);
            Assert.AreEqual("beklenen değişim +2,4", up.RationsDetail);

            // Saf: aynı veri iki kez aynı satırlar; satırlarda zengin metin etiketi yalnız iyileşme tutarının kalını (Ek 4 · E3 7d, argümanda)
            var a = HandoverSlipFormat.Format(V031());
            var b = HandoverSlipFormat.Format(V031());
            Assert.AreEqual(Flatten(a), Flatten(b));
            Assert.IsFalse(Flatten(a).Replace("<b>", "").Replace("</b>", "").Contains("<"), "biçimleyici düz metin üretir (tutarın <b> etiketi dışında)");
            Assert.AreEqual("<b>{0}</b>", HandoverSlipFormat.BoldAmount);
            Assert.AreEqual(HandoverSlipFormat.GroupSeparator, "; ");
        }

        // ================================================================== ölçüler (prefab gerekmez)

        [Test]
        public void Metrics_World_And_Screen_FromTokens()
        {
            var theme = SiginakTheme.Active;
            Assert.IsNotNull(theme);
            var w = HandoverSlipMetrics.World(theme);
            Near(new Vector2(WorldW * Px, WorldH * Px), w.sizeMm, 1e-3f, "dünya yüzü 832 × 720 px");
            Near(1.5f, w.worldScale, 1e-6f, "dünya ölçeği");
            Near(new Vector2(260, 225), w.WorldSizeMm, 0.01f, "dünyada 260 × 225 mm");
            Near(new Vector2(theme.NumberOf("shiftClose.slip.sizeMm[0]", 260), theme.NumberOf("shiftClose.slip.sizeMm[1]", 225)), w.WorldSizeMm, 0.01f, "token sizeMm");
            Assert.IsTrue(w.clipOverflow, "dünya yüzü sığmayanı gizler");
            Near(0, w.maxHeightMm, 1e-6f, "dünya yüzü uzamaz");
            Near(4f, w.curlMm, 1e-6f);
            Near(0.4f, w.liftMm, 1e-6f);
            Near(0.0015f, HandoverSlipFace.CanvasScale(w), 1e-7f, "tuval ölçeği 0,001 × 1,5");
            Near(new Vector3(-0.13f, 0.1125f, 0), HandoverSlipFace.CanvasCorner(w), 1e-6f, "tuvalin sol üst köşesi");
            Near(-4.4f, HandoverSlipFace.CurlZ(0, w), 1e-4f, "üst kenar");
            Near(-0.4f, HandoverSlipFace.CurlZ(150, w), 1e-4f, "alt kenar");

            var s = HandoverSlipMetrics.Screen(theme);
            Near(new Vector2(theme.NumberOf("shiftClose.slip.handPx[0]", ScreenW), theme.NumberOf("shiftClose.slip.handPx[1]", ScreenH)) * Px, s.sizeMm, 1e-3f, "handPx / 4,8");
            Near(new Vector2(ScreenW * Px, ScreenH * Px), s.sizeMm, 1e-3f, "560 × 731 px (Ek 4 · E3 7c)");
            Near(theme.NumberOf("shiftClose.slip.handMaxPx", ScreenMaxH) * Px, s.maxHeightMm, 1e-3f, "handMaxPx / 4,8");
            Near(1f, s.worldScale, 1e-6f);
            Near(0f, s.curlMm, 1e-6f, "ekran yüzü kıvrımsız");
            Near(0f, s.liftMm, 1e-6f);
            Assert.IsFalse(s.clipOverflow, "ekran yüzü gizlemez, uzar");
            Near(0f, HandoverSlipFace.CurlZ(0, s), 1e-6f);
            Near(0f, HandoverSlipFace.CurlZ(100, s), 1e-6f);
            Near(s.sizeMm.y - s.borderMm - s.padBottomMm, s.ContentBottomMm, 1e-4f);
            Near(200 - s.borderMm - s.padBottomMm, s.ContentBottomAt(200), 1e-4f, "uzayan kâğıdın içerik altı");

            // Her punto ve boşluk token px'i / 4,8 (yedekler token önerisiyle aynı)
            const string T = "shiftClose.slip.screenMetrics.";
            foreach (var (key, mm, fallback) in new (string, float, float)[]
            {
                ("duty.nameEm", s.nameEmMm, 18), ("duty.detailEm", s.detailEmMm, 18), ("duty.labelEm", s.dutyLabelEmMm, 15),
                ("duty.labelColumn", s.dutyLabelColumnMm, 104), ("duty.nameLine", s.nameLineMm, 22), ("duty.detailLine", s.detailLineMm, 22),
                ("duty.pad", s.dutyPadMm, 4), ("columns.gap", s.columnsGapMm, 12), ("columns.gutter", s.columnsGutterMm, 20),
                ("columns.valueEm", s.columnsValueEmMm, 22), ("columns.valueLine", s.columnsValueLineMm, 26), ("warn.gap", s.warnGapMm, 4),
                ("warn.prefixEm", s.warnPrefixEmMm, 15), ("warn.prefixGap", s.warnPrefixGapMm, 10), ("warn.textEm", s.warnTextEmMm, 18),
                ("warn.line", s.warnLineMm, 22), ("footer.em", s.footerEmMm, 18), ("footer.line", s.footerLineMm, 22), ("title.em", s.titleEmMm, 26),
                ("title.line", s.titleLineMm, 30), ("section.em", s.sectionEmMm, 14), ("section.firstGap", s.sectionFirstGapMm, 12),
                ("section.gap", s.sectionGapMm, 12), ("header.em", s.headerEmMm, 14), ("subtitle.em", s.subtitleEmMm, 16), ("bodyTop", s.bodyTopMm, 24),
                ("action.em", s.actionEmMm, 19),
            })
                Near(theme.NumberOf(T + key, fallback) * Px, mm, 1e-4f, key);
            Near(theme.NumberOf(T + "duty.labelSpacing", 0.04f), s.dutyLabelSpacingEm, 1e-5f, "duty.labelSpacing");
            Near(theme.NumberOf(T + "warn.prefixSpacing", 0.06f), s.warnPrefixSpacingEm, 1e-5f, "warn.prefixSpacing");
            Near(s.nameEmMm, w.nameEmMm, 1e-5f, "dünya yüzü aynı puntoları kullanır");
            Near(s.warnTextEmMm, w.warnTextEmMm, 1e-5f);

            // Rev6 okunurluk: gövde ≥ 18 px, etiketler ≥ 14 px (1080p); Ek 4 · E3 7d: ayrıntı tasarımın 17 px'i (ikincil, ≥ 14)
            foreach (var (what, mm) in new[] { ("ad", s.nameEmMm), ("uyarı metni", s.warnTextEmMm), ("alt satır", s.footerEmMm), ("İYİLEŞME", s.healEmMm) })
                Assert.GreaterOrEqual(mm / Px, 18 - 1e-3f, what + " ≥ 18 px");
            Near(17f, s.detailEmMm / Px, 1e-3f, "ayrıntı 17 px (tasarım K6)");
            Near(17f, s.healSoftEmMm / Px, 1e-3f, "İYİLEŞME'nin sonraki satırları 17 px");

            // Ek 4 · E3 7d: tasarımın tabanları (kâğıdın üstünden px; yazi/hedef_K6_kabul.json) tokendan
            foreach (var (key, mm, px) in new (string, float, float)[]
            {
                ("header.baseline", s.headerBaselineMm, 46), ("title.baseline", s.titleBaselineMm, 112), ("title.nextEm", s.titleNextEmMm, 24), ("title.em", s.titleEmMm, 48),
                ("rule.top", s.ruleTopMm, 59.5f), ("section.first", s.sectionFirstMm, 40), ("section.toRow", s.sectionToRowMm, 28.5f), ("duty.detailGap", s.dutyDetailGapMm, 24.3f),
                ("duty.ruleGap", s.dutyRuleGapMm, 12), ("duty.next", s.dutyNextMm, 21.2f), ("duty.labelColumn", s.dutyLabelColumnMm, 120), ("columns.ruleGap", s.columnsRuleGapMm, 24.5f),
                ("columns.labelGap", s.columnsLabelGapMm, 21.8f), ("columns.valueGap", s.columnsValueGapMm, 25), ("columns.gutter", s.columnsGutterMm, 15),
                ("warn.sectionGap", s.warnSectionGapMm, 30), ("warn.first", s.warnFirstMm, 33.2f), ("warn.gap", s.warnGapMm, 13), ("warn.prefixEm", s.warnPrefixEmMm, 17),
                ("footer.ruleUp", s.footerRuleUpMm, 30), ("pad[2]", s.padBottomMm, 31), ("pad[3]", s.padLeftMm, 31), ("border", s.borderMm, 0),
            })
                Near(px * Px, mm, 1e-4f, "7d " + key);
            Near(theme.NumberOf("report.head.rule.thick", 3) * Px, s.ruleThickMm, 1e-4f, "çift çizgi kalın (report.head.rule)");
            Near(theme.NumberOf("report.head.rule.thin", 1) * Px, s.ruleThinMm, 1e-4f, "çift çizgi ince");
            Near(31 * Px, s.ContentLeftMm, 1e-4f, "içerik solu 31 px");
            Near(529 * Px, s.ContentLeftMm + s.ContentWidthMm, 1e-4f, "içerik sağı 529 px");
            foreach (var (what, mm) in new[] { ("bölüm", s.sectionEmMm), ("görev etiketi", s.dutyLabelEmMm), ("önek", s.warnPrefixEmMm), ("başlık satırı", s.headerEmMm) })
                Assert.GreaterOrEqual(mm / Px, 14 - 1e-3f, what + " ≥ 14 px");

            // Renkler: başlık çizgisi mürekkep, uyarı önekleri tehdit/amber
            var p = HandoverSlipPalette.FromTheme(theme);
            NearColour(theme.TryGet("shiftClose.slip.headRule", out var head) ? head : (Color)new Color32(0x1E, 0x1B, 0x16, 0xFF), p.red, "başlık çizgisi (S22: kırmızı değil)");
            NearColour(theme.TryGet("shiftClose.slip.warnInk.threat", out var threat) ? threat : (Color)new Color32(0x9A, 0x1E, 0x14, 0xFF), p.threat, "tehdit");
            NearColour(theme.TryGet("shiftClose.slip.warnInk.caution", out var caution) ? caution : (Color)new Color32(0x8A, 0x4A, 0x12, 0xFF), p.caution, "amber");
        }

        // ================================================================== ekran yüzü · yerleşim

        [Test]
        public void Layout_Screen_V001_FourSectionsOrder()
        {
            var face = SpawnScreen();
            face.Bind(V001());
            var m = face.Layout;
            Assert.IsFalse(face.Overflowing);
            Near(m.sizeMm.y, face.HeightMm, 1e-3f, "V.001 731 px'te kalır (uzama yok)");
            Near(m.sizeMm.y, face.FaceRect.sizeDelta.y, 1e-3f, "yüzün boyu");
            Assert.AreEqual(4, face.DutyRows.Count, "SAHA, ÜRETİM, MUTFAK, BOŞTA (GÖZETİM yok)");

            // Dikey sıra: başlık < GÖREVLER < görev satırları < sütun çizgisi < ERZAK/İYİLEŞME < alt blok
            Assert.GreaterOrEqual(Top(face.DutiesLabel.rectTransform), Bottom(face.RedRule.rectTransform) - 1e-3f, "GÖREVLER başlık çizgisinin altında");
            // Ek 4 · E3 7d: tabandan tabana (künye 46, başlık 112, GÖREVLER 152, ilk ad 180,5 px)
            Near(m.headerBaselineMm, -face.HeaderLeft.rectTransform.anchoredPosition.y, 1e-3f, "künye tabanı");
            Near(m.titleBaselineMm, -face.Title.rectTransform.anchoredPosition.y, 1e-3f, "başlık tabanı");
            Near(m.titleBaselineMm, -face.TitleNext.rectTransform.anchoredPosition.y, 1e-3f, "küçük alan aynı tabanda");
            Near(face.Title.rectTransform.anchoredPosition.x + face.Title.GetPreferredValues(face.Title.text).x, face.TitleNext.rectTransform.anchoredPosition.x, 0.05f,
                "küçük alan büyük alanın ölçülen genişliğinden sonra");
            Assert.IsFalse(face.Subtitle.gameObject.activeSelf, "alt başlık yok");
            Near(m.titleBaselineMm + m.sectionFirstMm, -face.DutiesLabel.rectTransform.anchoredPosition.y, 1e-3f, "GÖREVLER tabanı");
            Assert.IsFalse(face.DutiesRule.gameObject.activeSelf, "bölüm etiketi çizgisiz");
            Near(m.titleBaselineMm + m.sectionFirstMm + m.sectionToRowMm, Top(face.DutyRows[0].Rect) - face.DutyRows[0].NameText.rectTransform.anchoredPosition.y,
                1e-3f, "ilk adın tabanı");
            Near(m.ruleTopMm + m.ruleThickMm / 2, Top(face.RedRule.rectTransform) + face.RedRule.rectTransform.sizeDelta.y / 2, 1e-3f, "çift çizginin kalını");
            Near(m.ruleTopMm + m.ruleThickMm + m.ruleGapMm + m.ruleThinMm / 2, Top(face.HeadRuleThin.rectTransform) + face.HeadRuleThin.rectTransform.sizeDelta.y / 2, 1e-3f,
                "çift çizginin incesi");
            // Ek 4 · E4 7a (S65): yumuşak kenarlı sprite'ta kutu = mürekkep × oran (kalın papers.op.rule.boxPerInk, ince
            // report.head.rule.boxPerInkThin; yerleşimde temadan); sprite'sız görselde kutu = mürekkep
            bool Soft(Image g) => g.sprite != null && g.sprite.name.EndsWith("_aa", System.StringComparison.Ordinal);
            var th = SiginakTheme.Active;
            Near(m.ruleThickMm * (Soft(face.RedRule) ? th.NumberOf("papers.op.rule.boxPerInk", -1) : 1f), face.RedRule.rectTransform.sizeDelta.y, 1e-3f, "kalının kutusu");
            Near(m.ruleThinMm * (Soft(face.HeadRuleThin) ? th.NumberOf("report.head.rule.boxPerInkThin", -1) : 1f), face.HeadRuleThin.rectTransform.sizeDelta.y, 1e-3f,
                "incenin kutusu");
            for (int i = 1; i < face.DutyRows.Count; i++)
                Near(Bottom(face.DutyRows[i - 1].Rect), Top(face.DutyRows[i].Rect), 1e-3f, "görev satırları bitişik " + i);
            var last = face.DutyRows[face.DutyRows.Count - 1];
            Near(Top(last.Rect) + last.LastBaselineMm + m.columnsRuleGapMm + m.columnsRuleMm / 2, Top(face.ColumnsRule.rectTransform) + face.ColumnsRule.rectTransform.sizeDelta.y / 2,
                1e-3f, "sütun çizgisi (son tabandan columns.ruleGap aşağıda, 2 px)");
            Near(face.RationsLabel.rectTransform.anchoredPosition.y, face.HealingLabel.rectTransform.anchoredPosition.y, 1e-4f, "ERZAK ve İYİLEŞME aynı üstte");
            Assert.GreaterOrEqual(Top(face.RationsLabel.rectTransform), Bottom(face.ColumnsRule.rectTransform) - 1e-3f);
            Assert.GreaterOrEqual(Top(face.RationsValue.rectTransform), Bottom(face.RationsLabel.rectTransform) - Tol, "değer etiketin altında");
            Assert.GreaterOrEqual(Top(face.RationsDetail.rectTransform), Bottom(face.RationsValue.rectTransform) - Tol, "ayrıntı değerin altında");
            Assert.IsFalse(face.WarningsLabel.gameObject.activeSelf, "uyarı yok: UYARILAR gizli");
            Assert.IsFalse(face.WarningsRule.gameObject.activeSelf);
            Assert.LessOrEqual(face.ContentBottomMm, face.FooterTopMm + 1e-3f, "alt blok içeriğin altında");

            // Yatay: ERZAK içerik solunda, İYİLEŞME ikinci sütunda
            float colW = (m.ContentWidthMm - m.columnsGutterMm) / 2;
            Near(m.ContentLeftMm, face.RationsLabel.rectTransform.anchoredPosition.x, 1e-3f, "ERZAK x");
            Near(m.ContentLeftMm + colW + m.columnsGutterMm, face.HealingLabel.rectTransform.anchoredPosition.x, 1e-3f, "İYİLEŞME x");
            Near(m.ContentLeftMm + colW + m.columnsGutterMm, face.HealingText.rectTransform.anchoredPosition.x, 1e-3f, "İYİLEŞME metni x");
            Assert.AreEqual("yaralı yok", face.HealingText.text);
            Assert.AreEqual("24,0 → 21,9", face.RationsValue.text);

            // Görev satırı içi: etiket sütunu 104 px, adlar sütundan sonra, son satırda çizgi yok
            for (int i = 0; i < face.DutyRows.Count; i++)
            {
                var row = face.DutyRows[i];
                Near(m.ContentLeftMm, Left(row.Rect), 1e-3f, "satır x " + i);
                Near(m.ContentWidthMm, row.Rect.sizeDelta.x, 1e-3f, "satır genişliği " + i);
                Near(0, row.LabelText.rectTransform.anchoredPosition.x, 1e-4f, "etiket x " + i);
                Near(m.dutyLabelColumnMm, row.NameText.rectTransform.anchoredPosition.x, 1e-4f, "adlar etiket sütunundan sonra " + i);
                Near(row.LabelText.rectTransform.anchoredPosition.y, row.NameText.rectTransform.anchoredPosition.y, 1e-4f, "ortak taban çizgisi " + i);
                Assert.AreEqual(i < face.DutyRows.Count - 1, row.Rule.gameObject.activeSelf, "satır altı çizgisi " + i);
                Near(m.nameEmMm, row.NameText.fontSize, 1e-4f, "ad puntosu");
                Near(m.dutyLabelEmMm, row.LabelText.fontSize, 1e-4f, "etiket puntosu");
            }
            Assert.IsFalse(face.DutyRows[2].DetailText.gameObject.activeSelf, "MUTFAK'ta ayrıntı yok");
            Assert.IsTrue(face.DutyRows[3].DetailText.gameObject.activeSelf, "BOŞTA'da gelişim eki");
            Near(m.detailEmMm, face.DutyRows[3].DetailText.fontSize, 1e-4f);
            Assert.AreEqual("Selin gelişimde · HAREKET", face.DutyRows[3].DetailText.text);

            foreach (var t in face.Content.GetComponentsInChildren<TMP_Text>(true))
            {
                Assert.IsFalse(t.enableAutoSizing, t.name + ": otomatik punto");
                Assert.IsFalse(t.raycastTarget, t.name + ": raycastTarget");
            }
        }

        [Test]
        public void Layout_Screen_V031_WarningLinesAligned()
        {
            var face = SpawnScreen();
            face.Bind(V031());
            var m = face.Layout;
            var p = face.Palette;
            Assert.IsFalse(face.Overflowing);
            Near(m.sizeMm.y, face.HeightMm, 1e-3f, "V.031 731 px'te kalır");
            Assert.AreEqual(2, face.Warnings.Count);
            Assert.AreEqual(-1, face.CutNames, "kesim yok");
            Assert.IsTrue(face.WarningsLabel.gameObject.activeSelf);
            float columnsBottom = Mathf.Max(Bottom(face.RationsDetail.rectTransform), Bottom(face.HealingText.rectTransform));
            Assert.GreaterOrEqual(Top(face.WarningsLabel.rectTransform), columnsBottom - Tol, "UYARILAR sütunların altında");
            Assert.GreaterOrEqual(Top(face.Warnings[0].Rect), Bottom(face.WarningsLabel.rectTransform) - 1e-3f);
            Near(Bottom(face.Warnings[0].Rect) + m.warnGapMm, Top(face.Warnings[1].Rect), 1e-3f, "satır arası");
            // Ek 4 · E3 7d (tasarım): önek satır içinde; metin önekin genişliği + warnPrefixGap'te başlar (ortak sütun yok)
            Assert.Greater(face.WarningPrefixColumnMm, m.warnPrefixGapMm, "en geniş metin başı");
            foreach (var w in face.Warnings)
            {
                Near(0, w.PrefixText.rectTransform.anchoredPosition.x, 1e-4f, w.name + " önek x 0");
                Near(w.PrefixText.GetPreferredValues(w.PrefixText.text).x + m.warnPrefixGapMm, w.Text.rectTransform.anchoredPosition.x, 0.02f, w.name + ": metin önekten sonra");
                Near(w.PrefixText.rectTransform.anchoredPosition.y, w.Text.rectTransform.anchoredPosition.y, 1e-4f, w.name + ": ortak taban çizgisi");
                Assert.IsEmpty(w.GetComponentsInChildren<Image>(true), w.name + ": çerçeve ve simge yok");
                Near(m.warnTextEmMm, w.Text.fontSize, 1e-4f);
                Near(m.warnPrefixEmMm, w.PrefixText.fontSize, 1e-4f);
            }
            NearColour(p.caution, face.Warnings[0].PrefixText.color, "KAPI öneki amber");
            NearColour(p.threat, face.Warnings[1].PrefixText.color, "İFŞA öneki tehdit");
            NearColour(p.ink, face.Warnings[1].Text.color, "uyarı metni mürekkep");
            Assert.AreEqual("KAPI ·", face.Warnings[0].PrefixText.text);
            Assert.AreEqual("Selin, İpek +<b>1</b> can", face.HealingText.text);
            float spare = face.FooterTopMm - face.ContentBottomMm;
            TestContext.WriteLine("V.031 boş yer: " + (spare / Px).ToString("0.0") + " px");
            Assert.GreaterOrEqual(spare, 0);
        }

        [Test]
        public void Layout_Screen_WorstCase_TrEn_FitsWithinMax()
        {
            var failures = new List<string>();
            foreach (bool english in new[] { false, true })
            {
                if (english) UseEnglish(); else Loc.SetLanguage(Loc.Turkish);
                string lang = english ? "EN" : "TR";
                var face = SpawnScreen();
                face.Bind(HandoverSlipFixtures.Worst());
                var m = face.Layout;
                TestContext.WriteLine(lang + " en kötü fiş: kâğıt " + (face.HeightMm / Px).ToString("0.0") + " px, içerik altı " +
                    (face.ContentBottomMm / Px).ToString("0.0") + " px, alt blok " + (face.FooterTopMm / Px).ToString("0.0") + " px");
                if (face.Overflowing) failures.Add(lang + ": taşma, içerik altı " + face.ContentBottomMm.ToString("0.00") + " > " + face.FooterTopMm.ToString("0.00"));
                if (face.HeightMm / Px > ScreenMaxH + 0.5f) failures.Add(lang + ": kâğıt " + (face.HeightMm / Px).ToString("0") + " px > " + ScreenMaxH);
                if (face.ContentBottomMm > face.FooterTopMm + 0.01f) failures.Add(lang + ": içerik alt bloğa giriyor");
                Assert.AreEqual(5, face.DutyRows.Count, lang + ": SAHA, ÜRETİM, MUTFAK, GÖZETİM, BOŞTA");
                Assert.AreEqual(5, face.Warnings.Count, lang + ": KARŞI SALDIRI, KAPI, İFŞA, SIĞINAK EKSİK, ERZAK");
                Assert.AreEqual(SlipWarningKind.Siege, face.Lines.Warnings[0].Kind);
                StringAssert.Contains("Levent 30", face.Warnings[4].Text.text, lang + ": ERZAK kutusu kesilmez");
                foreach (var t in face.Content.GetComponentsInChildren<TMP_Text>(false))
                {
                    if (t.enableAutoSizing) failures.Add(lang + " " + t.name + ": otomatik punto");
                    if (t.fontSize / Px < 14 - 1e-3f) failures.Add(lang + " " + t.name + ": punto " + (t.fontSize / Px).ToString("0.0") + " px < 14");
                }
                foreach (var t in face.NameTexts)
                    if (t.fontSize / Px < 18 - 1e-3f) failures.Add(lang + " " + t.name + ": ad " + (t.fontSize / Px).ToString("0.0") + " px < 18");
                Object.DestroyImmediate(face.transform.root.gameObject);
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        // ================================================================== dünya yüzü · yerleşim

        [Test]
        public void Layout_World_WorstCase_ClipsBelowFooter()
        {
            var face = Spawn();
            face.Bind(V001());
            Assert.IsFalse(face.Overflowing, "V.001 dünya yüzüne sığar");
            Assert.AreEqual(0, face.ClippedCount, "V.001 kesilmez");
            Near(face.Layout.sizeMm.y, face.HeightMm, 1e-4f, "dünya yüzü uzamaz");

            face.Bind(HandoverSlipFixtures.Worst());
            Near(face.Layout.sizeMm.y, face.HeightMm, 1e-4f, "dünya yüzü uzamaz");
            Near(face.Layout.sizeMm.y, face.FaceRect.sizeDelta.y, 1e-4f);
            Assert.GreaterOrEqual(face.ClippedCount, 0);
            TestContext.WriteLine("dünya yüzü en kötü fiş: gizlenen " + face.ClippedCount + ", içerik altı " + face.ContentBottomMm.ToString("0.0") +
                " mm, alt blok " + face.FooterTopMm.ToString("0.0") + " mm");
            var visible = new List<RectTransform>();
            visible.AddRange(face.DutyRows.Select(r => r.Rect));
            visible.AddRange(face.Warnings.Select(w => w.Rect));
            foreach (var t in new TMP_Text[] { face.RationsLabel, face.RationsValue, face.RationsDetail, face.HealingLabel, face.HealingText, face.WarningsLabel })
                visible.Add(t.rectTransform);
            foreach (var rt in visible)
            {
                if (!rt.gameObject.activeSelf) continue;
                var t = rt.GetComponent<TMP_Text>();
                float bottom = Top(rt) + rt.sizeDelta.y * (t != null ? Mathf.Max(1, t.textInfo.lineCount) : 1);
                Assert.LessOrEqual(bottom, face.FooterTopMm + 0.02f, rt.name + ": görünen öğe alt bloğun üstünde");
            }
        }

        // ================================================================== kıvrım

        [Test]
        public void Face_RowsFollowCurl()
        {
            var face = Spawn();
            face.Bind(V031());
            var m = face.Layout;

            // Tuval modelin düz düzleminde (z 0), model kimlik yerelinde; modelin üst kenarı yüz yönüne 4 mm kıvrık
            Near(0, face.FaceRect.localPosition.z, 1e-6f, "tuval z");
            var model = face.GetComponentInChildren<Rev3Model>();
            Assert.IsNotNull(model);
            Assert.AreEqual(Quaternion.identity, model.transform.localRotation);
            Near(Vector3.zero, model.transform.localPosition, 1e-6f, "model kimlik yerelinde");
            var mesh = model.GetComponentInChildren<MeshFilter>().sharedMesh;
            var top = mesh.vertices.OrderByDescending(v => v.y).First();
            var bottom = mesh.vertices.OrderBy(v => v.y).First();
            Near(-0.006f, top.z, 2e-4f, "modelin üst kenarı (yüz −z; dünyada 6 mm = 4 tasarım mm'si × 1,5)");
            Near(0f, bottom.z, 2e-4f, "modelin alt kenarı");

            int checkedCount = 0;
            foreach (Transform child in face.Content)
            {
                if (!child.gameObject.activeSelf) continue;
                var rt = (RectTransform)child;
                float z = rt.anchoredPosition3D.z;
                var tmp = child.GetComponent<TMP_Text>();
                if (tmp == null)
                    Near(HandoverSlipFace.CurlZ(Top(rt), m), z, 1e-4f, child.name + " z = kıvrım(üst kenar)");
                else
                {
                    float baseline = -rt.anchoredPosition.y;
                    // Ek 4 · E3 7d: yazının kıvrımı satırının üstündeki kâğıttan (taban − em; büyük başlık 48 px = 10 mm)
                    Assert.That(z, Is.InRange(HandoverSlipFace.CurlZ(baseline - Mathf.Max(7f, tmp.fontSize), m) - 1e-4f, HandoverSlipFace.CurlZ(baseline, m) + 1e-4f),
                        child.name + ": z satırının üstündeki kâğıda göre");
                }
                float paperTop = -m.curlMm * Mathf.Pow((m.sizeMm.y - Mathf.Max(0, Top(rt))) / m.sizeMm.y, 2);
                Assert.LessOrEqual(z, paperTop - m.liftMm + 1e-3f, child.name + ": kâğıdın 0,4 mm önünde");
                foreach (Transform grand in child)
                    Near(0, ((RectTransform)grand).anchoredPosition3D.z, 1e-6f, child.name + "/" + grand.name + " satır içinde düz");
                checkedCount++;
            }
            Assert.Greater(checkedCount, 20, "yerleşen öğe sayısı");
            Assert.Less(face.DutyRows[0].Rect.anchoredPosition3D.z, face.Warnings[face.Warnings.Count - 1].Rect.anchoredPosition3D.z,
                "üstteki satır kâğıtla birlikte yüze daha yakın");

            // Ekran yüzü kıvrımsız: bütün öğeler z 0
            var screen = SpawnScreen();
            screen.Bind(V031());
            foreach (var rt in screen.Content.GetComponentsInChildren<RectTransform>(false))
                Near(0, rt.anchoredPosition3D.z, 1e-6f, "ekran yüzü " + rt.name + " z");
        }

        // ================================================================== dil

        [Test]
        public void Face_LanguageChange_WordsOnly()
        {
            var face = SpawnScreen();
            var facts = V001();
            face.Bind(facts);
            var names = face.DutyRows.Select(r => r.NameText.text).ToArray();
            var objects = face.DutyRows.Select(r => r.gameObject).ToArray();
            int before = HandoverSlipFace.LayoutCount;
            face.Bind(facts);
            Assert.AreEqual(before, HandoverSlipFace.LayoutCount, "aynı veri ve dil: yeniden yerleşim yok");
            float rowsTop = Top(face.DutyRows[0].Rect);

            var onEnable = typeof(HandoverSlipFace).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            var onDisable = typeof(HandoverSlipFace).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            onEnable.Invoke(face, null);   // Edit modda OnEnable çağrılmaz: DeskLoc.Changed aboneliği elle
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.En);
                Assert.Greater(HandoverSlipFace.LayoutCount, before, "DeskLoc.Changed yeniden yazdı");
                Assert.AreSame(facts, face.Facts, "veri aynı");
                Assert.AreEqual("S.001", face.Title.text);
                Assert.AreEqual(" → S.002", face.TitleNext.text);
                Assert.AreEqual("DUTIES", face.DutiesLabel.text, "GÖREVLER@@slip (strings.txt birleşmesinden sonra)");
                Assert.AreEqual("FIELD", face.DutyRows[0].LabelText.text);
                Assert.AreEqual("24.0 → 21.9", face.RationsValue.text, "ondalık nokta");
                Assert.AreEqual("RATIONS", face.RationsLabel.text);
                CollectionAssert.AreEqual(names, face.DutyRows.Select(r => r.NameText.text).ToArray(), "adlar çevrilmez");
                CollectionAssert.AreEqual(objects, face.DutyRows.Select(r => r.gameObject).ToArray(), "aynı nesneler");
                Near(rowsTop, Top(face.DutyRows[0].Rect), Tol, "konumlar yalnız sözcükle değişir");
            }
            finally
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                onDisable.Invoke(face, null);
            }
            Assert.AreEqual("V.001", face.Title.text, "TR'ye dönüş");
            Assert.AreEqual("GÖREVLER", face.DutiesLabel.text);
            Assert.AreEqual("24,0 → 21,9", face.RationsValue.text);

            face.Bind(null);
            Assert.IsFalse(face.Content.gameObject.activeSelf, "null → boş yüz");
            Assert.IsNull(face.Facts);
        }

        // ================================================================== prefab ve malzeme

        [Test]
        public void Prefab_HasNoColliderOrRaycaster()
        {
            var prefab = LoadPrefab();
            var face = prefab.GetComponent<HandoverSlipFace>();
            Assert.IsNotNull(face, "kökte HandoverSlipFace");
            Assert.AreEqual("HandoverSlipView", prefab.name);
            Assert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true), "çarpıştırıcı yok (tek fiş çarpıştırıcısı ShiftReceiptPaper'da)");
            Assert.IsEmpty(prefab.GetComponentsInChildren<GraphicRaycaster>(true), "GraphicRaycaster yok");
            Assert.IsEmpty(prefab.GetComponentsInChildren<Mask>(true));
            Assert.IsEmpty(prefab.GetComponentsInChildren<RectMask2D>(true));
            Assert.IsEmpty(prefab.GetComponentsInChildren<CanvasScaler>(true));
            Assert.IsEmpty(prefab.GetComponentsInChildren<DeskLocText>(true), "yüz yazıları dinamik (DeskLocText yok)");
            Assert.IsEmpty(prefab.GetComponentsInChildren<MonoBehaviour>(true).Where(b => b == null), "eksik script yok");

            // Model: iç içe HandoverSlip prefab'ı, kimlik yereli; Body malzemesi fişin malzemesi, gölge açık
            var model = prefab.GetComponentInChildren<Rev3Model>(true);
            Assert.IsNotNull(model);
            Assert.AreEqual("HandoverSlip", model.ModelName);
            var source = PrefabUtility.GetCorrespondingObjectFromSource(model.gameObject);
            Assert.IsNotNull(source, "model iç içe prefab");
            Assert.AreEqual(ModelGuid, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source)));
            var body = model.GetComponentInChildren<MeshRenderer>(true);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(mat, MaterialPath);
            Assert.AreSame(mat, body.sharedMaterial, "Body → Handover slip.mat (telexPaper paylaşılır, değişmez)");
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.On, body.shadowCastingMode);

            // Tuval: World Space, 173,33 × 150 birim (tasarım mm'si), ölçek 0,0015, sol üst pivot FACE yuvasının köşesinde, z 0
            var canvasRect = face.FaceRect;
            Assert.IsNotNull(canvasRect);
            var canvas = canvasRect.GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.WorldSpace, canvas.renderMode);
            Assert.AreNotEqual(0, (int)(canvas.additionalShaderChannels & AdditionalCanvasShaderChannels.Normal), "ışıklı yazı için normal kanalı");
            Near(face.Layout.sizeMm, canvasRect.sizeDelta, 1e-4f, "tuval = tasarım ölçüsü");
            Near(new Vector2(WorldW * Px, WorldH * Px), canvasRect.sizeDelta, 1e-3f, "tuval 173,33 × 150 tasarım mm'si");
            Near(new Vector2(0, 1), canvasRect.pivot, 1e-6f, "sol üst pivot");
            Near(Vector3.one * 0.0015f, canvasRect.localScale, 1e-7f, "ölçek 0,0015");
            Assert.AreEqual(Quaternion.identity, canvasRect.localRotation, "ön yüz −z (fişin yüzü)");
            Near(new Vector3(-0.13f, 0.1125f, 0f), canvasRect.localPosition, 1e-5f, "FACE yuvasının sol üst köşesi, modelin düz düzlemi");
            Assert.IsFalse(canvasRect.IsChildOf(model.transform), "tuval modelin kardeşi (iç içe modele nesne eklenmez)");
            var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var inner = contents.GetComponentInChildren<Rev3Model>(true).gameObject;
                Assert.IsEmpty(PrefabUtility.GetAddedGameObjects(inner), "iç içe modelde eklenen nesne yok");
                Assert.IsEmpty(PrefabUtility.GetAddedComponents(inner), "iç içe modelde eklenen bileşen yok");
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }

            // Dünya ölçüleri (kurucu yazdı)
            var world = HandoverSlipMetrics.World(SiginakTheme.Active);
            Near(world.sizeMm, face.Layout.sizeMm, 1e-3f, "World() boyu");
            Assert.IsTrue(face.Layout.clipOverflow, "dünya yüzü sığmayanı gizler");
            Near(0, face.Layout.maxHeightMm, 1e-6f);
            Near(world.nameEmMm, face.Layout.nameEmMm, 1e-4f, "ad puntosu token'dan");

            // Bölüm bağları ve şablonlar (S35)
            AssertSections(face, "dünya");
            Assert.IsFalse(face.DutyTemplate.transform.parent.gameObject.activeSelf, "şablon kökü pasif");
            AssertFonts(prefab, "dünya");
        }

        [Test]
        public void ScreenPrefab_HeldSlipFace_Structure()
        {
            var prefab = LoadScreenPrefab();
            Assert.AreEqual("HeldSlipFace", prefab.name);
            var face = prefab.GetComponent<HandoverSlipFace>();
            Assert.IsNotNull(face, "kökte HandoverSlipFace");
            Assert.IsInstanceOf<RectTransform>(prefab.transform, "kök RectTransform");
            Assert.IsEmpty(prefab.GetComponentsInChildren<Rev3Model>(true), "model yok");
            Assert.IsEmpty(prefab.GetComponentsInChildren<MeshRenderer>(true), "mesh yok");
            Assert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true));
            Assert.IsEmpty(prefab.GetComponentsInChildren<Canvas>(true), "tuval yok (SiginakHud/Held slip'in tuvali çizer)");
            Assert.IsEmpty(prefab.GetComponentsInChildren<GraphicRaycaster>(true));
            Assert.IsEmpty(prefab.GetComponentsInChildren<DeskLocText>(true), "yüz yazıları dinamik");
            Assert.IsEmpty(prefab.GetComponentsInChildren<MonoBehaviour>(true).Where(b => b == null), "eksik script yok");

            var root = (RectTransform)prefab.transform;
            Near(new Vector2(0, 1), root.pivot, 1e-6f, "kök sol üst pivot");
            Near(new Vector2(ScreenW, ScreenH), root.sizeDelta, 1e-3f, "kök 580 × 740 px");
            var faceRect = face.FaceRect;
            Assert.IsNotNull(faceRect);
            Near(new Vector2(0, 1), faceRect.pivot, 1e-6f, "yüz sol üst pivot");
            Near(new Vector2(0, 1), faceRect.anchorMin, 1e-6f);
            Near(Vector3.one * HandoverSlipMetrics.PxPerMm, faceRect.localScale, 1e-5f, "1 mm = 4,8 px");
            Near(Vector2.zero, faceRect.anchoredPosition, 1e-4f);

            var theme = SiginakTheme.Active;
            var screen = HandoverSlipMetrics.Screen(theme);
            Near(screen.sizeMm, face.Layout.sizeMm, 1e-3f, "Screen() boyu");
            Near(screen.maxHeightMm, face.Layout.maxHeightMm, 1e-3f, "Screen() en çok boy");
            Near(0, face.Layout.curlMm, 1e-6f, "kıvrımsız");
            Near(1, face.Layout.worldScale, 1e-6f);
            Assert.IsFalse(face.Layout.clipOverflow);
            Near(screen.nameEmMm, face.Layout.nameEmMm, 1e-4f);
            NearColour(HandoverSlipPalette.FromTheme(theme).red, face.Palette.red, "başlık çizgisi headRule");
            foreach (var g in prefab.GetComponentsInChildren<Graphic>(true)) Assert.IsFalse(g.raycastTarget, g.name + ": raycastTarget (ışın kâğıdın dokusuna)");
            AssertSections(face, "ekran");
            AssertFonts(prefab, "ekran");
        }

        [Test]
        public void Material_And_Texture_FollowPlan()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null) Assert.Ignore("Handover slip.mat yok (Aşama 4'ün tek seferlik kurulumu; script silindi): " + MaterialPath);
            Assert.AreEqual("Universal Render Pipeline/Lit", mat.shader.name);
            Assert.AreEqual(0f, mat.GetFloat("_Cull"), "Render Face: Both");
            Assert.AreEqual(1f, mat.GetFloat("_AlphaClip"), "alfa kırpma");
            Assert.AreEqual(0.3f, mat.GetFloat("_Cutoff"), 1e-4f);
            Assert.IsTrue(mat.IsKeywordEnabled("_ALPHATEST_ON"));
            Assert.AreEqual(0.08f, mat.GetFloat("_Smoothness"), 1e-4f, "telexPaper ile aynı");
            Assert.AreEqual(0f, mat.GetFloat("_Surface"), "opak");
            Assert.AreEqual(Color.white, mat.GetColor("_BaseColor"));
            string texPath = Rev3TextureBaker.Dir + "/" + Rev3TextureBaker.HandoverSlipTexture + ".png";
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<Texture2D>(texPath), mat.GetTexture("_BaseMap"), "taban dokusu");

            var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
            Assert.AreEqual(TextureImporterNPOTScale.None, ti.npotScale, "NPOT küçültme yok");
            Assert.IsTrue(ti.mipmapEnabled, "mip");
            Assert.IsTrue(ti.sRGBTexture, "sRGB");

            var tex = new Texture2D(2, 2);
            try
            {
                Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(texPath)));
                Assert.AreEqual(832, tex.width, "teleks kâğıdının 260 mm'si / 1,5 (4,8 px/mm)");
                Assert.AreEqual(720, tex.height);
                // satırlar alttan: CSS y → doku satırı 719 − y
                Color At(int x, int y) => tex.GetPixel(x, 719 - y);
                for (int y = 7; y < 720; y += 37)
                    for (int x = 0; x < 832; x += 23)
                        Assert.AreEqual(1f, At(x, y).a, 1e-3f, "alfa yalnız kesik kenarda (" + x + "; " + y + ")");
                Assert.Less(At(8, 1).a, 0.1f, "dişin dibi (x 8k, y 1) saydam");
                Assert.Greater(At(4, 1).a, 0.9f, "dişin tepesi (x 4 + 8k) kâğıt");
                var paper = At(240, 360);
                Assert.AreEqual(0xEF / 255f, paper.r, 0.01f, "kâğıt #EFE4BC");
                Assert.AreEqual(0xE4 / 255f, paper.g, 0.01f);
                Assert.AreEqual(0xBC / 255f, paper.b, 0.01f);
                var edge = At(0, 400);
                Assert.AreEqual(0xC9 / 255f, edge.r, 0.01f, "sol kenar #C9B98A");
                Assert.AreEqual(0xB9 / 255f, At(831, 400).g, 0.01f, "sağ kenar");
                Assert.AreEqual(0x8A / 255f, At(240, 719).b, 0.01f, "alt kenar");
                Assert.Less(At(5, 11).r, paper.r - 0.05f, "delik sırası (x 5,5; y 11)");
                Assert.AreEqual(paper.r, At(10, 11).r, 0.01f, "delikler arası kâğıt");
            }
            finally { Object.DestroyImmediate(tex); }
        }

        // ================================================================== örnek veri (R19c; Rev6 · S35)

        static SlipFieldRow Field(string role, string name, params string[] items) =>
            new SlipFieldRow { role = role, name = name, items = items.ToList() };

        static SlipShelterRow Shelter(string name, string job, SlipPersonState state = SlipPersonState.None, int shifts = 0) =>
            new SlipShelterRow { name = name, job = job, state = state, stateShifts = shifts };

        /// <summary>R19c V.001 (ilk vardiya): <c>devir_fisi_v001_tr.html</c>; yaralı yok, kapı boş.</summary>
        static HandoverSlipFacts V001()
        {
            var f = new HandoverSlipFacts
            {
                receiptId = "vardiya-0", shift = 1, copy = 1, alive = 8, capacity = 10,
                supplies = 24.0, suppliesCapacity = 60, suppliesAfter = 21.9,
                production = new SlipProduction { kind = SlipProductionKind.None },
                openApplications = 0,
                healKnown = true,
            };
            f.field.Add(Field("tek", "Cem", "kit_tek", "armor"));
            f.field.Add(Field("emp", "İpek", "kit_emp", "armor"));
            f.field.Add(Field("ana", "Zeynep", "kit_ana"));
            f.shelter.Add(Shelter("Suna", "craft"));
            f.shelter.Add(Shelter("Deniz", "cook"));
            f.shelter.Add(Shelter("Selin", PlanningBoardData.DevelopMove));
            f.shelter.Add(Shelter("Eren", "rest"));
            f.shelter.Add(Shelter("Nermin", "rest"));
            return f;
        }

        /// <summary>R19c V.031 (geç harekât): <c>devir_fisi_v031_tr.html</c>; KAPI (son vardiya) ve İFŞA, iki yaralı.</summary>
        static HandoverSlipFacts V031()
        {
            var f = new HandoverSlipFacts
            {
                receiptId = "vardiya-30", shift = 31, copy = 1, alive = 9, capacity = 10,
                supplies = 17.0, suppliesCapacity = 60, suppliesAfter = 15.6,
                production = new SlipProduction { kind = SlipProductionKind.Progress, itemType = "armor", maker = "Rauf", done = 0, after = 1, turns = 1 },
                openApplications = 1,
                healKnown = true,
            };
            f.field.Add(Field("tek", "Deniz", "kit_tek", "armor"));
            f.field.Add(Field("emp", "Cem", "kit_emp", "armor", FacilityGear.Wire));
            f.field.Add(Field("ana", "Zeynep", "kit_ana", FacilityGear.Wire));
            f.shelter.Add(Shelter("Rauf", "craft"));
            f.shelter.Add(Shelter("Nermin", "cook"));
            f.shelter.Add(Shelter("Suna", PlanningBoardData.DevelopHp));
            f.shelter.Add(Shelter("Selin", "rest", SlipPersonState.Hurt));
            f.shelter.Add(Shelter("İpek", "rest", SlipPersonState.Down, 2));
            f.shelter.Add(Shelter("Aylin", "rest", SlipPersonState.Restricted, 2));
            f.heal.Add(new SlipHeal { name = "Selin", amount = 1 });
            f.heal.Add(new SlipHeal { name = "İpek", amount = 1 });
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.DoorLastShift });
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.Exposure });
            return f;
        }

        // ================================================================== İngilizce tablo

        /// <summary>
        /// Fişin anahtarlarının EN'i (S35 yenileri dahil). Tablo (<c>strings.txt</c>) önce okunur; tabloda henüz yoksa (çeviri birleşmesinden
        /// önce) buradaki değer kullanılır. <c>GÖREVLER@@slip</c> bağlamlı anahtardır: <c>DeskLoc.Ctx</c> yalnız tablodan okur.
        /// </summary>
        static readonly Dictionary<string, string> English = new Dictionary<string, string>
        {
            { "KYGA · DEVİR FİŞİ", "KYGA · HANDOVER SLIP" },
            { "No. {0:000}/{1}", "No. {0:000}/{1}" },
            { "V.{0:000}", "S.{0:000}" },
            { "Saha", "Field" },
            { "ÜRETİM", "PRODUCTION" },
            { "MUTFAK", "KITCHEN" },
            { "GÖZETİM", "WATCH" },
            { "Boşta", "Idle" },
            { "HAREKET", "MOVE" },
            { "CAN", "HP" },
            { "{0}: {1}", "{0}: {1}" },
            { "{0} {1}", "{0} {1}" },
            { "{0} · {1}", "{0} · {1}" },
            { "{0} → {1}", "{0} → {1}" },
            { "kit", "kit" },
            { "zırh", "armour" },
            { "Örme seti", "Wire kit" },
            { "yaralı", "injured" },
            { "yatıyor {0}", "laid up {0}" },
            { "kısıtlı {0}", "restricted {0}" },
            { "kısıtlı · bitti", "restricted · ended" },
            { "ERZAK", "RATIONS" },
            { "İYİLEŞME", "HEALING" },
            { "UYARILAR", "WARNINGS" },
            { "beklenen değişim {0}", "expected change {0}" },
            { "{0} +{1} can", "{0} +{1} HP" },
            { "{0} +0 · yarım tayın", "{0} +0 · half rations" },
            { "yaralı yok", "no injured" },
            { "{0} gelişimde · {1}", "{0} developing · {1}" },
            { "iş emri yok · çıktı yok", "no work order · no output" },
            { "{0} · çıktı yok", "{0} · no output" },
            { "{0} {1}/{2} → {3}/{2}", "{0} {1}/{2} → {3}/{2}" },
            { "Zırh plakası", "Armour plate" },
            { "kapanışta PAFTA {0} çıkar", "SHEET {0} drawn at closing" },
            { "kapanışta PAFTA {0}–{1} çıkar", "SHEETS {0}–{1} drawn at closing" },
            { "kapanışta dinleme {0}/{1} → {2}/{1}", "listening at closing {0}/{1} → {2}/{1}" },
            { "Dinleme · bitti", "Listening · done" },
            { "{0} aday bekliyor", "{0} candidates waiting" },
            { "KAPI ·", "DOOR ·" },
            { "İFŞA ·", "EXPOSURE ·" },
            { "Son vardiya: karar verilmezse adaylar gider.", "Last shift: the candidates leave if no decision is made." },
            { "eşikte · kapanışta konum çözülür", "at threshold · compromised at closing" },
            { "{0} … +{1}", "{0} … +{1}" },
            { "EVRAK tepsisine bırak: vardiya kapanır", "Drop it in the PAPERS tray: the shift closes" },
        };

        static void UseEnglish()
        {
            var table = new Dictionary<string, string>();
            if (File.Exists(TablePath) && Loc.ParseTable(File.ReadAllText(TablePath)).TryGetValue(Loc.English, out var en))
                foreach (var kv in en) table[kv.Key] = kv.Value;
            foreach (var kv in English)
                if (!table.TryGetValue(kv.Key, out var v) || string.IsNullOrEmpty(v)) table[kv.Key] = kv.Value;
            Loc.SetLanguage(Loc.English, table);
        }

        // ================================================================== yardımcılar

        /// <summary>Dünya yüzü (HandoverSlipView örneği; kendi World Space tuvaliyle).</summary>
        HandoverSlipFace Spawn()
        {
            var go = (GameObject)Object.Instantiate(LoadPrefab());
            spawned.Add(go);
            var face = go.GetComponent<HandoverSlipFace>();
            Assert.IsNotNull(face);
            return face;
        }

        /// <summary>Ekran yüzü (HeldSlipFace örneği) geçici bir tuvalin altında (oyunda SiginakHud/Held slip/Slip).</summary>
        HandoverSlipFace SpawnScreen()
        {
            var canvasGo = new GameObject("Slip test canvas", typeof(RectTransform), typeof(Canvas));
            spawned.Add(canvasGo);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)canvasGo.transform).sizeDelta = new Vector2(1920, 1080);
            var go = (GameObject)Object.Instantiate(LoadScreenPrefab(), canvasGo.transform, false);
            var face = go.GetComponent<HandoverSlipFace>();
            Assert.IsNotNull(face);
            return face;
        }

        static GameObject LoadPrefab()
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (p == null) Assert.Ignore("Fiş prefab'ı yok (tek seferlik kurulum): " + PrefabPath);
            return p;
        }

        static GameObject LoadScreenPrefab()
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(ScreenPrefabPath);
            if (p == null) Assert.Ignore("Ekran kâğıdı prefab'ı yok (Rev6A3K6DevirOnce.Run koşulmadı): " + ScreenPrefabPath);
            return p;
        }

        /// <summary>S35 bölüm bağları ve şablonları: GÖREVLER satırı (etiket, ad, ayrıntı, çizgi) ve çerçevesiz uyarı satırı (önek, metin).</summary>
        static void AssertSections(HandoverSlipFace face, string what)
        {
            foreach (var (name, value) in new (string, Object)[]
            {
                ("DutiesLabel", face.DutiesLabel), ("DutiesRule", face.DutiesRule), ("ColumnsRule", face.ColumnsRule),
                ("RationsLabel", face.RationsLabel), ("RationsValue", face.RationsValue), ("RationsDetail", face.RationsDetail),
                ("HealingLabel", face.HealingLabel), ("HealingText", face.HealingText), ("WarningsLabel", face.WarningsLabel),
                ("WarningsRule", face.WarningsRule), ("DutyTemplate", face.DutyTemplate), ("WarningTemplate", face.WarningTemplate),
            })
                Assert.IsNotNull(value, what + ": " + name);
            var row = face.DutyTemplate;
            Assert.AreEqual("Görev", row.name);
            Assert.IsNotNull(row.LabelText, what + " Görev/Etiket");
            Assert.IsNotNull(row.NameText, what + " Görev/Ad");
            Assert.IsNotNull(row.DetailText, what + " Görev/Ayrıntı");
            Assert.IsNotNull(row.Rule, what + " Görev/Çizgi");
            var warn = face.WarningTemplate;
            Assert.IsNotNull(warn.PrefixText, what + " Uyarı/Önek");
            Assert.IsNotNull(warn.Text, what + " Uyarı/Metin");
            Assert.IsEmpty(warn.GetComponentsInChildren<Image>(true), what + ": uyarı satırı çerçevesiz, simgesiz");
            var templates = row.transform.parent;
            foreach (var old in new[] { "Saha", "Sığınak", "Kapanışta" }) Assert.IsNull(templates.Find(old), what + ": eski şablon " + old);
            foreach (var old in new[] { "Disk", "Disk halkası", "Disk harfi", "Nokta çizgisi" }) Assert.IsNull(row.transform.Find(old), what + ": eski parça " + old);
        }

        /// <summary>Yazılar: Courier Prime (bölüm, ad, değer, önek, başlık) ve Libre Franklin (görev etiketi Medium, alt satır SemiBold; ayrıntı, iyileşme, uyarı metni Regular); fontun kendi malzemesi.</summary>
        static void AssertFonts(GameObject prefab, string what)
        {
            var desk = DeskTheme.Active;
            var lfMedium = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Corrigible/Desk/Resources/Fonts & Materials/LF-Medium SDF.asset");
            var fonts = new[] { desk.Font(DeskFont.CpRegular), desk.Font(DeskFont.CpBold), desk.Font(DeskFont.LfRegular), desk.Font(DeskFont.LfSemiBold), lfMedium };
            foreach (var t in prefab.GetComponentsInChildren<TMP_Text>(true))
            {
                Assert.IsInstanceOf<TextMeshProUGUI>(t, t.name);
                CollectionAssert.Contains(fonts, t.font, what + " " + t.name + ": CP ya da LF");
                Assert.AreSame(t.font.material, t.fontSharedMaterial, what + " " + t.name + ": fontun kendi (ışıksız) malzemesi");
                Assert.IsFalse(t.enableAutoSizing, t.name);
                Assert.IsFalse(t.raycastTarget, t.name);
            }
            var face = prefab.GetComponent<HandoverSlipFace>();
            Assert.AreSame(lfMedium, face.DutyTemplate.LabelText.font, what + ": görev etiketi LF-Medium (Ek 4 · E3 7d, tasarım LF 500)");
            Assert.AreSame(desk.Font(DeskFont.LfSemiBold), face.Footer.font, what + ": alt satır LF-SemiBold (tasarım LF 600)");
            Assert.AreSame(desk.Font(DeskFont.CpBold), face.TitleNext.font, what + ": başlığın küçük alanı CP-Bold");
            Assert.AreSame(desk.Font(DeskFont.CpBold), face.DutyTemplate.NameText.font, what + ": adlar CP-Bold");
            Assert.AreSame(desk.Font(DeskFont.LfRegular), face.DutyTemplate.DetailText.font, what + ": ayrıntı LF-Regular");
            Assert.AreSame(desk.Font(DeskFont.CpBold), face.WarningTemplate.PrefixText.font, what + ": önek CP-Bold");
            Assert.AreSame(desk.Font(DeskFont.LfRegular), face.WarningTemplate.Text.font, what + ": uyarı metni LF-Regular");
            Assert.AreSame(desk.Font(DeskFont.LfRegular), face.HealingText.font, what + ": İYİLEŞME LF-Regular");
            foreach (var g in prefab.GetComponentsInChildren<Graphic>(true)) Assert.IsFalse(g.raycastTarget, g.name + ": raycastTarget");
        }

        static void Duties(HandoverSlipLines l, string what, params (HandoverSlipLines.DutyKind kind, string label, string names, string detail)[] expected)
        {
            Assert.AreEqual(expected.Length, l.Duties.Count, what + " görev satırı sayısı: " + string.Join(" | ", l.Duties.Select(d => d.Label)));
            for (int i = 0; i < expected.Length; i++)
            {
                string at = what + " " + expected[i].label + ": ";
                Assert.AreEqual(expected[i].kind, l.Duties[i].Kind, at + "tür");
                Assert.AreEqual(expected[i].label, l.Duties[i].Label, at + "etiket");
                Assert.AreEqual(expected[i].names, l.Duties[i].Names, at + "adlar");
                Assert.AreEqual(expected[i].detail, l.Duties[i].Detail, at + "ayrıntı");
            }
        }

        static void Box(HandoverSlipLines.Box box, SlipWarningKind kind, string prefix, string text)
        {
            Assert.IsNotNull(box, kind + " satırı");
            Assert.AreEqual(kind, box.Kind);
            Assert.AreEqual(prefix, box.Prefix, kind + " öneki");
            Assert.AreEqual(text, box.Text, kind + " metni");
        }

        static string Flatten(HandoverSlipLines l)
        {
            var parts = new List<string> { l.HeaderLeft, l.HeaderRight, l.Title, l.TitleNext, l.Subtitle, l.DutiesLabel, l.RationsLabel, l.RationsValue, l.RationsDetail,
                l.HealingLabel, l.WarningsLabel, l.Footer, l.Action };
            foreach (var d in l.Duties) parts.AddRange(new[] { d.Kind.ToString(), d.Label, d.Names, d.Detail });
            parts.AddRange(l.Healing);
            foreach (var b in l.Warnings) parts.AddRange(new[] { b.Prefix, b.Text });
            return string.Join("|", parts);
        }

        static float Top(RectTransform rt) => -rt.anchoredPosition.y - (1 - rt.pivot.y) * rt.sizeDelta.y;
        static float Bottom(RectTransform rt) => Top(rt) + rt.sizeDelta.y;
        static float Left(RectTransform rt) => rt.anchoredPosition.x - rt.pivot.x * rt.sizeDelta.x;

        static void Near(float expected, float actual, float tol) => Near(expected, actual, tol, "değer");

        static void Near(Vector2 expected, Vector2 actual, float tol) => Near(expected, actual, tol, "vektör");

        static void Near(float expected, float actual, float tol, string what) =>
            Assert.AreEqual(expected, actual, tol, what + ": " + actual.ToString("0.####") + " (beklenen " + expected.ToString("0.####") + ")");

        static void Near(Vector2 expected, Vector2 actual, float tol, string what) =>
            Assert.IsTrue((expected - actual).magnitude <= tol, what + ": " + actual.ToString("F5") + " ≠ " + expected.ToString("F5"));

        static void Near(Vector3 expected, Vector3 actual, float tol, string what) =>
            Assert.IsTrue((expected - actual).magnitude <= tol, what + ": " + actual.ToString("F5") + " ≠ " + expected.ToString("F5"));

        static void NearColour(Color expected, Color actual, string what) =>
            Assert.IsTrue(Mathf.Abs(expected.r - actual.r) < 0.004f && Mathf.Abs(expected.g - actual.g) < 0.004f && Mathf.Abs(expected.b - actual.b) < 0.004f
                && Mathf.Abs(expected.a - actual.a) < 0.004f, what + ": " + actual + " ≠ " + expected);
    }
}
