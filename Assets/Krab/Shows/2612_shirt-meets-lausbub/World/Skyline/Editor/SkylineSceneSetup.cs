using System;
using System.IO;
using Krab.Common.Output.Layers;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Editor;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

namespace Krab.Shows.ShirtMeetsLausbub.World.Skyline.Editor
{
    /// <summary>
    /// Builds the Skyline sample Scene the way Arbor's is built: the output camera with one overlay layer that draws
    /// the sky, the city and its traffic, and the Arbor shots riding a loop through the streets. Arbor's settings get keys of their
    /// own here ("Skyline.Arbor Fog") with pale clay starting values.
    /// </summary>
    public static class SkylineSceneSetup
    {
        public const string SampleScenePath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Skyline/Samples/Skyline.unity";

        private const string BuildingShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Skyline/Shaders/SkylineBuilding.shader";
        private const string PieceShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Skyline/Shaders/SkylinePiece.shader";
        private const string SkyShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborSky.shader";
        private const string DustShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborDust.shader";
        private const string PostEffectShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborPostEffect.shader";
        private const string Prefix = "Skyline";
        private const float FocusHeight = 40f;

        // Pale, evenly lit clay under a bright overcast sky, with a light haze.
        private static readonly (string key, string value)[] Defaults =
        {
            ("Arbor Sky Zenith", "#D6D3CD"),
            ("Arbor Sky Horizon", "#EAE7E2"),
            ("Arbor Sky Ground", "#A8A49E"),
            ("Arbor Sky Mottling", "0.03"),
            ("Arbor Fog Density", "0.0012"),
            ("Arbor Fog Height Falloff", "0.008"),
            ("Arbor Ambient", "0.9"),
            ("Arbor Ambient Color", "#F2EEE8"),
            ("Arbor Key Light", "0.6"),
            ("Arbor Light Pitch", "50"),
            ("Arbor Light Yaw", "150"),
            ("Arbor Grade", "false"),
            ("Arbor Dust", "false"),
            ("Arbor Focus", "false")
        };

        public static void CreateSampleScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(SampleScenePath))
                throw new InvalidOperationException($"{SampleScenePath} must not exist; create in Edit Mode.");

            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var scope = new GameObject("Skyline Prefs").AddComponent<ArborPrefsScope>();
                scope.Prefix = Prefix;
                foreach (var (key, value) in Defaults)
                    scope.SetDefault(key, value);

                var outputCamera = ArborSceneSetup.CreateOutputCamera();
                ArborSceneSetup.CreateCommon();
                var light = ArborSceneSetup.CreateLight();
                var path = new GameObject("Skyline Path", typeof(SplineContainer)).GetComponent<SplineContainer>();
                var focus = new GameObject("Skyline Focus").transform;
                focus.position = Vector3.up * FocusHeight;
                var (brain, city) = CreateLayer(outputCamera, light, path);
                ArborSceneSetup.CreateShots(brain, city, path, focus);

                Directory.CreateDirectory(Path.GetDirectoryName(SampleScenePath)!);
                if (!EditorSceneManager.SaveScene(scene, SampleScenePath))
                    throw new IOException("Could not save Scene.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);

                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static (CinemachineBrain, SkylineCity) CreateLayer(Camera outputCamera, Light light,
            SplineContainer path)
        {
            var layerObject = new GameObject("Skyline", typeof(Camera));
            var camera = layerObject.GetComponent<Camera>();
            camera.nearClipPlane = ArborSceneSetup.NearClip;
            camera.farClipPlane = ArborSceneSetup.FarClip;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderType = CameraRenderType.Overlay;
            cameraData.renderPostProcessing = true;
            layerObject.AddComponent<OverlayLayerCamera>().BaseCamera = outputCamera;

            var atmosphere = layerObject.AddComponent<ArborAtmosphere>();
            atmosphere.SkyShader = ArborSceneSetup.Load<Shader>(SkyShaderPath);
            atmosphere.Light = light;

            var city = layerObject.AddComponent<SkylineCity>();
            city.Shader = ArborSceneSetup.Load<Shader>(BuildingShaderPath);
            city.Path = path;
            layerObject.AddComponent<SkylineTraffic>().Shader = ArborSceneSetup.Load<Shader>(PieceShaderPath);

            layerObject.AddComponent<ArborGrade>();
            layerObject.AddComponent<ArborDust>().Shader = ArborSceneSetup.Load<Shader>(DustShaderPath);

            var volume = new GameObject("Skyline Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = ArborSceneSetup.LoadOrCreateVolumeProfile();
            layerObject.AddComponent<ArborFocus>().Volume = volume;
            layerObject.AddComponent<ArborPostEffect>().Shader = ArborSceneSetup.Load<Shader>(PostEffectShaderPath);

            var brain = layerObject.AddComponent<CinemachineBrain>();
            outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);
            return (brain, city);
        }
    }
}
