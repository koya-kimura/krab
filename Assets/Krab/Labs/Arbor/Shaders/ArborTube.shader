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

            struct TubeVertex
            {
                float3 position;
                float3 normal;
            };

            StructuredBuffer<TubeVertex> _Vertices;
            uint _Sides;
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
                float3 normalWS : NORMAL;
            };

            Varyings vert(uint vertexID : SV_VertexID)
            {
                uint perSegment = _Sides * 6;
                uint segment = vertexID / perSegment;
                uint local = vertexID % perSegment;
                uint2 corner = Corners[local % 6];
                uint side = (local / 6 + corner.x) % _Sides;
                TubeVertex tubeVertex = _Vertices[segment * _Sides * 2 + corner.y * _Sides + side];

                Varyings output;
                output.positionCS = TransformWorldToHClip(tubeVertex.position);
                output.normalWS = tubeVertex.normal;
                return output;
            }

            // Placeholder shading until lighting is designed: one fixed key light and a sky/ground ambient.
            half4 frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float3 normal = normalize(input.normalWS) * (isFrontFace ? 1 : -1);
                float3 lightDirection = normalize(float3(0.4, 0.8, 0.3));
                float diffuse = saturate(dot(normal, lightDirection));
                float ambient = lerp(0.15, 0.35, normal.y * 0.5 + 0.5);
                return half4(_Color.rgb * (ambient + diffuse * 0.8), 1);
            }

            ENDHLSL
        }
    }
}
