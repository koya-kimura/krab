using System;
using System.Collections.Generic;
using System.Linq;
using Krab.ShapeSynth.Core.Presets;
using Krab.ShapeSynth.PresetEditor.Drawing;
using Krab.ShapeSynth.Unity.Persistence;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.ShapeSynth.PresetEditor
{
    public sealed partial class ShapeSynthPresetEditor
    {
        private const float GalleryCellWidth = 180;
        private const float GalleryCellHeight = GalleryCellWidth * 9 / 16;


        // Only one page is compiled and drawn at a time, so the cell RenderTexture and the per-frame evaluation
        // stay the size of one page however many presets are saved.
        private const int GalleryPageSize = 24;

        private int _galleryPage;

        private enum GallerySort
        {
            Name,
            Group,
            Rating
        }

        private static readonly string[] GallerySortNames = Enum.GetNames(typeof(GallerySort));

        private GallerySort _gallerySort;
        private Dictionary<string, int> _ratings;
        private int _ratingsRevision;

        // Ratings live in their own file and are saved on each click, apart from presets and Cmd+S.
        private Dictionary<string, int> Ratings => _ratings ??= Repository.LoadRatings();

        private PresetGridRenderer _galleryRenderer;
        private bool _galleryNeedsReload = true;
        private bool _galleryPlaying = true;
        private bool _galleryLoop = true;
        private float _galleryBeat;
        private double _galleryLastVisible = double.NegativeInfinity;
        private string _galleryError;

        private VisualElement BuildGalleryWindow()
        {
            var content = Stack(
                Line(
                    _ui.Toggle("Play", () => _galleryPlaying, value => _galleryPlaying = value),
                    _ui.Toggle("Loop", () => _galleryLoop, value => _galleryLoop = value),
                    _ui.Button("Restart", () => _galleryBeat = 0),
                    _ui.Number("BPM", () => _bpm, value => _bpm = Mathf.Max(0, value)).Grow()),
                _ui.Number("Beat", () => _galleryBeat, value => _galleryBeat = Mathf.Max(0, value)),
                Show(() => _galleryError != null,
                    () => _ui.Label(() => _galleryError ?? string.Empty).Tint(PresetEditorPalette.Error)),
                Line(
                    Choice("Sort", () => (int)_gallerySort, value =>
                    {
                        _gallerySort = (GallerySort)value;
                        SetGalleryPage(0);
                    }, GallerySortNames).Width(200),
                    _ui.Button("◀", () => SetGalleryPage(_galleryPage - 1)),
                    _ui.Label(() => $"Page {GalleryPage() + 1} / {GalleryPageCount()}  ({_savedPresets.Count} presets)"),
                    _ui.Button("▶", () => SetGalleryPage(_galleryPage + 1))),
                // A page is small enough to show whole, so the grid is not put in a scroll view.
                _ui.Dynamic(
                    () => (_savedRevision, GalleryPage(), _gallerySort,
                        _gallerySort == GallerySort.Rating ? _ratingsRevision : 0),
                    BuildGalleryGrid));
            // Drawn only while the window is open and shown; UpdateGallery releases the renderer otherwise.
            _ui.Every(content, () =>
            {
                var width = content.worldBound.width;
                if (!float.IsNaN(width) && width > 0) _galleryLastVisible = Time.unscaledTimeAsDouble;
            });
            return content;
        }

        private PresetDocument[] GalleryPresets()
        {
            IOrderedEnumerable<PresetDocument> sorted = _gallerySort switch
            {
                GallerySort.Group => _savedPresets.OrderBy(p => PresetPath.Parse(p.Name).Group, StringComparer.Ordinal)
                    .ThenBy(p => PresetPath.Parse(p.Name).Title, StringComparer.Ordinal),
                GallerySort.Rating => _savedPresets.OrderByDescending(Rating)
                    .ThenBy(p => PresetPath.Parse(p.Name).Title, StringComparer.Ordinal),
                _ => _savedPresets.OrderBy(p => PresetPath.Parse(p.Name).Title, StringComparer.Ordinal)
            };
            return sorted.ThenBy(p => p.Id, StringComparer.Ordinal)
                .Skip(GalleryPage() * GalleryPageSize).Take(GalleryPageSize).ToArray();
        }

        private int Rating(PresetDocument preset) => Ratings.TryGetValue(preset.Id, out var rating) ? rating : 0;

        /// <summary>Pressing the current rating again clears it.</summary>
        private void SetRating(PresetDocument preset, int rating)
        {
            if (Rating(preset) == rating) Ratings.Remove(preset.Id);
            else Ratings[preset.Id] = rating;

            _ratingsRevision++;
            GuardValues(() => Repository.SaveRatings(Ratings));
        }

        /// <summary>Five ○ buttons; the first n show ● for a rating of n.</summary>
        private VisualElement RatingRow(PresetDocument preset)
        {
            // Margins and padding are removed so the five buttons fit the width of the name button.
            return Line(Enumerable.Range(1, PresetRepository.MaxRating).Select(n =>
                    (VisualElement)Compact(TextButton(() => Rating(preset) >= n ? "●" : "○",
                        () => SetRating(preset, n))).Width(GalleryCellWidth / PresetRepository.MaxRating)).ToArray())
                .Width(GalleryCellWidth);
        }

        private int GalleryPageCount() => Math.Max(1, (_savedPresets.Count + GalleryPageSize - 1) / GalleryPageSize);

        // Clamped on read, so a page past the end after presets are deleted shows the last page.
        private int GalleryPage() => Math.Clamp(_galleryPage, 0, GalleryPageCount() - 1);

        private void SetGalleryPage(int page)
        {
            _galleryPage = Math.Clamp(page, 0, GalleryPageCount() - 1);
            _galleryNeedsReload = true;
        }

        private VisualElement BuildGalleryGrid()
        {
            var presets = GalleryPresets();
            _galleryNeedsReload = true;
            if (presets.Length == 0) return _ui.Label("No saved presets.");

            var rows = (presets.Length + PresetGridRenderer.Columns - 1) / PresetGridRenderer.Columns;
            return Stack(Enumerable.Range(0, rows).Select(row =>
                Line(presets.Skip(row * PresetGridRenderer.Columns)
                    .Take(PresetGridRenderer.Columns)
                    .Select((preset, column) => GalleryCell(preset, row, column, rows)).ToArray())).ToArray());
        }

        private VisualElement GalleryCell(PresetDocument preset, int row, int column, int rows)
        {
            // One texture holds the whole page; each cell shows its part of it.
            var image = new Image
            {
                scaleMode = ScaleMode.StretchToFill,
                uv = new Rect((float)column / PresetGridRenderer.Columns, 1f - (float)(row + 1) / rows,
                    1f / PresetGridRenderer.Columns, 1f / rows)
            }.Width(GalleryCellWidth).Height(GalleryCellHeight);
            _ui.Every(image, () =>
            {
                var texture = _galleryRenderer?.Texture;
                if (image.image != texture) image.image = texture;
            });
            // A fixed cell width: otherwise a short last row stretches its cells and leaves gaps between them.
            // The name button opens this preset's parameters in their own window.
            Button name = null;
            name = TextButton(() => PresetPath.Parse(preset.Name).Title, () => ShowGalleryDetails(preset.Id, name));
            TintWhile(name.Width(GalleryCellWidth), () => preset.Id == _galleryDetailsId ? PresetEditorPalette.Selected : null,
                true);
            return Stack(image, name, RatingRow(preset)).Width(GalleryCellWidth);
        }

        private void UpdateGallery()
        {
            // Window content is updated only while open. Release GPU resources once it stops being displayed.
            if (Time.unscaledTimeAsDouble - _galleryLastVisible > 0.2)
            {
                DisposeGallery();
                return;
            }

            _galleryRenderer ??= new PresetGridRenderer();
            if (_galleryNeedsReload)
            {
                _galleryRenderer.SetPresets(GalleryPresets());
                _galleryNeedsReload = false;
            }

            if (_galleryPlaying)
            {
                _galleryBeat += Time.unscaledDeltaTime * _bpm / 60f;
            }
            _galleryRenderer.Tick(_galleryBeat, _galleryLoop);
            _galleryError = string.IsNullOrEmpty(_galleryRenderer.Error) ? null : _galleryRenderer.Error;
        }

        private void DisposeGallery()
        {
            _galleryRenderer?.Dispose();
            _galleryRenderer = null;
            _galleryNeedsReload = true;
        }
    }
}
