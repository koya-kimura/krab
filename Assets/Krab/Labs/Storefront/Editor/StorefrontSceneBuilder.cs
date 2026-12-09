using System.IO;
using Krab.Common.Editor;
using Krab.Common.Output;
using Krab.Common.Output.Layers;
using Krab.ImageLayer.Unity.Rendering;
using Krab.TypeLayout.Unity.Fonts;
using Krab.TypeLayout.Unity.Rendering;
using UnityEditor;
using UnityEngine;

namespace Krab.Labs.Storefront.Editor
{
    /// <summary>Builds the Storefront sample Scene: three overlay cameras (cards, photos, text) on the output camera.</summary>
    public static class StorefrontSceneBuilder
    {
        public const string SampleScenePath = "Assets/Krab/Labs/Storefront/Samples/Storefront.unity";

        private const string ImageShaderPath = "Assets/Krab/Modules/ImageLayer/Runtime/Unity/Shaders/ImageLayerImage.shader";
        private const string FontFileName = "InterDisplay-Bold.ttf";

        [MenuItem("Krab/Labs/Storefront/Create Sample Scene")]
        public static void CreateSampleScene()
        {
            SampleSceneBuilder.Create(SampleScenePath, () =>
            {
                var outputCamera = SampleSceneBuilder.CreateOutputCamera();
                SampleSceneBuilder.CreateCommon(withMidi: true);
                CreateLayers(outputCamera);
            });
        }

        private static void CreateLayers(Camera outputCamera)
        {
            var root = new GameObject("Storefront");
            var back = CreateOverlay(root, "Cards", outputCamera, 0);
            var backCanvas = back.AddComponent<TypeLayoutCanvas>();
            backCanvas.TargetCamera = back.GetComponent<Camera>();

            var images = CreateOverlay(root, "Photos", outputCamera, 1).AddComponent<ImageLayerCanvas>();
            images.Shader = AssetDatabase.LoadAssetAtPath<Shader>(ImageShaderPath);
            if (!images.Shader) throw new FileNotFoundException("ImageLayer shader is missing.", ImageShaderPath);

            var front = CreateOverlay(root, "Text And Motion", outputCamera, 2);
            front.AddComponent<TypeLayoutCanvas>().TargetCamera = front.GetComponent<Camera>();
            var font = new SerializedObject(front.AddComponent<TypeLayoutFont>());
            font.FindProperty("_fileName").stringValue = FontFileName;
            font.ApplyModifiedPropertiesWithoutUndo();

            var layer = front.AddComponent<StorefrontLayer>();
            layer.BackCanvas = backCanvas;
            layer.Images = images;
        }

        private static GameObject CreateOverlay(GameObject root, string name, Camera outputCamera, int order)
        {
            var overlay = new GameObject(name, typeof(Camera));
            overlay.transform.SetParent(root.transform, false);
            var layerCamera = overlay.AddComponent<OverlayLayerCamera>();
            layerCamera.BaseCamera = outputCamera;
            layerCamera.Order = order;
            return overlay;
        }
    }
}
