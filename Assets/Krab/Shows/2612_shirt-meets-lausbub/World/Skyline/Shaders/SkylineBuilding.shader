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
                Box box = _Boxes[_Visible[instanceID]];
                float3 normal;
                float3 unit = SkylineCubeVertex(vertexID, normal);

                Varyings output;
                output.positionWS = box.center + unit * box.size * 0.5;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = normal;
                output.options = box.options;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 light = SkylineClayLight(input.normalWS, input.positionWS);
                // The sidewalks stay a touch darker than the buildings.
                if (input.options.x < 0.5) light *= 0.92;

                return SkylineFinish(_Color.rgb * input.options.y * light, input.positionWS);
            }

            // The building's id, for cutting buildings out later the way Arbor cuts its trees.
            float4 fragId(Varyings input) : SV_Target
            {
                // Sidewalks and the bathhouse's walls carry no building.
                if (input.options.z < 0.5) discard;

                return float4((20000.0 + input.options.z) / 65535.0, 0, 0, 1);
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
