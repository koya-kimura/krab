using System.Globalization;
using Krab.Console.Unity.Controls;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UIElements;

namespace Krab.Console.Unity
{
    /// <summary>
    /// Frame rate, frame time graph, CPU / GPU time, rendering counts and memory, in place of an on-screen profiler
    /// such as Graphy. Samples every frame only while shown. Counters the platform does not report show "—"
    /// (rendering counts need the Editor or a development build; GPU time needs Frame Timing Stats on the player).
    /// </summary>
    public sealed class ConsoleStatsPanel : IConsolePanel
    {
        public const string PanelId = "stats";

        private const int HistoryLength = 240;
        private const double MegaByte = 1024.0 * 1024.0;
        private const double NanoToMilli = 1e-6;

        private readonly float[] _history = new float[HistoryLength];
        private readonly FrameTiming[] _timings = new FrameTiming[1];
        private int _historyHead;
        private int _historyCount;
        private Label _fps;
        private Label _fpsDetail;
        private Label _cpu;
        private Label _gpu;
        private Label _drawCalls;
        private Label _setPass;
        private Label _triangles;
        private Label _allocated;
        private Label _reserved;
        private Label _mono;
        private FrameGraph _graph;
        private ProfilerRecorder _mainThread;
        private ProfilerRecorder _renderThread;
        private ProfilerRecorder _drawCallsRecorder;
        private ProfilerRecorder _setPassRecorder;
        private ProfilerRecorder _trianglesRecorder;
        private float _refreshTimer;

        public string Id => PanelId;
        public string Title => "Stats";
        public string Icon => "▤";

        public VisualElement CreateContent()
        {
            _fps = ConsoleUi.Label("—", "kc-readout");
            _fpsDetail = ConsoleUi.Label(string.Empty, "kc-dim", "kc-small");
            _graph = new FrameGraph(_history);
            var root = ConsoleUi.Stack(
                ConsoleUi.Row(_fps, ConsoleUi.Label("fps", "kc-readout__unit"), ConsoleUi.Spacer(), _fpsDetail),
                _graph,
                Line("CPU", out _cpu), Line("GPU", out _gpu),
                Line("Draw Calls", out _drawCalls), Line("SetPass", out _setPass), Line("Triangles", out _triangles),
                Line("Allocated", out _allocated), Line("Reserved", out _reserved), Line("Mono", out _mono),
                ConsoleUi.Label($"{SystemInfo.graphicsDeviceName} · {SystemInfo.graphicsDeviceType}", "kc-dim",
                    "kc-small"));
            root.RegisterCallback<AttachToPanelEvent>(_ => StartRecorders());
            root.RegisterCallback<DetachFromPanelEvent>(_ => StopRecorders());
            root.schedule.Execute(Sample).Every(0);
            return root;
        }

        private static VisualElement Line(string name, out Label value)
        {
            value = ConsoleUi.Label("—", "kc-value");
            return ConsoleUi.Field(name, ConsoleUi.Spacer(), value);
        }

        private void StartRecorders()
        {
            _mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            _renderThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Render Thread", 15);
            _drawCallsRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _setPassRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _trianglesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        }

        private void StopRecorders()
        {
            _mainThread.Dispose();
            _renderThread.Dispose();
            _drawCallsRecorder.Dispose();
            _setPassRecorder.Dispose();
            _trianglesRecorder.Dispose();
        }

        // The graph moves every frame; the numbers change four times a second so they can be read.
        private void Sample()
        {
            var delta = Time.unscaledDeltaTime;
            if (delta <= 0f) return;

            _history[_historyHead] = delta * 1000f;
            _historyHead = (_historyHead + 1) % HistoryLength;
            _historyCount = Mathf.Min(_historyCount + 1, HistoryLength);
            _graph.SetHead(_historyHead, _historyCount);
            FrameTimingManager.CaptureFrameTimings();

            _refreshTimer -= delta;
            if (_refreshTimer > 0f) return;

            _refreshTimer = 0.25f;
            RefreshNumbers();
        }

        private void RefreshNumbers()
        {
            float sum = 0f, worst = 0f;
            for (var index = 0; index < _historyCount; index++)
            {
                sum += _history[index];
                worst = Mathf.Max(worst, _history[index]);
            }

            var average = _historyCount > 0 ? sum / _historyCount : 0f;
            var latest = _history[(_historyHead - 1 + HistoryLength) % HistoryLength];
            _fps.text = latest > 0f ? (1000f / latest).ToString("0", CultureInfo.InvariantCulture) : "—";
            _fpsDetail.text = average > 0f
                ? $"avg {1000f / average:0} · min {1000f / worst:0} · {average:0.0} ms"
                : string.Empty;

            _cpu.text = _mainThread.Valid && _mainThread.Count > 0
                ? $"{Average(_mainThread) * NanoToMilli:0.0} ms  render {Average(_renderThread) * NanoToMilli:0.0} ms"
                : "—";
            _gpu.text = FrameTimingManager.GetLatestTimings(1, _timings) > 0 && _timings[0].gpuFrameTime > 0
                ? $"{_timings[0].gpuFrameTime:0.0} ms"
                : "—";
            _drawCalls.text = Count(_drawCallsRecorder);
            _setPass.text = Count(_setPassRecorder);
            _triangles.text = Count(_trianglesRecorder);
            _allocated.text = Megabytes(Profiler.GetTotalAllocatedMemoryLong());
            _reserved.text = Megabytes(Profiler.GetTotalReservedMemoryLong());
            _mono.text = Megabytes(Profiler.GetMonoUsedSizeLong());
        }

        private static double Average(ProfilerRecorder recorder)
        {
            if (!recorder.Valid || recorder.Count == 0) return 0;

            double sum = 0;
            for (var index = 0; index < recorder.Count; index++) sum += recorder.GetSample(index).Value;
            return sum / recorder.Count;
        }

        private static string Count(ProfilerRecorder recorder)
        {
            if (!recorder.Valid || recorder.Count == 0) return "—";

            var value = recorder.LastValue;
            return value >= 1_000_000 ? $"{value / 1_000_000.0:0.0}M"
                : value >= 10_000 ? $"{value / 1000.0:0}k"
                : value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Megabytes(long bytes) =>
            bytes > 0 ? $"{bytes / MegaByte:0} MB" : "—";
    }
}
