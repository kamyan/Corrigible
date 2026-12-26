using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 5 · Ek5-C3 (PROMPT_rev6_ek5.md §4): parçaların durum malzemeleri. Beklenen değerler raid_tokens › <c>pieceState</c>'ten; renk ve
    /// ışıma parçanın özellik bloğunda ölçülür, ortak malzemeler değişmez. Durumu tahtanın ne zaman verdiği
    /// <see cref="Rev6Ek4RaidBoardTests"/>'te (<c>MachinePhase_RingFollowsTheTurn_TeamLooksUnplayed</c>).
    /// </summary>
    public sealed class RaidPieceStateTests
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_EmissionColor"),
            Metallic = Shader.PropertyToID("_Metallic"), Smoothness = Shader.PropertyToID("_Smoothness");
        static readonly string[] Pawns = { "tek", "emp", "ana" };

        static RaidPieceLibrary Lib => AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>("Assets/Corrigible/Settings/RaidPieceLibrary.asset");
        /// <summary>Oyundaki bütün makine türleri (imza makineleri ve Mars'ın İtki dronu dahil).</summary>
        static string[] Machines => Baskin.UnitTypes.Values.Where(t => t.Side == 'e').Select(t => t.Id).ToArray();

        static float Tok(string key) { Assert.IsTrue(RaidTheme.Active.TryNumber("pieceState." + key, out var v), key); return v; }
        static Color TokColor(string key) { Assert.IsTrue(RaidTheme.Active.TryGet("pieceState." + key, out var c), key); return c; }

        static void Near(Color want, Color got, string what)
        {
            for (int i = 0; i < 3; i++) Assert.AreEqual(want[i], got[i], 0.5f / 255, what + " " + "RGB"[i]);
        }

        static void Near(Vector3 want, Vector3 got, string what)
        {
            for (int i = 0; i < 3; i++) Assert.AreEqual(want[i], got[i], 1e-4f, what + " " + "RGB"[i]);
        }

        static Vector3 Glow(float k) { var c = TokColor("machine.glow").linear * k; return new Vector3(c.r, c.g, c.b); }

        /// <summary>Alt ağın çizilen değerleri: blokta yazılı olan, yoksa malzemeninki.</summary>
        static (Color color, Vector3 emission, float metallic, float smoothness) Drawn(RaidPieceState.Part p)
        {
            var b = new MaterialPropertyBlock(); p.renderer.GetPropertyBlock(b, p.index); var m = p.renderer.sharedMaterials[p.index];
            return (b.HasProperty(BaseColor) ? b.GetColor(BaseColor) : m.GetColor(BaseColor),
                b.HasProperty(Emission) ? (Vector3)b.GetVector(Emission) : m.IsKeywordEnabled("_EMISSION") ? (Vector3)(Vector4)m.GetColor(Emission) : Vector3.zero,
                b.HasProperty(Metallic) ? b.GetFloat(Metallic) : m.GetFloat(Metallic), b.HasProperty(Smoothness) ? b.GetFloat(Smoothness) : m.GetFloat(Smoothness));
        }

        static void WithPiece(string type, Action<RaidPiece> body)
        {
            var piece = Object.Instantiate(Lib.Unit(type));
            try { piece.SetStateStyle(Lib.pieceState); body(piece); }
            finally { Object.DestroyImmediate(piece.gameObject); }
        }

        [Test]
        public void Library_StateStyle_MatchesTokens()
        {
            var s = Lib.pieceState;
            Assert.IsTrue(s.Ready);
            Near(TokColor("machine.ring"), s.machineRing, "halka"); Near(TokColor("machine.glow"), s.machineGlow, "halka ışıması");
            Near(TokColor("machine.done"), s.machineDone, "oynamış halka");
            Near(TokColor("pawn.doneFront"), s.pawnDoneFront, "oynamış ön yüz"); Near(TokColor("pawn.turnedFront"), s.pawnTurnedFront, "taraf değiştirenin ceketi"); Near(TokColor("pawn.doneBand"), s.pawnDoneBand, "oynamış bant");
            Assert.AreEqual(new[] { Tok("machine.normal"), Tok("machine.active"), Tok("machine.doneSmoothness"), Tok("pawn.doneBandMetallic"), Tok("pawn.doneBandSmoothness") },
                new[] { s.machineNormal, s.machineActive, s.machineDoneSmoothness, s.pawnDoneBandMetallic, s.pawnDoneBandSmoothness });
            // Tasarımın sayıları (PROMPT §4): #6A120C, #FF2A18 × 1,4 / × 2,6, #3E1310; #4D5558; ön yüz 25 Aralık 2026'da figürün ceketine göre #5F7F72 → #6A8D7E
            CollectionAssert.AreEqual(new[] { "6A120C", "FF2A18", "3E1310", "6A8D7E", "4D5558" },
                new[] { s.machineRing, s.machineGlow, s.machineDone, s.pawnDoneFront, s.pawnDoneBand }.Select(ColorUtility.ToHtmlStringRGB));
            Assert.AreEqual((1.4f, 2.6f), (s.machineNormal, s.machineActive));
            // Telsiz istasyonunun lambaları (SonSalter_TelsizIstasyonu PROMPT §2): yanık #0F5A38, ışıma #3DFFA0 × 1,5; sönük #1B2422
            Near(TokColor("station.lampOn"), s.stationLampOn, "yanık lamba"); Near(TokColor("station.lampGlow"), s.stationLampGlow, "lamba ışıması");
            Near(TokColor("station.lampOff"), s.stationLampOff, "sönük lamba"); Assert.AreEqual(Tok("station.lampGlowK"), s.stationLampGlowK);
            CollectionAssert.AreEqual(new[] { "0F5A38", "3DFFA0", "1B2422" }, new[] { s.stationLampOn, s.stationLampGlow, s.stationLampOff }.Select(ColorUtility.ToHtmlStringRGB));
            Assert.AreEqual(1.5f, s.stationLampGlowK);
        }

        /// <summary>Her makinede (ayrı modelli on dört tür ve ailesinin parçasını kullananlar) tek halka; normal × 1,4, sırada × 2,6, oynadı sönük.
        /// Eski tabanlı imza makinelerinin bir bölümünün malzemesi × 1,6'dır; blok onları da × 1,4'e getirir (Ek5-S21).</summary>
        [Test]
        public void PieceState_RingEmission_Normal14_Active26_DoneDim()
        {
            var machines = Machines; Assert.GreaterOrEqual(machines.Length, 14);
            foreach (var type in machines) WithPiece(type, piece =>
            {
                var state = piece.State; Assert.IsNotNull(state, type); Assert.IsTrue(state.Machine, type);
                Assert.IsNotNull(state.Ring.renderer, type + " halka"); Assert.IsNull(state.Front.renderer, type); Assert.IsNull(state.Band.renderer, type);
                var material = state.Ring.renderer.sharedMaterials[state.Ring.index];
                Assert.IsTrue(material.IsKeywordEnabled("_EMISSION"), type + ": halka ışıyan malzemede");
                var before = (material.GetColor(BaseColor), material.GetColor(Emission), material.GetFloat(Smoothness));
                var others = piece.GetComponentsInChildren<MeshRenderer>(true).Where(r => r != state.Ring.renderer).ToList();

                void Lit(float k, string what)
                {
                    var d = Drawn(state.Ring);
                    Near(TokColor("machine.ring"), d.color, type + " " + what + " renk"); Near(Glow(k), d.emission, type + " " + what + " ışıma");
                    Assert.AreEqual(material.GetFloat(Smoothness), d.smoothness, 1e-4f, type + " " + what);
                }
                Lit(Tok("machine.normal"), "normal");
                piece.SetMachineTurn(RaidPieceState.Turn.Active); Lit(Tok("machine.active"), "sırada");
                piece.SetMachineTurn(RaidPieceState.Turn.Done);
                var done = Drawn(state.Ring);
                Near(TokColor("machine.done"), done.color, type + " oynadı renk"); Near(Vector3.zero, done.emission, type + " oynadı ışıma");
                Assert.AreEqual(Tok("machine.doneSmoothness"), done.smoothness, 1e-4f, type + " oynadı");
                piece.SetMachineTurn(RaidPieceState.Turn.Waiting); Lit(Tok("machine.normal"), "yeniden normal");

                Assert.AreEqual(before, (material.GetColor(BaseColor), material.GetColor(Emission), material.GetFloat(Smoothness)), type + ": ortak malzeme değişmez");
                Assert.IsTrue(others.All(r => !r.HasPropertyBlock()), type + ": öteki renderer'lara blok yazılmaz");
            });
        }

        /// <summary>Oynamış piyon: ön yüz, bant ve halka grileşir; harf dönmez, ✓ yok (tasarımın R03'ü). Geri alınca ve düşünce kendi rengi.</summary>
        [Test]
        public void PieceState_PlayedPawn_FrontBandRingGrey_LetterKeepsFacing()
        {
            foreach (var type in Pawns) WithPiece(type, piece =>
            {
                var state = piece.State; Assert.IsNotNull(state, type); Assert.IsFalse(state.Machine, type);
                var parts = new[] { state.Front, state.Band, state.Ring };
                Assert.IsTrue(parts.All(p => p.renderer != null && p.renderer.enabled && p.renderer.gameObject.activeInHierarchy), type + ": görünen halka, ön yüz ve bant");
                Assert.AreEqual(3, parts.Select(p => (p.renderer, p.index)).Distinct().Count(), type);
                var letter = piece.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Letter"); var rest = letter.localRotation;
                Assert.IsTrue(state.Front.renderer.transform.IsChildOf(letter), type + ": ön yüz dönen harfin kopyasında");

                void Own(string what)
                {
                    foreach (var p in parts)
                    {
                        var m = p.renderer.sharedMaterials[p.index]; var d = Drawn(p);
                        Near(m.GetColor(BaseColor), d.color, type + " " + what); Near((Vector4)m.GetColor(Emission), d.emission, type + " " + what + " ışıma");
                        Assert.AreEqual((m.GetFloat(Metallic), m.GetFloat(Smoothness)), (d.metallic, d.smoothness), type + " " + what);
                    }
                }
                Own("oynamadı");
                piece.SetSpent(true);
                var front = Drawn(state.Front);
                Near(TokColor("pawn.doneFront"), front.color, type + " ön yüz"); Near(Vector3.zero, front.emission, type + " ön yüz ışıma");
                var fm = state.Front.renderer.sharedMaterials[state.Front.index];
                Assert.AreEqual((fm.GetFloat(Metallic), fm.GetFloat(Smoothness)), (front.metallic, front.smoothness), type + " ön yüzün parlaklığı aynı");
                foreach (var p in new[] { state.Band, state.Ring })
                {
                    var d = Drawn(p);
                    Near(TokColor("pawn.doneBand"), d.color, type + " bant / halka"); Near(Vector3.zero, d.emission, type + " bant / halka ışıma");
                    Assert.AreEqual((Tok("pawn.doneBandMetallic"), Tok("pawn.doneBandSmoothness")), (d.metallic, d.smoothness), type);
                }
                Assert.AreEqual(0, Quaternion.Angle(rest, letter.localRotation), .01f, type + ": harf dönmez");
                Assert.IsFalse(new SerializedObject(piece).FindProperty("standee").boolValue, type);
                Assert.IsNull(new SerializedObject(piece).FindProperty("spentMark").objectReferenceValue, type + ": ✓ yok");
                piece.SetDown(true); Own("düştü"); piece.SetDown(false);
                piece.SetSpent(false); Own("yeniden oynamadı");
            });
        }

        /// <summary>Köpeğin halkası piyonunkiyle aynı malzeme: oynayınca o da söner (Ek5-V112). Ön yüzü yeleğidir (25 Aralık 2026), bandı yok.</summary>
        [Test]
        public void PieceState_Dog_RingGreysWithTheTeam()
        {
            WithPiece("kopek", piece =>
            {
                var state = piece.State; Assert.IsFalse(state.Machine); Assert.IsNotNull(state.Front.renderer); Assert.IsNull(state.Band.renderer);
                piece.SetSpent(true); var d = Drawn(state.Ring);
                Near(TokColor("pawn.doneBand"), d.color, "halka"); Near(Vector3.zero, d.emission, "ışıma");
                Near(TokColor("pawn.doneFront"), Drawn(state.Front).color, "yelek");
            });
        }

        /// <summary>Bloğa yazılan ışıma malzemenin doğrusal değeridir (Ek4-V220): boyanan parçanın gözü ve halkası bloksuz hâliyle aynı parlar.</summary>
        [Test]
        public void Paint_KeepsEveryMaterialsOwnEmission()
        {
            foreach (var type in Machines.Concat(Pawns).Append("kopek")) WithPiece(type, piece =>
            {
                piece.SetSpent(true); piece.SetSpent(false);
                var own = new List<string>(); int lit = 0;
                foreach (var r in piece.GetComponentsInChildren<MeshRenderer>(true))
                    for (int i = 0; i < r.sharedMaterials.Length; i++)
                    {
                        var m = r.sharedMaterials[i];
                        if (!m.IsKeywordEnabled("_EMISSION") || piece.State.Owns(r, i)) continue;
                        lit++;
                        var b = new MaterialPropertyBlock(); r.GetPropertyBlock(b, i);
                        if (b.HasProperty(Emission) && Vector3.Distance(b.GetVector(Emission), (Vector4)m.GetColor(Emission)) > 1e-4f) own.Add(r.name + "[" + i + "] " + m.name + " " + b.GetVector(Emission));
                    }
                if (piece.State.Machine) Assert.Greater(lit, 0, type + ": ışıyan göz");
                Assert.IsEmpty(own, type + ": " + string.Join(", ", own));
            });
        }
    }
}
