using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest
{
    /// <summary>
    /// The animals of the forest, each built from a handful of flat-shaded low-poly ellipsoids, standing on box legs.
    /// Object space: +Z forward, +Y up, feet on y = 0 (flyers are centered on their body), sizes in meters. Each part
    /// hangs on a joint that the draw shader swings by the gait (legs, head, tail, wings).
    /// </summary>
    public static class ArborSpecies
    {
        // Joint ids, shared with ArborFauna.compute / ArborFauna.shader.
        public const int Body = 0;
        public const int Head = 1;
        public const int LegFrontLeft = 2;
        public const int LegFrontRight = 3;
        public const int LegBackLeft = 4;
        public const int LegBackRight = 5;
        public const int Tail = 6;
        public const int WingLeft = 7;
        public const int WingRight = 8;

        // Gaits.
        public const int Walk = 0;
        public const int Hop = 1;
        public const int Fly = 2;

        public static IReadOnlyList<Species> All { get; } = new[]
        {
            Deer(), Boar(), Fox(), Rabbit(), Bird()
        };

        // Tall and slender: long legs, a neck held forward, small antlers.
        private static Species Deer()
        {
            var parts = new List<Part>
            {
                new(Body, new Vector3(0f, 1.05f, 0f), new Vector3(0.22f, 0.25f, 0.55f)),
                new(Head, new Vector3(0f, 1.38f, 0.5f), new Vector3(0.09f, 0.3f, 0.1f), new Vector3(35f, 0f, 0f),
                    new Vector3(0f, 1.15f, 0.42f)),
                new(Head, new Vector3(0f, 1.66f, 0.7f), new Vector3(0.09f, 0.1f, 0.2f), new Vector3(20f, 0f, 0f),
                    new Vector3(0f, 1.15f, 0.42f)),
                new(Head, new Vector3(-0.1f, 1.88f, 0.62f), new Vector3(0.02f, 0.18f, 0.02f),
                    new Vector3(-10f, 0f, 25f), new Vector3(0f, 1.15f, 0.42f)),
                new(Head, new Vector3(0.1f, 1.88f, 0.62f), new Vector3(0.02f, 0.18f, 0.02f),
                    new Vector3(-10f, 0f, -25f), new Vector3(0f, 1.15f, 0.42f)),
                new(Tail, new Vector3(0f, 1.12f, -0.56f), new Vector3(0.05f, 0.08f, 0.06f), Vector3.zero,
                    new Vector3(0f, 1.15f, -0.5f))
            };
            AddLegs(parts, 0.13f, 0.38f, -0.38f, 0.9f, 0.05f);
            return new Species("Deer", 10, 0.8f, 2.2f, new Color(0.5f, 0.42f, 0.32f), parts,
                new Motion(Walk, speed: 1.2f, cadence: 5.2f, turnRate: 1f, swing: 0.45f, bob: 0.04f, idleChance: 0.45f,
                    wag: 0.3f, grazeAngle: 1.1f));
        }

        // Low and bulky: a heavy body, short legs, a long snout.
        private static Species Boar()
        {
            var parts = new List<Part>
            {
                new(Body, new Vector3(0f, 0.58f, 0f), new Vector3(0.3f, 0.33f, 0.62f)),
                new(Head, new Vector3(0f, 0.55f, 0.66f), new Vector3(0.18f, 0.2f, 0.3f), new Vector3(15f, 0f, 0f),
                    new Vector3(0f, 0.62f, 0.45f)),
                new(Head, new Vector3(0f, 0.42f, 0.95f), new Vector3(0.08f, 0.08f, 0.1f), Vector3.zero,
                    new Vector3(0f, 0.62f, 0.45f)),
                new(Head, new Vector3(-0.12f, 0.76f, 0.6f), new Vector3(0.03f, 0.08f, 0.05f), Vector3.zero,
                    new Vector3(0f, 0.62f, 0.45f)),
                new(Head, new Vector3(0.12f, 0.76f, 0.6f), new Vector3(0.03f, 0.08f, 0.05f), Vector3.zero,
                    new Vector3(0f, 0.62f, 0.45f)),
                new(Tail, new Vector3(0f, 0.62f, -0.66f), new Vector3(0.02f, 0.1f, 0.02f), new Vector3(30f, 0f, 0f),
                    new Vector3(0f, 0.7f, -0.6f))
            };
            AddLegs(parts, 0.17f, 0.36f, -0.36f, 0.4f, 0.07f);
            return new Species("Boar", 12, 0.8f, 2.4f, new Color(0.4f, 0.34f, 0.27f), parts,
                new Motion(Walk, speed: 0.9f, cadence: 7.8f, turnRate: 0.8f, swing: 0.5f, bob: 0.03f,
                    idleChance: 0.5f, wag: 0.5f, grazeAngle: 0.6f));
        }

        // Light and quick, with a big bushy tail.
        private static Species Fox()
        {
            var pivot = new Vector3(0f, 0.42f, 0.28f);
            var parts = new List<Part>
            {
                new(Body, new Vector3(0f, 0.38f, 0f), new Vector3(0.12f, 0.12f, 0.32f)),
                new(Head, new Vector3(0f, 0.5f, 0.38f), new Vector3(0.09f, 0.09f, 0.12f), Vector3.zero, pivot),
                new(Head, new Vector3(0f, 0.47f, 0.52f), new Vector3(0.04f, 0.04f, 0.09f), new Vector3(10f, 0f, 0f),
                    pivot),
                new(Head, new Vector3(-0.05f, 0.62f, 0.36f), new Vector3(0.025f, 0.06f, 0.02f), Vector3.zero, pivot),
                new(Head, new Vector3(0.05f, 0.62f, 0.36f), new Vector3(0.025f, 0.06f, 0.02f), Vector3.zero, pivot),
                new(Tail, new Vector3(0f, 0.36f, -0.52f), new Vector3(0.07f, 0.07f, 0.25f), new Vector3(15f, 0f, 0f),
                    new Vector3(0f, 0.42f, -0.3f))
            };
            AddLegs(parts, 0.07f, 0.2f, -0.2f, 0.3f, 0.03f);
            return new Species("Fox", 15, 0.8f, 1.5f, new Color(0.62f, 0.45f, 0.28f), parts,
                new Motion(Walk, speed: 1.6f, cadence: 10.5f, turnRate: 1.6f, swing: 0.6f, bob: 0.02f,
                    idleChance: 0.3f, wag: 0.4f, grazeAngle: 0.7f));
        }

        // Small; hops with the front and back legs in pairs.
        private static Species Rabbit()
        {
            var pivot = new Vector3(0f, 0.24f, 0.08f);
            var parts = new List<Part>
            {
                new(Body, new Vector3(0f, 0.18f, 0f), new Vector3(0.1f, 0.11f, 0.15f)),
                new(Head, new Vector3(0f, 0.3f, 0.14f), new Vector3(0.07f, 0.07f, 0.08f), Vector3.zero, pivot),
                new(Head, new Vector3(-0.03f, 0.45f, 0.1f), new Vector3(0.02f, 0.1f, 0.015f),
                    new Vector3(-15f, 0f, 8f), pivot),
                new(Head, new Vector3(0.03f, 0.45f, 0.1f), new Vector3(0.02f, 0.1f, 0.015f),
                    new Vector3(-15f, 0f, -8f), pivot),
                new(Tail, new Vector3(0f, 0.22f, -0.15f), new Vector3(0.04f, 0.04f, 0.04f), Vector3.zero,
                    new Vector3(0f, 0.2f, -0.12f)),
                new(LegFrontLeft, new Vector3(-0.04f, 0.06f, 0.1f), new Vector3(0.02f, 0.06f, 0.02f), Vector3.zero,
                    new Vector3(-0.04f, 0.12f, 0.1f), box: true, taper: LegTaper),
                new(LegFrontRight, new Vector3(0.04f, 0.06f, 0.1f), new Vector3(0.02f, 0.06f, 0.02f), Vector3.zero,
                    new Vector3(0.04f, 0.12f, 0.1f), box: true, taper: LegTaper),
                new(LegBackLeft, new Vector3(-0.06f, 0.07f, -0.08f), new Vector3(0.03f, 0.07f, 0.07f), Vector3.zero,
                    new Vector3(-0.06f, 0.14f, -0.06f), box: true, taper: LegTaper),
                new(LegBackRight, new Vector3(0.06f, 0.07f, -0.08f), new Vector3(0.03f, 0.07f, 0.07f), Vector3.zero,
                    new Vector3(0.06f, 0.14f, -0.06f), box: true, taper: LegTaper)
            };
            return new Species("Rabbit", 20, 0.6f, 1.1f, new Color(0.7f, 0.66f, 0.58f), parts,
                new Motion(Hop, speed: 1.4f, cadence: 12.6f, turnRate: 2.5f, swing: 0.7f, bob: 0.18f,
                    idleChance: 0.55f, wag: 0.2f, grazeAngle: 0.5f));
        }

        // Flies through the canopy, flapping or gliding.
        private static Species Bird()
        {
            var parts = new List<Part>
            {
                new(Body, Vector3.zero, new Vector3(0.08f, 0.08f, 0.22f)),
                new(Head, new Vector3(0f, 0.05f, 0.22f), new Vector3(0.06f, 0.06f, 0.07f), Vector3.zero,
                    new Vector3(0f, 0.03f, 0.15f)),
                new(Head, new Vector3(0f, 0.04f, 0.31f), new Vector3(0.015f, 0.015f, 0.05f), Vector3.zero,
                    new Vector3(0f, 0.03f, 0.15f)),
                new(WingLeft, new Vector3(-0.32f, 0.02f, 0f), new Vector3(0.3f, 0.015f, 0.12f), Vector3.zero,
                    new Vector3(-0.05f, 0.02f, 0f)),
                new(WingRight, new Vector3(0.32f, 0.02f, 0f), new Vector3(0.3f, 0.015f, 0.12f), Vector3.zero,
                    new Vector3(0.05f, 0.02f, 0f)),
                new(Tail, new Vector3(0f, 0f, -0.28f), new Vector3(0.07f, 0.01f, 0.1f), Vector3.zero,
                    new Vector3(0f, 0f, -0.18f))
            };
            return new Species("Bird", 16, 0.7f, 2.6f, new Color(0.22f, 0.21f, 0.2f), parts,
                new Motion(Fly, speed: 6f, cadence: 9f, turnRate: 0.7f, swing: 0.9f, bob: 0.05f, idleChance: 0.5f,
                    wag: 0.1f, grazeAngle: 0f, altitudeMin: 6f, altitudeMax: 22f));
        }

        // Legs are square posts narrowing toward the hoof.
        private const float LegTaper = 0.6f;

        // Four legs hanging from hips at hipHeight; front legs at z = front, back legs at z = back.
        private static void AddLegs(List<Part> parts, float x, float front, float back, float hipHeight,
            float thickness)
        {
            var radii = new Vector3(thickness, hipHeight * 0.5f, thickness);
            AddLeg(parts, LegFrontLeft, -x, front, hipHeight, radii);
            AddLeg(parts, LegFrontRight, x, front, hipHeight, radii);
            AddLeg(parts, LegBackLeft, -x, back, hipHeight, radii);
            AddLeg(parts, LegBackRight, x, back, hipHeight, radii);
        }

        private static void AddLeg(List<Part> parts, int joint, float x, float z, float hipHeight, Vector3 radii)
        {
            parts.Add(new Part(joint, new Vector3(x, hipHeight * 0.5f, z), radii, Vector3.zero,
                new Vector3(x, hipHeight, z), box: true, taper: LegTaper));
        }

        public sealed class Species
        {
            public Species(string name, int count, float sizeMin, float sizeMax, Color color, IReadOnlyList<Part> parts,
                Motion motion)
            {
                Name = name;
                Count = count;
                SizeMin = sizeMin;
                SizeMax = sizeMax;
                Color = color;
                Parts = parts;
                Motion = motion;
            }

            public string Name { get; }

            /// <summary>How many live in the forest: fewer of the big ones.</summary>
            public int Count { get; }

            /// <summary>Individuals range from SizeMin to SizeMax; most are small, a few are big.</summary>
            public float SizeMin { get; }

            public float SizeMax { get; }

            public Color Color { get; }

            public IReadOnlyList<Part> Parts { get; }

            public Motion Motion { get; }
        }

        /// <summary>One ellipsoid on a joint. GPU layout: 64 bytes, matches <c>Part</c> in ArborFauna.compute.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct Part
        {
            public const int Stride = 64;

            public readonly Vector3 Center;
            public readonly float Joint;
            public readonly Vector3 Radii;

            /// <summary>0 = low-poly ellipsoid, 1 = box.</summary>
            public readonly float Shape;

            public readonly Quaternion Rotation;
            public readonly Vector3 Pivot;

            /// <summary>Boxes: bottom width relative to the top.</summary>
            public readonly float Taper;

            public Part(int joint, Vector3 center, Vector3 radii) : this(joint, center, radii, Vector3.zero, center)
            {
            }

            public Part(int joint, Vector3 center, Vector3 radii, Vector3 eulerDegrees, Vector3 pivot,
                bool box = false, float taper = 1f)
            {
                Center = center;
                Joint = joint;
                Radii = radii;
                Shape = box ? 1f : 0f;
                Rotation = Quaternion.Euler(eulerDegrees);
                Pivot = pivot;
                Taper = taper;
            }
        }

        /// <summary>How a species moves. GPU layout: 48 bytes, matches <c>Motion</c> in ArborFauna.compute.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct Motion
        {
            public const int Stride = 48;

            public readonly float Gait;
            public readonly float Speed;

            /// <summary>Gait phase per meter walked (radians); for flyers, wing beats per second (radians).</summary>
            public readonly float Cadence;

            public readonly float TurnRate;
            public readonly float Swing;
            public readonly float Bob;
            public readonly float IdleChance;
            public readonly float Wag;
            public readonly float GrazeAngle;
            public readonly float AltitudeMin;
            public readonly float AltitudeMax;
            private readonly float _padding;

            public Motion(int gait, float speed, float cadence, float turnRate, float swing, float bob, float idleChance,
                float wag, float grazeAngle, float altitudeMin = 0f, float altitudeMax = 0f)
            {
                Gait = gait;
                Speed = speed;
                Cadence = cadence;
                TurnRate = turnRate;
                Swing = swing;
                Bob = bob;
                IdleChance = idleChance;
                Wag = wag;
                GrazeAngle = grazeAngle;
                AltitudeMin = altitudeMin;
                AltitudeMax = altitudeMax;
                _padding = 0f;
            }
        }
    }
}
