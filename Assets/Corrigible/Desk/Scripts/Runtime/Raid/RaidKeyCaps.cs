using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskının tuş başlıkları (21 Aralık 2026, geliştirici isteği: "baskındaki tuş kısaltmalarının göstergelerini kaldır"): L, ?, Alt, Esc, Enter
    /// ve Q/E/R başlıkları çizilmez; tuşların kendisi çalışır (<see cref="RaidHudView"/>). Yazının başlığı (tuş parçası) varsa o, yoksa yazı kapanır.
    /// Düğmenin kendisi olan başlık (KURALLAR kartının ? kapatıcısı) da kapanır: kart KURALLAR düğmesiyle ya da Esc ile kapanır.
    /// </summary>
    public static class RaidKeyCaps
    {
        public static void Hide(TMP_Text keyText)
        {
            if (keyText == null) return;
            var parent = keyText.transform.parent;
            var cap = parent != null ? parent.GetComponent<SteelPartGraphic>() : null;
            bool isCap = cap != null && (cap.Kind == SteelPartGraphic.PartKind.Key || cap.Kind == SteelPartGraphic.PartKind.GoKey);
            var go = isCap ? cap.gameObject : keyText.gameObject;
            if (go.activeSelf) go.SetActive(false);
        }

        public static void Hide(Component part)
        {
            if (part != null && part.gameObject.activeSelf) part.gameObject.SetActive(false);
        }
    }
}
