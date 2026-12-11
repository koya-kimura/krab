#ifndef KRAB_WORLD_OVERLAY_INCLUDED
#define KRAB_WORLD_OVERLAY_INCLUDED

// How WorldArrangement's copies are drawn, lit and shown, per set of copies (zero for everything else in the world):
// held in front of the camera they are a layer over the world (their depth squeezed into a thin slab just past the
// near plane, so neither the ground nor the trees cover them, but they keep their order among themselves) and take
// a light of their own, fixed to the camera, instead of the sun, the sky and the time of day; dropped, they are
// things of the world where they are and go over to the world's light while they fall. Those dropped into the
// ground fade.
// x = the camera's light's share (1 held, 0 the world's), y = how far gone (0 whole, 1 gone, as a dither),
// z, w = the held layer's clip depth, z * depth + w * w (both 0: as in the world).
float4 _ArrangementLook;

// x = the held lens's share (1 held: seen through the held lens, 0 the camera's own); per set of copies.
float4 _ArrangementLens;
// How much the picture grows from the camera's lens to the held one (global).
float _ArrangementLensScale;

float4 OverlayClip(float4 positionCS)
{
    // Scaling the clip position about the middle of the frame is changing the lens (the frustum is symmetric).
    if (_ArrangementLens.x > 0.0) positionCS.xy *= lerp(1.0, _ArrangementLensScale, _ArrangementLens.x);
    if (_ArrangementLook.z != 0.0) positionCS.z = _ArrangementLook.z * positionCS.z + _ArrangementLook.w * positionCS.w;
    return positionCS;
}
// The camera's light (global): xyz toward it, w its strength.
float4 _ArrangementKey;

// The light to use, given the world's (sun and sky, without the spotlights, which light them either way).
float3 OverlayLight(float3 worldLight, float3 normal)
{
    if (_ArrangementLook.x <= 0.0) return worldLight;

    float key = saturate(dot(normal, _ArrangementKey.xyz) * 0.7 + 0.3);
    float3 held = (0.35 + key * 0.75) * _ArrangementKey.w;
    return lerp(worldLight, held, _ArrangementLook.x);
}

// How much of the world's own light effects (light through leaves, caustics) is left.
float OverlayWorld()
{
    return 1.0 - saturate(_ArrangementLook.x);
}

// Fading away as a dither, so it still writes depth and needs no sorting.
void OverlayFade(float4 positionCS)
{
    if (_ArrangementLook.y <= 0.0) return;

    clip(1.0 - _ArrangementLook.y - InterleavedGradientNoise(positionCS.xy, 0) - 1e-4);
}

#endif
