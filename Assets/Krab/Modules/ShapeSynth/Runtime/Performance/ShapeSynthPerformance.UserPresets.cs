using System;
using System.Collections.Generic;
using System.Linq;
using Krab.ShapeSynth.Core.Presets;
using Krab.ShapeSynth.Core.Voices;
using Krab.ShapeSynth.Unity.Persistence;
using UnityEngine;

namespace Krab.ShapeSynth.Performance
{
    public sealed partial class ShapeSynthPerformance
    {
        private const double RefreshIntervalSeconds = 1;
        private const string UngroupedTab = "Ungrouped";

        private static readonly Color ErrorColor = new(1f, 0.45f, 0.4f);

        private PresetRepository _presetRepository;
        private IReadOnlyList<PresetDocument> _userPresets = Array.Empty<PresetDocument>();
        private string _filesSignature;
        private string _rowsSignature;
        private string _error;
        private int _userPresetRevision;
        private int _seed = 1234;
        private double _nextRefreshCheck;

        // The tab to show again after the list is rebuilt; tabs are rebuilt when presets or names change.

        public PresetRepository UserPresetRepository => _presetRepository ??= new PresetRepository();

        public string Error => _error;

        /// <summary>Lists the saved presets by name; unreadable files are reported on the error line.</summary>
        public void RefreshUserPresets()
        {
            _filesSignature = FilesSignature();
            try
            {
                _userPresets = UserPresetRepository.List(out var errors)
                    .OrderBy(document => document.Name, StringComparer.Ordinal)
                    .ThenBy(document => document.Id, StringComparer.Ordinal)
                    .ToList();
                _error = errors.Count == 0 ? null : string.Join("; ", errors);
            }
            catch (Exception exception)
            {
                _error = exception.Message;
            }

            // Rows hold MIDI binding windows, so rebuild them only when presets or their names change, not on
            // every save of a preset's contents.
            var rows = string.Join("\n", _userPresets.Select(document => document.Id + "\t" + document.Name));
            if (rows == _rowsSignature) return;

            _rowsSignature = rows;
            _userPresetRevision++;
            SyncMidiTriggers();
        }

        public VoiceInstance TriggerUserPreset(string id)
        {
            var voice = SpawnUserPreset(id);
            if (voice != null) RecordLoopNote(LoopNote.Trigger(id));
            return voice;
        }

        private VoiceInstance SpawnUserPreset(string id, bool autoRelease = true)
        {
            try
            {
                // Reload and compile at Trigger, so the Preset Editor's saved edits apply only to a new Voice.
                var document = UserPresetRepository.Load(id);
                var target = PresetCompiler.Compile(document, autoRelease);
                LastVoice = _controller.Spawn(target, _bpm.CurrentBpm, _seed);
                // Each Trigger gets a new seed, so Rand differs from the previous Voice.
                _seed = unchecked(_seed + 1);
                return LastVoice;
            }
            catch (Exception exception)
            {
                _error = "Trigger failed: " + exception.Message;
                return null;
            }
        }

        /// <summary>
        /// Presets are saved from the Preset Editor, possibly in another Scene, so the list follows the folder:
        /// about once a second it compares file names and write times and reloads only when they changed.
        /// </summary>
        private void RefreshWhenFilesChange()
        {
            var now = Time.unscaledTimeAsDouble;
            if (now < _nextRefreshCheck) return;

            _nextRefreshCheck = now + RefreshIntervalSeconds;
            if (FilesSignature() != _filesSignature) RefreshUserPresets();
        }

        private string FilesSignature() => UserPresetRepository.FilesSignature();

        /// <summary>
        /// Presets grouped by the part of the name before "/", sorted by group name with Ungrouped last, then by
        /// title and id.
        /// </summary>
        private List<(string Label, List<(PresetPath Path, PresetDocument Document)> Entries)> GroupUserPresets()
        {
            return _userPresets
                .Select(document => (Path: PresetPath.Parse(document.Name), Document: document))
                .GroupBy(entry => entry.Path.Group)
                .OrderBy(group => group.Key.Length == 0)
                .ThenBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => (Label: group.Key.Length == 0 ? UngroupedTab : group.Key, Entries: group
                    .OrderBy(entry => entry.Path.Title, StringComparer.Ordinal)
                    .ThenBy(entry => entry.Document.Id, StringComparer.Ordinal)
                    .ToList()))
                .ToList();
        }

    }
}
