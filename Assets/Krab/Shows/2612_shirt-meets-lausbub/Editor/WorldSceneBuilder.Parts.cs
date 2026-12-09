using System.IO;
using Krab.Common.Midi.Input;
using Krab.Common.Midi.Output;
using Krab.Common.Output;
using Krab.Shows.ShirtMeetsLausbub.World.Cameras;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Splines;

namespace Krab.Shows.ShirtMeetsLausbub.Editor
{
    // The parts every world Scene starts from: the output camera, Common, the light, the camera rig and its shots.
    public static partial class WorldSceneBuilder
    {
        private const string VolumeProfilePath = Root + "Settings/WorldVolume.asset";
        private const string NoisePath = "Packages/com.unity.cinemachine/Presets/Noise/Handheld_normal_mild.asset";
        private const float NearClip = 0.1f;
        private const float FarClip = 3000f;
        private const float MaxOrbitElevation = 85f;
        private const int DollyShots = 4;

        private static readonly string[] CommonPrefabs =
        {
            "Assets/Krab/Common/Prefabs/SceneContainer.prefab",
            "Assets/Krab/Common/Prefabs/OutputSender.prefab",
            "Assets/Krab/Common/Prefabs/ApplicationFrameSetting.prefab",
            "Assets/Krab/Common/Prefabs/BPMManager.prefab"
        };

        private static readonly string[] ShotNames = { "Walk", "Low", "Truck", "Canopy", "Orbit" };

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

        private static Light CreateLight()
        {
            var light = new GameObject("Directional Light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.shadows = LightShadows.None;
            light.transform.rotation = Quaternion.Euler(40f, 30f, 0f);
            return light;
        }

        // Dolly shots ride the path looking ahead; the orbit circles the focus at the center of the stage.
        private static WorldCameraRig CreateShots(MonoBehaviour stage, SplineContainer path, Transform focus)
        {
            var rig = new GameObject("Arbor Cameras").AddComponent<WorldCameraRig>();
            var noise = LoadAsset<NoiseSettings>(NoisePath);
            var shots = new CinemachineCamera[ShotNames.Length];
            for (var i = 0; i < ShotNames.Length; i++)
            {
                var shotObject = new GameObject(ShotNames[i]);
                shotObject.transform.SetParent(rig.transform, false);
                var shot = shotObject.AddComponent<CinemachineCamera>();
                shot.Lens.NearClipPlane = NearClip;
                shot.Lens.FarClipPlane = FarClip;

                if (i < DollyShots)
                {
                    var dolly = shotObject.AddComponent<CinemachineSplineDolly>();
                    dolly.Spline = path;
                    dolly.PositionUnits = PathIndexUnit.Normalized;
                    dolly.CameraRotation = CinemachineSplineDolly.RotationMode.SplineNoRoll;
                    dolly.Damping.Enabled = false;
                }
                else
                {
                    shot.Target.TrackingTarget = focus;
                    var orbit = shotObject.AddComponent<CinemachineOrbitalFollow>();
                    orbit.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
                    orbit.VerticalAxis.Range = new Vector2(-10f, MaxOrbitElevation);
                    shotObject.AddComponent<CinemachineRotationComposer>();
                }

                shotObject.AddComponent<CinemachineRecomposer>();
                var perlin = shotObject.AddComponent<CinemachineBasicMultiChannelPerlin>();
                perlin.NoiseProfile = noise;
                shots[i] = shot;
            }

            rig.Stage = stage;
            rig.Shots = shots;
            return rig;
        }

        // Shared services, MIDI with on-screen pads, and an EventSystem for the console.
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

            // The show console is the UI: no settings window, simulators or MIDI binding UI.
            _ = new GameObject("MIDI", typeof(MidiOutput), typeof(MidiInputManager));
            _ = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        // Only depth of field; WorldFocus overrides its values at runtime on a copy of this profile.
        private static VolumeProfile LoadOrCreateVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile) return profile;

            Directory.CreateDirectory(Path.GetDirectoryName(VolumeProfilePath)!);
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var depthOfField = profile.Add<DepthOfField>(true);
            depthOfField.mode.Override(DepthOfFieldMode.Bokeh);
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            AssetDatabase.AddObjectToAsset(depthOfField, profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static T LoadAsset<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new FileNotFoundException($"{typeof(T).Name} is missing.", path);

            return asset;
        }
    }
}
