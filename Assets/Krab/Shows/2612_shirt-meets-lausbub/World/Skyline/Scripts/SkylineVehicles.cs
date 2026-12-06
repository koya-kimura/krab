using System.Collections.Generic;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Skyline
{
    /// <summary>
    /// Cars and buses driving the street grid. Each keeps its lane, follows the one ahead (the intelligent driver
    /// model), and at every crossing goes straight or turns along a curve into the next street. Before a crossing it
    /// waits at the stop line on red, on amber when it can still stop, while the street ahead has no room, while cross
    /// traffic is still in the crossing, and, turning left, while oncoming cars are near. Turns are chosen one
    /// crossing ahead so the car is already in the right lane: right turns from the outer lane, left from the inner.
    /// </summary>
    public sealed class SkylineVehicles
    {
        private const float Acceleration = 2f;
        private const float ComfortBraking = 3f;
        private const float MinGap = 2.5f;
        private const float Headway = 1.2f;
        private const float TurnSpeed = 5.5f;
        private const float BusSpeed = 0.8f;
        private const int TurnSamples = 8;

        private readonly List<Vehicle> _vehicles = new();
        private readonly Dictionary<int, List<Entry>> _lanes = new();
        private readonly Dictionary<int, List<Vehicle>> _crossing = new();
        private readonly Stack<List<Entry>> _freeLanes = new();
        private readonly Stack<List<Vehicle>> _freeCrossings = new();
        private readonly List<int> _segments = new();

        private SkylineStreets _streets;
        private SkylineSignals _signals;
        private System.Random _random;

        public int Count => _vehicles.Count;

        public int Buses { get; private set; }

        public void Reset(SkylineStreets streets, SkylineSignals signals, int seed, int count, float busShare)
        {
            _streets = streets;
            _signals = signals;
            _random = new System.Random(seed);
            _vehicles.Clear();
            Buses = 0;

            _segments.Clear();
            for (var node = 0; node < streets.NodeCount; node++)
            for (var direction = 0; direction < 4; direction++)
                if (streets.Neighbor(node, direction) >= 0) _segments.Add(node * 4 + direction);

            if (_segments.Count == 0) return;

            for (var i = 0; i < count; i++)
            {
                for (var attempt = 0; attempt < 20; attempt++)
                {
                    if (TrySpawn(_random.NextDouble() < busShare)) break;
                }
            }
        }

        public void Step(float deltaTime, float time, float cruise)
        {
            if (_streets == null || deltaTime <= 0f) return;

            CollectLanes();
            foreach (var vehicle in _vehicles)
                Drive(vehicle, deltaTime, time, cruise * (vehicle.Bus ? BusSpeed : 1f));
        }

        /// <summary>Adds a piece for every vehicle, standing on the road with its center behind its front.</summary>
        public void Write(List<SkylinePiece> pieces)
        {
            foreach (var vehicle in _vehicles)
            {
                Vector2 front;
                Vector2 heading;
                if (vehicle.Turning)
                {
                    var t = Mathf.Clamp01(vehicle.TurnS / vehicle.TurnLength);
                    front = Bezier(vehicle.P0, vehicle.P1, vehicle.P2, t);
                    heading = BezierTangent(vehicle.P0, vehicle.P1, vehicle.P2, t);
                }
                else
                {
                    heading = SkylineStreets.Direction(vehicle.Dir);
                    front = _streets.LaneStart(vehicle.From, vehicle.Dir, vehicle.Lane) + heading * vehicle.S;
                }

                heading = heading.sqrMagnitude > 1e-6f ? heading.normalized : SkylineStreets.Direction(vehicle.Dir);
                var center = front - heading * (vehicle.Length * 0.5f);
                pieces.Add(SkylinePiece.Clay(center, 0f, Mathf.Atan2(heading.x, heading.y),
                    new Vector3(vehicle.Width, vehicle.Height, vehicle.Length),
                    vehicle.Bus ? PieceShape.Bus : PieceShape.Car, vehicle.Tint));
            }
        }

        private bool TrySpawn(bool bus)
        {
            var segment = _segments[_random.Next(_segments.Count)];
            var vehicle = new Vehicle(bus, _random) { From = segment / 4, Dir = segment % 4 };
            var end = _streets.Neighbor(vehicle.From, vehicle.Dir);
            vehicle.NextDir = Choose(end, vehicle.Dir);
            vehicle.Lane = LaneFor(vehicle.Dir, vehicle.NextDir, _streets.Lanes(vehicle.From, vehicle.Dir));
            vehicle.SegmentLength = SegmentLength(vehicle);
            if (vehicle.SegmentLength < vehicle.Length + 2f) return false;

            vehicle.S = vehicle.Length + (float)_random.NextDouble() * (vehicle.SegmentLength - vehicle.Length);
            foreach (var other in _vehicles)
            {
                if (other.From != vehicle.From || other.Dir != vehicle.Dir || other.Lane != vehicle.Lane) continue;
                if (Mathf.Abs(other.S - vehicle.S) < Mathf.Max(other.Length, vehicle.Length) + MinGap + 1f)
                    return false;
            }

            Plan(vehicle);
            _vehicles.Add(vehicle);
            if (bus) Buses++;
            return true;
        }

        // Straight more often than turning; a U-turn only at a dead end.
        private int Choose(int node, int arriving)
        {
            var straight = _streets.Neighbor(node, arriving) >= 0 ? 0.55 : 0.0;
            var right = _streets.Neighbor(node, arriving + 1) >= 0 ? 0.25 : 0.0;
            var left = _streets.Neighbor(node, arriving + 3) >= 0 ? 0.2 : 0.0;
            var total = straight + right + left;
            if (total <= 0.0) return SkylineStreets.Opposite(arriving);

            var pick = _random.NextDouble() * total;
            if (pick < straight) return arriving;

            return pick < straight + right ? (arriving + 1) & 3 : (arriving + 3) & 3;
        }

        private int LaneFor(int arriving, int leaving, int lanes)
        {
            if (leaving == ((arriving + 1) & 3)) return lanes - 1;
            if (leaving != arriving) return 0;

            return _random.Next(lanes);
        }

        // Decides the turn after next, and so the lane to take after the next turn.
        private void Plan(Vehicle vehicle)
        {
            var next = End(vehicle);
            var after = _streets.Neighbor(next, vehicle.NextDir);
            vehicle.AfterDir = Choose(after, vehicle.NextDir);
            vehicle.NextLane = LaneFor(vehicle.NextDir, vehicle.AfterDir, _streets.Lanes(next, vehicle.NextDir));
        }

        private int End(Vehicle vehicle) => _streets.Neighbor(vehicle.From, vehicle.Dir);

        private float SegmentLength(Vehicle vehicle) =>
            Vector2.Distance(_streets.LaneStart(vehicle.From, vehicle.Dir, vehicle.Lane),
                _streets.LaneEnd(vehicle.From, vehicle.Dir, vehicle.Lane));

        // Each lane's vehicles by position, turning ones in both the lane they leave and the lane they join.
        private void CollectLanes()
        {
            foreach (var list in _lanes.Values)
            {
                list.Clear();
                _freeLanes.Push(list);
            }

            foreach (var list in _crossing.Values)
            {
                list.Clear();
                _freeCrossings.Push(list);
            }

            _lanes.Clear();
            _crossing.Clear();
            foreach (var vehicle in _vehicles)
            {
                var incoming = SkylineStreets.LaneKey(vehicle.From, vehicle.Dir, vehicle.Lane);
                if (!vehicle.Turning)
                {
                    Lane(incoming).Add(new Entry(vehicle.S, vehicle));
                    continue;
                }

                var node = End(vehicle);
                Lane(incoming).Add(new Entry(vehicle.SegmentLength + vehicle.TurnS, vehicle));
                Lane(SkylineStreets.LaneKey(node, vehicle.NextDir, vehicle.NextLane))
                    .Add(new Entry(vehicle.TurnS - vehicle.TurnLength, vehicle));
                if (!_crossing.TryGetValue(node, out var inside))
                    _crossing[node] = inside = _freeCrossings.Count > 0 ? _freeCrossings.Pop() : new List<Vehicle>();
                inside.Add(vehicle);
            }

            foreach (var list in _lanes.Values)
                list.Sort((a, b) => a.S.CompareTo(b.S));
        }

        private List<Entry> Lane(int key)
        {
            if (_lanes.TryGetValue(key, out var list)) return list;

            list = _freeLanes.Count > 0 ? _freeLanes.Pop() : new List<Entry>();
            _lanes[key] = list;
            return list;
        }

        private void Drive(Vehicle vehicle, float deltaTime, float time, float cruise)
        {
            var key = vehicle.Turning
                ? SkylineStreets.LaneKey(End(vehicle), vehicle.NextDir, vehicle.NextLane)
                : SkylineStreets.LaneKey(vehicle.From, vehicle.Dir, vehicle.Lane);
            var s = vehicle.Turning ? vehicle.TurnS - vehicle.TurnLength : vehicle.S;

            var desired = cruise;
            if (vehicle.Turning && vehicle.NextDir != vehicle.Dir) desired = TurnSpeed;
            else if (!vehicle.Turning && vehicle.NextDir != vehicle.Dir)
                desired = Mathf.Min(desired, Mathf.Sqrt(TurnSpeed * TurnSpeed +
                    2f * ComfortBraking * Mathf.Max(0f, vehicle.SegmentLength - vehicle.S)));

            var gap = float.MaxValue;
            var acceleration = Follow(vehicle.Speed, desired, float.MaxValue, 0f);
            if (_lanes.TryGetValue(key, out var lane))
            {
                foreach (var entry in lane)
                {
                    if (entry.Vehicle == vehicle || entry.S < s) continue;

                    gap = entry.S - entry.Vehicle.Length - s;
                    acceleration = Follow(vehicle.Speed, desired, gap, vehicle.Speed - entry.Vehicle.Speed);
                    break;
                }
            }

            var mayEnter = vehicle.Turning || MayEnter(vehicle, time);
            if (!mayEnter)
            {
                var toLine = Mathf.Max(0.01f, vehicle.SegmentLength - vehicle.S - 0.3f);
                acceleration = Mathf.Min(acceleration, Follow(vehicle.Speed, desired, toLine, vehicle.Speed));
            }

            vehicle.Speed = Mathf.Max(0f, vehicle.Speed + Mathf.Max(acceleration, -9f) * deltaTime);
            var step = vehicle.Speed * deltaTime;
            if (gap < float.MaxValue) step = Mathf.Min(step, Mathf.Max(0f, gap - 1f));

            if (vehicle.Turning)
            {
                vehicle.TurnS += step;
                if (vehicle.TurnS >= vehicle.TurnLength) FinishTurn(vehicle);
                return;
            }

            vehicle.S += step;
            if (vehicle.S < vehicle.SegmentLength) return;

            if (mayEnter)
            {
                StartTurn(vehicle, vehicle.S - vehicle.SegmentLength);
            }
            else
            {
                vehicle.S = vehicle.SegmentLength;
                vehicle.Speed = 0f;
            }
        }

        // The intelligent driver model: speeds up toward the desired speed, keeps a gap that grows with speed.
        private static float Follow(float speed, float desired, float gap, float closing)
        {
            var free = 1f - Mathf.Pow(speed / Mathf.Max(0.1f, desired), 4f);
            if (gap >= float.MaxValue) return Acceleration * free;

            var wanted = MinGap + Mathf.Max(0f,
                speed * Headway + speed * closing / (2f * Mathf.Sqrt(Acceleration * ComfortBraking)));
            var ratio = wanted / Mathf.Max(gap, 0.1f);
            return Acceleration * (free - ratio * ratio);
        }

        private bool MayEnter(Vehicle vehicle, float time)
        {
            var node = End(vehicle);
            switch (_signals.State(node, vehicle.Dir, time))
            {
                case SignalLight.Red:
                    return false;
                case SignalLight.Amber:
                    // Decided once: go if it is already too close to stop comfortably.
                    if (vehicle.Amber == AmberChoice.Undecided)
                    {
                        var stopping = vehicle.Speed * vehicle.Speed / (2f * ComfortBraking * 1.3f) + 0.5f;
                        vehicle.Amber = vehicle.SegmentLength - vehicle.S < stopping ? AmberChoice.Go : AmberChoice.Stop;
                    }

                    if (vehicle.Amber == AmberChoice.Stop) return false;
                    break;
                default:
                    vehicle.Amber = AmberChoice.Undecided;
                    break;
            }

            return HasRoomAhead(vehicle, node) && CrossingIsClear(vehicle, node) && OncomingIsClear(vehicle, node);
        }

        // Room in the street ahead for this car and for those from its own lane already in the crossing.
        private bool HasRoomAhead(Vehicle vehicle, int node)
        {
            if (!_lanes.TryGetValue(SkylineStreets.LaneKey(node, vehicle.NextDir, vehicle.NextLane), out var lane))
                return true;

            var needed = vehicle.Length + MinGap;
            var tail = float.MaxValue;
            foreach (var entry in lane)
            {
                var other = entry.Vehicle;
                var joining = other.Turning && End(other) == node;
                if (joining && other.From == vehicle.From && other.Dir == vehicle.Dir && other.Lane == vehicle.Lane)
                {
                    needed += other.Length + MinGap;
                    continue;
                }

                // Someone else is turning into the same lane: wait until they are through.
                if (joining) return false;

                tail = Mathf.Min(tail, entry.S - other.Length);
            }

            return tail >= needed;
        }

        // Cars from the crossing street that went on amber and are still inside.
        private bool CrossingIsClear(Vehicle vehicle, int node)
        {
            if (!_crossing.TryGetValue(node, out var inside)) return true;

            foreach (var other in inside)
            {
                if (((other.Dir ^ vehicle.Dir) & 1) != 0 && other.TurnS < other.TurnLength * 0.9f) return false;
            }

            return true;
        }

        // Turning left, oncoming cars that go straight or right come first, unless they turn right into another lane
        // of the same street. Of two cars turning left toward each other, the one already turning goes first, then
        // the one heading north or east.
        private bool OncomingIsClear(Vehicle vehicle, int node)
        {
            var turningLeft = vehicle.NextDir == ((vehicle.Dir + 3) & 3) ||
                              vehicle.NextDir == SkylineStreets.Opposite(vehicle.Dir);
            if (!turningLeft) return true;

            var oncoming = SkylineStreets.Opposite(vehicle.Dir);
            var oncomingLeft = (oncoming + 3) & 3;
            var beyond = _streets.Neighbor(node, vehicle.Dir);
            if (beyond < 0) return true;

            for (var laneIndex = 0; laneIndex < _streets.Lanes(beyond, oncoming); laneIndex++)
            {
                if (!_lanes.TryGetValue(SkylineStreets.LaneKey(beyond, oncoming, laneIndex), out var lane)) continue;

                foreach (var entry in lane)
                {
                    var other = entry.Vehicle;
                    // Only cars headed for this crossing, not ones leaving it.
                    if (other.From != beyond || other.Dir != oncoming) continue;

                    // Turning right into the same street, but into another lane: the curves do not meet.
                    if (other.NextDir == vehicle.NextDir && other.NextLane != vehicle.NextLane) continue;

                    var alsoLeft = other.NextDir == oncomingLeft || other.NextDir == vehicle.Dir;
                    if (other.Turning)
                    {
                        if (other.TurnS < other.TurnLength * 0.85f) return false;
                        continue;
                    }

                    var distance = other.SegmentLength - other.S;
                    if (alsoLeft)
                    {
                        if (distance < 3f && vehicle.Dir >= SkylineStreets.South) return false;
                        continue;
                    }

                    // The car at the line, or one still coming; not the ones queued behind another left turner.
                    if (distance < 3f || (other.Speed > 0.5f && distance < Mathf.Max(12f, other.Speed * 4.5f)))
                        return false;
                }
            }

            return true;
        }

        private void StartTurn(Vehicle vehicle, float overshoot)
        {
            var node = End(vehicle);
            var forward = SkylineStreets.Direction(vehicle.Dir);
            vehicle.P0 = _streets.LaneEnd(vehicle.From, vehicle.Dir, vehicle.Lane);
            vehicle.P2 = _streets.LaneStart(node, vehicle.NextDir, vehicle.NextLane);
            if (vehicle.NextDir == vehicle.Dir)
                vehicle.P1 = (vehicle.P0 + vehicle.P2) * 0.5f;
            else if (vehicle.NextDir == SkylineStreets.Opposite(vehicle.Dir))
                vehicle.P1 = (vehicle.P0 + vehicle.P2) * 0.5f + forward * (_streets.HalfWidth(node, vehicle.Dir) * 1.5f);
            else
                vehicle.P1 = vehicle.P0 + forward * Vector2.Dot(vehicle.P2 - vehicle.P0, forward);

            var length = 0f;
            var previous = vehicle.P0;
            for (var i = 1; i <= TurnSamples; i++)
            {
                var point = Bezier(vehicle.P0, vehicle.P1, vehicle.P2, i / (float)TurnSamples);
                length += Vector2.Distance(previous, point);
                previous = point;
            }

            vehicle.TurnLength = Mathf.Max(0.5f, length);
            vehicle.TurnS = overshoot;
            vehicle.Turning = true;
        }

        private void FinishTurn(Vehicle vehicle)
        {
            var overshoot = vehicle.TurnS - vehicle.TurnLength;
            vehicle.From = End(vehicle);
            vehicle.Dir = vehicle.NextDir;
            vehicle.Lane = vehicle.NextLane;
            vehicle.NextDir = vehicle.AfterDir;
            vehicle.SegmentLength = SegmentLength(vehicle);
            vehicle.S = overshoot;
            vehicle.Turning = false;
            vehicle.Amber = AmberChoice.Undecided;
            Plan(vehicle);
        }

        private static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            var u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        private static Vector2 BezierTangent(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            return 2f * (1f - t) * (b - a) + 2f * t * (c - b);
        }

        private enum AmberChoice
        {
            Undecided,
            Go,
            Stop
        }

        private readonly struct Entry
        {
            public Entry(float s, Vehicle vehicle)
            {
                S = s;
                Vehicle = vehicle;
            }

            /// <summary>The front's position along the lane.</summary>
            public float S { get; }

            public Vehicle Vehicle { get; }
        }

        private sealed class Vehicle
        {
            public Vehicle(bool bus, System.Random random)
            {
                Bus = bus;
                Length = bus ? 11f : 4.2f + (float)random.NextDouble() * 0.8f;
                Width = bus ? 2.5f : 1.85f;
                Height = bus ? 3.2f : 1.45f + (float)random.NextDouble() * 0.2f;
                Tint = bus ? 1f : 0.85f + (float)random.NextDouble() * 0.2f;
            }

            public bool Bus { get; }
            public float Length { get; }
            public float Width { get; }
            public float Height { get; }
            public float Tint { get; }

            // The lane it is on: leaving this crossing this way, and where its front is along it.
            public int From;
            public int Dir;
            public int Lane;
            public float S;
            public float SegmentLength;
            public float Speed;

            // The turn at the end of this lane, the lane after it, and the turn after that.
            public int NextDir;
            public int NextLane;
            public int AfterDir;

            // Inside a crossing: a curve from the stop line to the next lane.
            public bool Turning;
            public Vector2 P0;
            public Vector2 P1;
            public Vector2 P2;
            public float TurnLength;
            public float TurnS;

            public AmberChoice Amber;
        }
    }
}
