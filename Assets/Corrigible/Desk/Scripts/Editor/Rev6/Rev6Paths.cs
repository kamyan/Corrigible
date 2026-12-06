using System;
using System.IO;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Rev6 araçlarının çıktı yolları ve koruması: Rev6 çıktısı Revizyon 3 kanıt klasörlerine (Docs/UI_Siginak_Rev3: A10 ölçümleri,
    /// screens_unity_rev3) asla yazılmaz.
    /// </summary>
    public static class Rev6Paths
    {
        public const string ReportDir = "Docs/UI_Rev6/rapor";
        public const string FramesDir = "Docs/UI_Rev6/uygulama_kareleri";
        /// <summary>Paket kökü (hedef kareler ve kart dizini buna göre).</summary>
        public const string PackageRoot = "Docs/UI_Rev6/uygulama/SonSalter_Rev6_Unity";
        public const string CardIndexPath = PackageRoot + "/notlar/kart_dizini.json";

        /// <summary>Ek 4 ("tasarımın aynısı") kökü: paket, Unity kareleri ve aşama raporları.</summary>
        public const string Ek4Root = "Docs/UI_Rev6/uygulama_ek4";
        /// <summary>Ek 4 paketi (PROMPT_rev6_ek4.md, hedef/, capalar/, kartlar/, sahne/, glb/, araclar/ …).</summary>
        public const string Ek4Package = Ek4Root + "/SonSalter_Rev6_Ek4";
        /// <summary>Ek 4 kareleri (PROMPT_rev6_ek4 §3.1: <c>unity/&lt;kart&gt;.png</c>).</summary>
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

        /// <summary>Korunan Revizyon 3 kanıt kökleri.</summary>
        public static readonly string[] Protected = { "Docs/UI_Siginak_Rev3", "Docs/UI_Siginak_Rev2", "Docs/UI_Siginak" };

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
            "Docs/UI_Siginak_Rev3", "Docs/UI_Siginak_Rev2", "Docs/UI_Siginak", FramesDir, "Docs/UI_Rev5",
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

        /// <summary>Korunan yolsa açıklamalı istisna atar.</summary>
        public static string Guard(string path)
        {
            if (IsProtected(path)) throw new InvalidOperationException("Rev6 çıktısı Revizyon 3 kanıtına yazılmaz: " + path);
            return path;
        }

        static string Normalize(string p) => p.Replace('\\', '/').TrimEnd('/');
    }
}
