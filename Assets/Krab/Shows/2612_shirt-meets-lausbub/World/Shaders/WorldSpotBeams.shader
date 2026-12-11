Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/WorldSpotBeams"
{
    // The spotlights' beams through the haze: one open cone per light (WorldSpot.hlsl's globals), added on
    // top. Brightest where the cone's surface faces the camera (its middle), fading at its edges, along its length
    // and into the fog, so it reads as lit air rather than a solid.
    SubShader
    {
        Tags
        {
            "RenderType"="Transparent"
            "Queue"="Transparent"
            "RenderPipeline"="UniversalPipeline"
        }

        Pass
        {
            Name "WorldSpotBeams"
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WorldAtmosphere.hlsl"

            #define SEGMENTS 32

            // x = strength, y = length (meters).
            float4 _WorldSpotBeam;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float along : TEXCOORD2;
                nointerpolation float3 color : TEXCOORD3;
            };

            Varyings vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                Varyings output = (Varyings)0;
                uint light = min(instanceID, WORLD_SPOT_MAX - 1);
                float3 apex = _WorldSpotPositions[light].xyz;
                float3 axis = _WorldSpotDirections[light].xyz;
                float cosEdge = clamp(_WorldSpotDirections[light].w, 0.05, 0.9999);
                float spread = sqrt(1.0 - cosEdge * cosEdge) / cosEdge;
                float beamLength = _WorldSpotBeam.y;

                float3 u;
                float3 v;
                WorldSpotFrame(axis, u, v);

                // A fan of triangles from the apex to the far ring.
                uint segment = vertexID / 3;
                uint corner = vertexID % 3;
                float angle = (segment + (corner == 2 ? 1 : 0)) * (TWO_PI / SEGMENTS);
                float2 round = float2(cos(angle), sin(angle));
                // Square: the ring pushed out to a square (a corner every eighth of the way round).
                round /= lerp(1.0, max(abs(round.x), abs(round.y)), step(0.5, _WorldSpotShape));
                float3 radial = u * round.x + v * round.y;
                float t = corner == 0 ? 0.0 : 1.0;
                float3 position = apex + (axis + radial * spread) * (beamLength * t);

                output.positionWS = position;
                output.positionCS = TransformWorldToHClip(position);
                output.normalWS = normalize(radial - axis * spread);
                output.along = t;
                output.color = _WorldSpotColors[light].rgb;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos - input.positionWS);
                float facing = abs(dot(normalize(input.normalWS), view));
                float body = facing * facing;
                // Faint at the lamp's mouth, fading out toward the far end.
                float along = saturate(input.along * 6.0) * pow(saturate(1.0 - input.along), 1.5);
                float haze = 1.0 - ArborFogAmount(input.positionWS) * 0.8;
                float3 color = input.color * body * along * haze * _WorldSpotBeam.x *
                    WorldSpotBeyondScreen(input.positionWS);
                return half4(color, 0);
            }
            ENDHLSL
        }
    }
}
