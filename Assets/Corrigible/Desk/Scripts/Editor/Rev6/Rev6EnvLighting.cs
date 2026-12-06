using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Ek 4 ortam ışığı (PROMPT_rev6_ek4 §2.5): sahnenin Lighting ayarlarını roomenv gökyüzüne bağlar (Environment Lighting ve
    /// Reflections = Skybox, çarpanlar 1, yansıma 256, sekme 1) ve ortam denetimini yapar: Unity'nin gökyüzünden çıkardığı ortam
    /// sondasını (beyaz Lambert yüzeyin her yönde aldığı ışık, E/π) paketin <c>ortam/roomenv_irr.json</c> değerleriyle
    /// karşılaştırır (±%7). <see cref="ApplyToActiveScene"/> sahnesinin aşamasında çağrılır (Giris E1, DeskGame K9 E4, Baskin
    /// E5); <see cref="AmbientCheck"/> kayıtlı sahnelere dokunmaz (geçici ek sahnede ölçer, sonra kapatır; adsız sahnede yerinde ölçüp geri koyar).
    /// </summary>
    public static class Rev6EnvLighting
    {
        public const string IrradiancePath = Rev6Paths.Ek4Package + "/ortam/roomenv_irr.json";
        public const float Tolerance = 0.07f;

        /// <summary>Denetlenen yönler (Unity dünyası) ve JSON anahtarları.</summary>
        public static readonly (string key, Vector3 dir)[] Directions =
        {
            ("+x", Vector3.right), ("-x", Vector3.left), ("+y", Vector3.up), ("-y", Vector3.down), ("+z", Vector3.forward), ("-z", Vector3.back),
        };

        /// <summary>
        /// Dönüşün gökyüzü malzemesi (<c>Rev6Env_R{dönüş}</c>; <see cref="Rev6Ek4Assets.SkyboxRotations"/>): Giris 90° (E1 5a ölçümü, K21),
        /// DeskGame ve Baskin 0°. Üretilmemiş dönüşte null.
        /// </summary>
        public static Material SkyboxFor(float rotation) => AssetDatabase.LoadAssetAtPath<Material>(Rev6Ek4Assets.SkyboxPath(rotation));

        /// <summary>
        /// Dönüşlü gökyüzünde Unity yönü <paramref name="dir"/>'in ışığı HDR'nin (dönüş 0, roomenv_irr.json'un çerçevesi) hangi yönünden gelir:
        /// Skybox/Panoramic tepe noktasını <c>RotateAroundYInDegrees(v, θ)</c> ile döndürür, dokuyu döndürülmemiş v ile örnekler; yani
        /// gökyüzü <c>Euler(0, −θ, 0)</c> gibi döner ve kaynak yön <c>Euler(0, θ, 0) · dir</c>'dir. Eksen yönleri için JSON anahtarı döner
        /// (ör. θ = 90: Unity +x → "−z", menü duvarının tasarımdaki three +z'si).
        /// </summary>
        public static string SourceKey(Vector3 dir, float rotation)
        {
            var src = Quaternion.Euler(0, rotation, 0) * dir.normalized;
            return Directions.OrderByDescending(d => Vector3.Dot(d.dir, src)).First().key;
        }

        /// <summary>
        /// Etkin sahnenin Lighting ayarlarını §2.5'e göre kurar (sahne kirlenir, kaydetmek çağıranın işi). Sis ve kamera arka planı
        /// değişmez. <paramref name="generate"/>: ortam sondası ve yansıma için Generate Lighting başlatır (LightingData sahneyle işlenir).
        /// </summary>
        public static string ApplyToActiveScene(float rotation, bool generate)
        {
            var sky = SkyboxFor(rotation);
            if (sky == null) return "gökyüzü malzemesi yok: önce Corrigible/Rev6/Ek 4/Temel varlıkları içe aktar";
            Configure(sky);
            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            if (generate) Lightmapping.BakeAsync();
            return scene.name + ": gökyüzü " + sky.name + ", ortam ve yansıma Skybox ×1" + (generate ? ", Generate Lighting başladı" : "");
        }

        static void Configure(Material sky)
        {
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.defaultReflectionResolution = 256;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.reflectionBounces = 1;
        }

        /// <summary>roomenv_irr.json › unityIrr (yön → E/π, envMapIntensity 1).</summary>
        public static Dictionary<string, float> ExpectedIrradiance(string path = IrradiancePath)
        {
            var o = JObject.Parse(File.ReadAllText(path))["unityIrr"] as JObject;
            return o?.Properties().ToDictionary(p => p.Name, p => (float)p.Value) ?? new Dictionary<string, float>();
        }

        public sealed class Row
        {
            /// <summary>Unity yönü (<see cref="Directions"/>) ve gökyüzü dönüşüyle eşlendiği HDR yönünün JSON anahtarı (<see cref="SourceKey"/>).</summary>
            public string Key, SourceKey;
            public float Expected, Measured;
            public Color Rgb;
            public float Ratio => Expected > 0 ? Measured / Expected : 0;
            public bool Pass => Mathf.Abs(Ratio - 1f) <= Tolerance;
        }

        /// <summary>
        /// Ortam denetimi: geçici ek sahnede gökyüzünü (verilen dönüşle; 0° roomenv_irr.json'un yönleri) kurar, Unity'nin ortam sondasını
        /// yeniler ve altı Unity yönünde değerlendirir (SH; beyaz Lambert küre, Occlusion yok). Ölçülen = sondanın yöndeki doğrusal
        /// parlaklığı (R, G, B ortalaması); beklenen = o yönün dönüşle eşlendiği HDR yönünün değeri (<see cref="SourceKey"/>; dönüş 0'da
        /// aynı anahtar). Açık sahnelerin ayarları ve etkin sahne geri yüklenir.
        /// </summary>
        public static List<Row> AmbientCheck(float rotation = 0f)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("ortam denetimi Edit modda koşar");
            var sky = SkyboxFor(rotation);
            if (sky == null) throw new InvalidOperationException("gökyüzü malzemesi yok: önce temel varlıkları içe aktar");
            var expected = ExpectedIrradiance();
            var previous = SceneManager.GetActiveScene();
            // Adsız sahne açıkken (ör. EditMode testlerinin boş sahnesi) ek sahne açılamaz: ölçüm o adsız sahnede yapılır, ayarları geri konur.
            bool inPlace = string.IsNullOrEmpty(previous.path);
            var temp = inPlace ? previous : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var saved = inPlace ? Snapshot.Take() : null;
            var rows = new List<Row>();
            try
            {
                SceneManager.SetActiveScene(temp);
                Configure(sky);
                DynamicGI.UpdateEnvironment();
                var sh = RenderSettings.ambientProbe;
                var dirs = Directions.Select(d => d.dir).ToArray();
                var colors = new Color[dirs.Length];
                sh.Evaluate(dirs, colors);
                for (int i = 0; i < dirs.Length; i++)
                {
                    var c = colors[i];
                    string source = SourceKey(dirs[i], rotation);
                    rows.Add(new Row
                    {
                        Key = Directions[i].key,
                        SourceKey = source,
                        Expected = expected.TryGetValue(source, out var e) ? e : 0,
                        Measured = (c.r + c.g + c.b) / 3f,
                        Rgb = c,
                    });
                }
            }
            finally
            {
                if (inPlace)
                {
                    saved.Restore();
                    DynamicGI.UpdateEnvironment();
                }
                else
                {
                    if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(temp, true);
                }
            }
            return rows;
        }

        /// <summary>Lighting ayarlarının kopyası (adsız sahnede yerinde ölçüm için).</summary>
        sealed class Snapshot
        {
            Material skybox;
            AmbientMode ambientMode;
            float ambientIntensity, reflectionIntensity;
            DefaultReflectionMode reflectionMode;
            int reflectionResolution, reflectionBounces;
            SphericalHarmonicsL2 probe;

            public static Snapshot Take() => new Snapshot
            {
                skybox = RenderSettings.skybox,
                ambientMode = RenderSettings.ambientMode,
                ambientIntensity = RenderSettings.ambientIntensity,
                reflectionIntensity = RenderSettings.reflectionIntensity,
                reflectionMode = RenderSettings.defaultReflectionMode,
                reflectionResolution = RenderSettings.defaultReflectionResolution,
                reflectionBounces = RenderSettings.reflectionBounces,
                probe = RenderSettings.ambientProbe,
            };

            public void Restore()
            {
                RenderSettings.skybox = skybox;
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientIntensity = ambientIntensity;
                RenderSettings.reflectionIntensity = reflectionIntensity;
                RenderSettings.defaultReflectionMode = reflectionMode;
                RenderSettings.defaultReflectionResolution = reflectionResolution;
                RenderSettings.reflectionBounces = reflectionBounces;
                RenderSettings.ambientProbe = probe;
            }
        }

        /// <summary>Denetimin Markdown tablosu.</summary>
        public static string Table(List<Row> rows)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("| Unity yönü | HDR yönü (JSON) | Beklenen E/π | Unity (R, G, B) | Ortalama | Oran | Durum |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var r in rows)
                sb.AppendLine(string.Format(inv, "| {0} | {1} | {2:0.0000} | {3:0.0000}, {4:0.0000}, {5:0.0000} | {6:0.0000} | {7:0.000} | {8} |",
                    r.Key, r.SourceKey, r.Expected, r.Rgb.r, r.Rgb.g, r.Rgb.b, r.Measured, r.Ratio, r.Pass ? "geçti" : "KALDI"));
            return sb.ToString();
        }

        [MenuItem("Corrigible/Rev6/Ek 4/Ortam denetimi (roomenv, ±%7)")]
        static void Menu()
        {
            var rows = AmbientCheck();
            Debug.Log("[Ek4] ortam denetimi " + (rows.All(r => r.Pass) ? "GEÇTİ" : "KALDI") + "\n" + Table(rows));
        }
    }
}
