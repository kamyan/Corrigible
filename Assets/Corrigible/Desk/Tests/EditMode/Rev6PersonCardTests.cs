using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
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
    /// Kişi kartı (Rev6 Aşama 3 · 3.23; yüzü Ek 5 · Ek5-F3'ten beri 200 × 116 px'lik fiş).
    /// <list type="bullet">
    /// <item>Anlık görüntü (gerçek kartlı simülasyon): şerit önceliği (kayıp, yatış, tecrit, kısıt, görev yok, yaralı, yer), S16 yaralı şeridi
    /// (kapanış canı = <see cref="BoardPreviewText.CloseHeal"/>; yarım tayında "+0 · yarım tayın"), bant tonları (kırmızı yok, S22), YENİ
    /// (kabul edildiği vardiya) ve salt okuma (komut yazmaz, RNG çekmez; kayıt sürümü değişmez: o gün 24, Ek5-A4'te 25, Ek5-Y2'den beri 26). Şerit
    /// metni, meslek ve ustalık fişte yazmaz, üstüne gelme etiketindedir (Ek5-S2, S52): her durumun satırı orada da denetlenir.</item>
    /// <item>Fiş (<c>PersonCard.prefab</c>; yoksa atlanır): parçaların yeri ve malzemesi token'dan, rol diski, durum katmanları, adın sığması,
    /// portre baskıları ve yuvaların eğimi.</item>
    /// </list>
    /// Test düzenleri (Hp, Down, kısıt, dosya alanları) komut değildir, kayda girmez.
    /// </summary>
    public sealed class Rev6PersonCardTests
    {
        const string PersonPath = "Assets/Corrigible/Desk/Prefabs/Rev3Board/PersonCard.prefab";
        const string TablePath = "Assets/Corrigible/Resources/Localization/strings.txt";
        readonly List<Object> spawned = new List<Object>();

        [SetUp]
        public void Turkish() => Loc.SetLanguage(Loc.Turkish);

        [TearDown]
        public void TearDown()
        {
            foreach (var o in spawned) if (o != null) Object.DestroyImmediate(o);
            spawned.Clear();
            Loc.SetLanguage(Loc.Turkish);
        }

        /// <summary>Olaylar açık kartlı oyun (yarım tayın için); kapıya kimse gelmez, alarm artmaz; sunucunun açılış düzeni (Rev3BoardSnapshotTests.Retired).</summary>
        static Simulation Ready(uint seed = 79)
        {
            var sim = Simulation.NewGame(seed, new Balance
            {
                shelterEventsEnabled = true, planningBoardEnabled = true, liberationAlarmPerShift = 0, admissionKnockMin = 100, admissionKnockMax = 100,
            });
            Assert.IsTrue(sim.EnableAutomaticProduction().Ok);
            foreach (var p in sim.Board.People.Where(p => p.Alive && (p.Job == "watch" || p.Job == "contact")).ToArray())
                Assert.IsTrue(sim.AssignResident(p.Id, "rest").Ok);
            return sim;
        }

        static BoardSnapshot Build(Simulation sim, bool english = false) =>
            PlanningBoardSnapshotBuilder.Build(sim, new BoardUiState(), english, false, false);

        static ResidentState At(Simulation sim, int index) => sim.Board.People[index];

        /// <summary>Test düzeni: olay kısıtı (Rev3BoardSnapshotTests.Restrict gibi).</summary>
        static void Restrict(Simulation sim, ResidentState p)
        {
            p.Restricted = true;
            p.Job = "rest";
            sim.Admission.File(p.Id).RestrictedUntil = sim.S.Day + 3;
            foreach (var e in sim.Board.Equipment.Where(e => e.OwnerId == p.Id && !e.Bound)) e.OwnerId = null;
        }

        /// <summary>Test düzeni: yaralı (en az iki can eksik olabilsin diye tavan en az 4).</summary>
        static void Hurt(ResidentState p, int missing)
        {
            p.MaxHp = Mathf.Max(p.MaxHp, 4);
            p.Hp = p.MaxHp - missing;
        }

        /// <summary>Durum satırı: fişte yazmaz, kişi dosyasının DURUM satırında ve üstüne gelme etiketinin ilk satırında (Ek5-S52).</summary>
        static void Status(string expected, PersonCardData card)
        {
            Assert.AreEqual(expected, card.Strip, card.Name + ": DURUM satırı");
            Assert.AreEqual(expected, card.HoverLine, card.Name + ": üstüne gelme satırı");
        }

        // ================================================================== anlık görüntü · şerit ve üstüne gelme satırı (S16, S22; Ek5-S52)

        [Test]
        public void Strip_Hurt_WritesThisClosesHeal_S16()
        {
            var sim = Ready();
            sim.B.boardDutyHeal = 2;
            var tek = At(sim, 0);
            Assert.AreEqual("tek", tek.Job, "fikstür: ilk kurucu TEKNİSYEN cebinde");
            Hurt(tek, 2);
            Assert.AreEqual(2, BoardPreviewText.CloseHeal(sim, tek, tek.Job), "görevdeki yaralı boardDutyHeal alır (Core AdvancePlanningBoard)");
            var card = Build(sim).Person(tek.Id);
            Assert.AreEqual(Loc.F("kapanışta +{0} can", 2), card.Strip);
            Assert.AreEqual(StripTone.Hurt, card.StripTone, "amber bant");
            Assert.IsTrue(card.Hurt, "CAN değeri amber");
            Assert.AreEqual(Loc.F("{0} · {1}", PlanningBoardData.JobName("tek"), card.Strip), card.HoverLine, "yeri üzerine gelme satırının başında");

            // eksik bir can: kapanışta yalnız bir can (tavan)
            tek.Hp = tek.MaxHp - 1;
            Assert.AreEqual(Loc.F("kapanışta +{0} can", 1), Build(sim).Person(tek.Id).Strip);
        }

        [Test]
        public void Strip_HalfRation_SaysZero()
        {
            var sim = Ready();
            sim.Shelter.HalfRationUntil = sim.S.Day + 3;
            Assert.IsTrue(sim.HalfRationActive, "fikstür: yarım tayın");
            var tek = At(sim, 0);
            Hurt(tek, 1);
            Assert.AreEqual(0, BoardPreviewText.CloseHeal(sim, tek, tek.Job), "yarım tayında kimse can almaz");
            var s = Build(sim);
            var card = s.Person(tek.Id);
            Assert.AreEqual(Loc.T("+0 · yarım tayın"), card.Strip);
            Assert.AreEqual(Loc.F("{0} · {1}", PlanningBoardData.JobName("tek"), card.Strip), card.HoverLine, "üstüne gelme satırı");
            Assert.AreEqual(StripTone.Hurt, card.StripTone);
            var emp = s.Person(At(sim, 1).Id);
            // Ek 4 · E3 11.4: uzman cebinin şeridi "Saha · EMP" (görevin ilk sözcüğü büyük harfle); üzerine gelme satırı görev adı
            Assert.AreEqual(Loc.F("{0} · {1}", Loc.T("Saha"), DeskText.Upper(PlanningBoardData.JobName("emp")).Split(' ')[0]), emp.Strip, "yaralı değilse görev yeri");
            Assert.AreEqual(PlanningBoardData.JobName("emp"), emp.HoverLine, "üzerine gelme satırı görev adı");
            Assert.AreEqual(StripTone.Ink, emp.StripTone);
        }

        [Test]
        public void Strip_Priority_BedAndRestrictBeatHurt()
        {
            var sim = Ready();
            var bed = At(sim, 5);
            Hurt(bed, 1);
            bed.Down = 2;
            var restricted = At(sim, 6);
            Hurt(restricted, 1);
            Restrict(sim, restricted);
            var isolated = At(sim, 7);
            Hurt(isolated, 1);
            isolated.Isolated = true;
            isolated.Job = "rest";
            sim.Admission.File(isolated.Id).IsolatedUntil = sim.S.Day + 2;

            var s = Build(sim);
            Status(Loc.F("Yatıyor · {0} v.", 2), s.Person(bed.Id));
            Assert.AreEqual(StripTone.Bed, s.Person(bed.Id).StripTone, "yatış kahve bant");
            Assert.IsTrue(s.Person(bed.Id).Bedridden);
            Status(Loc.F("Kısıtlı · {0} v.", 3), s.Person(restricted.Id));
            Assert.AreEqual(StripTone.Ink, s.Person(restricted.Id).StripTone, "kısıt koyu bant (damga taşır)");
            Status(Loc.F("Tecritte · {0} v.", 2), s.Person(isolated.Id));
            Assert.AreEqual(StripTone.Ink, s.Person(isolated.Id).StripTone, "tecrit koyu bant (damga taşır)");
        }

        [Test]
        public void Strip_IdleHurt_ShowsHealNotBosta()
        {
            var sim = Ready();
            var idle = At(sim, 5);
            Assert.AreEqual("rest", idle.Job, "fikstür: kurucu 6 Boşta'da");
            Status(Loc.T("Boşta"), Build(sim).Person(idle.Id));
            Assert.AreEqual(StripTone.Mute, Build(sim).Person(idle.Id).StripTone);
            Hurt(idle, 1);
            var card = Build(sim).Person(idle.Id);
            Assert.AreEqual(Loc.F("kapanışta +{0} can", sim.B.boardRestHeal), card.Strip);
            Assert.AreEqual(StripTone.Hurt, card.StripTone);
            Assert.AreEqual(Loc.F("{0} · {1}", Loc.T("Boşta"), card.Strip), card.HoverLine);
        }

        [Test]
        public void Strip_Watch_IsBlueBand()
        {
            var sim = Ready();
            var watcher = At(sim, 5);
            Assert.IsTrue(sim.AssignResident(watcher.Id, "watch").Ok);
            var card = Build(sim).Person(watcher.Id);
            Assert.AreEqual(FacilityWatchText.Strip(sim), card.Strip);
            Assert.AreEqual(StripTone.Blue, card.StripTone, "gözetim mavi bant");
            Assert.AreEqual(FacilityWatchText.Line(sim), card.HoverLine, "üzerine gelme satırı açılacak paftayı söyler");

            // yaralı gözetimci: şerit kapanış canı, satır dinleme şeridiyle başlar
            Hurt(watcher, 1);
            card = Build(sim).Person(watcher.Id);
            Assert.AreEqual(StripTone.Hurt, card.StripTone);
            Assert.AreEqual(Loc.F("{0} · {1}", FacilityWatchText.Strip(sim), card.Strip), card.HoverLine);
        }

        [Test]
        public void Strip_NeverRed()
        {
            var sim = Ready();
            Restrict(sim, At(sim, 5));
            var iso = At(sim, 6);
            iso.Isolated = true;
            iso.Job = "rest";
            sim.Admission.File(iso.Id).IsolatedUntil = -1;   // karar bekliyor
            var idle = At(sim, 7);
            sim.Admission.File(idle.Id).IdleUntil = sim.S.Day + 1;
            Hurt(At(sim, 0), 1);
            At(sim, 1).Down = 2;
            At(sim, 2).Alive = false;
            var s = Build(sim);
            Status(Loc.T("Tecritte · karar bekliyor"), s.Person(iso.Id));
            Status(Loc.F("Görev yok · {0} v.", 1), s.Person(idle.Id));
            var lost = s.Person(At(sim, 2).Id);
            Assert.IsTrue(lost.Lost);
            StringAssert.StartsWith(Loc.T("Kayıp"), lost.HoverLine, "kaybın üstüne gelme satırı");
            Assert.AreEqual(lost.Strip, lost.HoverLine);
            var red = s.People.Where(p => p.StripTone == StripTone.Red).Select(p => p.Name + ": " + p.Strip).ToList();
            Assert.IsEmpty(red, "kart şeridi kırmızı kullanmaz (S22): " + string.Join(", ", red));
            foreach (bool english in new[] { false, true })
                Assert.IsFalse(Build(sim, english).People.Any(p => p.StripTone == StripTone.Red), english ? "EN" : "TR");
        }

        // ================================================================== anlık görüntü · meslek ve ustalık (Ek5-S2, S52)

        /// <summary>
        /// Meslek ve ustalığın panodaki tek yeri üstüne gelme etiketinin ikinci satırı: "meslek · konu kademe · …", kademesiz konu yazılmaz.
        /// Kart etikete durum satırını ve bunu alt alta verir; her durumdaki kişide vardır, fişin hiçbir yazısında yoktur.
        /// </summary>
        [Test]
        public void HoverSkills_JobAndMasteries_OnTheTagsSecondLine_TrEn()
        {
            var sim = Ready();
            void Set(ResidentState p, string job, params (string subject, int points)[] skills)
            {
                p.Profession = job;
                p.Experience.Clear();
                foreach (var (subject, points) in skills) p.Experience.Add(new ResidentSkill { Subject = subject, Points = points });
            }
            ResidentState plain = At(sim, 5), one = At(sim, 6), many = At(sim, 0), lost = At(sim, 7);
            Set(plain, "Elektronikçi", ("emp", sim.B.boardTrainedAt - 1));
            Set(one, "Haberleşmeci", ("ana", sim.B.boardTrainedAt));
            Set(many, "Aşçı", ("cook", sim.B.boardExpertAt), ("tek", sim.B.boardExperiencedAt));
            Set(lost, "Tamirci");
            lost.Alive = false;
            Restrict(sim, one);

            var view = Spawn();
            void Check(BoardSnapshot s, ResidentState p, string line, string skills)
            {
                var d = s.Person(p.Id);
                Assert.AreEqual(skills, d.HoverSkills, p.Name + ": meslek ve ustalık");
                view.Bind(d);
                Assert.AreEqual(p.Name, view.HoverTitle, "etiketin başlığı");
                Assert.AreEqual((line ?? d.HoverLine) + "\n" + skills, view.Line, p.Name + ": etiketin iki satırı");
                foreach (var t in view.GetComponentsInChildren<TMP_Text>(true))
                    StringAssert.DoesNotContain(d.Job, t.text ?? "", p.Name + ": meslek fişte yazmaz (" + t.name + ")");
            }

            var tr = Build(sim);
            Check(tr, plain, "Boşta", "Elektronikçi");
            Check(tr, one, "Kısıtlı · 3 v.", "Haberleşmeci · Analiz 1");
            Check(tr, many, "Teknisyen", "Aşçı · Teknisyen 2 · Mutfak 3");
            Check(tr, lost, null, "Tamirci");
            foreach (var p in tr.People) StringAssert.StartsWith(p.Job, p.HoverSkills, p.Name + ": ikinci satır herkeste");

            Rev3AdmissionEnglish.Use();
            var en = Build(sim, true);
            Check(en, plain, "Idle", "Electronics");
            Check(en, one, null, "Radio operator · Analysis 1");
            Check(en, many, "Technician", "Cook · Technician 2 · Kitchen 3");
            Check(en, lost, null, "Mechanic");
            Loc.SetLanguage(Loc.Turkish);

            // ikinci satırı olmayan veride (yapay kart) boş satır açılmaz
            var bare = Person("Cem", "", StripTone.Ink);
            bare.HoverLine = "Boşta";
            view.Bind(bare);
            Assert.AreEqual("Boşta", view.Line);
        }

        // ================================================================== anlık görüntü · YENİ ve salt okuma

        [Test]
        public void IsNew_OnlyOnAcceptedShift()
        {
            var sim = Ready();
            var p = At(sim, 5);
            var f = sim.Admission.File(p.Id);
            Assert.IsNotNull(f, "kurucunun dosyası");
            Assert.IsTrue(f.Founder, "fikstür: kurucu");
            Assert.IsFalse(Build(sim).Person(p.Id).IsNew, "kurucu YENİ değil");

            f.Founder = false;
            f.AcceptedShift = sim.S.Day;
            var s = Build(sim);
            Assert.IsTrue(s.Person(p.Id).IsNew, "bu vardiya kabul edilen YENİ");
            Assert.AreEqual(Loc.T("YENİ"), s.Words.New, "etiketin sözcüğü anlık görüntüde");
            Assert.AreEqual(1, s.People.Count(x => x.IsNew), "yalnız o kişi");

            f.AcceptedShift = sim.S.Day - 1;
            Assert.IsFalse(Build(sim).Person(p.Id).IsNew, "önceki vardiya kabul edilen YENİ değil");
            f.AcceptedShift = sim.S.Day;
            f.Departed = true;
            Assert.IsFalse(Build(sim).Person(p.Id).IsNew, "ayrılan YENİ değil");
            f.Departed = false;
            p.Alive = false;
            var lost = Build(sim).Person(p.Id);
            Assert.IsTrue(lost.Lost);
            Assert.IsFalse(lost.IsNew, "kayıp kartta YENİ yok");
            Assert.AreEqual(PersonStates.None, CardStateOverlay.StatesOf(lost) & PersonStates.New);
        }

        [Test]
        public void Determinism_SnapshotDoesNotRecordOrDrawRng()
        {
            Assert.AreEqual(27, GameRecord.CurrentVersion, "kayıt sürümü salt sunumla değişmez (Rev6 3.23; o gün 24; Ek5-A4'te 25: tesis baskını tek oda; Ek5-Y2'de 26: Sedye ve çift cidar; 20 Aralık'tan beri 27: telsiz istasyonları)");
            var sim = Ready();
            Hurt(At(sim, 0), 1);
            var f = sim.Admission.File(At(sim, 5).Id);
            f.Founder = false;
            f.AcceptedShift = sim.S.Day;
            sim.Shelter.HalfRationUntil = sim.S.Day + 1;
            int commands = sim.Record.commands.Count;
            uint rng = sim.S.Rng.State;
            int day = sim.S.Day;
            var hp = sim.Board.People.Select(p => p.Hp).ToArray();
            Build(sim);
            Build(sim, true);
            Assert.AreEqual(commands, sim.Record.commands.Count, "anlık görüntü komut yazmaz");
            Assert.AreEqual(rng, sim.S.Rng.State, "anlık görüntü RNG çekmez");
            Assert.AreEqual(day, sim.S.Day);
            CollectionAssert.AreEqual(hp, sim.Board.People.Select(p => p.Hp).ToArray(), "Core durumu değişmez");
            Assert.IsFalse(f.Founder, "dosya alanları değişmez");
        }

        // ================================================================== kart yüzü

        // ---------------------------------------------------------------- fiş (Ek 5 · Ek5-F3, §2.4; ölçüler literal: token kayması yakalanır)

        [Test]
        public void Slip_IsLitPaperWithoutCanvas()
        {
            var card = Spawn();
            Assert.AreEqual(BoardCardKind.Person, card.Kind);
            Near(new Vector2(176.6f, 102.4f), BoardLayout.PersonSizeMm, "200 × 116 px", 0.06f);
            var box = card.GetComponent<BoxCollider>();
            Assert.AreSame(box, card.Collider);
            Near(new Vector2(0.1766f, 0.1024f), box.size, "çarpıştırıcı fişin boyunda", 1e-4f);
            Assert.IsNull(card.Model, "eski kart modeli yok");
            Assert.IsEmpty(card.GetComponentsInChildren<Canvas>(true), "tuval yok");
            Assert.IsEmpty(card.GetComponentsInChildren<Graphic>(true).Where(g => !(g is TextMeshPro)).ToArray(), "uGUI çizimi yok");

            var paper = Part(card, "Kâğıt");
            Assert.AreEqual(Paper("person"), paper.sharedMaterial.name, "yeni kâğıt");
            Near(new Vector2(200, 116), PxSize(paper), "kâğıt 200 × 116 px");
            Assert.AreEqual(0f, paper.transform.localPosition.z, 1e-6f, "kâğıdın ön yüzü kartın kökünde (CardZ)");
            Assert.AreEqual("e5_k4_fis.png", Path.GetFileName(AssetDatabase.GetAssetPath(paper.sharedMaterial.GetTexture("_DetailAlbedoMap"))), "pay ve çizgi dokuda");
            foreach (var name in new[] { "Kâğıt", "Portre", "Rol diski/Disk", "Raptiye", "YENİ/Şerit", "Seçim çerçevesi" })
            {
                var p = Part(card, name).GetComponent<BoardPaper>();
                Assert.IsNotNull(p, name + ": ışığı yerinden okur");
            }
            foreach (var r in card.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<TextMeshPro>() == null))
                Assert.IsTrue(r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("e5_k4_"), r.name + ": e5_k4 malzemesi");
        }

        [Test]
        public void Slip_PartsAtDesignPixels()
        {
            var card = Spawn();
            var pf = (PersonCardFace)card.Face;
            At(new Vector2(40, 58), Part(card, "Portre").transform, "portre ortası (12 + 28, 16 + 42)");
            Near(new Vector2(56, 84), PxSize(Part(card, "Portre")), "portre 56 × 84");
            Assert.AreEqual(0.7f, Mathf.DeltaAngle(0, Part(card, "Portre").transform.localEulerAngles.z), 0.01f, "portre −0,7° (saat yönü artı)");
            At(new Vector2(179, 22), Part(card, "Rol diski/Disk").transform, "rol diski");
            Near(new Vector2(28, 28), PxSize(Part(card, "Rol diski/Disk")), "disk r 13 + 2 px çizgi");
            At(new Vector2(100, 7), Part(card, "Raptiye").transform, "iğne");
            Near(new Vector2(10, 10), PxSize(Part(card, "Raptiye")), "iğne r 5");
            At(new Vector2(40, 91), Part(card, "YENİ/Şerit").transform, "YENİ şeridi (12, 82, 56, 18)");
            Near(new Vector2(56, 18), PxSize(Part(card, "YENİ/Şerit")), "YENİ şeridi");
            // sözcük: ortası 40, son harfin aralığı için 0,5 solda, tasarımın dar İ'si için 0,9 sağda (Ek5-V167: İ taklit edilmez, yeri ±1 px)
            var word = pf.Overlay.NewWord;
            Assert.AreEqual(HorizontalAlignmentOptions.Center, word.horizontalAlignment, "YENİ ortalı");
            At(new Vector2(40.4f, 96), word.transform, "YENİ sözcüğünün tabanı");
            Assert.AreEqual(0.9f, SiginakTheme.Active.Number("board.k4v8.type.slipIsNew.dx"), 1e-4f, "token");
            foreach (var (text, what) in new[] { ("YENİ", "TR"), ("NEW", "EN") })
            {
                word.text = text;
                word.ForceMeshUpdate(true, true);
                Assert.AreEqual(40f, PxAt(word.transform).x + Px(word.textBounds.center.x), 1f, what + " şeridin ortasında");
            }
            var frame = Part(card, "Seçim çerçevesi").GetComponent<MeshFilter>().sharedMesh.bounds.size * (1000f * BoardLayout.PxPerMm);
            Near(new Vector2(200 + 11.5f, 116 + 11.5f), frame, "çerçeve 4 px dışarıda, 3,5 px", 0.1f);

            card.Bind(Person("Agnes", "", StripTone.Ink));
            TextAt(pf.NameText, new Vector2(82, 38), 23, "ad");
            StringAssert.StartsWith("LF", pf.NameText.font.name, "ad Libre Franklin 700");
            float[] x = { 82, 134, 168 };
            for (int i = 0; i < PersonCardFace.Stats; i++)
            {
                TextAt(pf.StatLabels[i], new Vector2(x[i], 74), 13, "etiket " + i);
                TextAt(pf.StatValues[i], new Vector2(x[i], 98), 20, "değer " + i);
                StringAssert.StartsWith("CP", pf.StatValues[i].font.name, "değer Courier Prime 700");
            }
            // İngilizce hücreler (Ek5-S49 a): HP / MOVE / POWER kendi yerlerinde
            card.English = true;
            var en = Person("Agnes", "", StripTone.Ink);
            en.StatLabels[0] = "HP"; en.StatLabels[1] = "MOVE"; en.StatLabels[2] = "POWER";
            card.Bind(en);
            float[] ex = { 82, 118, 152 }, ev = { 82, 125.5f, 164 };   // tek haneli değer uzun etiketin altında ortalı
            for (int i = 0; i < PersonCardFace.Stats; i++)
            {
                TextAt(pf.StatLabels[i], new Vector2(ex[i], 74), 13, "EN etiket " + i);
                TextAt(pf.StatValues[i], new Vector2(ev[i], 98), 20, "EN değer " + i);
            }
            Fits(pf, "EN");
            Assert.LessOrEqual(RightPx(pf.StatLabels[2]), 200 - 8, "POWER fişin içinde");
            Assert.GreaterOrEqual(ev[1] - RightPx(pf.StatValues[0]), 6, "HP değeri ile MOVE değeri birleşik okunmaz");
            card.English = false;
            card.Bind(Person("Agnes", "", StripTone.Ink));
            TextAt(pf.StatLabels[1], new Vector2(134, 74), 13, "TR'ye döner");
            Fits(pf, "TR");
        }

        /// <summary>
        /// Ek5-F11: İngilizce fişte sütun etiketleri birbirine değmez (HP / MOVE / POWER arası en az 5 px), "5/6" değeri MOVE'un değerine en az 5 px
        /// uzak, tek haneli değer etiketinin altında ortada (±1,5 px), POWER'ın sağında tasarımın kenar payı durur. Fişin düzeni tek: cep, açık el,
        /// gelişim yuvası ve sürüklenen fiş aynı yüzdür.
        /// </summary>
        [Test]
        public void EnglishStats_ColumnsKeepTheirDistance()
        {
            var card = Spawn();
            var pf = (PersonCardFace)card.Face;
            card.English = true;
            foreach (string job in new[] { "rest", "tek", "watch", "craft", PlanningBoardData.DevelopMove })
            {
                var d = Person("Bernard 12", "", StripTone.Ink, job);
                d.StatLabels[0] = "HP"; d.StatLabels[1] = "MOVE"; d.StatLabels[2] = "POWER";
                d.StatValues[0] = "5/6"; d.StatValues[1] = "5"; d.StatValues[2] = "2";
                card.Bind(d);
                float LeftPx(TMP_Text t) { t.ForceMeshUpdate(true, true); return PxAt(t.transform).x + Px(t.textBounds.min.x); }
                for (int i = 1; i < PersonCardFace.Stats; i++)
                {
                    Assert.GreaterOrEqual(LeftPx(pf.StatLabels[i]) - RightPx(pf.StatLabels[i - 1]), 5f, job + ": " + pf.StatLabels[i - 1].text + " ile " + pf.StatLabels[i].text + " arası");
                    Assert.GreaterOrEqual(LeftPx(pf.StatValues[i]) - RightPx(pf.StatValues[i - 1]), 5f, job + ": değer " + (i - 1) + " ile " + i + " arası");
                    float label = (LeftPx(pf.StatLabels[i]) + RightPx(pf.StatLabels[i])) * 0.5f, value = (LeftPx(pf.StatValues[i]) + RightPx(pf.StatValues[i])) * 0.5f;
                    Assert.AreEqual(label, value, 1.5f, job + ": " + pf.StatLabels[i].text + " değeri etiketin altında ortada");
                }
                Assert.LessOrEqual(RightPx(pf.StatLabels[2]), 200 - 8, job + ": POWER'ın sağ kenar payı");
            }
        }

        [Test]
        public void RoleDisc_OnlyInFieldPockets()
        {
            var card = Spawn();
            var pf = (PersonCardFace)card.Face;
            foreach (var (job, letter) in new[] { ("tek", "T"), ("emp", "E"), ("ana", "A") })
            {
                card.Bind(Person("Cem", "", StripTone.Ink, job));
                Assert.IsTrue(pf.RoleDisc.activeSelf, job);
                Assert.AreEqual(letter, pf.RoleLetter.text, job);
            }
            foreach (var job in new[] { "watch", "craft", "cook", PlanningBoardData.DevelopMove, PlanningBoardData.DevelopHp, "rest" })
            {
                card.Bind(Person("Cem", "", StripTone.Ink, job));
                Assert.IsFalse(pf.RoleDisc.activeSelf, job + ": disk yalnız TEKNİSYEN, EMP UZMANI ve ANALİST cebinde");
            }
        }

        [Test]
        public void HurtValue_IsOrange()
        {
            var card = Spawn();
            var pf = (PersonCardFace)card.Face;
            var d = Person("Quinn", "", StripTone.Hurt, "ana");
            d.Hurt = d.Injured = true;
            card.Bind(d);
            AreClose(Hex(0xC8572B), pf.StatValues[0].color, "yaralı CAN");
            AreClose(Hex(0x2B2722), pf.StatValues[1].color, "HAR mürekkep");
            AreClose(Hex(0x6E655A), pf.StatLabels[0].color, "etiket soluk");
            d.Hurt = d.Injured = false;
            card.Bind(d);
            AreClose(Hex(0x2B2722), pf.StatValues[0].color, "iyileşen CAN");
        }

        [Test]
        public void Overlay_EachStateHasItsMark_NoRed()
        {
            var card = Spawn();
            var pf = (PersonCardFace)card.Face;
            var ov = pf.Overlay;
            var words = new BoardWords();
            card.Words = words;
            GameObject[] marks = { ov.Stamp, ov.RestrictStamp, ov.NewTag, ov.LostMark, ov.SelectedFrame };
            void Only(string what, params GameObject[] on)
            {
                foreach (var m in marks) Assert.AreEqual(on.Contains(m), m.activeSelf, what + ": " + m.name);
            }

            var d = Person("Cem", "", StripTone.Ink);
            card.Bind(d);
            Only("sade");

            d = Person("Cem", "", StripTone.Bed);
            d.Bedridden = true;
            card.Bind(d);
            Only("YATIYOR", ov.Stamp);
            Assert.AreEqual(words.Bedridden, ov.StampWord.text);
            AreClose(Hex(0x8A4A12), ov.StampWord.color, "YATIYOR amber");

            d = Person("Cem", "", StripTone.Ink);
            d.Restricted = true;
            card.Bind(d);
            Only("KISITLI", ov.RestrictStamp);
            Assert.IsTrue(ov.RestrictDashed.activeSelf && !ov.RestrictDouble.activeSelf, "KISITLI kesik çizgili");
            Assert.AreEqual(words.Restricted, ov.RestrictedWord.text);
            AreClose(Hex(0x5B5446), ov.RestrictedWord.color, "KISITLI gri");

            d = Person("Cem", "", StripTone.Ink);
            d.Isolated = true;
            card.Bind(d);
            Only("TECRİT", ov.RestrictStamp);
            Assert.IsTrue(ov.RestrictDouble.activeSelf && !ov.RestrictDashed.activeSelf, "TECRİT çift çizgili");
            Assert.AreEqual(words.Isolated, ov.RestrictedWord.text);
            AreClose(Hex(0x2B2722), ov.RestrictedWord.color, "TECRİT mürekkep");

            d = Person("Cem", "", StripTone.Ink);
            d.IsNew = true;
            card.Bind(d);
            Only("YENİ", ov.NewTag);
            Assert.AreEqual("YENİ", ov.NewWord.text);
            AreClose(Color.white, ov.NewWord.color, "YENİ beyaz");
            Assert.AreEqual("e5_k4_yeni", Part(card, "YENİ/Şerit").sharedMaterial.name, "mavi şerit");

            var block = new MaterialPropertyBlock();
            d.Lost = true;
            card.Bind(d);
            Only("kayıp kartta YENİ yok", ov.LostMark);
            Assert.AreEqual(words.Lost, ov.LostWord.text);
            ov.Portrait.GetPropertyBlock(block);
            Assert.Less(block.GetColor("_BaseColor").r, ov.Portrait.sharedMaterial.GetColor("_BaseColor").r * 0.8f, "kayıpta portre kararır");
            d.Lost = false;
            d.Selected = true;
            card.Bind(d);
            Only("seçili YENİ", ov.NewTag, ov.SelectedFrame);
            ov.Portrait.GetPropertyBlock(block);
            AreClose(ov.Portrait.sharedMaterial.GetColor("_BaseColor"), block.GetColor("_BaseColor"), "portre geri açılır");

            // bütün katmanlar açıkken yazıda ve etiketlerde kırmızı yok (S22)
            d = Person("Cem", "", StripTone.Hurt);
            d.Injured = d.Hurt = d.Bedridden = d.Restricted = d.IsNew = d.Selected = true;
            card.Bind(d);
            Only("hepsi", ov.Stamp, ov.RestrictStamp, ov.NewTag, ov.SelectedFrame);
            foreach (var t in card.GetComponentsInChildren<TMP_Text>(false)) Assert.IsFalse(IsRed(t.color), t.name + " " + ColorUtility.ToHtmlStringRGB(t.color));
            foreach (var r in card.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.sharedMaterial.HasProperty("_BaseColor")))
                Assert.IsFalse(IsRed(r.sharedMaterial.GetColor("_BaseColor")), r.name);
        }

        [Test]
        public void StampWords_FitTheirLabels_TrEn()
        {
            var card = Spawn();
            var ov = ((PersonCardFace)card.Face).Overlay;
            foreach (bool english in new[] { false, true })
            {
                card.Words = new BoardWords
                {
                    Bedridden = Tr(english, "YATIYOR", "LAID UP"), Restricted = Tr(english, "KISITLI", "RESTRICTED"), Isolated = Tr(english, "TECRİT", "ISOLATED"),
                    Lost = Tr(english, "KAYIP", "LOST"), New = Tr(english, "YENİ", "NEW"),
                };
                var d = Person("Cem", "", StripTone.Ink);
                d.Bedridden = d.Restricted = d.IsNew = true;
                card.Bind(d);
                Word(ov.StampWord, 66); Word(ov.RestrictedWord, 66); Word(ov.NewWord, 52);
                d = Person("Cem", "", StripTone.Ink);
                d.Isolated = true;
                card.Bind(d);
                Word(ov.RestrictedWord, 66);
                d = Person("Cem", "", StripTone.Ink);
                d.Lost = true;
                card.Bind(d);
                Word(ov.LostWord, 52);
            }

            void Word(TMP_Text t, float maxPx)
            {
                t.ForceMeshUpdate(true, true);
                Assert.LessOrEqual(Px(t.textBounds.size.x), maxPx * 1.002f, t.text + " etikete sığar");
                Assert.GreaterOrEqual(EmPx(t), 9 - 0.01f, t.text + " en küçük punto");
            }
        }

        /// <summary>Oyunun bütün adları (kurucular, adaylar, "Suna 12" gibi ekli) ve sığmayan uç ad: rol diskli cepte ve dışında.</summary>
        [Test]
        public void Name_FitsBesideTheRoleDisc()
        {
            var card = Spawn();
            var pf = (PersonCardFace)card.Face;
            var names = CandidateData.Founders.Concat(CandidateData.Names).ToList();
            names.AddRange(names.OrderByDescending(n => n.Length).Take(8).Select(n => n + " 12").ToArray());
            names.AddRange(new[] { "Gülizar", "Featherstonehaugh", "Featherstonehaugh 12" });
            int small = 0;
            foreach (var (job, max) in new[] { ("tek", 79f), ("rest", 106f) })
                foreach (var name in names)
                {
                    card.Bind(Person(name, "", StripTone.Ink, job));
                    var t = pf.NameText;
                    t.ForceMeshUpdate(true, true);
                    string what = job + " '" + name + "' → '" + t.text + "' " + EmPx(t).ToString("0.0") + " px";
                    Assert.LessOrEqual(Px(t.textBounds.size.x), max * 1.005f, what + ": sığar");
                    Assert.GreaterOrEqual(EmPx(t), 14 - 0.01f, what + ": en küçük punto");
                    Assert.AreEqual(1, t.textInfo.lineCount, what + ": tek satır");
                    if (EmPx(t) > 22.99f) Assert.AreEqual(name, t.text, what + ": küçülmeden kısalmaz");
                    else small++;
                    if (name.EndsWith(" 12")) StringAssert.EndsWith(" 12", t.text, what + ": numara kalır");
                    if (!name.StartsWith("Feather")) Assert.AreEqual(name, t.text, what + ": oyunun adı kısalmaz");
                }
            TestContext.WriteLine(small + " / " + names.Count * 2 + " ad küçüldü");
        }

        [Test]
        public void Portraits_EveryEntryHasItsPrint()
        {
            var lib = AssetDatabase.LoadAssetAtPath<PortraitLibrary>("Assets/Corrigible/Desk/Data/Rev3/PortraitLibrary.asset");
            CollectionAssert.AreEqual(lib.Entries.Select(e => e.key).ToArray(), lib.Prints.Select(e => e.key).ToArray(), "her portrenin baskısı var");
            Assert.AreEqual(lib.Prints.Count, lib.Prints.Select(e => e.tex).Distinct().Count(), "her biri kendi dokusu");
            foreach (var e in lib.Prints.Append(new PortraitLibrary.Entry { key = "yok", tex = lib.PrintPlaceholder }))
            {
                Assert.IsNotNull(e.tex, e.key);
                Assert.AreEqual(new Vector2Int(280, 320), new Vector2Int(e.tex.width, e.tex.height), e.key);
            }
            Assert.AreSame(lib.PrintPlaceholder, lib.PrintFor("Portresiz"), "kitaplıkta olmayan ad yer tutucu");
            Assert.AreSame(lib.PrintFor("Agnes"), lib.PrintFor("Agnes 12"), "numaralı ad aynı yüz");

            // kırpma: kutunun oranında, ezilmeden (56 × 84 için enin 0,762'si), üst hizalı
            var crop = Part(Spawn(), "Portre").GetComponent<BoardPaper>().Crop;
            Assert.AreEqual(56f / 84f, crop.x * 280 / (crop.y * 320), 1e-3f, "portre oranı");
            Assert.AreEqual(1f, crop.y + crop.w, 1e-4f, "üst hizalı");
            Assert.AreEqual(0.5f, crop.z + crop.x / 2, 1e-4f, "yatayda ortalı");
        }

        /// <summary>Eğim cep yuvasınındır, kişinin değil (§2.4; derece, saat yönü artı): BoardLayout'un açısı Unity'nin z'si, ters işaretli.</summary>
        [Test]
        public void PersonCard_SlotTilts_FromTokens()
        {
            var theme = SiginakTheme.Active;
            foreach (var (job, slot, deg) in new[]
                     { ("tek", "tek", -0.46f), ("emp", "emp", 0.34f), ("ana", "ana", -0.23f), ("watch", "gozet", 0.23f), ("craft", "uret", 0.29f), ("cook", "mutf", -0.34f) })
            {
                Assert.AreEqual(deg, theme.Number("board.k4v8.tiltDeg." + slot), 0.01f, slot + " token");
                Assert.AreEqual(-deg, BoardLayout.CardAngle(job), 0.01f, job + " yuvasının eğimi");
            }
            Assert.AreEqual(0.57f, BoardLayout.CardAngle(PlanningBoardData.DevelopMove), 0.01f, "gelişim yuvası −0,57°");
            Assert.AreEqual(0.57f, BoardLayout.CardAngle(PlanningBoardData.DevelopHp), 0.01f, "gelişim yuvası −0,57°");
            Assert.AreEqual(0f, BoardLayout.CardAngle("rest"), 0.01f, "deste düz");
            // Kart küçük açı farkını da uygular (Quaternion ==, 0,16°'nin altını eşit sayıyordu: yuvaya dönen fiş 0,07° eksik kalıyordu)
            var card = Spawn();
            foreach (float deg in new[] { 0.46f, 0.39f, 0.46f, 0.34f, 0.23f, 0.29f })
            {
                card.Place(Vector3.zero, deg);
                Assert.AreEqual(deg, Mathf.DeltaAngle(0, card.transform.localEulerAngles.z), 0.01f, "kartın duran açısı " + deg);
            }
        }

        // ---------------------------------------------------------------- fişin ölçü yardımcıları

        static string Paper(string key) => Path.GetFileNameWithoutExtension(Rev6Ek5BoardPapers.PaperPaths()[key]);

        static MeshRenderer Part(BoardCardView card, string path)
        {
            var t = card.Face.transform.Find(path);
            Assert.IsNotNull(t, "fişin parçası: " + path);
            return t.GetComponent<MeshRenderer>();
        }

        static float Px(float metre) => metre * 1000f * BoardLayout.PxPerMm;
        static float EmPx(TMP_Text t) => t.fontSize * 100f * BoardLayout.PxPerMm;

        static Vector2 PxSize(MeshRenderer r) => Vector2.Scale(r.GetComponent<MeshFilter>().sharedMesh.bounds.size, r.transform.localScale) * (1000f * BoardLayout.PxPerMm);

        /// <summary>Noktanın fişteki yeri (px, sol üst köşeden).</summary>
        static Vector2 PxAt(Transform t)
        {
            var l = t.GetComponentInParent<BoardCardView>(true).transform.InverseTransformPoint(t.position);
            return new Vector2(Px(l.x) + 100, 58 - Px(l.y));
        }

        static void At(Vector2 px, Transform t, string what) => Near(px, PxAt(t), what, 0.1f);

        static void TextAt(TMP_Text t, Vector2 px, float em, string what)
        {
            Assert.AreEqual(VerticalAlignmentOptions.Baseline, t.verticalAlignment, what + ": taban");
            Assert.AreEqual(HorizontalAlignmentOptions.Left, t.horizontalAlignment, what + ": sola");
            Assert.AreEqual(0f, t.rectTransform.pivot.x, 1e-4f, what + ": pivot solda");
            At(px, t.transform, what);
            Assert.AreEqual(em, EmPx(t), 0.05f, what + " em");
        }

        static float RightPx(TMP_Text t)
        {
            t.ForceMeshUpdate(true, true);
            return PxAt(t.transform).x + Px(t.textBounds.max.x);
        }

        static void Fits(PersonCardFace pf, string what)
        {
            foreach (var (t, max) in pf.SingleLineFields)
            {
                t.ForceMeshUpdate(true, true);
                Assert.LessOrEqual(t.textBounds.size.x * 1000f, max * 1.005f, what + " " + t.name + " '" + t.text + "' sığar");
            }
        }

        // ================================================================== yardımcılar

        BoardCardView Spawn()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PersonPath);
            if (prefab == null) Assert.Ignore("Kişi kartı prefab'ı yok: " + PersonPath);
            var go = Object.Instantiate(prefab);
            spawned.Add(go);
            var view = go.GetComponent<BoardCardView>();
            Assert.IsTrue(view != null, "BoardCardView");
            view.Portraits = null;
            view.English = false;
            return view;
        }

        static PersonCardData Person(string name, string strip, StripTone tone, string job = "rest")
        {
            var d = new PersonCardData { Id = "sakin-1", Name = name, Job = "Elektronikçi", Strip = strip, StripTone = tone, PortraitKey = name, JobId = job };
            var letters = "T E A Ü M".Split(' ');
            for (int i = 0; i < letters.Length; i++) { d.MasteryLetters[i] = letters[i]; d.MasteryTiers[i] = i % 4; }
            d.StatLabels[0] = "CAN"; d.StatLabels[1] = "HAR"; d.StatLabels[2] = "GÜÇ";
            d.StatValues[0] = "3/4"; d.StatValues[1] = "3"; d.StatValues[2] = "1";
            return d;
        }

        static Dictionary<string, string> enTable;

        static string Tr(bool english, string tr, string enFallback)
        {
            if (!english) return tr;
            if (enTable == null)
            {
                enTable = new Dictionary<string, string>();
                if (File.Exists(TablePath) && Loc.ParseTable(File.ReadAllText(TablePath)).TryGetValue(Loc.English, out var en)) enTable = en;
            }
            return enTable.TryGetValue(tr, out var v) && !string.IsNullOrEmpty(v) ? v : enFallback;
        }

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

        /// <summary>Kırmızı (YZ tonu #9A1E14 ailesi): yeşil ve mavi kırmızının %30'undan az. Amber (#854005, #8A4A12) bu sınırın dışında.</summary>
        static bool IsRed(Color c) => c.a > 0.05f && c.r > 0.4f && c.g < 0.3f * c.r && c.b < 0.3f * c.r;

        static void AreClose(Color expected, Color actual, string what) =>
            Assert.IsTrue(Mathf.Abs(expected.r - actual.r) < 0.003f && Mathf.Abs(expected.g - actual.g) < 0.003f && Mathf.Abs(expected.b - actual.b) < 0.003f,
                what + ": beklenen #" + ColorUtility.ToHtmlStringRGB(expected) + ", olan #" + ColorUtility.ToHtmlStringRGB(actual));

        static void Near(Vector2 expected, Vector2 actual, string what, float tolerance = 0.05f) =>
            Assert.LessOrEqual((expected - actual).magnitude, tolerance, what + ": beklenen " + expected.ToString("F3") + ", olan " + actual.ToString("F3"));
    }
}
