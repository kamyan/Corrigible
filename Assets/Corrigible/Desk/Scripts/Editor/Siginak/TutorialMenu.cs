using Corrigible.Desk.Bridge;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Geliştirme: doğrudan açılan DeskGame'in rehberli kurulmasını sağlar (21 Aralık 2026'dan beri rehber harekâta bağlıdır,
    /// Docs/OGRETICI-TASARIMI.md; menüden açılan oyunda seçim YENİ HAREKÂT'tadır). Eski bilgisayar başına ilerleme anahtarları da silinir.
    /// </summary>
    public static class TutorialMenu
    {
        [MenuItem("Corrigible/Eğitim/Eğitimi sıfırla")]
        static void Reset()
        {
            SiginakTutorial.Done = false;
            SiginakTutorial.PlanningDone = false;
            PlayerPrefs.DeleteKey(SiginakTutorial.PlanningSeedKey);
            PlayerPrefs.DeleteKey(SiginakTutorial.PlanningStepKey);
            PlayerPrefs.DeleteKey(SiginakTutorial.PlanningStepIdKey);
            PlayerPrefs.DeleteKey(SiginakTutorial.FirstNotesKey);
            PlayerPrefs.Save();
            Debug.Log("Eğitim sıfırlandı: doğrudan açılan bir sonraki yeni harekât rehberli kurulur.");
        }
    }
}
