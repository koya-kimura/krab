using System.IO;
using Krab.Common.Editor;
using Krab.Common.Output;
using Krab.Common.Output.Layers;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Krab.Labs.Cutout.Editor
{
    /// <summary>
    /// Builds the Cutout sample Scene: a studio of primitive-built subjects far below the output camera, each with
    /// its own capture camera, and one overlay layer that pastes the live cut-outs into a collage.
    /// </summary>
    public static class CutoutSceneSetup
    {
        public const string SampleScenePath = "Assets/Krab/Labs/Cutout/Samples/Cutout.unity";

        private const string ShaderPath = "Assets/Krab/Labs/Cutout/Shaders/CutoutCollage.shader";
        // Out of the output camera's view; the capture cameras find the subjects wherever they are.
        private static readonly Vector3 StudioPosition = new(0f, -1000f, 0f);

        [MenuItem("Krab/Labs/Cutout/Create Sample Scene")]
        public static void CreateSampleScene()
        {
            SampleSceneBuilder.Create(SampleScenePath, () =>
            {
                var outputCamera = SampleSceneBuilder.CreateOutputCamera();
                SampleSceneBuilder.CreateCommon(withMidi: false);
                var studio = CreateStudio();
                CreateCollage(outputCamera, studio);

                AssetDatabase.SaveAssets();
            });
        }

        private static CutoutStudio CreateStudio()
        {
            var studioObject = new GameObject("Cutout Studio");
            studioObject.transform.position = StudioPosition;

            var light = new GameObject("Cutout Key Light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.transform.SetParent(studioObject.transform, false);

            CutoutSampleSubjects.Create(studioObject.transform);

            var studio = studioObject.AddComponent<CutoutStudio>();
            studio.KeyLight = light;

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            return studio;
        }

        private static void CreateCollage(Camera outputCamera, CutoutStudio studio)
        {
            var layerObject = new GameObject("Cutout Collage", typeof(Camera));
            var camera = layerObject.GetComponent<Camera>();
            camera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
            layerObject.AddComponent<OverlayLayerCamera>().BaseCamera = outputCamera;

            var collage = layerObject.AddComponent<CutoutCollage>();
            collage.Studio = studio;
            collage.Shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (!collage.Shader) throw new FileNotFoundException("CutoutCollage shader is missing.", ShaderPath);

            outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);
        }
    }
}
