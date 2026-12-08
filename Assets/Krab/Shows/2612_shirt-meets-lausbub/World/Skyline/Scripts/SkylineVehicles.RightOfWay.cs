using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Skyline
{
    // Right of way: whether a car may enter the next crossing (signal, room ahead, cross and oncoming traffic).
    public sealed partial class SkylineVehicles
    {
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
    }
}
