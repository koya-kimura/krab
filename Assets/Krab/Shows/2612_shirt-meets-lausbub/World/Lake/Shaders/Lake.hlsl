#ifndef KRAB_SHOWS_2612_LAKE_INCLUDED
#define KRAB_SHOWS_2612_LAKE_INCLUDED

#include "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Skyline/Shaders/SkylineClay.hlsl"

// The sea's own color, deep in it.
float4 _SeaColor;
// x = water surface height, y = haze per meter of water, z = caustics strength, w = time.
float4 _SeaParams;

// How much of the light is left while the stage lights darken the world (暗転): 1 lit, 0 dark. The sea's own color
// and the sun's glints and caustics go down with it, as the sky and the key light do.
float LakeLit()
{
    return saturate(1.0 - _ArborLightParams.z);
}

// Bright, slowly moving lines of light, as the waves above focus the sun on what lies below. Two layers of warped
// cells; 0..1.
float LakeCaustics(float2 xz, float time)
{
    float light = 0;
    [unroll] for (int layer = 0; layer < 2; layer++)
    {
        float scale = layer == 0 ? 1.3 : 2.1;
        float2 p = xz * scale + float2(time * 0.21, -time * 0.17) * (layer == 0 ? 1.0 : -1.3);
        p += float2(sin(p.y * 1.7 + time * 0.9), sin(p.x * 1.5 - time * 0.8)) * 0.35;

        // Distance to the nearest edge between jittered cells, the edges lit.
        float2 cell = floor(p);
        float nearest = 8.0;
        float second = 8.0;
        [unroll] for (int y = -1; y <= 1; y++)
        [unroll] for (int x = -1; x <= 1; x++)
        {
            float2 c = cell + float2(x, y);
            float2 jitter = float2(ArborHash(float3(c, layer)), ArborHash(float3(c, layer + 5.3)));
            jitter = 0.5 + 0.4 * sin(time * 0.6 + jitter * 6.2831);
            float d = length(c + jitter - p);
            second = d < nearest ? nearest : min(second, d);
            nearest = min(nearest, d);
        }

        light += 1.0 - smoothstep(0.0, 0.12, second - nearest);
    }

    return saturate(light * 0.6);
}

// How far the eye's ray runs through water to reach a point under the surface.
float LakeWaterPath(float3 positionWS)
{
    float surface = _SeaParams.x;
    float3 ray = positionWS - _WorldSpaceCameraPos;
    float distance = length(ray);
    if (_WorldSpaceCameraPos.y < surface) return distance;

    float depth = max(surface - positionWS.y, 0.0);
    float down = max(-ray.y / max(distance, 1e-4), 1e-3);
    return min(depth / down, distance);
}

// Under the water: light from above fades and turns blue with depth, and the water itself hides things in the sea's
// color the farther the eye looks through it.
float3 LakeUnderwater(float3 color, float3 positionWS)
{
    float depth = max(_SeaParams.x - positionWS.y, 0.0);
    float3 deep = _SeaColor.rgb * exp(-depth * 0.08) * LakeLit();
    color *= lerp(float3(1, 1, 1), float3(0.55, 0.8, 0.95), saturate(depth / 5.0));
    return lerp(color, deep, 1.0 - exp(-LakeWaterPath(positionWS) * _SeaParams.y));
}

#endif
