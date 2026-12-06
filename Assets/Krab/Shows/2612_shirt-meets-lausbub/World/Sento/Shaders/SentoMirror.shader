Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/SentoMirror"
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
            Name "SentoMirror"
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Skyline/Shaders/SkylineClay.hlsl"

            // A mirror's glass: the center, and half its width and height as vectors along it.
            struct Mirror
            {
                float3 center;
                float3 right;
                float3 up;
            };

            StructuredBuffer<Mirror> _Mirrors;
            // x = how fogged (0..1), y = droplet size (m).
            float4 _MirrorParams;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                // Meters from the glass's center, x right and y up.
                float2 local : TEXCOORD1;
                nointerpolation float3 normalWS : TEXCOORD2;
                nointerpolation float seed : TEXCOORD3;
            };

            Varyings vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                Mirror mirror = _Mirrors[instanceID];
                float2 corner = SkylineCorners[vertexID % 6];

                Varyings output;
                output.positionWS = mirror.center + mirror.right * corner.x + mirror.up * corner.y;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.local = corner * float2(length(mirror.right), length(mirror.up));
                output.normalWS = normalize(cross(mirror.up, mirror.right));
                output.seed = instanceID;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Droplets: at most one per cell, slightly darker beads in the mist.
                float size = _MirrorParams.y;
                float cellSize = max(size * 3.0, 1e-3);
                float2 cell = floor(input.local / cellSize);
                float3 key = float3(cell, input.seed * 17.0);
                float2 offset = float2(ArborHash(key), ArborHash(key + 7.1)) * 0.6 + 0.2;
                float bead = ArborHash(key + 3.3) > 0.55
                    ? 1.0 - smoothstep(size * 0.5, size, length(input.local / cellSize - cell - offset) * cellSize)
                    : 0.0;

                // No reflection: the glass shows the sky reflected, darker; the mist is lit like the clay, paler.
                float3 view = normalize(input.positionWS - _WorldSpaceCameraPos);
                float3 glass = ArborSkyGradient(reflect(view, input.normalWS)) * 0.45 + 0.04;
                float3 mist = _Color.rgb * 1.08 * SkylineClayLight(input.normalWS, input.positionWS);
                mist *= 1.0 - bead * 0.12;

                return SkylineFinish(lerp(glass, mist, _MirrorParams.x), input.positionWS);
            }

            ENDHLSL
        }
    }
}
