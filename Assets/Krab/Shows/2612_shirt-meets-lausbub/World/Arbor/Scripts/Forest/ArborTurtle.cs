using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest
{
    /// <summary>
    /// Walks an L-system string with a 3D turtle (heading = local up) and emits one tube segment per <c>F</c>, plus a
    /// cluster of leaves at every branch tip and every <c>L</c>.
    /// Symbols follow "The Algorithmic Beauty of Plants": F f + - &amp; ^ \ / | [ ] ! L; others are ignored.
    /// </summary>
    public static class ArborTurtle
    {
        private const float WidthEpsilon = 1e-4f;
        private const float LeafSizeJitter = 0.4f;

        // Leaves start this many forks up, so the trunk and main limbs stay bare.
        private const int MinLeafDepth = 2;

        public static void Interpret(string symbols, in Settings settings, Random random, List<ArborSegment> segments,
            List<ArborLeaf> leaves, int maxSegments, int maxLeaves)
        {
            segments.Clear();
            leaves.Clear();
            var stack = new Stack<State>();
            var state = new State { Rotation = Quaternion.identity, Width = 1f, Length = settings.StepLength };
            var maxDistance = 0f;

            // True while the current branch has drawn since its last fork, so its end is a tip.
            var drawnSinceFork = false;

            foreach (var symbol in symbols)
            {
                switch (symbol)
                {
                    case 'F':
                        if (segments.Count >= maxSegments) break;

                        state.Rotation = ApplyTropism(state.Rotation, settings.Tropism);
                        var start = state.Position;
                        var startDistance = state.Distance;
                        state.Position += state.Rotation * Vector3.up * state.Length;
                        state.Distance += state.Length;
                        maxDistance = Mathf.Max(maxDistance, state.Distance);

                        var radius = settings.BaseRadius * state.Width;
                        segments.Add(new ArborSegment(start, radius, state.Position, radius, startDistance,
                            state.Distance));
                        drawnSinceFork = true;
                        break;
                    case 'f':
                        state.Position += state.Rotation * Vector3.up * state.Length;
                        state.Distance += state.Length;
                        break;
                    case '+':
                        state.Rotation *= Quaternion.AngleAxis(Bend(settings, random), Vector3.forward);
                        break;
                    case '-':
                        state.Rotation *= Quaternion.AngleAxis(-Bend(settings, random), Vector3.forward);
                        break;
                    case '&':
                        state.Rotation *= Quaternion.AngleAxis(Bend(settings, random), Vector3.right);
                        break;
                    case '^':
                        state.Rotation *= Quaternion.AngleAxis(-Bend(settings, random), Vector3.right);
                        break;
                    case '\\':
                        state.Rotation *= Quaternion.AngleAxis(Angle(settings, random), Vector3.up);
                        break;
                    case '/':
                        state.Rotation *= Quaternion.AngleAxis(-Angle(settings, random), Vector3.up);
                        break;
                    case '|':
                        state.Rotation *= Quaternion.AngleAxis(180f, Vector3.forward);
                        break;
                    case '!':
                        state.Width = Mathf.Max(WidthEpsilon, state.Width * settings.WidthDecay);
                        break;
                    case 'L':
                        if (stack.Count >= MinLeafDepth)
                            AddLeaves(state.Position, settings, random, leaves, maxLeaves);
                        break;
                    case '[':
                        stack.Push(state);
                        drawnSinceFork = false;

                        // Twist rolls each branch around its parent, so planar grammars spread into 3D. Each level
                        // of branching is shorter, which rounds the crown and keeps the tree low.
                        var roll = (float)(random.NextDouble() * 2.0 - 1.0) * 180f * settings.Twist;
                        state.Rotation *= Quaternion.AngleAxis(roll, Vector3.up);
                        state.Length *= settings.LengthDecay;
                        break;
                    case ']':
                        if (drawnSinceFork && stack.Count >= MinLeafDepth)
                            AddLeaves(state.Position, settings, random, leaves, maxLeaves);

                        drawnSinceFork = false;
                        if (stack.Count > 0) state = stack.Pop();
                        break;
                }
            }

            if (drawnSinceFork) AddLeaves(state.Position, settings, random, leaves, maxLeaves);

            Taper(segments, maxDistance, settings.TipScale);
            ShadeCrown(leaves);
        }

        private static void AddLeaves(Vector3 tip, in Settings settings, Random random, List<ArborLeaf> leaves,
            int maxLeaves)
        {
            for (var i = 0; i < settings.LeavesPerTip && leaves.Count < maxLeaves; i++)
            {
                var offset = RandomInSphere(random) * settings.LeafSpread;
                var size = settings.LeafSize * (1f + (float)(random.NextDouble() * 2.0 - 1.0) * LeafSizeJitter);
                leaves.Add(new ArborLeaf(tip + offset, size, Vector3.up, 1f));
            }
        }

        // The radius tapers from the root toward the farthest tip.
        private static void Taper(List<ArborSegment> segments, float maxDistance, float tipScale)
        {
            if (maxDistance <= 0f) return;

            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[i];
                var birthStart = segment.BirthStart / maxDistance;
                var birthEnd = segment.BirthEnd / maxDistance;
                segments[i] = new ArborSegment(segment.Start,
                    segment.StartRadius * Mathf.Lerp(1f, tipScale, birthStart), segment.End,
                    segment.EndRadius * Mathf.Lerp(1f, tipScale, birthEnd), birthStart, birthEnd);
            }
        }

        // Leaves are lit as one volume: the normal points out of the crown's center, and leaves deep inside are
        // darker (a cheap stand-in for occlusion).
        private static void ShadeCrown(List<ArborLeaf> leaves)
        {
            if (leaves.Count == 0) return;

            var center = Vector3.zero;
            foreach (var leaf in leaves)
                center += leaf.Position;

            center /= leaves.Count;
            var maxDistance = 0f;
            foreach (var leaf in leaves)
                maxDistance = Mathf.Max(maxDistance, (leaf.Position - center).magnitude);

            if (maxDistance <= 0f) return;

            for (var i = 0; i < leaves.Count; i++)
            {
                var leaf = leaves[i];
                var outward = leaf.Position - center;
                var depth = outward.magnitude / maxDistance;
                var normal = outward.sqrMagnitude > 0f ? outward.normalized : Vector3.up;
                leaves[i] = new ArborLeaf(leaf.Position, leaf.Size, normal, Mathf.Lerp(0.35f, 1f, depth));
            }
        }

        private static Vector3 RandomInSphere(Random random)
        {
            while (true)
            {
                var point = new Vector3((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f,
                    (float)random.NextDouble() * 2f - 1f);
                if (point.sqrMagnitude <= 1f) return point;
            }
        }

        // Turning and pitching scale by Spread, so branches open wider without changing the rolls (\ /) that
        // space them around the parent.
        private static float Bend(in Settings settings, Random random) => Angle(settings, random) * settings.Spread;

        private static float Angle(in Settings settings, Random random)
        {
            var jitter = (float)(random.NextDouble() * 2.0 - 1.0) * settings.AngleJitter;
            return settings.AngleDegrees * (1f + jitter);
        }

        // Bends the heading toward gravity in proportion to |H x T| (ABOP tropism); negative values bend upward.
        private static Quaternion ApplyTropism(Quaternion rotation, float tropism)
        {
            if (Mathf.Approximately(tropism, 0f)) return rotation;

            var heading = rotation * Vector3.up;
            var axis = Vector3.Cross(heading, Vector3.down);
            var magnitude = axis.magnitude;
            if (magnitude < WidthEpsilon) return rotation;

            return Quaternion.AngleAxis(tropism * magnitude * Mathf.Rad2Deg, axis / magnitude) * rotation;
        }

        public readonly struct Settings : IEquatable<Settings>
        {
            public Settings(float angleDegrees, float spread, float angleJitter, float twist, float stepLength,
                float lengthDecay,
                float baseRadius, float widthDecay, float tipScale, float tropism, int leavesPerTip,
                float leafSpread, float leafSize)
            {
                AngleDegrees = angleDegrees;
                Spread = spread;
                AngleJitter = angleJitter;
                Twist = twist;
                StepLength = stepLength;
                LengthDecay = lengthDecay;
                BaseRadius = baseRadius;
                WidthDecay = widthDecay;
                TipScale = tipScale;
                Tropism = tropism;
                LeavesPerTip = leavesPerTip;
                LeafSpread = leafSpread;
                LeafSize = leafSize;
            }

            public float AngleDegrees { get; }

            public float Spread { get; }

            public float AngleJitter { get; }

            public float Twist { get; }

            public float StepLength { get; }

            public float LengthDecay { get; }

            public float BaseRadius { get; }

            public float WidthDecay { get; }

            public float TipScale { get; }

            public float Tropism { get; }

            public int LeavesPerTip { get; }

            public float LeafSpread { get; }

            public float LeafSize { get; }

            public bool Equals(Settings other)
            {
                return AngleDegrees.Equals(other.AngleDegrees) && Spread.Equals(other.Spread) &&
                       AngleJitter.Equals(other.AngleJitter) &&
                       Twist.Equals(other.Twist) && StepLength.Equals(other.StepLength) &&
                       LengthDecay.Equals(other.LengthDecay) && BaseRadius.Equals(other.BaseRadius) &&
                       WidthDecay.Equals(other.WidthDecay) && TipScale.Equals(other.TipScale) &&
                       Tropism.Equals(other.Tropism) && LeavesPerTip == other.LeavesPerTip &&
                       LeafSpread.Equals(other.LeafSpread) && LeafSize.Equals(other.LeafSize);
            }

            public override bool Equals(object obj) => obj is Settings other && Equals(other);

            public override int GetHashCode()
            {
                return HashCode.Combine(HashCode.Combine(AngleDegrees, Spread, AngleJitter, Twist, StepLength, LengthDecay),
                    HashCode.Combine(BaseRadius, WidthDecay, TipScale, Tropism),
                    HashCode.Combine(LeavesPerTip, LeafSpread, LeafSize));
            }
        }

        private struct State
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public float Width;
            public float Length;
            public float Distance;
        }
    }
}
