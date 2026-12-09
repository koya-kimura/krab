using System;
using System.Collections.Generic;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor;
using Krab.Shows.ShirtMeetsLausbub.World.Cameras;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

namespace Krab.Shows.ShirtMeetsLausbub.World
{
    /// <summary>
    /// One world of the show (city, under the lake, forest) as the camera sees it: the loop the dolly shots ride, the
    /// point the orbit circles, how high the shots sit, and the look (sky, fog, light) it starts with.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldZone : MonoBehaviour, IWorldStage
    {
        [SerializeField] private string _displayName = "Zone";
        [SerializeField] private SplineContainer _path;
        [Tooltip("Optional: the component that builds this world; its area radius is used when it is an IWorldStage.")]
        [SerializeField] private MonoBehaviour _stage;
        [SerializeField] private float _areaRadius = 10f;
        [SerializeField] private Vector3 _focus;
        [Tooltip("Scales each shot's own height above the path; 0 keeps every shot on the path (under water).")]
        [SerializeField] private float _heightScale = 1f;
        [SerializeField] private Color _lightColor = new(1f, 0.97f, 0.92f);
        // What of the shared world is drawn while in this one: each world shows only its own (no city at the back of
        // the forest); none of them makes a bare world of ground and path.
        [SerializeField] private bool _showsCity = true;
        [SerializeField] private bool _showsLake = true;
        [SerializeField] private bool _showsForest = true;
        [Tooltip("With a half size above 0, lays a square loop of that half size at Loop Height into the path.")]
        [SerializeField] private float _loopHalf;
        [SerializeField] private float _loopHeight;
        [Tooltip("The look this world starts with, by setting key (\"Arbor Fog Density\"): numbers, true / false, #RRGGBB.")]
        [SerializeField] private List<Entry> _look = new();

        private void Awake()
        {
            if (_loopHalf > 0f && _path) BuildSquareLoop(_path.Spline, _loopHalf, _loopHeight);
        }

        public string DisplayName
        {
            get => _displayName;
            set => _displayName = value;
        }

        public SplineContainer Path
        {
            get => _path;
            set => _path = value;
        }

        public MonoBehaviour Stage
        {
            get => _stage;
            set => _stage = value;
        }

        public float AreaRadius => _stage is IWorldStage stage ? stage.AreaRadius : _areaRadius;

        public Vector3 Focus
        {
            get => _focus;
            set => _focus = value;
        }

        public float HeightScale
        {
            get => _heightScale;
            set => _heightScale = value;
        }

        /// <summary>The city's buildings and cars are drawn in this world.</summary>
        public bool ShowsCity
        {
            get => _showsCity;
            set => _showsCity = value;
        }

        /// <summary>The lake's water and life are drawn in this world.</summary>
        public bool ShowsLake
        {
            get => _showsLake;
            set => _showsLake = value;
        }

        /// <summary>The forest's trees, grass and animals are drawn in this world.</summary>
        public bool ShowsForest
        {
            get => _showsForest;
            set => _showsForest = value;
        }

        /// <summary>Shows only what is given.</summary>
        public void Show(bool city, bool lake, bool forest)
        {
            _showsCity = city;
            _showsLake = lake;
            _showsForest = forest;
        }

        public Color LightColor
        {
            get => _lightColor;
            set => _lightColor = value;
        }

        public IReadOnlyList<Entry> Look => _look;

        public void SetAreaRadius(float radius) => _areaRadius = radius;

        public void SetLoop(float half, float height)
        {
            _loopHalf = half;
            _loopHeight = height;
        }

        public void SetLook(string key, string value)
        {
            _look.RemoveAll(entry => entry.Key == key);
            _look.Add(new Entry(key, value));
        }

        // A square with rounded corners, so the dolly turns smoothly.
        private static void BuildSquareLoop(Spline spline, float half, float height)
        {
            spline.Clear();
            var cut = half * 0.35f;
            var corners = new[]
            {
                new Vector2(-half, -half), new Vector2(half, -half), new Vector2(half, half), new Vector2(-half, half)
            };
            for (var i = 0; i < corners.Length; i++)
            {
                var previous = corners[(i + corners.Length - 1) % corners.Length];
                var corner = corners[i];
                var next = corners[(i + 1) % corners.Length];
                var cutIn = corner + (previous - corner).normalized * cut;
                var cutOut = corner + (next - corner).normalized * cut;
                spline.Add(new BezierKnot(new float3(cutIn.x, height, cutIn.y)), TangentMode.AutoSmooth);
                spline.Add(new BezierKnot(new float3(cutOut.x, height, cutOut.y)), TangentMode.AutoSmooth);
            }

            spline.Closed = true;
        }

        [Serializable]
        public struct Entry
        {
            [SerializeField] private string _key;
            [SerializeField] private string _value;

            public Entry(string key, string value)
            {
                _key = key;
                _value = value;
            }

            public string Key => _key;

            public string Value => _value;
        }
    }
}
