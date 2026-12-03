Shader "Hidden/Krab/Labs/ArborTube"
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
            Name "ArborTube"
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
            #include "ArborWind.hlsl"

            struct TubeVertex
            {
                float3 position;
                float3 normal;
            };

            struct Instance
            {
                float4x4 objectToWorld;
                // x = brightness tint.
                float4 options;
            };

            StructuredBuffer<TubeVertex> _Vertices;
            StructuredBuffer<Instance> _Instances;
            uint _Sides;
            uint _SegmentOffset;
            uint _InstanceOffset;
            float4 _Color;

            // Two triangles per quad between ring 0 (segment start) and ring 1 (segment end): (side offset, ring).
            static const uint2 Corners[6] =
            {
                uint2(0, 0), uint2(1, 0), uint2(0, 1),
                uint2(0, 1), uint2(1, 0), uint2(1, 1)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float tint : TEXCOORD2;
            };

            Varyings vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                uint perSegment = _Sides * 6;
                uint segment = _SegmentOffset + vertexID / perSegment;
                uint local = vertexID % perSegment;
                uint2 corner = Corners[local % 6];
                uint side = (local / 6 + corner.x) % _Sides;
                TubeVertex tubeVertex = _Vertices[segment * _Sides * 2 + corner.y * _Sides + side];
                Instance instance = _Instances[_InstanceOffset + instanceID];

                Varyings output;
                output.positionWS = mul(instance.objectToWorld, float4(tubeVertex.position, 1)).xyz;
                output.positionWS += ArborWindOffset(output.positionWS, instance.objectToWorld._m03_m13_m23);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = mul((float3x3)instance.objectToWorld, tubeVertex.normal);
                output.tint = instance.options.x;
                return output;
            }

            // Light shading: a wrapped key light from the scene's main light, plus ambient taken from the sky.
            half4 frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float3 normal = normalize(input.normalWS) * (isFrontFace ? 1 : -1);
                Light mainLight = GetMainLight();
                float wrapped = saturate(dot(normal, mainLight.direction) * 0.7 + 0.3);
                float3 ambient = lerp(_ArborSkyGround.rgb, _ArborSkyZenith.rgb, normal.y * 0.5 + 0.5) +
                    _ArborSkyHorizon.rgb * 0.5;
                float3 light = ambient * _ArborLightParams.x + mainLight.color * wrapped * _ArborLightParams.y;
                float3 color = _Color.rgb * input.tint * light;
                return half4(ArborApplyFog(color, input.positionWS), 1);
            }

            ENDHLSL
        }
    }
}
