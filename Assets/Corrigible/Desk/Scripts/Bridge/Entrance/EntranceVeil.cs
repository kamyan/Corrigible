using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Menüden masaya geçişin örtüsü (Rev6 M3; Ek 4 · E1 8d tur 25). Tasarımın dizi panosu 3. adımda siyahı ve "CORRIGIBLE" (oyunun adı) hayaletini
    /// 1,2 s'ye dek gösterir, 4. adımda masa lambası yanar. Menü sahnesi DeskGame etkinleşince (siyahta, yükleme bitince) boşalır; hayalet onunla
    /// gitmesin diye <see cref="EntranceController"/> sahne geçişinden hemen önce örtüyü (Fade ve çocuğu hayalet) çalışma anında kurulan
    /// kendi Overlay tuvaline taşır (<see cref="HandOver"/>; sahneler arası, en üstte). Kayıttan devamda <see cref="SiginakBriefing"/>
    /// örtüyü alır (<see cref="Hold"/>) ve açılışın saati başlayınca masa lambasının yandığı ana bırakır (<see cref="ReleaseAt"/>; damgadan
    /// deskLampAtS, sahne geç oturursa saatin başından deskAt), yeni harekâtta hemen kaldırır
    /// (<see cref="Release"/>; emir belgeli açılış değişmez, S6). Örtüyü kimse almazsa yeni sahnenin üçüncü karesinde kendiliğinden
    /// kalkar. Sahnede durmaz, Giris ve DeskGame dosyaları değişmez; oyun durumuna dokunmaz.
    /// </summary>
    public sealed class EntranceVeil : MonoBehaviour
    {
        static EntranceVeil current;

        Scene home;
        bool claimed;
        float releaseAt = float.MaxValue;
        int framesAway;

        /// <summary>Örtü sahneler arasında taşınıyor mu.</summary>
        public static bool Held => current != null;

        /// <summary>
        /// Örtüyü (<paramref name="fade"/> ve çocukları) sahneler arası yeni bir Overlay tuvaline taşır. Ölçekleyici menünün kök tuvalinden
        /// kopyalanır (hayaletin yeri ve puntosu 1920 × 1080 referansında aynı kalır); örtü ve iç tuvali en üste sıralanır (DeskGame'in
        /// arayüzünü de örter). Örtünün kendi tuvalinin ayarları (vertexColorAlwaysGammaSpace) korunur.
        /// </summary>
        public static void HandOver(Image fade)
        {
            if (fade == null || current != null) return;
            var source = fade.canvas != null ? fade.canvas.rootCanvas : null;
            var go = new GameObject("Örtü (menüden masaya)", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            var scaler = go.AddComponent<CanvasScaler>();
            var from = source != null ? source.GetComponent<CanvasScaler>() : null;
            if (from != null)
            {
                scaler.uiScaleMode = from.uiScaleMode;
                scaler.referenceResolution = from.referenceResolution;
                scaler.screenMatchMode = from.screenMatchMode;
                scaler.matchWidthOrHeight = from.matchWidthOrHeight;
                scaler.referencePixelsPerUnit = from.referencePixelsPerUnit;
            }
            fade.transform.SetParent(go.transform, false);
            var inner = fade.GetComponent<Canvas>();
            if (inner != null) inner.sortingOrder = short.MaxValue;
            DontDestroyOnLoad(go);
            current = go.AddComponent<EntranceVeil>();
            current.home = SceneManager.GetActiveScene();
        }

        /// <summary>
        /// Örtü alınır, kalkış anı sonra verilir (<see cref="ReleaseAt"/>; DeskGame'in açılışı oturunca). Verilmezse en çok
        /// <paramref name="maxSeconds"/> sonra kalkar.
        /// </summary>
        public static void Hold(float maxSeconds) => ReleaseAt(Time.unscaledTime + Mathf.Max(0, maxSeconds));

        /// <summary>Örtü <paramref name="unscaledTime"/>'da (Time.unscaledTime) kalkar; o ana dek yeni sahnenin açılışını örter.</summary>
        public static void ReleaseAt(float unscaledTime)
        {
            if (current == null) return;
            current.claimed = true;
            current.releaseAt = unscaledTime;
        }

        /// <summary>Örtüyü hemen kaldırır (yoksa bir şey yapmaz).</summary>
        public static void Release()
        {
            if (current == null) return;
            Destroy(current.gameObject);
            current = null;
        }

        void Update()
        {
            if (claimed)
            {
                if (Time.unscaledTime >= releaseAt) Release();
                return;
            }

            // Yeni sahne örtüyü almadıysa (menüsüz akış, hata) siyahta kalınmaz
            if (SceneManager.GetActiveScene() != home && ++framesAway > 2) Release();
        }

        void OnDestroy()
        {
            if (current == this) current = null;
        }
    }
}
