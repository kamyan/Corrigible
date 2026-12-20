using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Corrigible.Game.Raid;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Ek 4 · E5 B4k (Ek4-V158): Baskin-ortamlari kartının tasarım kamerası sayfası, <c>senvros.js</c>'in 3 × 3 düzeni. Satırlar VERITY (weu),
    /// HEADWATER (sa), WAYPOINT (na); sütunlar engel, palet, kepenk. Ek5-H3c (plan §0.1 madde 17, Ek5-S20): sayfanın bütün değerleri (sayfa ve
    /// kutu ölçüleri ve renkleri, satır çubuğu, kamera, model grubunun yaw'ı, anahtar ve dolgu ışığı, yarımküre, envK, ortam, yansıma, zemin ve
    /// ızgara, son işlem, yazıların ölçüsü, yeri ve rengi) <c>raid_tokens.json › kitPages.ek4Frozen</c>'dan (<see cref="Read"/>; B4k'nın değerleri,
    /// baskının <c>light.*</c> / <c>post.*</c>'ı sayfaya akmaz). Eksik anahtar hata verir, kodda yedek değer yok. Kodda kalanlar sayfanın içeriği
    /// (satırların kitleri <see cref="Kits"/>, palet modelleri <see cref="Pallets"/>, yazıların metni ve yüzü; Rev6Ek5KitPages'in sayfa içeriği
    /// gibi) ve çizim düzeneğinin teknik sabitleri (kökün sahneden uzak yeri, yazı düzeneğinin kamerası, π ve three → Unity eksen dönüşümü).
    /// Her kutu kendi sahnesinde çizilir (HideAndDontSave): zemin ve ızgara, model grubu, dik kamera, anahtar (gölgeli) ve dolgu ışığı, ortam
    /// yarımküre + RoomEnvironment (<see cref="AmbientLinear"/>). Son işlem baskının renderer'ı ve Volume profili (<c>post.renderer / profile /
    /// rendererIndex</c>); Ek 5'te değişen pozlama, bloom şiddeti (Ek5-C7) ve saçılması, SSAO şiddeti Ek 4 hâliyle (<see cref="FrozenPost"/>).
    /// HDR hedef, süper örnek (tasarımın SS 2'si, MSAA yok; sRGB'de ortalama, tarayıcının drawImage'ı gibi). Sayfada kutunun alt geçişi, alt
    /// yazısı ve çerçevesi, başlık, satır ve sütun yazıları (Editor sayfası, oyuncuya görünmez: <c>Loc</c> yok); en sonda bütün sayfaya Rev6Son
    /// (<c>post.rev6SonPose</c>; tasarımın <c>finish()</c>'i). Açık sahne kirlenmez: sahnedeki ışıklar çizim boyunca kapanır, ortam ve yansıma
    /// ayarları finally'de geri yüklenir. Kodla: <see cref="Render"/>, tek kutu <see cref="RenderBox"/>; menü Corrigible › Baskın › Baskın
    /// ortamları tasarım sayfası.
    /// </summary>
    public static class Rev6Ek4KitDesignPage
    {
        /// <summary>Bu sayfayı kullanan kart (Rev6Ek4Capture'ın kit sayfası).</summary>
        public const string Card = "Baskin-ortamlari";
        /// <summary>Satırların kitleri (VERITY, HEADWATER, WAYPOINT).</summary>
        public static readonly string[] Kits = { "weu", "sa", "na" };
        const string Models = "Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Baskin/";
        /// <summary>
        /// Palet sütununun modelleri (senvros.js:32 <c>pallet(2, 1)</c>): VERITY ortak koli paleti iki karede (V), HEADWATER iki karelik
        /// kereste istifi (<c>istif_2kare</c>, senv.js:118). WAYPOINT'in streçli paletinin (senv.js:74 <c>wPallet</c>) GLB'si manifestte yok
        /// (Ek4-S164): <c>WAYPOINT/duvar</c> (Ek 1 sevkiyat katarı kitinin streç filmli koli paleti) iki karede.
        /// </summary>
        public static readonly (string path, float[] xs)[] Pallets =
        {
            (Models + "ortak/koli_paleti.prefab", new[] { -0.5f, 0.5f }),
            (Models + "HEADWATER/istif_2kare.prefab", new[] { 0f }),
            (Models + "WAYPOINT/duvar.prefab", new[] { -0.5f, 0.5f }),
        };

        public static readonly string[] Facilities = { "VERITY", "HEADWATER", "WAYPOINT" };
        static readonly string[] FacilityNames = { "Banka veri merkezi", "Kereste fabrikası (Ek 1 kiti)", "Lojistik deposu (öneri)" };
        static readonly string[][] Parts =
        {
            new[] { "iki katlı veri bloğu", "koli paleti", "kafes ızgara kepenk" },
            new[] { "kereste istifi", "tomruk yığını", "sürgü kapı" },
            new[] { "kafesli araba", "streçli palet", "rampa kapısı" },
        };
        static readonly string[] Footers = { "R01–R09", "R10", "henüz ekranda yok" };
        static readonly string[] Columns = { "ENGEL (dolap yerine)", "PALET", "KEPENK" };
        static readonly string[][] Captions =
        {
            new[] { "kiralık kasa + delikli dolap, köprüyle", "koli paleti (ortak)", "krom kafes ızgara, kart okuyucu" },
            new[] { "branda örtülü, bantlı kereste istifi", "kereste istifi (2 kare)", "ahşap sürgü kapı" },
            new[] { "tekerlekli tel kafes, içinde koliler", "streç filmli koli paleti", "seksiyonel kapı, kauçuk tampon" },
        };
        const string Title = "BASKIN ORTAMLARI · MAKİNELER AYNI, TESİS DEĞİŞİR";
        const string Subtitle = "Kural aynı: engel kare kaplar ve geçilmez, kepenk aynı yerde açılır. Değişen görünüm: dolap ve paletlerin yerine tesisin kendi eşyası, kepenk tesisin kapısı. Kenarda duvar yok.";

        /// <summary>Tek kutunun çizim ayarları (gölge kenarı ölçümü için anahtar ışığın sapmaları değiştirilebilir).</summary>
        public sealed class BoxOptions
        {
            public bool Shadows = true;
            /// <summary>Null: tokenlar (<c>kitPages.ek4Frozen.light.key.shadowBias / shadowNormalBias</c>; Ek5-H3c).</summary>
            public float? DepthBias, NormalBias;
        }

        /// <summary>three (x, y, z) → Unity (x, y, −z).</summary>
        static Vector3 Unity(Vector3 v) => new Vector3(v.x, v.y, -v.z);

        /// <summary>
        /// Ek5-H3c (Ek5-S20, plan §0.1 madde 17): sayfanın dondurulmuş tokenlarının kökü. Sayfanın her değeri bu kökün altında, B4k'nın
        /// değerleriyle (<see cref="Spec"/>); baskının <c>light.*</c> / <c>post.*</c>'ı sayfaya akmaz. Profilin içi (ton eşleme, renk ayarı)
        /// ve Rev6Son pozunun değerleri varlıktan ve SiginakTheme'den okunur (Ek5-V403).
        /// </summary>
        public const string Frozen = "kitPages.ek4Frozen.";

        /// <summary>Bir yazının ölçüsü (px), yeri (px; anlamı yazıya göre: sayfada, kutunun ya da satırın köşesinden), satır adımı, harf aralığı ve rengi.</summary>
        public sealed class TextSpec
        {
            public float Size, X, Y, Step, Spacing;
            public Color Ink;
        }

        /// <summary>
        /// Ek5-H3c: sayfanın değerleri (<c>kitPages.ek4Frozen</c>; <see cref="Read"/>). Işık şiddetleri three'nin değeri ÷ π (URP'nin Lambert'inde
        /// π yok), model grubunun yaw'ı three <c>m.rotation.y</c>'nin Unity (x, y, −z) çerçevesindeki karşılığı, kamera Euler'i three az / el'den.
        /// </summary>
        public sealed class Spec
        {
            /// <summary>Sayfa (px), süper örnek, katman, arka plan (<c>page.*</c>).</summary>
            public int Width, Height, Supersample, Layer;
            public Color Background;
            /// <summary>Kutu (<c>page.box.*</c>): ölçü, ilk kutunun sol üstü, aralık, zemin; alt geçiş ve çerçeve.</summary>
            public int BoxWidth, BoxHeight, X0, Y0, GapX, GapY, ShadeHeight;
            public Color BoxBackground, Shade, Stroke;
            public float ShadeAlpha, StrokeWidth;
            /// <summary>Satır çubuğu (<c>page.rowBar.*</c>).</summary>
            public Color RowBar;
            public int RowBarX, RowBarWidth, RowBarInset;
            /// <summary>Kamera (<c>camera.*</c>): three az / el (°), uzaklık, yakın / uzak, sütun başına orthoSize ve hedef yüksekliği, grubun yaw'ı (°).</summary>
            public float Azimuth, Elevation, CameraDistance, Near, Far, GroupYaw;
            public float[] OrthoSizes, TargetHeights;
            /// <summary>Zemin ve ızgara (<c>floor.*</c>).</summary>
            public float FloorSize, FloorMetallic, FloorSmoothness, GridMetallic, GridSmoothness, GridLength, GridWidth, GridHeight, GridY;
            public int GridHalfCount;
            public Color FloorColor, GridColor;
            /// <summary>Işıklar (<c>light.key / fill / hemi</c>; şiddetler ÷ π), envK ve V4'ün çarpanları (<c>light.envK / v4</c>).</summary>
            public Color KeyColor, FillColor, HemiSky, HemiGround;
            public float KeyIntensity, FillIntensity, HemiIntensity, KeyShadowStrength, KeyShadowBias, KeyShadowNormalBias;
            public Vector3 KeyPositionThree;
            public float FloorEnvK, ObjectEnvK, V4Hemi, V4EnvK;
            /// <summary>V4'ün raid Gradient'i (<c>light.ambient.sky / equator / ground</c>, doğrusal), yansıma küpü ve ölçeği (<c>reflectionIntensity</c>).</summary>
            public Color V4Sky, V4Equator, V4Ground;
            public string ReflectionCube;
            public float ReflectionScale;
            /// <summary>Son işlem (<c>post.*</c>).</summary>
            public string Profile, Renderer, Pose;
            public int RendererIndex;
            public float VolumePriority, Exposure, Bloom, Scatter, Ssao;
            /// <summary>Yazılar (<c>text.*</c>): Plex başlıklarının _WeightNormal'i ve sekiz yazının ölçüsü, yeri, rengi.</summary>
            public float HeadWeight;
            public TextSpec Title, Subtitle, Column, Facility, FacilityName, Part, Footer, Caption;

            /// <summary>Kutunun sayfadaki dikdörtgeni (sol üst köşe, yukarıdan aşağı piksel).</summary>
            public RectInt BoxRect(int row, int col) => new RectInt(X0 + col * (BoxWidth + GapX), Y0 + row * (BoxHeight + GapY), BoxWidth, BoxHeight);
            /// <summary>Kutunun orthoSize'ı (three yüksekliğinin yarısı; kapıda daha yüksek).</summary>
            public float OrthoSize(int col) => OrthoSizes[col];
            /// <summary>Kamera hedefinin yüksekliği (kapıda daha yüksek).</summary>
            public float TargetHeight(int col) => TargetHeights[col];
            /// <summary>Kamera açısı: three az / el → Unity Euler (el; 360 − az; 0).</summary>
            public Vector3 CameraEuler => new Vector3(Elevation, 360f - Azimuth, 0f);
            /// <summary>three yönü (az, el): kamera ve dolgu ışığı bu yönden bakar.</summary>
            public Vector3 ThreeDir
            {
                get
                {
                    float az = Azimuth * Mathf.Deg2Rad, el = Elevation * Mathf.Deg2Rad;
                    return new Vector3(Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Cos(az));
                }
            }
            /// <summary>Anahtar ışığın yönü: three konumu → hedef (0; 0; 0).</summary>
            public Vector3 KeyDirection => -Unity(KeyPositionThree).normalized;
            /// <summary>Dolgu ışığının yönü: kameranın yönü (three <c>f.position = dir · 6</c>).</summary>
            public Vector3 FillDirection => -Unity(ThreeDir).normalized;

            /// <summary>
            /// Sayfanın ortamı, doğrusal (gök = yukarı, ekvator = yan, zemin = aşağı): yarımküre + envK × RoomEnvironment ışınımı. Işınım V4'ün raid
            /// Gradient'inden ("yarımküre × <c>v4.hemiThree</c> ÷ π + envK <c>v4.envK</c> × RoomEnvironment") geri çözülür; yukarıda zeminin envK'sı,
            /// yanda ve aşağıda modellerinki. Unity Gradient renklerini sRGB okuduğundan (Ek4-S159) sahneye <see cref="Color.gamma"/> ile yazılır.
            /// </summary>
            public (Color sky, Color equator, Color ground) AmbientLinear
            {
                get
                {
                    Color sky = HemiSky.linear, ground = HemiGround.linear, side = (sky + ground) * 0.5f;
                    Color Env(Color v4, Color hemi) => (v4 - V4Hemi * hemi) / V4EnvK;
                    var up = HemiIntensity * sky + FloorEnvK * Env(V4Sky, sky);
                    var eq = HemiIntensity * side + ObjectEnvK * Env(V4Equator, side);
                    var down = HemiIntensity * ground + ObjectEnvK * Env(V4Ground, ground);
                    up.a = eq.a = down.a = 1;
                    return (up, eq, down);
                }
            }

            /// <summary>Yansıma küpünün şiddeti: zeminin envK'sı × Ek 4'ün raid ölçeği ÷ V4'ün envK'sı (Ek4-V185, Ek5-B3).</summary>
            public float ReflectionIntensity => FloorEnvK * ReflectionScale / V4EnvK;
        }

        static float Need(RaidTheme t, string key) => t != null && t.TryNumber(Frozen + key, out var v) ? v : throw new InvalidOperationException("token yok: " + Frozen + key);
        static int NeedInt(RaidTheme t, string key) => Mathf.RoundToInt(Need(t, key));
        static Color NeedColor(RaidTheme t, string key) => t != null && t.TryGet(Frozen + key, out var c) ? c : throw new InvalidOperationException("token yok: " + Frozen + key);
        static string NeedText(RaidTheme t, string key) => t != null && t.TryText(Frozen + key, out var s) && !string.IsNullOrEmpty(s) ? s : throw new InvalidOperationException("token yok: " + Frozen + key);
        static Color Rgb(RaidTheme t, string key) => new Color(Need(t, key + "[0]"), Need(t, key + "[1]"), Need(t, key + "[2]"), 1);
        static TextSpec Txt(RaidTheme t, string item, string x, string y, bool step = false) => new TextSpec
        {
            Size = Need(t, "text." + item + ".px"), X = Need(t, "text." + item + "." + x), Y = Need(t, "text." + item + "." + y),
            Step = step ? Need(t, "text." + item + ".stepPx") : 0, Spacing = Need(t, "text." + item + ".spacingPx"), Ink = NeedColor(t, "text." + item + ".ink"),
        };

        /// <summary>Ek5-H3c: sayfanın değerlerini <c>kitPages.ek4Frozen</c>'dan okur; eksik anahtar (ya da tema yoksa) hata verir.</summary>
        public static Spec Read(RaidTheme t) => new Spec
        {
            Width = NeedInt(t, "page.canvasPx[0]"), Height = NeedInt(t, "page.canvasPx[1]"), Supersample = NeedInt(t, "page.supersample"),
            Layer = NeedInt(t, "page.layer"), Background = NeedColor(t, "page.background"),
            BoxWidth = NeedInt(t, "page.box.sizePx[0]"), BoxHeight = NeedInt(t, "page.box.sizePx[1]"),
            X0 = NeedInt(t, "page.box.originPx[0]"), Y0 = NeedInt(t, "page.box.originPx[1]"), GapX = NeedInt(t, "page.box.gapPx[0]"), GapY = NeedInt(t, "page.box.gapPx[1]"),
            BoxBackground = NeedColor(t, "page.box.background"), Shade = NeedColor(t, "page.box.shade"), ShadeHeight = NeedInt(t, "page.box.shadeHeightPx"),
            ShadeAlpha = Need(t, "page.box.shadeAlpha"), Stroke = NeedColor(t, "page.box.stroke"), StrokeWidth = Need(t, "page.box.strokePx"),
            RowBar = NeedColor(t, "page.rowBar.color"), RowBarX = NeedInt(t, "page.rowBar.xPx"), RowBarWidth = NeedInt(t, "page.rowBar.widthPx"), RowBarInset = NeedInt(t, "page.rowBar.insetPx"),
            Azimuth = Need(t, "camera.azElDeg[0]"), Elevation = Need(t, "camera.azElDeg[1]"), CameraDistance = Need(t, "camera.distance"),
            Near = Need(t, "camera.nearFar[0]"), Far = Need(t, "camera.nearFar[1]"),
            OrthoSizes = new[] { Need(t, "camera.orthoSize[0]"), Need(t, "camera.orthoSize[1]"), Need(t, "camera.orthoSize[2]") },
            TargetHeights = new[] { Need(t, "camera.targetY[0]"), Need(t, "camera.targetY[1]"), Need(t, "camera.targetY[2]") },
            GroupYaw = -Need(t, "camera.groupYawThreeRad") * Mathf.Rad2Deg,
            FloorSize = Need(t, "floor.sizeM"), FloorColor = NeedColor(t, "floor.color"), FloorMetallic = Need(t, "floor.metallic"), FloorSmoothness = Need(t, "floor.smoothness"),
            GridColor = NeedColor(t, "floor.grid.color"), GridMetallic = Need(t, "floor.grid.metallic"), GridSmoothness = Need(t, "floor.grid.smoothness"),
            GridHalfCount = NeedInt(t, "floor.grid.halfCount"), GridLength = Need(t, "floor.grid.lengthM"), GridWidth = Need(t, "floor.grid.widthM"),
            GridHeight = Need(t, "floor.grid.heightM"), GridY = Need(t, "floor.grid.yM"),
            KeyColor = NeedColor(t, "light.key.color"), KeyIntensity = Need(t, "light.key.intensityThree") / Mathf.PI,
            KeyPositionThree = new Vector3(Need(t, "light.key.positionThree[0]"), Need(t, "light.key.positionThree[1]"), Need(t, "light.key.positionThree[2]")),
            KeyShadowStrength = Need(t, "light.key.shadowStrength"), KeyShadowBias = Need(t, "light.key.shadowBias"), KeyShadowNormalBias = Need(t, "light.key.shadowNormalBias"),
            FillColor = NeedColor(t, "light.fill.color"), FillIntensity = Need(t, "light.fill.intensityThree") / Mathf.PI,
            HemiSky = NeedColor(t, "light.hemi.sky"), HemiGround = NeedColor(t, "light.hemi.ground"), HemiIntensity = Need(t, "light.hemi.intensityThree") / Mathf.PI,
            FloorEnvK = Need(t, "light.envK.floor"), ObjectEnvK = Need(t, "light.envK.object"),
            V4Hemi = Need(t, "light.v4.hemiThree") / Mathf.PI, V4EnvK = Need(t, "light.v4.envK"),
            V4Sky = Rgb(t, "light.ambient.sky"), V4Equator = Rgb(t, "light.ambient.equator"), V4Ground = Rgb(t, "light.ambient.ground"),
            ReflectionCube = NeedText(t, "light.ambient.reflectionCube"), ReflectionScale = Need(t, "reflectionIntensity"),
            Profile = NeedText(t, "post.profile"), Renderer = NeedText(t, "post.renderer"), RendererIndex = NeedInt(t, "post.rendererIndex"),
            VolumePriority = Need(t, "post.volumePriority"), Pose = NeedText(t, "post.rev6SonPose"),
            Exposure = Need(t, "post.exposureEV"), Bloom = Need(t, "post.bloom.intensity"), Scatter = Need(t, "post.bloom.scatter"), Ssao = Need(t, "post.ssao.intensity"),
            HeadWeight = Need(t, "text.weightNormal"),
            Title = Txt(t, "title", "xy[0]", "xy[1]"), Subtitle = Txt(t, "subtitle", "xy[0]", "xy[1]"), Column = Txt(t, "column", "dxy[0]", "dxy[1]"),
            Facility = Txt(t, "facility", "x", "dy"), FacilityName = Txt(t, "facilityName", "x", "dy"), Part = Txt(t, "part", "x", "dy", step: true),
            Footer = Txt(t, "footer", "x", "dyAfterParts"), Caption = Txt(t, "caption", "dxy[0]", "dxy[1]"),
        };

        /// <summary>Sayfanın ortamı (<see cref="Spec.AmbientLinear"/>), <paramref name="theme"/>'nın <c>kitPages.ek4Frozen</c>'ından.</summary>
        public static (Color sky, Color equator, Color ground) AmbientLinear(RaidTheme theme) => Read(theme).AmbientLinear;

        /// <summary>Yansıma küpünün şiddeti (<see cref="Spec.ReflectionIntensity"/>); baskının <c>light.ambient.reflectionIntensity</c>'si sayfaya akmaz.</summary>
        public static float ReflectionIntensity(RaidTheme theme) => Read(theme).ReflectionIntensity;

        /// <summary>Ek5-H3c: anahtar ışığın gölge sapmaları (<c>kitPages.ek4Frozen.light.key.shadowBias / shadowNormalBias</c>).</summary>
        public static (float depth, float normal) KeyBias(RaidTheme theme)
        {
            var s = Read(theme);
            return (s.KeyShadowBias, s.KeyShadowNormalBias);
        }

        /// <summary>Ek5-H3c: yansıma küpünün yolu (<c>kitPages.ek4Frozen.light.ambient.reflectionCube</c>).</summary>
        public static string ReflectionCubePath(RaidTheme theme) => Read(theme).ReflectionCube;

        /// <summary>Ek5-H3c: son işlemin varlıkları (<c>kitPages.ek4Frozen.post.profile / renderer / rendererIndex</c>).</summary>
        public static (string profile, string renderer, int rendererIndex) PostAssets(RaidTheme theme)
        {
            var s = Read(theme);
            return (s.Profile, s.Renderer, s.RendererIndex);
        }

        /// <summary>Ek5-B4 (Ek5-S20): sayfanın Ek 4'te dondurulan son işlemi (<c>kitPages.ek4Frozen.post</c>); baskının <c>post.*</c>'ı sayfaya akmaz.</summary>
        public static (float exposure, float bloom, float scatter, float ssao) FrozenPost(RaidTheme theme)
        {
            var s = Read(theme);
            return (s.Exposure, s.Bloom, s.Scatter, s.Ssao);
        }

        /// <summary>Baskının Volume profilini ezen, bellekteki profil: yalnız dondurulmuş pozlama, bloom şiddeti ve saçılması (<see cref="FrozenPost"/>).</summary>
        public static VolumeProfile FrozenProfile(RaidTheme theme, List<UnityEngine.Object> made)
        {
            var frozen = FrozenPost(theme);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.HideAndDontSave;
            var color = profile.Add<ColorAdjustments>();
            color.postExposure.Override(frozen.exposure);
            var bloom = profile.Add<Bloom>();
            bloom.intensity.Override(frozen.bloom);
            bloom.scatter.Override(frozen.scatter);
            foreach (var c in profile.components) c.hideFlags = HideFlags.HideAndDontSave;
            made.AddRange(profile.components);
            made.Add(profile);
            return profile;
        }

        /// <summary>
        /// Baskın renderer'ının (<c>post.renderer</c>) SSAO şiddeti sayfa çizilirken Ek 4 değerinde (<see cref="FrozenPost"/>). Ayar URP'de dışarıya
        /// kapalı olduğundan yansımayla, yalnız bellekte yazılır: varlık kirlenmez, <see cref="Dispose"/> eski değeri geri koyar.
        /// </summary>
        public sealed class FrozenSsao : IDisposable
        {
            const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
            readonly object settings;
            readonly FieldInfo intensity;
            readonly float previous;

            public FrozenSsao(RaidTheme theme)
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PostAssets(theme).renderer);
                var feature = data != null ? data.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().FirstOrDefault() : null;
                if (feature == null) return;
                settings = typeof(ScreenSpaceAmbientOcclusion).GetField("m_Settings", Private)?.GetValue(feature);
                intensity = settings?.GetType().GetField("Intensity", Private);
                if (intensity == null) throw new InvalidOperationException("URP SSAO ayarı okunamadı: m_Settings.Intensity");
                previous = (float)intensity.GetValue(settings);
                intensity.SetValue(settings, FrozenPost(theme).ssao);
            }

            public void Dispose() => intensity?.SetValue(settings, previous);
        }

        /// <summary>Menü: sayfayı Temp/ek4_kit_design_page.png'ye çizer.</summary>
        [MenuItem("Corrigible/Baskın/Baskın ortamları tasarım sayfası")]
        public static void MenuRender() => Debug.Log("Baskın ortamları tasarım sayfası: " + Render());

        /// <summary>
        /// Sayfayı çizer ve PNG'ye yazar. <paramref name="boxDir"/> doluysa her kutuyu ayrıca (r{satır}c{sütun}.png, 486 × 262) yazar.
        /// <paramref name="finish"/> false: Rev6Son'suz (ölçüm). Tam yolu ve kutu özetini döndürür.
        /// </summary>
        public static string Render(string path = "Temp/ek4_kit_design_page.png", string boxDir = null, bool finish = true)
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(RaidKitPreview.LibraryPath)
                ?? throw new InvalidOperationException("parça kütüphanesi yok: " + RaidKitPreview.LibraryPath);
            var s = Read(RaidTheme.Active);
            var page = new Color[s.Width * s.Height];
            for (int i = 0; i < page.Length; i++) page[i] = s.Background;
            var notes = new List<string>();
            using (new Environment(RaidTheme.Active))
            {
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        var box = DrawBox(lib, r, c, new BoxOptions(), s, out string note);
                        notes.Add(note);
                        if (!string.IsNullOrEmpty(boxDir)) Write(Path.Combine(boxDir, $"r{r}c{c}.png"), box, s.BoxWidth, s.BoxHeight);
                        var rect = s.BoxRect(r, c);
                        for (int y = 0; y < s.BoxHeight; y++) Array.Copy(box, y * s.BoxWidth, page, (rect.y + y) * s.Width + rect.x, s.BoxWidth);
                    }
            }
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++) Decorate(page, s.BoxRect(r, c), s);
            // Satır çubukları (senvros.js:47; page.rowBar)
            for (int r = 0; r < 3; r++)
            {
                int ty = s.BoxRect(r, 0).y;
                for (int y = ty + s.RowBarInset; y < ty + s.BoxHeight - s.RowBarInset; y++)
                    for (int x = s.RowBarX; x < s.RowBarX + s.RowBarWidth; x++) page[y * s.Width + x] = s.RowBar;
            }
            Overlay(page, TextLayer(Texts(s), s));
            WritePage(path, page, finish, s);
            return Path.GetFullPath(path) + " · " + string.Join(" · ", notes);
        }

        /// <summary>Tek kutuyu (yazısız ve Rev6Son'suz) PNG'ye yazar: gölge kenarı ölçümü (B3c'nin yöntemi) için.</summary>
        public static string RenderBox(int row, int col, string path, BoxOptions options = null)
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(RaidKitPreview.LibraryPath)
                ?? throw new InvalidOperationException("parça kütüphanesi yok: " + RaidKitPreview.LibraryPath);
            var s = Read(RaidTheme.Active);
            Color[] box;
            string note;
            using (new Environment(RaidTheme.Active)) box = DrawBox(lib, row, col, options ?? new BoxOptions(), s, out note);
            Write(path, box, s.BoxWidth, s.BoxHeight);
            return Path.GetFullPath(path) + " · " + note;
        }

        /// <summary>
        /// Kutunun model grubu (yaw <see cref="Spec.GroupYaw"/>): engel kitin duvar karosu ve doğu komşusu (tahtanın karo yolu, RaidTileMask +
        /// RaidTileSkin; tasarımın WAYPOINT engelinde köprü yok), palet <see cref="Pallets"/>, kepenk kitin GEÇİT kapısı, yoksa ÇIKIŞ, yoksa
        /// GİRİŞ kapısı (tasarım w 1,6 h 1,3, yeşil lamba, GEÇİT levhası). Testler de kurar (<paramref name="spec"/> null: RaidTheme.Active).
        /// </summary>
        public static GameObject BuildBox(RaidPieceLibrary lib, int row, int col, Transform parent, Spec spec = null)
        {
            var kit = lib.KitById(Kits[row]);
            var group = new GameObject($"Box {Facilities[row]} {col}") { hideFlags = HideFlags.HideAndDontSave };
            group.transform.SetParent(parent, false);
            group.transform.localRotation = Quaternion.Euler(0, (spec ?? Read(RaidTheme.Active)).GroupYaw, 0);
            if (col == 0)
            {
                Func<int, int, string> kind = (x, y) => y == 3 && (x == 3 || x == 4) ? "wall" : "floor";
                foreach (int x in new[] { 3, 4 })
                {
                    var tile = UnityEngine.Object.Instantiate(lib.wall, group.transform);
                    tile.name = $"Tile {x},3";
                    tile.transform.localPosition = new Vector3(x - 3.5f, 0, 0);
                    tile.transform.localRotation = Quaternion.identity;
                    var skin = tile.GetComponent<RaidTileSkin>();
                    if (skin == null) continue;
                    skin.Apply(RaidTileMask.For(kind, (a, b) => false, x, 3), kit);
                    if (row == 2) skin.HideBridges();
                }
            }
            else if (col == 1)
            {
                var (path, xs) = Pallets[row];
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null)
                    foreach (float x in xs)
                    {
                        var go = UnityEngine.Object.Instantiate(prefab, group.transform);
                        go.transform.localPosition = new Vector3(x, 0, 0);
                        go.transform.localRotation = Quaternion.identity;
                    }
            }
            else
            {
                var prefab = kit == null ? null : kit.gateDoor != null ? kit.gateDoor : kit.exitDoor != null ? kit.exitDoor : kit.entryDoor;
                if (prefab != null)
                {
                    var door = UnityEngine.Object.Instantiate(prefab, group.transform);
                    door.transform.localPosition = Vector3.zero;
                    door.transform.localRotation = Quaternion.identity;
                }
            }
            return group;
        }

        /// <summary>Kutunun sahnesini kurar, çizer ve siler; pikseller sRGB, yukarıdan aşağı, BoxWidth × BoxHeight.</summary>
        static Color[] DrawBox(RaidPieceLibrary lib, int row, int col, BoxOptions o, Spec s, out string note)
        {
            var theme = RaidTheme.Active;
            // Kök açık sahnenin nesnelerinden uzakta (teknik yer, değer değil; Rev6Ek5KitPages.Origin gibi)
            var root = new GameObject("Kit design box") { hideFlags = HideFlags.HideAndDontSave, layer = s.Layer };
            root.transform.position = new Vector3(0, -500, 0);
            var origin = root.transform.position;
            var made = new List<UnityEngine.Object>();
            RenderTexture rt = null, ldr = null;
            Texture2D read = null;
            var sun = RenderSettings.sun;
            try
            {
                // Zemin ve ızgara (floor.*): x boyunca çizgiler three z = k − 0,5 (Unity z = 0,5 − k), z boyunca x = k − 0,5 (senvros.js:28–29)
                var floor = Lit(s.FloorColor, s.FloorMetallic, s.FloorSmoothness, made);
                var line = Lit(s.GridColor, s.GridMetallic, s.GridSmoothness, made);
                Part(root.transform, "Floor", Resources.GetBuiltinResource<Mesh>("Quad.fbx"), Vector3.zero, Quaternion.Euler(90, 0, 0), new Vector3(s.FloorSize, s.FloorSize, 1), floor);
                var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                for (int k = -s.GridHalfCount; k <= s.GridHalfCount; k++)
                {
                    Part(root.transform, "Line x " + k, cube, new Vector3(0, s.GridY, 0.5f - k), Quaternion.identity, new Vector3(s.GridLength, s.GridHeight, s.GridWidth), line);
                    Part(root.transform, "Line z " + k, cube, new Vector3(k - 0.5f, s.GridY, 0), Quaternion.identity, new Vector3(s.GridWidth, s.GridHeight, s.GridLength), line);
                }
                var group = BuildBox(lib, row, col, root.transform, s);

                var key = Directional(root.transform, "Key", s.KeyColor, s.KeyIntensity, s.KeyDirection, o.Shadows, s.KeyShadowStrength, s.Layer);
                key.shadowBias = o.DepthBias ?? s.KeyShadowBias;
                key.shadowNormalBias = o.NormalBias ?? s.KeyShadowNormalBias;
                Directional(root.transform, "Fill", s.FillColor, s.FillIntensity, s.FillDirection, false, null, s.Layer);

                var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(s.Profile);
                if (profile != null)
                {
                    var volumeObject = new GameObject("Raid volume") { layer = s.Layer, hideFlags = HideFlags.HideAndDontSave };
                    volumeObject.transform.SetParent(root.transform, false);
                    var volume = volumeObject.AddComponent<Volume>();
                    volume.isGlobal = true;
                    volume.priority = s.VolumePriority;
                    volume.sharedProfile = profile;
                    // Dondurulmuş değerlerin profili baskınınkinin hemen üstünde
                    var frozen = volumeObject.AddComponent<Volume>();
                    frozen.isGlobal = true;
                    frozen.priority = s.VolumePriority + 1;
                    frozen.sharedProfile = FrozenProfile(theme, made);
                }

                var cam = new GameObject("Camera") { layer = s.Layer }.AddComponent<Camera>();
                cam.transform.SetParent(root.transform, false);
                cam.orthographic = true;
                cam.orthographicSize = s.OrthoSize(col);
                cam.transform.rotation = Quaternion.Euler(s.CameraEuler);
                cam.transform.position = origin + Vector3.up * s.TargetHeight(col) - cam.transform.forward * s.CameraDistance;
                cam.nearClipPlane = s.Near;
                cam.farClipPlane = s.Far;
                cam.cullingMask = 1 << s.Layer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = s.BoxBackground;
                cam.allowHDR = true;
                cam.allowMSAA = false;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderShadows = true;
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.None;
                data.SetRenderer(s.RendererIndex);
                data.volumeLayerMask = 1 << s.Layer;
                data.volumeTrigger = cam.transform;

                foreach (var t in root.GetComponentsInChildren<Transform>(true)) { t.gameObject.layer = s.Layer; t.gameObject.hideFlags = HideFlags.HideAndDontSave; }
                RenderSettings.sun = key;

                int ss = s.Supersample, bw = s.BoxWidth, bh = s.BoxHeight;
                int w = bw * ss, h = bh * ss;
                rt = new RenderTexture(w, h, 24, Corrigible.EditorTools.CorrigibleDebug.ScreenColorFormat(cam)) { antiAliasing = 1 };
                ldr = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = null;
                Graphics.Blit(rt, ldr);
                read = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var active = RenderTexture.active;
                RenderTexture.active = ldr;
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                read.Apply();
                RenderTexture.active = active;
                var src = read.GetPixels32();
                // 2 × 2 ortalaması sRGB'de (tarayıcının drawImage küçültmesi gibi); okunan satır 0 görüntünün altı
                var px = new Color[bw * bh];
                float inv = 1f / (255f * ss * ss);
                for (int y = 0; y < bh; y++)
                    for (int x = 0; x < bw; x++)
                    {
                        float r = 0, g = 0, b = 0;
                        for (int j = 0; j < ss; j++)
                        {
                            int row0 = (h - 1 - (y * ss + j)) * w + x * ss;
                            for (int i = 0; i < ss; i++) { var p = src[row0 + i]; r += p.r; g += p.g; b += p.b; }
                        }
                        px[y * bw + x] = new Color(r * inv, g * inv, b * inv, 1);
                    }
                int tris = group.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null && f.GetComponent<Renderer>() is Renderer rr && rr.enabled)
                    .Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(sub => (int)f.sharedMesh.GetIndexCount(sub)) / 3);
                note = $"{Facilities[row]}/{Columns[col]} {tris} üçgen";
                return px;
            }
            finally
            {
                RenderSettings.sun = sun;
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
                if (ldr != null) RenderTexture.ReleaseTemporary(ldr);
                if (read != null) UnityEngine.Object.DestroyImmediate(read);
                UnityEngine.Object.DestroyImmediate(root);
                foreach (var m in made) if (m != null) UnityEngine.Object.DestroyImmediate(m);
            }
        }

        static Material Lit(Color color, float metallic, float smoothness, List<UnityEngine.Object> made)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.HideAndDontSave };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            made.Add(m);
            return m;
        }

        static void Part(Transform root, string name, Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(root, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
        }

        /// <summary>Yönlü ışık; <paramref name="shadowStrength"/> null: ışığın kendi değeri (dolgu gölgesiz).</summary>
        static Light Directional(Transform root, string name, Color color, float intensity, Vector3 direction, bool shadows, float? shadowStrength, int layer)
        {
            var l = new GameObject(name) { layer = layer, hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.transform.rotation = Quaternion.LookRotation(direction);
            l.cullingMask = 1 << layer;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (shadowStrength.HasValue) l.shadowStrength = shadowStrength.Value;
            var extra = l.GetUniversalAdditionalLightData();
            if (extra != null) extra.usePipelineSettings = false;
            return l;
        }

        /// <summary>
        /// Çizim boyunca ortam: sahnedeki açık ışıklar kapanır, ortam Gradient'i (<see cref="Spec.AmbientLinear"/>, sRGB'ye kodlanmış) ve yansıma
        /// küpü (<c>kitPages.ek4Frozen.light.ambient.reflectionCube</c>, <see cref="Spec.ReflectionIntensity"/>), baskın renderer'ının SSAO şiddeti
        /// (<see cref="FrozenSsao"/>); Dispose eski hâle döndürür. Tokenlar hiçbir ayar değişmeden önce okunur (eksik anahtar bir şey bozmadan durur).
        /// </summary>
        sealed class Environment : IDisposable
        {
            readonly List<Light> lights;
            readonly AmbientMode mode;
            readonly Color sky, equator, ground;
            readonly float intensity, reflection;
            readonly SphericalHarmonicsL2 probe;
            readonly DefaultReflectionMode reflectionMode;
            readonly Texture cube;
            readonly bool fog;
            readonly Light sun;
            readonly FrozenSsao ssao;

            public Environment(RaidTheme theme)
            {
                var s = Read(theme);
                ssao = new FrozenSsao(theme);
                (mode, sky, equator, ground, intensity, probe) = (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor,
                    RenderSettings.ambientGroundColor, RenderSettings.ambientIntensity, RenderSettings.ambientProbe);
                (reflectionMode, cube, reflection, fog, sun) = (RenderSettings.defaultReflectionMode, RenderSettings.customReflectionTexture,
                    RenderSettings.reflectionIntensity, RenderSettings.fog, RenderSettings.sun);
                lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled).ToList();
                foreach (var l in lights) l.enabled = false;
                var a = s.AmbientLinear;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = a.sky.gamma;
                RenderSettings.ambientEquatorColor = a.equator.gamma;
                RenderSettings.ambientGroundColor = a.ground.gamma;
                RenderSettings.ambientIntensity = 1;
                var reflectionCube = AssetDatabase.LoadAssetAtPath<Texture>(s.ReflectionCube);
                if (reflectionCube != null)
                {
                    RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                    RenderSettings.customReflectionTexture = reflectionCube;
                }
                RenderSettings.reflectionIntensity = Mathf.Clamp01(s.ReflectionIntensity);
                RenderSettings.fog = false;
            }

            public void Dispose()
            {
                ssao.Dispose();
                foreach (var l in lights) if (l != null) l.enabled = true;
                RenderSettings.ambientMode = mode;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = equator;
                RenderSettings.ambientGroundColor = ground;
                RenderSettings.ambientIntensity = intensity;
                RenderSettings.ambientProbe = probe;
                RenderSettings.defaultReflectionMode = reflectionMode;
                RenderSettings.customReflectionTexture = cube;
                RenderSettings.reflectionIntensity = reflection;
                RenderSettings.fog = fog;
                RenderSettings.sun = sun;
            }
        }

        /// <summary>
        /// Kutunun süsleri (senvros.js:41–43; <c>page.box</c>): altta geçiş (shade 0 → shadeAlpha, shadeHeightPx), çerçeve (stroke, strokePx; iç
        /// yarısı). Tuvalin karışımı gibi sRGB'de; çerçevenin yarım pikselleri kapsama oranıyla.
        /// </summary>
        static void Decorate(Color[] page, RectInt rect, Spec s)
        {
            int width = s.Width, shadeHeight = s.ShadeHeight;
            var shade = s.Shade;
            for (int y = rect.y + rect.height - shadeHeight; y < rect.y + rect.height; y++)
            {
                float a = s.ShadeAlpha * (y + 0.5f - (rect.y + rect.height - shadeHeight)) / (float)shadeHeight;
                for (int x = rect.x; x < rect.x + rect.width; x++) page[y * width + x] = Color.Lerp(page[y * width + x], shade, a);
            }
            var stroke = s.Stroke;
            float edge = s.StrokeWidth;
            float Cover(float p, float a0, float a1) => Mathf.Clamp01(Mathf.Min(p + 1, a1) - Mathf.Max(p, a0));
            for (int y = rect.y; y < rect.y + rect.height; y++)
                for (int x = rect.x; x < rect.x + rect.width; x++)
                {
                    float cx = Mathf.Max(Cover(x, rect.x, rect.x + edge), Cover(x, rect.xMax - edge, rect.xMax));
                    float cy = Mathf.Max(Cover(y, rect.y, rect.y + edge), Cover(y, rect.yMax - edge, rect.yMax));
                    float c = cx + cy - cx * cy;
                    if (c > 0) page[y * width + x] = Color.Lerp(page[y * width + x], stroke, c);
                }
        }

        readonly struct TextItem
        {
            public readonly string Text;
            public readonly DeskFont Font;
            public readonly float Size, X, Y, Spacing;
            public readonly Color Color;
            /// <summary>Ek5-H3c: fontun malzemesinin geçici kopyasının _WeightNormal'i (null: fontun kendi malzemesi).</summary>
            public readonly float? Weight;
            public TextItem(string text, DeskFont font, TextSpec spec, float x, float y, float? weight = null)
            { Text = text; Font = font; Size = spec.Size; Color = spec.Ink; X = x; Y = y; Spacing = spec.Spacing; Weight = weight; }
        }

        /// <summary>
        /// Ek5-H3c (E1b devri, <c>semibold_bekleyen.txt</c> §2): senvros.js'in "700 … IBM Plex Mono" yazıları (başlık, üç sütun başlığı, tesis
        /// adları) Plex Mono 600 yüzüyle (Ek5-V19; tasarımın sayfası Plex'i 600'e kadar yükler), kalınlık <c>kitPages.ek4Frozen.text.weightNormal</c>
        /// (mürekkep ÷ tasarım 0,95–1,08; Ek5-V398'in yöntemi).
        /// </summary>
        public const DeskFont HeadFont = DeskFont.PlexMonoSemiBold;

        /// <summary>Ek5-H3c: başlık yazılarının _WeightNormal'i (<c>kitPages.ek4Frozen.text.weightNormal</c>).</summary>
        public static float HeadWeight(RaidTheme theme) => Read(theme).HeadWeight;

        /// <summary>
        /// Sayfanın yazıları (senvros.js:43–49; ölçü, yer, renk ve harf aralığı <c>kitPages.ek4Frozen.text.*</c>): taban çizgisi (tuvalin
        /// fillText'i). Başlık ve alt başlık sayfada; sütun başlıkları ilk satırın kutularının sol üstünden; tesis adı, tesisin türü ve parçalar
        /// satırın üstünden (parçalar <c>part.stepPx</c> aşağı); alt satır son parçanınkinden; kutu yazıları kutunun sol altından.
        /// </summary>
        static List<TextItem> Texts(Spec s)
        {
            float weight = s.HeadWeight;
            var list = new List<TextItem>
            {
                new TextItem(Title, HeadFont, s.Title, s.Title.X, s.Title.Y, weight),
                new TextItem(Subtitle, DeskFont.LfRegular, s.Subtitle, s.Subtitle.X, s.Subtitle.Y),
            };
            for (int c = 0; c < 3; c++)
            {
                var top = s.BoxRect(0, c);
                list.Add(new TextItem(Columns[c], HeadFont, s.Column, top.x + s.Column.X, top.y + s.Column.Y, weight));
            }
            for (int r = 0; r < 3; r++)
            {
                int ty = s.BoxRect(r, 0).y;
                list.Add(new TextItem(Facilities[r], HeadFont, s.Facility, s.Facility.X, ty + s.Facility.Y, weight));
                list.Add(new TextItem(FacilityNames[r], DeskFont.LfSemiBold, s.FacilityName, s.FacilityName.X, ty + s.FacilityName.Y));
                float yy = ty + s.Part.Y;
                foreach (var part in Parts[r]) { list.Add(new TextItem(part, DeskFont.LfRegular, s.Part, s.Part.X, yy)); yy += s.Part.Step; }
                list.Add(new TextItem(Footers[r], DeskFont.LfRegular, s.Footer, s.Footer.X, yy + s.Footer.Y));
                for (int c = 0; c < 3; c++)
                {
                    var rect = s.BoxRect(r, c);
                    list.Add(new TextItem(Captions[r][c], DeskFont.LfRegular, s.Caption, rect.x + s.Caption.X, rect.y + s.BoxHeight + s.Caption.Y));
                }
            }
            return list;
        }

        /// <summary>
        /// Yazı katmanı: dünya uzayı tuvalinde TextMeshProUGUI (1 birim = 1 sayfa pikseli), dik kamerayla 2 × ölçekte saydam zemine çizilir;
        /// 2 × 2 ortalamasıyla küçültülür. Döner: önceden çarpılmış doğrusal renk ve kapsama (yukarıdan aşağı, Width × Height).
        /// TMP çizerken font malzemesinin <c>_ScaleRatioA/B/C</c>'sini yeniden hesaplayıp paylaşılan malzemeyi kirletir
        /// (ShaderUtilities.UpdateShaderRatios); çizimden önce kirli olmayan malzemeler eski değerlerine döner ve temiz bırakılır.
        /// Ek5-H3c: <see cref="TextItem.Weight"/>'i olan yazı fontun malzemesinin geçici kopyasıyla (_WeightNormal; varlık değişmez).
        /// </summary>
        static (Color[] color, float[] alpha) TextLayer(List<TextItem> items, Spec s)
        {
            int width = s.Width, height = s.Height, ss = s.Supersample, layer = s.Layer;
            var theme = DeskTheme.Active;
            var materials = new List<(Material material, Material copy)>();
            foreach (var font in items.Select(i => theme != null ? theme.Font(i.Font) : TMP_Settings.defaultFontAsset).Distinct())
                if (font != null && font.material != null && EditorUtility.IsPersistent(font.material) && !EditorUtility.IsDirty(font.material)
                    && materials.All(m => m.material != font.material))
                    materials.Add((font.material, new Material(font.material) { hideFlags = HideFlags.HideAndDontSave }));
            var faces = new Dictionary<(TMP_FontAsset, float), Material>();
            Material Face(TMP_FontAsset font, float weight)
            {
                if (font == null || font.material == null) return null;
                if (!faces.TryGetValue((font, weight), out var face))
                {
                    face = new Material(font.material) { hideFlags = HideFlags.HideAndDontSave };
                    face.SetFloat(ShaderUtilities.ID_WeightNormal, weight);
                    faces[(font, weight)] = face;
                }
                return face;
            }
            // Yazı düzeneği (teknik: sahneden ve kutuların kökünden uzak yer, dik kamera −10'da, yakın 1 uzak 20, satır kutusu 40 px; Rev6Ek5KitPages'inki gibi)
            var root = new GameObject("Kit design text") { hideFlags = HideFlags.HideAndDontSave, layer = layer };
            root.transform.position = new Vector3(0, -1000, 0);
            RenderTexture rt = null;
            Texture2D read = null;
            try
            {
                int w = width * ss, h = height * ss;
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
                var cam = new GameObject("Text camera") { layer = layer, hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
                cam.transform.SetParent(root.transform, false);
                cam.transform.localPosition = new Vector3(0, 0, -10);
                cam.orthographic = true;
                cam.orthographicSize = height / 2f;
                cam.nearClipPlane = 1;
                cam.farClipPlane = 20;
                cam.cullingMask = 1 << layer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0, 0, 0, 0);
                cam.allowHDR = false;
                cam.allowMSAA = false;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = false;
                data.renderShadows = false;
                data.antialiasing = AntialiasingMode.None;
                cam.targetTexture = rt;

                var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas)) { layer = layer, hideFlags = HideFlags.HideAndDontSave };
                canvasObject.transform.SetParent(root.transform, false);
                var canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = cam;
                canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
                var canvasRect = (RectTransform)canvasObject.transform;
                canvasRect.sizeDelta = new Vector2(width, height);
                canvasRect.localPosition = Vector3.zero;
                var texts = new List<TextMeshProUGUI>();
                foreach (var item in items)
                {
                    var go = new GameObject("Text", typeof(RectTransform)) { layer = layer, hideFlags = HideFlags.HideAndDontSave };
                    go.transform.SetParent(canvasObject.transform, false);
                    var tmp = go.AddComponent<TextMeshProUGUI>();
                    tmp.font = theme != null ? theme.Font(item.Font) : TMP_Settings.defaultFontAsset;
                    if (item.Weight.HasValue && Face(tmp.font, item.Weight.Value) is Material face) tmp.fontSharedMaterial = face;
                    tmp.fontSize = item.Size;
                    tmp.color = item.Color;
                    tmp.characterSpacing = item.Spacing / item.Size * 100f;
                    tmp.textWrappingMode = TextWrappingModes.NoWrap;
                    tmp.overflowMode = TextOverflowModes.Overflow;
                    tmp.richText = false;
                    tmp.raycastTarget = false;
                    tmp.alignment = TextAlignmentOptions.BaselineLeft;
                    tmp.text = item.Text;
                    var rect = (RectTransform)go.transform;
                    rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                    rect.pivot = new Vector2(0, 0.5f);
                    rect.sizeDelta = new Vector2(width, 40);
                    rect.anchoredPosition = new Vector2(item.X, -item.Y);
                    texts.Add(tmp);
                }
                Canvas.ForceUpdateCanvases();
                foreach (var t in texts) t.ForceMeshUpdate();
                cam.Render();
                cam.targetTexture = null;
                read = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true);
                var active = RenderTexture.active;
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                read.Apply();
                RenderTexture.active = active;
                var src = read.GetPixels();
                var color = new Color[width * height];
                var alpha = new float[width * height];
                float inv = 1f / (ss * ss);
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        var c = Color.clear;
                        for (int j = 0; j < ss; j++)
                        {
                            int row0 = (h - 1 - (y * ss + j)) * w + x * ss;
                            for (int i = 0; i < ss; i++) c += src[row0 + i];
                        }
                        c *= inv;
                        color[y * width + x] = c;
                        alpha[y * width + x] = Mathf.Clamp01(c.a);
                    }
                return (color, alpha);
            }
            finally
            {
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
                if (read != null) UnityEngine.Object.DestroyImmediate(read);
                UnityEngine.Object.DestroyImmediate(root);
                foreach (var face in faces.Values) UnityEngine.Object.DestroyImmediate(face);
                foreach (var (material, copy) in materials)
                {
                    if (EditorUtility.IsDirty(material))
                    {
                        material.CopyPropertiesFromMaterial(copy);
                        EditorUtility.ClearDirty(material);
                    }
                    UnityEngine.Object.DestroyImmediate(copy);
                }
            }
        }

        /// <summary>Yazı katmanını sRGB'de bindirir (tuvalin fillText'i gibi: renk × kapsama).</summary>
        static void Overlay(Color[] page, (Color[] color, float[] alpha) layer)
        {
            for (int i = 0; i < page.Length; i++)
            {
                float a = layer.alpha[i];
                if (a < 1f / 1024f) continue;
                var c = layer.color[i];
                var text = new Color(c.r / a, c.g / a, c.b / a, 1).gamma;
                page[i] = Color.Lerp(page[i], text, a);
            }
        }

        /// <summary>Sayfayı (sRGB, yukarıdan aşağı) Rev6Son'dan (<c>post.rev6SonPose</c>) geçirip PNG'ye yazar.</summary>
        static void WritePage(string path, Color[] page, bool finish, Spec s)
        {
            int width = s.Width, height = s.Height;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var output = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                var bytes = new Color32[width * height];
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        var c = page[y * width + x];
                        bytes[(height - 1 - y) * width + x] = new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255), (byte)Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255),
                            (byte)Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255), 255);
                    }
                tex.SetPixels32(bytes);
                tex.Apply();
                output.SetPixels32(finish ? Rev6Ek4PreviewPost.Finish(tex, s.Pose) : bytes);
                output.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                File.WriteAllBytes(path, output.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
                UnityEngine.Object.DestroyImmediate(output);
            }
        }

        /// <summary>sRGB, yukarıdan aşağı pikselleri PNG'ye yazar.</summary>
        static void Write(string path, Color[] px, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                var flipped = new Color[w * h];
                for (int y = 0; y < h; y++) Array.Copy(px, y * w, flipped, (h - 1 - y) * w, w);
                tex.SetPixels(flipped);
                tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }
    }
}
