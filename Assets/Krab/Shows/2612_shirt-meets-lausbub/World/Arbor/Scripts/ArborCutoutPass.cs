using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// The shutter of <see cref="ArborCutoutShutter"/>: before depth of field and the screen effects, copies the
    /// camera's color (fog, sky, light shafts and all) and draws each visible animal's and tree's id with the camera's depth, so
    /// the animals can be cut out of the very frame along their visible outline.
    /// </summary>
    internal sealed class ArborCutoutPass : ScriptableRenderPass
    {
        private ArborFauna _fauna;
        private ArborForest _forest;
        private RTHandle _frame;
        private RTHandle _ids;

        public ArborCutoutPass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;

            // Reading the color back needs a texture, not the back buffer.
            requiresIntermediateTexture = true;
        }

        /// <summary>True once a frame was recorded into the targets.</summary>
        public bool Recorded { get; private set; }

        public void Setup(ArborFauna fauna, ArborForest forest, RTHandle frame, RTHandle ids)
        {
            _fauna = fauna;
            _forest = forest;
            _frame = frame;
            _ids = ids;
            Recorded = false;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer || _frame == null || _ids == null) return;

            var frame = renderGraph.ImportTexture(_frame);
            var ids = renderGraph.ImportTexture(_ids);
            renderGraph.AddBlitPass(resourceData.activeColorTexture, frame, Vector2.one, Vector2.zero,
                passName: "Arbor Cutout Frame");

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Arbor Cutout Ids", out var passData))
            {
                passData.Fauna = _fauna;
                passData.Forest = _forest;
                builder.SetRenderAttachment(ids, 0, AccessFlags.Write);
                builder.SetRenderAttachmentDepth(resourceData.activeDepthTexture, AccessFlags.Read);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    context.cmd.ClearRenderTarget(RTClearFlags.Color, Color.clear, 1f, 0);
                    if (data.Forest) data.Forest.DrawIds(context.cmd);
                    if (data.Fauna) data.Fauna.DrawIds(context.cmd);
                });
            }

            Recorded = true;
        }

        private sealed class PassData
        {
            public ArborFauna Fauna;
            public ArborForest Forest;
        }
    }
}
