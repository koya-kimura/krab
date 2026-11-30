Shader "Hidden/Krab/Labs/TimeSlice"
{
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
            Name "TimeSlice"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma require 2darray

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_ARRAY(_Frames);
            SAMPLER(sampler_Frames);

            // x = frame count, y = frame width / height, z = 1 to cover the screen (0 = fit inside).
            float4 _FrameInfo;
            // x = slice count, y = angle (radians), z = feather (0..1 of a slice), w = offset pattern.
            float4 _Slices;
            // x = range start, y = range end (0..1 of the frames), z = playhead (0..1, wraps), w = offset spread.
            float4 _Playback;
            // x = 1 to blend between frames, y = random seed, z = 1 to reverse the offsets.
            float4 _Options;

            #define PATTERN_GRADIENT 0
            #define PATTERN_ODD_EVEN 1
            #define PATTERN_MIRROR 2
            #define PATTERN_RANDOM 3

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

            // Cover or fit the frame to the screen. Texture V runs up.
            float2 FrameUv(float2 screen)
            {
                float screenAspect = _ScreenParams.x / _ScreenParams.y;
                float2 scale = float2(screenAspect / _FrameInfo.y, _FrameInfo.y / screenAspect);
                scale = _FrameInfo.z > 0.5 ? min(scale, 1.0) : max(scale, 1.0);
                float2 uv = 0.5 + (screen - 0.5) * scale;
                return float2(uv.x, 1.0 - uv.y);
            }

            // 0 at one edge of the screen to 1 at the other, measured across the slices.
            float SlicePosition(float2 screen)
            {
                float2 size = _ScreenParams.xy;
                float2 across = float2(cos(_Slices.y), sin(_Slices.y));
                float extent = dot(abs(across), size);
                return saturate(dot((screen - 0.5) * size, across) / extent + 0.5);
            }

            float Hash(float index, float seed)
            {
                return frac(sin(index * 12.9898 + seed * 78.233) * 43758.5453);
            }

            // How far (0..1) this slice is shifted from the playhead.
            float SliceOffset(float index, float count)
            {
                int pattern = (int)_Slices.w;
                float last = max(count - 1.0, 1.0);
                if (pattern == PATTERN_ODD_EVEN) return fmod(index, 2.0);
                // Equal offsets on both sides of the centre, so the left and right halves mirror each other.
                if (pattern == PATTERN_MIRROR) return abs(index - last * 0.5) / (last * 0.5);
                if (pattern == PATTERN_RANDOM) return Hash(index, _Options.y);
                return index / last;
            }

            // Offset of the slice under this pixel, ramping into the next slice over the feathered end.
            float BlendedOffset(float position)
            {
                float count = max(_Slices.x, 1.0);
                float scaled = position * count;
                float index = min(floor(scaled), count - 1.0);
                float next = min(index + 1.0, count - 1.0);
                float ramp = smoothstep(1.0 - saturate(_Slices.z), 1.0, scaled - index);
                float offset = count > 1.0 ? lerp(SliceOffset(index, count), SliceOffset(next, count), ramp) : 0.0;
                return _Options.z > 0.5 ? -offset : offset;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 uv = FrameUv(input.screen);
                if (any(uv < 0.0) || any(uv > 1.0)) return float4(0.0, 0.0, 0.0, 1.0);

                // Play along the range and back (ping-pong), so a clip that does not loop never jumps.
                float time = _Playback.z + BlendedOffset(SlicePosition(input.screen)) * _Playback.w;
                time = 1.0 - abs(1.0 - 2.0 * frac(time * 0.5));

                float last = max(_FrameInfo.x - 1.0, 0.0);
                float frame = lerp(_Playback.x, _Playback.y, time) * last;
                float first = floor(frame);
                float second = min(first + 1.0, last);
                float mixAmount = _Options.x > 0.5 ? frame - first : 0.0;

                float3 a = SAMPLE_TEXTURE2D_ARRAY(_Frames, sampler_Frames, uv, first).rgb;
                float3 b = SAMPLE_TEXTURE2D_ARRAY(_Frames, sampler_Frames, uv, second).rgb;
                return float4(lerp(a, b, mixAmount), 1.0);
            }

            ENDHLSL
        }
    }
}
