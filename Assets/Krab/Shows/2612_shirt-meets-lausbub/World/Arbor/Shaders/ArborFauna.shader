Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborFauna"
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

            // Joint ids and gaits: must match ArborSpecies.
            #define JOINT_HEAD 1
            #define JOINT_LEG_FRONT_LEFT 2
            #define JOINT_LEG_FRONT_RIGHT 3
            #define JOINT_LEG_BACK_LEFT 4
            #define JOINT_LEG_BACK_RIGHT 5
            #define JOINT_TAIL 6
            #define JOINT_WING_LEFT 7
            #define JOINT_WING_RIGHT 8
            #define GAIT_HOP 1
            #define GAIT_FLY 2

            struct FaunaVertex
            {
                float3 position;
                float joint;
                float3 normal;
                float padding0;
                float3 pivot;
                float padding1;
            };

            struct Motion
            {
                float gait;
                float speed;
                float cadence;
                float turnRate;
                float swing;
                float bob;
                float idleChance;
                float wag;
                float grazeAngle;
                float altitudeMin;
                float altitudeMax;
                float padding;
            };

            struct Agent
            {
                float3 position;
                float heading;
                float speed;
                float phase;
                float graze;
                float timer;
                float targetHeading;
                float targetSpeed;
                float targetGraze;
                float targetAltitude;
                float scale;
                float species;
                float seed;
                float tint;
            };

            StructuredBuffer<FaunaVertex> _Vertices;
            StructuredBuffer<Agent> _Agents;
            StructuredBuffer<Motion> _Motions;
            uint _VertexOffset;
            uint _AgentOffset;
            // Copies (WorldArrangement): each animal also turned by its quaternion (heading included) and ids moved on.
            StructuredBuffer<float4> _AgentTurns;
            float _AgentTurned;
            uint _IdOffset;
            float4 _Color;
            float3 Rotate(float4 q, float3 v)
            {
                float3 t = 2.0 * cross(q.xyz, v);
                return v + q.w * t + cross(q.xyz, t);
            }

            // x = size scale.
            float4 _FaunaParams;
            // WorldClock's time (stops while the world is frozen).
            float _WorldTime;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float tint : TEXCOORD2;
                // The animal's index + 1, for the cutout's id pass.
                nointerpolation float id : TEXCOORD3;
            };

            float3 RotateX(float3 v, float angle)
            {
                float s = sin(angle), c = cos(angle);
                return float3(v.x, v.y * c - v.z * s, v.y * s + v.z * c);
            }

            float3 RotateY(float3 v, float angle)
            {
                float s = sin(angle), c = cos(angle);
                return float3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c);
            }

            float3 RotateZ(float3 v, float angle)
            {
                float s = sin(angle), c = cos(angle);
                return float3(v.x * c - v.y * s, v.x * s + v.y * c, v.z);
            }

            // Swings a part around its joint's pivot. axis: 0 = X (pitch), 1 = Y (yaw), 2 = Z (roll).
            void Swing(inout float3 position, inout float3 normal, float3 pivot, uint axis, float angle)
            {
                float3 local = position - pivot;
                if (axis == 0)
                {
                    position = RotateX(local, angle) + pivot;
                    normal = RotateX(normal, angle);
                }
                else if (axis == 1)
                {
                    position = RotateY(local, angle) + pivot;
                    normal = RotateY(normal, angle);
                }
                else
                {
                    position = RotateZ(local, angle) + pivot;
                    normal = RotateZ(normal, angle);
                }
            }

            Varyings vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                FaunaVertex vertex = _Vertices[_VertexOffset + vertexID];
                Agent agent = _Agents[_AgentOffset + instanceID];
                Motion motion = _Motions[(uint)agent.species];
                uint joint = (uint)(vertex.joint + 0.5);
                float3 position = vertex.position;
                float3 normal = vertex.normal;
                float phase = agent.phase;
                float moving = saturate(agent.speed / max(motion.speed, 1e-3));
                float idleTime = _WorldTime * 2.0 + agent.seed * 6.2831853;

                if (joint >= JOINT_LEG_FRONT_LEFT && joint <= JOINT_LEG_BACK_RIGHT)
                {
                    // Walk: diagonal pairs together (a trot). Hop: front pair, then back pair.
                    bool front = joint <= JOINT_LEG_FRONT_RIGHT;
                    bool diagonal = joint == JOINT_LEG_FRONT_LEFT || joint == JOINT_LEG_BACK_RIGHT;
                    float offset = motion.gait == GAIT_HOP ? (front ? 0.0 : 2.2) : (diagonal ? 0.0 : PI);
                    Swing(position, normal, vertex.pivot, 0, sin(phase + offset) * motion.swing * moving);
                }
                else if (joint == JOINT_HEAD)
                {
                    // Down to graze when resting, nodding a little with each step.
                    float graze = motion.gait == GAIT_FLY ? 0.0 : agent.graze;
                    float nod = sin(phase * 2.0) * 0.06 * moving + sin(idleTime * 0.7) * 0.08 * graze;
                    Swing(position, normal, vertex.pivot, 0, graze * motion.grazeAngle + nod);
                }
                else if (joint == JOINT_TAIL)
                {
                    Swing(position, normal, vertex.pivot, 1, sin(idleTime * 2.0 + phase) * motion.wag);
                }
                else if (joint == JOINT_WING_LEFT || joint == JOINT_WING_RIGHT)
                {
                    // Flap, or hold the wings out a little raised while gliding.
                    float glide = agent.graze;
                    float flap = sin(phase) * motion.swing * (1.0 - 0.85 * glide) - 0.15 * glide;
                    Swing(position, normal, vertex.pivot, 2, joint == JOINT_WING_LEFT ? flap : -flap);
                }

                // The whole body bobs with the gait; hoppers leap, flyers rise against each wing beat.
                if (motion.gait == GAIT_HOP)
                    position.y += motion.bob * max(0.0, sin(phase + 1.1)) * moving;
                else if (motion.gait == GAIT_FLY)
                    position.y -= sin(phase) * motion.bob * (1.0 - agent.graze);
                else
                    position.y += motion.bob * (0.5 + 0.5 * cos(phase * 2.0)) * moving;

                float scale = agent.scale * _FaunaParams.x;
                float3 positionWS = RotateY(position * scale, agent.heading) + agent.position;
                float3 normalWS = RotateY(normal, agent.heading);
                if (_AgentTurned > 0.5)
                {
                    float4 q = _AgentTurns[_AgentOffset + instanceID];
                    positionWS = Rotate(q, position * scale) + agent.position;
                    normalWS = Rotate(q, normal);
                }

                Varyings output;
                output.positionWS = positionWS;
                output.positionCS = OverlayClip(TransformWorldToHClip(positionWS));
                output.normalWS = normalWS;
                output.tint = agent.tint;
                output.id = _IdOffset + _AgentOffset + instanceID + 1;
                return output;
            }

        ENDHLSL

        Pass
        {
            Name "ArborFauna"
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            // The same light as the trees: a wrapped key light plus ambient from the sky.
            half4 frag(Varyings input) : SV_Target
            {
                OverlayFade(input.positionCS);
                float3 normal = normalize(input.normalWS);
                Light mainLight = GetMainLight();
                float wrapped = saturate(dot(normal, mainLight.direction) * 0.7 + 0.3);
                float3 light = ArborAmbient(normal.y * 0.5 + 0.5) + mainLight.color * wrapped * _ArborLightParams.y;
                light = OverlayLight(light, normal);
                light += WorldSpotLight(input.positionWS, normal, 0.3);
                float3 color = _Color.rgb * input.tint * light;
                return half4(ArborGrade(ArborApplyFog(color, input.positionWS)), 1);
            }

            ENDHLSL
        }

        // Each visible animal's index + 1 (in 1/65535 steps), tested against the depth the colors pass left, so an
        // animal behind a trunk is cut where the trunk covers it. Drawn by the cutout, not by the forest.
        Pass
        {
            Name "ArborFaunaId"
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment fragId
            #pragma target 4.5

            float4 fragId(Varyings input) : SV_Target
            {
                OverlayFade(input.positionCS);
                return float4(input.id / 65535.0, 0, 0, 1);
            }

            ENDHLSL
        }
    }
}
