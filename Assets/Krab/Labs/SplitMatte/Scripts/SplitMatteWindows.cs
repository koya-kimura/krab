using System;
using System.Collections.Generic;
using System.Reflection;
using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;
using RosettaUI.UIToolkit.Builder;
using UnityEngine;

namespace Krab.Labs.SplitMatte
{
    /// <summary>
    /// Places the windows that swap solid and photo inside them. Positions are in output pixels (Y down) and are
    /// derived from a seed, so the same settings give the same layout and nothing is allocated per frame.
    /// </summary>
    public sealed class SplitMatteWindows
    {
        public const int MaxCount = 64;

        private static readonly List<string> Shapes = new() { "Circle", "Square", "Diamond" };
        private static readonly List<string> Layouts = new() { "Scatter", "Grid" };

        private readonly PrefsInt _count = new("SplitMatte Windows Count", 0);
        private readonly PrefsInt _shape = new("SplitMatte Windows Shape", 0);
        private readonly PrefsInt _layout = new("SplitMatte Windows Layout", 0);
        private readonly PrefsFloat _size = new("SplitMatte Windows Size", 40f);
        private readonly PrefsFloat _sizeJitter = new("SplitMatte Windows Size Jitter", 0f);
        private readonly PrefsFloat _rotationJitter = new("SplitMatte Windows Rotation Jitter", 0f);
        private readonly PrefsFloat _spread = new("SplitMatte Windows Spread", 0.6f);
        private readonly PrefsInt _seed = new("SplitMatte Windows Seed", 1);
        private readonly PrefsFloat _reseedBeats = new("SplitMatte Windows Reseed Beats", 0f);
        private readonly PrefsFloat _drift = new("SplitMatte Windows Drift", 0f);
        private readonly PrefsFloat _driftBeats = new("SplitMatte Windows Drift Beats", 8f);

        public int Shape => Mathf.Clamp(_shape.Get(), 0, Shapes.Count - 1);

        /// <summary>Fills windows and returns how many are used. centerX is the split position (0..1 of width).</summary>
        public int Fill(Vector4[] windows, float width, float height, float centerX, double beat)
        {
            int count = Mathf.Clamp(_count.Get(), 0, Mathf.Min(MaxCount, windows.Length));
            if (count == 0) return 0;

            float bandWidth = Mathf.Clamp01(_spread.Get()) * width;
            float bandLeft = Mathf.Clamp(centerX * width - bandWidth * 0.5f, 0f, width - bandWidth);
            int seed = CurrentSeed(beat);
            bool grid = _layout.Get() == 1;
            int columns = grid ? Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(count * bandWidth / height))) : 1;
            int rows = grid ? Mathf.CeilToInt((float)count / columns) : 1;
            float driftPhase = (float)(beat / Mathf.Max(_driftBeats.Get(), 0.25f)) * 2f * Mathf.PI;

            for (int index = 0; index < count; index++)
            {
                Vector2 center = grid
                    ? new Vector2(bandLeft + (index % columns + 0.5f) / columns * bandWidth,
                        (index / columns + 0.5f) / rows * height)
                    : new Vector2(bandLeft + Hash(seed, index, 0) * bandWidth, Hash(seed, index, 1) * height);

                // Each window drifts on its own circle so the layout breathes without the windows marching together.
                float phase = driftPhase + Hash(seed, index, 2) * 2f * Mathf.PI;
                center += _drift.Get() * new Vector2(Mathf.Cos(phase), Mathf.Sin(phase));

                float size = _size.Get() * (1f - Mathf.Clamp01(_sizeJitter.Get()) * Hash(seed, index, 3));
                float rotation = (Hash(seed, index, 4) - 0.5f) * Mathf.PI * Mathf.Clamp01(_rotationJitter.Get());
                windows[index] = new Vector4(center.x, center.y, size, rotation);
            }

            return count;
        }

        public Element CreateElement()
        {
            return UI.Fold("Windows",
                UI.Label("Inside a window, solid and photo swap."),
                _count.CreateSlider("Count", 0, MaxCount),
                Choice("Shape", () => Shape, value => _shape.Set(value), Shapes),
                Choice("Layout", () => Mathf.Clamp(_layout.Get(), 0, Layouts.Count - 1), value => _layout.Set(value),
                    Layouts),
                _size.CreateSlider("Size (px)", 4f, 300f),
                _sizeJitter.CreateSlider("Size Jitter", 0f, 1f),
                _rotationJitter.CreateSlider("Rotation Jitter", 0f, 1f),
                _spread.CreateSlider("Spread", 0.05f, 1f),
                _seed.CreateSlider("Seed", 0, 999),
                _reseedBeats.CreateSlider("Reseed Beats (0 = off)", 0f, 16f),
                _drift.CreateSlider("Drift (px)", 0f, 200f),
                _driftBeats.CreateSlider("Drift Beats", 1f, 32f));
        }

        private int CurrentSeed(double beat)
        {
            float reseedBeats = _reseedBeats.Get();
            if (reseedBeats <= 0f) return _seed.Get();

            return _seed.Get() + (int)(beat / reseedBeats);
        }

        // RosettaUI's custom dropdown menu uses a Unity internal interface removed in this Unity version, so opening
        // it throws. Keep Rosetta's value binding and fall back to Unity's default runtime menu (same workaround as
        // ShapeSynthPresetEditor).
        private static DropdownElement Choice(string label, Func<int> read, Action<int> write, List<string> options)
        {
            var element = UI.Dropdown(label, read, write, options);
            element.RegisterUpdateCallback(_ => DisableCustomMenu(element));
            return element;
        }

        private static void DisableCustomMenu(Element element)
        {
            var view = UIToolkitBuilder.Instance.GetUIObj(element);
            if (view == null || view.userData is DropdownElement) return;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (var type = view.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField("createMenuCallback", flags);
                if (field == null) continue;

                field.SetValue(view, null);
                break;
            }

            // Marks the view as patched; RosettaUI does not use userData on dropdown views.
            view.userData = element;
        }

        // Deterministic 0..1 value for one window and one property.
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
