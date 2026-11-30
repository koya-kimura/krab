Shader "Hidden/Krab/Labs/SplitMatte"
{
    Properties
    {
        _Photo ("Photo", 2D) = "black" {}
        _Mask ("Mask", 2D) = "black" {}
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Opaque"
            "Queue"="Geometry"
        }

        Pass
        {
            Name "SplitMatte"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Photo);
            SAMPLER(sampler_Photo);
            TEXTURE2D(_Mask);
            SAMPLER(sampler_Mask);

            float4 _SolidColor;
            // x = photo width / height.
            float4 _PhotoAspect;
            // xy = pan (photo UV), z = zoom.
            float4 _PhotoView;
            // x = position (0..1 of width), y = angle (radians), z = feather (pixels), w = 1 when sides are swapped.
            float4 _Split;
            // x = subject drawn on the solid side, y = subject drawn as a solid silhouette on the photo side.
            float4 _Subject;

            // Windows swap solid and photo inside them. xy = center (pixels, Y down), z = size (pixels),
            // w = rotation (radians). _WindowParams: x = count, y = shape (0 circle, 1 square, 2 diamond).
            #define MAX_WINDOWS 64
            float4 _Windows[MAX_WINDOWS];
            float4 _WindowParams;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 screen : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;

                // Same mapping as the ImageLayer shader: screen Y down maps to clip Y without a flip.
                output.positionCS = float4(input.uv * 2.0 - 1.0, 0.5, 1.0);
                output.screen = input.uv;
                return output;
            }

            // Cover fit: the photo fills the screen and the longer side is cropped. Texture V runs up.
            float2 PhotoUv(float2 screen)
            {
                float screenAspect = _ScreenParams.x / _ScreenParams.y;
                float2 scale = float2(min(1.0, screenAspect / _PhotoAspect.x), min(1.0, _PhotoAspect.x / screenAspect));
                float2 uv = 0.5 + _PhotoView.xy + (screen - 0.5) * scale / max(_PhotoView.z, 1e-3);
                return float2(uv.x, 1.0 - uv.y);
            }

            // Signed distance in pixels to the window edge; negative inside.
            float WindowDistance(float2 pixel, float4 window, int shape)
            {
                float2 offset = pixel - window.xy;
                float sine = sin(window.w);
                float cosine = cos(window.w);
                offset = float2(offset.x * cosine + offset.y * sine, offset.y * cosine - offset.x * sine);

                if (shape == 1) return max(abs(offset.x), abs(offset.y)) - window.z;
                // Same area as the square of the same size.
                if (shape == 2) return (abs(offset.x) + abs(offset.y)) * 0.70710678 - window.z;
                return length(offset) - window.z;
            }

            float WindowCoverage(float2 pixel)
            {
                int count = (int)_WindowParams.x;
                int shape = (int)_WindowParams.y;
                float coverage = 0.0;
                [loop]
                for (int index = 0; index < count; index++)
                    coverage = max(coverage, saturate(0.5 - WindowDistance(pixel, _Windows[index], shape)));

                return coverage;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 uv = PhotoUv(input.screen);
                float inside = all(uv >= 0.0) && all(uv <= 1.0) ? 1.0 : 0.0;
                float3 photo = SAMPLE_TEXTURE2D(_Photo, sampler_Photo, uv).rgb * inside;
                float mask = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, uv).a * inside;

                // Signed distance in pixels from the split line; positive is the photo side.
                float2 pixel = input.screen * _ScreenParams.xy;
                float2 center = float2(_Split.x, 0.5) * _ScreenParams.xy;
                float2 normal = float2(cos(_Split.y), sin(_Split.y));
                float signedDistance = dot(pixel - center, normal) * (_Split.w > 0.5 ? -1.0 : 1.0);
                float feather = max(_Split.z, 1e-3);
                float photoSide = smoothstep(-feather * 0.5, feather * 0.5, signedDistance);

                float onSolid = (1.0 - photoSide) * max(1.0 - mask * _Subject.x, 0.0);
                float onPhotoSilhouette = photoSide * mask * _Subject.y;
                float solid = saturate(onSolid + onPhotoSilhouette);
                solid = lerp(solid, 1.0 - solid, WindowCoverage(pixel));
                return float4(lerp(photo, _SolidColor.rgb, solid), 1.0);
            }

            ENDHLSL
        }
    }
}
