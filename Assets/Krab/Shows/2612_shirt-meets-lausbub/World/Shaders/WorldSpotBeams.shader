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

            // Must match WorldSpotlights.BeamVertices (SEGMENTS * 3).
            #define SEGMENTS 32

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float along : TEXCOORD2;
                nointerpolation float3 color : TEXCOORD3;
                // xy = where on the outline (in edge widths) times along, z = along: divided, the point on the
                // outline whatever the depth, for the shape's pattern.
                float3 outline : TEXCOORD4;
                nointerpolation uint light : TEXCOORD5;
                nointerpolation float plain : TEXCOORD6;
            };

            Varyings vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                Varyings output = (Varyings)0;
                uint light = min(instanceID, WORLD_SPOT_MAX - 1);
                float3 apex = _WorldLightPositions[light].xyz;
                float3 axis = _WorldLightDirections[light].xyz;
                float cosEdge = clamp(_WorldLightDirections[light].w, 0.05, 0.9999);
                float spread = sqrt(1.0 - cosEdge * cosEdge) / cosEdge;
                float beamLength = _WorldSpotBeamColors[light].w;
                bool plain = WorldSpotPlain(light);

                float3 u;
                float3 v;
                WorldSpotFrame(light, u, v);

                // A fan of triangles from the apex to the far ring.
                uint segment = vertexID / 3;
                uint corner = vertexID % 3;
                float angle = (segment + (corner == 2 ? 1 : 0)) * (TWO_PI / SEGMENTS);
                float2 round = float2(cos(angle), sin(angle));
                // Square, wide and tall: the ring pushed out to a square (a corner every eighth of the way round),
                // then narrowed across or along the head.
                int shape = WorldSpotShapeIndex();
                float aspect = max(_WorldSpotShapeParams.x, 1.0);
                if (!plain)
                {
                    if (shape >= WORLD_SPOT_SQUARE && shape <= WORLD_SPOT_TALL) round /= max(abs(round.x), abs(round.y));
                    if (shape == WORLD_SPOT_WIDE) round.y /= aspect;
                    if (shape == WORLD_SPOT_TALL) round.x /= aspect;
                }

                float3 radial = u * round.x + v * round.y;
                float t = corner == 0 ? 0.0 : 1.0;
                float3 position = apex + (axis + radial * spread) * (beamLength * t);

                output.positionWS = position;
                output.positionCS = TransformWorldToHClip(position);
                output.normalWS = normalize(radial - axis * spread);
                output.along = t;
                output.color = _WorldSpotBeamColors[light].rgb;
                output.outline = float3(round * t, t);
                output.light = light;
                output.plain = plain ? 1.0 : 0.0;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos - input.positionWS);
                float facing = abs(dot(normalize(input.normalWS), view));
                float body = facing * facing;
                // Faint at the lamp's mouth, fading out toward the far end; a moving beam (plain) is hard from its
                // lens and carries far.
                bool plain = input.plain > 0.5;
                float along = plain
                    ? saturate(input.along * 60.0) * pow(saturate(1.0 - input.along), 0.7)
                    : saturate(input.along * 6.0) * pow(saturate(1.0 - input.along), 1.5);
                float haze = 1.0 - ArborFogAmount(input.positionWS) * 0.8;
                // The shape's pattern a little inside the outline: dots, slits and leaves streak the beam as rays.
                float2 outline = input.outline.xy / max(input.outline.z, 1e-4);
                float pattern = plain ? 1.0 : WorldSpotPattern(outline * 0.85, (int)input.light);
                float3 color = input.color * body * along * haze * pattern *
                    WorldSpotBeyondScreen(input.positionWS);
                return half4(color, 0);
            }
            ENDHLSL
        }
    }
}
