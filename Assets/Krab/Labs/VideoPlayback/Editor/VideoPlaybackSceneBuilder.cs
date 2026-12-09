using System.IO;
using Krab.Common.Editor;
using Krab.Common.Output;
using Krab.Common.Output.Layers;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Krab.Labs.VideoPlayback.Editor
{
    /// <summary>Builds the VideoPlayback sample Scene: the output camera with one overlay layer playing a HAP clip.</summary>
    public static class VideoPlaybackSceneBuilder
    {
        public const string SampleScenePath = "Assets/Krab/Labs/VideoPlayback/Samples/VideoPlayback.unity";

        private const string ShaderPath = "Assets/Krab/Labs/VideoPlayback/Shaders/VideoPlayback.shader";

        [MenuItem("Krab/Labs/Video Playback/Create Sample Scene")]
        public static void CreateSampleScene()
        {
            SampleSceneBuilder.Create(SampleScenePath, () =>
            {
                var outputCamera = SampleSceneBuilder.CreateOutputCamera();
                SampleSceneBuilder.CreateCommon(withMidi: true);
                CreateLayer(outputCamera);
            });
        }

        private static void CreateLayer(Camera outputCamera)
        {
            var layerObject = new GameObject("Video Playback", typeof(Camera));
            var camera = layerObject.GetComponent<Camera>();
            camera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
            layerObject.AddComponent<OverlayLayerCamera>().BaseCamera = outputCamera;

            var layer = layerObject.AddComponent<VideoPlaybackLayer>();
            layer.Shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (!layer.Shader) throw new FileNotFoundException("VideoPlayback shader is missing.", ShaderPath);

            outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);
        }
    }
}
