using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>A row of steps lighting the current beat; the first step is the downbeat.</summary>
    public sealed class BeatIndicator : VisualElement
    {
        private readonly List<VisualElement> _steps = new();
        private int _current = -1;

        public BeatIndicator(int steps = 4)
        {
            AddToClassList("kc-beats");
            for (var index = 0; index < steps; index++)
            {
                var step = new VisualElement();
                step.AddToClassList("kc-beats__step");
                if (index == 0) step.AddToClassList("kc-beats__step--downbeat");
                _steps.Add(step);
                Add(step);
            }
        }

        /// <summary>Lights the step for a running beat count (any integer, wraps around).</summary>
        public void SetBeat(int beat)
        {
            if (_steps.Count == 0) return;

            var index = ((beat % _steps.Count) + _steps.Count) % _steps.Count;
            if (index == _current) return;

            if (_current >= 0) _steps[_current].RemoveFromClassList("kc-beats__step--on");
            _steps[index].AddToClassList("kc-beats__step--on");
            _current = index;
        }
    }
}
