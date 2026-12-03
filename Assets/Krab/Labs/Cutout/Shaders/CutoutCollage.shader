Shader "Hidden/Krab/Labs/CutoutCollage"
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
            Name "CutoutCollage"
            // The cut-outs are premultiplied: their edges were resolved against a transparent black clear.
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

            // 0 = cut-out, 1 = full-screen background.
            float _Kind;
            // xy = center (pixels, Y down), z = size (pixels, negative when mirrored), w = rotation (radians).
            float4 _Sprite;
            float4 _BackgroundColor;
            // x = outline width (pixels).
            float4 _Outline;
            float4 _OutlineColor;
            // xy = shadow offset (screen pixels, Y down), z = softness (pixels), w = opacity.
            float4 _Shadow;
            float4 _ShadowColor;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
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

            Varyings vert(Attributes input)
            {
                Varyings output;
                if (_Kind > 0.5)
                {
                    output.positionCS = float4(input.uv * 2.0 - 1.0, 0.5, 1.0);
                    output.local = 0.0;
                    return output;
                }

                // The quad grows past the cut-out so the outline and the shadow have room.
                float margin = _Outline.x + max(abs(_Shadow.x), abs(_Shadow.y)) + _Shadow.z + 2.0;
                float halfSize = abs(_Sprite.z) * 0.5 + margin;
                float2 local = (input.uv * 2.0 - 1.0) * halfSize;
                float2 pixel = _Sprite.xy + Rotate(local, _Sprite.w);

                // Same mapping as the SplitMatte and ImageLayer shaders: screen Y down maps to clip Y without a flip.
                output.positionCS = float4(pixel / _ScreenParams.xy * 2.0 - 1.0, 0.5, 1.0);
                output.local = local;
                return output;
            }

            // Texture V runs up while local Y runs down; the size's sign mirrors U.
            float2 CutoutUv(float2 local)
            {
                return float2(0.5 + local.x / _Sprite.z, 0.5 - local.y / abs(_Sprite.z));
            }

            float4 SampleCutout(float2 local)
            {
                float2 uv = CutoutUv(local);
                if (any(uv < 0.0) || any(uv > 1.0)) return 0.0;
                return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0);
            }

            float AlphaAt(float2 local)
            {
                return SampleCutout(local).a;
            }

            // Grows the alpha by the outline width: the most coverage within that radius, on two rings.
            float OutlineAlpha(float2 local)
            {
                float width = _Outline.x;
                if (width <= 0.0) return 0.0;

                float alpha = 0.0;
                [unroll]
                for (int index = 0; index < 16; index++)
                {
                    float angle = index * (TWO_PI / 16.0);
                    float2 direction = float2(cos(angle), sin(angle));
                    alpha = max(alpha, AlphaAt(local + direction * width));
                    alpha = max(alpha, AlphaAt(local + direction * width * 0.5));
                }

                return saturate(alpha);
            }

            // The shadow is the (outlined) cut-out moved by a screen-space offset and blurred on a ring.
            float ShadowAlpha(float2 local)
            {
                if (_Shadow.w <= 0.0 || (abs(_Shadow.x) + abs(_Shadow.y)) <= 0.0) return 0.0;

                float2 center = local - Rotate(_Shadow.xy, -_Sprite.w);
                float softness = _Shadow.z;
                float alpha = AlphaAt(center);
                [unroll]
                for (int index = 0; index < 8; index++)
                {
                    float angle = index * (TWO_PI / 8.0);
                    alpha += AlphaAt(center + float2(cos(angle), sin(angle)) * softness);
                }

                return alpha / 9.0 * _Shadow.w;
            }

            float4 frag(Varyings input) : SV_Target
            {
                if (_Kind > 0.5) return float4(_BackgroundColor.rgb, 1.0);

                float4 color = SampleCutout(input.local);
                float4 shadow = float4(_ShadowColor.rgb, 1.0) * ShadowAlpha(input.local);
                float4 outline = float4(_OutlineColor.rgb, 1.0) * OutlineAlpha(input.local);

                float4 result = outline + shadow * (1.0 - outline.a);
                return color + result * (1.0 - color.a);
            }

            ENDHLSL
        }
    }
}
