using System.Collections.Generic;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Skyline
{
    /// <summary>
    /// The street grid as a road network: an intersection wherever a street running north–south (an "x line", at a
    /// fixed x) crosses one running east–west (a "z line"), lanes on each side of the center line, and the stop lines
    /// in front of each intersection. Traffic drives on the right. Positions are on the ground (x, z).
    /// </summary>
    public sealed class SkylineStreets
    {
        public const int North = 0;
        public const int East = 1;
        public const int South = 2;
        public const int West = 3;

        private const float LaneWidth = 4.5f;
        private const int MaxLanes = 3;
        private const float StopLineGap = 1.5f;

        // North, east, south, west as (x, z); the right of each is the next one.
        private static readonly Vector2[] Directions =
        {
            new(0f, 1f), new(1f, 0f), new(0f, -1f), new(-1f, 0f)
        };

        private readonly List<(float center, float width)> _xLines;
        private readonly List<(float center, float width)> _zLines;
        private readonly bool[] _nodes;
        private readonly float _hole;

        /// <param name="xLines">Streets running north–south, west to east.</param>
        /// <param name="zLines">Streets running east–west, south to north.</param>
        /// <param name="reach">Intersections farther than this from the center are left out.</param>
        /// <param name="hole">Streets passing nearer than this to the center (the lake) are left out; 0 for none.</param>
        public SkylineStreets(List<(float center, float width)> xLines, List<(float center, float width)> zLines,
            float reach, float hole = 0f)
        {
            _xLines = xLines;
            _zLines = zLines;
            _hole = hole;
            _nodes = new bool[xLines.Count * zLines.Count];
            for (var node = 0; node < _nodes.Length; node++)
                _nodes[node] = Position(node).magnitude <= reach;
        }

        public int NodeCount => _nodes.Length;

        public bool IsNode(int node) => node >= 0 && node < _nodes.Length && _nodes[node];

        public Vector2 Position(int node) =>
            new(_xLines[node / _zLines.Count].center, _zLines[node % _zLines.Count].center);

        public static Vector2 Direction(int direction) => Directions[direction & 3];

        /// <summary>The right-hand side of a driver going this way.</summary>
        public static Vector2 Right(int direction) => Directions[(direction + 1) & 3];

        /// <summary>Radians from +Z toward +X, the way the pieces turn.</summary>
        public static float Yaw(int direction) => Mathf.Atan2(Direction(direction).x, Direction(direction).y);

        public static int Opposite(int direction) => (direction + 2) & 3;

        /// <summary>The next intersection this way, or -1.</summary>
        public int Neighbor(int node, int direction)
        {
            if (!IsNode(node)) return -1;

            var i = node / _zLines.Count;
            var j = node % _zLines.Count;
            switch (direction & 3)
            {
                case North: j++; break;
                case East: i++; break;
                case South: j--; break;
                default: i--; break;
            }

            if (i < 0 || j < 0 || i >= _xLines.Count || j >= _zLines.Count) return -1;

            var next = i * _zLines.Count + j;
            return IsNode(next) && !CrossesHole(Position(node), Position(next)) ? next : -1;
        }

        // The streets run straight along x or z, so the nearest point to the center is clamped on the segment.
        private bool CrossesHole(Vector2 from, Vector2 to)
        {
            if (_hole <= 0f) return false;

            var nearest = new Vector2(Mathf.Clamp(0f, Mathf.Min(from.x, to.x), Mathf.Max(from.x, to.x)),
                Mathf.Clamp(0f, Mathf.Min(from.y, to.y), Mathf.Max(from.y, to.y)));
            return nearest.magnitude < _hole;
        }

        /// <summary>True where streets cross, so the traffic takes turns.</summary>
        public bool HasSignal(int node)
        {
            var northSouth = Neighbor(node, North) >= 0 || Neighbor(node, South) >= 0;
            var eastWest = Neighbor(node, East) >= 0 || Neighbor(node, West) >= 0;
            return northSouth && eastWest;
        }

        /// <summary>Half the width of the street a car going this way drives along, at this intersection.</summary>
        public float HalfWidth(int node, int direction) => (direction & 1) == 0
            ? _xLines[node / _zLines.Count].width * 0.5f
            : _zLines[node % _zLines.Count].width * 0.5f;

        /// <summary>Half the width of the street crossed at this intersection.</summary>
        public float CrossHalfWidth(int node, int direction) => HalfWidth(node, direction + 1);

        public int Lanes(int node, int direction) =>
            Mathf.Clamp(Mathf.FloorToInt(HalfWidth(node, direction) / LaneWidth), 1, MaxLanes);

        /// <summary>Distance from the lane's center to the center line; lane 0 is the innermost.</summary>
        public float LaneOffset(int node, int direction, int lane)
        {
            var half = HalfWidth(node, direction);
            return (Mathf.Clamp(lane, 0, Lanes(node, direction) - 1) + 0.5f) * half / Lanes(node, direction);
        }

        /// <summary>How far before an intersection's center a car going this way stops.</summary>
        public float StopDistance(int node, int direction) => CrossHalfWidth(node, direction) + StopLineGap;

        /// <summary>Where a lane leaving this intersection starts, just past it.</summary>
        public Vector2 LaneStart(int node, int direction, int lane) =>
            Position(node) + Direction(direction) * StopDistance(node, direction) +
            Right(direction) * LaneOffset(node, direction, lane);

        /// <summary>Where a lane leaving this intersection ends: the stop line at the next one.</summary>
        public Vector2 LaneEnd(int node, int direction, int lane)
        {
            var next = Neighbor(node, direction);
            return Position(next) - Direction(direction) * StopDistance(next, direction) +
                   Right(direction) * LaneOffset(node, direction, lane);
        }

        /// <summary>One number for a lane leaving an intersection.</summary>
        public static int LaneKey(int node, int direction, int lane) => (node * 4 + direction) * MaxLanes + lane;
    }
}
