using System;
using System.IO;
using System.Linq;
using Krab.Common.Output.Layers;
using Krab.Shows.ShirtMeetsLausbub.World;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor;
using Krab.Shows.ShirtMeetsLausbub.World.Atmosphere;
using Krab.Shows.ShirtMeetsLausbub.World.Cameras;
using Krab.Shows.ShirtMeetsLausbub.World.Cutout;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Fauna;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest;
using Krab.Shows.ShirtMeetsLausbub.World.Arrangement;
using Krab.Shows.ShirtMeetsLausbub.World.Lake;
using Krab.Shows.ShirtMeetsLausbub.World.Skyline;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

namespace Krab.Shows.ShirtMeetsLausbub.Editor
{
    /// <summary>
    /// Builds the show's one world: the lake in the middle of the city, the water under its surface, and the
    /// forest in a ring around the city, all drawn by one overlay layer and filmed by the Arbor cameras.
    /// <see cref="WorldZones"/> moves between them. Settings are kept under "World." apart from the Labs.
    /// </summary>
    public static partial class WorldSceneBuilder
    {
        public const string ScenePath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/Samples/World.unity";

        private const string Root = "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/";
        private const string Prefix = "World";
        private const float LowRadius = 60f;

        // The city keeps clear a little past the lake's shore stones; the streets around it end there.
        private const float LakeClearRadius = LakeLife.Radius + 4f;

        // The size of the world and how much is in it; the rest starts as each Lab does.
        private static readonly (string key, string value)[] Defaults =
        {
            ("Skyline Radius", "300"),
            ("Skyline Cull Distance", "1500"),
            ("Arbor Area Radius", "480"),
            ("Arbor Path Band", "60"),
            ("Arbor Tree Count", "3000"),
            ("Arbor Cull Distance", "600"),
            ("Arbor Fauna Count Scale", "3")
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

        // Under the lake: the sky and fog turn into green fresh water, with drifting specks.
        private static readonly (string key, string value)[] UnderLakeLook =
        {
            ("Arbor Sky Zenith", "#4E7A52"), ("Arbor Sky Horizon", "#24442E"), ("Arbor Sky Ground", "#0A1A10"),
            ("Arbor Sky Mottling", "0.08"), ("Arbor Ground Plane", "false"), ("Arbor Fog Density", "0.012"),
            ("Arbor Fog Height Falloff", "0"), ("Arbor Ambient", "1.2"), ("Arbor Ambient Color", "#8FC49A"),
            ("Arbor Key Light", "0.5"), ("Arbor Light Pitch", "70"), ("Arbor Light Yaw", "150"),
            ("Arbor Grade", "false"), ("Arbor Dust", "true"), ("Arbor Focus", "false"), ("Arbor Rays", "false"),
            ("Arbor Camera Loop Beats", "160"), ("Arbor Camera Orbit Distance", "0.9"),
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
                var outputCamera = CreateOutputCamera();
                CreateCommon();
                var light = CreateLight();
                BuildWorld(outputCamera, light, null);
                CreateConsole();

                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
                if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Could not save Scene.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);

                EditorSceneManager.CloseScene(scene, true);
            }
        }

        // Everything of the world but the output camera, Common and light. With a parent, it all goes under it.
        private static OverlayLayerCamera BuildWorld(
            Camera outputCamera, Light light, Transform parent)
        {
            var scope = new GameObject("World Prefs").AddComponent<WorldPrefsScope>();
            scope.Prefix = Prefix;
            foreach (var (key, value) in Defaults)
                scope.SetDefault(key, value);
            foreach (var (key, value) in CityLook)
                scope.SetDefault(key, value);

            var paths = new GameObject("Paths").transform;
            var cityPath = CreatePath("City Path", paths);
            var underPath = CreatePath("Under the Lake Path", paths);
            var forestPath = CreatePath("Forest Path", paths);

            var layer = CreateLayer(outputCamera, light, cityPath, forestPath);
            var focus = new GameObject("World Focus").transform;
            var city = layer.GetComponent<SkylineCity>();
            var zonesObject = new GameObject("World Zones");
            var cityZone = CreateZone(zonesObject.transform, "City", cityPath, city, new Vector3(0f, 40f, 0f),
                1f, new Color(1f, 0.97f, 0.92f), CityLook);
            var rig = CreateShots(cityZone, cityPath, focus);
            var under = CreateZone(zonesObject.transform, "Under the Lake", underPath, null, UnderLakeFocus, 0f,
                new Color(0.7f, 0.95f, 0.75f), UnderLakeLook);
            SetUnderLakeLoop(under);
            var forest = CreateZone(zonesObject.transform, "Forest", forestPath, layer.GetComponent<ArborForest>(),
                new Vector3(0f, 30f, 0f), 1f, new Color(1f, 0.97f, 0.92f), ForestLook);

            var zones = zonesObject.AddComponent<WorldZones>();
            zones.Focus = focus;
            zones.Light = light;
            // Only the forest's ground and path: no trees, grass, animals, buildings, cars or lake, far or near.
            var bare = CreateZone(zonesObject.transform, "Bare Land", forestPath, layer.GetComponent<ArborForest>(),
                new Vector3(0f, 30f, 0f), 1f, new Color(1f, 0.97f, 0.92f), ForestLook);
            bare.Show(false, false, false);
            cityZone.Show(true, false, false);
            under.Show(false, true, false);
            forest.Show(false, false, true);
            zones.Zones = new[] { cityZone, under, forest, bare };
            AddArrangement(layer.gameObject, rig);

            CreateCutout(layer.GetComponent<ArborFauna>());
            if (parent)
            {
                foreach (var root in new[] { scope.transform, paths, layer.transform, focus, zonesObject.transform,
                             rig.transform, layer.GetComponent<WorldFocus>().Volume.transform })
                    root.SetParent(parent, true);
            }

            return layer.GetComponent<OverlayLayerCamera>();
        }

        private static readonly Vector3 UnderLakeFocus = new(0f, -2.5f, 0f);

        // Inside the water, halfway out from the middle, above the weeds.
        private static void SetUnderLakeLoop(WorldZone zone)
        {
            zone.SetAreaRadius(LakeLife.Radius * 0.5f);
            zone.SetLoop(LakeLife.Radius * 0.45f, -5f);
        }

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
            SplineContainer forestPath)
        {
            var layerObject = new GameObject("World", typeof(Camera));
            var camera = layerObject.GetComponent<Camera>();
            camera.nearClipPlane = NearClip;
            camera.farClipPlane = FarClip;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderType = CameraRenderType.Overlay;
            cameraData.renderPostProcessing = true;
            layerObject.AddComponent<OverlayLayerCamera>().BaseCamera = outputCamera;

            var atmosphere = layerObject.AddComponent<WorldAtmosphere>();
            atmosphere.SkyShader = Load<Shader>("Shaders/WorldSky.shader");
            atmosphere.Light = light;

            var city = layerObject.AddComponent<SkylineCity>();
            city.Shader = Load<Shader>("Skyline/Shaders/SkylineBuilding.shader");
            city.Path = cityPath;
            // Each world stands alone: no clearing in the city for the lake.
            city.ClearRadius = 0f;
            city.LowRadius = LowRadius;
            layerObject.AddComponent<SkylineTraffic>().Shader = Load<Shader>("Skyline/Shaders/SkylinePiece.shader");

            AddLake(layerObject);

            var forest = layerObject.AddComponent<ArborForest>();
            forest.Shader = Load<Shader>("Arbor/Shaders/ArborTube.shader");
            forest.LeafShader = Load<Shader>("Arbor/Shaders/ArborLeaf.shader");
            forest.Compute = Load<ComputeShader>("Arbor/Shaders/ArborTube.compute");
            forest.Path = forestPath;
            var pathway = layerObject.AddComponent<ArborPathway>();
            pathway.Compute = Load<ComputeShader>("Arbor/Shaders/ArborPath.compute");
            var fauna = layerObject.AddComponent<ArborFauna>();
            fauna.Shader = Load<Shader>("Arbor/Shaders/ArborFauna.shader");
            fauna.Compute = Load<ComputeShader>("Arbor/Shaders/ArborFauna.compute");

            layerObject.AddComponent<ArborWind>();
            layerObject.AddComponent<WorldGrade>();
            layerObject.AddComponent<ArborGrass>().Shader = Load<Shader>("Arbor/Shaders/ArborGrass.shader");
            layerObject.AddComponent<WorldGodRays>().Shader = Load<Shader>("Shaders/WorldGodRays.shader");
            layerObject.AddComponent<WorldDust>().Shader = Load<Shader>("Shaders/WorldDust.shader");

            var volume = new GameObject("World Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = LoadOrCreateVolumeProfile();
            layerObject.AddComponent<WorldFocus>().Volume = volume;

            layerObject.AddComponent<CinemachineBrain>();
            outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);
            return layerObject;
        }

        // The subject layer and the look (paint, lines, mosaic, stretch, held frames) ride the world camera.
        private static void CreateCutout(ArborFauna fauna)
        {
            var fill = fauna.gameObject.AddComponent<WorldCutoutFill>();
            AddEffects(fill);
        }

        private static void AddEffects(WorldCutoutFill fill)
        {
            var effects = fill.GetComponent<WorldLayerEffects>();
            if (!effects) effects = fill.gameObject.AddComponent<WorldLayerEffects>();
            effects.Shader = Load<Shader>("Shaders/WorldLayerEffects.shader");
            EditorUtility.SetDirty(effects);
        }

        private static LakeWater AddLake(GameObject layerObject)
        {
            var lake = layerObject.GetComponent<LakeWater>();
            if (!lake) lake = layerObject.AddComponent<LakeWater>();
            lake.LifeShader = Load<Shader>("Lake/Shaders/LakeLife.shader");
            lake.WaterShader = Load<Shader>("Lake/Shaders/LakeWater.shader");
            EditorUtility.SetDirty(lake);
            return lake;
        }

        private static void AddArrangement(GameObject layerObject, WorldCameraRig rig)
        {
            var arrangement = layerObject.GetComponent<WorldArrangement>();
            if (!arrangement) arrangement = layerObject.AddComponent<WorldArrangement>();
            arrangement.PieceShader = Load<Shader>("Skyline/Shaders/SkylinePiece.shader");
            arrangement.LifeShader = Load<Shader>("Lake/Shaders/LakeLife.shader");
            arrangement.BuildingShader = Load<Shader>("Skyline/Shaders/SkylineBuilding.shader");
            EditorUtility.SetDirty(arrangement);

            // The spotlights hang on a bar across the top of the picture.
            var spotlights = layerObject.GetComponent<WorldSpotlights>();
            if (!spotlights) spotlights = layerObject.AddComponent<WorldSpotlights>();
            spotlights.Shader = Load<Shader>("Shaders/WorldSpotBeams.shader");
            spotlights.PieceShader = Load<Shader>("Skyline/Shaders/SkylinePiece.shader");
            EditorUtility.SetDirty(spotlights);

            // The moving beams stand behind the world's subjects, lit through the spotlights.
            var beams = layerObject.GetComponent<WorldMovingBeams>();
            if (!beams) beams = layerObject.AddComponent<WorldMovingBeams>();
            beams.PieceShader = Load<Shader>("Skyline/Shaders/SkylinePiece.shader");
            EditorUtility.SetDirty(beams);
            if (!rig) return;

            // The rig's subject shots film the arrangement.
            rig.Subject = arrangement;
            EditorUtility.SetDirty(rig);
        }

        private static T Load<T>(string path) where T : UnityEngine.Object => LoadAsset<T>(Root + path);
    }
}
