using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Cutout
{
    /// <summary>
    /// The look's pass on the world camera, after its screen effects (fog, grade, blur):
    /// <list type="number">
    /// <item>draws the subjects' ids with the camera's depth;</item>
    /// <item>runs <see cref="ArborLayerEffects"/>' look over the frame (from the ids and the depth: paint, shade,
    /// lines, mosaic, stretch) and the layer mask (1 where the subject layer is);</item>
    /// <item>feedback: lays the subject layer over its kept trails (two textures in turn) and the trails over the
    /// background;</item>
    /// <item>holds frames: the whole frame, the background or the subjects drawn from the frame kept last.</item>
    /// </list>
    /// Enqueued per frame on the world camera only.
    /// </summary>
    internal sealed class ArborCutoutFillPass : ScriptableRenderPass, IDisposable
    {
        private const int EffectsPass = 0;
        private const int HoldPass = 1;
        private const int FeedbackPass = 2;

        private static readonly int IdsId = Shader.PropertyToID("_ArborFillIds");
        private static readonly int IdsSizeId = Shader.PropertyToID("_ArborFillIdsSize");
        private static readonly int DepthId = Shader.PropertyToID("_ArborDepth");
        private static readonly int LayerMaskId = Shader.PropertyToID("_ArborLayerMask");
        private static readonly int HeldId = Shader.PropertyToID("_ArborHeld");
        private static readonly int HeldMaskId = Shader.PropertyToID("_ArborHeldMask");
        private static readonly int FeedbackPreviousId = Shader.PropertyToID("_ArborFeedbackPrevious");
        private static readonly int FeedbackValidId = Shader.PropertyToID("_ArborFeedbackValid");
        private static readonly int FeedbackStampId = Shader.PropertyToID("_ArborFeedbackStamp");
        private static readonly int ColorEncodedId = Shader.PropertyToID("_ArborColorEncoded");

        private IReadOnlyList<IWorldCutoutSubjects> _subjects;
        private Material _material;
        private ArborFrameHold _hold;
        private RTHandle _held;
        private RTHandle _heldMask;
        private bool _heldValid;
        private bool _feedback;
        private int _feedbackClears;
        private readonly RTHandle[] _trails = new RTHandle[2];
        private int _trail;
        private bool _trailsValid;

        public ArborCutoutFillPass()
        {
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;

            // Reading the color back needs a texture, not the back buffer.
            requiresIntermediateTexture = true;
        }

        /// <param name="material">The look's material: pass 0 the effects, pass 1 the held frames.</param>
        /// <param name="feedback">True to leave the subjects' trails.</param>
        /// <param name="feedbackClears">When it changes, the trails start again.</param>
        public void Setup(IReadOnlyList<IWorldCutoutSubjects> subjects, Material material, ArborFrameHold hold,
            bool feedback, int feedbackClears)
        {
            _subjects = subjects;
            _material = material;
            _hold = hold;
            _feedback = feedback;
            if (feedbackClears == _feedbackClears) return;

            _feedbackClears = feedbackClears;
            _trailsValid = false;
        }

        public void Dispose()
        {
            ReleaseHeld();
            ReleaseTrails();
        }

        private void ReleaseHeld()
        {
            _held?.Release();
            _heldMask?.Release();
            _held = null;
            _heldMask = null;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer) return;

            var source = resourceData.activeColorTexture;
            var depth = resourceData.activeDepthTexture;
            var colorDescription = renderGraph.GetTextureDesc(source);
            var size = new Vector2Int(colorDescription.width, colorDescription.height);

            // After post-processing into a target that is neither sRGB nor float, URP has already encoded the colors
            // to sRGB, so the colors drawn here (palette, lines) must be encoded too.
            var format = colorDescription.colorFormat;
            var encoded = QualitySettings.activeColorSpace == ColorSpace.Linear && !GraphicsFormatUtility.IsSRGBFormat(format) &&
                          !GraphicsFormatUtility.IsHalfFormat(format) && !GraphicsFormatUtility.IsIEEE754Format(format);
            var ids = renderGraph.CreateTexture(new TextureDesc(size.x, size.y)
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
                builder.SetRenderAttachmentDepth(depth, AccessFlags.Read);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (IdsData data, RasterGraphContext context) =>
                {
                    WorldCutoutSubjects.DrawIds(data.Subjects, context.cmd);
                });
            }

            colorDescription.name = "Arbor Look";
            colorDescription.clearBuffer = false;
            var look = renderGraph.CreateTexture(colorDescription);
            var mask = renderGraph.CreateTexture(new TextureDesc(size.x, size.y)
            {
                colorFormat = GraphicsFormat.R8_UNorm,
                filterMode = FilterMode.Point,
                name = "Arbor Layer Mask"
            });
            using (var builder = renderGraph.AddRasterRenderPass<EffectsData>("Arbor Look", out var passData))
            {
                passData.Material = _material;
                passData.Source = source;
                passData.Ids = ids;
                passData.Depth = depth;
                passData.Size = new Vector4(size.x, size.y, 0f, 0f);
                passData.Encoded = encoded ? 1f : 0f;
                builder.UseTexture(source);
                builder.UseTexture(ids);
                builder.UseTexture(depth);
                builder.SetRenderAttachment(look, 0, AccessFlags.Write);
                builder.SetRenderAttachment(mask, 1, AccessFlags.Write);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (EffectsData data, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalTexture(IdsId, data.Ids);
                    context.cmd.SetGlobalTexture(DepthId, data.Depth);
                    context.cmd.SetGlobalVector(IdsSizeId, data.Size);
                    context.cmd.SetGlobalFloat(ColorEncodedId, data.Encoded);
                    Blitter.BlitTexture(context.cmd, data.Source, new Vector4(1f, 1f, 0f, 0f), data.Material, EffectsPass);
                });
            }

            look = Feedback(renderGraph, look, mask, colorDescription, size);

            // With the trails, held subjects are the stamps themselves: nothing more to hold.
            if (_hold.Target == ArborHoldTarget.None || (_feedback && _hold.Target == ArborHoldTarget.Subjects))
            {
                _heldValid = false;
                renderGraph.AddBlitPass(look, source, Vector2.one, Vector2.zero, passName: "Arbor Look Copy");
                return;
            }

            if (AllocateHeld(size, format)) _heldValid = false;

            var held = renderGraph.ImportTexture(_held);
            var heldMask = renderGraph.ImportTexture(_heldMask);
            if (_hold.Refresh || !_heldValid)
            {
                renderGraph.AddBlitPass(look, held, Vector2.one, Vector2.zero, passName: "Arbor Hold Keep");
                renderGraph.AddBlitPass(mask, heldMask, Vector2.one, Vector2.zero, passName: "Arbor Hold Keep Mask");
                renderGraph.AddBlitPass(look, source, Vector2.one, Vector2.zero, passName: "Arbor Look Copy");
                _heldValid = true;
                return;
            }

            using (var builder = renderGraph.AddRasterRenderPass<HoldData>("Arbor Hold", out var passData))
            {
                passData.Material = _material;
                passData.Look = look;
                passData.Mask = mask;
                passData.Held = held;
                passData.HeldMask = heldMask;
                builder.UseTexture(look);
                builder.UseTexture(mask);
                builder.UseTexture(held);
                builder.UseTexture(heldMask);
                builder.SetRenderAttachment(source, 0, AccessFlags.Write);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (HoldData data, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalTexture(LayerMaskId, data.Mask);
                    context.cmd.SetGlobalTexture(HeldId, data.Held);
                    context.cmd.SetGlobalTexture(HeldMaskId, data.HeldMask);
                    Blitter.BlitTexture(context.cmd, data.Look, new Vector4(1f, 1f, 0f, 0f), data.Material, HoldPass);
                });
            }
        }

        // True when (re)allocated, so what they held is gone.
        private bool AllocateHeld(Vector2Int size, GraphicsFormat format)
        {
            if (_held != null && _held.rt && _held.rt.width == size.x && _held.rt.height == size.y &&
                _held.rt.graphicsFormat == format)
                return false;

            ReleaseHeld();
            _held = RTHandles.Alloc(size.x, size.y, colorFormat: format, filterMode: FilterMode.Point, name: "Arbor Held");
            _heldMask = RTHandles.Alloc(size.x, size.y, colorFormat: GraphicsFormat.R8_UNorm, filterMode: FilterMode.Point,
                name: "Arbor Held Mask");
            return true;
        }

        // The look with the trails under the subjects; the trails kept for the next frame.
        private TextureHandle Feedback(RenderGraph renderGraph, TextureHandle look, TextureHandle mask,
            TextureDesc colorDescription, Vector2Int size)
        {
            if (!_feedback)
            {
                _trailsValid = false;
                return look;
            }

            if (AllocateTrails(size)) _trailsValid = false;

            var previous = renderGraph.ImportTexture(_trails[_trail]);
            _trail = 1 - _trail;
            var next = renderGraph.ImportTexture(_trails[_trail]);
            colorDescription.name = "Arbor Look Trails";
            var output = renderGraph.CreateTexture(colorDescription);
            using (var builder = renderGraph.AddRasterRenderPass<FeedbackData>("Arbor Feedback", out var passData))
            {
                passData.Material = _material;
                passData.Look = look;
                passData.Mask = mask;
                passData.Previous = previous;
                passData.Valid = _trailsValid ? 1f : 0f;
                // Held subjects (alone or with the whole frame) are stamped only when renewed.
                passData.Stamp = _hold.Target is ArborHoldTarget.None or ArborHoldTarget.Background || _hold.Refresh ||
                                 !_trailsValid ? 1f : 0f;
                builder.UseTexture(look);
                builder.UseTexture(mask);
                builder.UseTexture(previous);
                builder.SetRenderAttachment(output, 0, AccessFlags.Write);
                builder.SetRenderAttachment(next, 1, AccessFlags.Write);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (FeedbackData data, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalTexture(LayerMaskId, data.Mask);
                    context.cmd.SetGlobalTexture(FeedbackPreviousId, data.Previous);
                    context.cmd.SetGlobalFloat(FeedbackValidId, data.Valid);
                    context.cmd.SetGlobalFloat(FeedbackStampId, data.Stamp);
                    Blitter.BlitTexture(context.cmd, data.Look, new Vector4(1f, 1f, 0f, 0f), data.Material, FeedbackPass);
                });
            }

            _trailsValid = true;
            return output;
        }

        // Half floats, so the trails fade smoothly. True when (re)allocated.
        private bool AllocateTrails(Vector2Int size)
        {
            var trail = _trails[0];
            if (trail != null && trail.rt && trail.rt.width == size.x && trail.rt.height == size.y) return false;

            ReleaseTrails();
            for (var i = 0; i < _trails.Length; i++)
            {
                _trails[i] = RTHandles.Alloc(size.x, size.y, colorFormat: GraphicsFormat.R16G16B16A16_SFloat,
                    filterMode: FilterMode.Bilinear, wrapMode: TextureWrapMode.Clamp, name: $"Arbor Trails {i}");
            }

            return true;
        }

        private void ReleaseTrails()
        {
            for (var i = 0; i < _trails.Length; i++)
            {
                _trails[i]?.Release();
                _trails[i] = null;
            }
        }

        private sealed class FeedbackData
        {
            public Material Material;
            public TextureHandle Look;
            public TextureHandle Mask;
            public TextureHandle Previous;
            public float Valid;
            public float Stamp;
        }

        private sealed class IdsData
        {
            public IReadOnlyList<IWorldCutoutSubjects> Subjects;
        }

        private sealed class EffectsData
        {
            public Material Material;
            public TextureHandle Source;
            public TextureHandle Ids;
            public TextureHandle Depth;
            public Vector4 Size;
            public float Encoded;
        }

        private sealed class HoldData
        {
            public Material Material;
            public TextureHandle Look;
            public TextureHandle Mask;
            public TextureHandle Held;
            public TextureHandle HeldMask;
        }
    }
}
