Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborCutoutCollage"
{
    Properties
    {
        _MainTex ("Cut-out", 2D) = "black" {}
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Transparent"
            "Queue"="Transparent"
        }

        Pass
        {
            Name "ArborCutoutCollage"
            // The cut-outs are premultiplied on transparent black.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            // 0 = a cut-out, 1 = a fill (the paper behind, or the shutter's flash).
            float _Kind;
            // The fill's rectangle on the screen: x0, y0, x1, y1 from 0 to 1, Y down like the cut-outs.
            float4 _FillRect;
            // xy = center (pixels, Y down), zw = width and height (pixels).
            float4 _Sprite;
            // x = rotation (radians), y = scale (pops in), z = opacity, w = 1 when mirrored.
            float4 _Pose;
            // The fill's color, premultiplied by its alpha in the shader.
            float4 _FillColor;
            // x = outline width (pixels).
            float4 _Outline;
            float4 _OutlineColor;
            // xy = shadow offset (screen pixels, Y down), z = softness (pixels), w = opacity.
            float4 _Shadow;
            float4 _ShadowColor;
            // The photo's look: monochrome (0..1), posterize levels (< 2 = off), contrast (1 = as shot), tint (0..1).
            float4 _Look;
            float4 _LookTint;

            static const float2 Corners[6] =
            {
                float2(0, 0), float2(1, 0), float2(0, 1),
                float2(0, 1), float2(1, 0), float2(1, 1)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                // Pixels from the cut-out's center in its own unrotated frame, Y down.
                float2 local : TEXCOORD0;
            };

            float2 Rotate(float2 value, float angle)
            {
                float sine = sin(angle);
                float cosine = cos(angle);
                return float2(value.x * cosine - value.y * sine, value.x * sine + value.y * cosine);
            }

            Varyings vert(uint vertexID : SV_VertexID)
            {
                float2 corner = Corners[vertexID];
                Varyings output;
                if (_Kind > 0.5)
                {
                    float2 screen = lerp(_FillRect.xy, _FillRect.zw, corner);
                    output.positionCS = float4(screen * 2.0 - 1.0, 0.5, 1.0);
                    output.local = 0.0;
                    return output;
                }

                // The quad grows past the cut-out so the paper edge and the shadow have room.
                float margin = _Outline.x + max(abs(_Shadow.x), abs(_Shadow.y)) + _Shadow.z + 2.0;
                float2 halfSize = _Sprite.zw * 0.5 + margin;
                float2 local = (corner * 2.0 - 1.0) * halfSize;
                float2 pixel = _Sprite.xy + Rotate(local, _Pose.x) * _Pose.y;

                // Screen Y down maps to clip Y without a flip, as in the other overlay layers.
                output.positionCS = float4(pixel / _ScreenParams.xy * 2.0 - 1.0, 0.5, 1.0);
                output.local = local;
                return output;
            }

            // Texture V runs up while local Y runs down.
            float4 SampleCutout(float2 local)
            {
                float2 uv = float2(0.5 + local.x / _Sprite.z, 0.5 - local.y / _Sprite.w);
                if (_Pose.w > 0.5) uv.x = 1.0 - uv.x;
                if (any(uv < 0.0) || any(uv > 1.0)) return 0.0;
                return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0);
            }

            float AlphaAt(float2 local)
            {
                return SampleCutout(local).a;
            }

            // The paper left around the figure by the scissors: the alpha grown by the outline width.
            float OutlineAlpha(float2 local)
            {
                float width = _Outline.x;
                if (width <= 0.0) return 0.0;

                float alpha = AlphaAt(local);
                [unroll]
                for (int index = 0; index < 16; index++)
                {
                    float angle = index * (TWO_PI / 16.0);
                    float2 direction = float2(cos(angle), sin(angle));
                    alpha = max(alpha, AlphaAt(local + direction * width));
                    alpha = max(alpha, AlphaAt(local + direction * width * 0.5));
                }

                return saturate(alpha * 1.5);
            }

            // The shadow is the figure, a little grown by the blur, moved by a screen-space offset and blurred on a ring.
            float ShadowAlpha(float2 local)
            {
                if (_Shadow.w <= 0.0) return 0.0;

                float2 center = local - Rotate(_Shadow.xy, -_Pose.x);
                float softness = _Shadow.z;
                float alpha = AlphaAt(center);
                [unroll]
                for (int index = 0; index < 6; index++)
                {
                    float angle = index * (TWO_PI / 6.0);
                    alpha = max(alpha, AlphaAt(center + float2(cos(angle), sin(angle)) * softness) * 0.8);
                }

                return alpha * _Shadow.w;
            }

            // On the cut-out's own colors (premultiplied in, premultiplied out); the paper edge and shadow are left alone.
            float4 ApplyLook(float4 color)
            {
                if (color.a <= 0.0) return color;

                float3 rgb = color.rgb / color.a;
                rgb = saturate((rgb - 0.5) * _Look.z + 0.5);
                float luma = dot(rgb, float3(0.2126, 0.7152, 0.0722));
                rgb = lerp(rgb, luma.xxx, _Look.x);
                if (_Look.y >= 2.0) rgb = floor(rgb * (_Look.y - 0.001)) / (_Look.y - 1.0);
                rgb = lerp(rgb, rgb * _LookTint.rgb, _Look.w);
                return float4(saturate(rgb) * color.a, color.a);
            }

            float4 frag(Varyings input) : SV_Target
            {
                if (_Kind > 0.5) return float4(_FillColor.rgb * _FillColor.a, _FillColor.a);

                float4 color = ApplyLook(SampleCutout(input.local));
                float4 outline = float4(_OutlineColor.rgb, 1.0) * OutlineAlpha(input.local);
                float4 shadow = float4(_ShadowColor.rgb, 1.0) * ShadowAlpha(input.local);

                float4 paper = outline + shadow * (1.0 - outline.a);
                return (color + paper * (1.0 - color.a)) * _Pose.z;
            }

            ENDHLSL
        }
    }
}
