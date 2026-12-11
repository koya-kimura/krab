Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/SkylineBuilding"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Opaque"
            "Queue"="Geometry"
        }

        HLSLINCLUDE

            #include "SkylineClay.hlsl"

            struct Box
            {
                float3 center;
                float3 size;
                // x = kind (0 sidewalk, 1 building, 2 detail), y = brightness, z = building id.
                float3 options;
            };

            StructuredBuffer<Box> _Boxes;
            // The boxes in view, listed by SkylineCity each frame.
            StructuredBuffer<uint> _Visible;
            // Copies (WorldArrangement): each box also turned about its center by its quaternion, ids moved on.
            StructuredBuffer<float4> _BoxTurns;
            float _BoxTurned;
            float _BuildingIdOffset;

            float3 Rotate(float4 q, float3 v)
            {
                float3 t = 2.0 * cross(q.xyz, v);
                return v + q.w * t + cross(q.xyz, t);
            }

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                // x = kind, y = brightness, z = building id.
                nointerpolation float3 options : TEXCOORD2;
            };

            Varyings vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                uint index = _Visible[instanceID];
                Box box = _Boxes[index];
                float3 normal;
                float3 unit = SkylineCubeVertex(vertexID, normal);
                float3 offset = unit * box.size * 0.5;
                if (_BoxTurned > 0.5)
                {
                    float4 q = _BoxTurns[index];
                    offset = Rotate(q, offset);
                    normal = Rotate(q, normal);
                }

                Varyings output;
                output.positionWS = box.center + offset;
                output.positionCS = OverlayClip(TransformWorldToHClip(output.positionWS));
                output.normalWS = normal;
                output.options = box.options;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                OverlayFade(input.positionCS);
                float3 light = SkylineClayLight(input.normalWS, input.positionWS);
                // The sidewalks stay a touch darker than the buildings.
                if (input.options.x < 0.5) light *= 0.92;

                return SkylineFinish(_Color.rgb * input.options.y * light, input.positionWS);
            }

            // The building's id, for cutting buildings out later the way Arbor cuts its trees.
            float4 fragId(Varyings input) : SV_Target
            {
                OverlayFade(input.positionCS);
                // Sidewalks carry no building.
                if (input.options.z < 0.5) discard;

                return float4((20000.0 + _BuildingIdOffset + input.options.z) / 65535.0, 0, 0, 1);
            }

        ENDHLSL

        Pass
        {
            Name "SkylineBuilding"
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            ENDHLSL
        }

        Pass
        {
            Name "SkylineBuildingId"
            ZWrite Off
            Offset -1, -1
            ZTest LEqual
            Cull Back

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment fragId
            #pragma target 4.5

            ENDHLSL
        }
    }
}
