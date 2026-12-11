Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborTube"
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
            #include "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Shaders/WorldAtmosphere.hlsl"
            #include "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Shaders/WorldOverlay.hlsl"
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
            // The trees in view, listed per variant by ArborForest each frame (indices into _Instances).
            StructuredBuffer<uint> _Visible;
            uint _Sides;
            uint _SegmentOffset;
            uint _InstanceOffset;
            // Added to the trees' ids: copies of trees (WorldArrangement) keep ids apart from the forest's.
            uint _TreeIdOffset;
            float4 _Color;

            // Two triangles per quad between ring 0 (segment start) and ring 1 (segment end): (side offset, ring).
            static const uint2 Corners[6] =
            {
                uint2(0, 0), uint2(1, 0), uint2(0, 1),
                uint2(0, 1), uint2(1, 0), uint2(1, 1)
            };

            struct Varyings
            {
                // The tree's id (40000 + instance + 1), for the cutout (ArborCutoutFill)'s id pass.
                nointerpolation float treeId : TEXCOORD3;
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
                uint tree = _Visible[_InstanceOffset + instanceID];
                Instance instance = _Instances[tree];

                Varyings output;
                output.positionWS = mul(instance.objectToWorld, float4(tubeVertex.position, 1)).xyz;
                output.positionWS += ArborWindOffset(output.positionWS, instance.objectToWorld._m03_m13_m23);
                output.positionCS = OverlayClip(TransformWorldToHClip(output.positionWS));
                output.normalWS = mul((float3x3)instance.objectToWorld, tubeVertex.normal);
                output.tint = instance.options.x;
                output.treeId = 40000 + _TreeIdOffset + tree + 1;
                return output;
            }

            // Light shading: a wrapped key light from the scene's main light, plus ambient taken from the sky.
            half4 frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                OverlayFade(input.positionCS);
                float3 normal = normalize(input.normalWS) * (isFrontFace ? 1 : -1);
                Light mainLight = GetMainLight();
                float wrapped = saturate(dot(normal, mainLight.direction) * 0.7 + 0.3);
                float3 light = ArborAmbient(normal.y * 0.5 + 0.5) + mainLight.color * wrapped * _ArborLightParams.y;
                light = OverlayLight(light, normal);
                light += WorldSpotLight(input.positionWS, normal, 0.3);
                float3 color = _Color.rgb * input.tint * light;
                return half4(ArborGrade(ArborApplyFog(color, input.positionWS)), 1);
            }

            // Same shape as the colors, but the tree's id, tested against the depth the colors left.
            float4 fragId(Varyings input) : SV_Target
            {
                OverlayFade(input.positionCS);
                return float4(input.treeId / 65535.0, 0, 0, 1);
            }

        ENDHLSL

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

            ENDHLSL
        }

        Pass
        {
            Name "ArborTubeId"
            ZWrite Off
            Offset -1, -1
            ZTest LEqual
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment fragId
            #pragma target 4.5

            ENDHLSL
        }
    }
}
