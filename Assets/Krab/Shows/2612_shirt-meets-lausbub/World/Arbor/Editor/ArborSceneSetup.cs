using System;
using System.IO;
using Krab.Common.Midi.Devices.ApcMiniMk2;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Common.Midi.Input;
using Krab.Common.Midi.Output;
using Krab.Common.Midi.Views;
using Krab.Common.Output;
using Krab.Common.Output.Layers;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Editor
{
    /// <summary>
    /// Builds the Arbor sample Scene: the output camera with one overlay layer that draws the sky, the forest and the
    /// dust, driven by a Cinemachine Brain and the shots under "Arbor Cameras". Depth of field runs as post-processing
    /// on that layer's camera only.
    /// </summary>
    public static class ArborSceneSetup
    {
        public const string SampleScenePath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Samples/Arbor.unity";
        public const string CutoutScenePath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Samples/ArborCutout.unity";

        private const string TubeShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborTube.shader";
        private const string SkyShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborSky.shader";
        private const string LeafShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborLeaf.shader";
        private const string DustShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborDust.shader";
        private const string GrassShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborGrass.shader";
        private const string PathComputePath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborPath.compute";
        private const string GodRaysShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborGodRays.shader";
        private const string CutoutCutShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborCutoutCut.shader";
        private const string CutoutCollageShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborCutoutCollage.shader";
        private const string CutoutFillShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborCutoutFill.shader";
        private const string FaunaShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborFauna.shader";
        private const string FaunaComputePath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborFauna.compute";
        private const string PostEffectShaderPath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborPostEffect.shader";
        private const string VolumeProfilePath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Settings/ArborVolume.asset";
        private const string ComputePath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborTube.compute";
        private const string NoisePath = "Packages/com.unity.cinemachine/Presets/Noise/Handheld_normal_mild.asset";
        internal const float NearClip = 0.1f;
        internal const float FarClip = 3000f;
        private const float MaxOrbitElevation = 85f;
        private const int DollyShots = 4;
        private const int HudLayer = 5;
        private const int HudOrder = 100;
        private const int CollageOrder = 50;

        private static readonly string[] CommonPrefabs =
        {
            "Assets/Krab/Common/Prefabs/SceneContainer.prefab",
            "Assets/Krab/Common/Prefabs/UiBuilder.prefab",
            "Assets/Krab/Common/Prefabs/OutputSender.prefab",
            "Assets/Krab/Common/Prefabs/OutputPreview.prefab",
            "Assets/Krab/Common/Prefabs/ApplicationFrameSetting.prefab",
            "Assets/Krab/Common/Prefabs/BPMManager.prefab"
        };

        private static readonly string[] ShotNames = { "Walk", "Low", "Truck", "Canopy", "Orbit" };

        public static void CreateSampleScene()
        {
            CreateScene(SampleScenePath, false);
        }

        // The same forest without the HUD, where the shutter cuts the animals out of the frame and pastes them on.
        public static void CreateCutoutSampleScene()
        {
            CreateScene(CutoutScenePath, true);
        }

        /// <param name="extend">Adds to the Scene before it is saved, given the camera rig (for Labs built on the forest).</param>
        internal static void CreateScene(string scenePath, bool cutout, Action<ArborCameraRig> extend = null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(scenePath))
                throw new InvalidOperationException($"{scenePath} must not exist; create in Edit Mode.");

            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var outputCamera = CreateOutputCamera();
                CreateCommon();
                var light = CreateLight();
                var path = new GameObject("Arbor Path", typeof(SplineContainer)).GetComponent<SplineContainer>();
                var focus = new GameObject("Arbor Focus").transform;
                var (brain, forest) = CreateLayer(outputCamera, light, path);
                var rig = CreateShots(brain, forest, path, focus);
                if (cutout)
                    CreateCutout(outputCamera, brain.GetComponent<ArborFauna>());
                else
                    CreateHud(outputCamera, rig, forest, brain.GetComponent<ArborFauna>(), brain.GetComponent<ArborFocus>());
                extend?.Invoke(rig);

                Directory.CreateDirectory(Path.GetDirectoryName(scenePath)!);
                if (!EditorSceneManager.SaveScene(scene, scenePath)) throw new IOException("Could not save Scene.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);

                EditorSceneManager.CloseScene(scene, true);
            }
        }

        internal static Camera CreateOutputCamera()
        {
            var outputObject = new GameObject("Main Camera", typeof(Camera));
            outputObject.tag = "MainCamera";
            outputObject.AddComponent<OutputTextureProvider>();
            var camera = outputObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            return camera;
        }

        internal static Light CreateLight()
        {
            var light = new GameObject("Directional Light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.shadows = LightShadows.None;
            light.transform.rotation = Quaternion.Euler(40f, 30f, 0f);
            return light;
        }

        private static (CinemachineBrain, ArborForest) CreateLayer(Camera outputCamera, Light light,
            SplineContainer path)
        {
            var layerObject = new GameObject("Arbor", typeof(Camera));
            var camera = layerObject.GetComponent<Camera>();
            camera.nearClipPlane = NearClip;
            camera.farClipPlane = FarClip;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderType = CameraRenderType.Overlay;
            cameraData.renderPostProcessing = true;
            layerObject.AddComponent<OverlayLayerCamera>().BaseCamera = outputCamera;

            var atmosphere = layerObject.AddComponent<ArborAtmosphere>();
            atmosphere.SkyShader = Load<Shader>(SkyShaderPath);
            atmosphere.Light = light;

            var forest = layerObject.AddComponent<ArborForest>();
            forest.Shader = Load<Shader>(TubeShaderPath);
            forest.LeafShader = Load<Shader>(LeafShaderPath);
            forest.Compute = Load<ComputeShader>(ComputePath);
            forest.Path = path;

            var pathway = layerObject.AddComponent<ArborPathway>();
            pathway.Compute = Load<ComputeShader>(PathComputePath);
            pathway.Forest = forest;

            var fauna = layerObject.AddComponent<ArborFauna>();
            fauna.Shader = Load<Shader>(FaunaShaderPath);
            fauna.Compute = Load<ComputeShader>(FaunaComputePath);
            fauna.Forest = forest;

            layerObject.AddComponent<ArborWind>();
            layerObject.AddComponent<ArborGrade>();
            layerObject.AddComponent<ArborGrass>().Shader = Load<Shader>(GrassShaderPath);
            layerObject.AddComponent<ArborGodRays>().Shader = Load<Shader>(GodRaysShaderPath);
            layerObject.AddComponent<ArborDust>().Shader = Load<Shader>(DustShaderPath);

            var volume = new GameObject("Arbor Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = LoadOrCreateVolumeProfile();
            layerObject.AddComponent<ArborFocus>().Volume = volume;
            layerObject.AddComponent<ArborPostEffect>().Shader = Load<Shader>(PostEffectShaderPath);

            var brain = layerObject.AddComponent<CinemachineBrain>();
            outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);
            return (brain, forest);
        }

        // Dolly shots ride the path looking ahead; the orbit circles the focus at the center of the stage.
        internal static ArborCameraRig CreateShots(CinemachineBrain brain, MonoBehaviour stage, SplineContainer path,
            Transform focus)
        {
            var rig = new GameObject("Arbor Cameras").AddComponent<ArborCameraRig>();
            var noise = Load<NoiseSettings>(NoisePath);
            var shots = new CinemachineCamera[ShotNames.Length];
            for (var i = 0; i < ShotNames.Length; i++)
            {
                var shotObject = new GameObject(ShotNames[i]);
                shotObject.transform.SetParent(rig.transform, false);
                var shot = shotObject.AddComponent<CinemachineCamera>();
                shot.Lens.NearClipPlane = NearClip;
                shot.Lens.FarClipPlane = FarClip;

                if (i < DollyShots)
                {
                    var dolly = shotObject.AddComponent<CinemachineSplineDolly>();
                    dolly.Spline = path;
                    dolly.PositionUnits = PathIndexUnit.Normalized;
                    dolly.CameraRotation = CinemachineSplineDolly.RotationMode.SplineNoRoll;
                    dolly.Damping.Enabled = false;
                }
                else
                {
                    shot.Target.TrackingTarget = focus;
                    var orbit = shotObject.AddComponent<CinemachineOrbitalFollow>();
                    orbit.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
                    orbit.VerticalAxis.Range = new Vector2(-10f, MaxOrbitElevation);
                    shotObject.AddComponent<CinemachineRotationComposer>();
                }

                shotObject.AddComponent<CinemachineRecomposer>();
                var perlin = shotObject.AddComponent<CinemachineBasicMultiChannelPerlin>();
                perlin.NoiseProfile = noise;
                shots[i] = shot;
            }

            rig.Brain = brain;
            rig.Stage = stage;
            rig.Shots = shots;
            return rig;
        }

        // The shutter rides the Arbor camera; the collage gets its own overlay camera above it, out of the effects.
        private static void CreateCutout(Camera outputCamera, ArborFauna fauna)
        {
            var collageObject = new GameObject("Arbor Cutout Collage", typeof(Camera)) { layer = HudLayer };
            var camera = collageObject.GetComponent<Camera>();
            camera.cullingMask = 1 << HudLayer;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 10f;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderType = CameraRenderType.Overlay;
            cameraData.renderPostProcessing = false;
            var layer = collageObject.AddComponent<OverlayLayerCamera>();
            layer.BaseCamera = outputCamera;
            layer.Order = CollageOrder;
            outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);

            var collage = collageObject.AddComponent<ArborCutoutCollage>();
            collage.Shader = Load<Shader>(CutoutCollageShaderPath);

            var shutter = fauna.gameObject.AddComponent<ArborCutoutShutter>();
            shutter.Fauna = fauna;
            shutter.Collage = collage;
            shutter.CutShader = Load<Shader>(CutoutCutShaderPath);

            var fill = fauna.gameObject.AddComponent<ArborCutoutFill>();
            fill.Fauna = fauna;
            fill.Shader = Load<Shader>(CutoutFillShaderPath);
        }

        // The camera handle and minimap: UI only, stacked above Arbor so its screen effects leave the HUD sharp.
        private static void CreateHud(Camera outputCamera, ArborCameraRig rig, ArborForest forest, ArborFauna fauna,
            ArborFocus focus)
        {
            var hudObject = new GameObject("Arbor HUD", typeof(Camera));
            var camera = hudObject.GetComponent<Camera>();
            camera.cullingMask = 1 << HudLayer;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 10f;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderType = CameraRenderType.Overlay;
            cameraData.renderPostProcessing = false;
            var layer = hudObject.AddComponent<OverlayLayerCamera>();
            layer.BaseCamera = outputCamera;
            layer.Order = HudOrder;
            outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);

            var hud = hudObject.AddComponent<ArborHud>();
            hud.Rig = rig;
            hud.Forest = forest;
            hud.Fauna = fauna;
            hud.Focus = focus;
        }

        // Shared services, MIDI with on-screen pads, and an EventSystem for the settings UI.
        internal static void CreateCommon()
        {
            var common = new GameObject("Common");
            foreach (var path in CommonPrefabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab) throw new FileNotFoundException("Common prefab is missing.", path);

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                instance.transform.SetParent(common.transform, false);
            }

            _ = new GameObject("MIDI", typeof(MidiOutput), typeof(MidiInputManager), typeof(ApcMiniMk2Simulator),
                typeof(Mpd218Simulator), typeof(MidiBindingUi));
            _ = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        // Only depth of field; ArborFocus overrides its values at runtime on a copy of this profile.
        internal static VolumeProfile LoadOrCreateVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile) return profile;

            Directory.CreateDirectory(Path.GetDirectoryName(VolumeProfilePath)!);
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var depthOfField = profile.Add<DepthOfField>(true);
            depthOfField.mode.Override(DepthOfFieldMode.Bokeh);
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            AssetDatabase.AddObjectToAsset(depthOfField, profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        internal static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new FileNotFoundException($"{typeof(T).Name} is missing.", path);

            return asset;
        }
    }
}
