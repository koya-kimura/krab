Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborLeaf"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="TransparentCutout"
            "Queue"="AlphaTest"
        }

        HLSLINCLUDE



            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Shaders/WorldAtmosphere.hlsl"
            #include "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Shaders/WorldOverlay.hlsl"
            #include "ArborWind.hlsl"

            struct Leaf
            {
                float3 position;
                float size;
                float3 normal;
                float shade;
            };

            struct Instance
            {
                float4x4 objectToWorld;
                // x = brightness tint.
                float4 options;
            };

            StructuredBuffer<Leaf> _Leaves;
            StructuredBuffer<Instance> _Instances;
            // The trees in view, listed per variant by ArborForest each frame (indices into _Instances).
            StructuredBuffer<uint> _Visible;
            uint _LeafOffset;
            uint _InstanceOffset;
            // Added to the trees' ids: copies of trees (WorldArrangement) keep ids apart from the forest's.
            uint _TreeIdOffset;
            uint _LeafShape;
            float4 _Color;
            // x = opacity (0..1, drawn as a dither), y = translucency (light through leaves seen against it).
            float4 _LeafLook;

            static const float2 Corners[6] =
            {
                float2(-1, -1), float2(1, -1), float2(-1, 1),
                float2(-1, 1), float2(1, -1), float2(1, 1)
            };

            struct Varyings
            {
                // The tree's id (40000 + instance + 1), for the cutout (ArborCutoutFill)'s id pass.
                nointerpolation float treeId : TEXCOORD5;
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float shade : TEXCOORD3;
                // x = dither offset, so overlapping leaves do not cut out the same pixels; y = how far out in the
                // crown (outer leaves let more light through).
                float2 leafInfo : TEXCOORD4;
            };

            // Each leaf is a quad facing the camera, spun by a per-leaf angle so the flecks do not line up.
            Varyings vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                uint leafIndex = _LeafOffset + vertexID / 6;
                Leaf leaf = _Leaves[leafIndex];
                uint tree = _Visible[_InstanceOffset + instanceID];
                uint local = tree - _InstanceOffset;
                Instance instance = _Instances[tree];
                float2 corner = Corners[vertexID % 6];

                // Leaves ride on the swaying limbs and flutter: each one spins back and forth on its own beat.
                float leafPhase = ArborHash(float3(leafIndex, local, 4.1)) * 6.2831853;
                float flutter = sin(_ArborWindParams.z * (5.0 + leafPhase) + leafPhase) * _ArborWindDirection.w;
                float spin = ArborHash(float3(leafIndex, local, 0.37)) * 6.2831853 + flutter;
                float2 rotated = float2(corner.x * cos(spin) - corner.y * sin(spin),
                                        corner.x * sin(spin) + corner.y * cos(spin));
                float scale = length(instance.objectToWorld._m00_m10_m20);
                float3 center = mul(instance.objectToWorld, float4(leaf.position, 1)).xyz;
                center += ArborWindOffset(center, instance.objectToWorld._m03_m13_m23);
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;

                Varyings output;
                output.positionWS = center + (right * rotated.x + up * rotated.y) * leaf.size * scale;
                output.positionCS = OverlayClip(TransformWorldToHClip(output.positionWS));
                // Each leaf varies in brightness and tilt, so the crown reads as flecks rather than one smooth blob.
                float3 jitter = float3(ArborHash(float3(leafIndex, local, 1.9)),
                                       ArborHash(float3(leafIndex, local, 2.7)),
                                       ArborHash(float3(leafIndex, local, 3.3)));
                float3 normal = normalize(leaf.normal + (jitter - 0.5) * 1.6);
                output.normalWS = mul((float3x3)instance.objectToWorld, normal);
                output.uv = corner;
                output.shade = leaf.shade * instance.options.x * lerp(0.45, 1.4, jitter.x);
                output.leafInfo = float2(jitter.y, leaf.shade);
                output.treeId = 40000 + _TreeIdOffset + tree + 1;
                return output;
            }

            // Interleaved gradient noise: an even screen-space pattern for dithered transparency.
            float InterleavedGradientNoise(float2 pixel)
            {
                return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
            }

            half4 frag(Varyings input) : SV_Target
            {
                OverlayFade(input.positionCS);
                // 0 = disc, 1 = square, 2 = diamond.
                float2 uv = input.uv;
                float inside = _LeafShape == 0 ? 1.0 - dot(uv, uv)
                    : _LeafShape == 2 ? 1.0 - abs(uv.x) - abs(uv.y) : 1.0;
                clip(inside);

                // Dithered transparency keeps depth writes, so there is no sorting and depth of field still works.
                // Round shapes also thin out toward their edge.
                float edge = _LeafShape == 1 ? 1.0 : saturate(inside * 3.0);
                float dither = frac(InterleavedGradientNoise(input.positionCS.xy) + input.leafInfo.x);
                clip(_LeafLook.x * edge - dither - 1e-4);

                // Lit as one crown volume: the normal points out of the crown's center.
                float3 normal = normalize(input.normalWS);
                Light mainLight = GetMainLight();
                float wrapped = saturate(dot(normal, mainLight.direction) * 0.6 + 0.4);
                float3 light = ArborAmbient(normal.y * 0.5 + 0.5) + mainLight.color * wrapped * _ArborLightParams.y;
                light = OverlayLight(light, normal);
                light += WorldSpotLight(input.positionWS, normal, 0.4);

                // Looking toward the light, thin outer leaves glow with light passing through them.
                float3 view = normalize(input.positionWS - _WorldSpaceCameraPos);
                float through = pow(saturate(dot(view, mainLight.direction)), 4.0) * input.leafInfo.y;
                light += mainLight.color * through * _LeafLook.y * _ArborLightParams.y * OverlayWorld();
                float3 color = _Color.rgb * input.shade * light;
                return half4(ArborGrade(ArborApplyFog(color, input.positionWS)), 1);
            }

            // Same shape and clipping as the colors, but the tree's id, tested against the depth the colors left.
            float4 fragId(Varyings input) : SV_Target
            {
                frag(input);
                return float4(input.treeId / 65535.0, 0, 0, 1);
            }

        ENDHLSL

        Pass
        {
            Name "ArborLeaf"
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
            Name "ArborLeafId"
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
