// The output's post effects (OutputPostEffects): drawn over the whole output texture after every camera of the frame.
// Each pass is a full-screen triangle into its target; positions are read in the target's pixels, so no pass flips.
// Colors are graded as displayed (sRGB-encoded) and stored back as the texture holds them.
Shader "Hidden/Krab/Common/OutputPostEffects"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

    TEXTURE2D(_PostSource);
    TEXTURE2D(_PostSoft);
    TEXTURE2D(_PostHalo);
    SAMPLER(sampler_LinearClamp);

    // Target: width, height, 1 / width, 1 / height. Source: the same of what is read.
    float4 _PostTarget;
    float4 _PostSourceSize;
    // x: the source holds linear colors (an sRGB texture), y: a soft image to mix, z: a halation image to add.
    float4 _PostFlags;

    // Lens: chromatic aberration, soft mix. Halation: threshold, strength; its tint.
    float4 _PostLens;
    float4 _PostHalation;
    float4 _PostHaloTint;
    // Tone: lift, gamma, gain, S-curve; the black's and the white's place (rgb).
    float4 _PostTone;
    float4 _PostBlack;
    float4 _PostWhite;
    // Split toning: the shadows' and the highlights' tints (rgb), w: the power; the color matrix's rows.
    float4 _PostShadowTint;
    float4 _PostHighTint;
    float4 _PostMatrix0;
    float4 _PostMatrix1;
    float4 _PostMatrix2;
    // Saturation: s0, keep red (0 or 1), red's hue (turns), width (turns).
    float4 _PostSaturation;
    // Grain: amount, size (px), seed. Vignette: strength, power, cos⁴ angle (radians), mode (1 cos⁴).
    float4 _PostGrain;
    float4 _PostVignette;
    // Projector: brightness, contrast, gamma, black floor; max brightness, saturation; gains (rgb).
    float4 _PostProjector;
    float4 _PostProjector2;
    float4 _PostProjectorGain;

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
    };

    Varyings Vert(uint vertexID : SV_VertexID)
    {
        Varyings output;
        float2 corner = float2((vertexID << 1) & 2, vertexID & 2);
        output.positionCS = float4(corner * 2.0 - 1.0, 0.0, 1.0);
        return output;
    }

    float2 TargetUv(Varyings input)
    {
        return input.positionCS.xy * _PostTarget.zw;
    }

    float3 Displayed(float3 color)
    {
        return _PostFlags.x > 0.5 ? LinearToSRGB(max(color, 0.0)) : color;
    }

    float3 Stored(float3 color)
    {
        return _PostFlags.x > 0.5 ? SRGBToLinear(saturate(color)) : saturate(color);
    }

    float3 SampleSource(float2 uv)
    {
        return SAMPLE_TEXTURE2D_LOD(_PostSource, sampler_LinearClamp, uv, 0).rgb;
    }

    // Dual filter blur (Kawase): down takes the quarter-texel corners and the center, up the eight around.
    float3 Down(float2 uv)
    {
        float2 t = _PostSourceSize.zw * 0.5;
        float3 sum = SampleSource(uv) * 4.0;
        sum += SampleSource(uv + float2(-t.x, -t.y));
        sum += SampleSource(uv + float2(t.x, -t.y));
        sum += SampleSource(uv + float2(-t.x, t.y));
        sum += SampleSource(uv + float2(t.x, t.y));
        return sum / 8.0;
    }

    float3 Up(float2 uv)
    {
        float2 t = _PostSourceSize.zw * 0.5;
        float3 sum = SampleSource(uv + float2(-t.x * 2.0, 0.0));
        sum += SampleSource(uv + float2(t.x * 2.0, 0.0));
        sum += SampleSource(uv + float2(0.0, -t.y * 2.0));
        sum += SampleSource(uv + float2(0.0, t.y * 2.0));
        sum += SampleSource(uv + float2(-t.x, t.y)) * 2.0;
        sum += SampleSource(uv + float2(t.x, t.y)) * 2.0;
        sum += SampleSource(uv + float2(-t.x, -t.y)) * 2.0;
        sum += SampleSource(uv + float2(t.x, -t.y)) * 2.0;
        return sum / 12.0;
    }

    float Luma(float3 c)
    {
        return dot(c, float3(0.2126, 0.7152, 0.0722));
    }

    float Hash(float2 p)
    {
        p = frac(p * float2(443.897, 441.423));
        p += dot(p, p.yx + 19.19);
        return frac((p.x + p.y) * p.x);
    }

    // About normal (mean 0, deviation 1) from four uniforms.
    float Gaussian(float2 cell, float seed)
    {
        float sum = Hash(cell + seed) + Hash(cell + seed + 17.3) + Hash(cell + seed + 41.7) + Hash(cell + seed + 73.1);
        return (sum - 2.0) * 1.7320508;
    }

    // Grain cells of the size set, blended between cells so the grains are soft.
    float Grain(float2 pixel)
    {
        float2 p = pixel / max(_PostGrain.y, 1.0);
        float2 cell = floor(p);
        float2 f = smoothstep(0.0, 1.0, frac(p));
        float seed = _PostGrain.z;
        float a = lerp(Gaussian(cell, seed), Gaussian(cell + float2(1, 0), seed), f.x);
        float b = lerp(Gaussian(cell + float2(0, 1), seed), Gaussian(cell + float2(1, 1), seed), f.x);
        return lerp(a, b, f.y);
    }

    float Hue(float3 c)
    {
        float high = max(c.r, max(c.g, c.b));
        float low = min(c.r, min(c.g, c.b));
        float range = high - low;
        if (range < 1e-5) return 0.0;

        float h = high == c.r ? (c.g - c.b) / range : high == c.g ? 2.0 + (c.b - c.r) / range : 4.0 + (c.r - c.g) / range;
        return frac(h / 6.0);
    }

    float3 Grade(float3 c, float2 uv, float2 pixel)
    {
        // 2. Halation: the blurred highlights tinted, added.
        if (_PostFlags.z > 0.5)
            c += _PostHalation.y * SAMPLE_TEXTURE2D_LOD(_PostHalo, sampler_LinearClamp, uv, 0).rgb * _PostHaloTint.rgb;

        // 3. Tone: lift / gamma / gain, the range to the black's and white's places, then the S-curve.
        c = max(_PostTone.z * (c * (1.0 - _PostTone.x) + _PostTone.x), 0.0);
        c = pow(c, 1.0 / max(_PostTone.y, 0.01));
        c = _PostBlack.rgb + (_PostWhite.rgb - _PostBlack.rgb) * c;
        float3 s = saturate(c);
        c = lerp(c, s * s * (3.0 - 2.0 * s), _PostTone.w);

        // Split toning, then the color matrix.
        float luma = saturate(Luma(c));
        float power = max(_PostShadowTint.w, 0.01);
        c += pow(1.0 - luma, power) * _PostShadowTint.rgb + pow(luma, power) * _PostHighTint.rgb;
        c = float3(dot(_PostMatrix0.xyz, c), dot(_PostMatrix1.xyz, c), dot(_PostMatrix2.xyz, c));

        // Saturation, kept up near red's hue.
        luma = Luma(c);
        float saturation = _PostSaturation.x;
        if (_PostSaturation.y > 0.5)
        {
            float d = abs(Hue(saturate(c)) - _PostSaturation.z);
            d = min(d, 1.0 - d);
            float width = max(_PostSaturation.w, 1e-3);
            saturation += (1.0 - saturation) * exp(-d * d / (2.0 * width * width));
        }
        c = luma + saturation * (c - luma);

        // 4. Grain, strongest in the mid tones.
        luma = saturate(Luma(c));
        c += _PostGrain.x * Grain(pixel) * 4.0 * luma * (1.0 - luma);

        // 5. Vignette, from the center to the corners (1).
        float2 centered = (uv - 0.5) * float2(_PostTarget.x * _PostTarget.w, 1.0);
        float r = length(centered) / length(float2(0.5 * _PostTarget.x * _PostTarget.w, 0.5));
        float power_v = 1.0 - _PostVignette.x * pow(r, _PostVignette.y);
        float cos4 = pow(cos(min(_PostVignette.z * r, 1.5707)), 4.0);
        c *= saturate(_PostVignette.w > 0.5 ? cos4 : power_v);

        // Last, the projector's correction.
        c = c + _PostProjector.x;
        c = (c - 0.5) * _PostProjector.y + 0.5;
        c = pow(max(c, 0.0), 1.0 / max(_PostProjector.z, 0.01));
        float floor_ = _PostProjector.w;
        c = floor_ >= 0.0 ? floor_ + (1.0 - floor_) * c : max(c + floor_, 0.0) / (1.0 + floor_);
        c *= _PostProjector2.x * _PostProjectorGain.rgb;
        luma = Luma(c);
        c = luma + _PostProjector2.y * (c - luma);
        return c;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off

        // 0 Copy: the texture as it is.
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                return SAMPLE_TEXTURE2D_LOD(_PostSource, sampler_LinearClamp, TargetUv(input), 0);
            }
            ENDHLSL
        }

        // 1 Soft: halved, as displayed.
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                return float4(Displayed(Down(TargetUv(input))), 1.0);
            }
            ENDHLSL
        }

        // 2 Halation: halved, as displayed, only what is over the threshold.
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                return float4(max(Displayed(Down(TargetUv(input))) - _PostHalation.x, 0.0), 1.0);
            }
            ENDHLSL
        }

        // 3 Down.
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                return float4(Down(TargetUv(input)), 1.0);
            }
            ENDHLSL
        }

        // 4 Up.
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                return float4(Up(TargetUv(input)), 1.0);
            }
            ENDHLSL
        }

        // 5 Final: 1. chromatic aberration and softness, then Grade, stored back.
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = TargetUv(input);
                float2 offset = (uv - 0.5) * _PostLens.x;
                float3 c;
                c.r = Displayed(SampleSource(uv + offset)).r;
                c.g = Displayed(SampleSource(uv)).g;
                c.b = Displayed(SampleSource(uv - offset)).b;
                if (_PostFlags.y > 0.5)
                    c = lerp(c, SAMPLE_TEXTURE2D_LOD(_PostSoft, sampler_LinearClamp, uv, 0).rgb, _PostLens.y);

                float alpha = SAMPLE_TEXTURE2D_LOD(_PostSource, sampler_LinearClamp, uv, 0).a;
                return float4(Stored(Grade(c, uv, input.positionCS.xy)), alpha);
            }
            ENDHLSL
        }
    }
}
