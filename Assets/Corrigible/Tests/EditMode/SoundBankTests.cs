using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Corrigible.Core;
using Corrigible.Game.Audio;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Tests
{
    /// <summary>
    /// Müzik ve olay sesleri (Docs/BASKIN-MEKANLARI.md Katman 8): oda ve baskın müziği bağlı, sürekli çalan başka döngü yok
    /// (24 Aralık 2026: telsiz hışırtısı, bina uğultusu ve bölgelerin ortam yatakları kalktı); olay seslerinin (67–88) klibi var ve
    /// telsiz bandından geçer. <see cref="AudioDirector.PlayCue"/> eksik klipte sessizce döndüğü için unutulan bir giriş olayı
    /// sessiz bırakırdı; bu testler onu yakalar.
    /// </summary>
    public class SoundBankTests
    {
        const string BankPath = "Assets/Corrigible/Settings/SoundBank.asset";
        const string BoardSource = "Assets/Corrigible/Game/Raid/RaidBoard3D.cs";
        const int FirstEvent = 67, LastEvent = 88;

        static SoundBank Bank()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            Assert.IsNotNull(bank, BankPath);
            return bank;
        }

        static IEnumerable<Cue> EventCues => Enumerable.Range(FirstEvent, LastEvent - FirstEvent + 1).Select(i => (Cue)i);

        /// <summary>
        /// Oda ve baskın müziği bağlı ve duyulur düzeyde (komuta odasında ve baskında aynı parça; hangi parça olduğu Inspector'dan seçilir).
        /// Menünün drone'u ve dünyanın uğultusu da bağlı.
        /// </summary>
        [Test]
        public void Music_IsBound_AndAudible()
        {
            var bank = Bank();
            Assert.IsNotNull(bank.gameMusic, "oda ve baskın müziği bağlı değil (oyun müziksiz kalır)");
            Assert.That(bank.gameMusicVolume, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f));
            Assert.IsNotNull(bank.drone, "menünün drone'u");
            Assert.IsNotNull(bank.grit, "dünyanın uğultusu");
        }

        /// <summary>Olay sesleri 67–88 tanımlı (sayılar asset'te saklı, adlar sabit), her birinin kısa klibi var ve bankada birer kez.</summary>
        [Test]
        public void EventCues_HaveShortClips()
        {
            var names = new[]
            {
                "EvCo2Burst", "EvCloudFade", "EvShelfRoll", "EvShelfJam", "EvGasFill", "EvGasVent", "EvGasFlash", "EvCeilingCrack",
                "EvCeilingFall", "EvLiftMotor", "EvLiftDing", "EvFreeze", "EvIce", "EvTurnstile", "EvWeldArc", "EvArmClank", "EvPhase",
                "EvDrain", "EvValveWhistle", "EvTubeLaunch", "EvTubeLand", "EvOilSlide",
            };
            CollectionAssert.AreEqual(names, EventCues.Select(c => Enum.IsDefined(typeof(Cue), c) ? c.ToString() : "(boş) " + (int)c).ToArray());
            var bank = Bank();
            foreach (var cue in EventCues)
            {
                var c = bank.Cue(cue);
                Assert.IsNotNull(c.clip, $"{(int)cue} {cue}: klip yok (olay sessiz kalır)");
                Assert.That(c.volume, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f), cue.ToString());
                // Hızlı makine modunda sesler üst üste biner: olay sesi 1,2 sn'yi geçmez
                Assert.That(c.clip.length, Is.LessThanOrEqualTo(1.2f), cue.ToString());
                var imp = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(c.clip));
                Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, imp.defaultSampleSettings.loadType, cue.ToString());
            }
            var twice = bank.cues.GroupBy(c => c.cue).Where(g => g.Count() > 1).Select(g => g.Key.ToString()).ToArray();
            Assert.IsEmpty(twice, "bir sesin iki girişi var (ikincisi hiç çalmaz)");
        }

        /// <summary>
        /// D5 = c: enum'daki her sesin klibi ve duyulur düzeyi var, kısa sesler yüklemede açılır. <see cref="AudioDirector.PlayCue"/> eksik
        /// klipte sessizce döndüğü için yeni bir <see cref="Cue"/> bankaya eklenmeden sessiz kalamaz.
        /// </summary>
        [Test]
        public void EveryCue_HasAnAudibleClip()
        {
            var bank = Bank();
            foreach (Cue cue in Enum.GetValues(typeof(Cue)))
            {
                var c = bank.Cue(cue);
                Assert.IsNotNull(c.clip, $"{(int)cue} {cue}: klip yok (ses sessiz kalır)");
                Assert.That(c.volume, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f), cue.ToString());
                var imp = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(c.clip));
                Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, imp.defaultSampleSettings.loadType, cue.ToString());
            }
        }

        /// <summary>
        /// Telsiz bandından yalnız saha sesleri geçer: baskın sesleri (31–49) ve bölge olaylarının sesleri (67–88). Kapı, telsiz
        /// (gözcünün bildirimi dahil) ve masa sesleri odada çalar. Olay sesi banda girmezse odada çalıyormuş gibi duyulurdu.
        /// </summary>
        [Test]
        public void FromField_BandsRaidAndEventCuesOnly()
        {
            var fromField = typeof(AudioDirector).GetMethod("FromField", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(fromField, "AudioDirector.FromField");
            foreach (Cue cue in Enum.GetValues(typeof(Cue)))
            {
                int n = (int)cue;
                bool expected = n >= 31 && n <= 49 || n >= FirstEvent && n <= LastEvent;
                Assert.AreEqual(expected, (bool)fromField.Invoke(null, new object[] { cue }), $"{n} {cue}");
            }
        }

        /// <summary>
        /// Bölge olayının efekti (RaidBoard3D.EventFx) her olay nesnesinde kendi sesini çalar, oyuncunun eylem seslerini
        /// (duman, EMP, dron atışı) ödünç almaz; çağrı düzeyleri Katman 8'deki eşlemeyle aynı. Yeni bir olay nesnesi sessiz
        /// eklenemez, olay seslerinin hiçbiri boşta kalmaz.
        /// </summary>
        [Test]
        public void EventFx_PlaysEachEventsOwnCue()
        {
            var expected = new Dictionary<string, (string Cue, float Volume)[]>
            {
                ["bulut"] = new[] { ("EvCo2Burst", 1f) }, ["bulut_dagil"] = new[] { ("EvCloudFade", .4f) },
                ["raf"] = new[] { ("EvShelfRoll", 1f) }, ["raf_sikisti"] = new[] { ("EvShelfJam", 1f) },
                ["gaz_dol"] = new[] { ("EvGasFill", 1f) }, ["gaz_bosal"] = new[] { ("EvGasVent", .6f) },
                ["gaz_alev"] = new[] { ("EvGasFlash", .6f) }, ["gaz_parla"] = new[] { ("EvGasFlash", 1f) },
                ["catlak"] = new[] { ("EvCeilingCrack", .8f) }, ["tavan"] = new[] { ("EvCeilingFall", 1f) }, ["toz"] = new[] { ("EvCeilingFall", .5f) },
                ["kabin_kalk"] = new[] { ("EvLiftMotor", 1f) }, ["kabin_in"] = new[] { ("EvLiftDing", 1f) }, ["kabin_bekle"] = new[] { ("EvPhase", .7f) },
                ["donma"] = new[] { ("EvFreeze", 1f) }, ["buz"] = new[] { ("EvIce", .7f) },
                ["turnike"] = new[] { ("EvTurnstile", .8f) },
                ["kaynak"] = new[] { ("EvWeldArc", .8f) }, ["kol"] = new[] { ("EvArmClank", 1f) },
                ["faz"] = new[] { ("EvPhase", .7f) },
                ["emme"] = new[] { ("EvDrain", 1f) },
                ["islik"] = new[] { ("EvValveWhistle", .8f) }, ["tup_uc"] = new[] { ("EvTubeLaunch", 1f), ("EvTubeLand", 1f) },
                // §B.9 varil: gazın parlama sesi (tutuşma yarım, patlama tam)
                ["varil_fitil"] = new[] { ("EvGasFlash", .6f) }, ["varil_patla"] = new[] { ("EvGasFlash", 1f) },
                // §B.9 döküm oluğu: kaynak arkı
                ["oluk"] = new[] { ("EvWeldArc", .8f) },
                // §B.9 kereste: tutuşma gazın parlaması (yarım), yanma tavan çöküşü
                ["kereste_tutus"] = new[] { ("EvGasFlash", .6f) }, ["kereste_yan"] = new[] { ("EvCeilingFall", .6f) },
                // §B.9 istif: vinç motoru ve konteynerin oturması; bekleyen vinç faz tıkı, sıkışan vinç rafın sıkışması
                ["istif"] = new[] { ("EvLiftMotor", .8f), ("EvArmClank", 1f) }, ["istif_bekle"] = new[] { ("EvPhase", .7f) }, ["istif_sikisti"] = new[] { ("EvShelfJam", 1f) },
                ["yag"] = new[] { ("EvOilSlide", .7f) },
                // Tesis aşama 12: Yalpa'nın yatışı (yeni ses yok)
                ["yalpa"] = new[] { ("EvShelfRoll", .8f) },
                // Mars finali: güneş fırtınası (faz tıkı; siper dışında kaynak arkı)
                ["firtina"] = new[] { ("EvPhase", 1f) }, ["firtina_vur"] = new[] { ("EvWeldArc", .6f) },
            };
            var src = File.ReadAllText(BoardSource);
            int a = src.IndexOf("IEnumerator EventFx(", StringComparison.Ordinal);
            Assert.That(a, Is.GreaterThanOrEqualTo(0), "RaidBoard3D.EventFx bulunamadı");
            // Metodun sonu: switch'ten sonraki ilk metot girintili kapanış
            var close = new Regex(@"\r?\n {8}\}\r?\n").Match(src, src.IndexOf("switch (f.Obj)", a, StringComparison.Ordinal));
            Assert.IsTrue(close.Success, "EventFx'in sonu bulunamadı");
            var body = src.Substring(a, close.Index - a);
            var cases = Regex.Matches(body, "case \"(\\w+)\":").Cast<Match>().ToArray();
            var play = new Regex(@"Sfx\.Play\(Cue\.(\w+)(?:,\s*([0-9.]+)f?)?");
            var found = new Dictionary<string, (string, float)[]>();
            for (int i = 0; i < cases.Length; i++)
            {
                int end = i + 1 < cases.Length ? cases[i + 1].Index : body.Length;
                found[cases[i].Groups[1].Value] = play.Matches(body.Substring(cases[i].Index, end - cases[i].Index)).Cast<Match>()
                    .Select(m => (m.Groups[1].Value, m.Groups[2].Success ? float.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) : 1f)).ToArray();
            }
            CollectionAssert.AreEquivalent(expected.Keys, found.Keys, "EventFx'in olay nesneleri");
            foreach (var kv in expected)
                CollectionAssert.AreEqual(kv.Value.Select(v => $"{v.Cue} {v.Volume:0.##}"), found[kv.Key].Select(v => $"{v.Item1} {v.Item2:0.##}"), kv.Key);
            var used = found.Values.SelectMany(v => v.Select(x => x.Item1)).ToHashSet();
            foreach (var cue in EventCues) Assert.IsTrue(used.Contains(cue.ToString()), $"{cue}: hiçbir olay çalmıyor");
        }

        /// <summary>
        /// Sürekli çalan kaynaklar yalnız müzik ve dünyanın uğultusu: baskının arka plan döngüleri (telsiz hışırtısı, bina uğultusu,
        /// bölge yatakları) yok. Oyunda müzik olduğu gibi çalar (filtresiz); menüde (oyun yok) yerine drone duvarın ardından.
        /// Kaynakların düzeyi sıfır kalır (Update çalışmaz), boş sahnede duyulmaz.
        /// </summary>
        [Test]
        public void Director_LoopsOnlyTheMusicAndTheGrit([Values(false, true)] bool inGame)
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            var bank = Bank();
            var go = new GameObject("SoundBankTests director") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var d = go.AddComponent<AudioDirector>();
                typeof(AudioDirector).GetField("bank", F).SetValue(d, bank);
                // Düzenleme kipinde GameController.Awake çalışmaz: yalnız "oyun var" bağını kurar
                if (inGame) typeof(AudioDirector).GetField("game", F).SetValue(d, go.AddComponent<Corrigible.Game.GameController>());
                typeof(AudioDirector).GetMethod("Awake", F).Invoke(d, null);
                var sources = go.GetComponentsInChildren<AudioSource>();
                var loops = sources.Where(s => s.loop).ToArray();
                CollectionAssert.AreEquivalent(new[] { "Music", "Grit" }, loops.Select(s => s.name).ToArray(), "sürekli çalan kaynaklar");
                var music = loops.Single(s => s.name == "Music");
                var grit = loops.Single(s => s.name == "Grit");
                Assert.AreSame(inGame ? bank.gameMusic : bank.drone, music.clip, "müzik klibi");
                Assert.AreSame(bank.grit, grit.clip);
                Assert.IsTrue(music.isPlaying && grit.isPlaying, "döngüler baştan çalar (sesleri Update açar)");
                Assert.AreEqual(0f, music.volume);
                Assert.AreEqual(0f, grit.volume);
                // Oyunda müzik olduğu gibi; menüde drone ve her yerde uğultu duvarın ardından
                Assert.AreEqual(!inGame, music.GetComponent<AudioLowPassFilter>() != null, "müzikte alçak geçiren filtre yalnız menüde");
                Assert.AreEqual(bank.pausedCutoff, grit.GetComponent<AudioLowPassFilter>().cutoffFrequency);
                Assert.IsNull(music.GetComponent<AudioHighPassFilter>(), "müzik telsiz bandından geçmez");
                // Tek seferlik seslerin kaynakları: döngüsüz, telsiz bandı takılı ama kapalı başlar
                // Telsiz konuşmasının kendi kaynağı (25 Aralık 2026): kayıt zaten telsiz sesi, süzgeçsiz
                var radio = sources.Single(s => s.name == "Radio voice");
                Assert.IsFalse(radio.loop);
                Assert.IsNull(radio.GetComponent<AudioHighPassFilter>());
                Assert.IsNull(radio.GetComponent<AudioLowPassFilter>());
                Assert.AreEqual(9, bank.raidVoices.Length, "RadioSounds klipleri");
                Assert.IsTrue(bank.raidVoices.All(c => c != null));
                var voices = sources.Where(s => !s.loop && s != radio).ToArray();
                Assert.AreEqual(10, voices.Length);
                foreach (var s in voices)
                {
                    Assert.IsFalse(s.GetComponent<AudioHighPassFilter>().enabled, s.name);
                    Assert.AreEqual(bank.radioLowCut, s.GetComponent<AudioHighPassFilter>().cutoffFrequency, s.name);
                    Assert.AreEqual(bank.radioHighCut, s.GetComponent<AudioLowPassFilter>().cutoffFrequency, s.name);
                }
            }
            finally
            {
                // Awake yansımayla çağrıldı: OnDestroy çağrılmayabilir, örnek elle bırakılır (Sfx başka testlerde ölü nesneye gitmesin)
                typeof(AudioDirector).GetProperty("Instance").SetValue(null, null);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
