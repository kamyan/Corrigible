using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Masa font asset'leri (PROMPT §6.5): her TTF için statik SDF atlas (<c>charset.txt</c>) + aynı TTF'den dinamik yedek,
    /// DejaVu sembol yedeği, ağırlık tabloları ve <c>DeskStyles</c> style sheet'i. Asset'ler <c>Resources/Fonts &amp; Materials</c>
    /// altında durur; böylece <c>&lt;font="…"&gt;</c> etiketi TMP Settings'e dokunmadan çalışır.
    /// Var olan asset yeniden yaratılmaz (GUID ve referanslar korunur); yedek, ağırlık ve malzeme ayarları her çalıştırmada yeniden uygulanır.
    /// </summary>
    public static class DeskFontSetup
    {
        public const string FontsDir = DeskSpriteManifest.Root + "/Fonts";
        public const string AssetDir = DeskSpriteManifest.Root + "/Resources/Fonts & Materials";
        public const string StyleSheetPath = DeskSpriteManifest.Root + "/Data/Theme/DeskStyles.asset";

        const int Padding = 9;
        const string FallbackGlyphs = "←↑→↓↔✓✗⠿№";

        sealed class Spec
        {
            public string Ttf, Name, Ext = ".ttf"; public int Weight, Atlas = 1024; public bool Symbol;
            /// <summary>
            /// Fontta kerning çifti yok (eşaralıklı). Var olan statik asset'in kerning'i boş diye her tam kurulumda atlas
            /// baştan çizilmesin; yalnız <c>refillExisting</c> ile yeniden doldurulur.
            /// </summary>
            public bool NoKern;
            public Spec(string ttf, string name, int weight) { Ttf = ttf; Name = name; Weight = weight; }
            public string File => FontsDir + "/" + Ttf + Ext;
        }

        static readonly Spec[] Specs =
        {
            new Spec("CourierPrime-Regular", "CP-Regular", 400), new Spec("CourierPrime-Bold", "CP-Bold", 700),
            new Spec("LibreFranklin-Regular", "LF-Regular", 400), new Spec("LibreFranklin-Medium", "LF-Medium", 500),
            new Spec("LibreFranklin-SemiBold", "LF-SemiBold", 600), new Spec("LibreFranklin-Bold", "LF-Bold", 700),
            new Spec("LibreFranklin-ExtraBold", "LF-ExtraBold", 800),
            new Spec("Kalam-Regular", "Kalam-Regular", 400), new Spec("Kalam-Bold", "Kalam-Bold", 700),
            // Revizyon 3: şablon yazılar (pano başlığı, HURDA, duvar şablonu); OFL, statik ExtraBold (xotypeco/big_shoulders)
            new Spec("BigShouldersStencilDisplay-ExtraBold", "BSS-ExtraBold", 800) { Ext = ".otf" },
            // Rev6 (S10): baskın etiketleri ve şart çipleri; OFL 1.1 (IBM, RFN "Plex"), eşaralıklı → kerning yok.
            // Kullanım Aşama 5'te; burada yalnız asset'ler kurulur.
            new Spec("IBMPlexMono-Regular", PlexMonoRegular, 400) { NoKern = true },
            new Spec("IBMPlexMono-Bold", PlexMonoBold, 700) { NoKern = true },
            // Ek 5 (Ek5-E1a, E1b): tahta etiketleri ve baskın HUD'unun başlıkları (600), ikincil satırlar (500). SemiBold google/fonts'un
            // ofl/ibmplexmono klasöründen (Ek5-S6). TTF'si olmayan font kurulumlarda atlanır (Installed), tema alanı boş kalır.
            new Spec("IBMPlexMono-Medium", PlexMonoMedium, 500) { NoKern = true },
            new Spec("IBMPlexMono-SemiBold", PlexMonoSemiBold, 600) { NoKern = true },
            new Spec("DejaVuSans", "DejaVuSans", 400) { Atlas = 512, Symbol = true },
            new Spec("DejaVuSans-Bold", "DejaVuSans-Bold", 700) { Atlas = 512, Symbol = true },
        };

        /// <summary>IBM Plex Mono asset adları (Rev6 S10): "PlexMono-Regular SDF", "PlexMono-Bold SDF" ve "… Dyn SDF".</summary>
        public const string PlexMonoRegular = "PlexMono-Regular", PlexMonoBold = "PlexMono-Bold";
        /// <summary>Ek 5 (Ek5-E1a): "PlexMono-Medium SDF", "PlexMono-SemiBold SDF" ve "… Dyn SDF".</summary>
        public const string PlexMonoMedium = "PlexMono-Medium", PlexMonoSemiBold = "PlexMono-SemiBold";

        /// <summary>Kurulan fontların özeti (testler ve araçlar için; tablo yalnız <see cref="Specs"/>'te düzenlenir).</summary>
        public static IReadOnlyList<(string Ttf, string Name, int Weight, bool Symbol, bool NoKern)> SpecTable =>
            Specs.Select(s => (s.Ttf + s.Ext, s.Name, s.Weight, s.Symbol, s.NoKern)).ToList();

        public static string AssetPath(string name) => AssetDir + "/" + name + " SDF.asset";
        public static string DynPath(string name) => AssetDir + "/" + name + " Dyn SDF.asset";

        static bool refill;

        /// <summary>TTF'si projede olan fontlar; ötekiler kurulumda atlanır (varsa SDF asset'ine dokunulmaz).</summary>
        static Spec[] Installed() => Specs.Where(s => File.Exists(s.File)).ToArray();

        [MenuItem("Corrigible/Desk UI/Font asset'lerini kur")]
        public static void Build() => Build(false);

        /// <param name="refillExisting">Var olan statik asset'leri de yeniden doldur (kerning, karakter seti değişince).</param>
        public static void Build(bool refillExisting)
        {
            refill = refillExisting;
            var specs = Installed();
            var charset = File.ReadAllText(FontsDir + "/charset.txt").Replace("\n", "").Replace("\r", "");
            var fonts = specs.ToDictionary(s => s.Name, s => AssetDatabase.LoadAssetAtPath<Font>(s.File));

            var has = specs.ToDictionary(s => s.Name, s => Glyphs(fonts[s.Name], charset + FallbackGlyphs));

            // Ana fontlarda bulunmayan karakterler DejaVu'ya gider
            var missingInMain = new HashSet<char>(FallbackGlyphs);
            foreach (var s in specs.Where(s => !s.Symbol))
                foreach (var c in charset) if (!has[s.Name].Contains(c)) missingInMain.Add(c);

            var assets = new Dictionary<string, TMP_FontAsset>();
            var log = new StringBuilder();
            foreach (var s in Specs.Except(specs)) log.AppendLine($"{s.Name}: TTF yok ({s.File}), atlandı");
            foreach (var s in specs)
            {
                // Boşluk (U+0020) da statik atlasta olmalı: yoksa her boşluklu metin dinamik yedekten bir alt ağ (ayrı draw call) açar
                var source = s.Symbol ? missingInMain.ToArray() : (" " + charset).ToCharArray();
                var chars = new string(source.Where(c => c >= ' ' && (c == ' ' || has[s.Name].Contains(c))).Distinct().ToArray());
                assets[s.Name] = StaticAsset(fonts[s.Name], s, chars, log);
                assets[s.Name + " Dyn"] = DynamicAsset(fonts[s.Name], s.Name);
            }

            // Yedek zinciri: kendi dinamik kopyası → DejaVu (400–500 Regular, 600+ Bold)
            foreach (var s in specs)
            {
                var dejavu = s.Weight >= 600 ? "DejaVuSans-Bold" : "DejaVuSans";
                var main = assets[s.Name];
                var dyn = assets[s.Name + " Dyn"];
                main.fallbackFontAssetTable = s.Symbol ? new List<TMP_FontAsset> { dyn } : new List<TMP_FontAsset> { dyn, assets[dejavu] };
                dyn.fallbackFontAssetTable = s.Symbol ? new List<TMP_FontAsset>() : new List<TMP_FontAsset> { assets[dejavu] };
                EditorUtility.SetDirty(main); EditorUtility.SetDirty(dyn);
            }

            // Ağırlık tabloları: <b> sahte kalın değil gerçek asset'e gider
            Weights(assets, new[] { ("CP-Regular", 4), ("CP-Bold", 7) });
            Weights(assets, new[] { ("LF-Regular", 4), ("LF-Medium", 5), ("LF-SemiBold", 6), ("LF-Bold", 7), ("LF-ExtraBold", 8) });
            Weights(assets, new[] { ("Kalam-Regular", 4), ("Kalam-Bold", 7) });
            Weights(assets, PlexWeights);
            Weights(assets, new[] { ("DejaVuSans", 4), ("DejaVuSans-Bold", 7) });

            StyleSheet();
            AssetDatabase.SaveAssets();
            Debug.Log("[Desk] Font asset'leri hazır.\n" + log);
        }

        /// <summary>
        /// Tek bir fontun statik ve dinamik asset'ini kurar; öteki fontlara dokunmaz (tam <see cref="Build(bool)"/> kerning'i
        /// olmayan statik asset'leri, <see cref="Spec.NoKern"/> değilse, her seferinde yeniden doldurur). Ana fontta glifi olmayan karakterler DejaVu yedeğine gider.
        /// </summary>
        public static string BuildOne(string name) => BuildOne(name, true);

        /// <param name="save">
        /// true: <c>AssetDatabase.SaveAssets()</c> (projedeki bütün kirli varlıklar). false: yalnız bu fontun ana ve dinamik asset'i
        /// yazılır; açık editörde başkasının kaydedilmemiş varlığına dokunulmaz.
        /// </param>
        public static string BuildOne(string name, bool save)
        {
            var s = Specs.First(x => x.Name == name);
            var font = AssetDatabase.LoadAssetAtPath<Font>(s.File);
            if (font == null) return "font dosyası yok: " + s.File;
            var charset = File.ReadAllText(FontsDir + "/charset.txt").Replace("\n", "").Replace("\r", "");
            var has = Glyphs(font, charset);
            var chars = new string((" " + charset).Where(c => c >= ' ' && (c == ' ' || has.Contains(c))).Distinct().ToArray());
            var log = new StringBuilder();
            refill = false;
            var main = StaticAsset(font, s, chars, log);
            var dyn = DynamicAsset(font, s.Name);
            var dejavu = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath(s.Weight >= 600 ? "DejaVuSans-Bold" : "DejaVuSans"));
            main.fallbackFontAssetTable = new List<TMP_FontAsset> { dyn, dejavu };
            dyn.fallbackFontAssetTable = new List<TMP_FontAsset> { dejavu };
            EditorUtility.SetDirty(main); EditorUtility.SetDirty(dyn);
            if (save) AssetDatabase.SaveAssets();
            else { AssetDatabase.SaveAssetIfDirty(main); AssetDatabase.SaveAssetIfDirty(dyn); }
            var missing = new string(charset.Where(c => c > ' ' && !has.Contains(c)).Distinct().ToArray());
            return log + $"glifi olmayan ({missing.Length}, DejaVu yedeği): {missing}";
        }

        [MenuItem("Corrigible/Desk UI/Şablon fontunu kur (Big Shoulders Stencil)")]
        static void BuildStencil() => Debug.Log("[Desk] " + BuildOne("BSS-ExtraBold"));

        static readonly (string name, int index)[] PlexWeights = { (PlexMonoRegular, 4), (PlexMonoMedium, 5), (PlexMonoSemiBold, 6), (PlexMonoBold, 7) };

        /// <summary>
        /// IBM Plex Mono'nun statik ve dinamik asset'lerini kurar (Rev6 S10: 400/700; Ek5-E1a: 500; Ek5-E1b: 600), ağırlık
        /// tablosunu bağlar (<c>&lt;b&gt;</c> → Bold asset). Öbür fontlara dokunmaz; DejaVu asset'leri önceden kurulmuş olmalı.
        /// Yeniden çalıştırmak atlası baştan çizmez (<see cref="Spec.NoKern"/>). Yalnız kendi asset'lerini kaydeder.
        /// </summary>
        [MenuItem("Corrigible/Rev6/Baskın etiket fontunu kur (IBM Plex Mono)")]
        public static string BuildPlexMono()
        {
            var log = new StringBuilder();
            foreach (var (name, _) in PlexWeights) log.AppendLine(name + ": " + BuildOne(name, false));
            log.AppendLine(LinkPlexWeights());
            Debug.Log("[Desk] IBM Plex Mono hazır.\n" + log);
            return log.ToString();
        }

        /// <summary>
        /// Plex Mono ailesinin ağırlık tablolarını birbirine bağlar ve yalnız değişen asset'leri kaydeder. Asset'i olmayan üye atlanır;
        /// tek font sonradan kurulunca (<see cref="BuildOne(string, bool)"/>) bu çağrılır.
        /// </summary>
        public static string LinkPlexWeights()
        {
            var assets = new Dictionary<string, TMP_FontAsset>();
            foreach (var (name, _) in PlexWeights)
            {
                var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath(name));
                if (fa != null) assets[name] = fa;
            }
            Weights(assets, PlexWeights);
            foreach (var fa in assets.Values) AssetDatabase.SaveAssetIfDirty(fa);
            return "ağırlık tablosu: " + string.Join(", ", PlexWeights.Select(w => w.name + (assets.ContainsKey(w.name) ? "" : " (asset yok, atlandı)")));
        }

        /// <summary>
        /// F7 düzeltmesi: mevcut statik asset'lere eksik boşluk karakterini ekler (atlas yeniden çizilmez; boşluğun bitmap'i yok)
        /// ve dinamik yedeklerin önbelleğini temizler.
        /// </summary>
        [MenuItem("Corrigible/Desk UI/Statik fontlara boşluk ekle")]
        public static string EnsureSpace()
        {
            var log = new StringBuilder();
            foreach (var s in Specs.Where(s => !s.Symbol))
            {
                var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath(s.Name));
                if (fa == null) continue;
                if (!fa.HasCharacter(' ', false, false))
                {
                    fa.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                    bool ok = fa.TryAddCharacters(" ", out string miss, false);
                    fa.atlasPopulationMode = AtlasPopulationMode.Static;
                    EditorUtility.SetDirty(fa);
                    log.AppendLine($"{s.Name}: boşluk {(ok ? "eklendi" : "EKLENEMEDİ " + miss)} ({fa.characterTable.Count} karakter)");
                }
                var dyn = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DynPath(s.Name));
                if (dyn != null && dyn.characterTable.Count > 0) { dyn.ClearFontAssetData(); EditorUtility.SetDirty(dyn); }
            }
            AssetDatabase.SaveAssets();
            return log.Length == 0 ? "Hepsinde boşluk var." : log.ToString();
        }

        /// <summary>
        /// <c>charset.txt</c>'e sonradan eklenen karakterleri mevcut statik asset'lere ekler (atlas baştan çizilmez, GUID'ler
        /// korunur). Ana fontta glifi olmayan karakter, <see cref="Build(bool)"/>'deki gibi DejaVu sembol asset'lerine gider.
        /// </summary>
        [MenuItem("Corrigible/Desk UI/Karakter setindeki eksikleri ekle")]
        public static string AddMissingCharacters()
        {
            var charset = File.ReadAllText(FontsDir + "/charset.txt").Replace("\n", "").Replace("\r", "");
            var specs = Installed();
            var fonts = specs.ToDictionary(s => s.Name, s => AssetDatabase.LoadAssetAtPath<Font>(s.File));
            var has = specs.ToDictionary(s => s.Name, s => Glyphs(fonts[s.Name], charset + FallbackGlyphs));
            var missingInMain = new HashSet<char>(FallbackGlyphs);
            foreach (var s in specs.Where(s => !s.Symbol))
                foreach (var c in charset) if (!has[s.Name].Contains(c)) missingInMain.Add(c);

            var log = new StringBuilder();
            foreach (var s in specs)
            {
                var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath(s.Name));
                if (fa == null) { log.AppendLine($"{s.Name}: asset yok, önce “Font asset'lerini kur”"); continue; }
                var source = s.Symbol ? missingInMain : (IEnumerable<char>)charset;
                var add = new string(source.Where(c => c > ' ' && has[s.Name].Contains(c) && !fa.characterLookupTable.ContainsKey(c))
                    .Distinct().ToArray());
                if (add.Length == 0) continue;
                fa.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                bool ok = fa.TryAddCharacters(add, out string miss, true);
                fa.atlasPopulationMode = AtlasPopulationMode.Static;
                EditorUtility.SetDirty(fa);
                foreach (var tex in fa.atlasTextures) if (tex != null) EditorUtility.SetDirty(tex);
                log.AppendLine($"{s.Name}: +{add}{(ok ? "" : " (EKLENEMEDİ: " + miss + ")")} → {fa.characterTable.Count} karakter");
            }
            AssetDatabase.SaveAssets();
            string result = log.Length == 0 ? "Eksik karakter yok." : log.ToString();
            Debug.Log("[Desk] " + result);
            return result;
        }

        static HashSet<char> Glyphs(Font font, string chars)
        {
            FontEngine.LoadFontFace(font, 90);
            var set = new HashSet<char>();
            foreach (var c in chars) if (FontEngine.TryGetGlyphIndex(c, out uint gi) && gi != 0) set.Add(c);
            return set;
        }

        static TMP_FontAsset StaticAsset(Font font, Spec s, string chars, StringBuilder log)
        {
            var path = AssetPath(s.Name);
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null)
            {
                // Yerinde yeniden doldur (GUID ve referanslar korunur); kerning çiftleri de alınır
                if (refill || (!s.NoKern && existing.fontFeatureTable.glyphPairAdjustmentRecords.Count == 0))
                {
                    existing.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                    existing.ClearFontAssetData();
                    existing.TryAddCharacters(chars, out string miss, true);
                    existing.atlasPopulationMode = AtlasPopulationMode.Static;
                    EditorUtility.SetDirty(existing);
                }
                Material(existing);
                log.AppendLine($"{s.Name}: {existing.characterTable.Count} karakter, {existing.fontFeatureTable.glyphPairAdjustmentRecords.Count} kerning çifti");
                return existing;
            }

            // Tüm karakterleri tek atlasa sığdıran en büyük örnekleme boyu (90'dan aşağı)
            for (int pt = 90; pt >= 24; pt -= 2)
            {
                var fa = TMP_FontAsset.CreateFontAsset(font, pt, Padding, GlyphRenderMode.SDFAA, s.Atlas, s.Atlas, AtlasPopulationMode.Dynamic, false);
                if (fa.TryAddCharacters(chars, out string missing, true) || string.IsNullOrEmpty(missing))
                {
                    Save(fa, s.Name + " SDF", path);
                    fa.atlasPopulationMode = AtlasPopulationMode.Static;
                    Material(fa);
                    log.AppendLine($"{s.Name}: örnekleme {pt}, {fa.characterTable.Count} karakter, atlas {s.Atlas}²");
                    return fa;
                }
                Object.DestroyImmediate(fa.material); Object.DestroyImmediate(fa.atlasTexture); Object.DestroyImmediate(fa);
            }
            throw new System.Exception("Atlas'a sığmadı: " + s.Name);
        }

        static TMP_FontAsset DynamicAsset(Font font, string name)
        {
            var path = DynPath(name);
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) { Material(existing); return existing; }
            var fa = TMP_FontAsset.CreateFontAsset(font, 72, Padding, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, true);
            Save(fa, name + " Dyn SDF", path);
            var so = new SerializedObject(fa);
            so.FindProperty("m_ClearDynamicDataOnBuild").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            Material(fa);
            return fa;
        }

        static void Save(TMP_FontAsset fa, string assetName, string path)
        {
            fa.name = assetName;
            AssetDatabase.CreateAsset(fa, path);
            fa.atlasTexture.name = assetName + " Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
            fa.material.name = assetName + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
        }

        /// <summary>
        /// Linear renk uzayı telafisi (KARARLAR F1): Linear'da ince yazının kenar yumuşatması tarayıcıdan açık kalıyor.
        /// Kalınlık 0,4 + keskinlik 0,8, 11–13 px yazıda mürekkep miktarını referansla eşitler (C5 ölçümü, oran ≈1,00).
        /// </summary>
        public const float LinearWeight = 0.4f, LinearSharpness = 0.8f;

        /// <summary>Masa yalnızca TMP'nin kendi SDF shader'ını kullanır (Sharpness ayarı için mobil değil tam sürüm).</summary>
        static void Material(TMP_FontAsset fa)
        {
            var m = fa.material;
            var sh = Shader.Find("TextMeshPro/Distance Field");
            if (m.shader != sh) m.shader = sh;
            m.SetFloat("_WeightNormal", LinearWeight);
            m.SetFloat("_Sharpness", LinearSharpness);
            EditorUtility.SetDirty(m);
        }

        /// <summary>Ailenin ağırlık tabloları; kurulmamış üye (<paramref name="assets"/>'te yok) atlanır, yalnız değişen asset kirlenir.</summary>
        static void Weights(Dictionary<string, TMP_FontAsset> assets, (string name, int index)[] family)
        {
            foreach (var (name, _) in family)
            {
                if (!assets.TryGetValue(name, out var fa)) continue;
                var table = fa.fontWeightTable;   // dizinin kendisi döner; yerinde düzenlenir
                bool changed = false;
                foreach (var (other, idx) in family)
                {
                    if (!assets.TryGetValue(other, out var face) || table[idx].regularTypeface == face) continue;
                    table[idx].regularTypeface = face; changed = true;
                }
                if (changed) EditorUtility.SetDirty(fa);
            }
        }

        /// <summary>Mock dizelerindeki etiketler: num = Courier 700 + mürekkep, numr = Courier 400, semi = Franklin 600 + mürekkep, hand = Kalam.</summary>
        static void StyleSheet()
        {
            var sheet = AssetDatabase.LoadAssetAtPath<TMP_StyleSheet>(StyleSheetPath);
            if (sheet == null)
            {
                sheet = ScriptableObject.CreateInstance<TMP_StyleSheet>();
                AssetDatabase.CreateAsset(sheet, StyleSheetPath);
            }
            var defs = new[]
            {
                ("num", "<font=\"CP-Bold SDF\"><color=#1E1B16>", "</color></font>"),
                ("numr", "<font=\"CP-Regular SDF\">", "</font>"),
                ("semi", "<font=\"LF-SemiBold SDF\"><color=#1E1B16>", "</color></font>"),
                ("hand", "<font=\"Kalam-Regular SDF\">", "</font>"),
            };
            var so = new SerializedObject(sheet);
            var list = so.FindProperty("m_StyleList");
            list.arraySize = defs.Length;
            for (int i = 0; i < defs.Length; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("m_Name").stringValue = defs[i].Item1;
                e.FindPropertyRelative("m_OpeningDefinition").stringValue = defs[i].Item2;
                e.FindPropertyRelative("m_ClosingDefinition").stringValue = defs[i].Item3;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            sheet.RefreshStyles();
            EditorUtility.SetDirty(sheet);
        }
    }
}
