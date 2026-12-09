using System;
using System.IO;
using System.Linq;
using Krab.Common.Output;
using Krab.ShapeSynth.PresetEditor;
using Krab.ShapeSynth.Unity;
using Krab.ShapeSynth.Unity.Rendering;
using RosettaUI.UIToolkit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Krab.ShapeSynth.Editor.Scenes
{
    public static class ShapeSynthPresetEditorSceneBuilder
    {
        public const string ScenePath = "Assets/Krab/Modules/ShapeSynth/Samples/ShapeSynthPresetEditor.unity";

        private const string WorkspaceSettingsPath =
            "Assets/Krab/Modules/ShapeSynth/Samples/Settings/WorkspacePanelSettings.asset";

        private const string WindowsName = "Preset Editor Windows";

        /// <summary>
        /// Hides the diagnostics overlay and adds the RosettaUI host of the editor's windows (<see
        /// cref="PresetEditorWindows"/>), at constant pixel size; the settings window keeps the prefab's look.
        /// </summary>
        public static void ConfigureWorkspace(Scene scene)
        {
            var common = scene.GetRootGameObjects().Single(root => root.name == "Common");
            var diagnostics = common.transform.Find("[Graphy]");
            if (diagnostics)
            {
                diagnostics.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(diagnostics.gameObject);
            }

            // The settings window used to carry the workspace panel settings; it now draws with its own.
            var document = common.GetComponentsInChildren<UIDocument>(true)
                .FirstOrDefault(candidate => candidate.GetComponent<Krab.Common.Views.UiBuilder>());
            if (document && PrefabUtility.IsPartOfPrefabInstance(document))
            {
                var panel = new SerializedObject(document).FindProperty("m_PanelSettings");
                PrefabUtility.RevertPropertyOverride(panel, InteractionMode.AutomatedAction);
            }

            var windows = scene.GetRootGameObjects().FirstOrDefault(root => root.name == WindowsName);
            if (windows) UnityEngine.Object.DestroyImmediate(windows);
            windows = new GameObject(WindowsName);
            SceneManager.MoveGameObjectToScene(windows, scene);
            windows.AddComponent<UIDocument>().panelSettings =
                AssetDatabase.LoadAssetAtPath<PanelSettings>(WorkspaceSettingsPath);
            windows.AddComponent<RosettaUIRootUIToolkit>();
            var host = new SerializedObject(windows.AddComponent<PresetEditorWindows>());
            host.FindProperty("_editor").objectReferenceValue = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<ShapeSynthPresetEditor>(true)).FirstOrDefault();
            host.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The Preset Editor Scene brought to the current setup (opened if the active Scene is saved).</summary>
        [MenuItem("Krab/Shape Synth/Update Preset Editor Workspace")]
        public static void UpdateWorkspace()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only.");

            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (scene.isDirty) throw new InvalidOperationException($"Save {scene.path} or open {ScenePath} first.");

                scene = EditorSceneManager.OpenScene(ScenePath);
            }

            ConfigureWorkspace(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Preset Editor Scene.");
        }

        [MenuItem("Krab/Shape Synth/Create Preset Editor Scene")]
        public static void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(ScenePath))
            {
                throw new InvalidOperationException("Preset Editor Scene must not exist; create in Edit Mode.");
            }

            var source = SceneManager.GetSceneByPath(ShapeSynthSmokeSceneBuilder.ScenePath);
            var opened = !source.IsValid() || !source.isLoaded;
            var previous = SceneManager.GetActiveScene();
            var scratchPath = AssetDatabase.GenerateUniqueAssetPath(
                "Assets/Krab/Modules/ShapeSynth/Samples/PresetEditorScratch.unity");
            var scratch = default(Scene);
            try
            {
                if (opened)
                {
                    source = EditorSceneManager.OpenScene(
                        ShapeSynthSmokeSceneBuilder.ScenePath, OpenSceneMode.Additive);
                }

                if (source.isDirty)
                {
                    throw new InvalidOperationException("Smoke Scene has unsaved changes.");
                }

                if (!EditorSceneManager.SaveScene(source, scratchPath, true))
                {
                    throw new IOException("Could not copy smoke Scene.");
                }


                scratch = EditorSceneManager.OpenScene(scratchPath, OpenSceneMode.Additive);
                SceneManager.SetActiveScene(scratch);

                // Only the scratch copy loses the test demos; Common, DI, Camera and Output stay intact.
                var synth = scratch.GetRootGameObjects().Single(root => root.name == "ShapeSynth");
                UnityEngine.Object.DestroyImmediate(synth);
                synth = new GameObject("ShapeSynth Preset Editor");
                SceneManager.MoveGameObjectToScene(synth, scratch);
                var output = scratch.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<OutputTextureProvider>(true))
                    .Single();
                var camera = output.GetComponent<Camera>();
                camera.backgroundColor = Color.black;
                var canvas = synth.AddComponent<TargetCameraCanvas>();
                canvas.TargetCamera = camera;
                var controller = synth.AddComponent<ShapeSynthController>();
                var settings = new SerializedObject(controller);
                settings.FindProperty("_outputCamera").objectReferenceValue = camera;
                settings.FindProperty("_invertTargetY").boolValue = true;
                settings.ApplyModifiedPropertiesWithoutUndo();
                synth.AddComponent<ShapeSynthPresetEditor>();

                // The production diagnostics overlay obscures this dedicated authoring workspace.
                ConfigureWorkspace(scratch);

                if (!EditorSceneManager.SaveScene(scratch, ScenePath))
                {
                    throw new IOException("Could not save Preset Editor Scene.");
                }
            }
            finally
            {
                if (scratch.IsValid() && scratch.isLoaded)
                {
                    EditorSceneManager.CloseScene(scratch, true);
                }

                if (opened && source.IsValid() && source.isLoaded)
                {
                    EditorSceneManager.CloseScene(source, true);
                }

                if (previous.IsValid() && previous.isLoaded)
                {
                    SceneManager.SetActiveScene(previous);
                }

                AssetDatabase.DeleteAsset(scratchPath);
            }
        }
    }
}
