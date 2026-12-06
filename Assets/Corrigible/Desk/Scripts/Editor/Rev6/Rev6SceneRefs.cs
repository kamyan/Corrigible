using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Ek 4 · E1 ortak yardımcıları (E1_plan §0, §1c Adım 4).
    /// <list type="bullet">
    /// <item><see cref="RefsInto"/>: bir kökü kapatmadan önce ref taraması. Sahnedeki bileşenlerin serileştirilmiş nesne bağlarını gezer;
    /// kökün dışındaki bir bileşenden kökün kendisine ya da altındaki bir nesneye giden her bağı listeler. Liste boş değilse kök kapatılmaz
    /// (kapatılırsa DeskTarget, çarpıştırıcı, TimeClock/ShiftSwitch bağları sessizce kırılır; PlayMode testleri ışın atmadığı için yakalamaz).</item>
    /// <item><see cref="PlaceLike"/>: kopya yöntemi. Hareketli parçanın kopyası GLB düğümünün dünya pozuna ve dünya ölçeğine oturur; pivot
    /// dinlenme değerindeyken dinlenme karesi GLB ile aynı olur.</item>
    /// </list>
    /// </summary>
    public static class Rev6SceneRefs
    {
        /// <summary>
        /// Kökün dışından köke (ya da altına) giden serileştirilmiş bağlar: "sahip yolu · bileşen · özellik → hedef yolu". Transform'ların
        /// ebeveyn/çocuk bağları sayılmaz; eksik betikler atlanır. Kök sahnede değilse boş liste.
        /// </summary>
        public static List<string> RefsInto(GameObject root)
        {
            var found = new List<string>();
            if (root == null || !root.scene.IsValid()) return found;
            var rootT = root.transform;
            foreach (var top in root.scene.GetRootGameObjects())
            {
                foreach (var c in top.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || c is Transform || IsUnder(c.transform, rootT)) continue;
                    var so = new SerializedObject(c);
                    var p = so.GetIterator();
                    while (p.Next(true))
                    {
                        if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                        var target = p.objectReferenceValue;
                        if (target == null || p.name == "m_Script") continue;
                        var t = TransformOf(target);
                        if (t == null || !IsUnder(t, rootT)) continue;
                        found.Add(PathOf(c.transform) + " · " + c.GetType().Name + " · " + p.propertyPath + " → " + PathOf(t) +
                                  (target is Component ? " (" + target.GetType().Name + ")" : ""));
                    }
                }
            }
            return found;
        }

        /// <summary><see cref="RefsInto"/> sonucunu tek metin olarak (boşsa "bağ yok").</summary>
        public static string Describe(GameObject root)
        {
            var refs = RefsInto(root);
            if (refs.Count == 0) return "bağ yok";
            var sb = new StringBuilder();
            sb.Append(refs.Count).Append(" bağ:");
            foreach (var r in refs) sb.Append("\n  ").Append(r);
            return sb.ToString();
        }

        /// <summary>
        /// Kopyayı düğümün dünya pozuna oturtur: konum ve dönüş aynı, yerel ölçek dünya ölçeği <c>node.lossyScale</c> olacak biçimde
        /// (ebeveynin dünya ölçeğine bölünür; ebeveyn birim tutucuysa yerel ölçek = düğümün dünya ölçeği).
        /// </summary>
        public static void PlaceLike(Transform copy, Transform node)
        {
            copy.SetPositionAndRotation(node.position, node.rotation);
            var s = node.lossyScale;
            var ps = copy.parent != null ? copy.parent.lossyScale : Vector3.one;
            copy.localScale = new Vector3(Div(s.x, ps.x), Div(s.y, ps.y), Div(s.z, ps.z));
        }

        static float Div(float a, float b) => Mathf.Abs(b) < 1e-8f ? a : a / b;

        static Transform TransformOf(Object o) => o is GameObject go ? go.transform : o is Component c ? c.transform : null;

        static bool IsUnder(Transform t, Transform root)
        {
            for (var x = t; x != null; x = x.parent)
                if (x == root) return true;
            return false;
        }

        static string PathOf(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (var x = t.parent; x != null; x = x.parent) sb.Insert(0, x.name + "/");
            return sb.ToString();
        }
    }
}
