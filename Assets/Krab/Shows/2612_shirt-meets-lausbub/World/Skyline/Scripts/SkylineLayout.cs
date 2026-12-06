using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using Random = System.Random;

namespace Krab.Shows.ShirtMeetsLausbub.World.Skyline
{
    /// <summary>
    /// Lays out a city of boxes: a street grid with wider avenues, blocks split into lots, and on each lot a building
    /// whose height falls off from downtown. Tall buildings follow a small grammar: a podium, a shaft with setbacks,
    /// vertical ribs, a stepped crown, a rooftop box and antennas.
    /// </summary>
    public static class SkylineLayout
    {
        private const float SidewalkHeight = 0.2f;
        private const float MinLot = 8f;

        /// <summary>
        /// Lays out the city. Block (0, 0) sits on the origin; with <c>ClearHalf</c> above 0 its middle is kept empty
        /// (no buildings, a hole in the sidewalk) for the bathhouse. <paramref name="chunks"/> gets one entry per block:
        /// its boxes are contiguous, so a block can be culled as a whole.
        /// </summary>
        public static List<Box> Build(Settings settings, List<Rect> blocks, List<Chunk> chunks)
        {
            var random = new Random(settings.Seed);
            var boxes = new List<Box>();
            blocks.Clear();
            chunks.Clear();
            var building = 0;
            var clear = new Rect(-settings.ClearHalf, -settings.ClearHalf, settings.ClearHalf * 2f,
                settings.ClearHalf * 2f);

            var pitch = settings.Block + settings.Street;
            var count = Mathf.CeilToInt(settings.Radius / pitch);
            for (var i = -count; i < count; i++)
            {
                for (var j = -count; j < count; j++)
                {
                    var block = BlockRect(i, j, settings);
                    if (block.center.magnitude > settings.Radius) continue;

                    blocks.Add(block);
                    var start = boxes.Count;
                    var clearing = settings.ClearHalf > 0f && block.Overlaps(clear);
                    if (clearing) AddSidewalkAround(block, clear, boxes);
                    else boxes.Add(Box.Flat(block, SidewalkHeight, 0f, BoxKind.Sidewalk));

                    var lots = new List<Rect>();
                    // Near the middle (the old town around the bathhouse) the lots are house-sized.
                    var lotSize = Mathf.Lerp(settings.Lot * 0.45f, settings.Lot, Uptown(block.center.magnitude, settings));
                    Split(Inset(block, 1.5f), random, lots, lotSize);
                    foreach (var lot in lots)
                    {
                        building++;
                        if (clearing && lot.Overlaps(clear)) continue;

                        AddBuilding(lot, settings, random, boxes, building);
                    }

                    chunks.Add(Chunk.Of(block, boxes, start));
                }
            }

            return boxes;
        }

        // 0 in the old town (within LowRadius of the origin), 1 from three times that on; 1 everywhere without one.
        private static float Uptown(float distance, Settings settings)
        {
            if (settings.LowRadius <= 0f) return 1f;

            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(settings.LowRadius, settings.LowRadius * 3f, distance));
        }

        // Every few blocks a street is an avenue, wider than the rest.
        private static Rect BlockRect(int i, int j, Settings settings)
        {
            var pitch = settings.Block + settings.Street;
            float Edge(int k) => k * pitch + Mathf.FloorToInt(k / (float)settings.AvenueEvery) *
                (settings.Avenue - settings.Street);

            // Shifted half a block so block (0, 0) is centered on the origin rather than a crossing.
            var x = Edge(i) - settings.Block * 0.5f;
            var z = Edge(j) - settings.Block * 0.5f;
            return new Rect(x, z, settings.Block, settings.Block);
        }

        // The sidewalk of the middle block as four strips around the clearing, so the bath stays open below.
        private static void AddSidewalkAround(Rect block, Rect clear, List<Box> boxes)
        {
            var hole = Rect.MinMaxRect(Mathf.Max(block.xMin, clear.xMin), Mathf.Max(block.yMin, clear.yMin),
                Mathf.Min(block.xMax, clear.xMax), Mathf.Min(block.yMax, clear.yMax));
            var strips = new[]
            {
                Rect.MinMaxRect(block.xMin, block.yMin, block.xMax, hole.yMin),
                Rect.MinMaxRect(block.xMin, hole.yMax, block.xMax, block.yMax),
                Rect.MinMaxRect(block.xMin, hole.yMin, hole.xMin, hole.yMax),
                Rect.MinMaxRect(hole.xMax, hole.yMin, block.xMax, hole.yMax)
            };
            foreach (var strip in strips)
            {
                if (strip.width > 0.01f && strip.height > 0.01f)
                    boxes.Add(Box.Flat(strip, SidewalkHeight, 0f, BoxKind.Sidewalk));
            }
        }

        private static Rect Inset(Rect rect, float inset)
        {
            return new Rect(rect.x + inset, rect.y + inset, Mathf.Max(1f, rect.width - inset * 2f),
                Mathf.Max(1f, rect.height - inset * 2f));
        }

        // Splits across the longer side until lots are small enough, now and then leaving a bigger one whole.
        private static void Split(Rect rect, Random random, List<Rect> lots, float lot)
        {
            var longer = Mathf.Max(rect.width, rect.height);
            if (longer < lot * 2f || (longer < lot * 3.5f && random.NextDouble() < 0.3))
            {
                lots.Add(rect);
                return;
            }

            var ratio = 0.35f + (float)random.NextDouble() * 0.3f;
            if (rect.width >= rect.height)
            {
                var a = rect.width * ratio;
                Split(new Rect(rect.x, rect.y, a, rect.height), random, lots, lot);
                Split(new Rect(rect.x + a, rect.y, rect.width - a, rect.height), random, lots, lot);
            }
            else
            {
                var a = rect.height * ratio;
                Split(new Rect(rect.x, rect.y, rect.width, a), random, lots, lot);
                Split(new Rect(rect.x, rect.y + a, rect.width, rect.height - a), random, lots, lot);
            }
        }

        private static void AddBuilding(Rect lot, Settings settings, Random random, List<Box> boxes, int id)
        {
            if (lot.width < MinLot * 0.6f || lot.height < MinLot * 0.6f) return;

            // Downtown rises in the middle; noise keeps neighbours from matching.
            var distance = lot.center.magnitude / Mathf.Max(1f, settings.Radius);
            var downtown = Mathf.Exp(-Mathf.Pow(distance / Mathf.Max(0.05f, settings.Downtown), 2f));
            var variety = Mathf.Pow((float)random.NextDouble(), 1.6f);
            var height = Mathf.Lerp(settings.MinHeight, settings.MaxHeight,
                downtown * (0.25f + 0.75f * variety)) * (0.7f + 0.3f * downtown);
            // The old town: low houses near the middle, rising to the towers further out.
            var house = Mathf.Lerp(settings.MinHeight, settings.MinHeight * 2f, (float)random.NextDouble());
            height = Mathf.Lerp(house, height, Uptown(lot.center.magnitude, settings));
            var tint = 0.94f + (float)random.NextDouble() * 0.08f;
            var footprint = Inset(lot, 0.5f + (float)random.NextDouble() * 1.5f);
            var y = SidewalkHeight;

            if (height < 25f)
            {
                AddLowRise(footprint, height, tint, id, random, boxes, y);
                return;
            }

            // Podium over the whole lot, then the shaft set back from it.
            var podium = Mathf.Min(height * 0.25f, 6f + (float)random.NextDouble() * 12f);
            boxes.Add(Box.Flat(footprint, y + podium, y, BoxKind.Building, tint, id));
            y += podium;

            var shaft = Shrink(footprint, 0.62f + (float)random.NextDouble() * 0.3f, random);
            var tiers = 1 + random.Next(0, height > 90f ? 4 : 2);
            var remaining = height - podium;
            for (var tier = 0; tier < tiers; tier++)
            {
                var share = tier == tiers - 1 ? 1f : 0.45f + (float)random.NextDouble() * 0.25f;
                var tierHeight = remaining * share;
                boxes.Add(Box.Flat(shaft, y + tierHeight, y, BoxKind.Building, tint, id));
                if (tier == 0 && random.NextDouble() < 0.55) AddRibs(shaft, y, tierHeight, tint, id, random, boxes);

                y += tierHeight;
                remaining -= tierHeight;
                if (remaining <= 1f) break;

                shaft = Shrink(shaft, 0.72f + (float)random.NextDouble() * 0.18f, random);
            }

            AddCrown(shaft, y, height, tint, id, random, boxes);
        }

        // One to three boxes that fill most of the lot, like the low blocks between the towers.
        private static void AddLowRise(Rect footprint, float height, float tint, int id, Random random,
            List<Box> boxes, float y)
        {
            var top = y + Mathf.Max(3f, height);
            boxes.Add(Box.Flat(footprint, top, y, BoxKind.Building, tint, id));
            if (random.NextDouble() < 0.5)
                boxes.Add(Box.Flat(Shrink(footprint, 0.5f + (float)random.NextDouble() * 0.3f, random),
                    top + 1.5f + (float)random.NextDouble() * 5f, top, BoxKind.Building, tint, id));

            if (random.NextDouble() < 0.4)
                boxes.Add(Box.Flat(Shrink(footprint, 0.2f, random), top + 1.2f, top, BoxKind.Detail, tint, id));
        }

        // Thin vertical fins standing out of the shaft's faces.
        private static void AddRibs(Rect shaft, float y, float height, float tint, int id, Random random,
            List<Box> boxes)
        {
            var spacing = 2.5f + (float)random.NextDouble() * 3f;
            var depth = 0.35f + (float)random.NextDouble() * 0.4f;
            var width = 0.5f + (float)random.NextDouble() * 0.6f;
            for (var x = shaft.xMin + spacing * 0.5f; x < shaft.xMax; x += spacing)
            {
                boxes.Add(new Box(new Vector3(x, y + height * 0.5f, shaft.yMin - depth * 0.5f),
                    new Vector3(width, height, depth), BoxKind.Detail, tint, id));
                boxes.Add(new Box(new Vector3(x, y + height * 0.5f, shaft.yMax + depth * 0.5f),
                    new Vector3(width, height, depth), BoxKind.Detail, tint, id));
            }

            for (var z = shaft.yMin + spacing * 0.5f; z < shaft.yMax; z += spacing)
            {
                boxes.Add(new Box(new Vector3(shaft.xMin - depth * 0.5f, y + height * 0.5f, z),
                    new Vector3(depth, height, width), BoxKind.Detail, tint, id));
                boxes.Add(new Box(new Vector3(shaft.xMax + depth * 0.5f, y + height * 0.5f, z),
                    new Vector3(depth, height, width), BoxKind.Detail, tint, id));
            }
        }

        // A stepped top, a rooftop box, and on the tallest, a pair of antennas.
        private static void AddCrown(Rect top, float y, float height, float tint, int id, Random random,
            List<Box> boxes)
        {
            if (random.NextDouble() < 0.35)
            {
                var steps = 2 + random.Next(0, 3);
                for (var i = 0; i < steps; i++)
                {
                    top = Shrink(top, 0.78f, random, false);
                    var step = 2f + height * 0.015f;
                    boxes.Add(Box.Flat(top, y + step, y, BoxKind.Building, tint, id));
                    y += step;
                }
            }

            if (random.NextDouble() < 0.7)
                boxes.Add(Box.Flat(Shrink(top, 0.4f + (float)random.NextDouble() * 0.2f, random), y + 3f, y,
                    BoxKind.Detail, tint, id));

            if (height > 150f && random.NextDouble() < 0.5)
            {
                var antenna = 15f + (float)random.NextDouble() * height * 0.25f;
                var offset = Mathf.Min(top.width, top.height) * 0.2f;
                foreach (var side in new[] { -1f, 1f })
                    boxes.Add(new Box(new Vector3(top.center.x + side * offset, y + antenna * 0.5f, top.center.y),
                        new Vector3(0.6f, antenna, 0.6f), BoxKind.Detail, tint, id));
            }
        }

        // Shrinks toward a point near the middle, so setbacks are not always centred.
        private static Rect Shrink(Rect rect, float scale, Random random, bool shift = true)
        {
            var size = rect.size * scale;
            var slack = rect.size - size;
            var t = shift ? new Vector2((float)random.NextDouble(), (float)random.NextDouble()) : Vector2.one * 0.5f;
            var corner = rect.min + Vector2.Scale(slack, Vector2.Lerp(Vector2.one * 0.3f, Vector2.one * 0.7f, t.x));
            return new Rect(corner, size);
        }

        public enum BoxKind
        {
            Sidewalk = 0,
            Building = 1,
            Detail = 2
        }

        public readonly struct Settings
        {
            public Settings(int seed, float radius, float block, float street, float avenue, int avenueEvery, float lot,
                float downtown, float minHeight, float maxHeight, float clearHalf = 0f, float lowRadius = 0f)
            {
                LowRadius = Mathf.Max(0f, lowRadius);
                ClearHalf = Mathf.Max(0f, clearHalf);
                Seed = seed;
                Radius = radius;
                Block = block;
                Street = street;
                Avenue = avenue;
                AvenueEvery = Math.Max(1, avenueEvery);
                Lot = lot;
                Downtown = downtown;
                MinHeight = minHeight;
                MaxHeight = maxHeight;
            }

            public int Seed { get; }
            public float Radius { get; }
            public float Block { get; }
            public float Street { get; }
            public float Avenue { get; }
            public int AvenueEvery { get; }
            public float Lot { get; }
            public float Downtown { get; }
            public float MinHeight { get; }
            public float MaxHeight { get; }

            /// <summary>Half the side of the empty square kept in the middle of block (0, 0); 0 for none.</summary>
            public float ClearHalf { get; }

            /// <summary>Radius of the old town of low houses in the middle; 0 for none.</summary>
            public float LowRadius { get; }
        }

        /// <summary>One block's contiguous range of boxes and the box around them, for culling.</summary>
        public readonly struct Chunk
        {
            public Chunk(int start, int count, Bounds bounds)
            {
                Start = start;
                Count = count;
                Bounds = bounds;
            }

            public int Start { get; }
            public int Count { get; }
            public Bounds Bounds { get; }

            public static Chunk Of(Rect block, List<Box> boxes, int start)
            {
                var top = SidewalkHeight;
                for (var i = start; i < boxes.Count; i++)
                    top = Mathf.Max(top, boxes[i].Center.y + boxes[i].Size.y * 0.5f);

                var bounds = new Bounds(new Vector3(block.center.x, top * 0.5f, block.center.y),
                    new Vector3(block.width, top, block.height));
                return new Chunk(start, boxes.Count - start, bounds);
            }
        }

        /// <summary>One box for the GPU: center, full size, and x = kind, y = brightness, z = building id.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct Box
        {
            public readonly Vector3 Center;
            public readonly Vector3 Size;
            public readonly Vector3 Options;

            public Box(Vector3 center, Vector3 size, BoxKind kind, float tint = 1f, int building = 0)
            {
                Center = center;
                Size = size;
                Options = new Vector3((float)kind, tint, building);
            }

            /// <summary>A box over a ground rectangle (x, z) from bottom to top.</summary>
            public static Box Flat(Rect rect, float top, float bottom, BoxKind kind, float tint = 1f, int building = 0)
            {
                return new Box(new Vector3(rect.center.x, (top + bottom) * 0.5f, rect.center.y),
                    new Vector3(rect.width, Mathf.Max(0.05f, top - bottom), rect.height), kind, tint, building);
            }

            public const int Stride = 36;
        }
    }
}
