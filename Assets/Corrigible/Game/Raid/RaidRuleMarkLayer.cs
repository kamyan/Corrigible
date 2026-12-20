using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Ek5-G4b · şart işareti düzlemlerinin havuzu (<see cref="RaidRuleMarks"/>, <c>aboard8.js</c> :152): <see cref="RaidBoard3D"/>'nin işaret
    /// kökünde, bileşen değil (tahta her <see cref="RaidBoard3D.Build"/>'te yenisini kurar). <see cref="Begin"/> → <see cref="Put"/> … →
    /// <see cref="End"/> bir eşitlemenin düzlemlerini yazar, kullanılmayanlar gizlenir. Her düzlem iki parça: dayanak (konum, dönüş; tahtanın
    /// titreşimi ölçeğini oynatır) ve onun altında birim kare (w × d × <c>scale</c>; <see cref="RaidDesignMarkLayer.UnitQuad"/>, tuvalin üstü
    /// +z'de). Doku düzlem başına MaterialPropertyBlock'la (_BaseMap); malzeme ortak (Unlit Transparent, ZWrite kapalı, gölgesiz).
    /// z yönündeki düzlem (tasarımın <c>zdir</c>'i) y ekseninde +90° döner: tuvalin sağı güneye (−z), üstü doğuya (+x).
    /// </summary>
    public sealed class RaidRuleMarkLayer
    {
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        readonly RaidRuleMarks spec;
        readonly Transform root;
        readonly List<(Transform pivot, Transform quad, MeshRenderer renderer)> pool = new List<(Transform, Transform, MeshRenderer)>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        int used;

        public RaidRuleMarkLayer(RaidRuleMarks spec, Transform root)
        {
            this.spec = spec ?? throw new ArgumentNullException(nameof(spec));
            this.root = root;
        }

        /// <summary>Son eşitlemede konan düzlem sayısı.</summary>
        public int Count => used;

        /// <summary>Konan düzlemlerin çiziciler (testler okur; sıra <see cref="Put"/> sırası).</summary>
        public IEnumerable<MeshRenderer> Renderers
        {
            get { for (int i = 0; i < used; i++) yield return pool[i].renderer; }
        }

        public void Begin() => used = 0;

        /// <summary>Türün pafta üstünden yüksekliği (<see cref="RaidRuleMarks"/>).</summary>
        public float HeightOf(RaidRuleMarkLayout.Height h) => h switch
        {
            RaidRuleMarkLayout.Height.Belt => spec.yBelt,
            RaidRuleMarkLayout.Height.Flood => spec.yFlood,
            RaidRuleMarkLayout.Height.Stop => spec.yStop,
            _ => spec.y,
        };

        /// <summary>
        /// Düzlemi koyar: merkezi kapladığı karelerin ortası, yüksekliği <paramref name="baseY"/> (karenin üst yüzü; zemin 0) + türün y'si.
        /// Doku yoksa ya da kök yoksa null (tahta vektör çizime düşer).
        /// </summary>
        public GameObject Put(RaidRuleMarkLayout.Plane plane, Texture2D texture, float baseY = 0)
        {
            if (texture == null || root == null || spec.material == null) return null;
            if (used == pool.Count) pool.Add(New());
            var (pivot, quad, renderer) = pool[used++];
            var c = RaidBoard3D.W(plane.X + (plane.W - 1) * 0.5f, plane.Y + (plane.D - 1) * 0.5f);
            pivot.localPosition = new Vector3(c.x, baseY + HeightOf(plane.Height), c.z);
            pivot.localRotation = plane.AlongY ? Quaternion.Euler(0, 90, 0) : Quaternion.identity;
            pivot.localScale = Vector3.one;
            float s = spec.scale;
            quad.localScale = plane.AlongY ? new Vector3(plane.D * s, 1, plane.W * s) : new Vector3(plane.W * s, 1, plane.D * s);
            renderer.GetPropertyBlock(block);
            block.SetTexture(BaseMap, texture);
            renderer.SetPropertyBlock(block);
            if (!pivot.gameObject.activeSelf) pivot.gameObject.SetActive(true);
            return pivot.gameObject;
        }

        public void End()
        {
            for (int i = used; i < pool.Count; i++)
                if (pool[i].pivot != null && pool[i].pivot.gameObject.activeSelf) pool[i].pivot.gameObject.SetActive(false);
        }

        (Transform, Transform, MeshRenderer) New()
        {
            var pivot = new GameObject("Rule mark");
            pivot.transform.SetParent(root, false);
            var go = new GameObject("Rule mark quad", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(pivot.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = RaidDesignMarkLayer.UnitQuad();
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = spec.material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return (pivot.transform, go.transform, r);
        }
    }
}
