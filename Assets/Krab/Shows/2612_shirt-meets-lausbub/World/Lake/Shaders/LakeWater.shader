Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/LakeWater"
{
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
            Name "LakeWater"
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Lake.hlsl"

            // The square the water's disc is cut from, (x min, z min, x max, z max); its radius is x max.
            float4 _WaterRect;
            // x = wave strength, y = how clear (0 shows only the reflection, 1 sees well into the sea).
            float4 _WaterParams;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vert(uint vertexID : SV_VertexID)
            {
                float2 corner = SkylineCorners[vertexID % 6] * 0.5 + 0.5;
                Varyings output;
                output.positionWS = float3(lerp(_WaterRect.xy, _WaterRect.zw, corner), _SeaParams.x).xzy;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            // The slope of a few crossing waves and a finer ripple, (d/dx, d/dz).
            float2 WaveSlope(float2 p, float time)
            {
                float2 slope = 0;
                float4 directions[4] =
                {
                    float4(0.8, 0.6, 1.6, 0.9), float4(-0.5, 0.86, 2.3, 1.2),
                    float4(0.2, -0.98, 3.7, 1.7), float4(-0.93, -0.36, 5.9, 2.3)
                };

                [unroll] for (int i = 0; i < 4; i++)
                {
                    float2 d = directions[i].xy;
                    float k = directions[i].z;
                    float phase = dot(p, d) * k + time * directions[i].w * 1.4;
                    slope += d * k * cos(phase) / (k * k);
                }

                float3 q = float3(p * 6.0, time * 0.5);
                slope += (float2(ArborValueNoise(q), ArborValueNoise(q + 19.7)) - 0.5) * 0.12;
                return slope;
            }

            half4 frag(Varyings input) : SV_Target
            {
                if (length(input.positionWS.xz) > _WaterRect.z) discard;

                float2 slope = WaveSlope(input.positionWS.xz, _SeaParams.w) * _WaterParams.x;
                float3 normal = normalize(float3(-slope.x, 1, -slope.y));
                float3 view = normalize(input.positionWS - _WorldSpaceCameraPos);

                // The sky and the sun reflected, more of them at grazing angles.
                float facing = saturate(dot(-view, normal));
                float fresnel = 0.03 + 0.97 * pow(1.0 - facing, 5.0);
                float3 reflected = reflect(view, normal);
                Light light = GetMainLight();
                float3 sky = ArborSkyGradient(reflected);
                float glint = pow(saturate(dot(reflected, light.direction)), 900.0) * 3.0;

                // Bright bands on the surface where the waves bunch the light, the same pattern as below.
                float caustics = LakeCaustics(input.positionWS.xz, _SeaParams.w) * _SeaParams.z * 0.05;

                float lit = LakeLit();
                glint *= lit;
                float3 water = (_SeaColor.rgb * 1.6 + caustics) * lit;
                float reflection = saturate(fresnel + (1.0 - _WaterParams.y) * 0.5);
                float3 color = lerp(water, sky, reflection) + glint * light.color;
                float alpha = saturate(lerp(1.0 - _WaterParams.y, 1.0, reflection) + glint);
                return half4(ArborGrade(ArborApplyFog(color, input.positionWS)), alpha);
            }

            ENDHLSL
        }
    }
}
