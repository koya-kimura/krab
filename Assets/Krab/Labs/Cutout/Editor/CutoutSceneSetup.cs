using System;
using System.IO;
using Krab.Common.Output;
using Krab.Common.Output.Layers;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Krab.Labs.Cutout.Editor
{
    /// <summary>
    /// Builds the Cutout sample Scene: a studio of primitive-built subjects far below the output camera, each with
    /// its own capture camera, and one overlay layer that pastes the live cut-outs into a collage.
    /// </summary>
    public static class CutoutSceneSetup
    {
        public const string SampleScenePath = "Assets/Krab/Labs/Cutout/Samples/Cutout.unity";

        private const string ShaderPath = "Assets/Krab/Labs/Cutout/Shaders/CutoutCollage.shader";
        // Out of the output camera's view; the capture cameras find the subjects wherever they are.
        private static readonly Vector3 StudioPosition = new(0f, -1000f, 0f);

        private static readonly string[] CommonPrefabs =
        {
            "Assets/Krab/Common/Prefabs/SceneContainer.prefab",
            "Assets/Krab/Common/Prefabs/UiBuilder.prefab",
            "Assets/Krab/Common/Prefabs/OutputSender.prefab",
            "Assets/Krab/Common/Prefabs/OutputPreview.prefab",
            "Assets/Krab/Common/Prefabs/ApplicationFrameSetting.prefab",
            "Assets/Krab/Common/Prefabs/BPMManager.prefab"
        };

        [MenuItem("Krab/Labs/Cutout/Create Sample Scene")]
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
                var studio = CreateStudio();
                CreateCollage(outputCamera, studio);

                AssetDatabase.SaveAssets();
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

        private static CutoutStudio CreateStudio()
        {
            var studioObject = new GameObject("Cutout Studio");
            studioObject.transform.position = StudioPosition;

            var light = new GameObject("Cutout Key Light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.transform.SetParent(studioObject.transform, false);

            CutoutSampleSubjects.Create(studioObject.transform);

            var studio = studioObject.AddComponent<CutoutStudio>();
            studio.KeyLight = light;

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            return studio;
        }

        private static void CreateCollage(Camera outputCamera, CutoutStudio studio)
        {
            var layerObject = new GameObject("Cutout Collage", typeof(Camera));
            var camera = layerObject.GetComponent<Camera>();
            camera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
            layerObject.AddComponent<OverlayLayerCamera>().BaseCamera = outputCamera;

            var collage = layerObject.AddComponent<CutoutCollage>();
            collage.Studio = studio;
            collage.Shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (!collage.Shader) throw new FileNotFoundException("CutoutCollage shader is missing.", ShaderPath);

            outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);
        }

        // Shared services and an EventSystem for the settings UI. No MIDI: the sample is driven from the UI.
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

            _ = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
    }
}
