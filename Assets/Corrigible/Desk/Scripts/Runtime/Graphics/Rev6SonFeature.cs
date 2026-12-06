using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Corrigible.Desk
{
    /// <summary>
    /// Rev6Son geçişinin URP renderer özelliği (PROMPT_rev6_ek4 §2.6): URP'nin Full Screen Pass'i, ama yalnız <see cref="Rev6SonDriver"/>'ın
    /// sürdüğü kamerada ve o kameranın değerleriyle koşar. Değerler kameranın kendi komut akışında, geçişten hemen önce global özelliklere
    /// yazılır (<see cref="ValuesPass"/>); iki sahne kamerası aynı karede birbirinin değerini bozmaz. Sürücüsüz kameralar (Scene görünümü,
    /// kare çekicinin saydam zeminli arayüz kamerası, ek kameralar) ve değerleri sıfır olan pozlar geçişi hiç görmez: geçiş alfayı 1 yazar ve
    /// mercek/vinyet yalnız sahne kamerasına aittir (Overlay arayüzü geçişten sonra çizilir).
    /// </summary>
    public sealed class Rev6SonFeature : FullScreenPassRendererFeature
    {
        ValuesPass valuesPass;

        public override void Create()
        {
            base.Create();
            valuesPass = new ValuesPass();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!Rev6SonDriver.TryGet(renderingData.cameraData.camera, out var driver)) return;
            var values = driver.Now;
            if (values.IsIdentity) return;
            valuesPass ??= new ValuesPass();
            valuesPass.values = values;
            valuesPass.renderPassEvent = (RenderPassEvent)injectionPoint;
            // Aynı olaydaki geçişler eklenme sırasıyla koşar: önce değerler, sonra tam ekran geçişi
            renderer.EnqueuePass(valuesPass);
            base.AddRenderPasses(renderer, ref renderingData);
        }

        /// <summary>Kameranın değerlerini komut akışında global özelliklere yazan küçük geçiş.</summary>
        sealed class ValuesPass : ScriptableRenderPass
        {
            public Rev6Son.Values values;

            sealed class PassData
            {
                public Rev6Son.Values values;
            }

            public ValuesPass() => profilingSampler = new ProfilingSampler("Rev6Son değerleri");

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                using (var builder = renderGraph.AddUnsafePass<PassData>("Rev6Son değerleri", out var data))
                {
                    data.values = values;
                    builder.AllowPassCulling(false);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((PassData d, UnsafeGraphContext ctx) =>
                    {
                        var v = d.values;
                        ctx.cmd.SetGlobalFloat(Rev6Son.KId, v.k);
                        ctx.cmd.SetGlobalFloat(Rev6Son.CaId, v.ca);
                        ctx.cmd.SetGlobalFloat(Rev6Son.LiftId, v.lift);
                        ctx.cmd.SetGlobalFloat(Rev6Son.EdgeBlurId, v.edgeBlur);
                        ctx.cmd.SetGlobalFloat(Rev6Son.VigId, v.vig);
                        ctx.cmd.SetGlobalFloat(Rev6Son.GrainId, v.grain);
                        ctx.cmd.SetGlobalFloat(Rev6Son.SeedId, v.seed);
                    });
                }
            }
        }
    }
}
