using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;
using UnityEngine;

namespace Krab.Labs.Cutout
{
    /// <summary>One cut-out placed on the collage. Center and size are output pixels (Y down).</summary>
    public struct CutoutSprite
    {
        public Vector2 Center;
        public float Size;
        public float Rotation;
        public bool Flip;
        public int Subject;
    }

    /// <summary>
    /// Scatters the cut-outs over the screen like a collage: evenly spread with best-candidate sampling, some off
    /// the edges, some turned on their side or upside down. Everything comes from a seed, so the same settings give
    /// the same layout and nothing is allocated per frame.
    /// </summary>
    public sealed class CutoutCollageLayout
    {
        public const int MaxCount = 48;

        private const int Candidates = 24;
        private const float EdgeMargin = 0.06f;

        private static readonly string[] TurnNames = { "Upright", "Quarter Turns", "Free" };

        private readonly PrefsInt _count = new("Cutout Collage Count", 12);
        private readonly PrefsFloat _size = new("Cutout Collage Size", 0.38f);
        private readonly PrefsFloat _sizeJitter = new("Cutout Collage Size Jitter", 0.6f);
        private readonly PrefsInt _turnMode = new("Cutout Collage Turn Mode", 1);
        private readonly PrefsFloat _turnChance = new("Cutout Collage Turn Chance", 0.35f);
        private readonly PrefsFloat _wobble = new("Cutout Collage Wobble", 0f);
        private readonly PrefsFloat _flipChance = new("Cutout Collage Flip Chance", 0.3f);
        private readonly PrefsInt _seed = new("Cutout Collage Seed", 1);
        private readonly PrefsFloat _reseedBeats = new("Cutout Collage Reseed Beats", 0f);
        private readonly PrefsFloat _drift = new("Cutout Collage Drift", 6f);
        private readonly PrefsFloat _driftBeats = new("Cutout Collage Drift Beats", 8f);

        /// <summary>Fills sprites back to front and returns how many are used.</summary>
        public int Fill(CutoutSprite[] sprites, int subjectCount, float width, float height, double beat)
        {
            int count = Mathf.Clamp(_count.Get(), 0, Mathf.Min(MaxCount, sprites.Length));
            if (count == 0 || subjectCount == 0) return 0;

            int seed = CurrentSeed(beat);
            int subjectOffset = (int)(Hash(seed, 0, 9) * subjectCount);
            float driftPhase = (float)(beat / Mathf.Max(_driftBeats.Get(), 0.25f)) * 2f * Mathf.PI;

            for (int index = 0; index < count; index++)
            {
                var center = BestCandidate(sprites, index, seed, width, height);
                float sizeScale = 1f - Mathf.Clamp01(_sizeJitter.Get()) * Hash(seed, index, 2);
                sprites[index] = new CutoutSprite
                {
                    Center = center,
                    Size = _size.Get() * height * sizeScale,
                    Rotation = Rotation(seed, index),
                    Flip = Hash(seed, index, 4) < _flipChance.Get(),
                    // Cycles through the subjects first, so each shows up before any repeats.
                    Subject = (index + subjectOffset) % subjectCount
                };
            }

            // Each cut-out sways on its own small circle; drift is added after placement so spacing is unchanged.
            for (int index = 0; index < count; index++)
            {
                float phase = driftPhase + Hash(seed, index, 5) * 2f * Mathf.PI;
                sprites[index].Center += _drift.Get() * new Vector2(Mathf.Cos(phase), Mathf.Sin(phase));
            }

            SortLargestFirst(sprites, count);
            return count;
        }

        public void Shuffle() => _seed.Set(_seed.Get() + 1);

        public Element CreateElement()
        {
            return UI.Fold("Layout",
                _count.CreateSlider("Count", 0, MaxCount),
                _size.CreateSlider("Size (screen height)", 0.05f, 1.2f),
                _sizeJitter.CreateSlider("Size Jitter", 0f, 0.9f),
                UI.Label(() => $"Turn Mode: {TurnNames[TurnMode]}"),
                _turnMode.CreateSlider("Turn Mode (0 Upright, 1 Quarter, 2 Free)", 0, TurnNames.Length - 1),
                _turnChance.CreateSlider("Turn Chance", 0f, 1f),
                _wobble.CreateSlider("Wobble (deg)", 0f, 30f),
                _flipChance.CreateSlider("Flip Chance", 0f, 1f),
                _seed.CreateSlider("Seed", 0, 999),
                UI.Button("Shuffle", Shuffle),
                _reseedBeats.CreateSlider("Reseed Beats (0 = off)", 0f, 16f),
                _drift.CreateSlider("Drift (px)", 0f, 100f),
                _driftBeats.CreateSlider("Drift Beats", 1f, 32f));
        }

        private int TurnMode => Mathf.Clamp(_turnMode.Get(), 0, TurnNames.Length - 1);

        // Of several random spots, takes the one farthest from the cut-outs already placed.
        private static Vector2 BestCandidate(CutoutSprite[] placed, int index, int seed, float width, float height)
        {
            var best = Vector2.zero;
            float bestDistance = -1f;
            for (int candidate = 0; candidate < Candidates; candidate++)
            {
                var point = new Vector2(
                    Mathf.Lerp(-EdgeMargin, 1f + EdgeMargin, Hash(seed, index, 100 + candidate * 2)) * width,
                    Mathf.Lerp(-EdgeMargin, 1f + EdgeMargin, Hash(seed, index, 101 + candidate * 2)) * height);
                if (index == 0) return point;

                float nearest = float.MaxValue;
                for (int other = 0; other < index; other++)
                    nearest = Mathf.Min(nearest, (point - placed[other].Center).sqrMagnitude);

                if (nearest <= bestDistance) continue;

                bestDistance = nearest;
                best = point;
            }

            return best;
        }

        private float Rotation(int seed, int index)
        {
            float wobble = (Hash(seed, index, 6) - 0.5f) * 2f * _wobble.Get();
            bool turned = Hash(seed, index, 3) < _turnChance.Get();
            float degrees = !turned ? 0f : TurnMode switch
            {
                1 => 90f * (1 + (int)(Hash(seed, index, 7) * 3f)),
                2 => Mathf.Lerp(-180f, 180f, Hash(seed, index, 7)),
                _ => 0f
            };
            return (degrees + wobble) * Mathf.Deg2Rad;
        }

        private int CurrentSeed(double beat)
        {
            float reseedBeats = _reseedBeats.Get();
            if (reseedBeats <= 0f) return _seed.Get();

            return _seed.Get() + (int)(beat / reseedBeats);
        }

        // Larger cut-outs go to the back, as in a paste-up where the big pieces go down first.
        private static void SortLargestFirst(CutoutSprite[] sprites, int count)
        {
            for (int index = 1; index < count; index++)
            {
                var sprite = sprites[index];
                int slot = index - 1;
                while (slot >= 0 && sprites[slot].Size < sprite.Size)
                {
                    sprites[slot + 1] = sprites[slot];
                    slot--;
                }

                sprites[slot + 1] = sprite;
            }
        }

        // Deterministic 0..1 value for one cut-out and one property.
        private static float Hash(int seed, int index, int channel)
        {
            unchecked
            {
                uint value = (uint)seed * 0x9E3779B1u ^ (uint)index * 0x85EBCA77u ^ (uint)channel * 0xC2B2AE3Du;
                value ^= value >> 16;
                value *= 0x7FEB352Du;
                value ^= value >> 15;
                value *= 0x846CA68Bu;
                value ^= value >> 16;
                return (value & 0xFFFFFF) / 16777216f;
            }
        }
    }
}
