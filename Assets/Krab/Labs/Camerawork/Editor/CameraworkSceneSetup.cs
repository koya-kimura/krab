using System;
using System.IO;
using Krab.Common.Output.Layers;
using Krab.Labs.Arbor;
using Krab.Labs.Arbor.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Krab.Labs.Camerawork.Editor
{
    /// <summary>
    /// Builds the Camerawork sample Scene: the output camera with one overlay layer that the rig moves, a world of
    /// primitives under plain lit materials, a soft sun with shadows, and a pale sky with distance fog.
    /// </summary>
    public static class CameraworkSceneSetup
    {
        public const string SampleScenePath = "Assets/Krab/Labs/Camerawork/Samples/Camerawork.unity";

        public const string ForestScenePath = "Assets/Krab/Labs/Camerawork/Samples/CameraworkForest.unity";

        private static readonly Color Sky = new(0.78f, 0.84f, 0.9f);

        // The Lab forest as it is, with its own settings keys ("CameraworkForest.Arbor Zoom") and the trial MPD218
        // layout driving its camera.
        [MenuItem("Krab/Labs/Camerawork/Create Forest Sample Scene")]
        public static void CreateForestScene()
        {
            ArborSceneSetup.CreateScene(ForestScenePath, false, rig =>
            {
                new GameObject("Camerawork Forest Prefs").AddComponent<ArborPrefsScope>().Prefix = "CameraworkForest";
                var midi = rig.gameObject.AddComponent<CameraworkMidi>();
                midi.Rig = rig;
                midi.Focus = rig.Brain.GetComponent<ArborFocus>();
            });
        }

        [MenuItem("Krab/Labs/Camerawork/Create Sample Scene")]
        public static void CreateSampleScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(SampleScenePath))
                throw new InvalidOperationException($"{SampleScenePath} must not exist; create in Edit Mode.");

            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var outputCamera = ArborSceneSetup.CreateOutputCamera();
                outputCamera.backgroundColor = Sky;
                ArborSceneSetup.CreateCommon();

                var light = ArborSceneSetup.CreateLight();
                light.shadows = LightShadows.Soft;
                light.transform.rotation = Quaternion.Euler(45f, 150f, 0f);
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.75f, 0.8f, 0.88f);
                RenderSettings.ambientEquatorColor = new Color(0.7f, 0.7f, 0.7f);
                RenderSettings.ambientGroundColor = new Color(0.45f, 0.42f, 0.4f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = Sky;
                RenderSettings.fogStartDistance = 40f;
                RenderSettings.fogEndDistance = 260f;

                var world = new GameObject("World").transform;
                var subjects = CameraworkWorld.Build(world);

                var layerObject = new GameObject("Camerawork", typeof(Camera));
                var camera = layerObject.GetComponent<Camera>();
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = ArborSceneSetup.FarClip;
                var cameraData = camera.GetUniversalAdditionalCameraData();
                cameraData.renderType = CameraRenderType.Overlay;
                cameraData.renderShadows = true;
                layerObject.AddComponent<OverlayLayerCamera>().BaseCamera = outputCamera;
                outputCamera.GetUniversalAdditionalCameraData().cameraStack.Add(camera);
                layerObject.AddComponent<CameraworkRig>().Subjects = subjects.ToArray();

                Directory.CreateDirectory(Path.GetDirectoryName(SampleScenePath)!);
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene, SampleScenePath))
                    throw new IOException("Could not save Scene.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);

                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
