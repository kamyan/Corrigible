namespace Corrigible.EditorTools
{
    /// <summary>
    /// Belgelerin yeri. <c>Docs</c> 20 Aralık 2026'dan beri Unity projesinin (git deposunun) içinde değil, yanındadır:
    /// <c>Corrigible/Corrigible</c> proje, <c>Corrigible/Docs</c> belgeler, tasarım paketleri ve kareler. Editör araçlarının ve testlerin
    /// Docs yolları buradan kurulur; yorumlardaki <c>Docs/…</c> aynı klasörü anlatır.
    /// </summary>
    public static class DocsPaths
    {
        /// <summary>Docs klasörü, proje köküne (editörün çalışma klasörüne) göre.</summary>
        public const string Root = "../Docs";
    }
}
