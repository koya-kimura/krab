using System.Runtime.InteropServices;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest
{
    /// <summary>
    /// One leaf drawn as a small camera-facing quad. The normal points out of the crown, and Shade darkens leaves
    /// deep inside it.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct ArborLeaf
    {
        public const int Stride = 32;

        public readonly Vector3 Position;
        public readonly float Size;
        public readonly Vector3 Normal;
        public readonly float Shade;

        public ArborLeaf(Vector3 position, float size, Vector3 normal, float shade)
        {
            Position = position;
            Size = size;
            Normal = normal;
            Shade = shade;
        }
    }
}
