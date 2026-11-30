Shader "Hidden/Krab/Labs/VideoPlayback"
{
    Properties
    {
        _Video ("Video", 2D) = "black" {}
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
            Name "VideoPlayback"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Video);
            SAMPLER(sampler_Video);

            // x = screen aspect / video aspect, y = 1 for cover (crop) or 0 for contain (letterbox), z = opacity.
            float4 _Fit;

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

            float4 frag(Varyings input) : SV_Target
            {
                float ratio = max(_Fit.x, 1e-4);
                float2 cover = float2(min(1.0, ratio), min(1.0, 1.0 / ratio));
                float2 contain = float2(max(1.0, ratio), max(1.0, 1.0 / ratio));
                float2 scale = _Fit.y > 0.5 ? cover : contain;

                // Texture V runs up.
                float2 uv = 0.5 + (input.screen - 0.5) * scale;
                uv.y = 1.0 - uv.y;
                float inside = all(uv >= 0.0) && all(uv <= 1.0) ? 1.0 : 0.0;

                float4 color = SAMPLE_TEXTURE2D(_Video, sampler_Video, uv);
                return float4(color.rgb, color.a * inside * _Fit.z);
            }

            ENDHLSL
        }
    }
}
