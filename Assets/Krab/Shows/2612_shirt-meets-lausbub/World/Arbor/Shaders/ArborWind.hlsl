#ifndef KRAB_LABS_ARBOR_WIND_INCLUDED
#define KRAB_LABS_ARBOR_WIND_INCLUDED

// Needs ArborAtmosphere.hlsl (ArborHash, ArborValueNoise) included first.

// x = sway (how far a treetop leans, in meters), y = limb motion (meters at the crown's edge), z = time,
// w = tree height used to scale the bend (meters). All zero means no wind.
float4 _ArborWindParams;
// xy = wind direction on the ground (normalized), z = gustiness (0 steady .. 1 gusty), w = leaf flutter.
float4 _ArborWindDirection;
// How hard the wind blows now: 0 when stopped, 1 normally, more during a gust.
float _ArborWindStrength;

// Gusts roll across the forest downwind, so neighbouring trees bend together and the wave passes through.
float ArborWindGust(float2 positionXZ)
{
    float time = _ArborWindParams.z;
    float2 scroll = positionXZ * 0.025 - _ArborWindDirection.xy * time * 0.5;
    float wave = ArborValueNoise(float3(scroll, time * 0.07));
    return lerp(1.0, smoothstep(0.2, 0.8, wave) * 1.8, _ArborWindDirection.z);
}

// How far a point of a tree moves. It is a smooth field over space, so tube rings and the leaves on them move
// together and joints never tear. rootWS is the tree's base.
float3 ArborWindOffset(float3 positionWS, float3 rootWS)
{
    float treeHeight = max(_ArborWindParams.w, 1e-3);
    float3 local = positionWS - rootWS;
    float height = saturate(local.y / treeHeight);
    float reach = saturate(length(local.xz) / (treeHeight * 0.5));
    float time = _ArborWindParams.z;
    float phase = ArborHash(rootWS + 0.37) * 6.2831853;
    float gust = ArborWindGust(rootWS.xz);
    float2 downwind = _ArborWindDirection.xy;
    float2 across = float2(-downwind.y, downwind.x);

    // The trunk bends downwind (more toward the top) and rocks back, with a little side-to-side.
    float rock = 0.55 + 0.45 * sin(time * 0.9 + phase);
    float2 sway = (downwind * rock + across * sin(time * 0.61 + phase * 1.7) * 0.3) * gust;
    float3 offset = float3(sway.x, 0, sway.y) * _ArborWindParams.x * height * height;

    // Limbs churn on their own: a noise field drifting downwind, stronger farther out from the trunk.
    float3 q = positionWS * 0.14 - float3(downwind.x, 0, downwind.y) * time * 0.8 + float3(0, time * 0.35, 0);
    float3 limb = float3(ArborValueNoise(q), ArborValueNoise(q + 17.1), ArborValueNoise(q + 33.7)) - 0.5;
    limb.y *= 0.7;
    offset += limb * 2.0 * _ArborWindParams.y * gust * reach * height;

    // Bending keeps the length roughly: a leaning top also sinks a little.
    offset.y -= dot(offset.xz, offset.xz) * 0.5 / max(local.y + 1.0, 1.0);
    return offset;
}

#endif
