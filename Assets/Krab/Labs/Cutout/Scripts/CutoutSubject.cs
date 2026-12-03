using UnityEngine;

namespace Krab.Labs.Cutout
{
    /// <summary>
    /// One thing to cut out: every mesh under this GameObject. <see cref="CutoutStudio"/> gives it its own camera,
    /// frames the sphere around its meshes, and turns it about the center of that sphere.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CutoutSubject : MonoBehaviour
    {
        [Tooltip("Multiplies the studio's spin. Negative turns the other way; 0 holds still.")]
        [SerializeField] private float _spin = 1f;
        [Tooltip("Starting angle in degrees, so the subjects do not all face the same way.")]
        [SerializeField] private float _angleOffset;

        private Quaternion _baseRotation;
        private Vector3 _localCenter;

        private void Awake()
        {
            _baseRotation = transform.rotation;
            Measure();
        }

        public float Spin
        {
            get => _spin;
            set => _spin = value;
        }

        public float AngleOffset
        {
            get => _angleOffset;
            set => _angleOffset = value;
        }

        /// <summary>World center of the meshes, fixed at start; the subject turns about it.</summary>
        public Vector3 Center { get; private set; }

        /// <summary>Radius of a sphere that holds the meshes at any turn.</summary>
        public float Radius { get; private set; }

        /// <summary>Turns the subject about the world up axis through <see cref="Center"/>.</summary>
        public void Turn(float degrees)
        {
            transform.rotation = Quaternion.AngleAxis(degrees * _spin + _angleOffset, Vector3.up) * _baseRotation;
            transform.position += Center - transform.TransformPoint(_localCenter);
        }

        // The sphere around the world bounds holds the meshes for any rotation about its center.
        private void Measure()
        {
            var renderers = GetComponentsInChildren<Renderer>();
            var bounds = new Bounds(transform.position, Vector3.zero);
            for (int index = 0; index < renderers.Length; index++)
            {
                if (index == 0) bounds = renderers[index].bounds;
                else bounds.Encapsulate(renderers[index].bounds);
            }

            Center = bounds.center;
            Radius = Mathf.Max(bounds.extents.magnitude, 0.01f);
            _localCenter = transform.InverseTransformPoint(Center);
        }
    }
}
