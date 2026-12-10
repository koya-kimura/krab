using System;
using System.IO;
using System.Linq;
using Krab.Common.Output;
using Krab.ShapeSynth.Performance;
using Krab.ShapeSynth.Unity;
using Krab.ShapeSynth.Unity.Rendering;
using Krab.Shows.ShirtMeetsLausbub.World.Atmosphere;
using Krab.Shows.ShirtMeetsLausbub.World.Shapes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Krab.Shows.ShirtMeetsLausbub.Editor
{
    // ShapeSynth's shapes between the arrangement and the world (WorldShapes): a camera of their own, ShapeSynth's
    // canvas and performer on it, and the four shapes played from the console.
    public static partial class WorldSceneBuilder
    {
        private const string ShapesObjectName = "World Shapes";

        // Saved ShapeSynth presets (Mono/457, Mono/451, Motion/493, Motion/496), named as they are there.
        private static readonly (string Id, string Name)[] ShowShapes =
        {
            ("4ecbbb5476db417ea46f3124f073c210", "Column Rise"),
            ("5b60ada0489c4716b82b495e765c1e83", "Band Wipe"),
            ("8204f387c77e49bfa4fd58534bf9a623", "Anticipate"),
            ("179973c7bbd34c46aca8b9eee5c195b7", "Pose")
        };

        /// <summary>Adds (or rebuilds) the shapes in the show Scene, which must be open and active, in Edit Mode.</summary>
        [MenuItem("Krab/Shows/2612/Add World Shapes")]
        public static void AddShowShapes()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ShowScenePath)
                throw new InvalidOperationException($"Open {ShowScenePath} as the active Scene in Edit Mode.");

            var roots = scene.GetRootGameObjects();
            foreach (var old in roots.Where(root => root.name == ShapesObjectName)) Object.DestroyImmediate(old);

            var output = roots.SelectMany(root => root.GetComponentsInChildren<OutputTextureProvider>(true)).Single()
                .GetComponent<Camera>();
            var shapes = new GameObject(ShapesObjectName) { layer = WorldShapes.Layer };
            SceneManager.MoveGameObjectToScene(shapes, scene);
            var camera = shapes.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.cullingMask = 1 << WorldShapes.Layer;
            camera.depth = output.depth - 1f;
            shapes.AddComponent<TargetCameraCanvas>().TargetCamera = camera;
            var controller = shapes.AddComponent<ShapeSynthController>();
            var controllerObject = new SerializedObject(controller);
            controllerObject.FindProperty("_outputCamera").objectReferenceValue = camera;
            controllerObject.FindProperty("_invertTargetY").boolValue = true;
            controllerObject.ApplyModifiedPropertiesWithoutUndo();
            var performance = shapes.AddComponent<ShapeSynthPerformance>();

            var worldShapes = shapes.AddComponent<WorldShapes>();
            var shapesObject = new SerializedObject(worldShapes);
            shapesObject.FindProperty("_camera").objectReferenceValue = camera;
            shapesObject.FindProperty("_output").objectReferenceValue = output;
            shapesObject.FindProperty("_performance").objectReferenceValue = performance;
            var ids = shapesObject.FindProperty("_presetIds");
            var names = shapesObject.FindProperty("_names");
            ids.arraySize = names.arraySize = ShowShapes.Length;
            for (var index = 0; index < ShowShapes.Length; index++)
            {
                ids.GetArrayElementAtIndex(index).stringValue = ShowShapes[index].Id;
                names.GetArrayElementAtIndex(index).stringValue = ShowShapes[index].Name;
            }

            shapesObject.ApplyModifiedPropertiesWithoutUndo();
            AddLightDots(roots, shapes);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Scene.");
        }

        /// <summary>Adds (or rewires) the circles where the spotlights hang to the show Scene's shapes, in Edit Mode.</summary>
        [MenuItem("Krab/Shows/2612/Add World Light Dots")]
        public static void AddShowLightDots()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ShowScenePath)
                throw new InvalidOperationException($"Open {ShowScenePath} as the active Scene in Edit Mode.");

            var roots = scene.GetRootGameObjects();
            AddLightDots(roots, roots.Single(root => root.name == ShapesObjectName));
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Scene.");
        }

        private static void AddLightDots(GameObject[] roots, GameObject shapes)
        {
            var lights = roots.SelectMany(root => root.GetComponentsInChildren<WorldSpotlights>(true)).Single();
            var dots = shapes.GetComponent<WorldLightDots>();
            if (!dots) dots = shapes.AddComponent<WorldLightDots>();
            var dotsObject = new SerializedObject(dots);
            dotsObject.FindProperty("_lights").objectReferenceValue = lights;
            dotsObject.FindProperty("_camera").objectReferenceValue = shapes.GetComponent<Camera>();
            dotsObject.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
