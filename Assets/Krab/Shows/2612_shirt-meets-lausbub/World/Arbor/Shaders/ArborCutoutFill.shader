Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborCutoutFill"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
        }

        // After the screen effects: the frame and the layer mask (R = how much of the pixel is the subject layer,
        // G = its kind + 1 over 8, 0 for none), from the chosen subjects found by the id texture. 動: the frame as it
        // is, the chosen subjects in place. 静: per screen region, the frame as it is, holes in the color under the
        // subjects shifted, or the shifted subjects on the plain color. ArborLayerEffects reads both.
        Pass
        {
            Name "ArborCutoutFill"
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

            TEXTURE2D(_ArborFillIds);
            float4 _ArborFillIdsSize;
            // y = share of the subjects chosen.
            float4 _FillParams;
            float4 _FillColor;
            // x = which subjects the share picks (changed by the pad), y = color mode (0 palette, 1 per kind).
            float4 _FillPick;
            // Kinds on (1) or off (0): animals, sea life, cars, buckets; then buildings, trees.
            float4 _FillKinds;
            float4 _FillScenicKinds;
            float4 _FillKindColors[6];
            // x = 静 (0 / 1), y = shift of all together (share of the width), z = layout (0 whole, 1 left | right,
            // 2 top / bottom, 3 quarters), w = scattered (each subject its own offset, below).
            float4 _Still;
            // x = how many of the scattered subjects are set.
            float4 _StillInfo;
            // Per scattered subject, biggest first: (id, offset x, offset y in pixels, -), and its box where it was
            // (min x, min y, max x, max y in pixels, max exclusive).
            float4 _StillSubjects[64];
            float4 _StillBoxes[64];
            // Treatment per region (0 as it is, 1 holes, 2 plain color), in reading order.
            float4 _StillRegions;

            // Which subjects the share picks: the same integer hash as ArborCutoutFill.PickValue.
            float Pick(float id)
            {
                uint x = (uint)id * 9781u + (uint)round(_FillPick.x) * 6271u;
                x ^= x >> 16;
                x *= 0x7feb352du;
                x ^= x >> 15;
                x *= 0x846ca68bu;
                x ^= x >> 16;
                return (x & 0xFFFFFF) / 16777216.0;
            }

            float IdAt(int2 pixel)
            {
                if (any(pixel < 0) || any(pixel >= int2(_ArborFillIdsSize.xy))) return 0.0;

                return round(LOAD_TEXTURE2D(_ArborFillIds, pixel).r * 65535.0);
            }

            // Softened over the neighbours: how much of the pixel is the subject.
            float CoverageOf(int2 pixel, float id)
            {
                float sum = IdAt(pixel) == id ? 4.0 : 0.0;
                sum += IdAt(pixel + int2(1, 0)) == id ? 1.0 : 0.0;
                sum += IdAt(pixel - int2(1, 0)) == id ? 1.0 : 0.0;
                sum += IdAt(pixel + int2(0, 1)) == id ? 1.0 : 0.0;
                sum += IdAt(pixel - int2(0, 1)) == id ? 1.0 : 0.0;
                return saturate(sum / 8.0 * 1.6);
            }

            // The kind (0..5, as WorldCutoutIds) of a chosen subject at the pixel, or -1.
            int ChosenKind(int2 pixel)
            {
                if (any(pixel < 0) || any(pixel >= int2(_ArborFillIdsSize.xy))) return -1;

                float id = round(LOAD_TEXTURE2D(_ArborFillIds, pixel).r * 65535.0);
                if (id < 0.5) return -1;

                int kind = id < 10000.0 ? 0 : id < 14000.0 ? 1 : id < 16000.0 ? 2 : id < 20000.0 ? 3 : id < 40000.0 ? 4 : 5;
                float on = kind < 4 ? _FillKinds[kind] : _FillScenicKinds[kind - 4];
                if (on < 0.5) return -1;

                return Pick(id) < _FillParams.y ? kind : -1;
            }

            // Softened over the neighbours so the shapes keep a clean edge; kind is any chosen one found.
            float Coverage(int2 pixel, out int kind)
            {
                int2 offsets[4] = { int2(1, 0), int2(-1, 0), int2(0, 1), int2(0, -1) };
                kind = ChosenKind(pixel);
                float sum = kind >= 0 ? 4.0 : 0.0;
                for (int i = 0; i < 4; i++)
                {
                    int neighbour = ChosenKind(pixel + offsets[i]);
                    if (neighbour < 0) continue;

                    sum += 1.0;
                    if (kind < 0) kind = neighbour;
                }

                return saturate(sum / 8.0 * 1.6);
            }

            // 1 when the frame holds sRGB-encoded colors (after post-processing into an 8-bit target).
            float _ArborColorEncoded;

            float3 Encode(float3 color)
            {
                return _ArborColorEncoded > 0.5 ? LinearToSRGB(color) : color;
            }

            float3 ColorOf(int kind)
            {
                return Encode(_FillPick.y > 0.5 && kind >= 0 ? _FillKindColors[kind].rgb : _FillColor.rgb);
            }

            // The kind as the mask's G: (kind + 1) / 8, 0 for none.
            float KindValue(int kind)
            {
                return kind >= 0 ? (kind + 1) / 8.0 : 0.0;
            }

            float KindOf(float id)
            {
                int kind = id < 10000.0 ? 0 : id < 14000.0 ? 1 : id < 16000.0 ? 2 : id < 20000.0 ? 3 : id < 40000.0 ? 4 : 5;
                return KindValue(kind);
            }

            int Region(float2 uv)
            {
                int layout = (int)round(_Still.z);
                bool right = uv.x >= 0.5;
                bool bottom = uv.y < 0.5;
                if (layout == 1) return right ? 1 : 0;
                if (layout == 2) return bottom ? 1 : 0;
                if (layout == 3) return (bottom ? 2 : 0) + (right ? 1 : 0);
                return 0;
            }

            // Each found subject moved by its own offset, the smaller (later) in front; a chosen subject not found
            // (smaller than those kept) stays where it was.
            float3 Scattered(float2 uv, float4 color, int2 pixel, float3 background, out float2 mask)
            {
                float3 result = background;
                mask = 0.0;
                float ownId = IdAt(pixel);
                bool ownFound = false;
                int count = (int)_StillInfo.x;
                for (int i = 0; i < count; i++)
                {
                    float4 subject = _StillSubjects[i];
                    ownFound = ownFound || subject.x == ownId;
                    int2 source = pixel - int2(subject.yz);
                    float4 box = _StillBoxes[i];
                    if (source.x < box.x - 1 || source.y < box.y - 1 || source.x > box.z || source.y > box.w) continue;

                    float cover = CoverageOf(source, subject.x);
                    if (cover <= 0.0) continue;

                    float2 sourceUv = (float2(source) + 0.5) / _ArborFillIdsSize.xy;
                    float3 moved = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, sourceUv, 0).rgb;
                    result = lerp(result, moved, cover);
                    mask = float2(lerp(mask.x, 1.0, cover), cover > 0.5 ? KindOf(subject.x) : mask.y);
                }

                int ownKind;
                float own = Coverage(pixel, ownKind);
                if (!ownFound && ownKind >= 0 && ownId > 0.5)
                {
                    result = lerp(result, color.rgb, own);
                    mask = float2(lerp(mask.x, 1.0, own), own > 0.5 ? KindValue(ownKind) : mask.y);
                }

                return result;
            }

            struct Output
            {
                half4 color : SV_Target0;
                half2 mask : SV_Target1;
            };

            Output Make(float3 rgb, float alpha, float2 mask)
            {
                Output output;
                output.color = half4(rgb, alpha);
                output.mask = half2(mask);
                return output;
            }

            // The chosen subjects where they are.
            Output InPlace(float4 color, int2 pixel)
            {
                int kind;
                float cover = Coverage(pixel, kind);
                return Make(color.rgb, color.a, float2(cover, KindValue(kind)));
            }

            Output Still(float2 uv, float4 color, int2 pixel)
            {
                float treatment = _StillRegions[Region(uv)];
                if (treatment < 0.5) return InPlace(color, pixel);

                float3 background = Encode(_FillColor.rgb);
                if (treatment < 1.5)
                {
                    int kind;
                    float hole = Coverage(pixel, kind);
                    background = lerp(color.rgb, ColorOf(kind), hole);
                }

                float2 mask;
                if (_Still.w > 0.5)
                {
                    float3 scattered = Scattered(uv, color, pixel, background, mask);
                    return Make(scattered, color.a, mask);
                }

                // The subjects as they were, shifted sideways over it.
                float shift = _Still.y;
                int2 source = pixel - int2((int)round(shift * _ArborFillIdsSize.x), 0);
                int sourceKind;
                float subject = Coverage(source, sourceKind);
                float3 shifted = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, uv - float2(shift, 0.0), 0).rgb;
                return Make(lerp(background, shifted, subject), color.a, float2(subject, KindValue(sourceKind)));
            }

            Output frag(Varyings input)
            {
                float4 color = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, input.texcoord, 0);
                int2 pixel = int2(input.texcoord * _ArborFillIdsSize.xy);
                if (_Still.x > 0.5) return Still(input.texcoord, color, pixel);

                return InPlace(color, pixel);
            }

            ENDHLSL
        }
    }
}
