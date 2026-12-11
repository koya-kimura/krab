#ifndef SKYLINE_CLAY_INCLUDED
#define SKYLINE_CLAY_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Shaders/WorldAtmosphere.hlsl"
#include "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Shaders/WorldOverlay.hlsl"

// The clay color, set by SkylineCity.
float4 _Color;
// x = occlusion near the ground, y = contrast between faces.
float4 _Shade;

// A cube from -1 to 1 as 12 triangles: per face, the normal and two edge directions.
static const float3 SkylineFaceNormals[6] =
{
    float3(1, 0, 0), float3(-1, 0, 0), float3(0, 1, 0),
    float3(0, -1, 0), float3(0, 0, 1), float3(0, 0, -1)
};

static const float3 SkylineFaceU[6] =
{
    float3(0, 0, -1), float3(0, 0, 1), float3(1, 0, 0),
    float3(1, 0, 0), float3(1, 0, 0), float3(-1, 0, 0)
};

static const float3 SkylineFaceV[6] =
{
    float3(0, 1, 0), float3(0, 1, 0), float3(0, 0, -1),
    float3(0, 0, 1), float3(0, 1, 0), float3(0, 1, 0)
};

static const float2 SkylineCorners[6] =
{
    float2(-1, -1), float2(1, -1), float2(1, 1),
    float2(-1, -1), float2(1, 1), float2(-1, 1)
};

// One of the cube's 36 vertices (0..35), with its face's normal.
float3 SkylineCubeVertex(uint vertex, out float3 normal)
{
    uint face = vertex / 6;
    float2 corner = SkylineCorners[vertex % 6];
    normal = SkylineFaceNormals[face];
    return normal + SkylineFaceU[face] * corner.x + SkylineFaceV[face] * corner.y;
}

// Clay: faces told apart by a soft key light and the sky, darker toward the street the way light gets lost between
// buildings. Under a pale sky the Arbor ambient is nearly the same from every side, so the clay adds its own: roofs
// get the whole sky, walls part of it, so faces turned from the sun stay a step darker.
float3 SkylineClayLight(float3 normal, float3 positionWS)
{
    Light mainLight = GetMainLight();
    float key = saturate(dot(normal, mainLight.direction));
    float sky = normal.y * 0.5 + 0.5;
    float open = lerp(1.0, lerp(0.45, 1.0, sky), _Shade.y);
    float3 light = ArborAmbient(sky) * open + mainLight.color * key * _ArborLightParams.y;

    // Dark at the foot, open by about 30 m.
    float height = max(positionWS.y, 0.0);
    return OverlayLight(light * lerp(1.0 - _Shade.x * 0.6, 1.0, saturate(height / 30.0)), normal) +
        WorldSpotLight(positionWS, normal, 0.1);
}

// Arbor's fog and grading, the same as the forest gets.
half4 SkylineFinish(float3 color, float3 positionWS)
{
    return half4(ArborGrade(ArborApplyFog(color, positionWS)), 1);
}

#endif
