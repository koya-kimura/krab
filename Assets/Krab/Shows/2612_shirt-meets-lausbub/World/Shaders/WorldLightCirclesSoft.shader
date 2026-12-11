// The light circles' own picture (drawn by p5.Unite into a texture of their own) laid onto their layer with a slight
// blur: the fill stays even, only the edges soften. Added (One One) or over (One OneMinusSrcAlpha), as the circles
// are; their colors are premultiplied. A full-screen triangle, drawn for the layer's camera only.
Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/WorldLightCirclesSoft"
{
    Properties
    {
        [HideInInspector] _SrcBlend("Src Blend", Float) = 1
        [HideInInspector] _DstBlend("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "WorldLightCirclesSoft"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Golden-angle samples over a disc, heavier toward the middle.
            #define SAMPLES 24
            #define GOLDEN_ANGLE 2.39996323

            TEXTURE2D(_CirclesTexture);
            SAMPLER(sampler_CirclesTexture);
            float4 _CirclesTexture_TexelSize;
            // The blur's radius in pixels.
            float _Softness;
            // 1 to read the texture upside down.
            float _FlipY;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(uint vertexID : SV_VertexID)
            {
                Varyings output;
                float2 corner = float2((vertexID << 1) & 2, vertexID & 2);
                output.positionCS = float4(corner * 2.0 - 1.0, UNITY_NEAR_CLIP_VALUE, 1.0);
                // Written in clip space past the camera's projection, so the flip it makes when drawing into a texture
                // (the layer's, on Metal and Direct3D) is made here: without it the circles came out upside down.
                output.positionCS.y *= _ProjectionParams.x;
                output.uv = corner;
                if (_FlipY > 0.5) output.uv.y = 1.0 - output.uv.y;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float4 sum = SAMPLE_TEXTURE2D(_CirclesTexture, sampler_CirclesTexture, input.uv);
                if (_Softness <= 0.01) return sum;

                float weights = 1.0;
                [unroll]
                for (int i = 1; i <= SAMPLES; i++)
                {
                    float radius = sqrt(i / (float)SAMPLES);
                    float angle = i * GOLDEN_ANGLE;
                    float2 offset = float2(cos(angle), sin(angle)) * radius * _Softness * _CirclesTexture_TexelSize.xy;
                    float weight = exp(-2.0 * radius * radius);
                    sum += SAMPLE_TEXTURE2D(_CirclesTexture, sampler_CirclesTexture, input.uv + offset) * weight;
                    weights += weight;
                }

                return sum / weights;
            }
            ENDHLSL
        }
    }
}
