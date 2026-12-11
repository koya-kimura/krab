using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    // The whole arrangement turning upside down (and back), over a few beats.
    public sealed partial class WorldArrangement
    {
        // Turning upside down (or back) takes this many beats.
        private const float FlipBeats = 4f;

        private float _flipAngle;
        private float _flipTarget;

        // Upside down, or back up, over a few beats.
        private void Flip() => _flipTarget = _flipTarget > 90f ? 0f : 180f;

        private void UpdateFlip(double beatDelta)
        {
            _flipAngle = Mathf.MoveTowards(_flipAngle, _flipTarget, (float)beatDelta * 180f / FlipBeats);
        }

        // The whole arrangement turned about the screen's level axis, eased.
        private Quaternion FlipTurn() =>
            Quaternion.AngleAxis(Mathf.SmoothStep(0f, 180f, _flipAngle / 180f), Vector3.right);
    }
}
