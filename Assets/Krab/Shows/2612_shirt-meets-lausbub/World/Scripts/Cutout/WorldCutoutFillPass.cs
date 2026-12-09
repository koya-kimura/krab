using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Krab.Shows.ShirtMeetsLausbub.World.Cutout
{
    /// <summary>
    /// The look's pass on the world camera, after its screen effects (fog, grade, blur):
    /// <list type="number">
    /// <item>draws the subjects' ids with the camera's depth;</item>
    /// <item>runs <see cref="WorldLayerEffects"/>' look over the frame (from the ids and the depth: paint, shade,
    /// lines, mosaic) and the layer mask (1 where the subject layer is);</item>
    /// <item>holds frames: the whole frame, the background or the subjects drawn from the frame kept last.</item>
    /// </list>
    /// Enqueued per frame on the world camera only.
    /// </summary>
    internal sealed class WorldCutoutFillPass : ScriptableRenderPass, IDisposable
    {
        private const int EffectsPass = 0;
        private const int HoldPass = 1;
        private const int ShapesPass = 2;

        private static readonly int IdsId = Shader.PropertyToID("_ArborFillIds");
        private static readonly int IdsSizeId = Shader.PropertyToID("_ArborFillIdsSize");
        private static readonly int DepthId = Shader.PropertyToID("_ArborDepth");
        private static readonly int LayerMaskId = Shader.PropertyToID("_ArborLayerMask");
        private static readonly int HeldId = Shader.PropertyToID("_ArborHeld");
        private static readonly int HeldMaskId = Shader.PropertyToID("_ArborHeldMask");
        private static readonly int ColorEncodedId = Shader.PropertyToID("_ArborColorEncoded");

        private IReadOnlyList<IWorldCutoutSubjects> _subjects;
        private RenderTexture _shapes;
        private RTHandle _shapesHandle;
        private Material _material;
        private ArborFrameHold _hold;
        private RTHandle _held;
        private RTHandle _heldMask;
        private bool _heldValid;

        public WorldCutoutFillPass()
        {
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;

            // Reading the color back needs a texture, not the back buffer.
            requiresIntermediateTexture = true;
        }

        /// <param name="material">The look's material: pass 0 the effects, pass 1 the held frames.</param>
        /// <param name="shapes">ShapeSynth's shapes to lay under the arrangement, or null for none.</param>
        public void Setup(IReadOnlyList<IWorldCutoutSubjects> subjects, Material material, ArborFrameHold hold,
            RenderTexture shapes)
        {
            _subjects = subjects;
            _material = material;
            _hold = hold;
            _shapes = shapes;
        }

        public void Dispose()
        {
            ReleaseHeld();
            _shapesHandle?.Release();
            _shapesHandle = null;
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
            if (!RecordLook(renderGraph, frameData, out var source, out var ids, out var idsSize)) return;

            RecordShapes(renderGraph, source, ids, idsSize);
        }

        // The ids, the look and the held frames, into the camera's color; false when nothing was drawn.
        private bool RecordLook(RenderGraph renderGraph, ContextContainer frameData, out TextureHandle source,
            out TextureHandle ids, out Vector4 idsSize)
        {
            var resourceData = frameData.Get<UniversalResourceData>();
            source = resourceData.activeColorTexture;
            ids = TextureHandle.nullHandle;
            idsSize = Vector4.zero;
            if (resourceData.isActiveTargetBackBuffer) return false;

            var depth = resourceData.activeDepthTexture;
            var colorDescription = renderGraph.GetTextureDesc(source);
            var size = new Vector2Int(colorDescription.width, colorDescription.height);

            // After post-processing into a target that is neither sRGB nor float, URP has already encoded the colors
            // to sRGB, so the colors drawn here (palette, lines) must be encoded too.
            var format = colorDescription.colorFormat;
            var encoded = QualitySettings.activeColorSpace == ColorSpace.Linear && !GraphicsFormatUtility.IsSRGBFormat(format) &&
                          !GraphicsFormatUtility.IsHalfFormat(format) && !GraphicsFormatUtility.IsIEEE754Format(format);
            idsSize = new Vector4(size.x, size.y, 0f, 0f);
            ids = renderGraph.CreateTexture(new TextureDesc(size.x, size.y)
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

            if (_hold.Target == ArborHoldTarget.None)
            {
                _heldValid = false;
                renderGraph.AddBlitPass(look, source, Vector2.one, Vector2.zero, passName: "Arbor Look Copy");
                return true;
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
                return true;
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

            return true;
        }

        // ShapeSynth's shapes over the frame, under the arrangement held in front (see the shader's WorldShapes).
        private void RecordShapes(RenderGraph renderGraph, TextureHandle source, TextureHandle ids, Vector4 idsSize)
        {
            if (!_shapes) return;

            var shapes = renderGraph.ImportTexture(GetShapesHandle(_shapes));
            using var builder = renderGraph.AddRasterRenderPass<ShapesData>("Arbor Shapes", out var passData);
            passData.Material = _material;
            passData.Shapes = shapes;
            passData.Ids = ids;
            passData.Size = idsSize;
            builder.UseTexture(shapes);
            builder.UseTexture(ids);
            builder.SetRenderAttachment(source, 0, AccessFlags.Write);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (ShapesData data, RasterGraphContext context) =>
            {
                context.cmd.SetGlobalTexture(IdsId, data.Ids);
                context.cmd.SetGlobalVector(IdsSizeId, data.Size);
                Blitter.BlitTexture(context.cmd, data.Shapes, new Vector4(1f, 1f, 0f, 0f), data.Material, ShapesPass);
            });
        }

        // One handle for the shapes' texture, made again when the texture is another.
        private RTHandle GetShapesHandle(RenderTexture texture)
        {
            if (_shapesHandle == null || _shapesHandle.rt != texture)
            {
                _shapesHandle?.Release();
                _shapesHandle = RTHandles.Alloc(texture);
            }

            return _shapesHandle;
        }

        private sealed class ShapesData
        {
            public Material Material;
            public TextureHandle Shapes;
            public TextureHandle Ids;
            public Vector4 Size;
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
