Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/LakeLife"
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

            #include "Lake.hlsl"

            // Everything in the sea, as primitives: the seabed, rocks, coral tubes, seaweed, fish and bubbles.
            struct Life
            {
                // Where it stands; for fish the center of the circle it swims; for bubbles where they start.
                float3 position;
                // Radians from +Z toward +X.
                float yaw;
                // Width (local X), height, length (local Z).
                float3 size;
                // 0 a wedge of the lakebed's bowl, 1 rock, 2 coral tube, 3 weed, 4 fish, 5 bubble.
                float shape;
                // rgb = its color, a = 1 for things that shine on their own (bubbles).
                float4 color;
                // Fish: radius, turn speed (rad/s), phase, bob. Bubbles: rise height, rise speed, phase, wobble.
                // Coral and seaweed: sway, -, phase, -.
                float4 motion;
            };

            StructuredBuffer<Life> _Life;
            // With _LifeTurned 1, each also turns by its quaternion about its position (WorldArrangement).
            StructuredBuffer<float4> _LifeTurns;
            float _LifeTurned;
            // 1 to leave the fish out (WorldArrangement shows them elsewhere).
            float _HideFish;

            float3 Rotate(float4 q, float3 v)
            {
                float3 t = 2.0 * cross(q.xyz, v);
                return v + q.w * t + cross(q.xyz, t);
            }
            // The first id of the sea life for the world cutout (WorldCutoutIds); 0 = not cut out.
            float _CutoutIdBase;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                nointerpolation float3 normalWS : TEXCOORD1;
                nointerpolation float4 color : TEXCOORD2;
                // The instance + 1 for fish, rocks, coral and weed, 0 for the bed and bubbles; for the id pass.
                nointerpolation float id : TEXCOORD3;
            };

            // One of the 24 vertices of an octahedron from -1 to 1, with its face's normal for the given extents.
            float3 Octahedron(uint vertex, float3 extents, out float3 normal)
            {
                uint face = vertex / 3;
                float3 s = float3(face & 1 ? 1 : -1, face & 2 ? 1 : -1, face & 4 ? 1 : -1);
                normal = normalize(s / max(extents, 1e-3));
                uint corner = vertex % 3;
                return corner == 0 ? float3(s.x, 0, 0) : corner == 1 ? float3(0, s.y, 0) : float3(0, 0, s.z);
            }

            // One of the 36 vertices of an upright prism's or ribbon's sides: (u across 0..1, v up 0..1, side).
            float3 Side(uint vertex)
            {
                float2 corner = SkylineCorners[vertex % 6] * 0.5 + 0.5;
                return float3(corner, vertex / 6);
            }

            Varyings vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                Life life = _Life[instanceID];
                float time = _SeaParams.w;
                float3 size = life.size;
                float3 local = 0;
                float3 normal = float3(0, 1, 0);
                float3 origin = life.position;
                float yaw = life.yaw;
                float shape = life.shape;

                if (shape < 0.5)
                {
                    // A wedge of the bowl (size: angle, depth, radius): six quads from the middle out to the shore,
                    // deeper toward the middle, back up to the ground at the shore.
                    if (vertexID < 36)
                    {
                        float2 corner = SkylineCorners[vertexID % 6] * 0.5 + 0.5;
                        float t = (vertexID / 6 + corner.y) / 6.0;
                        float radius = t * size.z;
                        float angle = (corner.x - 0.5) * size.x;
                        local = float3(sin(angle) * radius, -size.y * (1.0 - t * t), cos(angle) * radius);
                        float slope = 2.0 * size.y * t / max(size.z, 1e-3);
                        normal = normalize(float3(-sin(angle) * slope, 1.0, -cos(angle) * slope));
                    }
                }
                else if (shape < 1.5 || shape > 4.5)
                {
                    // Rocks, half sunk; bubbles, rising and wobbling, gone at the surface.
                    if (vertexID < 24) local = Octahedron(vertexID, size, normal) * size * 0.5;
                    if (shape > 4.5)
                    {
                        float rise = frac(life.motion.z + time * life.motion.y / max(life.motion.x, 1e-3));
                        origin.y += rise * life.motion.x;
                        origin.x += sin(time * 3.1 + life.motion.z * 17.0) * life.motion.w;
                        origin.z += cos(time * 2.7 + life.motion.z * 11.0) * life.motion.w;
                        if (origin.y > _SeaParams.x) local = 0;
                    }
                }
                else if (shape < 3.5)
                {
                    // Coral: a hexagonal tube open at the top. Seaweed: a ribbon of six bands. Both sway at the top.
                    if (vertexID < 36)
                    {
                        float3 side = Side(vertexID);
                        if (shape < 2.5)
                        {
                            float angle = (side.z + side.x) * (TWO_PI / 6.0);
                            local = float3(cos(angle) * 0.5 * size.x, side.y * size.y, sin(angle) * 0.5 * size.z);
                            float mid = (side.z + 0.5) * (TWO_PI / 6.0);
                            normal = float3(cos(mid), 0, sin(mid));
                        }
                        else
                        {
                            float height = (side.z + side.y) / 6.0;
                            local = float3((side.x - 0.5) * size.x, height * size.y, 0);
                            normal = float3(0, 0, 1);
                        }

                        float h = local.y / max(size.y, 1e-3);
                        float phase = life.motion.z * 6.2831;
                        local.x += sin(time * 0.9 + phase + h * 2.0) * life.motion.x * h * h;
                        local.z += cos(time * 0.7 + phase + h * 1.5) * life.motion.x * h * h;
                    }
                }
                else
                {
                    // Fish: a long octahedron, a tail and a fin, swimming a circle and wagging.
                    float3 extents = size * 0.5;
                    if (vertexID < 24)
                    {
                        local = Octahedron(vertexID, extents, normal) * extents;
                    }
                    else if (vertexID < 30)
                    {
                        uint corner = vertexID - 24;
                        float3 tail[6] =
                        {
                            float3(0, 0, -0.42), float3(0, 0.38, -0.8), float3(0, 0.05, -0.66),
                            float3(0, 0, -0.42), float3(0, -0.05, -0.66), float3(0, -0.38, -0.8)
                        };
                        local = tail[corner] * size.yyz;
                        normal = float3(1, 0, 0);
                    }

                    // The body bends more toward the tail.
                    float back = saturate(-local.z / max(size.z, 1e-3) + 0.15);
                    local.x += sin(time * 8.0 + life.motion.z * 31.0) * size.z * 0.18 * back * back;

                    float angle = life.motion.z * 6.2831 + time * life.motion.y;
                    origin += float3(sin(angle), 0, cos(angle)) * life.motion.x;
                    origin.y += sin(time * 0.6 + life.motion.z * 13.0) * life.motion.w;
                    yaw = angle + (life.motion.y >= 0 ? HALF_PI : -HALF_PI);
                }

                // Every vertex on one point draws nothing.
                if (_HideFish > 0.5 && shape > 3.5 && shape < 4.5)
                {
                    local = 0;
                    origin = 0;
                }

                float s = sin(yaw);
                float c = cos(yaw);
                float3 turned = float3(local.x * c + local.z * s, local.y, -local.x * s + local.z * c);
                float3 normalWS = float3(normal.x * c + normal.z * s, normal.y, -normal.x * s + normal.z * c);
                if (_LifeTurned > 0.5)
                {
                    float4 q = _LifeTurns[instanceID];
                    turned = Rotate(q, turned);
                    normalWS = Rotate(q, normalWS);
                }

                Varyings output;
                output.positionWS = origin + turned;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = normalWS;
                output.color = life.color;
                output.id = shape < 0.5 || shape > 4.5 ? 0 : instanceID + 1;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                if (dot(normalWS, _WorldSpaceCameraPos - input.positionWS) < 0) normalWS = -normalWS;

                float3 color = input.color.rgb * SkylineClayLight(normalWS, input.positionWS);

                // Sunlight focused by the waves, on whatever faces up.
                float depth = max(_SeaParams.x - input.positionWS.y, 0.0);
                float caustics = LakeCaustics(input.positionWS.xz, _SeaParams.w) * _SeaParams.z;
                color += caustics * saturate(normalWS.y * 0.7 + 0.3) * exp(-depth * 0.2) * GetMainLight().color *
                    input.color.rgb;

                color = lerp(color, input.color.rgb * 1.2, input.color.a);
                return SkylineFinish(LakeUnderwater(color, input.positionWS), input.positionWS);
            }

            // The life's id (_CutoutIdBase + instance + 1), for the world cutout.
            float4 fragId(Varyings input) : SV_Target
            {
                if (_CutoutIdBase < 0.5 || input.id < 0.5) discard;

                return float4((_CutoutIdBase + input.id) / 65535.0, 0, 0, 1);
            }

        ENDHLSL

        Pass
        {
            Name "LakeLife"
            ZWrite On
            ZTest LEqual
            // Off for the open coral tubes and the seaweed, seen from both sides.
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            ENDHLSL
        }

        Pass
        {
            Name "LakeLifeId"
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
