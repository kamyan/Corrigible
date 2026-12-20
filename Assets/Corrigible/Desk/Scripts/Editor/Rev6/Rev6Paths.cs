using System;
using System.IO;
using Corrigible.EditorTools;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Rev6 araçlarının çıktı yolları ve koruması: Rev6 çıktısı Revizyon 3 kanıt klasörlerine (Docs/UI_Siginak_Rev3: A10 ölçümleri,
    /// screens_unity_rev3) asla yazılmaz. Tasarım paketleri de korunur: Ek 5 (<see cref="Ek5Package"/>, Ek5-A8b) ve Ek 4
    /// (<see cref="Ek4Package"/>, Ek5-A9c). Kareler paketlerin yanına: <see cref="Ek5FramesDir"/> ve <see cref="Ek4FramesDir"/>.
    /// </summary>
    public static class Rev6Paths
    {
        public const string ReportDir = DocsPaths.Root + "/UI_Rev6/rapor";
        public const string FramesDir = DocsPaths.Root + "/UI_Rev6/uygulama_kareleri";
        /// <summary>Paket kökü (hedef kareler ve kart dizini buna göre).</summary>
        public const string PackageRoot = DocsPaths.Root + "/UI_Rev6/uygulama/SonSalter_Rev6_Unity";
        public const string CardIndexPath = PackageRoot + "/notlar/kart_dizini.json";

        /// <summary>Ek 4 ("tasarımın aynısı") kökü: paket, Unity kareleri ve aşama raporları.</summary>
        public const string Ek4Root = DocsPaths.Root + "/UI_Rev6/uygulama_ek4";
        /// <summary>Ek 4 tasarım paketi (PROMPT_rev6_ek4.md, hedef/, capalar/, kartlar/, sahne/, glb/, araclar/ …); korunur, bir araç oraya
        /// yazmaz (<see cref="Protected"/>, Ek5-A9c).</summary>
        public const string Ek4Package = Ek4Root + "/SonSalter_Rev6_Ek4";
        /// <summary>Ek 4 kareleri (PROMPT_rev6_ek4 §3.1: <c>unity/&lt;kart&gt;.png</c>); yazılabilir (paketin kendi <c>unity/</c>'si değil).</summary>
        public const string Ek4FramesDir = Ek4Root + "/unity";
        /// <summary>Ek 4 aşama raporları (<c>raporlar/&lt;aşama&gt;/</c>).</summary>
        public const string Ek4ReportsDir = Ek4Root + "/raporlar";
        /// <summary>Ek 4 varlıklarının projedeki yeri (çerezler, ortam haritası, Rev6Son).</summary>
        public const string Ek4AssetsDir = "Assets/Corrigible/Desk/Art/Rev6/Ek4";
        /// <summary>Ek 4 menü GLB seti (E1): GLB'ler <c>Glb/</c>, çıkarılmış dokular <c>Textures/</c>, malzemeler <c>Materials/</c>,
        /// <c>menu_glb_malzeme.json</c> (Tools/ek4/menu_glb.py üretir).</summary>
        public const string Ek4MenuDir = Ek4AssetsDir + "/Menu";
        /// <summary>Menü GLB'lerinin prefab varyantları (malzeme, gizli düğüm, gölge ayarlı).</summary>
        public const string Ek4MenuPrefabDir = "Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Menu";

        /// <summary>Ek 5 kökü (Ek5-A8b; E5_Ek5_plan §0.2 (d)): paket, Unity kareleri ve aşama raporları.</summary>
        public const string Ek5Root = DocsPaths.Root + "/UI_Rev6/uygulama_ek5";
        /// <summary>Ek 5 tasarım paketi (PROMPT_rev6_ek5.md, hedef/, capalar/, sahne/, kaynak/, glb/, dokular/); korunur, bir çekim oraya
        /// yazmaz (<see cref="Protected"/>).</summary>
        public const string Ek5Package = Ek5Root + "/SonSalter_Rev6_Ek5";
        /// <summary>Ek 5 kartlarının son kareleri (plan §0.2 (d): <c>unity/&lt;kart&gt;.png</c>); ara turlar <c>Temp/ek5/&lt;adım&gt;/&lt;tur&gt;/</c>.</summary>
        public const string Ek5FramesDir = Ek5Root + "/unity";
        /// <summary>Ek 5 aşama raporları (<c>raporlar/&lt;aşama&gt;/</c>).</summary>
        public const string Ek5ReportsDir = Ek5Root + "/raporlar";

        /// <summary>
        /// Korunan kökler: Revizyon 3 kanıtı, Ek 4 tasarım paketi (<see cref="Ek4Package"/>; Ek5-A9c, geliştiricinin cevabı Ek5-S88 a) ve Ek 5
        /// tasarım paketi (<see cref="Ek5Package"/>; Ek5-A8b). Ek 4'ün ve Ek 5'in kareleri ve raporları (<see cref="Ek4FramesDir"/>,
        /// <see cref="Ek4ReportsDir"/>, <see cref="Ek5FramesDir"/>, <see cref="Ek5ReportsDir"/>) yazılabilir kalır.
        /// </summary>
        public static readonly string[] Protected = { DocsPaths.Root + "/UI_Siginak_Rev3", DocsPaths.Root + "/UI_Siginak_Rev2", DocsPaths.Root + "/UI_Siginak", Ek4Package, Ek5Package };

        /// <summary>
        /// Rev3 yakalama setinin sert korumasının kökleri (Ek 4 · E3 adım 0a): Revizyon 3 kökleri, Rev6'nın kare klasörü (<see cref="FramesDir"/>;
        /// <c>Rev6Captures</c>'ın <c>rev3</c> oturumu oraya yazar, E3'te kanıttır) ve <c>Docs/UI_Rev5</c>. <see cref="Protected"/> değişmez:
        /// Rev6 araçlarının kendi çıktısı (<see cref="FramesDir"/>) <see cref="Guard"/>'dan geçer.
        /// <para>Ek 4 · E4 adım 0a (test_arac §2.3): Ek 4 paketinin hedef kareleri, çapaları ve sahne notları da (<see cref="Ek4Package"/>
        /// altındaki <c>hedef/</c>, <c>capalar/</c>, <c>sahne/</c>); paket dokunulmaz, bir çekim oraya yazmaz. Ek 4 kareleri
        /// (<see cref="Ek4FramesDir"/>) ve ham çıktı klasörü dışarıda kalır.</para>
        /// </summary>
        public static readonly string[] Evidence =
        {
            DocsPaths.Root + "/UI_Siginak_Rev3", DocsPaths.Root + "/UI_Siginak_Rev2", DocsPaths.Root + "/UI_Siginak", FramesDir, DocsPaths.Root + "/UI_Rev5",
            Ek4Package + "/hedef", Ek4Package + "/capalar", Ek4Package + "/sahne",
        };

        /// <summary>Yol (dosya ya da klasör) korunan bir kanıt kökünün içinde mi.</summary>
        public static bool IsProtected(string path) => Under(path, Protected);

        /// <summary>Yol Rev3 setinin sert korumasının köklerinden birinde mi (<see cref="Evidence"/>).</summary>
        public static bool IsEvidence(string path) => Under(path, Evidence);

        static bool Under(string path, string[] roots)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string full = Normalize(Path.GetFullPath(path));
            foreach (var root in roots)
            {
                string r = Normalize(Path.GetFullPath(root));
                if (full == r || full.StartsWith(r + "/", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>Korunan yolsa açıklamalı istisna atar (Ek 4 ve Ek 5 paketi kendi iletisiyle; Revizyon 3 kanıtının iletisi değişmez).</summary>
        public static string Guard(string path)
        {
            if (Under(path, new[] { Ek4Package })) throw new InvalidOperationException("Rev6 çıktısı Ek 4 tasarım paketine yazılmaz: " + path);
            if (Under(path, new[] { Ek5Package })) throw new InvalidOperationException("Rev6 çıktısı Ek 5 tasarım paketine yazılmaz: " + path);
            if (IsProtected(path)) throw new InvalidOperationException("Rev6 çıktısı Revizyon 3 kanıtına yazılmaz: " + path);
            return path;
        }

        static string Normalize(string p) => p.Replace('\\', '/').TrimEnd('/');
    }
}
