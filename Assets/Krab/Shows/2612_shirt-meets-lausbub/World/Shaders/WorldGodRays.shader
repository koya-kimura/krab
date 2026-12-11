Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/WorldGodRays"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Transparent"
            "Queue"="Transparent"
        }

        Pass
        {
            Name "WorldGodRays"
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend One One

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WorldAtmosphere.hlsl"

            // x = box size around the camera, y = top height, z = width, w = time.
            float4 _RayParams;
            // x = intensity (already faded by the pad), y = forward scattering, z = how often shafts come and go,
            // w = streaks along the shafts.
            float4 _RayLook;
            float4 _RayColor;
            // x = where up the shafts (a part of their height) they start fading out.
            float4 _RayFade;

            // A shaft is a long quad from the ground up toward the light: (across -1..1, along 0..1).
            static const float2 Corners[6] =
            {
                float2(-1, 0), float2(1, 0), float2(-1, 1),
                float2(-1, 1), float2(1, 0), float2(1, 1)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                // x = across, y = along, z = brightness of this shaft now, w = shaft seed.
                float4 shaft : TEXCOORD1;
            };

            // Shafts stand on the ground in a box that follows the camera (like the dust), leaning along the light.
            // Each one slowly fades in and out on its own cycle, so the light seems to move through the canopy.
            Varyings vert(uint vertexID : SV_VertexID)
            {
                uint id = vertexID / 6;
                float2 corner = Corners[vertexID % 6];
                float3 seed = float3(ArborHash(float3(id, 0.11, 7.7)), ArborHash(float3(id, 0.53, 3.1)),
                                     ArborHash(float3(id, 0.97, 5.9)));

                float box = _RayParams.x;
                float2 cell = seed.xy * box;
                float2 relative = frac((cell - _WorldSpaceCameraPos.xz) / box) * box - box * 0.5;
                float2 baseXZ = _WorldSpaceCameraPos.xz + relative;
                float3 base = float3(baseXZ.x, 0, baseXZ.y);

                // Fade near the box's edge, where a shaft wraps to the other side.
                float edge = 1.0 - smoothstep(0.3, 0.5, max(abs(relative.x), abs(relative.y)) / box);
                float cycle = 0.5 + 0.5 * sin(_RayParams.w * _RayLook.z * (0.6 + seed.z) + seed.x * 40.0);
                float alive = smoothstep(0.35, 0.9, cycle);

                Light mainLight = GetMainLight();
                float3 toLight = normalize(mainLight.direction);
                float reach = _RayParams.y / max(toLight.y, 0.15);
                // A low sun lays the shafts nearly flat, long across the view: they go as the sun sets.
                float lowSun = smoothstep(0.2, 0.45, toLight.y);
                float3 alongPoint = base + toLight * reach * corner.y;

                float3 toCamera = _WorldSpaceCameraPos - alongPoint;
                float3 across = normalize(cross(toLight, toCamera + float3(1e-4, 0, 0)));
                float width = _RayParams.z * lerp(0.4, 1.6, seed.y);

                Varyings output;
                output.positionWS = alongPoint + across * corner.x * width;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.shaft = float4(corner.x, corner.y, edge * alive * lowSun * lerp(0.5, 1.2, seed.z), seed.x);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float across = input.shaft.x;
                float along = input.shaft.y;

                // Soft across the shaft, faded at the ground and up in the canopy.
                float profile = pow(saturate(1.0 - abs(across)), 2.0);
                float ends = smoothstep(0.0, 0.12, along) * (1.0 - smoothstep(0.55, 1.0, along));
                // Gone well below their tops, by height, so no end shows whichever way they lean.
                float top = _RayParams.y;
                ends *= 1.0 - smoothstep(top * _RayFade.x, top * lerp(_RayFade.x, 1.0, 0.6), input.positionWS.y);

                // Streaks running along the shaft, drifting slowly.
                float streak = ArborValueNoise(float3(across * 3.0, along * 1.5 - _RayParams.w * 0.05,
                                                      input.shaft.w * 50.0));
                float streaks = lerp(1.0, streak * 1.6, _RayLook.w);

                // Much brighter when looking toward the light (forward scattering), like the dust.
                Light mainLight = GetMainLight();
                float3 view = normalize(input.positionWS - _WorldSpaceCameraPos);
                float facing = saturate(dot(view, mainLight.direction) * 0.5 + 0.5);
                float scatter = lerp(0.25, 1.0, pow(facing, 1.0 + _RayLook.y * 6.0));

                // Thick fog swallows far shafts.
                float fog = 1.0 - ArborFogAmount(input.positionWS) * 0.7;

                float amount = profile * ends * streaks * scatter * fog * input.shaft.z * _RayLook.x;
                return half4(mainLight.color * _RayColor.rgb * amount, 0);
            }

            ENDHLSL
        }
    }
}
