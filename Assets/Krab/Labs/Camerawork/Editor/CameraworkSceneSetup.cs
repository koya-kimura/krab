using System;
using System.IO;
using Krab.Common.Editor;
using Krab.Common.Output.Layers;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Krab.Labs.Camerawork.Editor
{
    /// <summary>
    /// Builds the Camerawork sample Scene: the output camera with one overlay layer that the rig moves, a world of
    /// primitives under plain lit materials, a soft sun with shadows, and a pale sky with distance fog.
    /// </summary>
    public static class CameraworkSceneSetup
    {
        public const string SampleScenePath = "Assets/Krab/Labs/Camerawork/Samples/Camerawork.unity";

        private const float FarClip = 3000f;

        private static readonly Color Sky = new(0.78f, 0.84f, 0.9f);

        [MenuItem("Krab/Labs/Camerawork/Create Sample Scene")]
        public static void CreateSampleScene()
        {
            SampleSceneBuilder.Create(SampleScenePath, () =>
            {
                var outputCamera = SampleSceneBuilder.CreateOutputCamera();
                outputCamera.backgroundColor = Sky;
                SampleSceneBuilder.CreateCommon(withMidi: true);

                var light = new GameObject("Directional Light", typeof(Light)).GetComponent<Light>();
                light.type = LightType.Directional;
                light.color = new Color(1f, 0.97f, 0.92f);
                light.shadows = LightShadows.Soft;
                light.transform.rotation = Quaternion.Euler(45f, 150f, 0f);
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.75f, 0.8f, 0.88f);
                RenderSettings.ambientEquatorColor = new Color(0.7f, 0.7f, 0.7f);
                RenderSettings.ambientGroundColor = new Color(0.45f, 0.42f, 0.4f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = Sky;
                RenderSettings.fogStartDistance = 40f;
                RenderSettings.fogEndDistance = 260f;

                var world = new GameObject("World").transform;
                var subjects = CameraworkWorld.Build(world);

                var layerObject = new GameObject("Camerawork", typeof(Camera));
                var camera = layerObject.GetComponent<Camera>();
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = FarClip;
                var cameraData = camera.GetUniversalAdditionalCameraData();
                cameraData.renderType = CameraRenderType.Overlay;
                cameraData.renderShadows = true;
                layerObject.AddComponent<OverlayLayerCamera>().BaseCamera = outputCamera;
                outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);
                layerObject.AddComponent<CameraworkRig>().Subjects = subjects.ToArray();

                AssetDatabase.SaveAssets();
            });
        }
    }
}
