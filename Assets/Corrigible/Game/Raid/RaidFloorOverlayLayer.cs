using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Ek5-G5 · zemin örtülerinin havuzu (<see cref="RaidFloorOverlays"/>; tasarımın <c>aboard8.js</c> :134): <see cref="RaidBoard3D"/>'nin işaret
    /// kökünde, bileşen değil (tahta her <see cref="RaidBoard3D.Build"/>'te yenisini kurar). <see cref="Begin"/> → <see cref="Put"/> … →
    /// <see cref="End"/> bir eşitlemenin örtülerini yazar, kullanılmayanlar gizlenir. Her örtü bir dayanak ve parça başına bir birim kare
    /// (<see cref="RaidDesignMarkLayer.UnitQuad"/>, dokunun üstü kuzeyde); doku, kırpım (<c>_BaseMap_ST</c>) ve saydamlık (<c>_BaseColor</c>)
    /// parça başına MaterialPropertyBlock'la, malzeme örtünün sırasınınki (ortak; Unlit Transparent, ZWrite kapalı, gölgesiz).
    /// </summary>
    public sealed class RaidFloorOverlayLayer
    {
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        readonly RaidFloorOverlays spec;
        readonly Transform root;
        readonly List<(Transform pivot, List<MeshRenderer> quads)> pool = new List<(Transform, List<MeshRenderer>)>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        int used;

        public RaidFloorOverlayLayer(RaidFloorOverlays spec, Transform root)
        {
            this.spec = spec ?? throw new ArgumentNullException(nameof(spec));
            this.root = root;
        }

        /// <summary>Son eşitlemede konan örtü sayısı.</summary>
        public int Count => used;

        /// <summary>Konan örtülerin görünen parçaları (testler okur; sıra <see cref="Put"/> sırası).</summary>
        public IEnumerable<MeshRenderer> Renderers
        {
            get
            {
                for (int i = 0; i < used; i++)
                    foreach (var r in pool[i].quads)
                        if (r.gameObject.activeSelf) yield return r;
            }
        }

        public void Begin() => used = 0;

        /// <summary>Örtüyü koyar (tahtanın düzleminde, işaret kökünün yerelinde; zemin y = 0). Doku, malzeme ya da kök yoksa null.</summary>
        public GameObject Put(RaidFloorOverlays.Overlay o)
        {
            var material = o != null ? spec.MaterialOf(o.Slot) : null;
            if (o == null || o.Texture == null || material == null || root == null || o.Quads.Count == 0) return null;
            if (used == pool.Count) pool.Add(New());
            var (pivot, quads) = pool[used++];
            pivot.name = "Floor overlay " + o.Kind;
            pivot.localPosition = new Vector3(0, o.Y, 0);
            pivot.localRotation = Quaternion.identity;
            pivot.localScale = Vector3.one;
            float half = Core.Baskin.N * 0.5f;
            for (int i = 0; i < o.Quads.Count; i++)
            {
                if (i == quads.Count) quads.Add(NewQuad(pivot));
                var q = o.Quads[i];
                var r = quads[i];
                r.sharedMaterial = material;
                r.transform.localPosition = new Vector3(q.X + q.W * 0.5f - half, 0, half - (q.Z + q.D * 0.5f));
                r.transform.localScale = new Vector3(q.W, 1, q.D);
                r.GetPropertyBlock(block);
                block.SetTexture(BaseMap, o.Texture);
                block.SetVector(BaseMapST, new Vector4(q.Uv.width, q.Uv.height, q.Uv.x, q.Uv.y));
                block.SetColor(BaseColor, new Color(1, 1, 1, o.Opacity));
                r.SetPropertyBlock(block);
                if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);
            }
            for (int i = o.Quads.Count; i < quads.Count; i++)
                if (quads[i].gameObject.activeSelf) quads[i].gameObject.SetActive(false);
            if (!pivot.gameObject.activeSelf) pivot.gameObject.SetActive(true);
            return pivot.gameObject;
        }

        public void End()
        {
            for (int i = used; i < pool.Count; i++)
                if (pool[i].pivot != null && pool[i].pivot.gameObject.activeSelf) pool[i].pivot.gameObject.SetActive(false);
        }

        (Transform, List<MeshRenderer>) New()
        {
            var pivot = new GameObject("Floor overlay");
            pivot.transform.SetParent(root, false);
            return (pivot.transform, new List<MeshRenderer>());
        }

        static MeshRenderer NewQuad(Transform pivot)
        {
            var go = new GameObject("Floor overlay quad", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(pivot, false);
            go.GetComponent<MeshFilter>().sharedMesh = RaidDesignMarkLayer.UnitQuad();
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return r;
        }
    }
}
