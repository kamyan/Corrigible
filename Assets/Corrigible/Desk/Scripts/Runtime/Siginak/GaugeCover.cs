using System;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Duvardaki bir göstergenin kumaş örtüsü (SonSalter_IlkSaatler PROMPT §8): önce altındaki kırmızı ışık yanıp söner, sonra kumaş iner. Hazır pozlar
    /// (<c>gosterge_ortuleri.glb</c>, 30 poz/s) sırayla değişir; aynı anda bir ağ çizilir. Ne zaman ineceğine bağlayıcı karar verir
    /// (SiginakGauges), saati de onundur: burası yalnız o andaki hâli çizer.
    /// </summary>
    public sealed class GaugeCover : MonoBehaviour
    {
        [SerializeField] MeshFilter filter;
        [SerializeField] Renderer cloth;
        [Tooltip("Örtünün altından sızan kırmızı ışık (isaret_hale.png, toplamalı).")]
        [SerializeField] Renderer glow;
        [Tooltip("00 duran örtü; sonuncusunda kumaş sayaç rayının arkasında kaybolmuştur.")]
        [SerializeField] Mesh[] poses = Array.Empty<Mesh>();
        [Tooltip("deskCue.gaugeCover.lightSizeM altındaki anahtar.")]
        [SerializeField] string size = "alarm";

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;

        public int PoseCount => poses.Length;
        public Mesh PoseMesh(int i) => poses[i];
        /// <summary>Çizilen poz; örtü kalktıysa −1.</summary>
        public int Pose { get; private set; } = -1;
        /// <summary>Kırmızı ışığın o andaki şiddeti (0–1).</summary>
        public float Glow { get; private set; }

        static float Num(string key, float fallback) => SiginakTheme.Active != null ? SiginakTheme.Active.NumberOf("deskCue.gaugeCover." + key, fallback) : fallback;
        public static float LightSeconds => Num("lightS", 0.87f);
        public static float FallSeconds => Num("fallS", 0.53f);

        /// <summary>Örtü yerinde.</summary>
        public void Rest() { SetPose(0); SetGlow(0); }

        /// <summary>Gösterge açık: kumaş yok.</summary>
        public void Off() { SetPose(-1); SetGlow(0); }

        /// <summary>Açılışın <paramref name="t"/>. saniyesi: ışık, sonra iniş, sonra hiçbir şey.</summary>
        public void Step(float t)
        {
            float light = LightSeconds, fall = t - light;
            if (fall < 0)
            {
                SetPose(0);
                float s = Mathf.Sin(Mathf.PI * Mathf.Max(1, Num("lightBlinks", 2)) * t / light);
                SetGlow(s * s);
                return;
            }
            SetGlow(0);
            SetPose(fall >= FallSeconds ? -1 : Mathf.Min(poses.Length - 1, Mathf.FloorToInt(fall / FallSeconds * poses.Length)));
        }

        void SetPose(int pose)
        {
            Pose = poses.Length == 0 ? -1 : pose;
            bool on = Pose >= 0;
            if (cloth != null && cloth.enabled != on) cloth.enabled = on;
            if (on && filter != null && filter.sharedMesh != poses[Pose]) filter.sharedMesh = poses[Pose];
        }

        void SetGlow(float level)
        {
            Glow = level;
            if (glow == null) return;
            bool on = level > 0;
            if (glow.enabled != on) glow.enabled = on;
            if (!on || SiginakTheme.Active == null) return;
            glow.transform.localScale = Vector3.one * Num("lightSizeM." + size, 0.39f);
            var c = SiginakTheme.Active.ColorOf("deskCue.gaugeCover.lightColor");
            c.a = level * Num("lightAlpha", 0.5f);
            block ??= new MaterialPropertyBlock();
            block.SetColor(BaseColor, c);
            glow.SetPropertyBlock(block);
        }
    }
}
