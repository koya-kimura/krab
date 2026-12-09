using System;
using System.Collections.Generic;
using System.IO;
using Krab.Common.Midi.Devices.ApcMiniMk2;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Common.Midi.Input;
using Krab.Common.Midi.Output;
using Krab.Common.Midi.Views;
using Krab.Common.Output;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Krab.Common.Editor
{
    /// <summary>
    /// Shared steps of the Editor tools that build sample Scenes: a new Scene saved to a path that must not exist yet,
    /// the output camera, and the common services with MIDI and an EventSystem.
    /// </summary>
    public static class SampleSceneBuilder
    {
        public static readonly IReadOnlyList<string> CommonPrefabs = new[]
        {
            "Assets/Krab/Common/Prefabs/SceneContainer.prefab",
            "Assets/Krab/Modules/Console/Prefabs/SettingsWindow.prefab",
            "Assets/Krab/Common/Prefabs/OutputSender.prefab",
            "Assets/Krab/Common/Prefabs/OutputPreview.prefab",
            "Assets/Krab/Common/Prefabs/ApplicationFrameSetting.prefab",
            "Assets/Krab/Common/Prefabs/BPMManager.prefab"
        };

        /// <summary>
        /// Creates an empty Scene next to the open ones, runs <paramref name="build"/> with it active, saves it to
        /// <paramref name="scenePath"/> and closes it. Fails in Play Mode or when the file already exists.
        /// </summary>
        public static void Create(string scenePath, Action build)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(scenePath))
                throw new InvalidOperationException($"{scenePath} must not exist; create in Edit Mode.");

            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                build();

                Directory.CreateDirectory(Path.GetDirectoryName(scenePath)!);
                if (!EditorSceneManager.SaveScene(scene, scenePath)) throw new IOException("Could not save Scene.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);

                EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>The main camera, cleared to black, whose image goes to the output.</summary>
        public static Camera CreateOutputCamera()
        {
            var outputObject = new GameObject("Main Camera", typeof(Camera));
            outputObject.tag = "MainCamera";
            outputObject.AddComponent<OutputTextureProvider>();
            var camera = outputObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.GetUniversalAdditionalCameraData();
            return camera;
        }

        /// <summary>
        /// The common prefabs under one "Common" object and an EventSystem for the settings UI; with
        /// <paramref name="withMidi"/>, also MIDI with on-screen APC mini mk2 / MPD218 pads.
        /// </summary>
        public static void CreateCommon(bool withMidi)
        {
            var common = new GameObject("Common");
            foreach (var path in CommonPrefabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab) throw new FileNotFoundException("Common prefab is missing.", path);

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                instance.transform.SetParent(common.transform, false);
            }

            if (withMidi)
                _ = new GameObject("MIDI", typeof(MidiOutput), typeof(MidiInputManager), typeof(ApcMiniMk2Simulator),
                    typeof(Mpd218Simulator), typeof(MidiBindingUi));
            _ = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
    }
}
