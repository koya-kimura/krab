using System.Runtime.InteropServices;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest
{
    /// <summary>One tube from Start to End. Birth is the path distance from the root (0..1 after normalizing).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct ArborSegment
    {
        public const int Stride = 48;

        public readonly Vector3 Start;
        public readonly float StartRadius;
        public readonly Vector3 End;
        public readonly float EndRadius;
        public readonly float BirthStart;
        public readonly float BirthEnd;
        private readonly Vector2 _padding;

        public ArborSegment(Vector3 start, float startRadius, Vector3 end, float endRadius, float birthStart,
            float birthEnd)
        {
            Start = start;
            StartRadius = startRadius;
            End = end;
            EndRadius = endRadius;
            BirthStart = birthStart;
            BirthEnd = birthEnd;
            _padding = Vector2.zero;
        }
    }
}
