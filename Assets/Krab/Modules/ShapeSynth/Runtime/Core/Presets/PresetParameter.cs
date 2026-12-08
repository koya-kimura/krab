using System;
using System.Collections.Generic;
using Krab.ShapeSynth.Core.Definitions;

namespace Krab.ShapeSynth.Core.Presets
{
    [Serializable]
    public sealed class PresetParameter
    {
        public ReferenceSource Reference;
        public double Multiplier = 1, AbsoluteValue = 1, Base;

        // ±Random is added to Base once per copy and trigger (Voice seed). Flip reverses Depth on some copies.
        public double Random;

        // 0: any value within ±Random. 2 or more: one of that many evenly spaced values from −Random to +Random,
        // e.g. 5 picks one of five fixed positions.
        public int RandomSteps;
        public PresetFlip Flip;

        // Kept as a list for the JSON schema; a Document allows at most one Binding per Parameter.
        public List<PresetBinding> Bindings = new();

        /// <summary>The bound Value, or null when the Parameter only uses Base.</summary>
        public PresetBinding GetBinding()
        {
            return Bindings.Count == 0 ? null : Bindings[0];
        }

        /// <summary>Binds one Value, replacing any previous Binding.</summary>
        public PresetBinding Bind(string valueId, double depth)
        {
            if (valueId == null) throw new ArgumentNullException(nameof(valueId));

            var binding = new PresetBinding { ValueId = valueId, Depth = depth };
            Bindings.Clear();
            Bindings.Add(binding);
            return binding;
        }

        public void Unbind()
        {
            Bindings.Clear();
        }
    }

    [Serializable]
    public sealed class PresetBinding
    {
        public string ValueId;
        public double Depth = 1;
    }

    [Serializable]
    public sealed class PresetPoint
    {
        public double X, Y;
    }
}
