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
    /// The cutout's pass on the world camera, after its screen effects (fog, grade, blur), so colors stay clean:
    /// <list type="number">
    /// <item>draws the subjects' ids with the camera's depth (and on request copies them, to read back);</item>
    /// <item>composes the frame (静: holes, plain color, shifted subjects; 動: as it is) and the layer mask, which
    /// says per pixel how much is the subject layer and of which kind;</item>
    /// <item>runs the layer effects (<see cref="ArborLayerEffects"/>) over it, the background's and the subjects'
    /// apart, back into the camera's color.</item>
    /// </list>
    /// Enqueued per frame on the world camera only.
    /// </summary>
    internal sealed class ArborCutoutFillPass : ScriptableRenderPass
    {
        private static readonly int IdsId = Shader.PropertyToID("_ArborFillIds");
        private static readonly int IdsSizeId = Shader.PropertyToID("_ArborFillIdsSize");
        private static readonly int LayerMaskId = Shader.PropertyToID("_ArborLayerMask");
        private static readonly int ColorEncodedId = Shader.PropertyToID("_ArborColorEncoded");

        private readonly Material _compose;
        private Material _effects;
        private IReadOnlyList<IWorldCutoutSubjects> _subjects;
        private RTHandle _capture;

        public ArborCutoutFillPass(Material compose)
        {
            _compose = compose;
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;

            // Reading the color back needs a texture, not the back buffer.
            requiresIntermediateTexture = true;
        }

        /// <summary>The size of the id texture last frame (the camera's, as rendered).</summary>
        public Vector2Int Size { get; private set; }

        /// <summary>True once the ids were copied into the capture given to Setup.</summary>
        public bool Captured { get; private set; }

        /// <param name="capture">R16_UNorm, of <see cref="Size"/>, to copy this frame's ids into; null for none.</param>
        /// <param name="effects">The layer effects' material; null to leave the composed frame as it is.</param>
        public void Setup(IReadOnlyList<IWorldCutoutSubjects> subjects, RTHandle capture, Material effects)
        {
            _subjects = subjects;
            _capture = capture;
            _effects = effects;
            Captured = false;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer) return;

            var source = resourceData.activeColorTexture;
            var colorDescription = renderGraph.GetTextureDesc(source);
            Size = new Vector2Int(colorDescription.width, colorDescription.height);

            // After post-processing into a target that is neither sRGB nor float, URP has already encoded the colors
            // to sRGB, so the colors drawn here (plain, fill, lines) must be encoded too.
            var format = colorDescription.colorFormat;
            var encoded = QualitySettings.activeColorSpace == ColorSpace.Linear && !GraphicsFormatUtility.IsSRGBFormat(format) &&
                          !GraphicsFormatUtility.IsHalfFormat(format) && !GraphicsFormatUtility.IsIEEE754Format(format);
            var ids = renderGraph.CreateTexture(new TextureDesc(Size.x, Size.y)
            {
                colorFormat = GraphicsFormat.R16_UNorm,
                filterMode = FilterMode.Point,
                clearBuffer = true,
                clearColor = Color.clear,
                name = "Arbor Fill Ids"
            });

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

            colorDescription.name = "Arbor Fill Composed";
            colorDescription.clearBuffer = false;
            var composed = renderGraph.CreateTexture(colorDescription);
            var mask = renderGraph.CreateTexture(new TextureDesc(Size.x, Size.y)
            {
                colorFormat = GraphicsFormat.R8G8_UNorm,
                filterMode = FilterMode.Point,
                name = "Arbor Layer Mask"
            });
            using (var builder = renderGraph.AddRasterRenderPass<ComposeData>("Arbor Fill Compose", out var passData))
            {
                passData.Material = _compose;
                passData.Source = source;
                passData.Ids = ids;
                passData.Size = new Vector4(Size.x, Size.y, 0f, 0f);
                passData.Encoded = encoded ? 1f : 0f;
                builder.UseTexture(source);
                builder.UseTexture(ids);
                builder.SetRenderAttachment(composed, 0, AccessFlags.Write);
                builder.SetRenderAttachment(mask, 1, AccessFlags.Write);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (ComposeData data, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalTexture(IdsId, data.Ids);
                    context.cmd.SetGlobalVector(IdsSizeId, data.Size);
                    context.cmd.SetGlobalFloat(ColorEncodedId, data.Encoded);
                    Blitter.BlitTexture(context.cmd, data.Source, new Vector4(1f, 1f, 0f, 0f), data.Material, 0);
                });
            }

            if (!_effects)
            {
                renderGraph.AddBlitPass(composed, source, Vector2.one, Vector2.zero, passName: "Arbor Fill Copy");
                return;
            }

            using (var builder = renderGraph.AddRasterRenderPass<EffectsData>("Arbor Layer Effects", out var passData))
            {
                passData.Material = _effects;
                passData.Composed = composed;
                passData.Mask = mask;
                builder.UseTexture(composed);
                builder.UseTexture(mask);
                builder.SetRenderAttachment(source, 0, AccessFlags.Write);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (EffectsData data, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalTexture(LayerMaskId, data.Mask);
                    Blitter.BlitTexture(context.cmd, data.Composed, new Vector4(1f, 1f, 0f, 0f), data.Material, 0);
                });
            }
        }

        private sealed class IdsData
        {
            public IReadOnlyList<IWorldCutoutSubjects> Subjects;
        }

        private sealed class ComposeData
        {
            public Material Material;
            public TextureHandle Source;
            public TextureHandle Ids;
            public Vector4 Size;
            public float Encoded;
        }

        private sealed class EffectsData
        {
            public Material Material;
            public TextureHandle Composed;
            public TextureHandle Mask;
        }
    }
}
