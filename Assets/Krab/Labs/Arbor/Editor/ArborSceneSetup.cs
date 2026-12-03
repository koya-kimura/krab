using System;
using System.IO;
using Krab.Common.Midi.Devices.ApcMiniMk2;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Common.Midi.Input;
using Krab.Common.Midi.Output;
using Krab.Common.Midi.Views;
using Krab.Common.Output;
using Krab.Common.Output.Layers;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Krab.Labs.Arbor.Editor
{
    /// <summary>Builds the Arbor sample Scene: the output camera with one overlay layer that orbits the tree.</summary>
    public static class ArborSceneSetup
    {
        public const string SampleScenePath = "Assets/Krab/Labs/Arbor/Samples/Arbor.unity";

        private const string ShaderPath = "Assets/Krab/Labs/Arbor/Shaders/ArborTube.shader";
        private const string ComputePath = "Assets/Krab/Labs/Arbor/Shaders/ArborTube.compute";
        private const float NearClip = 0.05f;
        private const float FarClip = 2000f;

        private static readonly string[] CommonPrefabs =
        {
            "Assets/Krab/Common/Prefabs/SceneContainer.prefab",
            "Assets/Krab/Common/Prefabs/UiBuilder.prefab",
            "Assets/Krab/Common/Prefabs/OutputSender.prefab",
            "Assets/Krab/Common/Prefabs/OutputPreview.prefab",
            "Assets/Krab/Common/Prefabs/ApplicationFrameSetting.prefab",
            "Assets/Krab/Common/Prefabs/BPMManager.prefab"
        };

        [MenuItem("Krab/Labs/Arbor/Create Sample Scene")]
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
                CreateLayer(outputCamera);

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

        private static void CreateLayer(Camera outputCamera)
        {
            var layerObject = new GameObject("Arbor", typeof(Camera));
            var camera = layerObject.GetComponent<Camera>();
            camera.nearClipPlane = NearClip;
            camera.farClipPlane = FarClip;
            camera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
            layerObject.AddComponent<OverlayLayerCamera>().BaseCamera = outputCamera;

            var tree = layerObject.AddComponent<ArborTree>();
            tree.Shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (!tree.Shader) throw new FileNotFoundException("Arbor shader is missing.", ShaderPath);

            tree.Compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputePath);
            if (!tree.Compute) throw new FileNotFoundException("Arbor compute shader is missing.", ComputePath);

            layerObject.AddComponent<ArborOrbit>().Tree = tree;
            outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);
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
