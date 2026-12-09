using System;
using System.Collections.Generic;
using Krab.ShapeSynth.Core.Definitions;
using Krab.ShapeSynth.Core.Presets;
using Krab.ShapeSynth.PresetEditor.Drawing;
using UnityEngine.UIElements;

namespace Krab.ShapeSynth.PresetEditor
{
    /// <summary>
    /// A Value component's settings as a small table, like the Inspector's Parameter rows: one heading row, then one
    /// row per stage. ADSR: Stage | Beats | Level | Curve. LFO: Wave | Cycles / Beat | Phase.
    /// </summary>
    public sealed partial class ShapeSynthPresetEditor
    {
        private const float StageColumnWidth = 70;
        private const float CurveColumnWidth = 130;
        private const float WaveColumnWidth = 96;
        private const float CyclesColumnWidth = 92;

        private static readonly string[] WaveformNames = Enum.GetNames(typeof(LfoWaveform));
        private static readonly string[] CurveNames = Enum.GetNames(typeof(EasingCurve));

        private IEnumerable<VisualElement> ComponentFields(PresetValue value, PresetComponent component)
        {
            yield return Line(
                _ui.Label("Weight").Width(StageColumnWidth),
                NumberCell(() => component.Weight, weight => component.Weight = weight).Width(NumberColumnWidth),
                Gap().Grow(),
                _ui.Button("Remove", () => RemoveComponent(value, component)));
            switch (component.Kind)
            {
                case ModulatorKind.Adsr:
                    yield return TableHeader(("Stage", StageColumnWidth), ("Beats", NumberColumnWidth),
                        ("Level", NumberColumnWidth), ("Curve", CurveColumnWidth));
                    yield return StageRow("Attack",
                        BeatsCell(() => component.Attack, beats => component.Attack = beats),
                        EmptyCell(NumberColumnWidth),
                        CurveCell(() => component.AttackCurve, curve => component.AttackCurve = curve));
                    yield return StageRow("Decay", BeatsCell(() => component.Decay, beats => component.Decay = beats),
                        EmptyCell(NumberColumnWidth),
                        CurveCell(() => component.DecayCurve, curve => component.DecayCurve = curve));
                    yield return StageRow("Sustain",
                        BeatsCell(() => component.SustainTime, beats => component.SustainTime = beats),
                        NumberCell(() => component.SustainLevel, level => component.SustainLevel = level)
                            .Width(NumberColumnWidth),
                        EmptyCell(CurveColumnWidth));
                    yield return StageRow("Release",
                        BeatsCell(() => component.Release, beats => component.Release = beats),
                        EmptyCell(NumberColumnWidth),
                        CurveCell(() => component.ReleaseCurve, curve => component.ReleaseCurve = curve));
                    break;
                default:
                    yield return TableHeader(("Wave", WaveColumnWidth), ("Cycles / Beat", CyclesColumnWidth),
                        ("Phase", NumberColumnWidth));
                    yield return Line(
                        Choice(null, () => (int)component.Waveform, index =>
                        {
                            component.Waveform = (LfoWaveform)index;
                            Changed();
                        }, WaveformNames).Width(WaveColumnWidth),
                        NumberCell(() => component.CyclesPerBeat, rate => component.CyclesPerBeat = rate)
                            .Width(CyclesColumnWidth),
                        NumberCell(() => component.PhaseOffset, phase => component.PhaseOffset = phase)
                            .Width(NumberColumnWidth));
                    break;
            }
        }

        private VisualElement TableHeader(params (string Text, float Width)[] columns)
        {
            var headings = new VisualElement[columns.Length];
            for (var i = 0; i < columns.Length; i++)
            {
                headings[i] = _ui.Label(columns[i].Text).Width(columns[i].Width).Tint(PresetEditorPalette.Title);
            }

            return Line(headings);
        }

        private VisualElement StageRow(string stage, params VisualElement[] cells)
        {
            var row = new VisualElement[cells.Length + 1];
            row[0] = _ui.Label(stage).Width(StageColumnWidth);
            Array.Copy(cells, 0, row, 1, cells.Length);
            return Line(row);
        }

        private VisualElement BeatsCell(Func<double> read, Action<double> write) =>
            NumberCell(read, write).Width(NumberColumnWidth);

        private VisualElement CurveCell(Func<EasingCurve> read, Action<EasingCurve> write)
        {
            return Choice(null, () => (int)read(), index =>
            {
                write((EasingCurve)index);
                Changed();
            }, CurveNames).Width(CurveColumnWidth);
        }

        private VisualElement EmptyCell(float width) =>
            _ui.Label("-").Width(width).Tint(PresetEditorPalette.DragSource);
    }
}
