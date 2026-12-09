using System.IO;
using Krab.Common.Editor;
using Krab.Common.Output;
using Krab.Common.Output.Layers;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Krab.Labs.TimeSlice.Editor
{
    /// <summary>Builds the TimeSlice sample Scene: the output camera with one overlay layer drawing the slices.</summary>
    public static class TimeSliceSceneBuilder
    {
        public const string SampleScenePath = "Assets/Krab/Labs/TimeSlice/Samples/TimeSlice.unity";

        private const string ShaderPath = "Assets/Krab/Labs/TimeSlice/Shaders/TimeSlice.shader";

        [MenuItem("Krab/Labs/Time Slice/Create Sample Scene")]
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
            var layerObject = new GameObject("Time Slice", typeof(Camera));
            var camera = layerObject.GetComponent<Camera>();
            camera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
            layerObject.AddComponent<OverlayLayerCamera>().BaseCamera = outputCamera;

            var layer = layerObject.AddComponent<TimeSliceLayer>();
            layer.Shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (!layer.Shader) throw new FileNotFoundException("TimeSlice shader is missing.", ShaderPath);

            outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);
        }
    }
}
