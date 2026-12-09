Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/WorldSky"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Background"
            "Queue"="Background"
        }

        Pass
        {
            Name "WorldSky"
            ZWrite On
            ZTest Always
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WorldAtmosphere.hlsl"
            #include "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Arbor/Shaders/ArborPath.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                // Homogeneous world position on the near plane; divided per pixel to get the view ray.
                float4 nearWS : TEXCOORD0;
            };

            // One triangle covering the screen.
            Varyings vert(uint vertexID : SV_VertexID)
            {
                float2 ndc = float2((vertexID << 1) & 2, vertexID & 2) * 2.0 - 1.0;
                Varyings output;
                output.positionCS = float4(ndc, UNITY_RAW_FAR_CLIP_VALUE, 1);
                output.nearWS = mul(UNITY_MATRIX_I_VP, float4(ndc, UNITY_NEAR_CLIP_VALUE, 1));
                return output;
            }

            // The ground writes its real depth, so depth of field and the trees treat it as the floor it is; the sky
            // stays at the far plane.
            half4 frag(Varyings input, out float depth : SV_Depth) : SV_Target
            {
                depth = UNITY_RAW_FAR_CLIP_VALUE;
                float3 direction = normalize(input.nearWS.xyz / input.nearWS.w - _WorldSpaceCameraPos);
                float3 color = ArborSkyColor(direction);

                // Below the horizon, a flat ground at y = 0 under the same fog, so trunks stand on something.
                if (_ArborGroundParams.x > 0.5 && direction.y < 0 && _WorldSpaceCameraPos.y > 0)
                {
                    float3 ground = _WorldSpaceCameraPos + direction * (_WorldSpaceCameraPos.y / -direction.y);
                    float mottling = ArborFbm(float3(ground.xz * _ArborGroundParams.y, 0)) - 0.5;
                    float3 groundColor = _ArborSkyGround.rgb * (1.0 + mottling * _ArborSkyParams.y * 4.0);

                    // Cobbles on the path, lit like the rest of the ground from above.
                    float path = ArborPathMask(ground.xz, 0);
                    if (path > 0)
                    {
                        float3 light = ArborAmbient(1.0) +
                            _MainLightColor.rgb * saturate(_MainLightPosition.y) * _ArborLightParams.y;
                        groundColor = lerp(groundColor, ArborStoneColor(ground.xz) * light, path);
                    }

                    // The stage lights' pools on the ground (a pale floor of about half albedo).
                    groundColor += 0.5 * WorldSpotLight(ground, float3(0, 1, 0), 0);
                    color = ArborApplyFog(groundColor, ground);

                    float4 groundCS = TransformWorldToHClip(ground);
                    #if UNITY_REVERSED_Z
                    depth = max(groundCS.z / groundCS.w, UNITY_RAW_FAR_CLIP_VALUE);
                    #else
                    depth = min(groundCS.z / groundCS.w, UNITY_RAW_FAR_CLIP_VALUE);
                    #endif
                }

                // Dither below one 8-bit step so the gradient does not band.
                float dither = ArborHash(float3(input.positionCS.xy, _ArborSkyParams.w)) - 0.5;
                return half4(ArborGrade(color) + dither / 255.0, 1);
            }

            ENDHLSL
        }
    }
}
