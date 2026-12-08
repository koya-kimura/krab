using System;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest
{
    // What a rebuild depends on: trees (grammar and shape) and layout (path and placement) rebuild separately.
    public sealed partial class ArborForest
    {
        private readonly struct TreeKey : IEquatable<TreeKey>
        {
            public TreeKey(int preset, int iterations, int seed, int sides, int variants,
                ArborTurtle.Settings settings)
            {
                Preset = preset;
                Iterations = iterations;
                Seed = seed;
                Sides = sides;
                Variants = variants;
                Settings = settings;
            }

            public int Preset { get; }

            public int Iterations { get; }

            public int Seed { get; }

            public int Sides { get; }

            public int Variants { get; }

            public ArborTurtle.Settings Settings { get; }

            public bool Equals(TreeKey other)
            {
                return Preset == other.Preset && Iterations == other.Iterations && Seed == other.Seed &&
                       Sides == other.Sides && Variants == other.Variants && Settings.Equals(other.Settings);
            }

            public override bool Equals(object obj) => obj is TreeKey other && Equals(other);

            public override int GetHashCode() => HashCode.Combine(Preset, Iterations, Seed, Sides, Variants, Settings);
        }

        private readonly struct LayoutKey : IEquatable<LayoutKey>
        {
            public LayoutKey(ArborLayout.Settings settings, float heightScale, int seed)
            {
                Settings = settings;
                HeightScale = heightScale;
                Seed = seed;
            }

            public ArborLayout.Settings Settings { get; }

            public float HeightScale { get; }

            public int Seed { get; }

            public bool Equals(LayoutKey other)
            {
                return Seed == other.Seed && HeightScale.Equals(other.HeightScale) &&
                       Settings.Count == other.Settings.Count &&
                       Settings.AreaRadius.Equals(other.Settings.AreaRadius) &&
                       Settings.Spacing.Equals(other.Settings.Spacing) &&
                       Settings.Clearance.Equals(other.Settings.Clearance) &&
                       Settings.MinScale.Equals(other.Settings.MinScale) &&
                       Settings.MaxScale.Equals(other.Settings.MaxScale) &&
                       Settings.InnerRadius.Equals(other.Settings.InnerRadius) &&
                       Settings.Band.Equals(other.Settings.Band);
            }

            public override bool Equals(object obj) => obj is LayoutKey other && Equals(other);

            public override int GetHashCode() => HashCode.Combine(Seed, Settings.Count, Settings.AreaRadius);
        }
    }
}
