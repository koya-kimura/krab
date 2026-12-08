Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborLayerEffects"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
        }

        // The composed frame with each layer's effects: layer 0 the background, 1 the subjects, mixed by the layer
        // mask (R = subject coverage, G = kind + 1 over 8). Per layer: stretch and mosaic move where it reads, then
        // lines, posterize, mono, negative, fill and outline change the color.
        Pass
        {
            Name "ArborLayerEffects"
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

            TEXTURE2D(_ArborLayerMask);
            // Set by the compose pass: the size of the frame (pixels).
            float4 _ArborFillIdsSize;
            // Per layer. x = 0 off, else 1 + reach (how many strips away the column may be read), y = strip width (px),
            // z = share of the strips drawn out, w = seed.
            float4 _LayerStretch[2];
            // x = mosaic cell (px, 0 off), y = posterize levels (0 off), z = mono, w = negative.
            float4 _LayerLook[2];
            // x = lines on, y = threshold, z = width (px), w = paper under the lines.
            float4 _LayerEdge[2];
            // x = fill amount (0 off), y = outline width (px, 0 off).
            float4 _LayerFill[2];
            float4 _LineColor;
            float4 _PaperColor;
            float4 _FillColor;
            // y = color mode (0 palette, 1 per kind).
            float4 _FillPick;
            float4 _FillKindColors[6];
            // 1 when the frame holds sRGB-encoded colors (after post-processing into an 8-bit target).
            float _ArborColorEncoded;

            float3 Encode(float3 color)
            {
                return _ArborColorEncoded > 0.5 ? LinearToSRGB(color) : color;
            }

            // Toward the eye's brightness steps: the frame as it is when encoded, else roughly encoded.
            float3 Perceptual(float3 color)
            {
                return _ArborColorEncoded > 0.5 ? max(color, 0.0) : sqrt(max(color, 0.0));
            }

            float3 Physical(float3 color)
            {
                return _ArborColorEncoded > 0.5 ? color : color * color;
            }

            float Hash(uint a, uint b)
            {
                uint x = a * 9781u + b * 6271u + 1013u;
                x ^= x >> 16;
                x *= 0x7feb352du;
                x ^= x >> 15;
                x *= 0x846ca68bu;
                x ^= x >> 16;
                return (x & 0xFFFFFF) / 16777216.0;
            }

            float2 Size()
            {
                return _ArborFillIdsSize.xy;
            }

            // Vertical strips; a chosen one reads one column all across, so the picture is drawn out sideways. The
            // column may be up to reach strips away, so the streaks carry colors from elsewhere.
            float2 Stretch(int layer, float2 uv, out bool stretched)
            {
                stretched = false;
                float4 stretch = _LayerStretch[layer];
                if (stretch.x < 0.5) return uv;

                float2 size = Size();
                float width = max(stretch.y, 1.0);
                uint strip = (uint)floor(uv.x * size.x / width);
                uint seed = (uint)stretch.w;
                if (Hash(strip, seed * 3u) >= stretch.z) return uv;

                float reach = stretch.x - 1.0;
                float from = strip + floor((Hash(strip, seed * 3u + 2u) * 2.0 - 1.0) * (reach + 0.999));
                float column = from * width + floor(Hash(strip, seed * 3u + 1u) * width);
                stretched = true;
                return float2((clamp(column, 0.0, size.x - 1.0) + 0.5) / size.x, uv.y);
            }

            // Then the mosaic snaps to square cells centered on the screen.
            float2 Move(int layer, float2 uv)
            {
                bool stretched;
                uv = Stretch(layer, uv, stretched);
                float cell = _LayerLook[layer].x;
                if (cell > 0.5)
                {
                    float2 size = Size();
                    float2 pixel = uv * size - size * 0.5;
                    pixel = (floor(pixel / cell) + 0.5) * cell + size * 0.5;
                    uv = pixel / size;
                }

                return uv;
            }

            float4 Read(int layer, float2 uv)
            {
                return SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_PointClamp, Move(layer, uv), 0);
            }

            float Luma(float3 color)
            {
                return dot(Perceptual(color), float3(0.2126, 0.7152, 0.0722));
            }

            // Sobel on brightness; under the mosaic it steps a whole cell, so the lines outline the cells' shapes.
            float EdgeAmount(int layer, float2 uv)
            {
                float4 edge = _LayerEdge[layer];
                float stepPixels = max(edge.z, max(_LayerLook[layer].x, 1.0));
                float2 d = stepPixels / Size();
                float tl = Luma(Read(layer, uv + float2(-d.x, d.y)).rgb);
                float t = Luma(Read(layer, uv + float2(0.0, d.y)).rgb);
                float tr = Luma(Read(layer, uv + float2(d.x, d.y)).rgb);
                float l = Luma(Read(layer, uv + float2(-d.x, 0.0)).rgb);
                float r = Luma(Read(layer, uv + float2(d.x, 0.0)).rgb);
                float bl = Luma(Read(layer, uv + float2(-d.x, -d.y)).rgb);
                float b = Luma(Read(layer, uv + float2(0.0, -d.y)).rgb);
                float br = Luma(Read(layer, uv + float2(d.x, -d.y)).rgb);
                float gx = (tr + 2.0 * r + br) - (tl + 2.0 * l + bl);
                float gy = (tl + 2.0 * t + tr) - (bl + 2.0 * b + br);
                return smoothstep(edge.y, edge.y * 1.5 + 1e-3, sqrt(gx * gx + gy * gy));
            }

            float2 MaskAt(int2 pixel)
            {
                pixel = clamp(pixel, int2(0, 0), int2(Size()) - 1);
                return LOAD_TEXTURE2D(_ArborLayerMask, pixel).rg;
            }

            float3 ColorOf(float kindValue)
            {
                int kind = (int)round(kindValue * 8.0) - 1;
                if (_FillPick.y < 0.5 || kind < 0) return Encode(_FillColor.rgb);

                return Encode(_FillKindColors[min(kind, 5)].rgb);
            }

            // On the subject layer, inside it within the width of its edge; on the background, outside it. kindValue
            // is the subject's there.
            float Outline(int layer, int2 pixel, float2 mask, out float kindValue)
            {
                kindValue = mask.y;
                int width = (int)round(_LayerFill[layer].y);
                if (width <= 0) return 0.0;

                bool inside = mask.x > 0.5;
                if (inside != (layer == 1)) return 0.0;

                int2 directions[8] =
                {
                    int2(1, 0), int2(-1, 0), int2(0, 1), int2(0, -1), int2(1, 1), int2(-1, 1), int2(1, -1), int2(-1, -1)
                };
                for (int i = 0; i < 8; i++)
                {
                    float2 other = MaskAt(pixel + directions[i] * width);
                    if ((other.x > 0.5) == inside) continue;

                    if (!inside) kindValue = other.y;
                    return 1.0;
                }

                return 0.0;
            }

            float3 Effect(int layer, float2 uv, int2 pixel, float2 mask)
            {
                float4 look = _LayerLook[layer];
                float4 edge = _LayerEdge[layer];
                float3 color = Read(layer, uv).rgb;

                // Brightness only, in a gamma-like space, so near-grays do not break into stray colored bands.
                if (look.y > 0.5)
                {
                    float steps = max(look.y - 1.0, 1.0);
                    float3 g = Perceptual(color);
                    float luma = dot(g, float3(0.2126, 0.7152, 0.0722));
                    float stepped = floor(luma * steps + 0.5) / steps;
                    g = saturate(g * (stepped / max(luma, 1e-4)));
                    color = Physical(g);
                }

                if (look.z > 0.5)
                {
                    float luma = dot(color, float3(0.2126, 0.7152, 0.0722));
                    color = luma.xxx;
                }

                if (look.w > 0.5) color = 1.0 - saturate(color);

                float fill = _LayerFill[layer].x;
                if (fill > 0.0) color = lerp(color, ColorOf(layer == 1 ? mask.y : 0.0), fill);

                if (edge.x > 0.5)
                {
                    color = lerp(color, Encode(_PaperColor.rgb), edge.w);
                    color = lerp(color, Encode(_LineColor.rgb), EdgeAmount(layer, uv));
                }

                float kindValue;
                float outline = Outline(layer, pixel, mask, kindValue);
                return lerp(color, ColorOf(kindValue), outline);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                int2 pixel = int2(uv * Size());
                float2 mask = MaskAt(pixel);
                float alpha = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_PointClamp, uv, 0).a;

                float3 background = 0.0;
                if (mask.x < 1.0)
                {
                    background = Effect(0, uv, pixel, mask);

                    // A background streak whose column crosses a subject draws the subject out, as it looks.
                    bool stretched;
                    float2 source = Stretch(0, uv, stretched);
                    int2 sourcePixel = int2(source * Size());
                    float2 sourceMask = MaskAt(sourcePixel);
                    if (stretched && sourceMask.x > 0.0)
                        background = lerp(background, Effect(1, source, sourcePixel, sourceMask), sourceMask.x);
                }

                float3 subject = mask.x > 0.0 ? Effect(1, uv, pixel, mask) : 0.0;
                return half4(lerp(background, subject, mask.x), alpha);
            }

            ENDHLSL
        }
    }
}
