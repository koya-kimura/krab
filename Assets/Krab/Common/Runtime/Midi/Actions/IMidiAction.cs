using System;
using Krab.Common.Midi.Core;
using UnityEngine;

namespace Krab.Common.Midi.Actions
{
    public enum MidiActionKind
    {
        Toggle,
        Float,
        OneShot,
        Momentary,
        State,
        Radio,
        Sequence
    }

    public interface IMidiAction : IDisposable
    {
        MidiActionKind Kind { get; }
        string DisplayName { get; }
        void Execute(MidiMessage message);
        Color ResolveLedColor(Color configuredColor);
        IMidiActionRuntime Runtime { get; }
    }

    public interface ITransientMidiAction
    {
        void ResetTransientState();
    }

    internal static class MidiLedColor
    {
        // Off: the APC mini mk2's darkest step (10%), so off reads clearly apart from on.
        public const float InactiveBrightness = 0.10f;

        public static Color Dim(Color color, float brightness = InactiveBrightness)
        {
            return new Color(color.r * brightness, color.g * brightness, color.b * brightness, color.a);
        }
    }
}
