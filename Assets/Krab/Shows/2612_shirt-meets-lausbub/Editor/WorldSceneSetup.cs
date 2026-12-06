using System;
using System.IO;
using Krab.Common.Output.Layers;
using Krab.Console.Midi;
using Krab.Console.Unity;
using Krab.Shows.ShirtMeetsLausbub.Performance;
using Krab.Shows.ShirtMeetsLausbub.World;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Editor;
using Krab.Shows.ShirtMeetsLausbub.World.Sento;
using Krab.Shows.ShirtMeetsLausbub.World.Sento.Editor;
using Krab.Shows.ShirtMeetsLausbub.World.Skyline;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Editor
{
    /// <summary>
    /// Builds the show's one world: the bathhouse in the middle block of the city, the sea under its bath, and the
    /// forest in a ring around the city, all drawn by one overlay layer and filmed by the Arbor cameras.
    /// <see cref="WorldZones"/> moves between them. Settings are kept under "World." apart from the Labs.
    /// </summary>
    public static class WorldSceneSetup
    {
        public const string ScenePath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/Samples/World.unity";

        private const string Root = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/";
        private const string Prefix = "World";
        private const float LowRadius = 60f;
        private const int HudLayer = 5;
        private const int CollageOrder = 50;
        private const string PanelSettingsPath =
            "Assets/Krab/Shows/2612_shirt-meets-lausbub/Performance/Settings/ShowPanelSettings.asset";
        private const string ConsoleThemePath =
            "Assets/Krab/Modules/Console/Runtime/Unity/Resources/KrabConsole/ConsoleRuntimeTheme.tss";

        // Perform plays the show, Bind puts the MPD218 beside what can be learned, Tune opens every setting (保管庫).
        private static readonly (string Name, string Layout)[] ConsolePresets =
        {
            ("Perform", "1.6;program:3,worlds:1.2|1;camera:0.9,live:2|0.9;mpd"),
            ("Bind", "1;worlds,camera|1.2;live|1.4;mpd:2,log"),
            ("Tune", "1;program,live:1.5|2.2;settings")
        };

        // The size of the world and how much is in it; the rest starts as each Lab does.
        private static readonly (string key, string value)[] Defaults =
        {
            ("Skyline Radius", "300"),
            ("Skyline Cull Distance", "1500"),
            ("Arbor Area Radius", "480"),
            ("Arbor Inner Radius", "330"),
            ("Arbor Path Band", "60"),
            ("Arbor Tree Count", "3000"),
            ("Arbor Cull Distance", "600"),
            ("Arbor Fauna Count Scale", "3"),
            ("Arbor Collage", "false"),
            ("Arbor Collage Backdrop", "0"),
            ("Arbor Cutout Auto Beats", "0")
        };

        // Pale clay under a bright overcast sky (as Skyline).
        private static readonly (string key, string value)[] CityLook =
        {
            ("Arbor Sky Zenith", "#D6D3CD"), ("Arbor Sky Horizon", "#EAE7E2"), ("Arbor Sky Ground", "#A8A49E"),
            ("Arbor Sky Mottling", "0.03"), ("Arbor Ground Plane", "true"), ("Arbor Fog Density", "0.0012"),
            ("Arbor Fog Height Falloff", "0.008"), ("Arbor Ambient", "0.9"), ("Arbor Ambient Color", "#F2EEE8"),
            ("Arbor Key Light", "0.6"), ("Arbor Light Pitch", "50"), ("Arbor Light Yaw", "150"),
            ("Arbor Grade", "false"), ("Arbor Dust", "false"), ("Arbor Focus", "false"), ("Arbor Rays", "false"),
            ("Arbor Camera Loop Beats", "320"), ("Arbor Camera Orbit Distance", "1.3"),
            ("Arbor Camera Orbit Elevation", "12")
        };

        // A warm room under a cold navy winter sky (as Sento); the orbit circles the roof and chimney from outside.
        private static readonly (string key, string value)[] SentoLook =
        {
            ("Arbor Sky Zenith", "#18223A"), ("Arbor Sky Horizon", "#3C4A68"), ("Arbor Sky Ground", "#D8B48E"),
            ("Arbor Sky Mottling", "0.03"), ("Arbor Ground Plane", "true"), ("Arbor Fog Density", "0.004"),
            ("Arbor Fog Height Falloff", "0.05"), ("Arbor Ambient", "3"), ("Arbor Ambient Color", "#FFB070"),
            ("Arbor Key Light", "0.6"), ("Arbor Light Pitch", "55"), ("Arbor Light Yaw", "150"),
            ("Arbor Grade", "false"), ("Arbor Dust", "false"), ("Arbor Focus", "false"), ("Arbor Rays", "false"),
            ("Arbor Camera Loop Beats", "128"), ("Arbor Camera Orbit Distance", "2.2"),
            ("Arbor Camera Orbit Elevation", "20")
        };

        // Under the bath: the sky and fog turn into deep water, with drifting specks.
        private static readonly (string key, string value)[] SeaLook =
        {
            ("Arbor Sky Zenith", "#1A5A73"), ("Arbor Sky Horizon", "#0E3A50"), ("Arbor Sky Ground", "#06141E"),
            ("Arbor Sky Mottling", "0.08"), ("Arbor Ground Plane", "false"), ("Arbor Fog Density", "0.06"),
            ("Arbor Fog Height Falloff", "0"), ("Arbor Ambient", "1.2"), ("Arbor Ambient Color", "#6FB7C9"),
            ("Arbor Key Light", "0.5"), ("Arbor Light Pitch", "70"), ("Arbor Light Yaw", "150"),
            ("Arbor Grade", "false"), ("Arbor Dust", "true"), ("Arbor Focus", "false"), ("Arbor Rays", "false"),
            ("Arbor Camera Loop Beats", "96"), ("Arbor Camera Orbit Distance", "0.9"),
            ("Arbor Camera Orbit Elevation", "5")
        };

        // Dark sky, pale horizon, haze and light shafts (as Arbor).
        private static readonly (string key, string value)[] ForestLook =
        {
            ("Arbor Sky Zenith", "#0D0D0E"), ("Arbor Sky Horizon", "#C7C7C2"), ("Arbor Sky Ground", "#333333"),
            ("Arbor Sky Mottling", "0.12"), ("Arbor Ground Plane", "true"), ("Arbor Fog Density", "0.015"),
            ("Arbor Fog Height Falloff", "0.04"), ("Arbor Ambient", "0.5"), ("Arbor Ambient Color", "#FFF2D9"),
            ("Arbor Key Light", "0.8"), ("Arbor Light Pitch", "40"), ("Arbor Light Yaw", "30"),
            ("Arbor Grade", "true"), ("Arbor Dust", "true"), ("Arbor Focus", "false"), ("Arbor Rays", "true"),
            ("Arbor Camera Loop Beats", "1700"), ("Arbor Camera Orbit Distance", "1.15"),
            ("Arbor Camera Orbit Elevation", "12")
        };

        [MenuItem("Krab/Shows/2612/Create World Scene")]
        public static void CreateScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(ScenePath))
                throw new InvalidOperationException($"{ScenePath} must not exist; create in Edit Mode.");

            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var scope = new GameObject("World Prefs").AddComponent<ArborPrefsScope>();
                scope.Prefix = Prefix;
                foreach (var (key, value) in Defaults)
                    scope.SetDefault(key, value);
                foreach (var (key, value) in CityLook)
                    scope.SetDefault(key, value);

                var outputCamera = ArborSceneSetup.CreateOutputCamera();
                ArborSceneSetup.CreateCommon();
                var light = ArborSceneSetup.CreateLight();
                var paths = new GameObject("Paths").transform;
                var cityPath = CreatePath("City Path", paths);
                var sentoPath = CreatePath("Sento Path", paths);
                var seaPath = CreatePath("Sea Path", paths);
                var forestPath = CreatePath("Forest Path", paths);

                var layer = CreateLayer(outputCamera, light, cityPath, sentoPath, forestPath);
                var focus = new GameObject("World Focus").transform;
                var city = layer.GetComponent<SkylineCity>();
                var zonesObject = new GameObject("World Zones");
                var cityZone = CreateZone(zonesObject.transform, "City", cityPath, city, new Vector3(0f, 40f, 0f),
                    1f, new Color(1f, 0.97f, 0.92f), CityLook);
                var rig = ArborSceneSetup.CreateShots(layer.GetComponent<CinemachineBrain>(), cityZone, cityPath,
                    focus);
                var sento = CreateZone(zonesObject.transform, "Sento", sentoPath, layer.GetComponent<SentoBath>(),
                    new Vector3(0f, SentoSceneSetupFocusHeight, 0f), 1f, SentoSceneSetup.LightColor, SentoLook);
                var sea = CreateZone(zonesObject.transform, "Sea", seaPath, null, new Vector3(0f, -2f, 0f), 0f,
                    new Color(0.62f, 0.86f, 1f), SeaLook);
                sea.SetAreaRadius(3.5f);
                sea.SetLoop(4f, -2.2f);
                var forest = CreateZone(zonesObject.transform, "Forest", forestPath, layer.GetComponent<ArborForest>(),
                    new Vector3(0f, 30f, 0f), 1f, new Color(1f, 0.97f, 0.92f), ForestLook);

                var zones = zonesObject.AddComponent<WorldZones>();
                zones.Rig = rig;
                zones.Focus = focus;
                zones.Light = light;
                zones.Scope = scope;
                zones.Zones = new[] { cityZone, sento, sea, forest };

                CreateCutout(outputCamera, layer.GetComponent<ArborFauna>());
                CreateConsole(zones);

                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
                if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Could not save Scene.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);

                EditorSceneManager.CloseScene(scene, true);
            }
        }

        // SentoSceneSetup keeps its focus height private; the bathhouse is 3.6 m tall.
        private const float SentoSceneSetupFocusHeight = 1.2f;

        private static SplineContainer CreatePath(string name, Transform parent)
        {
            var path = new GameObject(name, typeof(SplineContainer)).GetComponent<SplineContainer>();
            path.transform.SetParent(parent, false);
            return path;
        }

        private static WorldZone CreateZone(Transform parent, string name, SplineContainer path, MonoBehaviour stage,
            Vector3 focus, float heightScale, Color lightColor, (string key, string value)[] look)
        {
            var zoneObject = new GameObject(name);
            zoneObject.transform.SetParent(parent, false);
            var zone = zoneObject.AddComponent<WorldZone>();
            zone.DisplayName = name;
            zone.Path = path;
            zone.Stage = stage;
            zone.Focus = focus;
            zone.HeightScale = heightScale;
            zone.LightColor = lightColor;
            foreach (var (key, value) in look)
                zone.SetLook(key, value);

            return zone;
        }

        // One overlay camera draws the sky and every world, with the Arbor screen effects on top.
        private static GameObject CreateLayer(Camera outputCamera, Light light, SplineContainer cityPath,
            SplineContainer sentoPath, SplineContainer forestPath)
        {
            var layerObject = new GameObject("World", typeof(Camera));
            var camera = layerObject.GetComponent<Camera>();
            camera.nearClipPlane = ArborSceneSetup.NearClip;
            camera.farClipPlane = ArborSceneSetup.FarClip;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderType = CameraRenderType.Overlay;
            cameraData.renderPostProcessing = true;
            layerObject.AddComponent<OverlayLayerCamera>().BaseCamera = outputCamera;

            var atmosphere = layerObject.AddComponent<ArborAtmosphere>();
            atmosphere.SkyShader = Load<Shader>("Arbor/Shaders/ArborSky.shader");
            atmosphere.Light = light;

            var city = layerObject.AddComponent<SkylineCity>();
            city.Shader = Load<Shader>("Skyline/Shaders/SkylineBuilding.shader");
            city.Path = cityPath;
            city.ClearHalf = SentoLayout.Reach;
            city.LowRadius = LowRadius;
            layerObject.AddComponent<SkylineTraffic>().Shader = Load<Shader>("Skyline/Shaders/SkylinePiece.shader");

            var bath = layerObject.AddComponent<SentoBath>();
            bath.Shader = Load<Shader>("Skyline/Shaders/SkylineBuilding.shader");
            bath.PieceShader = Load<Shader>("Skyline/Shaders/SkylinePiece.shader");
            bath.MirrorShader = Load<Shader>("Sento/Shaders/SentoMirror.shader");
            bath.Path = sentoPath;
            var sea = layerObject.AddComponent<SentoSea>();
            sea.LifeShader = Load<Shader>("Sento/Shaders/SentoSeaLife.shader");
            sea.WaterShader = Load<Shader>("Sento/Shaders/SentoWater.shader");

            var forest = layerObject.AddComponent<ArborForest>();
            forest.Shader = Load<Shader>("Arbor/Shaders/ArborTube.shader");
            forest.LeafShader = Load<Shader>("Arbor/Shaders/ArborLeaf.shader");
            forest.Compute = Load<ComputeShader>("Arbor/Shaders/ArborTube.compute");
            forest.Path = forestPath;
            var pathway = layerObject.AddComponent<ArborPathway>();
            pathway.Compute = Load<ComputeShader>("Arbor/Shaders/ArborPath.compute");
            pathway.Forest = forest;
            var fauna = layerObject.AddComponent<ArborFauna>();
            fauna.Shader = Load<Shader>("Arbor/Shaders/ArborFauna.shader");
            fauna.Compute = Load<ComputeShader>("Arbor/Shaders/ArborFauna.compute");
            fauna.Forest = forest;

            layerObject.AddComponent<ArborWind>();
            layerObject.AddComponent<ArborGrade>();
            layerObject.AddComponent<ArborGrass>().Shader = Load<Shader>("Arbor/Shaders/ArborGrass.shader");
            layerObject.AddComponent<ArborGodRays>().Shader = Load<Shader>("Arbor/Shaders/ArborGodRays.shader");
            layerObject.AddComponent<ArborDust>().Shader = Load<Shader>("Arbor/Shaders/ArborDust.shader");

            var volume = new GameObject("World Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = ArborSceneSetup.LoadOrCreateVolumeProfile();
            layerObject.AddComponent<ArborFocus>().Volume = volume;
            layerObject.AddComponent<ArborPostEffect>().Shader = Load<Shader>("Arbor/Shaders/ArborPostEffect.shader");

            layerObject.AddComponent<CinemachineBrain>();
            outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);
            return layerObject;
        }

        // As the Arbor cutout Scene: the shutter rides the world camera; the collage has its own overlay above it.
        private static void CreateCutout(Camera outputCamera, ArborFauna fauna)
        {
            var collageObject = new GameObject("Cutout Collage", typeof(Camera)) { layer = HudLayer };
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
            collage.Shader = Load<Shader>("Arbor/Shaders/ArborCutoutCollage.shader");

            var shutter = fauna.gameObject.AddComponent<ArborCutoutShutter>();
            shutter.Fauna = fauna;
            shutter.Collage = collage;
            shutter.CutShader = Load<Shader>("Arbor/Shaders/ArborCutoutCut.shader");

            var fill = fauna.gameObject.AddComponent<ArborCutoutFill>();
            fill.Fauna = fauna;
            fill.Shader = Load<Shader>("Arbor/Shaders/ArborCutoutFill.shader");
        }

        // The console replaces the RosettaUI settings window: performing panels and every IShowSettings.
        private static void CreateConsole(WorldZones zones)
        {
            // The output camera draws into a texture; this one gives the Game view a camera so the console sits on black.
            var screen = new GameObject("Screen Camera").AddComponent<Camera>();
            screen.clearFlags = CameraClearFlags.SolidColor;
            screen.backgroundColor = Color.black;
            screen.cullingMask = 0;
            screen.depth = -100f;
            var screenData = screen.GetUniversalAdditionalCameraData();
            screenData.renderPostProcessing = false;
            screenData.renderShadows = false;

            var host = new GameObject("Console");
            host.AddComponent<UIDocument>().panelSettings = LoadOrCreatePanelSettings();
            var root = host.AddComponent<ConsoleRoot>();
            var midi = host.AddComponent<ConsoleMidi>();
            var show = host.AddComponent<ShowConsole>();

            var rootObject = new SerializedObject(root);
            rootObject.FindProperty("_title").stringValue = "krab";
            rootObject.FindProperty("_subtitle").stringValue = "in the blue shirt";
            rootObject.FindProperty("_layoutKey").stringValue = "2612";
            var presets = rootObject.FindProperty("_presets");
            presets.arraySize = ConsolePresets.Length;
            for (var index = 0; index < ConsolePresets.Length; index++)
            {
                var element = presets.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("_name").stringValue = ConsolePresets[index].Name;
                element.FindPropertyRelative("_layout").stringValue = ConsolePresets[index].Layout;
            }

            rootObject.ApplyModifiedPropertiesWithoutUndo();

            var midiObject = new SerializedObject(midi);
            midiObject.FindProperty("_console").objectReferenceValue = root;
            midiObject.FindProperty("_idPrefix").stringValue = "2612.Console.";
            midiObject.ApplyModifiedPropertiesWithoutUndo();

            var showObject = new SerializedObject(show);
            showObject.FindProperty("_console").objectReferenceValue = root;
            showObject.FindProperty("_midi").objectReferenceValue = midi;
            showObject.FindProperty("_zones").objectReferenceValue = zones;
            showObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static PanelSettings LoadOrCreatePanelSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (settings) return settings;

            Directory.CreateDirectory(Path.GetDirectoryName(PanelSettingsPath)!);
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.name = "ShowPanelSettings";
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ConsoleThemePath);
            settings.scaleMode = PanelScaleMode.ConstantPhysicalSize;
            settings.referenceDpi = 96f;
            settings.fallbackDpi = 96f;
            AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            AssetDatabase.SaveAssets();
            return settings;
        }

        private static T Load<T>(string path) where T : UnityEngine.Object => ArborSceneSetup.Load<T>(Root + path);
    }
}
