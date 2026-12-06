Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborDust"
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
            Name "ArborDust"
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ArborAtmosphere.hlsl"

            // x = box size around the camera, y = mote size, z = time, w = brightness.
            float4 _DustParams;
            // x = sparkle, y = forward scattering (Henyey-Greenstein g), z = drift speed.
            float4 _DustLook;

            static const float2 Corners[6] =
            {
                float2(-1, -1), float2(1, -1), float2(-1, 1),
                float2(-1, 1), float2(1, -1), float2(1, 1)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 color : TEXCOORD1;
            };

            float3 Hash3(uint id, float salt)
            {
                return float3(ArborHash(float3(id, salt, 1.7)), ArborHash(float3(id, salt, 5.3)),
                              ArborHash(float3(id, salt, 9.1)));
            }

            // Henyey-Greenstein phase scaled so isotropic scattering is 1.
            float Phase(float cosTheta, float g)
            {
                float denominator = 1.0 + g * g - 2.0 * g * cosTheta;
                return (1.0 - g * g) / max(denominator * sqrt(denominator), 1e-4);
            }

            // Motes live in a box that wraps around the camera, so there is always dust nearby. Their place comes from
            // the id and time alone; no state is kept.
            Varyings vert(uint vertexID : SV_VertexID)
            {
                uint id = vertexID / 6;
                float2 corner = Corners[vertexID % 6];
                float box = _DustParams.x;
                float time = _DustParams.z;

                float3 seed = Hash3(id, 0.13);
                float3 velocity = (Hash3(id, 0.71) - 0.5) * float3(0.4, 0.15, 0.4) + float3(0, -0.03, 0);
                float3 phase = Hash3(id, 0.37) * 20.0;
                float3 swirl = float3(sin(time * 0.31 + phase.x), sin(time * 0.23 + phase.y),
                                      cos(time * 0.27 + phase.z)) * 0.6;
                float3 position = seed * box + velocity * time + swirl;
                float3 relative = (frac((position - _WorldSpaceCameraPos) / box) - 0.5) * box;
                float3 center = _WorldSpaceCameraPos + relative;

                // Fade at the box edges, where motes wrap, and right in front of the lens.
                float edge = max(abs(relative.x), max(abs(relative.y), abs(relative.z))) / box;
                float depth = -TransformWorldToView(center).z;
                float fade = (1.0 - smoothstep(0.35, 0.5, edge)) * smoothstep(0.2, 1.0, depth);

                // Out of focus motes grow into soft discs and dim to keep their total light.
                float size = _DustParams.y * (0.5 + Hash3(id, 0.53).x);
                float blur = _ArborFocusParams.z * _ArborFocusParams.y * abs(depth - _ArborFocusParams.x) * 0.01;
                float radius = size + blur;
                fade *= (size * size) / (radius * radius);

                // Brightest when looking toward the light through the dust, plus glints as flakes turn.
                Light mainLight = GetMainLight();
                float3 view = normalize(center - _WorldSpaceCameraPos);
                float scatter = 0.25 + Phase(dot(view, mainLight.direction), _DustLook.y) * 0.15;
                float glint = pow(saturate(sin(time * (1.0 + phase.x * 0.2) + phase.y)), 24.0) * _DustLook.x * 6.0;
                float fog = 1.0 - ArborFogAmount(center) * 0.7;

                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                Varyings output;
                output.positionCS = TransformWorldToHClip(center + (right * corner.x + up * corner.y) * radius);
                output.uv = corner;
                output.color = mainLight.color * (scatter + glint) * _DustParams.w * fade * fog;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float falloff = saturate(1.0 - dot(input.uv, input.uv));
                return half4(input.color * falloff * falloff, 0);
            }

            ENDHLSL
        }
    }
}
