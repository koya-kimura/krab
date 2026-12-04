Shader "Hidden/Krab/Labs/SkylineBuilding"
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Arbor/Shaders/ArborAtmosphere.hlsl"

            struct Box
            {
                float3 center;
                float3 size;
                // x = kind (0 sidewalk, 1 building, 2 detail), y = brightness, z = building id.
                float3 options;
            };

            StructuredBuffer<Box> _Boxes;
            float4 _Color;
            // x = occlusion near the ground, y = contrast between faces.
            float4 _Shade;

            // A unit cube as 12 triangles: per face, the normal and two edge directions.
            static const float3 FaceNormals[6] =
            {
                float3(1, 0, 0), float3(-1, 0, 0), float3(0, 1, 0),
                float3(0, -1, 0), float3(0, 0, 1), float3(0, 0, -1)
            };

            static const float3 FaceU[6] =
            {
                float3(0, 0, -1), float3(0, 0, 1), float3(1, 0, 0),
                float3(1, 0, 0), float3(1, 0, 0), float3(-1, 0, 0)
            };

            static const float3 FaceV[6] =
            {
                float3(0, 1, 0), float3(0, 1, 0), float3(0, 0, -1),
                float3(0, 0, 1), float3(0, 1, 0), float3(0, 1, 0)
            };

            static const float2 Corners[6] =
            {
                float2(-1, -1), float2(1, -1), float2(1, 1),
                float2(-1, -1), float2(1, 1), float2(-1, 1)
            };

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
                Box box = _Boxes[instanceID];
                uint face = vertexID / 6;
                float2 corner = Corners[vertexID % 6];
                float3 normal = FaceNormals[face];
                float3 unit = normal + FaceU[face] * corner.x + FaceV[face] * corner.y;

                Varyings output;
                output.positionWS = box.center + unit * box.size * 0.5;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = normal;
                output.options = box.options;
                return output;
            }

            // Clay: one pale color, faces told apart by a soft key light and the sky, darker toward the street the
            // way light gets lost between buildings.
            half4 frag(Varyings input) : SV_Target
            {
                float3 normal = input.normalWS;
                Light mainLight = GetMainLight();
                float key = saturate(dot(normal, mainLight.direction));
                float sky = normal.y * 0.5 + 0.5;
                // Under a pale sky the Arbor ambient is nearly the same from every side, so the clay adds its own:
                // roofs get the whole sky, walls part of it, so faces turned from the sun stay a step darker.
                float open = lerp(1.0, lerp(0.45, 1.0, sky), _Shade.y);
                float3 light = ArborAmbient(sky) * open + mainLight.color * key * _ArborLightParams.y;

                // Occlusion: dark at the foot, open by about 30 m; the sidewalks stay a touch darker.
                float height = max(input.positionWS.y, 0.0);
                float occlusion = lerp(1.0 - _Shade.x * 0.6, 1.0, saturate(height / 30.0));
                if (input.options.x < 0.5) occlusion *= 0.92;

                float3 color = _Color.rgb * input.options.y * light * occlusion;
                return half4(ArborGrade(ArborApplyFog(color, input.positionWS)), 1);
            }

            // The building's id, for cutting buildings out later the way Arbor cuts its trees.
            float4 fragId(Varyings input) : SV_Target
            {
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
