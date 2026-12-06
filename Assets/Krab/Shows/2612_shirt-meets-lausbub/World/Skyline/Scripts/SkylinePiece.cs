using System.Runtime.InteropServices;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Skyline
{
    /// <summary>
    /// One piece of street furniture or one vehicle for the GPU: a shape standing on a ground point, turned about the
    /// vertical axis. Clay pieces carry a brightness against the clay color; lamps carry their own color.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct SkylinePiece
    {
        public const int Stride = 48;
        public const int VerticesPerPiece = 72;

        public readonly Vector3 Position;
        public readonly float Yaw;
        public readonly Vector3 Size;
        public readonly float Shape;
        public readonly Vector4 Color;

        private SkylinePiece(Vector3 position, float yaw, Vector3 size, PieceShape shape, Vector4 color)
        {
            Position = position;
            Yaw = yaw;
            Size = size;
            Shape = (float)shape;
            Color = color;
        }

        /// <param name="ground">Where it stands (x, z).</param>
        /// <param name="bottom">The height of its foot.</param>
        /// <param name="yaw">Radians from +Z toward +X.</param>
        /// <param name="size">Width (across), height, length (along the yaw).</param>
        /// <param name="tint">Brightness against the clay color.</param>
        public static SkylinePiece Clay(Vector2 ground, float bottom, float yaw, Vector3 size, PieceShape shape,
            float tint = 1f)
        {
            return new SkylinePiece(new Vector3(ground.x, bottom, ground.y), yaw, size, shape,
                new Vector4(tint, tint, tint, 0f));
        }

        /// <summary>A lamp in its own color, unaffected by the light.</summary>
        public SkylinePiece WithLamp(Color color)
        {
            return new SkylinePiece(Position, Yaw, Size, (PieceShape)Shape, new Vector4(color.r, color.g, color.b, 1f));
        }
    }

    public enum PieceShape
    {
        Box = 0,
        Plate = 1,
        Car = 2,
        Bus = 3,

        /// <summary>A 12-sided tube open at both ends, like a bucket standing on something.</summary>
        Tub = 4
    }
}
