using System;
using System.IO;
using System.Linq;
using Krab.Common.Output;
using Krab.Common.Output.Layers;
using Krab.ShapeSynth.Performance;
using Krab.ShapeSynth.Unity;
using Krab.ShapeSynth.Unity.Rendering;
using Krab.Shows.ShirtMeetsLausbub.World.Atmosphere;
using Krab.Shows.ShirtMeetsLausbub.World.Shapes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Krab.Shows.ShirtMeetsLausbub.Editor
{
    // ShapeSynth's shapes between the arrangement and the world (WorldShapes): a camera of their own, ShapeSynth's
    // canvas and performer on it, and the four shapes played from the console.
    public static partial class WorldSceneBuilder
    {
        private const string ShapesObjectName = "World Shapes";
        private const string LightCirclesName = "Light Circles";
        // An unnamed layer for the circles' canvas, seen only by its camera (the shapes have 30).
        private const int LightCirclesLayer = 29;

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
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Scene.");
        }

        /// <summary>
        /// Adds (or rebuilds) the layer of the circles of the spotlights turned to the audience, under the text, to the
        /// show Scene in Edit Mode; removes the old circles where the lights hung.
        /// </summary>
        [MenuItem("Krab/Shows/2612/Add World Light Circles")]
        public static void AddShowLightCircles()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ShowScenePath)
                throw new InvalidOperationException($"Open {ShowScenePath} as the active Scene in Edit Mode.");

            AddLightCircles(scene.GetRootGameObjects());
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Scene.");
        }

        // A layer of its own between the text and the world: its camera, a canvas and the circles, in the mixer.
        private static void AddLightCircles(GameObject[] roots)
        {
            // The old circles where the lights hung (WorldLightDots, gone).
            foreach (var shapes in roots.Where(root => root.name == ShapesObjectName))
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(shapes);

            var lights = roots.SelectMany(root => root.GetComponentsInChildren<WorldSpotlights>(true)).Single();
            var mixer = roots.SelectMany(root => root.GetComponentsInChildren<LayerMixer>(true)).Single();
            var output = roots.SelectMany(root => root.GetComponentsInChildren<OutputTextureProvider>(true)).Single()
                .GetComponent<Camera>();
            foreach (var old in mixer.GetComponentsInChildren<WorldLightCircles>(true))
                Object.DestroyImmediate(old.gameObject);

            var layerObject = new GameObject(LightCirclesName) { layer = LightCirclesLayer };
            layerObject.transform.SetParent(mixer.transform, false);
            var camera = layerObject.AddComponent<Camera>();
            camera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
            camera.cullingMask = 1 << LightCirclesLayer;
            var overlay = layerObject.AddComponent<OverlayLayerCamera>();
            overlay.BaseCamera = output;
            layerObject.AddComponent<TargetCameraCanvas>().TargetCamera = camera;
            var circles = layerObject.AddComponent<WorldLightCircles>();
            var circlesObject = new SerializedObject(circles);
            circlesObject.FindProperty("_lights").objectReferenceValue = lights;
            circlesObject.FindProperty("_camera").objectReferenceValue = camera;
            circlesObject.FindProperty("_softShader").objectReferenceValue =
                Load<Shader>("Shaders/WorldLightCirclesSoft.shader");
            circlesObject.ApplyModifiedPropertiesWithoutUndo();

            // In the mixer just behind the text (the first, frontmost layer).
            var mixerObject = new SerializedObject(mixer);
            var entries = mixerObject.FindProperty("_layers");
            for (var index = entries.arraySize - 1; index >= 0; index--)
            {
                if (entries.GetArrayElementAtIndex(index).FindPropertyRelative("_name").stringValue == LightCirclesName)
                    entries.DeleteArrayElementAtIndex(index);
            }

            var at = Mathf.Min(1, entries.arraySize);
            entries.InsertArrayElementAtIndex(at);
            var entry = entries.GetArrayElementAtIndex(at);
            entry.FindPropertyRelative("_name").stringValue = LightCirclesName;
            entry.FindPropertyRelative("_camera").objectReferenceValue = overlay;
            mixerObject.ApplyModifiedPropertiesWithoutUndo();
            for (var index = 0; index < entries.arraySize; index++)
            {
                var layer = (OverlayLayerCamera)entries.GetArrayElementAtIndex(index).FindPropertyRelative("_camera")
                    .objectReferenceValue;
                if (!layer) continue;

                layer.Order = (entries.arraySize - 1 - index) * 10;
                EditorUtility.SetDirty(layer);
            }

            var stack = output.GetUniversalAdditionalCameraData().cameraStack;
            if (!stack.Contains(camera)) stack.Add(camera);
        }
    }
}
