using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Runs <see cref="ArborPostEffect"/>'s material over the camera's color after URP's post-processing: into a
    /// temporary texture, then back. Enqueued per frame on one camera only, so the renderer asset is unchanged.
    /// </summary>
    internal sealed class ArborPostEffectPass : ScriptableRenderPass
    {
        private static readonly int SourceSizeId = Shader.PropertyToID("_SourceSize");

        private readonly Material _material;

        public ArborPostEffectPass(Material material)
        {
            _material = material;
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;

            // Reading the color back needs a texture, not the back buffer.
            requiresIntermediateTexture = true;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer) return;

            var target = frameData.Get<UniversalCameraData>().cameraTargetDescriptor;
            _material.SetVector(SourceSizeId,
                new Vector4(target.width, target.height, 1f / target.width, 1f / target.height));

            var source = resourceData.activeColorTexture;
            var description = renderGraph.GetTextureDesc(source);
            description.name = "Arbor Post Effect";
            description.clearBuffer = false;
            var temporary = renderGraph.CreateTexture(description);

            renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, temporary, _material, 0),
                "Arbor Post Effect");
            renderGraph.AddBlitPass(temporary, source, Vector2.one, Vector2.zero, passName: "Arbor Post Effect Copy");
        }
    }
}
