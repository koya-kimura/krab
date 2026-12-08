using System;
using System.Collections.Generic;
using System.Linq;
using Krab.ShapeSynth.Core.Definitions;
using Krab.ShapeSynth.Core.Voices;

namespace Krab.ShapeSynth.Core.Presets
{
    // Validation: the checks a document and its Values pass before they compile.
    public static partial class PresetCompiler
    {
        internal static void ValidateDocument(PresetDocument document)
        {
            if (document == null) throw new ArgumentNullException(nameof(document));
            if (document.SchemaVersion != PresetDocument.CurrentSchemaVersion)
                throw new ArgumentException($"Unsupported preset schema version {document.SchemaVersion}.");

            PresetDocument.RequireId(document.Id);
            if (string.IsNullOrWhiteSpace(document.Name)) throw new ArgumentException("Preset name is required.");

            if (document.Values == null || document.LocalValues == null)
                throw new ArgumentException("Invalid Value list.");

            var ids = ValidateValues(document.AllValues().ToList());
            if (document.RootGroup == null || document.RootGroup.Kind != PresetNodeKind.Group)
                throw new ArgumentException("Root Group is required.");

            ValidateNode(document.RootGroup, ids, new HashSet<string>(StringComparer.Ordinal), 0);
            if (document.Nodes().Sum(node => (long)node.Layout.GetCopyCount()) > PresetLayout.MaxTotalCopies)
                throw new ArgumentException($"A preset can draw at most {PresetLayout.MaxTotalCopies} Shapes.");
        }

        /// <summary>
        /// Checks a Value list (the shared library, or it with a preset's local Values) and returns its IDs.
        /// </summary>
        public static HashSet<string> ValidateValues(IReadOnlyList<PresetValue> values)
        {
            if (values == null || values.Count > 2000) throw new ArgumentException("Invalid Value list.");

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var componentCount = 0;
            foreach (var value in values)
            {
                if (value == null) throw new ArgumentException("Null Value.");

                PresetDocument.RequireId(value.Id);
                if (!ids.Add(value.Id)) throw new ArgumentException("Duplicate Value ID: " + value.Id);
                if (string.IsNullOrWhiteSpace(value.Name)) throw new ArgumentException("Value name is required.");
                if (value.Components == null) throw new ArgumentException("Null Value components.");

                foreach (var component in value.Components)
                {
                    if (component == null) throw new ArgumentException("Null Value component.");

                    VoiceTime.RequireFinite(component.Weight, "Component Weight");
                    Slot(component);
                }

                componentCount += value.Components.Count;
                if (componentCount > 2000) throw new ArgumentException("Values can have at most 2000 components.");
            }

            return ids;
        }

        private static void ValidateNode(PresetNode node, HashSet<string> modulators, HashSet<string> nodes, int depth)
        {
            if (node == null || depth > PresetDocument.MaxDepth || nodes.Count >= 2000)
                throw new ArgumentException($"Invalid hierarchy (maximum {PresetDocument.MaxDepth} levels / 2000 Nodes).");

            PresetDocument.RequireId(node.Id);
            if (!nodes.Add(node.Id))
                throw new ArgumentException("Duplicate Node ID or hierarchy cycle: " + node.Id);
            if (string.IsNullOrWhiteSpace(node.Name)) throw new ArgumentException("Node name is required.");
            if (!Enum.IsDefined(typeof(PresetNodeKind), node.Kind)) throw new ArgumentException("Unknown Node type.");
            if (node.Children == null || (node.Kind != PresetNodeKind.Group && node.Children.Count != 0))
                throw new ArgumentException("Only Groups can contain children.");

            if (node.Layout == null) throw new ArgumentException("Null Layout.");
            if (!Enum.IsDefined(typeof(PresetLayoutKind), node.Layout.Kind))
                throw new ArgumentException("Unknown Layout kind.");
            if (node.Kind == PresetNodeKind.Group && node.Layout.Kind != PresetLayoutKind.None)
                throw new ArgumentException("Layout is set on Shapes, not Groups.");
            if (!Enum.IsDefined(typeof(PresetAnchor), node.Anchor)) throw new ArgumentException("Unknown Anchor.");
            if (node.Kind == PresetNodeKind.Group && node.Anchor != PresetAnchor.Center)
                throw new ArgumentException("Anchor is set on Shapes, not Groups.");

            PresetLayout.RequireCount(node.Layout.Count);
            PresetLayout.RequireColumns(node.Layout.Columns);
            VoiceTime.RequireFinite(node.Layout.StartAngle, "Layout Start Angle");
            VoiceTime.RequireFinite(node.Layout.Delay, "Layout Delay");
            if (node.Layout.Delay < 0) throw new ArgumentOutOfRangeException("Layout Delay", "Delay cannot be negative.");
            if (!Enum.IsDefined(typeof(PresetDelayOrder), node.Layout.DelayOrder))
                throw new ArgumentException("Unknown Delay order.");
            foreach (var parameter in node.Parameters())
            {
                if (parameter == null || parameter.Bindings == null)
                    throw new ArgumentException("Null Parameter or Bindings.");
                if (parameter.Bindings.Count > 1)
                    throw new ArgumentException("A Parameter can bind at most one Value.");

                new ReferenceDefinition(parameter.Reference, parameter.Multiplier, parameter.AbsoluteValue);
                VoiceTime.RequireFinite(parameter.Base, "Parameter Base");
                VoiceTime.RequireFinite(parameter.Random, "Parameter Random");
                if (parameter.RandomSteps < 0 || parameter.RandomSteps > RandomRange.MaxSteps)
                    throw new ArgumentException($"Random Steps must be 0–{RandomRange.MaxSteps}.");
                if (!Enum.IsDefined(typeof(PresetFlip), parameter.Flip)) throw new ArgumentException("Unknown Flip.");
                foreach (var binding in parameter.Bindings)
                {
                    if (binding == null || !modulators.Contains(binding.ValueId ?? ""))
                        throw new ArgumentException("Binding refers to an unknown Value ID.");

                    VoiceTime.RequireFinite(binding.Depth, "Binding Depth");
                }
            }

            VoiceTime.RequireFinite(node.FillAlpha, "Fill Alpha");
            VoiceTime.RequireFinite(node.StrokeAlpha, "Stroke Alpha");
            Style(node);
            if (node.Vertices == null || node.Vertices.Count > 2000
                || (node.Kind == PresetNodeKind.Polygon && node.Vertices.Count < 3))
            {
                throw new ArgumentException("Polygon requires 3–2000 vertices.");
            }

            foreach (var point in node.Vertices)
            {
                if (point == null) throw new ArgumentException("Null vertex.");

                VoiceTime.RequireFinite(point.X, "Vertex X");
                VoiceTime.RequireFinite(point.Y, "Vertex Y");
            }

            foreach (var child in node.Children)
            {
                ValidateNode(child, modulators, nodes, depth + 1);
            }
        }
    }
}
