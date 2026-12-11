using System.Collections.Generic;
using PrefsGUI;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    // How the things are lit and go: held, they take a light fixed to the camera (from its upper left) instead of the
    // world's sun, sky and time of day, and are seen through the held lens (ReferenceFieldOfView); dropped, they go
    // over to the world's light and the camera's own lens, evenly, while they fall. Those held into
    // the ground stay where they were and fade away instead of falling (WorldOverlay.hlsl).
    public sealed partial class WorldArrangement
    {
        private const float StuckFadeBeats = 1f;

        private static readonly int ArrangementKeyId = Shader.PropertyToID("_ArrangementKey");
        private static readonly int LensScaleId = Shader.PropertyToID("_ArrangementLensScale");
        // Toward the camera's light, in the camera's frame: up, left and a little from the front.
        private static readonly Vector3 KeyDirection = new Vector3(-0.5f, 0.8f, -0.4f).normalized;

        private readonly PrefsFloat _heldLight = new(Key + "Held Light", 1f);
        private readonly PrefsFloat _lightBeats = new(Key + "Drop Light Beats", 1f);
        private readonly List<(Thing Thing, Vector3 Position, Quaternion Turn)> _stuck = new();
        private readonly Collider[] _overlaps = new Collider[16];

        private ArrangementCopySet _stuckCopies;
        private double _dropBeat;
        private bool _stuckDrawn;

        private void UpdateKeyLight(Transform view)
        {
            var toward = view.rotation * KeyDirection;
            Shader.SetGlobalVector(ArrangementKeyId,
                new Vector4(toward.x, toward.y, toward.z, Mathf.Max(0f, _heldLight.Get())));
            // From the camera's lens to the held one: the picture grows by how much narrower the held lens is.
            var fieldOfView = Mathf.Clamp(_camera.fieldOfView, 1f, 179f);
            Shader.SetGlobalFloat(LensScaleId, Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) /
                                               Mathf.Tan(ReferenceFieldOfView * 0.5f * Mathf.Deg2Rad));
        }

        // The camera's light's and the held lens's share: all of it held, going evenly to none over the beats after
        // dropping.
        private float FallingLight()
        {
            var beats = Mathf.Max(0f, _lightBeats.Get());
            if (beats <= 0f) return 0f;

            return 1f - Mathf.Clamp01((float)(CurrentBeat() - _dropBeat) / beats);
        }

        // In the ground (the flat ground or the lake's bed) where it is held.
        private bool InGround(Thing thing, Vector3 position, Quaternion turn)
        {
            if (!_ground) return false;

            // Wholly under the ground: the lake's bed is only a skin, so nothing touches it from below.
            if (position.y < (_lake ? _lake.GroundUnder(position) : 0f)) return true;

            var half = Vector3.Max(thing.Size, Vector3.one * 0.1f) * 0.5f;
            var count = Physics.OverlapBoxNonAlloc(position, half, _overlaps, turn, Physics.AllLayers,
                QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (_overlaps[i].gameObject == _ground) return true;
            }

            return false;
        }

        // Where they were held, fading; gone once faded.
        private void DrawStuck()
        {
            _stuckDrawn = false;
            if (_stuck.Count == 0) return;

            var fade = Mathf.Clamp01((float)(CurrentBeat() - _dropBeat) / StuckFadeBeats);
            if (fade >= 1f)
            {
                _stuck.Clear();
                return;
            }

            _stuckCopies.Clear();
            var bounds = new Bounds(_stuck[0].Position, Vector3.zero);
            foreach (var (thing, position, turn) in _stuck)
            {
                thing.AddTo(_stuckCopies, position, turn);
                bounds.Encapsulate(new Bounds(position, Vector3.one * thing.Length * 2f));
            }

            var share = FallingLight();
            _stuckCopies.Draw(_camera, gameObject.layer, bounds, new Vector4(share, fade, 0f, 0f), share, _city,
                _lake);
            _stuckDrawn = true;
        }
    }
}
