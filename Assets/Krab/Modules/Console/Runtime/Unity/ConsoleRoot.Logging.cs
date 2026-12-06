using System.Collections.Generic;
using Krab.Console.Core.Logging;
using Krab.Console.Unity.Controls;
using UnityEngine;

namespace Krab.Console.Unity
{
    public sealed partial class ConsoleRoot
    {
        public const string LogPanelId = "log";

        private readonly Dictionary<string, Color> _logColors = new()
        {
            ["midi"] = ConsolePalette.Purple,
            ["key"] = ConsolePalette.Blue,
            ["ui"] = ConsolePalette.Teal,
            ["unity"] = ConsolePalette.Dim,
        };

        /// <summary>Shared by every panel; write with Log.Add(source, message).</summary>
        public ConsoleLog Log { get; } = new();

        /// <summary>Colour of a source tag in the log panel.</summary>
        public void SetLogColor(string source, Color color) => _logColors[source] = color;

        private void RegisterLogPanel()
        {
            if (!_logPanel) return;

            Register(new ConsolePanel(LogPanelId, "Log", () => new LogView(Log, ResolveLogColor), "›_"));
        }

        private void FollowUnityLog(bool follow)
        {
            Application.logMessageReceived -= OnUnityLog;
            if (follow && _mirrorUnityLog) Application.logMessageReceived += OnUnityLog;
        }

        private Color? ResolveLogColor(string source) => _logColors.TryGetValue(source, out var color) ? color : null;

        private void OnUnityLog(string message, string stackTrace, LogType type)
        {
            var level = type switch
            {
                LogType.Log => ConsoleLogLevel.Info,
                LogType.Warning => ConsoleLogLevel.Warning,
                _ => ConsoleLogLevel.Error,
            };
            // Only the first line: stack traces and multi-line dumps do not fit a log row.
            var newline = message.IndexOf('\n');
            Log.Add("unity", newline < 0 ? message : message[..newline], level);
        }
    }
}
