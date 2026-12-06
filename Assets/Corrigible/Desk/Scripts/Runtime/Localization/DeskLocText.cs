using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Sabit arayüz metni (lejant, başlık, sütun adı): Türkçe kaynak saklanır, dil değişince <see cref="DeskLoc"/> ile çevrilir.
    /// Kaynak metin TMP'nin içindeki metindir (ilk açılışta alınır). Kaynak <c>metin@@bağlam</c> biçimindeyse (tablo anahtarı aynı dizgi)
    /// çeviri <see cref="DeskLoc.Ctx"/> ile yapılır; Türkçede "@@"dan önceki metin görünür (Ek 4 · E3 10e: damga rafının KABUL plakası
    /// <c>KABUL@@stamp</c> → EN ADMIT; tezgâh şablonu bağlamsız KABUL → ADMISSION).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class DeskLocText : MonoBehaviour
    {
        const string ContextMark = "@@";

        [SerializeField] string source;

        public string Source => source;

        /// <summary>Kaynağın bağlamı (<c>metin@@bağlam</c>'daki bağlam); yoksa null.</summary>
        public string Context { get { int at = At; return at < 0 ? null : source.Substring(at + ContextMark.Length); } }

        /// <summary>Kaynağın Türkçe metni (bağlam işareti olmadan).</summary>
        public string SourceText { get { int at = At; return at < 0 ? source : source.Substring(0, at); } }

        int At => string.IsNullOrEmpty(source) ? -1 : source.IndexOf(ContextMark, System.StringComparison.Ordinal);

        /// <summary>Kaynağın o anki dildeki metni (bağlamlı kaynakta <see cref="DeskLoc.Ctx"/>).</summary>
        public string Translated => Context == null ? DeskLoc.Instance.T(source) : DeskLoc.Instance.Ctx(Context, SourceText);

        void OnEnable()
        {
            var t = GetComponent<TMP_Text>();
            if (string.IsNullOrEmpty(source)) source = t.text;
            DeskLoc.Instance.Changed += Apply;
            Apply();
        }

        void OnDisable() => DeskLoc.Instance.Changed -= Apply;

        public void Apply()
        {
            if (!Application.isPlaying) return;   // Editörde kaynak metin görünür kalır
            DeskUi.SetText(GetComponent<TMP_Text>(), Translated);
        }
    }
}
