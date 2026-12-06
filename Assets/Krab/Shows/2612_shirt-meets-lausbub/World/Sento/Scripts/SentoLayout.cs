using System.Collections.Generic;
using System.Runtime.InteropServices;
using Krab.Shows.ShirtMeetsLausbub.World.Skyline;
using UnityEngine;
using Box = Krab.Shows.ShirtMeetsLausbub.World.Skyline.SkylineLayout.Box;
using BoxKind = Krab.Shows.ShirtMeetsLausbub.World.Skyline.SkylineLayout.BoxKind;

namespace Krab.Shows.ShirtMeetsLausbub.World.Sento
{
    /// <summary>
    /// A bathhouse as boxes: a square room walled on all four sides under a ceiling, with a raised steam vent (open
    /// sides, like high windows) over the bath, a stepped hip roof, a chimney and an entrance canopy; one big bath
    /// in the middle and washing places (a shelf with a bucket on it, a mirror, a tap and a stool each) lined up
    /// along every wall, facing the bath. The buckets come out as pieces and the mirrors as places for their own
    /// fogged glass. The floor leaves the bath's opening free, for the sea below later. Meters; the room is
    /// centered on the origin.
    /// </summary>
    public static class SentoLayout
    {
        public const float Size = 12f;
        public const float WallHeight = 3.6f;

        private const float FloorThickness = 0.3f;

        // The sky draws the ground plane at y = 0 with depth; a floor exactly there flickers against it (z-fighting).
        private const float FloorTop = 0.04f;
        private const float WallThickness = 0.3f;
        private const float RimHeight = 0.6f;
        private const float RimThickness = 0.25f;
        private const int PlacesPerWall = 8;
        private const float PlaceSpacing = 1.1f;
        private const float LoopHalf = 3.8f;
        private const float CeilingHeight = 5.4f;
        private const float CeilingThickness = 0.3f;
        private const float VentHalf = 3.3f;
        private const float VentHeight = 1.6f;
        private const float RoofStep = 0.32f;
        private const float RoofStepIn = 0.55f;
        private const float Eaves = 0.9f;
        private const float RoofTint = 0.72f;

        /// <summary>The chimney's base (x, z), out at the back corner of the yard.</summary>
        public static readonly Vector2 Chimney = new(-9.5f, -9.5f);

        /// <summary>How far the bathhouse and its yard reach from the origin (the city keeps clear of it).</summary>
        public const float Reach = 12f;

        /// <summary>The bath in the middle, inside its rim (x, z).</summary>
        public static readonly Rect Bath = new(-2.5f, -2.5f, 5f, 5f);

        public static List<Box> Build(List<SkylinePiece> pieces, List<MirrorPlace> mirrors)
        {
            pieces.Clear();
            mirrors.Clear();
            var boxes = new List<Box>();
            var half = Size * 0.5f;
            AddFloor(boxes, half);

            var outer = half + WallThickness;
            Add(boxes, Rect.MinMaxRect(-outer, half, outer, outer), 0f, CeilingHeight, BoxKind.Building);
            Add(boxes, Rect.MinMaxRect(-outer, -outer, outer, -half), 0f, CeilingHeight, BoxKind.Building);
            Add(boxes, Rect.MinMaxRect(-outer, -half, -half, half), 0f, CeilingHeight, BoxKind.Building);
            Add(boxes, Rect.MinMaxRect(half, -half, outer, half), 0f, CeilingHeight, BoxKind.Building);
            AddRoof(boxes, outer);
            AddChimney(boxes);
            AddEntrance(boxes, outer);

            AddRim(boxes, Bath);

            // Along all four walls, each place facing into the room.
            for (var i = 0; i < PlacesPerWall; i++)
            {
                var along = (i - (PlacesPerWall - 1) * 0.5f) * PlaceSpacing;
                foreach (var (wall, inward) in new[]
                         {
                             (new Vector2(along, half), Vector2.down), (new Vector2(along, -half), Vector2.up),
                             (new Vector2(-half, along), Vector2.right), (new Vector2(half, along), Vector2.left)
                         })
                    AddWashingPlace(boxes, pieces, mirrors, wall, inward);
            }

            return boxes;
        }

        /// <summary>A square loop at walking height around the bath (x, z), for the dollies.</summary>
        public static Vector2[] Loop()
        {
            return new[]
            {
                new Vector2(-LoopHalf, -LoopHalf), new Vector2(LoopHalf, -LoopHalf), new Vector2(LoopHalf, LoopHalf),
                new Vector2(-LoopHalf, LoopHalf)
            };
        }

        // The ceiling around the vent's opening, the vent (corner posts, mullions, a lid) and the stepped hip roof:
        // rings that step in toward the vent, then a smaller stepped roof on the vent.
        private static void AddRoof(List<Box> boxes, float outer)
        {
            var top = CeilingHeight + CeilingThickness;
            AddRing(boxes, outer, VentHalf, CeilingHeight, top, BoxKind.Building, 1f);

            var ventTop = top + VentHeight;
            const float post = 0.3f;
            foreach (var sx in new[] { -1f, 1f })
            {
                foreach (var sz in new[] { -1f, 1f })
                {
                    var corner = new Vector2(sx * (VentHalf - post * 0.5f), sz * (VentHalf - post * 0.5f));
                    Add(boxes, new Rect(corner - Vector2.one * post * 0.5f, Vector2.one * post), top, ventTop,
                        BoxKind.Building);
                }
            }

            // Thin mullions, so the open sides read as windows.
            for (var i = 1; i < 4; i++)
            {
                var along = -VentHalf + VentHalf * 2f * i / 4f;
                foreach (var side in new[] { -1f, 1f })
                {
                    var across = side * (VentHalf - 0.06f);
                    Add(boxes, new Rect(along - 0.05f, across - 0.05f, 0.1f, 0.1f), top, ventTop, BoxKind.Detail);
                    Add(boxes, new Rect(across - 0.05f, along - 0.05f, 0.1f, 0.1f), top, ventTop, BoxKind.Detail);
                }
            }

            AddSteppedRoof(boxes, outer + Eaves, VentHalf, top);
            AddSteppedRoof(boxes, VentHalf + Eaves * 0.6f, 0f, ventTop);
        }

        // Rings of roof, each one step higher and further in, down to the inner half (0: up to a ridge).
        private static void AddSteppedRoof(List<Box> boxes, float outerHalf, float innerHalf, float bottom)
        {
            var half = outerHalf;
            var level = bottom;
            while (half > innerHalf + 0.05f && half > 0.3f)
            {
                var inner = Mathf.Max(innerHalf, half - RoofStepIn);
                if (innerHalf <= 0f && half - RoofStepIn <= 0.3f) inner = 0f;
                AddRing(boxes, half, inner, level, level + RoofStep, BoxKind.Building, RoofTint);
                half -= RoofStepIn;
                level += RoofStep;
            }
        }

        // A square ring (outer half, inner half) from bottom to top; inner 0 makes a solid slab.
        private static void AddRing(List<Box> boxes, float outerHalf, float innerHalf, float bottom, float top,
            BoxKind kind, float tint)
        {
            if (innerHalf <= 0f)
            {
                Add(boxes, Rect.MinMaxRect(-outerHalf, -outerHalf, outerHalf, outerHalf), bottom, top, kind, tint);
                return;
            }

            Add(boxes, Rect.MinMaxRect(-outerHalf, innerHalf, outerHalf, outerHalf), bottom, top, kind, tint);
            Add(boxes, Rect.MinMaxRect(-outerHalf, -outerHalf, outerHalf, -innerHalf), bottom, top, kind, tint);
            Add(boxes, Rect.MinMaxRect(-outerHalf, -innerHalf, -innerHalf, innerHalf), bottom, top, kind, tint);
            Add(boxes, Rect.MinMaxRect(innerHalf, -innerHalf, outerHalf, innerHalf), bottom, top, kind, tint);
        }

        // The tall chimney of a bathhouse boiler: a wide base, a slim shaft with two bands, a lip at the top.
        private static void AddChimney(List<Box> boxes)
        {
            Add(boxes, new Rect(Chimney - Vector2.one * 1.3f, Vector2.one * 2.6f), 0f, 2.2f, BoxKind.Building, 0.9f);
            Add(boxes, new Rect(Chimney - Vector2.one * 0.7f, Vector2.one * 1.4f), 2.2f, 24f, BoxKind.Building);
            foreach (var height in new[] { 12f, 20f })
                Add(boxes, new Rect(Chimney - Vector2.one * 0.8f, Vector2.one * 1.6f), height, height + 0.4f,
                    BoxKind.Detail, 0.8f);

            Add(boxes, new Rect(Chimney - Vector2.one * 0.85f, Vector2.one * 1.7f), 24f, 24.5f, BoxKind.Detail, 0.8f);
        }

        // A canopy over the front door (on +z): a slab on two posts, with a small stepped roof.
        private static void AddEntrance(List<Box> boxes, float outer)
        {
            const float halfWidth = 1.8f;
            const float depth = 1.6f;
            var front = outer + depth;
            foreach (var x in new[] { -halfWidth + 0.15f, halfWidth - 0.15f })
                Add(boxes, new Rect(x - 0.12f, front - 0.24f, 0.24f, 0.24f), 0f, 2.6f, BoxKind.Detail);

            Add(boxes, Rect.MinMaxRect(-halfWidth - 0.3f, outer, halfWidth + 0.3f, front + 0.3f), 2.6f, 2.85f,
                BoxKind.Building, RoofTint);
            Add(boxes, Rect.MinMaxRect(-halfWidth, outer, halfWidth, front), 2.85f, 3.15f, BoxKind.Building, RoofTint);
            Add(boxes, Rect.MinMaxRect(-halfWidth + 0.6f, outer, halfWidth - 0.6f, front - 0.4f), 3.15f, 3.45f,
                BoxKind.Building, RoofTint);
        }

        // The floor around the bath's opening, in four slabs.
        private static void AddFloor(List<Box> boxes, float half)
        {
            var hole = new Rect(Bath.x - RimThickness, Bath.y - RimThickness, Bath.width + RimThickness * 2f,
                Bath.height + RimThickness * 2f);
            AddSlab(boxes, Rect.MinMaxRect(-half, -half, half, hole.yMin));
            AddSlab(boxes, Rect.MinMaxRect(-half, hole.yMax, half, half));
            AddSlab(boxes, Rect.MinMaxRect(-half, hole.yMin, hole.xMin, hole.yMax));
            AddSlab(boxes, Rect.MinMaxRect(hole.xMax, hole.yMin, half, hole.yMax));
        }

        private static void AddSlab(List<Box> boxes, Rect rect)
        {
            if (rect.width > 0.01f && rect.height > 0.01f)
                Add(boxes, rect, -FloorThickness, FloorTop, BoxKind.Sidewalk, 0.97f);
        }

        // Four low walls around the bath, standing on the floor and reaching down to its underside.
        private static void AddRim(List<Box> boxes, Rect bath)
        {
            var t = RimThickness;
            var bottom = -FloorThickness;
            Add(boxes, new Rect(bath.xMin - t, bath.yMin - t, bath.width + t * 2f, t), bottom, RimHeight, BoxKind.Building);
            Add(boxes, new Rect(bath.xMin - t, bath.yMax, bath.width + t * 2f, t), bottom, RimHeight, BoxKind.Building);
            Add(boxes, new Rect(bath.xMin - t, bath.yMin, t, bath.height), bottom, RimHeight, BoxKind.Building);
            Add(boxes, new Rect(bath.xMax, bath.yMin, t, bath.height), bottom, RimHeight, BoxKind.Building);
        }

        // A shelf against the wall with a bucket on it under the tap, a mirror above, and a stool in front.
        // wall: the point on the wall's face; inward: the axis-aligned direction into the room.
        private static void AddWashingPlace(List<Box> boxes, List<SkylinePiece> pieces, List<MirrorPlace> mirrors,
            Vector2 wall, Vector2 inward)
        {
            Add(boxes, Footprint(wall + inward * 0.175f, inward, 0.35f, 0.8f), 0.55f, 0.65f, BoxKind.Detail);
            Add(boxes, Footprint(wall + inward * 0.015f, inward, 0.03f, 0.6f), 1f, 1.8f, BoxKind.Detail, 1.08f);
            Add(boxes, Footprint(wall + inward * 0.1f, inward, 0.1f, 0.1f), 0.88f, 0.98f, BoxKind.Detail, 0.85f);
            Add(boxes, Footprint(wall + inward * 0.75f, inward, 0.34f, 0.34f), 0f, 0.3f, BoxKind.Detail, 0.95f);

            pieces.Add(SkylinePiece.Clay(wall + inward * 0.2f, 0.65f, 0f, new Vector3(0.3f, 0.18f, 0.3f),
                PieceShape.Tub, 0.92f));

            // The glass just in front of the mirror's box, a little smaller so the box shows as a frame. Its right is
            // the right of someone looking at it from the room, so writing on it reads the right way round.
            var right = new Vector2(inward.y, -inward.x) * -1f;
            var glass = wall + inward * 0.032f;
            mirrors.Add(new MirrorPlace(new Vector3(glass.x, 1.4f, glass.y), new Vector3(right.x, 0f, right.y) * 0.28f,
                Vector3.up * 0.38f));
        }

        // A rect centered on a point: depth along the inward direction, width across it.
        private static Rect Footprint(Vector2 center, Vector2 inward, float depth, float width)
        {
            var size = Mathf.Abs(inward.x) > 0.5f ? new Vector2(depth, width) : new Vector2(width, depth);
            return new Rect(center - size * 0.5f, size);
        }

        private static void Add(List<Box> boxes, Rect rect, float bottom, float top, BoxKind kind, float tint = 1f)
        {
            boxes.Add(Box.Flat(rect, top, bottom, kind, tint));
        }

        /// <summary>A mirror's glass for the GPU: its center, and half its width and height as vectors along it.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct MirrorPlace
        {
            public const int Stride = 36;

            public readonly Vector3 Center;
            public readonly Vector3 Right;
            public readonly Vector3 Up;

            public MirrorPlace(Vector3 center, Vector3 right, Vector3 up)
            {
                Center = center;
                Right = right;
                Up = up;
            }
        }
    }
}
