using UnityEngine;
using UnityEngine.SceneManagement;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskının yönlü ortam sondası (Ek5-I1b; Ek5-S174, Ek5-V408). Unity sahne dosyasına ortamın kipini (<c>AmbientMode.Custom</c>) yazar ama
    /// sondasını yazmaz: yeniden açılan sahne varsayılan sondayla gelir. Bu bileşenin tek işi, kendi sahnesi etkin olunca kayıtlı SH'ı
    /// (<c>light.ambient.probe</c>) <see cref="RenderSettings.ambientProbe"/>'a yazmaktır. Ortam ayarları sahne başınadır; yazma yalnız kendi
    /// sahnesi etkinken yapıldığı için odanın (DeskGame) ortamı hiç değişmez ve dönüşte geri yazılacak bir şey yoktur. Edit modda da çalışır:
    /// Scene görünümü ve kareler oyundaki ışığı görür (sahneyi kirletmez).
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class RaidAmbient : MonoBehaviour
    {
        [Tooltip("Baskının ortam sondası (light.ambient.probe; Art/Rev6/Ek5/Baskin/Env/e5_baskin_ortam_sh.asset).")]
        [SerializeField] Rev6AmbientSh ambient;

        public Rev6AmbientSh Ambient => ambient;

        void OnEnable()
        {
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.activeSceneChangedInEditMode += OnActiveSceneChanged;
#endif
            Write();
        }

        void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.activeSceneChangedInEditMode -= OnActiveSceneChanged;
#endif
        }

        // Sahne tek başına yüklenirken OnEnable etkin sahne değişmeden koşabilir
        void Start() => Write();

        void OnActiveSceneChanged(Scene from, Scene to) => Write();

        void Write()
        {
            if (ambient == null || gameObject.scene != SceneManager.GetActiveScene()) return;
            RenderSettings.ambientProbe = ambient.Probe;
        }
    }
}
