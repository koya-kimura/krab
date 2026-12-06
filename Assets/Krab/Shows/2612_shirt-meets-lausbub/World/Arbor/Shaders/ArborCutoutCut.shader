Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborCutoutCut"
{
    Properties
    {
        _MainTex ("Frame", 2D) = "black" {}
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
        }

        // Cuts one animal out of a shutter frame: the pixels of a rectangle of the frame whose id is the animal's,
        // premultiplied on transparent black, with the outline softened over the neighbouring pixels.
        Pass
        {
            Name "ArborCutoutCut"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_Ids);
            float4 _Ids_TexelSize;
            // xy = the rectangle's corner in the frame (uv), zw = its size (uv).
            float4 _Rect;
            // The animal's id (index + 1).
            float _Id;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float Match(int2 pixel)
            {
                pixel = clamp(pixel, 0, int2(_Ids_TexelSize.zw) - 1);
                float id = LOAD_TEXTURE2D(_Ids, pixel).r * 65535.0;
                return abs(id - _Id) < 0.5 ? 1.0 : 0.0;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 uv = _Rect.xy + input.uv * _Rect.zw;
                int2 pixel = int2(uv * _Ids_TexelSize.zw);

                float alpha = Match(pixel) * 4.0;
                alpha += Match(pixel + int2(1, 0)) + Match(pixel - int2(1, 0));
                alpha += Match(pixel + int2(0, 1)) + Match(pixel - int2(0, 1));
                alpha = saturate(alpha / 8.0 * 1.6);

                float3 color = saturate(SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb);
                return float4(color * alpha, alpha);
            }

            ENDHLSL
        }
    }
}
