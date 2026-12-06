using System;
using System.IO;
using System.Linq;
using Krab.Common.Midi.Devices.ApcMiniMk2;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Common.Midi.Views;
using Krab.Common.Output;
using Krab.Common.Timing;
using Krab.Common.Output.Layers;
using Krab.Console.Midi;
using Krab.Console.Unity;
using Krab.Shows.ShirtMeetsLausbub.Performance;
using Krab.Shows.ShirtMeetsLausbub.World;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor;
using PrefsGUI.Kvs;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Editor
{
    // The show console, and putting the world and the console into the show Scene.
    public static partial class WorldSceneSetup
    {
        public const string ShowScenePath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/2612_shirt-meets-lausbub.unity";

        // Graphy is replaced by the console's Stats panel; the console shows the output, so no preview either; the
        // console shows every setting, so no RosettaUI window (its save path is kept, see KeepPrefsPath).
        private const string UiBuilderPrefabPath = "Assets/Krab/Common/Prefabs/UiBuilder.prefab";

        private static readonly string[] ReplacedPrefabs =
        {
            "Packages/com.tayx.graphy/Prefab/[Graphy].prefab",
            "Assets/Krab/Common/Prefabs/OutputPreview.prefab",
            UiBuilderPrefabPath
        };

        // RosettaUI windows of Common's MIDI, replaced by the console's MPD218 panel and MIDI learn.
        private static readonly Type[] ReplacedComponents =
        {
            typeof(MidiBindingUi), typeof(ApcMiniMk2Simulator), typeof(Mpd218Simulator)
        };

        private const string PanelSettingsPath =
            "Assets/Krab/Shows/2612_shirt-meets-lausbub/Performance/Settings/ShowPanelSettings.asset";
        private const string ConsoleThemePath =
            "Assets/Krab/Modules/Console/Runtime/Unity/Resources/KrabConsole/ConsoleRuntimeTheme.tss";

        // Below any other UI Document of the Scene.
        private const int ConsoleSortingOrder = -10;

        // Perform plays the show, Bind puts the MPD218 beside what can be learned, Tune opens every setting (保管庫).
        private static readonly (string Name, string Layout)[] ConsolePresets =
        {
            ("Perform", "1.6;program:3,worlds:1.2|1;camera:0.9,live:2|0.9;mpd:1.6,stats"),
            ("Bind", "1;worlds,camera|1.2;live|1.4;mpd:2,log"),
            ("Tune", "1;program,stats,live:1.5|2.2;settings")
        };

        /// <summary>
        /// Adds the world (behind the existing layers, the cutout collage just above it) and the console to the show
        /// Scene, which must be open and active. Graphy, the output preview and the RosettaUI windows are removed: the
        /// console shows every setting, the module layers' included.
        /// </summary>
        [MenuItem("Krab/Shows/2612/Add World And Console To Show Scene")]
        public static void AddToShowScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ShowScenePath)
                throw new InvalidOperationException($"Open {ShowScenePath} as the active Scene in Edit Mode.");

            var roots = scene.GetRootGameObjects();
            if (roots.Any(root => root.GetComponentInChildren<WorldZones>(true)))
                throw new InvalidOperationException("The show Scene already has the world.");

            var output = roots.SelectMany(root => root.GetComponentsInChildren<OutputTextureProvider>(true))
                .Single().GetComponent<Camera>();
            var mixer = roots.SelectMany(root => root.GetComponentsInChildren<LayerMixer>(true)).Single();
            var light = roots.SelectMany(root => root.GetComponentsInChildren<Light>(true))
                .First(candidate => candidate.type == LightType.Directional);
            light.color = new Color(1f, 0.97f, 0.92f);
            light.shadows = LightShadows.None;

            KeepPrefsPath(roots);
            foreach (var component in roots.SelectMany(root => ReplacedComponents
                         .SelectMany(type => root.GetComponentsInChildren(type, true))).ToList())
                UnityEngine.Object.DestroyImmediate(component);

            foreach (var instance in roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                         .Select(transform => transform.gameObject)
                         .Where(PrefabUtility.IsOutermostPrefabInstanceRoot)
                         .Where(gameObject => ReplacedPrefabs.Contains(
                             PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(gameObject)))
                         .ToList())
                UnityEngine.Object.DestroyImmediate(instance);

            var worldRoot = new GameObject("World").transform;
            var (zones, world, collage) = BuildWorld(output, light, worldRoot);
            AddLayers(mixer, ("Cutout", collage), ("World", world));
            CreateConsole(zones);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Scene.");
        }

        // PrefsGUI finds where settings are saved from a PrefsKvsPathCustom in the Scene, which sits on the UiBuilder
        // prefab: copy it to a GameObject of its own before the UiBuilder goes.
        private static void KeepPrefsPath(GameObject[] roots)
        {
            var source = roots.SelectMany(root => root.GetComponentsInChildren<PrefsKvsPathCustom>(true))
                .FirstOrDefault(path => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(path) == UiBuilderPrefabPath);
            if (source == null) return;

            var holder = new GameObject("Prefs Path");
            holder.transform.SetParent(source.transform.root == source.transform ? null : source.transform.root, false);
            EditorUtility.CopySerialized(source, holder.AddComponent<PrefsKvsPathCustom>());
        }

        // Appended behind the existing layers, front to back.
        private static void AddLayers(LayerMixer mixer, params (string Name, OverlayLayerCamera Camera)[] layers)
        {
            var serialized = new SerializedObject(mixer);
            var entries = serialized.FindProperty("_layers");
            foreach (var (name, camera) in layers)
            {
                var index = entries.arraySize;
                entries.arraySize = index + 1;
                var entry = entries.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("_name").stringValue = name;
                entry.FindPropertyRelative("_camera").objectReferenceValue = camera;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // The console replaces the RosettaUI settings window: performing panels and every IConsoleSettings.
        private static void CreateConsole(WorldZones zones)
        {
            // The output camera draws into a texture; this one gives the Game view a camera so the console sits on black.
            var screen = new GameObject("Screen Camera").AddComponent<Camera>();
            screen.clearFlags = CameraClearFlags.SolidColor;
            screen.backgroundColor = Color.black;
            screen.cullingMask = 0;
            screen.depth = -100f;
            var screenData = screen.GetUniversalAdditionalCameraData();
            screenData.renderPostProcessing = false;
            screenData.renderShadows = false;

            var host = new GameObject("Console");
            host.AddComponent<UIDocument>().panelSettings = LoadOrCreatePanelSettings();
            var root = host.AddComponent<ConsoleRoot>();
            var midi = host.AddComponent<ConsoleMidi>();
            var show = host.AddComponent<ShowConsole>();
            host.AddComponent<ShowFrameRate>();

            // The show fixes its own frame rate; Common's would set its saved (shared) value over it.
            foreach (var common in UnityEngine.Object.FindObjectsByType<ApplicationFrameSettings>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var instance = PrefabUtility.GetOutermostPrefabInstanceRoot(common);
                UnityEngine.Object.DestroyImmediate(instance ? instance : common.gameObject);
            }

            var rootObject = new SerializedObject(root);
            rootObject.FindProperty("_title").stringValue = "krab";
            rootObject.FindProperty("_subtitle").stringValue = "in the blue shirt";
            rootObject.FindProperty("_layoutKey").stringValue = "2612";
            var presets = rootObject.FindProperty("_presets");
            presets.arraySize = ConsolePresets.Length;
            for (var index = 0; index < ConsolePresets.Length; index++)
            {
                var element = presets.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("_name").stringValue = ConsolePresets[index].Name;
                element.FindPropertyRelative("_layout").stringValue = ConsolePresets[index].Layout;
            }

            rootObject.ApplyModifiedPropertiesWithoutUndo();

            var midiObject = new SerializedObject(midi);
            midiObject.FindProperty("_console").objectReferenceValue = root;
            midiObject.FindProperty("_idPrefix").stringValue = "2612.Console.";
            midiObject.ApplyModifiedPropertiesWithoutUndo();

            var showObject = new SerializedObject(show);
            showObject.FindProperty("_console").objectReferenceValue = root;
            showObject.FindProperty("_midi").objectReferenceValue = midi;
            showObject.FindProperty("_zones").objectReferenceValue = zones;
            showObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static PanelSettings LoadOrCreatePanelSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (settings)
            {
                if (settings.sortingOrder != ConsoleSortingOrder)
                {
                    settings.sortingOrder = ConsoleSortingOrder;
                    EditorUtility.SetDirty(settings);
                    AssetDatabase.SaveAssets();
                }

                return settings;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(PanelSettingsPath)!);
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.name = "ShowPanelSettings";
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ConsoleThemePath);
            settings.scaleMode = PanelScaleMode.ConstantPhysicalSize;
            settings.referenceDpi = 96f;
            settings.fallbackDpi = 96f;
            settings.sortingOrder = ConsoleSortingOrder;
            AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            AssetDatabase.SaveAssets();
            return settings;
        }
    }
}
