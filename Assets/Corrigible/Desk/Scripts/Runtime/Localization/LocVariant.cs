using System;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Dile göre değişen yüzeyler (Ek 4 · E1 adım 4, K16): İngilizce metin Türkçesinden uzunsa punto küçülmez, yazının durduğu yüzey
    /// genişler (PROMPT §2.8). Her girdi bir düğümün yerel ölçeğini (TR ↔ EN), bir renderer'ın malzemesini (3 dilimli EN dokusu:
    /// perçin ve kenarlar gerilmez) ve yalnız bir dilde görünen nesneleri (CAUTION kutusu; başlık damlaları 23 Aralık 2026'dan beri iki dilde görünür, oyunun adı
    /// her dilde CORRIGIBLE) değiştirir. Değerler sahnede
    /// ya da prefab'ta durur, belgesi <c>menu.rev6.en</c> tokenıdır. Oyunda Awake'te ve <see cref="DeskLoc.Changed"/>'de uygulanır; editörde
    /// çalışmaz (kayıtlı hâl Türkçedir). Yazının kendisini <see cref="DeskLocText"/> çevirir.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LocVariant : MonoBehaviour
    {
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("Ölçeği dile göre değişen düğüm (boşsa ölçeğe dokunulmaz).")]
            public Transform target;
            public Vector3 trScale = Vector3.one, enScale = Vector3.one;
            [Tooltip("Malzemesi dile göre değişen renderer (boşsa ya da malzemelerden biri boşsa dokunulmaz).")]
            public Renderer renderer;
            public Material trMat, enMat;
            [Tooltip("Yalnız İngilizcede görünen nesne.")]
            public GameObject enOnly;
            [Tooltip("Yalnız Türkçede görünen nesne.")]
            public GameObject trOnly;
        }

        [SerializeField] Entry[] entries = Array.Empty<Entry>();

        public int Count => entries.Length;
        public Entry At(int i) => entries[i];

        void Awake()
        {
            DeskLoc.Instance.Changed += Apply;
            Apply();
        }

        void OnDestroy() => DeskLoc.Instance.Changed -= Apply;

        void Apply() => Apply(DeskLoc.Instance.Lang == DeskLang.En);

        /// <summary>Girdileri verilen dile kurar (testler editörde de çağırır).</summary>
        public void Apply(bool english)
        {
            foreach (var e in entries)
            {
                if (e == null) continue;
                if (e.target != null) e.target.localScale = english ? e.enScale : e.trScale;
                if (e.renderer != null && e.trMat != null && e.enMat != null) e.renderer.sharedMaterial = english ? e.enMat : e.trMat;
                if (e.enOnly != null && e.enOnly.activeSelf != english) e.enOnly.SetActive(english);
                if (e.trOnly != null && e.trOnly.activeSelf == english) e.trOnly.SetActive(!english);
            }
        }
    }
}
