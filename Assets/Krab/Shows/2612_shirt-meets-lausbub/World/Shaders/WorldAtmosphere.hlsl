#ifndef KRAB_LABS_ARBOR_ATMOSPHERE_INCLUDED
#define KRAB_LABS_ARBOR_ATMOSPHERE_INCLUDED

// Shared sky and fog. Set as globals by ArborAtmosphere so trees fade into exactly the sky behind them.

float4 _ArborSkyZenith;
float4 _ArborSkyHorizon;
float4 _ArborSkyGround;
// x = horizon spread (exponent, < 1 widens the bright band), y = mottling amount, z = mottling scale, w = drift time.
float4 _ArborSkyParams;
// x = density, y = height falloff, z = base height, w = amount (0..1, faded by the fog pad).
float4 _ArborFogParams;
// x = ambient strength, y = key light strength.
float4 _ArborLightParams;
// Tint on the ambient light taken from the sky.
float4 _ArborAmbientColor;
// Color grading, set by ArborGrade. rgb = tint, a = strength.
float4 _ArborGradeShadows;
float4 _ArborGradeHighlights;
// x = saturation, y = contrast, z = black lift, w = 1 while grading is on.
float4 _ArborGradeParams;
// x = 1 to draw the ground plane, y = ground mottling scale (per world unit).
float4 _ArborGroundParams;
// x = focus distance, y = blur strength, z = 1 while depth of field is on. Set by ArborFocus for the dust.
float4 _ArborFocusParams;

float ArborHash(float3 p)
{
    p = frac(p * 0.3183099 + 0.1);
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float ArborValueNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(
        lerp(lerp(ArborHash(i), ArborHash(i + float3(1, 0, 0)), f.x),
            lerp(ArborHash(i + float3(0, 1, 0)), ArborHash(i + float3(1, 1, 0)), f.x), f.y),
        lerp(lerp(ArborHash(i + float3(0, 0, 1)), ArborHash(i + float3(1, 0, 1)), f.x),
            lerp(ArborHash(i + float3(0, 1, 1)), ArborHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

float ArborFbm(float3 p)
{
    float sum = 0;
    float amplitude = 0.5;
    for (int octave = 0; octave < 4; octave++)
    {
        sum += ArborValueNoise(p) * amplitude;
        p = p * 2.03 + 17.1;
        amplitude *= 0.5;
    }

    return sum;
}

// The smooth gradient only: horizon band, zenith above, ground below.
float3 ArborSkyGradient(float3 direction)
{
    float y = direction.y;
    float up = pow(saturate(y), max(_ArborSkyParams.x, 0.01));
    float down = sqrt(saturate(-y * 4.0));
    return y >= 0 ? lerp(_ArborSkyHorizon.rgb, _ArborSkyZenith.rgb, up)
                  : lerp(_ArborSkyHorizon.rgb, _ArborSkyGround.rgb, down);
}

// Gradient with soft, slowly drifting mottling so large areas never look flat.
float3 ArborSkyColor(float3 direction)
{
    float3 color = ArborSkyGradient(direction);
    float3 p = direction * _ArborSkyParams.z + float3(_ArborSkyParams.w, 0, _ArborSkyParams.w * 0.37);
    float mottling = ArborFbm(p) - 0.5;
    return color * (1.0 + mottling * _ArborSkyParams.y * 2.0);
}

// Ambient light from the sky: ground below, zenith above (upness 0..1), plus the horizon band, tinted.
float3 ArborAmbient(float upness)
{
    float3 sky = lerp(_ArborSkyGround.rgb, _ArborSkyZenith.rgb, upness) + _ArborSkyHorizon.rgb * 0.5;
    return sky * _ArborAmbientColor.rgb * _ArborLightParams.x;
}

// Exponential height fog integrated along the view ray: thick near the ground, thin above.
float ArborFogAmount(float3 positionWS)
{
    float3 ray = positionWS - _WorldSpaceCameraPos;
    float distance = length(ray);
    float falloff = max(_ArborFogParams.y, 1e-4);
    float startDensity = _ArborFogParams.x * exp(-falloff * (_WorldSpaceCameraPos.y - _ArborFogParams.z));
    float k = falloff * ray.y;
    float along = abs(k) > 1e-4 ? (1.0 - exp(-k)) / k : 1.0;
    return (1.0 - exp(-startDensity * distance * along)) * saturate(_ArborFogParams.w);
}

// Fog takes the sky color toward the horizon, so far trees melt into the band behind them.
float3 ArborApplyFog(float3 color, float3 positionWS)
{
    float3 direction = normalize(positionWS - _WorldSpaceCameraPos);
    float3 fogColor = ArborSkyGradient(normalize(float3(direction.x, max(direction.y, 0) * 0.5, direction.z)));
    return lerp(color, fogColor, ArborFogAmount(positionWS));
}

// Split toning in a gamma-like space: shadows and highlights each shift toward a hue without changing their
// brightness, plus saturation, contrast around the middle and a lift of the blacks. Applied by every opaque Arbor
// shader to its final color, so it grades this layer only.
float3 ArborGrade(float3 color)
{
    if (_ArborGradeParams.w < 0.5) return color;

    float3 g = sqrt(max(color, 0));
    float luma = dot(g, float3(0.2126, 0.7152, 0.0722));
    g = lerp(luma.xxx, g, _ArborGradeParams.x);
    g = (g - 0.5) * _ArborGradeParams.y + 0.5;
    g = _ArborGradeParams.z + g * (1.0 - _ArborGradeParams.z);

    float shadow = 1.0 - smoothstep(0.0, 0.8, luma);
    float highlight = smoothstep(0.35, 1.0, luma);
    float3 shadowHue = _ArborGradeShadows.rgb - dot(_ArborGradeShadows.rgb, 1.0 / 3.0);
    float3 highlightHue = _ArborGradeHighlights.rgb - dot(_ArborGradeHighlights.rgb, 1.0 / 3.0);
    g += shadowHue * shadow * _ArborGradeShadows.a + highlightHue * highlight * _ArborGradeHighlights.a;

    g = max(g, 0);
    return g * g;
}

#include "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Shaders/WorldSpot.hlsl"

#endif
