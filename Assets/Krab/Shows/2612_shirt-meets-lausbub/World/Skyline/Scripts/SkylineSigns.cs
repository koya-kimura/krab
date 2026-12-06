using System.Collections.Generic;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Skyline
{
    /// <summary>
    /// The street furniture, built once per layout as clay pieces: a traffic light at the near right corner of every
    /// approach to a crossing (a pole, an arm over the lanes, a housing with three round lamps facing the drivers),
    /// street-name blades on some corners, round signs along the curbs, and on the avenues now and then a gantry
    /// with a direction board over the lanes. The lamps are kept apart so they can light up with the signals.
    /// </summary>
    public static class SkylineSigns
    {
        private const float SidewalkTop = 0.2f;
        private const float PoleTint = 0.9f;
        private const float HousingTint = 0.45f;
        private const float BoardTint = 0.82f;

        private const float SignalPoleHeight = 6.4f;
        private const float ArmHeight = 6.1f;
        private const float HousingBottom = 4.75f;
        private const float HousingHeight = 1.35f;
        private const float LampSize = 0.3f;

        public static void Build(SkylineStreets streets, int seed, List<SkylinePiece> pieces, List<Lamp> lamps)
        {
            pieces.Clear();
            lamps.Clear();
            var random = new System.Random(seed * 7919 + 17);
            for (var node = 0; node < streets.NodeCount; node++)
            {
                if (!streets.IsNode(node)) continue;

                if (streets.HasSignal(node))
                {
                    for (var direction = 0; direction < 4; direction++)
                    {
                        // Cars going this way arrive from the opposite neighbour.
                        if (streets.Neighbor(node, SkylineStreets.Opposite(direction)) >= 0)
                            AddSignal(streets, node, direction, pieces, lamps);
                    }
                }

                if (random.NextDouble() < 0.6) AddStreetName(streets, node, pieces);

                for (var direction = 0; direction < 4; direction++)
                {
                    if (streets.Neighbor(node, direction) < 0) continue;

                    if (random.NextDouble() < 0.3) AddRoundSign(streets, node, direction, pieces);
                    if (streets.Lanes(node, direction) >= 2 && random.NextDouble() < 0.35)
                        AddGantry(streets, node, direction, pieces);
                }
            }
        }

        // On the near right corner, so the driver stopping at the line looks up at it.
        private static void AddSignal(SkylineStreets streets, int node, int direction, List<SkylinePiece> pieces,
            List<Lamp> lamps)
        {
            var forward = SkylineStreets.Direction(direction);
            var right = SkylineStreets.Right(direction);
            var yaw = SkylineStreets.Yaw(direction);
            var half = streets.HalfWidth(node, direction);
            var corner = streets.Position(node) - forward * (streets.CrossHalfWidth(node, direction) + 1f);
            var pole = corner + right * (half + 0.9f);

            pieces.Add(SkylinePiece.Clay(pole, SidewalkTop, yaw, new Vector3(0.22f, SignalPoleHeight, 0.22f),
                PieceShape.Box, PoleTint));

            // The arm reaches from the pole over the middle of the lanes.
            var reach = half * 0.5f + 0.9f;
            var arm = reach + 0.3f;
            pieces.Add(SkylinePiece.Clay(pole - right * (arm * 0.5f), ArmHeight, yaw,
                new Vector3(arm, 0.16f, 0.16f), PieceShape.Box, PoleTint));

            var housing = pole - right * reach;
            pieces.Add(SkylinePiece.Clay(housing, HousingBottom, yaw, new Vector3(0.45f, HousingHeight, 0.4f),
                PieceShape.Box, HousingTint));

            // Red on top, then amber, then green, on the side facing the arriving cars.
            var face = housing - forward * 0.22f;
            var lights = new[] { SignalLight.Red, SignalLight.Amber, SignalLight.Green };
            for (var i = 0; i < lights.Length; i++)
            {
                var bottom = HousingBottom + HousingHeight - 0.16f - LampSize - i * 0.42f;
                var piece = SkylinePiece.Clay(face, bottom, yaw, new Vector3(LampSize, LampSize, 0.05f),
                    PieceShape.Plate);
                lamps.Add(new Lamp(piece, node, direction, lights[i]));
            }
        }

        // Two thin blades on a short pole at the north-east corner, one along each street.
        private static void AddStreetName(SkylineStreets streets, int node, List<SkylinePiece> pieces)
        {
            var corner = streets.Position(node) + new Vector2(streets.HalfWidth(node, SkylineStreets.North) + 1.2f,
                streets.HalfWidth(node, SkylineStreets.East) + 1.2f);
            pieces.Add(SkylinePiece.Clay(corner, SidewalkTop, 0f, new Vector3(0.1f, 3.2f, 0.1f), PieceShape.Box,
                PoleTint));
            pieces.Add(SkylinePiece.Clay(corner, SidewalkTop + 2.95f, 0f, new Vector3(1.4f, 0.25f, 0.04f),
                PieceShape.Box, BoardTint));
            pieces.Add(SkylinePiece.Clay(corner, SidewalkTop + 2.62f, Mathf.PI * 0.5f,
                new Vector3(1.4f, 0.25f, 0.04f), PieceShape.Box, BoardTint));
        }

        // A round plate on a pole at the right curb, a third of the way along.
        private static void AddRoundSign(SkylineStreets streets, int node, int direction, List<SkylinePiece> pieces)
        {
            var spot = Along(streets, node, direction, 0.35f) +
                       SkylineStreets.Right(direction) * (streets.HalfWidth(node, direction) + 0.7f);
            var yaw = SkylineStreets.Yaw(direction);
            pieces.Add(SkylinePiece.Clay(spot, SidewalkTop, yaw, new Vector3(0.08f, 2.2f, 0.08f), PieceShape.Box,
                PoleTint));
            pieces.Add(SkylinePiece.Clay(spot - SkylineStreets.Direction(direction) * 0.06f, SidewalkTop + 2f, yaw,
                new Vector3(0.75f, 0.75f, 0.04f), PieceShape.Plate));
        }

        // Two posts, one at the curb and one near the center line, a beam over this direction's lanes, a board below.
        private static void AddGantry(SkylineStreets streets, int node, int direction, List<SkylinePiece> pieces)
        {
            var right = SkylineStreets.Right(direction);
            var yaw = SkylineStreets.Yaw(direction);
            var half = streets.HalfWidth(node, direction);
            var spot = Along(streets, node, direction, 0.6f);
            var post = new Vector3(0.3f, 7.1f, 0.3f);
            pieces.Add(SkylinePiece.Clay(spot + right * (half + 0.6f), SidewalkTop, yaw, post, PieceShape.Box,
                PoleTint));
            // Off the center line, where the street-level camera rides.
            pieces.Add(SkylinePiece.Clay(spot + right * 1.2f, 0f, yaw, post, PieceShape.Box, PoleTint));
            pieces.Add(SkylinePiece.Clay(spot + right * ((half + 1.8f) * 0.5f), 6.8f, yaw,
                new Vector3(half - 0.3f, 0.3f, 0.3f), PieceShape.Box, PoleTint));
            pieces.Add(SkylinePiece.Clay(spot + right * (half * 0.5f + 0.2f) - SkylineStreets.Direction(direction) * 0.2f,
                4.9f, yaw, new Vector3(half * 0.8f, 1.8f, 0.12f), PieceShape.Box, BoardTint));
        }

        // A point on the center line between this crossing and the next.
        private static Vector2 Along(SkylineStreets streets, int node, int direction, float share)
        {
            return Vector2.Lerp(streets.Position(node), streets.Position(streets.Neighbor(node, direction)), share);
        }

        /// <summary>A signal lamp: its piece, and the crossing and approach whose light it shows.</summary>
        public readonly struct Lamp
        {
            public Lamp(SkylinePiece piece, int node, int direction, SignalLight light)
            {
                Piece = piece;
                Node = node;
                Direction = direction;
                Light = light;
            }

            public SkylinePiece Piece { get; }
            public int Node { get; }
            public int Direction { get; }
            public SignalLight Light { get; }
        }
    }
}
