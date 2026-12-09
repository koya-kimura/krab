using System.IO;
using Krab.Common.Editor;
using Krab.Common.Output;
using Krab.Common.Output.Layers;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Krab.Labs.SplitMatte.Editor
{
    /// <summary>Builds the SplitMatte sample Scene: the output camera with one overlay layer drawing the split.</summary>
    public static class SplitMatteSceneBuilder
    {
        public const string SampleScenePath = "Assets/Krab/Labs/SplitMatte/Samples/SplitMatte.unity";

        private const string ShaderPath = "Assets/Krab/Labs/SplitMatte/Shaders/SplitMatte.shader";

        [MenuItem("Krab/Labs/Split Matte/Create Sample Scene")]
        public static void CreateSampleScene()
        {
            SampleSceneBuilder.Create(SampleScenePath, () =>
            {
                var outputCamera = SampleSceneBuilder.CreateOutputCamera();
                SampleSceneBuilder.CreateCommon(withMidi: false);
                CreateLayer(outputCamera);
            });
        }

        private static void CreateLayer(Camera outputCamera)
        {
            var layerObject = new GameObject("Split Matte", typeof(Camera));
            var camera = layerObject.GetComponent<Camera>();
            camera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
            layerObject.AddComponent<OverlayLayerCamera>().BaseCamera = outputCamera;

            var layer = layerObject.AddComponent<SplitMatteLayer>();
            layer.Shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (!layer.Shader) throw new FileNotFoundException("SplitMatte shader is missing.", ShaderPath);

            outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);
        }
    }
}
