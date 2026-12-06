Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborCutoutFill"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
        }

        // Paints chosen subjects flat in place, over the frame with its fog and light: where the id texture shows a
        // chosen animal or tree, the color gives way to the fill color.
        Pass
        {
            Name "ArborCutoutFill"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off

            HLSLPROGRAM

            #pragma vertex Vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D(_ArborFillIds);
            float4 _ArborFillIdsSize;
            // x = small subjects (0 / 1), y = scenery (0 / 1), z = share of the subjects chosen, w = amount (fades in and out).
            float4 _FillParams;
            float4 _FillColor;
            // x = which subjects the share picks (changed by the pad).
            float4 _FillPick;

            float Chosen(int2 pixel)
            {
                pixel = clamp(pixel, 0, int2(_ArborFillIdsSize.xy) - 1);
                float id = round(LOAD_TEXTURE2D(_ArborFillIds, pixel).r * 65535.0);
                if (id < 0.5) return 0;

                // Scenery (WorldCutoutIds.Scenery and up): trees and buildings.
                bool tree = id >= 20000.0;
                if (tree ? _FillParams.y < 0.5 : _FillParams.x < 0.5) return 0;

                float pick = frac(sin(id * 12.9898 + _FillPick.x * 78.233) * 43758.5453);
                return pick < _FillParams.z ? 1 : 0;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float4 color = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, input.texcoord, 0);
                int2 pixel = int2(input.texcoord * _ArborFillIdsSize.xy);

                // Softened over the neighbours so the flat shapes keep a clean edge.
                float chosen = Chosen(pixel) * 4.0;
                chosen += Chosen(pixel + int2(1, 0)) + Chosen(pixel - int2(1, 0));
                chosen += Chosen(pixel + int2(0, 1)) + Chosen(pixel - int2(0, 1));
                chosen = saturate(chosen / 8.0 * 1.6) * _FillParams.w;

                return half4(lerp(color.rgb, _FillColor.rgb, chosen), color.a);
            }

            ENDHLSL
        }
    }
}
