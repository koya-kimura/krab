using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Krab.Labs.Cutout.Editor
{
    /// <summary>
    /// Builds the sample subjects from Unity primitives: figures in a few poses, an apple, a donut and a sheep.
    /// Materials and the torus mesh are saved as assets under the Cutout folder and reused on the next run.
    /// </summary>
    internal static class CutoutSampleSubjects
    {
        private const string MaterialFolder = "Assets/Krab/Labs/Cutout/Materials";
        private const string TorusPath = "Assets/Krab/Labs/Cutout/Materials/Cutout Torus.asset";
        private const float Spacing = 100f;

        private static readonly Dictionary<string, Material> Materials = new();

        public static void Create(Transform studio)
        {
            Materials.Clear();
            var subjects = new List<GameObject>
            {
                Figure("Figure Look Up", Pose.LookUp, "Denim Jacket", "Jeans", "Hair Dark"),
                Apple(),
                Figure("Figure Reach", Pose.Reach, "Coat Yellow", "Coat Yellow", "Hair Dark"),
                Figure("Figure Crouch", Pose.Crouch, "Knit Orange", "Track Red", "Hair Dark"),
                Donut(),
                Figure("Figure Walk", Pose.Walk, "Check Red", "Pants Purple", "Hair Brown"),
                Sheep()
            };

            for (int index = 0; index < subjects.Count; index++)
            {
                var subject = subjects[index];
                subject.transform.SetParent(studio, false);
                subject.transform.localPosition = new Vector3(index * Spacing, 0f, 0f);
                var component = subject.AddComponent<CutoutSubject>();
                component.AngleOffset = index * 47f;
                component.Spin = index % 2 == 0 ? 1f : -0.7f;
            }
        }

        private enum Pose
        {
            LookUp,
            Reach,
            Crouch,
            Walk
        }

        // A jointed mannequin facing -Z (toward the capture camera). Limbs hang along -Y from their joints, so
        // a positive X angle swings a limb forward and a Z angle swings it out to the side.
        private static GameObject Figure(string name, Pose pose, string top, string bottom, string hair)
        {
            var root = new GameObject(name);
            var hips = Joint(root.transform, "Hips", new Vector3(0f, 0.95f, 0f), Vector3.zero);
            var spine = Joint(hips, "Spine", Vector3.zero, Vector3.zero);

            Part(spine, PrimitiveType.Capsule, new Vector3(0f, 0.28f, 0f), new Vector3(0.36f, 0.3f, 0.22f), top);
            var neck = Joint(spine, "Neck", new Vector3(0f, 0.6f, 0f), Vector3.zero);
            Part(neck, PrimitiveType.Sphere, new Vector3(0f, 0.12f, 0f), new Vector3(0.2f, 0.24f, 0.22f), "Skin");
            Part(neck, PrimitiveType.Sphere, new Vector3(0f, 0.17f, 0.025f), new Vector3(0.215f, 0.19f, 0.215f),
                hair);

            var (leftShoulder, leftElbow, rightShoulder, rightElbow, leftHip, leftKnee, rightHip, rightKnee,
                spineAngle, neckAngle, drop) = PoseAngles(pose);
            spine.localEulerAngles = spineAngle;
            neck.localEulerAngles = neckAngle;
            hips.localPosition += Vector3.down * drop;

            Limb(spine, new Vector3(-0.24f, 0.52f, 0f), leftShoulder, leftElbow, 0.3f, 0.28f, 0.11f, top, "Skin");
            Limb(spine, new Vector3(0.24f, 0.52f, 0f), rightShoulder, rightElbow, 0.3f, 0.28f, 0.11f, top, "Skin");
            var leftFoot = Limb(hips, new Vector3(-0.1f, 0f, 0f), leftHip, leftKnee, 0.45f, 0.45f, 0.15f, bottom,
                bottom);
            var rightFoot = Limb(hips, new Vector3(0.1f, 0f, 0f), rightHip, rightKnee, 0.45f, 0.45f, 0.15f, bottom,
                bottom);
            Part(leftFoot, PrimitiveType.Cube, new Vector3(0f, -0.03f, -0.06f), new Vector3(0.11f, 0.08f, 0.24f),
                "Shoe");
            Part(rightFoot, PrimitiveType.Cube, new Vector3(0f, -0.03f, -0.06f), new Vector3(0.11f, 0.08f, 0.24f),
                "Shoe");
            return root;
        }

        private static (Vector3, Vector3, Vector3, Vector3, Vector3, Vector3, Vector3, Vector3, Vector3, Vector3,
            float) PoseAngles(Pose pose)
        {
            return pose switch
            {
                // Hands behind the back, looking up.
                Pose.LookUp => (new Vector3(-25f, 0f, -8f), new Vector3(-60f, 0f, 0f), new Vector3(-25f, 0f, 8f),
                    new Vector3(-60f, 0f, 0f), new Vector3(0f, 0f, -3f), Vector3.zero, new Vector3(0f, 0f, 3f),
                    Vector3.zero, new Vector3(-4f, 0f, 0f), new Vector3(-30f, 0f, 0f), 0f),
                // One arm up overhead, looking down.
                Pose.Reach => (new Vector3(0f, 0f, -8f), new Vector3(10f, 0f, 0f), new Vector3(0f, 0f, 168f),
                    new Vector3(-25f, 0f, 0f), new Vector3(0f, 0f, -4f), Vector3.zero, new Vector3(0f, 0f, 4f),
                    Vector3.zero, new Vector3(0f, 0f, 4f), new Vector3(30f, 0f, 0f), 0f),
                // Squatting, arms folded over the knees.
                Pose.Crouch => (new Vector3(70f, 0f, 0f), new Vector3(70f, 0f, 0f), new Vector3(70f, 0f, 0f),
                    new Vector3(70f, 0f, 0f), new Vector3(100f, 0f, -12f), new Vector3(-125f, 0f, 0f),
                    new Vector3(100f, 0f, 12f), new Vector3(-125f, 0f, 0f), new Vector3(30f, 0f, 0f),
                    new Vector3(-15f, 0f, 0f), 0.5f),
                // Mid-stride.
                _ => (new Vector3(-30f, 0f, -5f), new Vector3(20f, 0f, 0f), new Vector3(30f, 0f, 5f),
                    new Vector3(35f, 0f, 0f), new Vector3(28f, 0f, 0f), new Vector3(-10f, 0f, 0f),
                    new Vector3(-22f, 0f, 0f), new Vector3(-35f, 0f, 0f), new Vector3(6f, 0f, 0f),
                    new Vector3(5f, 0f, 0f), 0.04f)
            };
        }

        // Upper and lower segment, each a capsule hanging from its joint. Returns the end joint (wrist or ankle).
        private static Transform Limb(Transform parent, Vector3 position, Vector3 upperAngle, Vector3 lowerAngle,
            float upperLength, float lowerLength, float thickness, string upperMaterial, string lowerMaterial)
        {
            var upper = Joint(parent, "Upper", position, upperAngle);
            Segment(upper, upperLength, thickness, upperMaterial);
            var lower = Joint(upper, "Lower", new Vector3(0f, -upperLength, 0f), lowerAngle);
            Segment(lower, lowerLength, thickness * 0.82f, lowerMaterial);
            return Joint(lower, "End", new Vector3(0f, -lowerLength, 0f), Vector3.zero);
        }

        private static void Segment(Transform joint, float length, float thickness, string material)
        {
            // A capsule is 2 tall; its ends overlap the next segment a little so the joint has no gap.
            Part(joint, PrimitiveType.Capsule, new Vector3(0f, -length * 0.5f, 0f),
                new Vector3(thickness, (length + thickness) * 0.5f, thickness), material);
        }

        private static GameObject Apple()
        {
            var root = new GameObject("Apple");
            Part(root.transform, PrimitiveType.Sphere, new Vector3(0f, 0.5f, 0f), new Vector3(1f, 0.9f, 1f),
                "Apple Red");
            Part(root.transform, PrimitiveType.Cylinder, new Vector3(0.02f, 0.98f, 0f), new Vector3(0.04f, 0.1f, 0.04f),
                "Stem").transform.localEulerAngles = new Vector3(0f, 0f, -12f);
            Part(root.transform, PrimitiveType.Sphere, new Vector3(0.12f, 0.97f, 0f), new Vector3(0.2f, 0.025f, 0.09f),
                "Leaf").transform.localEulerAngles = new Vector3(0f, 20f, 18f);
            return root;
        }

        private static GameObject Donut()
        {
            var root = new GameObject("Donut");
            var dough = Part(root.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one, "Dough");
            dough.GetComponent<MeshFilter>().sharedMesh = TorusMesh();
            var icing = Part(root.transform, PrimitiveType.Sphere, new Vector3(0f, 0.05f, 0f),
                new Vector3(1.02f, 0.9f, 1.02f), "Icing Pink");
            icing.GetComponent<MeshFilter>().sharedMesh = TorusMesh();

            string[] sprinkles = { "Sprinkle Brown", "Sprinkle White", "Sprinkle Brown" };
            for (int index = 0; index < 22; index++)
            {
                float angle = index * 2.39996f;
                float radius = 0.3f + (index * 0.37f % 1f) * 0.14f;
                var sprinkle = Part(root.transform, PrimitiveType.Capsule,
                    new Vector3(Mathf.Cos(angle) * radius, 0.2f, Mathf.Sin(angle) * radius),
                    new Vector3(0.025f, 0.04f, 0.025f), sprinkles[index % sprinkles.Length]);
                sprinkle.transform.localEulerAngles = new Vector3(90f, index * 61f, 0f);
            }

            // Tilted toward the camera so the hole and the icing read.
            root.transform.localEulerAngles = new Vector3(-55f, 0f, 0f);
            var holder = new GameObject("Donut");
            root.name = "Body";
            root.transform.SetParent(holder.transform, false);
            return holder;
        }

        private static GameObject Sheep()
        {
            var root = new GameObject("Sheep");
            for (int index = 0; index < 14; index++)
            {
                float angle = index * 2.39996f;
                var offset = new Vector3(Mathf.Cos(angle) * 0.32f, Mathf.Sin(index * 1.3f) * 0.14f,
                    Mathf.Sin(angle) * 0.2f + (index % 3 - 1) * 0.12f);
                Part(root.transform, PrimitiveType.Sphere, new Vector3(0f, 0.75f, 0f) + offset,
                    Vector3.one * (0.42f + index % 3 * 0.06f), "Wool");
            }

            Part(root.transform, PrimitiveType.Sphere, new Vector3(0f, 0.82f, -0.52f), new Vector3(0.26f, 0.3f, 0.34f),
                "Black");
            Part(root.transform, PrimitiveType.Sphere, new Vector3(-0.17f, 0.9f, -0.48f),
                new Vector3(0.16f, 0.06f, 0.09f), "Black");
            Part(root.transform, PrimitiveType.Sphere, new Vector3(0.17f, 0.9f, -0.48f),
                new Vector3(0.16f, 0.06f, 0.09f), "Black");
            foreach (var x in new[] { -0.2f, 0.2f })
            foreach (var z in new[] { -0.22f, 0.22f })
                Part(root.transform, PrimitiveType.Capsule, new Vector3(x, 0.25f, z), new Vector3(0.09f, 0.25f, 0.09f),
                    "Black");

            return root;
        }

        private static Transform Joint(Transform parent, string name, Vector3 position, Vector3 angle)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = position;
            joint.localEulerAngles = angle;
            return joint;
        }

        private static GameObject Part(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale,
            string material)
        {
            var part = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.name = material;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = LoadMaterial(material);
            return part;
        }

        private static Material LoadMaterial(string name)
        {
            if (Materials.TryGetValue(name, out var cached)) return cached;

            var path = $"{MaterialFolder}/Cutout {name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                Directory.CreateDirectory(MaterialFolder);
                var (color, smoothness) = Palette(name);
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Smoothness", smoothness);
                AssetDatabase.CreateAsset(material, path);
            }

            Materials[name] = material;
            return material;
        }

        private static (Color, float) Palette(string name)
        {
            return name switch
            {
                "Skin" => (new Color(0.78f, 0.58f, 0.46f), 0.35f),
                "Hair Dark" => (new Color(0.08f, 0.07f, 0.07f), 0.3f),
                "Hair Brown" => (new Color(0.36f, 0.2f, 0.12f), 0.3f),
                "Denim Jacket" => (new Color(0.13f, 0.17f, 0.27f), 0.15f),
                "Jeans" => (new Color(0.35f, 0.47f, 0.6f), 0.1f),
                "Coat Yellow" => (new Color(0.95f, 0.9f, 0.62f), 0.1f),
                "Knit Orange" => (new Color(0.95f, 0.5f, 0.15f), 0.05f),
                "Track Red" => (new Color(0.75f, 0.1f, 0.1f), 0.3f),
                "Check Red" => (new Color(0.72f, 0.2f, 0.25f), 0.1f),
                "Pants Purple" => (new Color(0.45f, 0.15f, 0.6f), 0.15f),
                "Shoe" => (new Color(0.9f, 0.9f, 0.88f), 0.3f),
                "Apple Red" => (new Color(0.72f, 0.06f, 0.05f), 0.65f),
                "Stem" => (new Color(0.3f, 0.2f, 0.1f), 0.2f),
                "Leaf" => (new Color(0.3f, 0.5f, 0.15f), 0.4f),
                "Dough" => (new Color(0.8f, 0.55f, 0.3f), 0.2f),
                "Icing Pink" => (new Color(0.85f, 0.65f, 0.65f), 0.55f),
                "Sprinkle Brown" => (new Color(0.3f, 0.16f, 0.1f), 0.4f),
                "Sprinkle White" => (new Color(0.95f, 0.93f, 0.9f), 0.4f),
                "Wool" => (new Color(0.93f, 0.92f, 0.88f), 0.05f),
                "Black" => (new Color(0.04f, 0.04f, 0.04f), 0.3f),
                _ => (Color.gray, 0.3f)
            };
        }

        // Major radius 0.4, minor radius 0.18, lying in the XZ plane. The icing reuses it squashed and raised.
        private static Mesh TorusMesh()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(TorusPath);
            if (mesh) return mesh;

            const int around = 48;
            const int tube = 20;
            const float major = 0.4f;
            const float minor = 0.18f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int ring = 0; ring <= around; ring++)
            {
                float u = ring * 2f * Mathf.PI / around;
                var axis = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u));
                for (int side = 0; side <= tube; side++)
                {
                    float v = side * 2f * Mathf.PI / tube;
                    var normal = axis * Mathf.Cos(v) + Vector3.up * Mathf.Sin(v);
                    vertices.Add(axis * major + normal * minor);
                    normals.Add(normal);
                    if (ring == around || side == tube) continue;

                    int current = ring * (tube + 1) + side;
                    int next = current + tube + 1;
                    triangles.AddRange(new[] { current, current + 1, next, next, current + 1, next + 1 });
                }
            }

            mesh = new Mesh { name = "Cutout Torus" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            Directory.CreateDirectory(Path.GetDirectoryName(TorusPath)!);
            AssetDatabase.CreateAsset(mesh, TorusPath);
            return mesh;
        }
    }
}
