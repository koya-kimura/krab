using System;
using System.IO;
using System.Linq;
using Krab.Common.Output;
using Krab.Common.Output.Layers;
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
    // The circles of the lights turned to the audience on a layer of their own (drawn with ShapeSynth's renderer), and
    // taking out the ShapeSynth shapes the show once had.
    public static partial class WorldSceneBuilder
    {
        private const string ShapesObjectName = "World Shapes";
        private const string LightCirclesName = "Light Circles";
        // An unnamed layer for the circles' canvas, seen only by its camera.
        private const int LightCirclesLayer = 29;

        /// <summary>
        /// Takes the ShapeSynth shapes (World Shapes: their camera, canvas and performer) out of the show Scene; the
        /// show no longer uses them.
        /// </summary>
        private static void RemoveShapes(GameObject[] roots)
        {
            foreach (var shapes in roots.Where(root => root.name == ShapesObjectName).ToList())
                Object.DestroyImmediate(shapes);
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
