#ifndef KRAB_WORLD_OVERLAY_INCLUDED
#define KRAB_WORLD_OVERLAY_INCLUDED

// Draws over the world like a layer on top (WorldArrangement's copies held in front of the camera): the depth is
// pulled toward the camera by _OverlayDepth (1 or less is off), as if everything stood _OverlayDepth times nearer,
// so the copies keep their order among themselves but come in front of the world. Positions, light and fog stay.
float _OverlayDepth;

float4 OverlayClip(float4 positionCS)
{
    float scale = max(_OverlayDepth, 1.0);
#if UNITY_REVERSED_Z
    positionCS.z *= scale;
#else
    positionCS.z = UNITY_NEAR_CLIP_VALUE * positionCS.w + (positionCS.z - UNITY_NEAR_CLIP_VALUE * positionCS.w) / scale;
#endif
    return positionCS;
}

#endif
