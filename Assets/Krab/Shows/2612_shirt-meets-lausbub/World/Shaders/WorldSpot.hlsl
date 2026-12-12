#ifndef KRAB_WORLD_SPOT_INCLUDED
#define KRAB_WORLD_SPOT_INCLUDED

// Stage spotlights (WorldSpotlights) and the moving beams behind (WorldMovingBeams, after the spots), set as
// globals: cones of light that every world shader adds to its own.
#define WORLD_SPOT_MAX 16

// The shapes, as WorldSpotlights.LightShape numbers them.
#define WORLD_SPOT_ROUND 0
#define WORLD_SPOT_SQUARE 1
#define WORLD_SPOT_WIDE 2
#define WORLD_SPOT_TALL 3
#define WORLD_SPOT_DOTS 4
#define WORLD_SPOT_RING 5
#define WORLD_SPOT_SLITS 6
#define WORLD_SPOT_DAPPLED 7
#define WORLD_SPOT_LOTUS 8

// The lotus root (れんこん): holes on a circle round a smaller one in the middle, in edge widths. WorldLightCircles
// draws the same holes.
#define WORLD_SPOT_LOTUS_HOLES 7
#define WORLD_SPOT_LOTUS_DISTANCE 0.6
#define WORLD_SPOT_LOTUS_RADIUS 0.2
#define WORLD_SPOT_LOTUS_MIDDLE 0.15

float _WorldSpotCount;
// xyz = where the light hangs, w = its reach (meters).
float4 _WorldLightPositions[WORLD_SPOT_MAX];
// xyz = where it points (normalized), w = cosine of the cone's edge.
float4 _WorldLightDirections[WORLD_SPOT_MAX];
// rgb = color times strength, w = cosine of the cone's full-bright core.
float4 _WorldLightColors[WORLD_SPOT_MAX];
// The beam drawn through the haze: rgb = its color times strength, w = its length (meters).
float4 _WorldSpotBeamColors[WORLD_SPOT_MAX];
// The screen plane in front of the camera: xyz = the camera's forward, w = minus its distance along it. Light nearer
// the camera than the plane is cut (it shows as a circle on the layer above instead).
float4 _WorldSpotScreen;
// The shape the light is cut to (a gobo), the same for every light: 0 round, 1 square, 2 wide, 3 tall, 4 dots,
// 5 ring, 6 slits, 7 dappled (as through leaves), 8 lotus root (holes on a circle). Wide and tall are rectangles across and along the head.
float _WorldSpotShape;
// x = a wide or tall shape's long side over its short one, y = slits, z = dots across.
float4 _WorldSpotShapeParams;
// xyz = each head's right (across it, square to where it points), so the shapes turn with the heads; w = 1 for a
// plain light (a moving beam): round whatever the shape, and drawn as a hard beam.
float4 _WorldLightRights[WORLD_SPOT_MAX];

// The light's sides: across the head (u) and up it (v), the same for the beams.
void WorldSpotFrame(int i, out float3 u, out float3 v)
{
    u = _WorldLightRights[i].xyz;
    v = cross(_WorldLightDirections[i].xyz, u);
}

bool WorldSpotPlain(int i)
{
    return _WorldLightRights[i].w > 0.5;
}

int WorldSpotShapeIndex()
{
    return (int)round(_WorldSpotShape);
}

float WorldSpotHash(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
}

float WorldSpotNoise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = WorldSpotHash(cell);
    float b = WorldSpotHash(cell + float2(1, 0));
    float c = WorldSpotHash(cell + float2(0, 1));
    float d = WorldSpotHash(cell + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

// Dots on a hexagonal grid, dotsAcross over the light's width, each a little smaller or larger; only whole dots
// inside the edge. WorldLightCircles draws the same grid.
float WorldSpotDots(float2 p)
{
    float cell = 2.0 / max(_WorldSpotShapeParams.z, 1.0);
    float2 spacing = float2(cell, cell * 1.7320508);
    float2 a = round(p / spacing) * spacing;
    float2 b = (floor(p / spacing) + 0.5) * spacing;
    float2 center = dot(p - a, p - a) < dot(p - b, p - b) ? a : b;
    if (length(center) > 1.0 - cell * 0.45) return 0;

    float radius = cell * 0.42 * lerp(0.55, 1.0, WorldSpotHash(round(center * 1000.0)));
    return 1.0 - smoothstep(radius * 0.8, radius, length(p - center));
}

// Lit but for the lotus root's holes: the nearest of the holes on the circle (the first straight up the head) and the
// one in the middle.
float WorldSpotLotus(float2 p)
{
    float sector = 6.2831853 / WORLD_SPOT_LOTUS_HOLES;
    float angle = round((atan2(p.y, p.x) - 1.5707963) / sector) * sector + 1.5707963;
    float2 hole = float2(cos(angle), sin(angle)) * WORLD_SPOT_LOTUS_DISTANCE;
    float d = min(length(p - hole) / WORLD_SPOT_LOTUS_RADIUS, length(p) / WORLD_SPOT_LOTUS_MIDDLE);
    return smoothstep(0.9, 1.0, d);
}

// What is lit inside the outline at p (in edge widths: 1 is the cone's edge across the head), 1 lit; light: which
// light, so each dapples differently.
float WorldSpotPattern(float2 p, int light)
{
    int shape = WorldSpotShapeIndex();
    if (shape == WORLD_SPOT_DOTS) return WorldSpotDots(p);
    if (shape == WORLD_SPOT_RING) return smoothstep(0.5, 0.6, length(p));
    if (shape == WORLD_SPOT_SLITS)
    {
        float s = frac((p.y * 0.5 + 0.5) * max(_WorldSpotShapeParams.y, 1.0));
        return smoothstep(0.1, 0.22, s) * (1.0 - smoothstep(0.58, 0.7, s));
    }

    if (shape == WORLD_SPOT_LOTUS) return WorldSpotLotus(p);
    if (shape == WORLD_SPOT_DAPPLED) return smoothstep(0.48, 0.62, WorldSpotNoise(p * 2.6 + light * 17.31));
    return 1;
}

// How far out toward the outline p is: 1 on it.
float WorldSpotOutline(float2 p)
{
    int shape = WorldSpotShapeIndex();
    float aspect = max(_WorldSpotShapeParams.x, 1.0);
    if (shape == WORLD_SPOT_SQUARE) return max(abs(p.x), abs(p.y));
    if (shape == WORLD_SPOT_WIDE) return max(abs(p.x), abs(p.y) * aspect);
    if (shape == WORLD_SPOT_TALL) return max(abs(p.x) * aspect, abs(p.y));
    return length(p);
}

// How far into a light's cone a direction from it is: 1 in the core, 0 outside the edge, its shape cut out.
float WorldSpotCone(int i, float3 fromLight)
{
    float3 axis = _WorldLightDirections[i].xyz;
    float along = dot(fromLight, axis);
    if (along <= 1e-4) return 0;

    float cosEdge = _WorldLightDirections[i].w;
    float cosCore = _WorldLightColors[i].w;
    float edge = sqrt(1.0 - cosEdge * cosEdge) / cosEdge;
    float core = sqrt(1.0 - cosCore * cosCore) / cosCore / edge;
    bool plain = WorldSpotPlain(i);
    // The patterned shapes keep a crisp edge, so their outer parts read.
    if (!plain && WorldSpotShapeIndex() >= WORLD_SPOT_DOTS) core = max(core, 0.95);

    float3 u;
    float3 v;
    WorldSpotFrame(i, u, v);
    float2 p = float2(dot(fromLight, u), dot(fromLight, v)) / (along * edge);
    if (plain) return 1.0 - smoothstep(core, 1.0, length(p));

    float inside = 1.0 - smoothstep(core, 1.0, WorldSpotOutline(p));
    // The pattern (noise for the dappled shape) only where the outline lets light through.
    return inside > 0 ? inside * WorldSpotPattern(p, i) : 0;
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
        float3 toLight = _WorldLightPositions[i].xyz - positionWS;
        float distance = max(length(toLight), 1e-4);
        float3 l = toLight / distance;
        float reach = saturate(1.0 - distance / max(_WorldLightPositions[i].w, 1e-3));
        float facing = saturate(dot(normal, l) * (1.0 - wrap) + wrap);
        // Points the light cannot reach or does not face skip the cone and its shape.
        if (reach * facing <= 0) continue;

        sum += _WorldLightColors[i].rgb * WorldSpotCone(i, -l) * reach * reach * facing;
    }

    return sum * WorldSpotBeyondScreen(positionWS);
}

#endif
