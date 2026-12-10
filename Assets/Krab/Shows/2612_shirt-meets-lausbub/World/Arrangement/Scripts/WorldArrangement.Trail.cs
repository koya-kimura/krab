using System.Collections.Generic;
using PrefsGUI;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    // A trail in 3D: solid copies of each object where it was a few moments ago, left at even steps of the beat. They
    // keep to the arrangement's own frame, so they trail the flow and the motions, not the camera.
    public sealed partial class WorldArrangement
    {
        public static readonly string[] TrailStepNames = { "1/16拍", "1/8拍", "1/4拍", "1/2拍", "1拍" };
        private static readonly float[] TrailSteps = { 0.0625f, 0.125f, 0.25f, 0.5f, 1f };

        private const int MaxTrail = 8;

        private readonly PrefsInt _trail = new(Key + "Trail", 0);
        private readonly PrefsInt _trailStep = new(Key + "Trail Step", 2);

        // The latest step first; each a pose per object, in the arrangement's frame.
        private readonly List<List<Pose>> _echoes = new();
        private readonly List<Pose> _now = new();
        private long _echoStep = long.MinValue;

        private int Trail => Mathf.Clamp(_trail.Get(), 0, MaxTrail);

        // Where each object is now, before it goes into the world.
        private void Remember(Vector3 local, Quaternion turn) => _now.Add(new Pose(local, turn));

        // Keeps this frame's poses when a new step begins, then draws the kept ones (newest first, so a full id range
        // drops the oldest).
        private void AddTrail(double beat, Transform view)
        {
            var trail = Trail;
            if (trail == 0)
            {
                ClearTrail();
                return;
            }

            var stepBeats = TrailSteps[Mathf.Clamp(_trailStep.Get(), 0, TrailSteps.Length - 1)];
            var step = (long)System.Math.Floor(beat / stepBeats);
            if (step != _echoStep)
            {
                // A jump of the clock or a new arrangement starts the trail over.
                if (step < _echoStep || step - _echoStep > MaxTrail || _echoes.Count > 0 && _echoes[0].Count != _now.Count)
                    _echoes.Clear();
                _echoStep = step;
                var kept = _echoes.Count > trail ? _echoes[^1] : new List<Pose>();
                if (_echoes.Count > trail) _echoes.RemoveAt(_echoes.Count - 1);
                kept.Clear();
                kept.AddRange(_now);
                _echoes.Insert(0, kept);
            }

            while (_echoes.Count > trail + 1) _echoes.RemoveAt(_echoes.Count - 1);

            // The newest kept step is where they are now; the trail is the ones behind it. Each kind has IdRange ids,
            // the objects themselves taking up to the count.
            var budget = IdRange - _now.Count;
            for (var e = 1; e < _echoes.Count; e++)
            {
                var echo = _echoes[e];
                for (var i = 0; i < echo.Count && i < _things.Count; i++)
                {
                    if (budget-- <= 0) return;

                    var pose = echo[i];
                    var position = _frame.position + _frame.rotation * pose.position;
                    var ahead = Vector3.Dot(position - view.position, view.forward);
                    var length = _things[i].Length;
                    _nearest = Mathf.Min(_nearest, ahead - length);
                    _farthest = Mathf.Max(_farthest, ahead + length);
                    _things[i].AddTo(_held, position, _frame.rotation * pose.rotation);
                }
            }
        }

        private void ClearTrail()
        {
            _echoes.Clear();
            _echoStep = long.MinValue;
        }
    }
}
