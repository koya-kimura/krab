using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// <see cref="ArborCutoutFill"/>'s pass: before depth of field, draws the subjects' ids with the camera's depth,
    /// then paints the chosen ones flat over the camera's color. Enqueued per frame on the Arbor camera only.
    /// </summary>
    internal sealed class ArborCutoutFillPass : ScriptableRenderPass
    {
        private static readonly int IdsId = Shader.PropertyToID("_ArborFillIds");
        private static readonly int IdsSizeId = Shader.PropertyToID("_ArborFillIdsSize");

        private readonly Material _material;
        private ArborFauna _fauna;
        private ArborForest _forest;

        public ArborCutoutFillPass(Material material)
        {
            _material = material;
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;

            // Reading the color back needs a texture, not the back buffer.
            requiresIntermediateTexture = true;
        }

        public void Setup(ArborFauna fauna, ArborForest forest)
        {
            _fauna = fauna;
            _forest = forest;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer) return;

            var source = resourceData.activeColorTexture;
            var colorDescription = renderGraph.GetTextureDesc(source);
            var idsDescription = new TextureDesc(colorDescription.width, colorDescription.height)
            {
                colorFormat = GraphicsFormat.R16_UNorm,
                filterMode = FilterMode.Point,
                clearBuffer = true,
                clearColor = Color.clear,
                name = "Arbor Fill Ids"
            };
            var ids = renderGraph.CreateTexture(idsDescription);

            using (var builder = renderGraph.AddRasterRenderPass<IdsData>("Arbor Fill Ids", out var passData))
            {
                passData.Fauna = _fauna;
                passData.Forest = _forest;
                builder.SetRenderAttachment(ids, 0, AccessFlags.Write);
                builder.SetRenderAttachmentDepth(resourceData.activeDepthTexture, AccessFlags.Read);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (IdsData data, RasterGraphContext context) =>
                {
                    if (data.Forest) data.Forest.DrawIds(context.cmd);
                    if (data.Fauna) data.Fauna.DrawIds(context.cmd);
                });
            }

            colorDescription.name = "Arbor Fill";
            colorDescription.clearBuffer = false;
            var painted = renderGraph.CreateTexture(colorDescription);
            using (var builder = renderGraph.AddRasterRenderPass<PaintData>("Arbor Fill Paint", out var passData))
            {
                passData.Material = _material;
                passData.Source = source;
                passData.Ids = ids;
                passData.Size = new Vector4(colorDescription.width, colorDescription.height, 0f, 0f);
                builder.UseTexture(source);
                builder.UseTexture(ids);
                builder.SetRenderAttachment(painted, 0, AccessFlags.Write);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PaintData data, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalTexture(IdsId, data.Ids);
                    context.cmd.SetGlobalVector(IdsSizeId, data.Size);
                    Blitter.BlitTexture(context.cmd, data.Source, new Vector4(1f, 1f, 0f, 0f), data.Material, 0);
                });
            }

            renderGraph.AddBlitPass(painted, source, Vector2.one, Vector2.zero, passName: "Arbor Fill Copy");
        }

        private sealed class IdsData
        {
            public ArborFauna Fauna;
            public ArborForest Forest;
        }

        private sealed class PaintData
        {
            public Material Material;
            public TextureHandle Source;
            public TextureHandle Ids;
            public Vector4 Size;
        }
    }
}
