using Krab.Common.Output.Layers;
using Krab.Shows.ShirtMeetsLausbub.World;
using Krab.Shows.ShirtMeetsLausbub.World.Arrangement;
using Krab.Shows.ShirtMeetsLausbub.World.Cameras;
using Krab.Shows.ShirtMeetsLausbub.World.Cutout;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    // While the Light layout is on, a plain picture to light by, whatever the performance is set to: the bare world
    // (the one with no city, lake or forest), the walking shot standing still, no layer effects, no arrangement and no
    // text. The program and the output both show it. Nothing saved is changed for it; back on another layout the
    // world, the shot and the rest are as they were.
    public sealed partial class ShowConsole
    {
        private const string LightPreset = "Light";
        private const string TextLayer = "Type Layout";

        private WorldCameraRig _rig;
        private WorldCutoutFill _fill;
        private WorldArrangement _arrangement;
        private LayerMixer _layers;
        private bool _lightStage;
        private int _worldBeforeLight = -1;
        private bool _fillWasEnabled;

        private void UpdateLightStage()
        {
            var on = _console && _console.BasePreset == LightPreset;
            if (on == _lightStage) return;

            if (on) EnterLightStage();
            else LeaveLightStage();
        }

        private void EnterLightStage()
        {
            _lightStage = true;
            _rig = _zones ? _zones.Rig : FindFirstObjectByType<WorldCameraRig>();
            _fill = _effects ? _effects.GetComponent<WorldCutoutFill>() : null;
            _arrangement = FindFirstObjectByType<WorldArrangement>();
            _layers = FindFirstObjectByType<LayerMixer>();

            if (_zones)
            {
                // Cutting to the world it is in finishes a running fade, so the world to come back to is known.
                _zones.Cut(_zones.Current);
                _worldBeforeLight = _zones.Current;
                var bare = BareWorld();
                if (bare >= 0) _zones.Cut(bare);
            }

            if (_rig) _rig.Neutral = true;
            if (_fill)
            {
                _fillWasEnabled = _fill.enabled;
                _fill.enabled = false;
            }

            if (_arrangement) _arrangement.Hidden = true;
            if (_layers) _layers.SetHidden(TextLayer, true);
        }

        private void LeaveLightStage()
        {
            _lightStage = false;
            if (_zones && _worldBeforeLight >= 0) _zones.Cut(_worldBeforeLight);
            _worldBeforeLight = -1;
            if (_rig) _rig.Neutral = false;
            if (_fill) _fill.enabled = _fillWasEnabled;
            if (_arrangement) _arrangement.Hidden = false;
            if (_layers) _layers.SetHidden(TextLayer, false);
        }

        // The world with nothing standing in it, else none.
        private int BareWorld()
        {
            var zones = _zones.Zones;
            for (var i = 0; i < zones.Length; i++)
            {
                if (zones[i] && !zones[i].ShowsCity && !zones[i].ShowsForest && !zones[i].ShowsLake) return i;
            }

            return -1;
        }
    }
}
