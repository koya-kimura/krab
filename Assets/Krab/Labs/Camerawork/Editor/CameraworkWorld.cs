using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Subject = Krab.Labs.Camerawork.CameraworkRig.Subject;
using SubjectKind = Krab.Labs.Camerawork.CameraworkRig.SubjectKind;

namespace Krab.Labs.Camerawork.Editor
{
    /// <summary>
    /// A small world of Unity's primitives to feel the camera in: a person in a blue shirt on a tiled square, a street
    /// of lamp posts running away behind them (depth for the dolly zoom), a forest on one side, a colonnade on the
    /// other whose pillars match the tree trunks (for the match cut), a tower and a few buildings, and far hills.
    /// </summary>
    internal static class CameraworkWorld
    {
        private const string MaterialFolder = "Assets/Krab/Labs/Camerawork/Materials";
        private const float TrunkDiameter = 0.4f;
        private const float TrunkHeight = 3f;
        private const float PillarHeight = 3.6f;

        public static List<Subject> Build(Transform root)
        {
            var random = new System.Random(5);
            var subjects = new List<Subject>();

            var ground = Primitive(PrimitiveType.Plane, root, "Ground", Vector3.zero, new Vector3(40f, 1f, 40f),
                GroundMaterial());
            ground.GetComponent<Renderer>().sharedMaterial.mainTextureScale = new Vector2(100f, 100f);

            subjects.Add(new Subject(SubjectKind.Person, Person(root), 1.75f));
            subjects.Add(new Subject(SubjectKind.Tree, Forest(root, random), TrunkHeight + 2f));
            subjects.Add(new Subject(SubjectKind.Pillar, Colonnade(root), PillarHeight));
            subjects.Add(new Subject(SubjectKind.Tower, City(root, random), 40f));
            Street(root);
            Hills(root, random);
            return subjects;
        }

        // Facing +Z, toward where the camera starts.
        private static Transform Person(Transform root)
        {
            var person = new GameObject("Person").transform;
            person.SetParent(root, false);
            var skin = Paint("Skin", new Color(0.93f, 0.78f, 0.66f));
            var shirt = Paint("Shirt", new Color(0.24f, 0.45f, 0.78f));
            var trousers = Paint("Trousers", new Color(0.22f, 0.22f, 0.26f));
            var dark = Paint("Dark", new Color(0.08f, 0.08f, 0.1f));

            Primitive(PrimitiveType.Cylinder, person, "Leg L", new Vector3(-0.1f, 0.42f, 0f), new Vector3(0.15f, 0.42f, 0.15f), trousers);
            Primitive(PrimitiveType.Cylinder, person, "Leg R", new Vector3(0.1f, 0.42f, 0f), new Vector3(0.15f, 0.42f, 0.15f), trousers);
            Primitive(PrimitiveType.Capsule, person, "Body", new Vector3(0f, 1.15f, 0f), new Vector3(0.44f, 0.38f, 0.28f), shirt);
            Primitive(PrimitiveType.Capsule, person, "Arm L", new Vector3(-0.29f, 1.08f, 0f), new Vector3(0.12f, 0.33f, 0.12f), shirt);
            Primitive(PrimitiveType.Capsule, person, "Arm R", new Vector3(0.29f, 1.08f, 0f), new Vector3(0.12f, 0.33f, 0.12f), shirt);
            Primitive(PrimitiveType.Sphere, person, "Head", new Vector3(0f, 1.62f, 0f), Vector3.one * 0.24f, skin);
            Primitive(PrimitiveType.Sphere, person, "Hair", new Vector3(0f, 1.67f, -0.025f), new Vector3(0.25f, 0.18f, 0.24f), dark);
            Primitive(PrimitiveType.Sphere, person, "Eye L", new Vector3(-0.045f, 1.64f, 0.112f), Vector3.one * 0.03f, dark);
            Primitive(PrimitiveType.Sphere, person, "Eye R", new Vector3(0.045f, 1.64f, 0.112f), Vector3.one * 0.03f, dark);
            Primitive(PrimitiveType.Cube, person, "Mouth", new Vector3(0f, 1.565f, 0.112f), new Vector3(0.05f, 0.008f, 0.01f), dark);

            // A bench and a bag beside them, for scale.
            var wood = Paint("Wood", new Color(0.62f, 0.47f, 0.33f));
            Primitive(PrimitiveType.Cube, root, "Bench", new Vector3(1.6f, 0.22f, -0.4f), new Vector3(1.6f, 0.44f, 0.45f), wood);
            Primitive(PrimitiveType.Cube, root, "Bag", new Vector3(-0.5f, 0.15f, 0.2f), new Vector3(0.3f, 0.3f, 0.18f), Paint("Bag", new Color(0.85f, 0.45f, 0.3f)));
            return person;
        }

        // On the person's right (-X): trees on a loose grid, the first one the subject.
        private static Transform Forest(Transform root, System.Random random)
        {
            var forest = new GameObject("Forest").transform;
            forest.SetParent(root, false);
            var bark = Paint("Bark", new Color(0.45f, 0.36f, 0.3f));
            var leaves = Paint("Leaves", new Color(0.42f, 0.6f, 0.36f));
            Transform first = null;
            for (var x = 0; x < 6; x++)
            for (var z = 0; z < 8; z++)
            {
                var position = new Vector3(-12f - x * 4f + Range(random, -1.2f, 1.2f), 0f, -14f + z * 4f + Range(random, -1.2f, 1.2f));
                if (x == 0 && z == 3) position = new Vector3(-10f, 0f, -2f);
                var tree = new GameObject($"Tree {x}-{z}").transform;
                tree.SetParent(forest, false);
                tree.localPosition = position;
                var crown = Range(random, 2.2f, 3.4f);
                Primitive(PrimitiveType.Cylinder, tree, "Trunk", Vector3.up * (TrunkHeight * 0.5f),
                    new Vector3(TrunkDiameter, TrunkHeight * 0.5f, TrunkDiameter), bark);
                Primitive(PrimitiveType.Sphere, tree, "Crown", Vector3.up * (TrunkHeight + crown * 0.35f),
                    new Vector3(crown, crown * 0.9f, crown), leaves);
                if (x == 0 && z == 3) first = tree;
            }

            return first;
        }

        // On the person's left (+X): a long hall behind a row of pillars as thick as the trunks.
        private static Transform Colonnade(Transform root)
        {
            var hall = new GameObject("Colonnade").transform;
            hall.SetParent(root, false);
            var stone = Paint("Stone", new Color(0.86f, 0.84f, 0.8f));
            var wall = Paint("Wall", new Color(0.74f, 0.72f, 0.7f));
            Primitive(PrimitiveType.Cube, hall, "Hall", new Vector3(16f, 3f, -2f), new Vector3(5f, 6f, 24f), wall);
            Primitive(PrimitiveType.Cube, hall, "Roof", new Vector3(12.6f, PillarHeight + 0.2f, -2f), new Vector3(2.4f, 0.4f, 24f), stone);
            Transform subject = null;
            for (var i = 0; i < 10; i++)
            {
                var pillar = Primitive(PrimitiveType.Cylinder, hall, $"Pillar {i}",
                    new Vector3(11.8f, PillarHeight * 0.5f, -12.8f + i * 2.4f),
                    new Vector3(TrunkDiameter, PillarHeight * 0.5f, TrunkDiameter), stone).transform;
                if (i != 4) continue;

                // Its foot, facing the street, for the camera to frame.
                subject = new GameObject("Pillar Subject").transform;
                subject.SetParent(hall, false);
                subject.localPosition = new Vector3(pillar.localPosition.x, 0f, pillar.localPosition.z);
                subject.localRotation = Quaternion.Euler(0f, -90f, 0f);
            }

            return subject;
        }

        // Ahead of the person (-Z far away): a tower among lower blocks.
        private static Transform City(Transform root, System.Random random)
        {
            var city = new GameObject("City").transform;
            city.SetParent(root, false);
            var concrete = Paint("Concrete", new Color(0.8f, 0.78f, 0.76f));
            var tower = Primitive(PrimitiveType.Cube, city, "Tower", new Vector3(0f, 20f, -45f), new Vector3(8f, 40f, 8f), concrete).transform;
            for (var i = 0; i < 14; i++)
            {
                var height = Range(random, 6f, 22f);
                var x = (i % 7 - 3) * 11f + Range(random, -2f, 2f);
                var z = -40f - (i / 7) * 14f + Range(random, -3f, 3f);
                if (Mathf.Abs(x) < 7f && i / 7 == 0) x += 14f;
                Primitive(PrimitiveType.Cube, city, $"Block {i}", new Vector3(x, height * 0.5f, z),
                    new Vector3(Range(random, 6f, 9f), height, Range(random, 6f, 9f)), concrete);
            }

            // Its foot, facing the person, for the camera to frame.
            var subject = new GameObject("Tower Subject").transform;
            subject.SetParent(city, false);
            subject.localPosition = new Vector3(0f, 0f, tower.localPosition.z + 4f);
            return subject;
        }

        // Two rows of lamp posts from the person away to the tower: the lines that stretch in a dolly zoom.
        private static void Street(Transform root)
        {
            var street = new GameObject("Street").transform;
            street.SetParent(root, false);
            var pole = Paint("Pole", new Color(0.3f, 0.32f, 0.35f));
            var lamp = Paint("Lamp", new Color(1f, 0.9f, 0.6f));
            lamp.EnableKeyword("_EMISSION");
            lamp.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.5f) * 1.5f);
            for (var i = 0; i < 12; i++)
            for (var side = -1; side <= 1; side += 2)
            {
                var position = new Vector3(side * 3.5f, 0f, -4f - i * 3f);
                Primitive(PrimitiveType.Cylinder, street, $"Pole {i} {side}", position + Vector3.up * 2f, new Vector3(0.12f, 2f, 0.12f), pole);
                Primitive(PrimitiveType.Sphere, street, $"Lamp {i} {side}", position + Vector3.up * 4.1f, Vector3.one * 0.35f, lamp);
            }
        }

        private static void Hills(Transform root, System.Random random)
        {
            var hills = new GameObject("Hills").transform;
            hills.SetParent(root, false);
            var far = Paint("Hill", new Color(0.66f, 0.74f, 0.8f));
            for (var i = 0; i < 16; i++)
            {
                var angle = i / 16f * Mathf.PI * 2f + Range(random, -0.1f, 0.1f);
                var distance = Range(random, 150f, 190f);
                var size = Range(random, 60f, 110f);
                Primitive(PrimitiveType.Sphere, hills, $"Hill {i}",
                    new Vector3(Mathf.Cos(angle) * distance, -size * 0.42f, Mathf.Sin(angle) * distance),
                    new Vector3(size, size * Range(random, 0.5f, 0.8f), size), far);
            }
        }

        private static GameObject Primitive(PrimitiveType type, Transform parent, string name, Vector3 position,
            Vector3 scale, Material material)
        {
            var primitive = GameObject.CreatePrimitive(type);
            primitive.name = name;
            Object.DestroyImmediate(primitive.GetComponent<Collider>());
            primitive.transform.SetParent(parent, false);
            primitive.transform.localPosition = position;
            primitive.transform.localScale = scale;
            primitive.GetComponent<Renderer>().sharedMaterial = material;
            return primitive;
        }

        // A plain lit material, kept as an asset next to the Lab so the Scene can refer to it.
        private static Material Paint(string name, Color color)
        {
            var path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                Directory.CreateDirectory(MaterialFolder);
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(material);
            return material;
        }

        // Light and slightly darker tiles, one per texel, tiled across the ground so moving over it reads.
        private static Material GroundMaterial()
        {
            var texturePath = $"{MaterialFolder}/GroundTiles.asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (!texture)
            {
                Directory.CreateDirectory(MaterialFolder);
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Repeat
                };
                var light = new Color(0.9f, 0.88f, 0.84f);
                var dark = new Color(0.8f, 0.78f, 0.74f);
                texture.SetPixels(new[] { light, dark, dark, light });
                texture.Apply();
                AssetDatabase.CreateAsset(texture, texturePath);
            }

            var material = Paint("Ground", Color.white);
            material.SetTexture("_BaseMap", texture);
            return material;
        }

        private static float Range(System.Random random, float min, float max)
        {
            return Mathf.Lerp(min, max, (float)random.NextDouble());
        }
    }
}
