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

namespace Krab.Shows.ShirtMeetsLausbub.World.Sento.Editor
{
    /// <summary>
    /// Builds the Sento sample Scene the way Skyline's is built: the output camera with one overlay layer that draws
    /// the sky and the bathhouse, and the Arbor shots riding a loop around the washing places. Arbor's settings get
    /// keys of their own here ("Sento.Arbor Fog") with starting values for a small, softly lit room.
    /// </summary>
    public static class SentoSceneSetup
    {
        public const string SampleScenePath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Sento/Samples/Sento.unity";

        private const string BuildingShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Skyline/Shaders/SkylineBuilding.shader";
        private const string PieceShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Skyline/Shaders/SkylinePiece.shader";
        private const string MirrorShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Sento/Shaders/SentoMirror.shader";
        private const string SeaLifeShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Sento/Shaders/SentoSeaLife.shader";
        private const string WaterShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Sento/Shaders/SentoWater.shader";
        private const string SkyShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborSky.shader";
        private const string DustShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborDust.shader";
        private const string PostEffectShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborPostEffect.shader";
        private const string Prefix = "Sento";
        private const float FocusHeight = 1.2f;

        // Warm lamplight inside.
        public static readonly Color LightColor = new(1f, 0.82f, 0.62f);

        // A warm room under a cold navy winter sky, with almost no haze, the size of a room rather than a city. The
        // ambient is tinted strongly warm so the clay stays warm under the blue sky. No ground plane: the floor is
        // the bathhouse's own, and the sea is below it.
        private static readonly (string key, string value)[] Defaults =
        {
            ("Arbor Sky Zenith", "#18223A"),
            ("Arbor Sky Horizon", "#3C4A68"),
            ("Arbor Sky Ground", "#D8B48E"),
            ("Arbor Sky Mottling", "0.03"),
            ("Arbor Ground Plane", "false"),
            ("Arbor Fog Density", "0.004"),
            ("Arbor Fog Height Falloff", "0.05"),
            ("Arbor Ambient", "3"),
            ("Arbor Ambient Color", "#FFB070"),
            ("Arbor Key Light", "0.6"),
            ("Arbor Light Pitch", "55"),
            ("Arbor Light Yaw", "150"),
            ("Arbor Grade", "false"),
            ("Arbor Dust", "false"),
            ("Arbor Focus", "false"),
            // Walled on all sides: the orbit looks in over the walls.
            ("Arbor Camera Orbit Elevation", "45")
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
                var scope = new GameObject("Sento Prefs").AddComponent<ArborPrefsScope>();
                scope.Prefix = Prefix;
                foreach (var (key, value) in Defaults)
                    scope.SetDefault(key, value);

                var outputCamera = ArborSceneSetup.CreateOutputCamera();
                ArborSceneSetup.CreateCommon();
                var light = ArborSceneSetup.CreateLight();
                light.color = LightColor;
                var path = new GameObject("Sento Path", typeof(SplineContainer)).GetComponent<SplineContainer>();
                var focus = new GameObject("Sento Focus").transform;
                focus.position = Vector3.up * FocusHeight;
                var (brain, bath) = CreateLayer(outputCamera, light, path);
                ArborSceneSetup.CreateShots(brain, bath, path, focus);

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

        private static (CinemachineBrain, SentoBath) CreateLayer(Camera outputCamera, Light light,
            SplineContainer path)
        {
            var layerObject = new GameObject("Sento", typeof(Camera));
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

            var bath = layerObject.AddComponent<SentoBath>();
            bath.Shader = ArborSceneSetup.Load<Shader>(BuildingShaderPath);
            bath.PieceShader = ArborSceneSetup.Load<Shader>(PieceShaderPath);
            bath.MirrorShader = ArborSceneSetup.Load<Shader>(MirrorShaderPath);
            bath.Path = path;

            var sea = layerObject.AddComponent<SentoSea>();
            sea.LifeShader = ArborSceneSetup.Load<Shader>(SeaLifeShaderPath);
            sea.WaterShader = ArborSceneSetup.Load<Shader>(WaterShaderPath);

            layerObject.AddComponent<ArborGrade>();
            layerObject.AddComponent<ArborDust>().Shader = ArborSceneSetup.Load<Shader>(DustShaderPath);

            var volume = new GameObject("Sento Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = ArborSceneSetup.LoadOrCreateVolumeProfile();
            layerObject.AddComponent<ArborFocus>().Volume = volume;
            layerObject.AddComponent<ArborPostEffect>().Shader = ArborSceneSetup.Load<Shader>(PostEffectShaderPath);

            var brain = layerObject.AddComponent<CinemachineBrain>();
            outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);
            return (brain, bath);
        }
    }
}
