using System;
using System.IO;
using Krab.Common.Midi.Devices.ApcMiniMk2;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Common.Midi.Input;
using Krab.Common.Midi.Output;
using Krab.Common.Midi.Views;
using Krab.Common.Output;
using Krab.Common.Output.Layers;
using Krab.ImageLayer.Unity.Rendering;
using Krab.TypeLayout.Unity.Fonts;
using Krab.TypeLayout.Unity.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace Krab.Labs.Storefront.Editor
{
    /// <summary>Builds the Storefront sample Scene: three overlay cameras (cards, photos, text) on the output camera.</summary>
    public static class StorefrontSceneSetup
    {
        public const string SampleScenePath = "Assets/Krab/Labs/Storefront/Samples/Storefront.unity";

        private const string ImageShaderPath = "Assets/Krab/Modules/ImageLayer/Runtime/Unity/Shaders/ImageLayerImage.shader";
        private const string FontFileName = "InterDisplay-Bold.ttf";

        private static readonly string[] CommonPrefabs =
        {
            "Assets/Krab/Common/Prefabs/SceneContainer.prefab",
            "Assets/Krab/Common/Prefabs/UiBuilder.prefab",
            "Assets/Krab/Common/Prefabs/OutputSender.prefab",
            "Assets/Krab/Common/Prefabs/OutputPreview.prefab",
            "Assets/Krab/Common/Prefabs/ApplicationFrameSetting.prefab",
            "Assets/Krab/Common/Prefabs/BPMManager.prefab"
        };

        [MenuItem("Krab/Labs/Storefront/Create Sample Scene")]
        public static void CreateSampleScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(SampleScenePath))
                throw new InvalidOperationException($"{SampleScenePath} must not exist; create in Edit Mode.");

            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var outputCamera = CreateOutputCamera();
                CreateCommon();
                CreateLayers(outputCamera);

                Directory.CreateDirectory(Path.GetDirectoryName(SampleScenePath)!);
                if (!EditorSceneManager.SaveScene(scene, SampleScenePath)) throw new IOException("Could not save Scene.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);

                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static Camera CreateOutputCamera()
        {
            var outputObject = new GameObject("Main Camera", typeof(Camera));
            outputObject.tag = "MainCamera";
            outputObject.AddComponent<OutputTextureProvider>();
            var camera = outputObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            return camera;
        }

        private static void CreateLayers(Camera outputCamera)
        {
            var root = new GameObject("Storefront");
            var back = CreateOverlay(root, "Cards", outputCamera, 0);
            var backCanvas = back.AddComponent<TypeLayoutCanvas>();
            backCanvas.TargetCamera = back.GetComponent<Camera>();

            var images = CreateOverlay(root, "Photos", outputCamera, 1).AddComponent<ImageLayerCanvas>();
            images.Shader = AssetDatabase.LoadAssetAtPath<Shader>(ImageShaderPath);
            if (!images.Shader) throw new FileNotFoundException("ImageLayer shader is missing.", ImageShaderPath);

            var front = CreateOverlay(root, "Text And Motion", outputCamera, 2);
            front.AddComponent<TypeLayoutCanvas>().TargetCamera = front.GetComponent<Camera>();
            var font = new SerializedObject(front.AddComponent<TypeLayoutFont>());
            font.FindProperty("_fileName").stringValue = FontFileName;
            font.ApplyModifiedPropertiesWithoutUndo();

            var layer = front.AddComponent<StorefrontLayer>();
            layer.BackCanvas = backCanvas;
            layer.Images = images;
        }

        private static GameObject CreateOverlay(GameObject root, string name, Camera outputCamera, int order)
        {
            var overlay = new GameObject(name, typeof(Camera));
            overlay.transform.SetParent(root.transform, false);
            var layerCamera = overlay.AddComponent<OverlayLayerCamera>();
            layerCamera.BaseCamera = outputCamera;
            layerCamera.Order = order;
            return overlay;
        }

        // Shared services, MIDI with on-screen pads, and an EventSystem for the settings UI.
        private static void CreateCommon()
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
    }
}
