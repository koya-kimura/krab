Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/SkylinePiece"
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

            // Street furniture and vehicles: a shape standing on a ground point, turned about the vertical axis.
            struct Piece
            {
                float3 position;
                // Radians from +Z toward +X: local +Z faces this way, local +X is its right.
                float yaw;
                // Width (local X), height, length (local Z).
                float3 size;
                // 0 box, 1 round plate facing local Z, 2 car, 3 bus, 4 open tub (a 12-sided tube, no top or bottom).
                float shape;
                // rgb = brightness against the clay for a = 0, or a lamp's own color for a = 1.
                float4 color;
            };

            StructuredBuffer<Piece> _Pieces;
            // With _PieceTurned 1, each piece also turns by its quaternion about its middle (WorldArrangement).
            StructuredBuffer<float4> _PieceTurns;
            float _PieceTurned;

            float3 Rotate(float4 q, float3 v)
            {
                float3 t = 2.0 * cross(q.xyz, v);
                return v + q.w * t + cross(q.xyz, t);
            }
            // The first id of these pieces for the world cutout (WorldCutoutIds); 0 = not cut out.
            float _CutoutIdBase;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                // xy = the vertex on the cube's front face, for round plates.
                float2 plate : TEXCOORD2;
                nointerpolation float4 color : TEXCOORD3;
                nointerpolation float shape : TEXCOORD4;
                // The instance + 1, for the id pass.
                nointerpolation float id : TEXCOORD5;
            };

            // Every piece is two boxes in its own frame (center and size, both as fractions of the piece's size):
            // a car is a body and a cabin, a bus a low body and a tall glass-height box. Plain pieces leave the
            // second box empty.
            void Part(float shape, uint part, out float3 center, out float3 size)
            {
                if (shape >= 2.5)
                {
                    center = part == 0 ? float3(0, 0.22, 0) : float3(0, 0.7, 0);
                    size = part == 0 ? float3(1, 0.44, 1) : float3(0.97, 0.56, 0.98);
                }
                else if (shape >= 1.5)
                {
                    center = part == 0 ? float3(0, 0.3, 0) : float3(0, 0.78, -0.06);
                    size = part == 0 ? float3(1, 0.6, 1) : float3(0.86, 0.44, 0.52);
                }
                else
                {
                    center = float3(0, 0.5, 0);
                    size = part == 0 ? float3(1, 1, 1) : float3(0, 0, 0);
                }
            }

            Varyings vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                Piece piece = _Pieces[instanceID];
                float3 normal;
                float3 unit = SkylineCubeVertex(vertexID % 36, normal);
                float3 center, size;
                Part(piece.shape, vertexID / 36, center, size);
                float3 local = (center + unit * size * 0.5) * piece.size;
                if (piece.shape >= 3.5)
                {
                    // One side of the tube per 6 vertices, wound like a box face so the outside is the front.
                    float2 corner = SkylineCorners[vertexID % 6] * 0.5 + 0.5;
                    float angle = (vertexID / 6 + 1 - corner.x) * (TWO_PI / 12.0);
                    normal = float3(cos(angle), 0, sin(angle));
                    local = float3(normal.x * 0.5, corner.y, normal.z * 0.5) * piece.size;
                    unit = 0;
                }

                float s = sin(piece.yaw);
                float c = cos(piece.yaw);
                float3 turned = float3(local.x * c + local.z * s, local.y, -local.x * s + local.z * c);

                float3 normalWS = float3(normal.x * c + normal.z * s, normal.y, -normal.x * s + normal.z * c);
                if (_PieceTurned > 0.5)
                {
                    float4 q = _PieceTurns[instanceID];
                    float3 pivot = float3(0, piece.size.y * 0.5, 0);
                    turned = Rotate(q, turned - pivot) + pivot;
                    normalWS = Rotate(q, normalWS);
                }

                Varyings output;
                output.positionWS = piece.position + turned;
                output.positionCS = OverlayClip(TransformWorldToHClip(output.positionWS));
                output.normalWS = normalWS;
                output.plate = unit.xy;
                output.color = piece.color;
                output.shape = piece.shape;
                output.id = instanceID + 1;
                return output;
            }

            half4 frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                OverlayFade(input.positionCS);
                // The inside of a tub faces the other way.
                float3 normalWS = front ? input.normalWS : -input.normalWS;
                // Round plates: cut the square to a disc, sides included.
                if (abs(input.shape - 1) < 0.5) clip(1.0 - length(input.plate));

                float3 clay = _Color.rgb * input.color.rgb * SkylineClayLight(normalWS, input.positionWS);
                float3 color = lerp(clay, input.color.rgb * 1.6, input.color.a);
                return SkylineFinish(color, input.positionWS);
            }

            // The piece's id (_CutoutIdBase + instance + 1), for the world cutout.
            float4 fragId(Varyings input) : SV_Target
            {
                OverlayFade(input.positionCS);
                if (_CutoutIdBase < 0.5) discard;
                if (abs(input.shape - 1) < 0.5) clip(1.0 - length(input.plate));

                return float4((_CutoutIdBase + input.id) / 65535.0, 0, 0, 1);
            }

        ENDHLSL

        Pass
        {
            Name "SkylinePiece"
            ZWrite On
            ZTest LEqual
            // Off for the open tubs, seen from inside too.
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            ENDHLSL
        }

        Pass
        {
            Name "SkylinePieceId"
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
