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
// The screen plane in front of the camera: xyz = the camera's forward, w = minus its distance along it. Light nearer
// the camera than the plane is cut (it shows as a circle on the layer above instead).
float4 _WorldSpotScreen;
// 0 round cones, 1 square ones (as wide across both of the light's sides as the round one is).
float _WorldSpotShape;

// The light's sides: across (u) and up from it (v), the same for the beams.
void WorldSpotFrame(float3 axis, out float3 u, out float3 v)
{
    float3 side = abs(axis.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0);
    u = normalize(cross(axis, side));
    v = cross(axis, u);
}

// How far into a light's cone a direction from it is: 1 in the core, 0 outside the edge.
float WorldSpotCone(int i, float3 fromLight)
{
    float3 axis = _WorldSpotDirections[i].xyz;
    float cosEdge = _WorldSpotDirections[i].w;
    float cosCore = _WorldSpotColors[i].w;
    float along = dot(fromLight, axis);
    if (_WorldSpotShape < 0.5) return smoothstep(cosEdge, cosCore, along);

    // Square: the larger of the two sideways slopes against the cone's.
    float3 u;
    float3 v;
    WorldSpotFrame(axis, u, v);
    float slope = max(abs(dot(fromLight, u)), abs(dot(fromLight, v))) / max(along, 1e-4);
    float edge = sqrt(1.0 - cosEdge * cosEdge) / cosEdge;
    float core = sqrt(1.0 - cosCore * cosCore) / cosCore;
    return along > 0 ? 1.0 - smoothstep(core, edge, slope) : 0;
}

// 1 beyond the screen plane, 0 nearer the camera than it, soft over a quarter meter.
float WorldSpotBeyondScreen(float3 positionWS)
{
    return saturate((dot(_WorldSpotScreen.xyz, positionWS) + _WorldSpotScreen.w) * 4.0);
}

// The light the spots add at a point facing normal. wrap 0 is plain diffuse; more lets the light reach round (leaves).
float3 WorldSpotLight(float3 positionWS, float3 normal, float wrap)
{
    float3 sum = 0;
    int count = (int)_WorldSpotCount;
    if (count == 0) return sum;
    [loop]
    for (int i = 0; i < count; i++)
    {
        float3 toLight = _WorldSpotPositions[i].xyz - positionWS;
        float distance = max(length(toLight), 1e-4);
        float3 l = toLight / distance;
        float cone = WorldSpotCone(i, -l);
        float reach = saturate(1.0 - distance / max(_WorldSpotPositions[i].w, 1e-3));
        float facing = saturate(dot(normal, l) * (1.0 - wrap) + wrap);
        sum += _WorldSpotColors[i].rgb * cone * reach * reach * facing;
    }

    return sum * WorldSpotBeyondScreen(positionWS);
}

#endif
