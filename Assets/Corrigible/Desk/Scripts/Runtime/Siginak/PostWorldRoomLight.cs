using System;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// PostWorld katmanındaki ışıksız yüzeylerin oda ışığıyla sönmesi (Ek 4 · E2 7. adım düzeltmesi, K45/K17). Masadaki fişin PostWorld
    /// kâğıdı ve EVRAK dik levhası son işlemden sonra, ışıksız çizilir; açılışın kırpışmasında ve menüye dönüş karartmasında
    /// (<see cref="OpeningSequence"/>: siyah örtü 1 − ışık, ampul × ışık) oda ışığın karesiyle kararırken onlar yalnız örtüyle kararırdı
    /// (oda %25'teyken kâğıt %50). Sayaç plakaları gibi (<see cref="CounterPlate"/>) renkleri <see cref="TelexStrip.RoomLight"/> ile
    /// çarpılır: Graphic'lerde <c>color</c>, renderer'larda malzemenin <c>_BaseColor</c>'ı (MaterialPropertyBlock; ışık tamken blok
    /// kaldırılır, SRP toplu çizimi bozulmaz). Taban renkler ilk açılışta (ya da <see cref="Configure"/>'da) sahneden alınır; çalışma
    /// anında rengi başka kodun yazdığı yazılar (fişin verisi) buraya bağlanmaz. Yalnız görünüş; Edit modunda çalışmaz (sahne değeri aynı).
    /// </summary>
    public sealed class PostWorldRoomLight : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("Rengi oda ışığıyla çarpılan arayüz öğeleri (fişin kâğıdı, levhanın yazısı).")]
        [SerializeField] Graphic[] graphics = Array.Empty<Graphic>();
        [Tooltip("_BaseColor'ı oda ışığıyla çarpılan ışıksız renderer'lar (EVRAK levhası).")]
        [SerializeField] Renderer[] renderers = Array.Empty<Renderer>();

        Color[] graphicBase, rendererBase;
        MaterialPropertyBlock block;
        float laid = -1;

        /// <summary>Son uygulanan oda ışığı (0–1; henüz uygulanmadıysa −1).</summary>
        public float Applied => laid;
        public Graphic[] Graphics => graphics;
        public Renderer[] Renderers => renderers;

        /// <summary>Kurulum (tek seferlik editör kodu ve testler): öğeleri bağlar, taban renkleri bugünkü değerlerinden alır.</summary>
        public void Configure(Graphic[] g, Renderer[] r)
        {
            graphics = g ?? Array.Empty<Graphic>();
            renderers = r ?? Array.Empty<Renderer>();
            Capture();
        }

        void Awake()
        {
            if (graphicBase == null) Capture();
        }

        void Capture()
        {
            graphicBase = new Color[graphics.Length];
            for (int i = 0; i < graphics.Length; i++) graphicBase[i] = graphics[i] != null ? graphics[i].color : Color.white;
            rendererBase = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                var m = renderers[i] != null ? renderers[i].sharedMaterial : null;
                rendererBase[i] = m != null && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
            }
            laid = -1;
        }

        void LateUpdate()
        {
            float room = Mathf.Clamp01(TelexStrip.RoomLight);
            if (!Mathf.Approximately(room, laid)) Apply(room);
        }

        /// <summary>Renkleri taban × <paramref name="room"/> yapar (saydamlık aynı); 1'de renderer'ların bloğu kaldırılır.</summary>
        public void Apply(float room)
        {
            if (graphicBase == null) Capture();
            room = Mathf.Clamp01(room);
            laid = room;
            for (int i = 0; i < graphics.Length; i++)
            {
                if (graphics[i] == null) continue;
                var b = graphicBase[i];
                graphics[i].color = new Color(b.r * room, b.g * room, b.b * room, b.a);
            }
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (room >= 1) { r.SetPropertyBlock(null); continue; }
                block ??= new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                var b = rendererBase[i];
                block.SetColor(BaseColorId, new Color(b.r * room, b.g * room, b.b * room, b.a));
                r.SetPropertyBlock(block);
            }
        }
    }
}
