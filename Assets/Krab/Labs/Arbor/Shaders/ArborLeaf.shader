Shader "Hidden/Krab/Labs/ArborLeaf"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="TransparentCutout"
            "Queue"="AlphaTest"
        }

        Pass
        {
            Name "ArborLeaf"
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ArborAtmosphere.hlsl"

            struct Leaf
            {
                float3 position;
                float size;
                float3 normal;
                float shade;
            };

            struct Instance
            {
                float4x4 objectToWorld;
                // x = brightness tint.
                float4 options;
            };

            StructuredBuffer<Leaf> _Leaves;
            StructuredBuffer<Instance> _Instances;
            uint _LeafOffset;
            uint _InstanceOffset;
            uint _LeafShape;
            float4 _Color;

            static const float2 Corners[6] =
            {
                float2(-1, -1), float2(1, -1), float2(-1, 1),
                float2(-1, 1), float2(1, -1), float2(1, 1)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float shade : TEXCOORD3;
            };

            // Each leaf is a quad facing the camera, spun by a per-leaf angle so the flecks do not line up.
            Varyings vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                uint leafIndex = _LeafOffset + vertexID / 6;
                Leaf leaf = _Leaves[leafIndex];
                Instance instance = _Instances[_InstanceOffset + instanceID];
                float2 corner = Corners[vertexID % 6];

                float spin = ArborHash(float3(leafIndex, instanceID, 0.37)) * 6.2831853;
                float2 rotated = float2(corner.x * cos(spin) - corner.y * sin(spin),
                                        corner.x * sin(spin) + corner.y * cos(spin));
                float scale = length(instance.objectToWorld._m00_m10_m20);
                float3 center = mul(instance.objectToWorld, float4(leaf.position, 1)).xyz;
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;

                Varyings output;
                output.positionWS = center + (right * rotated.x + up * rotated.y) * leaf.size * scale;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                // Each leaf varies in brightness and tilt, so the crown reads as flecks rather than one smooth blob.
                float3 jitter = float3(ArborHash(float3(leafIndex, instanceID, 1.9)),
                                       ArborHash(float3(leafIndex, instanceID, 2.7)),
                                       ArborHash(float3(leafIndex, instanceID, 3.3)));
                float3 normal = normalize(leaf.normal + (jitter - 0.5) * 1.6);
                output.normalWS = mul((float3x3)instance.objectToWorld, normal);
                output.uv = corner;
                output.shade = leaf.shade * instance.options.x * lerp(0.45, 1.4, jitter.x);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // 0 = disc, 1 = square, 2 = diamond.
                float2 uv = input.uv;
                float inside = _LeafShape == 0 ? 1.0 - dot(uv, uv)
                    : _LeafShape == 2 ? 1.0 - abs(uv.x) - abs(uv.y) : 1.0;
                clip(inside);

                // Lit as one crown volume: the normal points out of the crown's center.
                float3 normal = normalize(input.normalWS);
                Light mainLight = GetMainLight();
                float wrapped = saturate(dot(normal, mainLight.direction) * 0.6 + 0.4);
                float3 ambient = lerp(_ArborSkyGround.rgb, _ArborSkyZenith.rgb, normal.y * 0.5 + 0.5) +
                    _ArborSkyHorizon.rgb * 0.5;
                float3 light = ambient * _ArborLightParams.x + mainLight.color * wrapped * _ArborLightParams.y;
                float3 color = _Color.rgb * input.shade * light;
                return half4(ArborApplyFog(color, input.positionWS), 1);
            }

            ENDHLSL
        }
    }
}
