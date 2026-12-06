Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborPostEffect"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
        }

        Pass
        {
            Name "ArborPostEffect"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off

            HLSLPROGRAM

            #pragma vertex Vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            // x = width, y = height, z = 1 / width, w = 1 / height of the camera's color target (pixels).
            float4 _SourceSize;
            // x = 1 for mosaic, y = cell size (pixels).
            float4 _Mosaic;
            // x = 1 for posterize, y = levels per channel.
            float4 _Posterize;
            // x = 1 for edges, y = threshold, z = width (pixels), w = edge-only amount (0 = over the image, 1 = paper).
            float4 _Edge;
            // rgb = line color, a = line strength.
            float4 _EdgeColor;
            float4 _PaperColor;

            // With the mosaic on, every lookup snaps to the center of its cell. Cells are square in pixels, so they
            // stay square at any aspect ratio, and they are centered on the screen so the grid does not drift.
            float2 MosaicUV(float2 uv)
            {
                if (_Mosaic.x < 0.5) return uv;

                float2 size = _SourceSize.xy;
                float cell = max(_Mosaic.y, 1.0);
                float2 pixel = uv * size - size * 0.5;
                pixel = (floor(pixel / cell) + 0.5) * cell + size * 0.5;
                return pixel / size;
            }

            float4 Scene(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, MosaicUV(uv), 0);
            }

            float Luma(float3 color)
            {
                return dot(sqrt(max(color, 0)), float3(0.2126, 0.7152, 0.0722));
            }

            // Sobel on brightness. Under the mosaic it steps a whole cell, so edges outline the cells' shapes
            // instead of every cell border.
            float EdgeAmount(float2 uv)
            {
                float stepPixels = max(_Edge.z, _Mosaic.x > 0.5 ? max(_Mosaic.y, 1.0) : 1.0);
                float2 d = _SourceSize.zw * stepPixels;
                float tl = Luma(Scene(uv + float2(-d.x, d.y)).rgb);
                float t = Luma(Scene(uv + float2(0, d.y)).rgb);
                float tr = Luma(Scene(uv + float2(d.x, d.y)).rgb);
                float l = Luma(Scene(uv + float2(-d.x, 0)).rgb);
                float r = Luma(Scene(uv + float2(d.x, 0)).rgb);
                float bl = Luma(Scene(uv + float2(-d.x, -d.y)).rgb);
                float b = Luma(Scene(uv + float2(0, -d.y)).rgb);
                float br = Luma(Scene(uv + float2(d.x, -d.y)).rgb);
                float gx = (tr + 2.0 * r + br) - (tl + 2.0 * l + bl);
                float gy = (tl + 2.0 * t + tr) - (bl + 2.0 * b + br);
                float magnitude = sqrt(gx * gx + gy * gy);
                return smoothstep(_Edge.y, _Edge.y * 1.5 + 1e-3, magnitude);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float4 scene = Scene(uv);
                float3 color = scene.rgb;

                // Posterize brightness only, in a gamma-like space so the steps are even to the eye. Stepping each
                // channel apart would break the near-grays of this palette into stray green and yellow bands.
                if (_Posterize.x > 0.5)
                {
                    float steps = max(_Posterize.y - 1.0, 1.0);
                    float3 g = sqrt(max(color, 0));
                    float luma = dot(g, float3(0.2126, 0.7152, 0.0722));
                    float stepped = floor(luma * steps + 0.5) / steps;
                    g = saturate(g * (stepped / max(luma, 1e-4)));
                    color = g * g;
                }

                if (_Edge.x > 0.5)
                {
                    color = lerp(color, _PaperColor.rgb, _Edge.w);
                    color = lerp(color, _EdgeColor.rgb, EdgeAmount(uv) * _EdgeColor.a);
                }

                return half4(color, scene.a);
            }

            ENDHLSL
        }
    }
}
