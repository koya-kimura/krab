using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Krab.Labs.Arbor
{
    /// <summary>
    /// Walks an L-system string with a 3D turtle (heading = local up) and emits one tube segment per <c>F</c>.
    /// Symbols follow "The Algorithmic Beauty of Plants": F f + - &amp; ^ \ / | [ ] !; others are ignored.
    /// </summary>
    public static class ArborTurtle
    {
        private const float WidthEpsilon = 1e-4f;

        public static void Interpret(string symbols, in Settings settings, Random random, List<ArborSegment> output,
            int maxSegments)
        {
            output.Clear();
            var stack = new Stack<State>();
            var state = new State { Rotation = Quaternion.identity, Width = 1f };
            var maxDistance = 0f;

            foreach (var symbol in symbols)
            {
                switch (symbol)
                {
                    case 'F':
                        if (output.Count >= maxSegments) break;

                        state.Rotation = ApplyTropism(state.Rotation, settings.Tropism);
                        var start = state.Position;
                        var startDistance = state.Distance;
                        state.Position += state.Rotation * Vector3.up * settings.StepLength;
                        state.Distance += settings.StepLength;
                        maxDistance = Mathf.Max(maxDistance, state.Distance);

                        var radius = settings.BaseRadius * state.Width;
                        output.Add(new ArborSegment(start, radius, state.Position, radius, startDistance,
                            state.Distance));
                        break;
                    case 'f':
                        state.Position += state.Rotation * Vector3.up * settings.StepLength;
                        state.Distance += settings.StepLength;
                        break;
                    case '+':
                        state.Rotation *= Quaternion.AngleAxis(Angle(settings, random), Vector3.forward);
                        break;
                    case '-':
                        state.Rotation *= Quaternion.AngleAxis(-Angle(settings, random), Vector3.forward);
                        break;
                    case '&':
                        state.Rotation *= Quaternion.AngleAxis(Angle(settings, random), Vector3.right);
                        break;
                    case '^':
                        state.Rotation *= Quaternion.AngleAxis(-Angle(settings, random), Vector3.right);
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
                    case '[':
                        stack.Push(state);

                        // Twist rolls each branch around its parent, so planar grammars spread into 3D.
                        var roll = (float)(random.NextDouble() * 2.0 - 1.0) * 180f * settings.Twist;
                        state.Rotation *= Quaternion.AngleAxis(roll, Vector3.up);
                        break;
                    case ']':
                        if (stack.Count > 0) state = stack.Pop();
                        break;
                }
            }

            Normalize(output, maxDistance, settings.TipScale);
        }

        // Birth times become 0..1 along the path from the root, the radius tapers toward the tips, and the list is
        // sorted by birth so the segments visible at any growth form a prefix.
        private static void Normalize(List<ArborSegment> segments, float maxDistance, float tipScale)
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

            segments.Sort((a, b) => a.BirthStart.CompareTo(b.BirthStart));
        }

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
            public Settings(float angleDegrees, float angleJitter, float twist, float stepLength, float baseRadius,
                float widthDecay, float tipScale, float tropism)
            {
                AngleDegrees = angleDegrees;
                AngleJitter = angleJitter;
                Twist = twist;
                StepLength = stepLength;
                BaseRadius = baseRadius;
                WidthDecay = widthDecay;
                TipScale = tipScale;
                Tropism = tropism;
            }

            public float AngleDegrees { get; }

            public float AngleJitter { get; }

            public float Twist { get; }

            public float StepLength { get; }

            public float BaseRadius { get; }

            public float WidthDecay { get; }

            public float TipScale { get; }

            public float Tropism { get; }

            public bool Equals(Settings other)
            {
                return AngleDegrees.Equals(other.AngleDegrees) && AngleJitter.Equals(other.AngleJitter) &&
                       Twist.Equals(other.Twist) && StepLength.Equals(other.StepLength) &&
                       BaseRadius.Equals(other.BaseRadius) && WidthDecay.Equals(other.WidthDecay) &&
                       TipScale.Equals(other.TipScale) && Tropism.Equals(other.Tropism);
            }

            public override bool Equals(object obj) => obj is Settings other && Equals(other);

            public override int GetHashCode()
            {
                return HashCode.Combine(AngleDegrees, AngleJitter, Twist, StepLength, BaseRadius, WidthDecay,
                    TipScale, Tropism);
            }
        }

        private struct State
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public float Width;
            public float Distance;
        }
    }
}
