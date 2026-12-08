using System;
using System.IO;
using Krab.Common.Editor;
using Krab.Common.Output;
using Krab.TypeLayout.Performance;
using Krab.TypeLayout.Unity.Fonts;
using Krab.TypeLayout.Unity.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Krab.TypeLayout.Samples.Editor
{
    public static class TypeLayoutSceneBuilder
    {
        public const string SmokeTestScenePath = "Assets/Krab/Modules/TypeLayout/Samples/TypeLayoutSmokeTest.unity";
        public const string PerformanceScenePath = "Assets/Krab/Modules/TypeLayout/Samples/TypeLayoutPerformance.unity";

        [MenuItem("Krab/Type Layout/Create Smoke Test Scene")]
        public static void CreateSmokeTest()
        {
            Create(SmokeTestScenePath, typeof(TypeLayoutSmokeTest));
        }

        [MenuItem("Krab/Type Layout/Create Performance Scene")]
        public static void CreatePerformance()
        {
            Create(PerformanceScenePath, typeof(TypeLayoutPerformance));
        }

        private static void Create(string scenePath, Type controllerType)
        {
            SampleSceneBuilder.Create(scenePath, () =>
            {
                var camera = SampleSceneBuilder.CreateOutputCamera();
                SampleSceneBuilder.CreateCommon(withMidi: false);
                CreateTypeLayout(camera, controllerType);
            });
        }

        private static void CreateTypeLayout(Camera camera, Type controllerType)
        {
            var typeLayout = new GameObject("Type Layout", typeof(TypeLayoutCanvas), typeof(TypeLayoutFont),
                controllerType);
            typeLayout.GetComponent<TypeLayoutCanvas>().TargetCamera = camera;
            var controller = new SerializedObject(typeLayout.GetComponent(controllerType));
            controller.FindProperty("_outputCamera").objectReferenceValue = camera;
            controller.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
