using System;
using System.IO;
using Krab.Common.Midi.Input;
using Krab.Common.Midi.Output;
using Krab.Console.Midi;
using Krab.Console.Samples;
using Krab.Console.Unity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Krab.Console.Editor
{
    /// <summary>Creates Samples/ConsoleSample.unity without touching the scenes that are open.</summary>
    public static class ConsoleSampleSceneBuilder
    {
        public const string ScenePath = "Assets/Krab/Modules/Console/Samples/ConsoleSample.unity";

        private const string SettingsPath = "Assets/Krab/Modules/Console/Samples/Settings/ConsolePanelSettings.asset";
        private const string ThemePath =
            "Assets/Krab/Modules/Console/Runtime/Unity/Resources/KrabConsole/ConsoleRuntimeTheme.tss";

        private static readonly (string Name, string Layout)[] Presets =
        {
            ("Perform", "1.7;program:3,worlds:1.3|1;camera:1.3,cutout:1.2,master:0.8|1;mpd:2,layers:0.8"),
            ("Edit", "1;worlds,layers,log|1.4;program:2,cutout,master:0.7|1.1;mpd:1.4,midi:1.6,camera"),
            ("Compact", "1.4;program:2,worlds|1;mpd:2,master:0.8"),
        };

        // DI, BPM for MidiInputManager, and MIDI input. The settings UI (UiBuilder) is left out: the console is the UI.
        private static readonly string[] CommonPrefabs =
        {
            "Assets/Krab/Common/Prefabs/SceneContainer.prefab",
            "Assets/Krab/Common/Prefabs/BPMManager.prefab",
        };

        [MenuItem("Krab/Console/Create Sample Scene")]
        public static void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Create the Console sample scene in Edit Mode.");
            }

            if (File.Exists(ScenePath)) throw new InvalidOperationException($"{ScenePath} already exists; delete it first.");

            var settings = LoadOrCreatePanelSettings();
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                CreateCommon();
                CreateMainCamera();
                CreateLight();
                var subject = CreateStage();
                var programCamera = CreateProgramCamera();
                CreateConsole(settings, programCamera, subject);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            finally
            {
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }

            Debug.Log($"{nameof(ConsoleSampleSceneBuilder)}: created {ScenePath}.");
        }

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

            _ = new GameObject("MIDI", typeof(MidiOutput), typeof(MidiInputManager));
        }

        private static PanelSettings LoadOrCreatePanelSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(SettingsPath);
            if (settings) return settings;

            settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.name = "ConsolePanelSettings";
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            // Physical size keeps text readable on Retina screens and lets the dock switch to one column on small windows.
            settings.scaleMode = PanelScaleMode.ConstantPhysicalSize;
            settings.referenceDpi = 96f;
            settings.fallbackDpi = 96f;
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            return settings;
        }

        private static void CreateMainCamera()
        {
            var camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            // The screen shows only the UI; the stage is seen through the program camera's texture.
            camera.cullingMask = 0;
        }

        private static void CreateLight()
        {
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static Transform CreateStage()
        {
            var stage = new GameObject("Program Stage").transform;
            Primitive(PrimitiveType.Plane, "Floor", stage, Vector3.zero, new Vector3(4f, 1f, 4f));
            var subject = Primitive(PrimitiveType.Capsule, "Subject", stage, new Vector3(0f, 1f, 0f), Vector3.one);

            var buildings = new[]
            {
                new Vector4(-6f, 10f, 2.5f, 7f), new Vector4(-3f, 12f, 2f, 4f), new Vector4(4f, 11f, 3f, 9f),
                new Vector4(8f, 6f, 2f, 5f), new Vector4(0f, 16f, 4f, 12f), new Vector4(-9f, 4f, 2f, 3f),
            };
            foreach (var building in buildings)
            {
                Primitive(PrimitiveType.Cube, "Building", stage, new Vector3(building.x, building.w * 0.5f, building.y),
                    new Vector3(building.z, building.w, building.z));
            }

            // Trees line both sides of the subject so the default shots look past them, not through them.
            for (var index = 0; index < 6; index++)
            {
                var x = (index % 2 == 0 ? -1f : 1f) * (3.5f + index * 0.6f);
                var z = -2f + index * 1.5f;
                Primitive(PrimitiveType.Cylinder, "Trunk", stage, new Vector3(x, 1.5f, z), new Vector3(0.4f, 1.5f, 0.4f));
                Primitive(PrimitiveType.Sphere, "Leaves", stage, new Vector3(x, 3.6f, z), Vector3.one * 2f);
            }

            return subject;
        }

        private static Camera CreateProgramCamera()
        {
            var camera = new GameObject("Program Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.fieldOfView = 40f;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 1.6f, -6f), Quaternion.identity);
            return camera;
        }

        private static void CreateConsole(PanelSettings settings, Camera programCamera, Transform subject)
        {
            var host = new GameObject("Console");
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = settings;
            var root = host.AddComponent<ConsoleRoot>();
            var midi = host.AddComponent<ConsoleMidi>();
            var sample = host.AddComponent<ConsoleSample>();

            var rootObject = new SerializedObject(root);
            rootObject.FindProperty("_title").stringValue = "krab";
            rootObject.FindProperty("_subtitle").stringValue = "console sample";
            rootObject.FindProperty("_layoutKey").stringValue = "ConsoleSample";
            var presets = rootObject.FindProperty("_presets");
            presets.arraySize = Presets.Length;
            for (var index = 0; index < Presets.Length; index++)
            {
                var element = presets.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("_name").stringValue = Presets[index].Name;
                element.FindPropertyRelative("_layout").stringValue = Presets[index].Layout;
            }

            rootObject.ApplyModifiedPropertiesWithoutUndo();

            var midiObject = new SerializedObject(midi);
            midiObject.FindProperty("_console").objectReferenceValue = root;
            midiObject.FindProperty("_idPrefix").stringValue = "ConsoleSample.";
            midiObject.ApplyModifiedPropertiesWithoutUndo();

            var sampleObject = new SerializedObject(sample);
            sampleObject.FindProperty("_console").objectReferenceValue = root;
            sampleObject.FindProperty("_midi").objectReferenceValue = midi;
            sampleObject.FindProperty("_programCamera").objectReferenceValue = programCamera;
            sampleObject.FindProperty("_subject").objectReferenceValue = subject;
            sampleObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform Primitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale)
        {
            var primitive = GameObject.CreatePrimitive(type);
            primitive.name = name;
            primitive.transform.SetParent(parent, false);
            primitive.transform.localPosition = position;
            primitive.transform.localScale = scale;
            return primitive.transform;
        }
    }
}
