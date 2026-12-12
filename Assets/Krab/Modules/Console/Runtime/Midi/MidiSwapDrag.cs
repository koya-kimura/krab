using System;
using System.Runtime.CompilerServices;
using Krab.Common.Midi.Core;
using Krab.Console.Unity.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Midi
{
    /// <summary>
    /// In the MIDI panels, while 並べ替え・入れ替え is on (<see cref="ConsoleReorder.Editing"/>): a pad, fader or knob
    /// dragged onto another of its kind trades what is on them (<see cref="ConsoleMidi.SwapControls"/>). A press then
    /// picks it up instead of playing or moving it.
    /// </summary>
    internal static class MidiSwapDrag
    {
        private const string SourceClass = "kc-swap--source";
        private const string TargetClass = "kc-swap--target";

        private static readonly ConditionalWeakTable<VisualElement, Source> Sources = new();
        private static VisualElement _target;

        /// <param name="kind">Only elements of the same kind trade (e.g. the APC's pads).</param>
        /// <param name="control">The control the element stands for now (it may follow a page or bank).</param>
        public static void Attach(ConsoleMidi midi, VisualElement element, string kind, Func<MidiControl> control)
        {
            Sources.AddOrUpdate(element, new Source(kind, control));
            element.RegisterCallback<PointerDownEvent>(evt => OnDown(midi, element, evt), TrickleDown.TrickleDown);
            element.RegisterCallback<PointerMoveEvent>(evt => OnMove(element, evt));
            element.RegisterCallback<PointerUpEvent>(evt => OnUp(midi, element, evt));
            element.RegisterCallback<PointerCaptureOutEvent>(_ => End(element));
        }

        private static void OnDown(ConsoleMidi midi, VisualElement element, PointerDownEvent evt)
        {
            if (!ConsoleReorder.Editing || evt.button != 0 || !midi || !midi.HasMidi) return;

            element.CapturePointer(evt.pointerId);
            element.AddToClassList(SourceClass);
            evt.StopImmediatePropagation();
        }

        private static void OnMove(VisualElement element, PointerMoveEvent evt)
        {
            if (!element.HasPointerCapture(evt.pointerId)) return;

            SetTarget(TargetAt(element, evt.position));
        }

        private static void OnUp(ConsoleMidi midi, VisualElement element, PointerUpEvent evt)
        {
            if (!element.HasPointerCapture(evt.pointerId)) return;

            var target = TargetAt(element, evt.position);
            element.ReleasePointer(evt.pointerId);
            End(element);
            evt.StopImmediatePropagation();
            if (target == null || !Sources.TryGetValue(element, out var from) ||
                !Sources.TryGetValue(target, out var to)) return;

            midi.SwapControls(from.Control(), to.Control());
        }

        private static void End(VisualElement element)
        {
            element.RemoveFromClassList(SourceClass);
            SetTarget(null);
        }

        // Another element of the same kind under the pointer.
        private static VisualElement TargetAt(VisualElement element, Vector2 position)
        {
            if (!Sources.TryGetValue(element, out var source)) return null;

            for (var picked = element.panel?.Pick(position); picked != null; picked = picked.parent)
            {
                if (picked == element) return null;
                if (Sources.TryGetValue(picked, out var other)) return other.Kind == source.Kind ? picked : null;
            }

            return null;
        }

        private static void SetTarget(VisualElement target)
        {
            if (_target == target) return;

            _target?.RemoveFromClassList(TargetClass);
            _target = target;
            _target?.AddToClassList(TargetClass);
        }

        private sealed class Source
        {
            public Source(string kind, Func<MidiControl> control)
            {
                Kind = kind;
                Control = control;
            }

            public string Kind { get; }
            public Func<MidiControl> Control { get; }
        }
    }
}
