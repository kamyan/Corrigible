using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 4 · E2 adım 4a (K17): post sonrası dünya katmanı. Sayaç plakaları tasarımın parlaklığına (L* 81–92) ancak son işlemden (Neutral ton
    /// eşleme: ışıksız yüzey sRGB 208'de kalır; bloom) sonra çizilerek ulaşır: kullanıcı katmanı 8 "PostWorld"; oda renderer'ı
    /// <c>PC_Renderer_Oda</c> (PC_RPAsset listesinde indeks 2; PC_Renderer'ın kopyası + RenderObjects "Rev6 PostWorld": After Rendering Post
    /// Processing, Transparent, yalnız PostWorld, derinlik testi LessEqual ve yazmaz, malzeme ezilmez); oda renderer'ının opak ve saydam maskeleri
    /// PostWorld'ü dışlar; DeskGame Main Camera bu renderer'da (2). Öbür renderer'ların maskelerine dokunulmaz (PC_Renderer bütün
    /// katmanları çizer; "öbürlerinde çizilmez" savı Giris'in ve Baskin'in renderer'larını değiştirmeyi gerektirirdi): bunun yerine Giris'te
    /// ve Baskin'de 8. katmanda nesne yok, DeskGame'de PostWorld yalnız sayaç plakalarında (sayaç rayından beri beş) ve çocuklarında, 7. adımdan (K45) beri ayrıca
    /// masadaki devir fişinin yüz tuvalinde (kâğıt Image'ı ve yazılar; <c>shiftClose.slip.postWorld</c>, <see cref="SlipPostWorldPaper"/>),
    /// EVRAK dik levhasında (Levha + TXT_Levha; <c>materials.room.e2.evrakLevhaPw</c>) ve E3 3b'den beri İFŞA'nın altı kesik kenarında
    /// (<c>ExposurePanel.alarmRims</c>; <c>materials.room.e3.ifsaHalka</c>). Mobile_RPAsset'e dokunulmadı
    /// (E1'deki gibi; orada oda renderer'ı yok). Derinlik testi LessEqual (plan 4a.2; ön deneme: önündeki küp örttü, MSAA 4× ile uyarı yok):
    /// önlerinden geçen dünya nesnesi (vardiya fişinin uçuşu, <c>ShiftClosePlayTests.Slip_Returning_InFrontOfCounterPlates_HidesThem</c>)
    /// plakaları örter. Plakalar rafın eğik yüzüne yaslı (<c>Rev6Ek4RoomLayoutTests.Scene_Step4_CounterPlatesOnK1</c>); sayaç rayından
    /// (22 Aralık 2026) beri EN plakası da tek satır ve pencereleri örtmez (önce 40 px'lik EN kutusu <c>enLiftM</c> öne kalkıyordu). Adım 4'teki
    /// Always (plakalar önlerinden geçen fişin üstüne çiziliyordu) düzeltmede kalktı.
    /// </summary>
    public sealed class Rev6Ek4RoomTests
    {
        const string DeskScene = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string GirisScene = "Assets/Corrigible/Desk/Scenes/Giris.unity";
        const string RaidScene = "Assets/Corrigible/Scenes/Baskin.unity";
        const string RoomRendererPath = "Assets/Settings/PC_Renderer_Oda.asset";
        /// <summary>Ek 4 · E4 3d: K9 pozunun renderer'ı (oda renderer'ının kopyası, yalnız SSAO farklı; PostWorld geçişi aynı).</summary>
        const string RoomK9RendererPath = "Assets/Settings/PC_Renderer_Oda_K9.asset";
        const string MobilePipelinePath = "Assets/Settings/Mobile_RPAsset.asset";
        const string FeatureName = "Rev6 PostWorld";
        const int PostWorld = 8;

        [Test]
        public void PostWorld_LayerOnlyInRoomRenderer()
        {
            Assert.AreEqual(PostWorld, LayerMask.NameToLayer("PostWorld"), "TagManager: kullanıcı katmanı 8 PostWorld");
            var renderers = Rev6Ek4Assets.PipelineRenderers();
            var room = renderers.SingleOrDefault(r => AssetDatabase.GetAssetPath(r) == RoomRendererPath) as UniversalRendererData;
            Assert.IsNotNull(room, RoomRendererPath + " PC_RPAsset listesinde");
            Assert.AreEqual(2, renderers.IndexOf(room), "oda renderer'ı indeks 2");
            const int all = ~0, withoutPostWorld = ~(1 << PostWorld);
            foreach (var data in renderers)
            {
                string at = AssetDatabase.GetAssetPath(data);
                var postWorld = data.rendererFeatures.OfType<RenderObjects>()
                    .Where(f => f != null && (f.settings.filterSettings.LayerMask.value & (1 << PostWorld)) != 0).ToList();
                var u = data as UniversalRendererData;
                Assert.IsNotNull(u, at);
                if (data == room || at == RoomK9RendererPath)
                {
                    Assert.AreEqual(1, postWorld.Count, at + ": tek PostWorld geçişi");
                    Assert.AreEqual(withoutPostWorld, u.opaqueLayerMask.value, at + ": opak maske PostWorld'ü dışlar");
                    Assert.AreEqual(withoutPostWorld, u.transparentLayerMask.value, at + ": saydam maske PostWorld'ü dışlar");
                }
                else
                {
                    Assert.IsEmpty(postWorld, at + ": PostWorld geçişi yalnız oda renderer'ında (ve K9 kopyasında)");
                    Assert.AreEqual(all, u.opaqueLayerMask.value, at + ": opak maskesine dokunulmadı");
                    Assert.AreEqual(all, u.transparentLayerMask.value, at + ": saydam maskesine dokunulmadı");
                }
            }
            var f = room.rendererFeatures.OfType<RenderObjects>().Single(x => x != null && x.name == FeatureName);
            var s = f.settings;
            Assert.IsTrue(f.isActive, FeatureName + " açık");
            Assert.AreEqual(RenderPassEvent.AfterRenderingPostProcessing, s.Event, "son işlemden sonra");
            Assert.AreEqual(RenderQueueType.Transparent, s.filterSettings.RenderQueueType, "saydam kuyruk (dünya tuvali)");
            Assert.AreEqual(1 << PostWorld, s.filterSettings.LayerMask.value, "yalnız PostWorld");
            Assert.IsTrue(s.filterSettings.PassNames == null || s.filterSettings.PassNames.Length == 0, "varsayılan geçişler (SRPDefaultUnlit, UniversalForward)");
            Assert.AreEqual(RenderObjects.RenderObjectsSettings.OverrideMaterialMode.None, s.overrideMode, "malzeme ezilmez");
            Assert.IsTrue(s.overrideDepthState, "derinlik durumu geçişte");
            Assert.AreEqual(CompareFunction.LessEqual, s.depthCompareFunction, "derinlik testli (plan 4a.2): önünden geçen dünya nesnesi plakayı örter");
            Assert.IsFalse(s.enableWrite, "derinliğe yazmaz");
            Assert.IsFalse(s.stencilSettings.overrideStencilState, "şablon yok");
            Assert.IsFalse(s.cameraSettings.overrideCamera, "kamera ezilmez");
            var so = new SerializedObject(room);
            Assert.AreEqual(so.FindProperty("m_RendererFeatures").arraySize, so.FindProperty("m_RendererFeatureMap").arraySize, "özellik listesi ve kimlik haritası aynı boyda");

            var mobile = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MobilePipelinePath);
            if (mobile != null)
            {
                var list = new SerializedObject(mobile).FindProperty("m_RendererDataList");
                for (int i = 0; i < list.arraySize; i++)
                    Assert.AreNotSame(room, list.GetArrayElementAtIndex(i).objectReferenceValue, "Mobile_RPAsset'e dokunulmadı");
            }

            foreach (var (path, isDesk) in new[] { (GirisScene, false), (RaidScene, false), (DeskScene, true) })
            {
                var existing = SceneManager.GetSceneByPath(path);
                if (existing.IsValid() && existing.isLoaded) Assert.Ignore("Sahne doğrulaması boş sahne açıkken çalıştırılmalı: " + path);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var onLayer = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                        .Where(t => t.gameObject.layer == PostWorld).Select(t => t.gameObject).ToList();
                    if (!isDesk)
                    {
                        Assert.IsEmpty(onLayer, path + ": 8. katmanda nesne yok (" + string.Join(", ", onLayer.Take(5).Select(g => g.name)) + ")");
                        continue;
                    }
                    var cams = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).ToList();
                    Assert.AreEqual(1, cams.Count, path + ": tek kamera");
                    var data = cams[0].GetComponent<UniversalAdditionalCameraData>();
                    Assert.AreEqual(2, new SerializedObject(data).FindProperty("m_RendererIndex").intValue, "DeskGame Main Camera oda renderer'ında (2)");
                    var bank = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CounterBank>(true)).Single();
                    var plates = new HashSet<GameObject>();
                    for (int i = 0; i < bank.PlateCount; i++)
                        foreach (var t in bank.Plate((CounterBank.Slot)i).GetComponentsInChildren<Transform>(true)) plates.Add(t.gameObject);
                    Assert.AreEqual(5, bank.PlateCount, "beş plaka (sayaç rayı: FON kalktı)");
                    Assert.AreEqual(bank.PlateCount * 10, plates.Count, "beş plaka × (kök + gölge, dolgu, dört çerçeve, iki vida, yazı)");
                    // 7. adım (K45): masadaki fişin yüz tuvali (bütün alt ağacı) ve EVRAK dik levhası
                    var siginak = scene.GetRootGameObjects().Single(g => g.name == "SiginakRoom").transform;
                    var face = siginak.Find("Desk/Physical receipt/HandoverSlipView/Face");
                    Assert.IsNotNull(face, "masadaki fişin yüz tuvali");
                    var slip = face.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject).ToList();
                    Assert.IsNotNull(face.Find("Kâğıt (PostWorld)"), "fişin PostWorld kâğıdı");
                    var sign = siginak.Find("Desk/Paper tray/EVRAK levhası");
                    var allowed = new HashSet<GameObject>(plates);
                    allowed.UnionWith(slip);
                    allowed.Add(sign.Find("Levha").gameObject);
                    allowed.Add(sign.Find("TXT_Levha").gameObject);
                    // Ek 4 · E3 3b (Q14): İFŞA hücrelerinin altı kesik kırmızı kenarı (ışıksız, renk tokenın değeri)
                    var exposure = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ExposurePanel>(true)).Single();
                    Assert.AreEqual(6, exposure.AlarmRimCount, "İFŞA'nın altı kesik kenarı");
                    for (int i = 0; i < exposure.AlarmRimCount; i++) allowed.Add(exposure.AlarmRim(i).gameObject);
                    // Ek 4 · E3 4c (cevap Q3): harita tuvali, ön fiş ve yaralı etiketi (alt ağaçlarıyla), seçim halkası ve taşıma gölgesi
                    var mount = siginak.Find("Desk/MapMount");
                    foreach (var sub in new[] { "SadeMapCanvas", "Front slip", "Team figure/Injured tag" })
                        foreach (var t in mount.Find(sub).GetComponentsInChildren<Transform>(true)) allowed.Add(t.gameObject);
                    allowed.Add(mount.Find("Team figure/Select ring").gameObject);
                    allowed.Add(mount.Find("Team figure/Carry shadow").gameObject);
                    CollectionAssert.AreEquivalent(allowed, onLayer,
                        "PostWorld yalnız beş sayaç plakası, masadaki fişin yüzü, EVRAK levhası (çocuklarıyla), İFŞA'nın altı kesik kenarı ve harita kâğıdı (tuval, ön fiş, yaralı etiketi, halka, gölge)");
                }
                finally { EditorSceneManager.CloseScene(scene, true); }
            }
        }

        const string Radial = "motion.entrance.m3.radial";

        /// <summary>Token duraklarının α(r)'sı (testin kendi hesabı; OpeningSequence'in yolundan bağımsız).</summary>
        static float ExpectedAlpha(SiginakTheme t, float r)
        {
            float r0 = t.Number(Radial + ".r0Px", float.NaN), r1 = t.Number(Radial + ".r1Px", float.NaN);
            float s = Mathf.Clamp01((r - r0) / (r1 - r0));
            var stops = new List<Vector2>();
            for (int i = 0; t.TryNumber(Radial + ".stops[" + i + "][0]", out var si); i++) stops.Add(new Vector2(si, t.Number(Radial + ".stops[" + i + "][1]", float.NaN)));
            if (s <= stops[0].x) return stops[0].y;
            for (int i = 1; i < stops.Count; i++)
                if (s <= stops[i].x) return Mathf.Lerp(stops[i - 1].y, stops[i].y, (s - stops[i - 1].x) / (stops[i].x - stops[i - 1].x));
            return stops[stops.Count - 1].y;
        }

        /// <summary>
        /// Ek 4 · E2 8a (K5, K6; tasarımın M3 panosu, panel 4 = K1 × (1 − α(r)), m3.js:29): radyal örtünün tokenı ve dokusu. Token
        /// <c>motion.entrance.m3.radial</c> merkez (0,6; 0,5), r 134 → 1306 px, duraklar 0 → 0 · 0,55 → 0,35 · 1 → 0,82; sönüş
        /// <c>radialFadeS</c> 0,6 (S-E2-11). Doku (texPx 512 × 288, ekrana gerilir): her texelin alfası a, doğrusal karışımın karşılığı;
        /// α = 1 − (1 − a)^(1/linearK) texel merkezinin 1920 × 1080'deki uzaklığında token duraklarına ± 0,01. Merkez çevresi (r ≤ r0) 0;
        /// ekranın en uzak köşesi r ≈ 1272 (r1'in içinde), α 0,79 (son durak 0,82 ekranda yok). E1 K37 zamanlaması değişmedi (deskLampAtS 1,2, returnS 0,6).
        /// </summary>
        [Test]
        public void M3_RadialShade_TokensAndTextureProfile()
        {
            var t = SiginakTheme.Active;
            Assert.AreEqual(0.6f, t.Number(Radial + ".center[0]", -1), 1e-5f);
            Assert.AreEqual(0.5f, t.Number(Radial + ".center[1]", -1), 1e-5f);
            Assert.AreEqual(134, t.Number(Radial + ".r0Px", -1), 1e-4f, "panelin 60 px'i tam karede");
            Assert.AreEqual(1306, t.Number(Radial + ".r1Px", -1), 1e-4f, "0,68 W");
            CollectionAssert.AreEqual(new[] { 0f, 0f, .55f, .35f, 1f, .82f },
                Enumerable.Range(0, 3).SelectMany(i => new[] { t.Number(Radial + ".stops[" + i + "][0]", -1), t.Number(Radial + ".stops[" + i + "][1]", -1) }).ToArray());
            Assert.IsFalse(t.TryNumber(Radial + ".stops[3][0]", out _), "üç durak");
            Assert.AreEqual(0.6f, t.Number("motion.entrance.m3.radialFadeS", -1), 1e-5f, "S-E2-11 varsayılanı");
            Assert.AreEqual(1.2f, t.Number("motion.entrance.m3.deskLampAtS", -1), 1e-5f, "E1 K37 değişmez");
            Assert.AreEqual(0.6f, t.Number("motion.opening.returnS", -1), 1e-5f, "E1 K37 değişmez");

            var tex = OpeningSequence.BuildRadialTexture(t, true);
            try
            {
                Assert.IsNotNull(tex);
                Assert.AreEqual((int)t.Number(Radial + ".texPx[0]", -1), tex.width);
                Assert.AreEqual((int)t.Number(Radial + ".texPx[1]", -1), tex.height);
                Assert.AreEqual(512, tex.width); Assert.AreEqual(288, tex.height);
                Assert.AreEqual(TextureWrapMode.Clamp, tex.wrapMode);
                float k = t.Number(Radial + ".linearK", -1), cx = .6f * 1920, cy = .5f * 1080;
                Assert.AreEqual(1.8f, k, 1e-5f, "linearK: bant oranlarına uydurulmuş (8a; 2,2 kuramı dış bantları fazla karartıyordu)");
                var px = tex.GetPixels32();
                float worst = 0, rWorst = 0, center = 1, corner = 0;
                for (int j = 0; j < tex.height; j++)
                    for (int i = 0; i < tex.width; i++)
                    {
                        var c = px[j * tex.width + i];
                        Assert.IsTrue(c.r == 255 && c.g == 255 && c.b == 255, "rengi Image verir (doku beyaz)");
                        float x = (i + .5f) / tex.width * 1920, y = 1080 - (j + .5f) / tex.height * 1080;
                        float r = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                        float alpha = 1 - Mathf.Pow(1 - c.a / 255f, 1 / k);
                        float d = Mathf.Abs(alpha - ExpectedAlpha(t, r));
                        if (d > worst) { worst = d; rWorst = r; }
                        if (r <= 134) center = Mathf.Min(center, 1 - alpha);
                        if (i == 0 && j == 0) corner = alpha;
                    }
                Assert.LessOrEqual(worst, 0.01f, $"doku α(r) token duraklarına ± 0,01 (en kötü {worst:0.0000}, r {rWorst:0})");
                Assert.AreEqual(1, center, 1e-4f, "r ≤ r0: örtü yok");
                Assert.AreEqual(0.79f, corner, 0.01f, "sol alt köşe (r ≈ 1272 < r1): α 0,79 (isik_renk §5'in (0, 0) probu)");
                foreach (var (s, a) in new[] { (0f, 0f), (.55f, .35f), (1f, .82f) })
                    Assert.AreEqual(a, OpeningSequence.RadialAlphaAt(t, 134 + s * (1306 - 134)), 1e-4f, "durak " + s);
            }
            finally { if (tex != null) Object.DestroyImmediate(tex); }
        }

        /// <summary>
        /// Ek 4 · E2 8a: radyal örtü yalnız menüden gelen kısa dönüşte (<c>Play(…, shortReturn: true, deskLampAt &gt; 0)</c>) açılır, tam ve
        /// ışın almaz; menüsüz kayıttan devamda (deskAt 0), yeni harekâtın açılışında, Stop'ta ve atlanınca (Skip: ışık son hâlinde) kapalı.
        /// Zaman çizelgesi belirlenimci saatle <see cref="M3_Timeline_DeterministicClock"/>'ta, gerçek geçişte PlayMode'da
        /// (EntrancePlayTests.M3Sequence) sınanır.
        /// </summary>
        [Test]
        public void M3_RadialShade_OnlyInTheMenuReturn()
        {
            var go = new GameObject("Opening");
            var blackGo = new GameObject("Black", typeof(RectTransform), typeof(Image));
            var radialGo = new GameObject("Radial", typeof(RectTransform), typeof(Image));
            var radial = radialGo.GetComponent<Image>();
            radial.color = Color.black;
            radial.raycastTarget = false;
            radialGo.SetActive(false);
            try
            {
                var seq = go.AddComponent<OpeningSequence>();
                seq.Configure(blackGo.GetComponent<Image>(), null, radial);
                float A() => radial.gameObject.activeSelf ? radial.color.a : 0;
                seq.Play((c, s) => { }, true, 0.2f);
                Assert.IsTrue(radialGo.activeSelf, "menüden dönüş: örtü açık");
                Assert.AreEqual(1, A(), 1e-4f, "tam");
                Assert.IsNotNull(radial.sprite, "doku çalışma anında üretildi");
                var sprite = radial.sprite;
                seq.Skip();
                Assert.AreEqual(0, A(), "atlanınca ışık son hâlinde, örtü yok");
                seq.Play((c, s) => { }, true, 0.2f);
                Assert.AreEqual(1, A(), 1e-4f);
                Assert.AreSame(sprite, radial.sprite, "doku bir kez üretilir");
                seq.Stop();
                Assert.AreEqual(0, A(), "Stop: örtü yok");
                seq.Play((c, s) => { }, true, 0);
                Assert.AreEqual(0, A(), "menüsüz kayıttan devam (deskAt 0): örtü yok");
                seq.Play((c, s) => { });
                Assert.AreEqual(0, A(), "yeni harekâtın açılışı: örtü yok");
                seq.Stop();
                Object.DestroyImmediate(sprite.texture);
                Object.DestroyImmediate(sprite);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(blackGo); Object.DestroyImmediate(radialGo); }
        }

        /// <summary>
        /// Oturma (menüden girişte donma düzeltmesi, 23 Aralık 2026): <c>settle</c> ile açılışın saati kareler düzene girince başlar. O ana dek
        /// ışık sönük, siyah tam, radyal örtü tam; başlangıç bildirimi bir kez, saat başlarken (oturma yoksa hemen; durunca ya da atlanınca da).
        /// EditMode'da unscaledTime ve frameCount sabit: saat her Update'ten önce 10 sn geriye alınır (oturma tutmasaydı ipuçları ve son gelirdi),
        /// Play'in karesi alanla geçilir (kareler sayılsın), en çok bekleme <c>settleFrom</c> geriye alınarak sınanır.
        /// </summary>
        [Test]
        public void Opening_Settle_HoldsTheClockUntilFramesAreShort()
        {
            Assert.IsFalse(OpeningSequence.SettleDone(OpeningSequence.SettleMinFrames - 1, 99, 0.2f), "en az kare");
            Assert.IsFalse(OpeningSequence.SettleDone(20, OpeningSequence.SettleSmoothFrames - 1, 0.5f), "son kareler kısa değil");
            Assert.IsTrue(OpeningSequence.SettleDone(OpeningSequence.SettleMinFrames, OpeningSequence.SettleSmoothFrames, 0.2f), "oturdu");
            Assert.IsTrue(OpeningSequence.SettleDone(1, 0, OpeningSequence.SettleMaxS), "en çok bekleme");
            Assert.LessOrEqual(OpeningSequence.SettleMaxS, 1.5f, "oturma en çok 1,5 sn");

            const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
            var update = typeof(OpeningSequence).GetMethod("Update", Private);
            var fStarted = typeof(OpeningSequence).GetField("startedAt", Private);
            var fPlayFrame = typeof(OpeningSequence).GetField("settlePlayFrame", Private);
            var fFrom = typeof(OpeningSequence).GetField("settleFrom", Private);
            Assert.IsTrue(update != null && fStarted != null && fPlayFrame != null && fFrom != null, "oturmanın alanları");
            var go = new GameObject("Opening");
            var blackGo = new GameObject("Black", typeof(RectTransform), typeof(Image));
            var radialGo = new GameObject("Radial", typeof(RectTransform), typeof(Image));
            var radial = radialGo.GetComponent<Image>();
            radial.color = Color.black;
            radialGo.SetActive(false);
            var black = blackGo.GetComponent<Image>();
            try
            {
                var seq = go.AddComponent<OpeningSequence>();
                seq.Configure(black, null, radial);
                int started = 0;
                var cues = new List<OpeningSequence.Cue>();
                seq.Play((c, s) => cues.Add(c), true, 0.2f, true, () => started++);
                Assert.IsTrue(seq.Playing && seq.Settling, "oturma bekliyor");
                Assert.AreEqual(0, started, "saat başlamadı");
                update.Invoke(seq, null);
                Assert.IsTrue(seq.Settling, "Play'in karesi sayılmaz");
                fPlayFrame.SetValue(seq, Time.frameCount - 1);
                int n = 0;
                while (seq.Settling && n < 1000)
                {
                    fStarted.SetValue(seq, Time.unscaledTime - 10);
                    update.Invoke(seq, null);
                    n++;
                    if (!seq.Settling) break;
                    Assert.IsTrue(seq.Playing, "oturmada açılış sürer");
                    Assert.AreEqual(1, black.color.a, 1e-4f, "oturmada siyah tam");
                    Assert.AreEqual(1, radial.color.a, 1e-4f, "oturmada radyal örtü tam");
                    Assert.AreEqual(0, cues.Count, "oturmada ipucu yok (saat tutuldu)");
                }
                Assert.IsFalse(seq.Settling, "oturdu");
                Assert.AreEqual(OpeningSequence.SettleMinFrames, n, "en az kare beklendi (EditMode'da kareler kısa)");
                Assert.AreEqual(1, started, "başlangıç bir kez bildirildi");
                Assert.AreEqual(Time.unscaledTime, (float)fStarted.GetValue(seq), 1e-5f, "saat oturunca baştan başlar");
                Assert.AreEqual(0, cues.Count, "oturduğu karede ipucu yok");
                Assert.IsTrue(seq.Playing);
                update.Invoke(seq, null);
                Assert.AreEqual(1, started);

                // En çok bekleme: kare sayılmasa da SettleMaxS dolunca saat başlar
                started = 0;
                seq.Play((c, s) => { }, true, 0.2f, true, () => started++);
                update.Invoke(seq, null);
                Assert.IsTrue(seq.Settling);
                fFrom.SetValue(seq, Time.unscaledTime - OpeningSequence.SettleMaxS);
                update.Invoke(seq, null);
                Assert.IsFalse(seq.Settling, "en çok bekleme doldu");
                Assert.AreEqual(1, started);

                // Oturma sürerken durunca da atlanınca da bildirim bir kez gelir (örtü tutulu kalmaz)
                started = 0;
                seq.Play((c, s) => { }, true, 0.2f, true, () => started++);
                seq.Stop();
                Assert.AreEqual(1, started, "Stop: bildirildi");
                Assert.IsFalse(seq.Settling);
                started = 0;
                seq.Play((c, s) => { }, true, 0.2f, true, () => started++);
                seq.Skip();
                Assert.AreEqual(1, started, "Skip: bildirildi");
                // Oturmasız oynatmada saat hemen başlar
                started = 0;
                seq.Play((c, s) => { }, false, 0, false, () => started++);
                Assert.IsFalse(seq.Settling);
                Assert.AreEqual(1, started, "oturmasız: hemen");
                seq.Stop();
                if (radial.sprite != null) { Object.DestroyImmediate(radial.sprite.texture); Object.DestroyImmediate(radial.sprite); }
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(blackGo); Object.DestroyImmediate(radialGo); }
        }

        /// <summary>
        /// Ek 4 · E2 8a düzeltmesi (doğrulayıcı bulgusu 2): kısa dönüşün rampası belirlenimci saatle (K6, E1 K37; plan 8a'nın zamanlama savı).
        /// PlayMode'da kareler gerçek zamanlı (saat oturmadan sonra başladığından beri rampanın ortası da örneklenir, yine de seçilmiş t yok); burada
        /// <c>OpeningSequence.Update</c> seçilmiş t'lerle sürülür (<c>startedAt</c> = unscaledTime − t; EditMode'da unscaledTime 0 ve sabit).
        /// deskAt 0,2: masa lambası (Light'ı ve oda ışığı) deskAt'ten 0,1 s'de düz çizgiyle tam, ampul deskAt + returnS'de 1, siyah
        /// 1 − max(ampul, masa), şerit <c>TelexStrip.RoomLight</c> = max(ampul, masa); radyal örtü K1'e dek tam ve sönüşü başlamamış, K1 karesinde
        /// tam ve sönüş o kareden başlar; açılış EndAt'te biter (End ipucu: Briefing.Busy'nin kaynağı), örtü kalkmaz. İlk kare K1'den sonra
        /// gelirse (uzun yükleme) örtü o karede tam, sönüş o kareden (8a sapma 1). Menüye dönüşte (FadeOut) örtü kalkar. Menüsüz devamda
        /// (deskAt 0) ve yeni harekâtın açılışında örtü hiçbir anda görünmez. Sönüşün ilerleyişi (radialFadeS içinde düz çizgiyle 0, açılıştan
        /// sonra da) burada sınanamaz: unscaledTime 0'da geçen süre ancak <c>radialFrom</c> &lt; 0 ile yazılır, o da "başlamadı" demek;
        /// onu PlayMode <c>EntrancePlayTests.M3Sequence</c> gerçek karelerle (80'i aşkın sönüş karesi) sınar.
        /// <para>
        /// Ek 4 · E3 3a (geliştirici (b), Q6): lamba <c>Configure</c>'la bağlanır (sahnede <c>OpeningSequence.deskLamp</c>; eskiden yansımayla
        /// ve <c>Awake</c>'le). Taban şiddet açılış ve karartma başında ışığın o anki değerinden okunur. 5. yeni harekâtın açılışında lamba
        /// <c>LightsAt + motion.opening.deskLampDelayS</c>'ten 0,1 s'de düz çizgiyle yanar, öncesinde sönük. 7. menüye dönüş (FadeOut) başka
        /// pozun şiddetinden (K4'te 3,5 ↔ K1'in 5,03'ü) başlar: ilk karede sıçrama yok, 1 − k ile söner. 6. açılış bitince ya da bildirimsiz
        /// <c>Stop</c>'ta lamba bırakılır: sonra başka sahibin (poz tarifi, vardiya dizisi) yazdığı değer ezilmez.
        /// </para>
        /// </summary>
        [Test]
        public void M3_Timeline_DeterministicClock()
        {
            const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
            var type = typeof(OpeningSequence);
            var fStarted = type.GetField("startedAt", Private);
            var fRadialFrom = type.GetField("radialFrom", Private);
            var fDeskLamp = type.GetField("deskLamp", Private);
            var update = type.GetMethod("Update", Private);
            Assert.IsTrue(fStarted != null && fRadialFrom != null && fDeskLamp != null && update != null, "OpeningSequence'in saat alanları ve Update");
            Assert.IsNull(type.GetMethod("Awake", Private), "E3 3a: taban şiddet Awake'te sahneden okunmaz");
            var theme = SiginakTheme.Active;
            float returnS = theme.NumberOf("motion.opening.returnS", float.NaN);
            Assert.AreEqual(.6f, returnS, 1e-5f, "E1 K37");
            const float deskAt = .2f, lampFull = 2.5f;
            float lightsAt = deskAt + returnS, endAt = lightsAt + .05f;

            var go = new GameObject("Opening");
            var blackGo = new GameObject("Black", typeof(RectTransform), typeof(Image));
            var radialGo = new GameObject("Radial", typeof(RectTransform), typeof(Image));
            var bulbGo = new GameObject("Bulb");
            var lampGo = new GameObject("Desk lamp");
            var black = blackGo.GetComponent<Image>();
            var radial = radialGo.GetComponent<Image>();
            radial.color = Color.black;
            radial.raycastTarget = false;
            radialGo.SetActive(false);
            var bulb = bulbGo.AddComponent<BulbFlicker>();
            var lamp = lampGo.AddComponent<Light>();
            lamp.intensity = lampFull;
            float roomBefore = TelexStrip.RoomLight;
            Sprite sprite = null;
            try
            {
                var seq = go.AddComponent<OpeningSequence>();
                seq.Configure(black, bulb, radial, lamp);
                Assert.AreSame(lamp, fDeskLamp.GetValue(seq), "Configure lambayı bağlar");
                Assert.IsFalse(seq.DrivesDeskLamp, "açılıştan önce lamba sürülmez");

                var cues = new List<(OpeningSequence.Cue cue, float at, bool skipped)>();
                float clock = 0;
                void Begin(bool shortReturn, float lampAt)
                {
                    seq.Play((c, s) => cues.Add((c, clock, s)), shortReturn, lampAt);
                    cues.Clear();
                    clock = 0;
                }
                // Sanal saati v'ye (Play'den beri s) götür ve bir kare oynat
                void To(float v)
                {
                    Assert.GreaterOrEqual(v, clock, "saat geri gitmez");
                    fStarted.SetValue(seq, Time.unscaledTime - v);
                    clock = v;
                    update.Invoke(seq, null);
                }
                bool FadeStarted() => (float)fRadialFrom.GetValue(seq) >= 0;
                // Sönüş bu karede mi başladı (radialFrom = bu karenin saati)
                bool FadeStartedNow() => Mathf.Approximately((float)fRadialFrom.GetValue(seq), Time.unscaledTime);
                float Shade() => radialGo.activeSelf ? radial.color.a : 0;
                float Black() => blackGo.activeSelf ? black.color.a : 0;
                float Lamp() => lamp.intensity / lampFull;

                // 1. Takılmasız kısa dönüş (menüden kayıttan devam, deskAt 0,2)
                Begin(true, deskAt);
                sprite = radial.sprite;
                Assert.AreEqual(0, bulb.Scale, 1e-4f, "Play: ampul sönük"); Assert.AreEqual(0, Lamp(), 1e-4f, "Play: masa lambası sönük");
                Assert.AreEqual(1, Black(), 1e-4f, "Play: siyah tam"); Assert.AreEqual(1, Shade(), 1e-4f, "Play: radyal örtü tam");
                foreach (float v in new[] { .1f, deskAt, deskAt + .025f, deskAt + .05f, deskAt + .075f, deskAt + .099f, deskAt + .1f, deskAt + .2f, deskAt + returnS * .5f, lightsAt - .01f })
                {
                    To(v);
                    string at = $" (t {v:0.000})";
                    float desk = Mathf.Clamp01((v - deskAt) / .1f), lit = Mathf.Clamp01((v - deskAt) / returnS);
                    Assert.AreEqual(desk, Lamp(), 1e-3f, "masa lambası deskAt'ten 0,1 s'de düz çizgiyle tam" + at);
                    Assert.AreEqual(lit, bulb.Scale, 1e-3f, "ampul deskAt'ten returnS'de düz çizgiyle" + at);
                    Assert.AreEqual(Mathf.Max(desk, lit), TelexStrip.RoomLight, 1e-3f, "oda ışığı (şerit) max(masa, ampul)" + at);
                    Assert.AreEqual(1 - Mathf.Max(desk, lit), Black(), 1e-3f, "siyah 1 − oda ışığı" + at);
                    Assert.AreEqual(1, Shade(), 1e-4f, "radyal örtü K1'e dek tam" + at);
                    Assert.IsFalse(FadeStarted(), "sönüş K1'den önce başlamaz" + at);
                    Assert.IsTrue(seq.Playing, "açılış sürüyor" + at);
                    Assert.IsEmpty(cues, "K1'den önce ipucu yok" + at);
                    if (Mathf.Approximately(v, deskAt + .05f)) Assert.AreEqual(.5f, Lamp(), .01f, "deskAt + 0,05: masa lambası yarıda");
                    if (Mathf.Approximately(v, deskAt + .1f))
                    {
                        Assert.AreEqual(1, Lamp(), 1e-3f, "deskAt + 0,1: masa lambası tam"); Assert.AreEqual(0, Black(), 1e-3f, "masa lambası tamken siyah kalkar");
                        Assert.AreEqual(.1f / returnS, bulb.Scale, 1e-3f, "ampul o anda ancak 1/6'da");
                    }
                }
                // K1 ve EndAt sınırına 0,1 ms sonra (saatin kayan nokta yuvarlaması sınırın altına düşürmesin)
                To(lightsAt + 1e-4f);
                Assert.AreEqual(1, bulb.Scale, 1e-4f, "deskAt + returnS: ampul 1 (oda K1)"); Assert.AreEqual(1, Lamp(), 1e-4f);
                Assert.AreEqual(1, TelexStrip.RoomLight, 1e-4f); Assert.AreEqual(0, Black(), 1e-4f, "siyah yok");
                Assert.AreEqual(1, Shade(), 1e-4f, "K1 karesinde örtü tam (M3-4: ışık K1, örtü tam)");
                Assert.IsTrue(FadeStartedNow(), "sönüş K1 karesinden başlar");
                Assert.IsTrue(seq.Playing, "açılış EndAt'e dek sürer");
                CollectionAssert.AreEqual(new[] { OpeningSequence.Cue.Lights, OpeningSequence.Cue.Document }, cues.Select(c => c.cue).ToArray(), "K1'de Lights ve Document");
                Assert.IsTrue(cues.All(c => Mathf.Abs(c.at - lightsAt) < 1e-3f && !c.skipped));
                To(endAt + 1e-4f);
                Assert.IsFalse(seq.Playing, "açılış EndAt'te biter (Briefing.Busy'nin kaynağı; örtü uzatmaz)");
                Assert.AreEqual(3, cues.Count); Assert.AreEqual(OpeningSequence.Cue.End, cues[2].cue); Assert.AreEqual(endAt, cues[2].at, 1e-3f); Assert.IsFalse(cues[2].skipped);
                Assert.Greater(Shade(), 0, "açılış bitince örtü kalkmaz (sönüş sürer)");
                Assert.AreEqual(1, bulb.Scale, 1e-4f); Assert.AreEqual(1, Lamp(), 1e-4f); Assert.AreEqual(0, Black(), 1e-4f);

                // 2. Uzun ilk kare (DeskGame'in yeniden oynatması; editörde 0,74–0,78 s): rampa atlanır, örtü yine önce tam
                Begin(true, deskAt);
                To(.75f);
                Assert.AreEqual((.75f - deskAt) / returnS, bulb.Scale, 1e-3f, "ilk kare 0,75: ampul rampada"); Assert.AreEqual(1, Lamp(), 1e-4f);
                Assert.AreEqual(1, Shade(), 1e-4f, "ilk kare 0,75: örtü tam"); Assert.IsFalse(FadeStarted(), "0,75: sönüş başlamadı");
                Begin(true, deskAt);
                To(.9f);
                Assert.IsFalse(seq.Playing, "ilk kare EndAt'ten sonra: açılış o karede biter");
                Assert.AreEqual(1, bulb.Scale, 1e-4f);
                Assert.AreEqual(1, Shade(), 1e-4f, "ilk görünür karede örtü tam");
                Assert.IsTrue(FadeStartedNow(), "sönüşün başı o kare (K1'e varılan ilk kare), damgadan 1,8 s değil");

                // 3. Menüye dönüş (FadeOut) açılıştan sonra, örtü görünürken: örtü kalkar
                Begin(true, deskAt);
                To(lightsAt + 1e-4f);
                To(endAt + 1e-4f);
                Assert.IsFalse(seq.Playing); Assert.Greater(Shade(), 0);
                seq.FadeOut(.3f, null);
                Assert.AreEqual(0, Shade(), "menüye dönüş: örtü yok");
                To(endAt + .1f);
                Assert.AreEqual(0, Shade());

                // 4. Menüsüz kayıttan devam (deskAt 0) ve yeni harekâtın açılışı: örtü hiçbir anda yok
                foreach (var (shortReturn, name) in new[] { (true, "menüsüz kayıttan devam (deskAt 0)"), (false, "yeni harekâtın açılışı") })
                {
                    Begin(shortReturn, 0);
                    Assert.AreEqual(0, Shade(), name + ": Play");
                    for (float v = .05f; v <= 3.5f; v += .05f)
                    {
                        To(v);
                        Assert.AreEqual(0, Shade(), $"{name}: örtü yok (t {v:0.00})");
                    }
                    Assert.IsFalse(seq.Playing, name + ": açılış bitti");
                    Assert.AreEqual(OpeningSequence.Cue.End, cues[cues.Count - 1].cue, name);
                }

                // 5. Ek 4 · E3 3a (Q6): yeni harekâtın açılışında masa lambası ampulden deskLampDelayS sonra 0,1 s'de düz çizgiyle yanar
                float backS = theme.Number("motion.generatorBackS", 1.4f), delayS = theme.NumberOf("motion.opening.deskLampDelayS", float.NaN);
                Assert.AreEqual(.15f, delayS, 1e-5f, "E2 cevabı: ampulden 0,15 s sonra");
                lamp.intensity = lampFull;
                Begin(false, 0);
                Assert.IsTrue(seq.DrivesDeskLamp, "açılışta lamba bu bileşenin");
                Assert.AreEqual(0, Lamp(), 1e-4f, "yeni harekât: Play'de lamba sönük");
                foreach (float v in new[] { .5f, backS - .01f, backS + .01f, backS + delayS - .005f, backS + delayS + .025f, backS + delayS + .05f, backS + delayS + .075f, backS + delayS + .1f + 1e-4f, backS + .4f })
                {
                    To(v);
                    float want = Mathf.Clamp01((v - backS - delayS) / .1f);
                    Assert.AreEqual(want, Lamp(), 1e-3f, $"yeni harekât: masa lambası LightsAt + {delayS:0.00} s'den 0,1 s'de (t {v:0.000})");
                    if (v > backS + 1e-3f) Assert.AreEqual(1, bulb.Scale, 1e-4f, $"ampul lambadan önce tam (t {v:0.000})");
                }
                for (float v = backS + .45f; v <= 3.5f && seq.Playing; v += .05f) To(v);
                Assert.IsFalse(seq.Playing, "yeni harekâtın açılışı bitti");
                Assert.AreEqual(1, Lamp(), 1e-4f, "açılış bitince lamba tabanında");
                Assert.IsFalse(seq.DrivesDeskLamp, "açılış bitince lamba bırakıldı");

                // 6. Bırakılan lambaya başka sahip yazar (poz tarifi, vardiya dizisi): açılış onu ezmez; bildirimsiz Stop da dokunmaz
                lamp.intensity = 1.4f;
                To(3.6f);
                seq.Stop();
                Assert.AreEqual(1.4f, lamp.intensity, 1e-5f, "açılış bittikten sonra Update ve Stop lambaya yazmaz");

                // 7. Menüye dönüş başka pozdan (lamba 1,4 = K4 tarifinin 3,5'inin karşılığı; sahnenin tabanı lampFull): ilk karede sıçrama yok
                seq.FadeOut(.5f, null);
                Assert.IsTrue(seq.DrivesDeskLamp, "karartmada lamba bu bileşenin");
                To(3.6f);
                Assert.AreEqual(1.4f, lamp.intensity, 1e-4f, "karartmanın ilk karesi: lamba o anki değerinde (sahnenin " + lampFull + "'ine sıçramaz)");
                var fFadeFrom = type.GetField("fadeFrom", Private);
                Assert.IsNotNull(fFadeFrom, "OpeningSequence.fadeFrom");
                fFadeFrom.SetValue(seq, Time.unscaledTime - .25f);
                update.Invoke(seq, null);
                Assert.AreEqual(.7f, lamp.intensity, 1e-3f, "karartmanın yarısında lamba 1,4 × (1 − 0,5)");
                seq.Stop();
                Assert.IsTrue(seq.DrivesDeskLamp, "karartma sürerken Stop lambayı bırakmaz (menü sahnesi yüklenene dek)");
            }
            finally
            {
                TelexStrip.RoomLight = roomBefore;
                if (sprite != null) { Object.DestroyImmediate(sprite.texture); Object.DestroyImmediate(sprite); }
                foreach (var o in new[] { go, blackGo, radialGo, bulbGo, lampGo }) Object.DestroyImmediate(o);
            }
        }

        /// <summary>
        /// Ek 4 · E2 8a: DeskGame'de <c>OpeningSequence.radialShade</c> bağlı; SiginakHud'da siyah örtünün hemen üstünde (siyah HUD'un en
        /// altında kalır, SiginakBriefingTests), ATLA plakasının ve teleks şeridinin altında (adım 5 D1 varsayılanı: şerit kararmaz). Tam ekran,
        /// siyah (alfayı kod yazar), ışın almaz, kapalı başlar, sprite'ı yok (çalışma anında).
        /// </summary>
        [Test]
        public void Scene_M3_RadialShadeBoundBelowTheStrip()
        {
            var existing = SceneManager.GetSceneByPath(DeskScene);
            if (existing.IsValid() && existing.isLoaded) Assert.Ignore("Sahne doğrulaması boş sahne açıkken çalıştırılmalı: " + DeskScene);
            var scene = EditorSceneManager.OpenScene(DeskScene, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var seq = roots.SelectMany(g => g.GetComponentsInChildren<OpeningSequence>(true)).Single();
                var so = new SerializedObject(seq);
                var radial = (Image)so.FindProperty("radialShade").objectReferenceValue;
                var black = (Image)so.FindProperty("black").objectReferenceValue;
                Assert.IsNotNull(radial, "OpeningSequence.radialShade bağlı");
                var hud = black.transform.parent;
                Assert.AreSame(hud, radial.transform.parent, "siyahla aynı HUD katmanı");
                Assert.AreEqual(0, black.transform.GetSiblingIndex(), "siyah en altta kalır");
                Assert.AreEqual(1, radial.transform.GetSiblingIndex(), "örtü siyahın hemen üstünde");
                var strip = (RectTransform)new SerializedObject(hud.GetComponent<TelexStrip>()).FindProperty("strip").objectReferenceValue;
                var plaque = (GameObject)new SerializedObject(hud.GetComponent<SettingsPlaque>()).FindProperty("plaque").objectReferenceValue;
                Assert.AreSame(hud, strip.parent, "şerit HUD'un çocuğu");
                Assert.Less(radial.transform.GetSiblingIndex(), strip.GetSiblingIndex(), "teleks şeridi örtünün üstünde (kararmaz)");
                Assert.Less(radial.transform.GetSiblingIndex(), plaque.transform.GetSiblingIndex(), "ATLA plakası örtünün üstünde");
                var rt = (RectTransform)radial.transform;
                Assert.AreEqual(Vector2.zero, rt.anchorMin); Assert.AreEqual(Vector2.one, rt.anchorMax);
                Assert.AreEqual(Vector2.zero, rt.offsetMin); Assert.AreEqual(Vector2.zero, rt.offsetMax);
                Assert.AreEqual(Color.black, new Color(radial.color.r, radial.color.g, radial.color.b), "siyah");
                Assert.IsFalse(radial.raycastTarget, "tıklamayı tutmaz (Briefing.Busy dışında kilit yok)");
                Assert.IsFalse(radial.gameObject.activeSelf, "kapalı başlar");
                Assert.IsNull(radial.sprite, "doku çalışma anında");
                Assert.AreEqual(Image.Type.Simple, radial.type); Assert.IsFalse(radial.preserveAspect, "ekrana gerilir");
                var le = radial.GetComponent<LayoutElement>();
                Assert.IsTrue(le != null && le.ignoreLayout, "siyah gibi yerleşim dışı");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
