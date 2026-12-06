#ifndef KRAB_LABS_ARBOR_PATH_INCLUDED
#define KRAB_LABS_ARBOR_PATH_INCLUDED

// The path through the forest: a cobbled strip with no grass. Set by ArborPathway.
// Needs ArborAtmosphere.hlsl (ArborHash, ArborValueNoise, ArborAmbient) included first.

TEXTURE2D(_ArborPathMap);
SAMPLER(sampler_ArborPathMap);
// x, y = the map's corner (world x, z), z = 1 / the map's size (world units), w = 1 while the path is shown.
float4 _ArborPathMapParams;
// x = half width, y = edge raggedness, z = stone size, w = stone shade variation.
float4 _ArborPathParams;
// How far beyond the stones the grass stays away.
float _ArborPathGrassMargin;
float4 _ArborStoneColor;
float4 _ArborStoneGapColor;

// Distance from the path's center line, in meters (large outside the map).
float ArborPathDistance(float2 xz)
{
    float2 uv = (xz - _ArborPathMapParams.xy) * _ArborPathMapParams.z;
    if (any(uv < 0) || any(uv > 1)) return 1e4;

    return SAMPLE_TEXTURE2D_LOD(_ArborPathMap, sampler_ArborPathMap, uv, 0).r;
}

// 1 on the path, 0 off it, with a ragged edge. margin widens it, so grass can stop a little before the stones.
float ArborPathMask(float2 xz, float margin)
{
    if (_ArborPathMapParams.w < 0.5) return 0;

    float ragged = (ArborValueNoise(float3(xz * 0.6, 7.3)) - 0.5) * _ArborPathParams.y * 2.0;
    float distance = ArborPathDistance(xz) + ragged;
    float halfWidth = _ArborPathParams.x + margin;
    float soft = max(_ArborPathParams.y * 0.5, 0.05);
    return 1.0 - smoothstep(halfWidth - soft, halfWidth + soft, distance);
}

// Cobbles: Voronoi cells with dark gaps between them; each stone has its own shade and darkens toward its rim.
float3 ArborStoneColor(float2 xz)
{
    float2 p = xz / max(_ArborPathParams.z, 0.05);
    float2 cell = floor(p);
    float2 f = frac(p);
    float nearest = 8.0;
    float second = 8.0;
    float2 nearestCell = cell;
    for (int y = -1; y <= 1; y++)
    {
        for (int x = -1; x <= 1; x++)
        {
            float2 neighbour = cell + float2(x, y);
            float2 center = float2(x, y) + 0.1 + 0.8 * float2(ArborHash(float3(neighbour, 1.3)),
                                                              ArborHash(float3(neighbour, 2.9)));
            float distance = length(center - f);
            if (distance < nearest)
            {
                second = nearest;
                nearest = distance;
                nearestCell = neighbour;
            }
            else if (distance < second)
            {
                second = distance;
            }
        }
    }

    float rim = second - nearest;
    float shade = 1.0 + (ArborHash(float3(nearestCell, 4.7)) - 0.5) * 2.0 * _ArborPathParams.w;
    shade *= lerp(0.75, 1.0, smoothstep(0.0, 0.3, rim));
    return lerp(_ArborStoneGapColor.rgb, _ArborStoneColor.rgb * shade, smoothstep(0.03, 0.1, rim));
}

#endif
