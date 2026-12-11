using System;
using System.IO;
using System.Linq;
using Krab.Common.Midi.Devices.ApcMiniMk2;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Common.Midi.Views;
using Krab.Common.Output;
using Krab.Common.Output.Layers;
using Krab.Common.Output.PostEffects;
using Krab.Common.Timing;
using Krab.Common.Views;
using Krab.Console.Midi;
using Krab.Console.Unity;
using Krab.Shows.ShirtMeetsLausbub.Performance;
using Krab.Shows.ShirtMeetsLausbub.World;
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
    public static partial class WorldSceneBuilder
    {
        public const string ShowScenePath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/2612_shirt-meets-lausbub.unity";

        // Graphy is replaced by the console's Stats panel; the console shows the output, so no preview either; the
        // console shows every setting, so no settings window (its save path is kept, see KeepPrefsPath).
        private const string SettingsWindowPrefabPath = "Assets/Krab/Modules/Console/Prefabs/SettingsWindow.prefab";

        private static readonly string[] ReplacedPrefabs =
        {
            "Packages/com.tayx.graphy/Prefab/[Graphy].prefab",
            "Assets/Krab/Common/Prefabs/OutputPreview.prefab",
            SettingsWindowPrefabPath
        };

        // Layers the show does not use: module layers, and the old cutout collage's.
        private static readonly string[] UnusedLayers = { "Shape Synth", "Image Layer", "Cutout" };

        // Settings windows of Common's MIDI, replaced by the console's MPD218 panel and MIDI learn.
        private static readonly Type[] ReplacedComponents =
        {
            typeof(MidiBindingUi), typeof(ApcMiniMk2Simulator), typeof(Mpd218Simulator)
        };

        private const string PanelSettingsPath =
            "Assets/Krab/Shows/2612_shirt-meets-lausbub/Performance/Settings/ShowPanelSettings.asset";
        private const string ConsoleThemePath =
            "Assets/Krab/Modules/Console/Runtime/Unity/Resources/KrabConsole/ConsoleRuntimeTheme.tss";

        // Well above 96 so the console is about 0.7 of the panels' own sizes and much fits on the screen.
        private const float ConsoleReferenceDpi = 170f;

        // Below any other UI Document of the Scene.
        private const int ConsoleSortingOrder = -10;
        // Under StreamingAssets, beside the light presets.
        private const string PrefsFolder = "Krab/ShirtMeetsLausbub/Prefs";
        private const string PostEffectsShaderPath =
            "Assets/Krab/Common/Runtime/Output/PostEffects/OutputPostEffects.shader";

        // Perform plays the show (worlds and shots small under the program; the paint (held frames among its effects)
        // and the arrangement; the APC mini mk2 over the text, the lights and the output's post effects), Bind puts the
        // APC mini mk2 beside what can be learned (the MPD218 stays in View ▾), Tune opens every setting (保管庫),
        // Light lays out the lights (playing them beside the program, every setting of them below; F4),
        // Preview is the program alone (D on and back). The layout key changes with the panels,
        // so a layout saved before does not hide new ones.
        private const string ConsoleLayoutKey = "2612.15";
        private static readonly (string Name, string Layout)[] ConsolePresets =
        {
            ("Perform", "1.3;program:2.2,worlds:0.6,camera:0.7|1;paint:2.2,arrangement:0.9|1;apc:1.4,text:0.9,lights:0.8,post:0.8,memo:0.6"),
            ("Bind", "1;worlds,camera,paint:2|1;text,arrangement,lights|1.3;apc:2.4,log"),
            ("Tune", "1;program,stats,paint:1.5|2.2;settings"),
            ("Light", "1;program:1.4,lights:1.6|1.8;lightsEdit"),
            ("Preview", "1;program")
        };

        /// <summary>
        /// Adds the world (behind the existing layers) and the console to the show
        /// Scene, which must be open and active. Graphy, the output preview and the settings windows are removed: the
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
            var world = BuildWorld(output, light, worldRoot);
            RemoveLayers(mixer, UnusedLayers);
            AddLayers(mixer, ("World", world));
            CreateConsole();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Scene.");
        }

        // PrefsGUI finds where settings are saved from a PrefsKvsPathCustom in the Scene, which sits on the settings
        // window prefab: put a GameObject of its own in its place before the settings window goes, saving under
        // StreamingAssets.
        private static void KeepPrefsPath(GameObject[] roots)
        {
            var source = roots.SelectMany(root => root.GetComponentsInChildren<PrefsKvsPathCustom>(true))
                .FirstOrDefault(path => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(path) == SettingsWindowPrefabPath);
            if (source == null) return;

            var holder = new GameObject("Prefs Path");
            holder.transform.SetParent(source.transform.root == source.transform ? null : source.transform.root, false);
            holder.AddComponent<PrefsPathStreamingAssets>().Folder = PrefsFolder;
        }

        // The show's settings saved under StreamingAssets (kept in Git, in the build) in place of PrefsKvsPathCustom,
        // the only path PrefsGUI then finds.
        private static void UsePrefsInStreamingAssets(GameObject[] roots)
        {
            foreach (var custom in roots.SelectMany(root => root.GetComponentsInChildren<PrefsKvsPathCustom>(true))
                         .ToList())
            {
                var holder = custom.gameObject;
                UnityEngine.Object.DestroyImmediate(custom);
                if (!holder.GetComponent<PrefsPathStreamingAssets>()) holder.AddComponent<PrefsPathStreamingAssets>();
            }

            foreach (var path in roots.SelectMany(root => root.GetComponentsInChildren<PrefsPathStreamingAssets>(true)))
            {
                path.Folder = PrefsFolder;
                EditorUtility.SetDirty(path);
            }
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

        // The console replaces the settings window: performing panels and every ISettingsTarget.
        private static void CreateConsole()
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
            host.AddComponent<ShowConsole>();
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
            rootObject.ApplyModifiedPropertiesWithoutUndo();
            SetLayouts(root);

            var midiObject = new SerializedObject(midi);
            midiObject.FindProperty("_idPrefix").stringValue = "2612.Console.";
            midiObject.ApplyModifiedPropertiesWithoutUndo();

        }

        /// <summary>
        /// Brings a show Scene built before up to date: the console's layouts and size, 動 / 静 in place of the old
        /// cutout, and without the layers the show does not use. The show Scene must be open and active, in Edit Mode.
        /// </summary>
        [MenuItem("Krab/Shows/2612/Update Show Console And Layers")]
        public static void UpdateShowScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ShowScenePath)
                throw new InvalidOperationException($"Open {ShowScenePath} as the active Scene in Edit Mode.");

            var roots = scene.GetRootGameObjects();
            var console = roots.SelectMany(root => root.GetComponentsInChildren<ConsoleRoot>(true)).Single();
            console.GetComponent<UIDocument>().panelSettings = LoadOrCreatePanelSettings();
            SetLayouts(console);
            RemoveLayers(roots.SelectMany(root => root.GetComponentsInChildren<LayerMixer>(true)).Single(),
                UnusedLayers);
            UpdateCutout(roots);
            AddPostEffects(roots);
            UsePrefsInStreamingAssets(roots);
            RemoveShapes(roots);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Scene.");
        }

        // The output's post effects on the output camera, with their shader so a build includes it.
        private static void AddPostEffects(GameObject[] roots)
        {
            var output = roots.SelectMany(root => root.GetComponentsInChildren<OutputTextureProvider>(true)).Single();
            var post = output.GetComponent<OutputPostEffects>();
            if (!post) post = output.gameObject.AddComponent<OutputPostEffects>();
            post.Shader = AssetDatabase.LoadAssetAtPath<Shader>(PostEffectsShaderPath);
            EditorUtility.SetDirty(post);
        }

        private static void SetLayouts(ConsoleRoot root)
        {
            var rootObject = new SerializedObject(root);
            rootObject.FindProperty("_layoutKey").stringValue = ConsoleLayoutKey;
            var presets = rootObject.FindProperty("_presets");
            presets.arraySize = ConsolePresets.Length;
            for (var index = 0; index < ConsolePresets.Length; index++)
            {
                var element = presets.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("_name").stringValue = ConsolePresets[index].Name;
                element.FindPropertyRelative("_layout").stringValue = ConsolePresets[index].Layout;
            }

            rootObject.ApplyModifiedPropertiesWithoutUndo();
        }

        // Out of the mixer, and their GameObjects (camera, canvas, settings and MIDI) out of the Scene.
        private static void RemoveLayers(LayerMixer mixer, string[] names)
        {
            var serialized = new SerializedObject(mixer);
            var entries = serialized.FindProperty("_layers");
            for (var index = entries.arraySize - 1; index >= 0; index--)
            {
                var entry = entries.GetArrayElementAtIndex(index);
                if (!names.Contains(entry.FindPropertyRelative("_name").stringValue)) continue;

                var camera = entry.FindPropertyRelative("_camera").objectReferenceValue as Component;
                entries.DeleteArrayElementAtIndex(index);
                if (camera) UnityEngine.Object.DestroyImmediate(camera.gameObject);
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static PanelSettings LoadOrCreatePanelSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (settings)
            {
                if (settings.sortingOrder != ConsoleSortingOrder ||
                    !Mathf.Approximately(settings.referenceDpi, ConsoleReferenceDpi))
                {
                    settings.sortingOrder = ConsoleSortingOrder;
                    settings.referenceDpi = ConsoleReferenceDpi;
                    settings.fallbackDpi = ConsoleReferenceDpi;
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
            settings.referenceDpi = ConsoleReferenceDpi;
            settings.fallbackDpi = ConsoleReferenceDpi;
            settings.sortingOrder = ConsoleSortingOrder;
            AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            AssetDatabase.SaveAssets();
            return settings;
        }
    }
}
