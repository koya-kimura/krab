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
    // Updates: menu items that bring a World Scene built before up to date in place, instead of building it again.
    public static partial class WorldSceneBuilder
    {
        /// <summary>The World sample built before, with the look in place of the old cutout and 静. Open it first, in Edit Mode.</summary>
        [MenuItem("Krab/Shows/2612/Update World Sample Cutout")]
        public static void UpdateSampleScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath)
                throw new InvalidOperationException($"Open {ScenePath} as the active Scene in Edit Mode.");

            UpdateCutout(scene.GetRootGameObjects());
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Scene.");
        }

        // The old cutout (a collage camera, and a shutter, the whole-frame post effect and 静 beside the fill, now missing
        // scripts) out; the look beside the fill.
        private static void UpdateCutout(GameObject[] roots)
        {
            foreach (var transform in roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                         .Where(transform => transform && transform.name == "Cutout Collage").ToList())
                UnityEngine.Object.DestroyImmediate(transform.gameObject);

            foreach (var camera in roots.SelectMany(root => root.GetComponentsInChildren<Camera>(true)))
            {
                var data = camera.GetUniversalAdditionalCameraData();
                if (data.renderType == CameraRenderType.Base) data.cameraStack.RemoveAll(overlay => !overlay);
            }

            foreach (var fill in roots.SelectMany(root => root.GetComponentsInChildren<WorldCutoutFill>(true)))
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(fill.gameObject);
                AddEffects(fill);
                EditorUtility.SetDirty(fill);
            }
        }

        /// <summary>
        /// The active Scene's world (the World sample or the show) with the lake in place of the bathhouse and the sea:
        /// three zones, the city, under the lake and the forest. Open it first, in Edit Mode.
        /// </summary>
        [MenuItem("Krab/Shows/2612/Update World Lake")]
        public static void UpdateLake()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Update the lake in Edit Mode.");

            var roots = scene.GetRootGameObjects();
            var city = roots.SelectMany(root => root.GetComponentsInChildren<SkylineCity>(true)).FirstOrDefault();
            var zones = roots.SelectMany(root => root.GetComponentsInChildren<WorldZones>(true)).FirstOrDefault();
            if (!city || !zones || zones.Zones.Length is < 3 or > 4)
                throw new InvalidOperationException($"{scene.path} has no world with three or four zones.");

            // The bathhouse is gone (a missing script now); the sea kept its script as the lake's water.
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(city.gameObject);
            AddLake(city.gameObject);
            city.ClearRadius = LakeClearRadius;
            EditorUtility.SetDirty(city);

            // Of four zones, the second (the bathhouse, then above the lake) goes with its path; the next is the water.
            var list = zones.Zones.ToList();
            if (list.Count == 4)
            {
                var above = list[1];
                list.RemoveAt(1);
                if (above.Path) UnityEngine.Object.DestroyImmediate(above.Path.gameObject);
                UnityEngine.Object.DestroyImmediate(above.gameObject);
                zones.Zones = list.ToArray();
                EditorUtility.SetDirty(zones);
            }

            UpdateZone(list[1], "Under the Lake", UnderLakeFocus, 0f, new Color(0.7f, 0.95f, 0.75f), UnderLakeLook);
            SetUnderLakeLoop(list[1]);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Scene.");
        }

        /// <summary>
        /// The active Scene's worlds apart: the city has no clearing for the lake (the forest is a whole disc in code).
        /// Open it first, in Edit Mode.
        /// </summary>
        [MenuItem("Krab/Shows/2612/Separate Worlds")]
        public static void SeparateWorlds()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Separate the worlds in Edit Mode.");

            var roots = scene.GetRootGameObjects();
            var city = roots.SelectMany(root => root.GetComponentsInChildren<SkylineCity>(true)).FirstOrDefault();
            if (!city) throw new InvalidOperationException($"{scene.path} has no city.");

            city.ClearRadius = 0f;
            EditorUtility.SetDirty(city);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Scene.");
        }

        private static void UpdateZone(WorldZone zone, string name, Vector3 focus, float heightScale, Color lightColor,
            (string key, string value)[] look)
        {
            zone.name = name;
            zone.DisplayName = name;
            zone.Stage = null;
            zone.Focus = focus;
            zone.HeightScale = heightScale;
            zone.LightColor = lightColor;
            foreach (var (key, value) in look)
                zone.SetLook(key, value);
            if (zone.Path) zone.Path.name = name + " Path";
            EditorUtility.SetDirty(zone);
            if (zone.Path) EditorUtility.SetDirty(zone.Path.gameObject);
        }

        /// <summary>
        /// The active Scene's world (the World sample or the show) with <see cref="WorldArrangement"/> and
        /// <see cref="WorldSpotlights"/> on its layer,
        /// and the show's console with its panel. Open it first, in Edit Mode.
        /// </summary>
        [MenuItem("Krab/Shows/2612/Update World Arrangement")]
        public static void UpdateArrangement()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Update the arrangement in Edit Mode.");

            var roots = scene.GetRootGameObjects();
            var city = roots.SelectMany(root => root.GetComponentsInChildren<SkylineCity>(true)).FirstOrDefault();
            var rig = roots.SelectMany(root => root.GetComponentsInChildren<WorldCameraRig>(true)).FirstOrDefault();
            if (!city) throw new InvalidOperationException($"{scene.path} has no world.");

            AddArrangement(city.gameObject, rig);
            // The show's console gets the arrangement panel in its layouts.
            var console = roots.SelectMany(root => root.GetComponentsInChildren<Krab.Console.Unity.ConsoleRoot>(true))
                .FirstOrDefault();
            if (console && scene.path == ShowScenePath) SetLayouts(console);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Scene.");
        }
    }
}
