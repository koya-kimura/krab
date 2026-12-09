Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborGrass"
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
            Name "ArborGrass"
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Krab/Shows/2612_shirt-meets-lausbub/World/Shaders/WorldAtmosphere.hlsl"
            #include "ArborWind.hlsl"
            #include "ArborPath.hlsl"

            #define VERTICES_PER_BLADE 9

            // x = blades per side of the grid, y = radius around the camera, z = blade height, w = height jitter.
            float4 _GrassGrid;
            // x = inner radius of the ring of forest (no grass inside it, where the city is), y = outer; set by
            // ArborForest. x = 0 for a full disc.
            float4 _ArborForestRing;
            // x = blade width, y = lean, z = patchiness (0 = even), w = patch scale (per world unit).
            float4 _GrassShape;
            // x = wind strength, y = time.
            float4 _GrassWind;
            float4 _Color;
            float4 _TipColor;

            // A blade is a tapered strip of two quads bending toward its tip: (side -1..1, height 0..1).
            static const float2 Corners[VERTICES_PER_BLADE] =
            {
                float2(-1, 0), float2(1, 0), float2(-0.6, 0.5),
                float2(-0.6, 0.5), float2(1, 0), float2(0.6, 0.5),
                float2(-0.6, 0.5), float2(0.6, 0.5), float2(0, 1)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                // x = height along the blade (0 root, 1 tip), y = brightness.
                float2 blade : TEXCOORD2;
            };

            // Blades sit one per cell of a world-aligned grid centered on the camera, so they stay put while the
            // camera moves and the grid only ever covers the ground nearby. Nothing is stored.
            Varyings vert(uint vertexID : SV_VertexID)
            {
                uint id = vertexID / VERTICES_PER_BLADE;
                float2 corner = Corners[vertexID % VERTICES_PER_BLADE];
                float side = _GrassGrid.x;
                float cellSize = 2.0 * _GrassGrid.y / side;
                float2 cameraCell = floor(_WorldSpaceCameraPos.xz / cellSize);
                float2 cell = cameraCell + float2(id % (uint)side, id / (uint)side) - floor(side * 0.5);

                float3 seed = float3(ArborHash(float3(cell, 0.17)), ArborHash(float3(cell, 0.59)),
                                     ArborHash(float3(cell, 0.83)));
                float2 rootXZ = (cell + seed.xy) * cellSize;
                float3 root = float3(rootXZ.x, 0, rootXZ.y);

                // Patches of tall grass and bare ground, and a round edge that fades into the fog.
                float distance = length(rootXZ - _WorldSpaceCameraPos.xz);
                float edge = 1.0 - smoothstep(0.7, 1.0, distance / _GrassGrid.y);
                if (_ArborForestRing.x > 0) edge *= smoothstep(_ArborForestRing.x, _ArborForestRing.x + 12.0, length(rootXZ));
                float patch = ArborFbm(float3(rootXZ * _GrassShape.w, 3.1));
                float patchHeight = lerp(1.0, smoothstep(0.3, 0.7, patch), _GrassShape.z);
                float height = _GrassGrid.z * (1.0 + (seed.z - 0.5) * 2.0 * _GrassGrid.w) * patchHeight * edge;

                // None on the path.
                height *= 1.0 - ArborPathMask(rootXZ, _ArborPathGrassMargin);

                // Each blade leans its own way and sways in the wind, more toward the tip.
                float leanAngle = seed.x * 6.2831853;
                float2 lean = float2(cos(leanAngle), sin(leanAngle)) * _GrassShape.y;
                // With an ArborWind in the scene, the grass follows its direction, strength and gusts: waves roll
                // downwind across the field, and each blade flutters a little on its own.
                bool forestWind = _ArborWindParams.w > 0;
                float2 windDirection = forestWind ? _ArborWindDirection.xy : float2(0.93, 0.37);
                float windTime = forestWind ? _ArborWindParams.z : _GrassWind.y;
                float strength = _GrassWind.x * (forestWind ? _ArborWindStrength : 1.0) * ArborWindGust(rootXZ);
                float wave = 0.5 + 0.5 * sin(dot(rootXZ, windDirection) * 0.45 - windTime * 2.4 + seed.y * 0.8);
                float sway = (0.3 + 0.7 * wave * wave) * strength;
                float2 flutter = float2(-windDirection.y, windDirection.x) *
                    sin(windTime * 7.0 + seed.x * 40.0) * 0.12 * strength;
                float bend = corner.y * corner.y;
                float2 tip = lean + windDirection * sway + flutter;
                float3 tipOffset = float3(tip.x, 0, tip.y) * bend * height;

                // The width faces the camera around the blade's own axis, so a blade never vanishes edge-on.
                float3 toCamera = _WorldSpaceCameraPos - root;
                float3 across = normalize(cross(float3(0, 1, 0), toCamera + float3(1e-4, 0, 0)));
                float3 position = root + float3(0, corner.y * height, 0) + tipOffset +
                    across * corner.x * _GrassShape.x * (0.5 + seed.y);

                Varyings output;
                output.positionWS = position;
                output.positionCS = TransformWorldToHClip(position);
                output.normalWS = normalize(float3(0, 1, 0) + normalize(toCamera) * 0.5);
                output.blade = float2(corner.y, lerp(0.6, 1.3, seed.y));
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                Light mainLight = GetMainLight();
                float wrapped = saturate(dot(normal, mainLight.direction) * 0.5 + 0.5);
                float3 light = ArborAmbient(0.5) + mainLight.color * wrapped * _ArborLightParams.y;
                light += WorldSpotLight(input.positionWS, normal, 0.5);
                float3 albedo = lerp(_Color.rgb, _TipColor.rgb, input.blade.x) * input.blade.y;
                return half4(ArborGrade(ArborApplyFog(albedo * light, input.positionWS)), 1);
            }

            ENDHLSL
        }
    }
}
