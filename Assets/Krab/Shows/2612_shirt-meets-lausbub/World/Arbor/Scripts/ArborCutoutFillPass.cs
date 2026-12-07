using System.Collections.Generic;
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
    /// then paints the chosen ones over the camera's color (動), or shows the still frame (静). Enqueued per frame on
    /// the Arbor camera only. On request, also copies the ids into a texture of the caller's, to read back.
    /// </summary>
    internal sealed class ArborCutoutFillPass : ScriptableRenderPass
    {
        private static readonly int IdsId = Shader.PropertyToID("_ArborFillIds");
        private static readonly int IdsSizeId = Shader.PropertyToID("_ArborFillIdsSize");

        private readonly Material _material;
        private IReadOnlyList<IWorldCutoutSubjects> _subjects;
        private RTHandle _capture;

        public ArborCutoutFillPass(Material material)
        {
            _material = material;
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;

            // Reading the color back needs a texture, not the back buffer.
            requiresIntermediateTexture = true;
        }

        /// <summary>The size of the id texture last frame (the camera's, as rendered).</summary>
        public Vector2Int Size { get; private set; }

        /// <summary>True once the ids were copied into the capture given to Setup.</summary>
        public bool Captured { get; private set; }

        /// <param name="capture">R16_UNorm, of <see cref="Size"/>, to copy this frame's ids into; null for none.</param>
        public void Setup(IReadOnlyList<IWorldCutoutSubjects> subjects, RTHandle capture)
        {
            _subjects = subjects;
            _capture = capture;
            Captured = false;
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
            Size = new Vector2Int(colorDescription.width, colorDescription.height);

            using (var builder = renderGraph.AddRasterRenderPass<IdsData>("Arbor Fill Ids", out var passData))
            {
                passData.Subjects = _subjects;
                builder.SetRenderAttachment(ids, 0, AccessFlags.Write);
                builder.SetRenderAttachmentDepth(resourceData.activeDepthTexture, AccessFlags.Read);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (IdsData data, RasterGraphContext context) =>
                {
                    WorldCutoutSubjects.DrawIds(data.Subjects, context.cmd);
                });
            }

            if (_capture != null && _capture.rt && _capture.rt.width == Size.x && _capture.rt.height == Size.y)
            {
                renderGraph.AddCopyPass(ids, renderGraph.ImportTexture(_capture), passName: "Arbor Fill Ids Capture");
                Captured = true;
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
            public IReadOnlyList<IWorldCutoutSubjects> Subjects;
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
