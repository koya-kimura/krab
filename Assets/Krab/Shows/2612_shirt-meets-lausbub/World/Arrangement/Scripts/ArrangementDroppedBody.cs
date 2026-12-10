using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    /// <summary>
    /// One dropped thing of <see cref="WorldArrangement"/>: lands when it touches the ground (a collider without a
    /// body) or a thing that has landed, not another one still falling.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArrangementDroppedBody : MonoBehaviour
    {
        public bool Landed { get; private set; }

        private void OnCollisionEnter(Collision collision) => Touch(collision);

        private void OnCollisionStay(Collision collision) => Touch(collision);

        private void Touch(Collision collision)
        {
            if (Landed) return;

            var other = collision.collider.attachedRigidbody;
            if (!other || other.TryGetComponent<ArrangementDroppedBody>(out var body) && body.Landed) Landed = true;
        }
    }
}
