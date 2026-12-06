using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Ek 4 · E1 (menü dolabı, V6): kapalı ve açık dolap iki ayrı GLB'dir. Bu bileşen dolabın iç kökünde (<c>SettingsCabinet.interior</c>)
    /// durur: iç kök açılınca (kamera hareketinin ilk karesi) kapalı modeli gizler, kapanınca (kapak 0°'ye inince) geri açar.
    /// <see cref="SettingsCabinet"/> yalnız iç kökü açıp kapadığı için ortak sınıf değişmez; odadaki dolapta bu bileşen yoktur.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CabinetClosedModel : MonoBehaviour
    {
        [Tooltip("Kapalı dolabın modeli (iç kök açıkken gizlenir; iç kökün dışında, kardeş olmalı).")]
        [SerializeField] GameObject closedModel;

        public GameObject ClosedModel => closedModel;

        void OnEnable() => Set(false);

        void OnDisable() => Set(true);

        void Set(bool visible)
        {
            if (closedModel != null && closedModel.activeSelf != visible) closedModel.SetActive(visible);
        }
    }
}
