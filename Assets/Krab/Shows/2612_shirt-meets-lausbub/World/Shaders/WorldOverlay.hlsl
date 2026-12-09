#ifndef KRAB_WORLD_OVERLAY_INCLUDED
#define KRAB_WORLD_OVERLAY_INCLUDED

// Draws over the world like a layer on top (WorldArrangement's copies held in front of the camera): the depth from
// the nearest copy to the farthest is squeezed into a thin slab just past the camera's near plane, so the copies
// keep their order among themselves but come in front of the world. Positions and light stay; the fog thins.
// x, y: the clip depth becomes x * z + y * w (z/w moved by the same straight map everywhere); z = how far the fog
// reaches into them (of their real distance); w = 1 on, 0 off.
float4 _OverlayDepth;

float4 OverlayClip(float4 positionCS)
{
    if (_OverlayDepth.w > 0.5) positionCS.z = _OverlayDepth.x * positionCS.z + _OverlayDepth.y * positionCS.w;
    return positionCS;
}

// Where to take the fog (and the water's haze) from: held in front of the camera, a layer on top stays clear of the
// world's fog, as if it stood nearer by _OverlayDepth.z.
float3 OverlayFogPosition(float3 positionWS)
{
    if (_OverlayDepth.w < 0.5) return positionWS;

    return _WorldSpaceCameraPos + (positionWS - _WorldSpaceCameraPos) * _OverlayDepth.z;
}

#endif
