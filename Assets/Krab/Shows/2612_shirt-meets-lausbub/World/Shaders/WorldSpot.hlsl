#ifndef KRAB_WORLD_SPOT_INCLUDED
#define KRAB_WORLD_SPOT_INCLUDED

// Stage spotlights (WorldSpotlights), set as globals: cones of light that every world shader adds to its own.
#define WORLD_SPOT_MAX 8

float _WorldSpotCount;
// xyz = where the light hangs, w = its reach (meters).
float4 _WorldSpotPositions[WORLD_SPOT_MAX];
// xyz = where it points (normalized), w = cosine of the cone's edge.
float4 _WorldSpotDirections[WORLD_SPOT_MAX];
// rgb = color times strength, w = cosine of the cone's full-bright core.
float4 _WorldSpotColors[WORLD_SPOT_MAX];

// The light the spots add at a point facing normal. wrap 0 is plain diffuse; more lets the light reach round (leaves).
float3 WorldSpotLight(float3 positionWS, float3 normal, float wrap)
{
    float3 sum = 0;
    int count = (int)_WorldSpotCount;
    [loop]
    for (int i = 0; i < count; i++)
    {
        float3 toLight = _WorldSpotPositions[i].xyz - positionWS;
        float distance = max(length(toLight), 1e-4);
        float3 l = toLight / distance;
        float cone = smoothstep(_WorldSpotDirections[i].w, _WorldSpotColors[i].w,
            dot(-l, _WorldSpotDirections[i].xyz));
        float reach = saturate(1.0 - distance / max(_WorldSpotPositions[i].w, 1e-3));
        float facing = saturate(dot(normal, l) * (1.0 - wrap) + wrap);
        sum += _WorldSpotColors[i].rgb * cone * reach * reach * facing;
    }

    return sum;
}

#endif
