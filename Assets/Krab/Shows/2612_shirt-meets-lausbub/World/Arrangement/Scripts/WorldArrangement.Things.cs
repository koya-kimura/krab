using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Fauna;
using Krab.Shows.ShirtMeetsLausbub.World.Lake;
using Krab.Shows.ShirtMeetsLausbub.World.Skyline;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    // What floats: one of the world's things, its size, color and way of tumbling, and how it is drawn.
    public sealed partial class WorldArrangement
    {
        // The choices of 「もの」, in order; the last mixes the others.
        private static readonly string[] ObjectNames = { "車", "魚", "小物", "木", "動物", "ビル", "まぜる" };
        private const int Mixed = 6;

        private static readonly Vector3 CarSize = new(1.85f, 1.5f, 4.6f);
        private static readonly Vector3 BusSize = new(2.5f, 3.2f, 11f);
        private static readonly Color StoneColor = new(0.62f, 0.6f, 0.57f);
        private static readonly Color WeedColor = new(0.32f, 0.5f, 0.32f);

        // A fish swims no circle (radius and speed 0); the phase turns it to face +Z.
        private static readonly Vector4 FishStill = new(0f, 0f, 0.75f, 0f);

        private const float FishLength = 2.5f;
        private const float BuildingSize = 14f;
        // Every thing, whatever it is, is this long (its longest side, m) at size 1: a fish as big as a building.
        private const float BaseSize = 4f;

        private enum Kind
        {
            Car,
            Bus,
            Fish,
            Rock,
            Weed,
            Tub,
            Box,
            Tree,
            Animal,
            Building
        }

        private int Objects => Mathf.Clamp(_objects.Get(), 0, ObjectNames.Length - 1);

        private readonly struct Thing
        {
            private Thing(Kind kind, int variant, Vector3 size, float scale, System.Random random)
            {
                Kind = kind;
                Variant = variant;
                Size = size;
                Scale = scale;
                Tint = 0.85f + (float)random.NextDouble() * 0.2f;
                var colors = LakeLife.FishColors;
                Color = colors[random.Next(colors.Count)];
                Phase = (float)random.NextDouble();
                TumbleRate = 0.5f + (float)random.NextDouble();
                var axis = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f,
                    (float)random.NextDouble() - 0.5f);
                Axis = axis.sqrMagnitude < 1e-4f ? Vector3.up : axis.normalized;
            }

            // The same thing scaled by a factor.
            private Thing(Thing other, float factor)
            {
                this = other;
                Size = other.Size * factor;
                Scale = other.Scale * factor;
            }

            private Kind Kind { get; }

            // Which tree, animal or building.
            private int Variant { get; }

            // Width, height, length, as drawn.
            public Vector3 Size { get; }

            // The tree's, animal's or building's scale.
            private float Scale { get; }

            private float Tint { get; }
            private Color Color { get; }
            public float Phase { get; }
            public float TumbleRate { get; }
            public Vector3 Axis { get; }

            public float Length => Mathf.Max(Size.x, Mathf.Max(Size.y, Size.z));

            /// <summary>
            /// One thing of the chosen 「もの」 (any of them when mixed), its longest side the base size times the scale.
            /// </summary>
            public static Thing Pick(int objects, System.Random random, float scale, WorldArrangement owner)
            {
                var thing = PickNatural(objects, random, scale, owner);
                return new Thing(thing, BaseSize * scale / Mathf.Max(0.01f, thing.Length));
            }

            private static Thing PickNatural(int objects, System.Random random, float scale, WorldArrangement owner)
            {
                var group = objects == Mixed ? random.Next(Mixed) : objects;
                switch (group)
                {
                    case 1:
                        return new Thing(Kind.Fish, 0,
                            new Vector3(0.25f, 0.45f, 1f) * (FishLength * scale), 1f, random);
                    case 2:
                        return Small(random, scale);
                    case 3 when owner._forest && owner._forest.VariantCount > 0 && owner._held.Trees != null:
                    {
                        var treeScale = (0.5f + (float)random.NextDouble() * 0.4f) * scale;
                        var height = owner._forest.TreeExtent * treeScale;
                        return new Thing(Kind.Tree, random.Next(owner._forest.VariantCount),
                            new Vector3(height * 0.6f, height, height * 0.6f), treeScale, random);
                    }
                    case 4 when owner._held.Animals != null:
                    {
                        var size = (1.6f + (float)random.NextDouble() * 0.8f) * scale;
                        return new Thing(Kind.Animal, random.Next(ArborFauna.SpeciesCount),
                            new Vector3(0.6f, 0.8f, 1.2f) * size, size, random);
                    }
                    case 5 when owner._held.Buildings.Count > 0:
                    {
                        var building = random.Next(owner._held.Buildings.Count);
                        var size = owner._held.Buildings.Size(building);
                        var fit = BuildingSize * scale / Mathf.Max(1f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
                        return new Thing(Kind.Building, building, size * fit, fit, random);
                    }
                    default:
                    {
                        var bus = random.NextDouble() < 0.15;
                        return new Thing(bus ? Kind.Bus : Kind.Car, 0, (bus ? BusSize : CarSize) * scale, 1f, random);
                    }
                }
            }

            // A rock, a water weed, a tub or a box, a little larger than life so they read among the rest.
            private static Thing Small(System.Random random, float scale)
            {
                var rock = 1.6f + (float)random.NextDouble() * 1.6f;
                return random.Next(4) switch
                {
                    0 => new Thing(Kind.Rock, 0, new Vector3(rock, rock * 0.6f, rock) * scale, 1f, random),
                    1 => new Thing(Kind.Weed, 0,
                        new Vector3(0.4f, 3f + (float)random.NextDouble() * 2f, 0.4f) * scale, 1f, random),
                    2 => new Thing(Kind.Tub, 0, new Vector3(1.6f, 1.2f, 1.6f) * scale, 1f, random),
                    _ => new Thing(Kind.Box, 0, new Vector3(1.2f, 2.2f, 0.9f) * scale, 1f, random)
                };
            }

            /// <summary>The same thing scaled by a factor (coming in from small).</summary>
            public Thing Scaled(float factor) => new(this, factor);

            /// <summary>Into a set of copies, with its middle at the position.</summary>
            public void AddTo(ArrangementCopySet set, Vector3 position, Quaternion turn)
            {
                // Shapes standing on their own origin go down by half their height, along their own up.
                var foot = position - turn * new Vector3(0f, Size.y * 0.5f, 0f);
                switch (Kind)
                {
                    case Kind.Car:
                    case Kind.Bus:
                        set.Vehicles.Add(position, turn, Size, Kind == Kind.Bus ? PieceShape.Bus : PieceShape.Car,
                            Kind == Kind.Bus ? 1f : Tint);
                        break;
                    case Kind.Tub:
                        set.Pieces.Add(position, turn, Size, PieceShape.Tub, Tint);
                        break;
                    case Kind.Box:
                        set.Pieces.Add(position, turn, Size, PieceShape.Box, Tint);
                        break;
                    case Kind.Fish:
                        set.Life.Add(position, turn,
                            new LakeLife.Life(Vector3.zero, 0f, Size, LakeLife.LifeShape.Fish, Color, FishStill));
                        break;
                    case Kind.Rock:
                        set.Life.Add(foot, turn,
                            new LakeLife.Life(Vector3.zero, 0f, Size, LakeLife.LifeShape.Rock, StoneColor * Tint,
                                Vector4.zero));
                        break;
                    case Kind.Weed:
                        set.Life.Add(foot, turn,
                            new LakeLife.Life(Vector3.zero, 0f, new Vector3(Size.x * 0.5f, Size.y, 0f),
                                LakeLife.LifeShape.Seaweed, WeedColor * Tint, new Vector4(0.35f, 0f, Phase, 0f)));
                        break;
                    case Kind.Tree:
                        set.Trees?.Add(Variant, Matrix4x4.TRS(foot, turn, Vector3.one * Scale), Tint);
                        break;
                    case Kind.Animal:
                        set.Animals?.Add(Variant, foot, turn, Scale, Phase, Tint);
                        break;
                    case Kind.Building:
                        set.Buildings.Add(Variant, position, turn, Scale);
                        break;
                }
            }
        }
    }
}
