Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborLayerEffects"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
        }

        HLSLINCLUDE

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        // Set by the pass: the subjects' ids (one per object, 0 for none), the camera's depth, the frame's size.
        TEXTURE2D(_ArborFillIds);
        TEXTURE2D_FLOAT(_ArborDepth);
        float4 _ArborFillIdsSize;
        // 1 when the frame holds sRGB-encoded colors (after post-processing into an 8-bit target).
        float _ArborColorEncoded;

        float4 _Palette[5];
        // x = colors in the palette, y = the plain background's color (index, -1 none), z = seed of the objects' colors.
        float4 _PaletteInfo;

        float3 Encode(float3 color)
        {
            return _ArborColorEncoded > 0.5 ? LinearToSRGB(color) : color;
        }

        float3 BackgroundColor()
        {
            return Encode(_Palette[clamp((int)_PaletteInfo.y, 0, 4)].rgb);
        }

        ENDHLSL

        // The look: each pixel reads from a point that the stretch (background only) and the mosaic move; there the
        // object's id gives its palette color, shaded by the depth's slope, its outline and whether it is a subject.
        // MRT 1 is the layer mask (1 where the subject layer is).
        Pass
        {
            Name "ArborLook"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off

            HLSLPROGRAM

            #pragma vertex Vert
            #pragma fragment frag
            #pragma target 4.5

            // x = amount (0 off), y = how dark the shade, z = shade steps (0 smooth), w = how much of the frame's own
            // light and texture shows through the paint.
            float4 _Paint;
            // x = outline width (px, 0 off), y = lines by brightness on, z = their threshold, w = color (0 line, 1 object).
            float4 _Lines;
            float4 _LineColor;
            // x = base cell (px, 0 off), y = random offset (px), z = seed, w = how much each cell's tone varies.
            float4 _Mosaic;
            // x = 0 off, else 1 + reach (how many strips away the column may be read), y = strip width (px),
            // z = share of the strips drawn out, w = seed.
            float4 _Stretch;
            // Kinds in the subject layer: animals, sea life, cars, buckets; then buildings, trees.
            float4 _SubjectKinds;
            float4 _SubjectScenicKinds;
            // x = which subjects the share picks, y = the share.
            float4 _SubjectPick;
            float4x4 _InverseProjection;

            struct Output
            {
                half4 color : SV_Target0;
                half mask : SV_Target1;
            };

            uint Bits(float value)
            {
                return (uint)round(value);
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

            int2 Clamp(int2 pixel)
            {
                return clamp(pixel, int2(0, 0), int2(Size()) - 1);
            }

            float IdAt(int2 pixel)
            {
                return round(LOAD_TEXTURE2D(_ArborFillIds, Clamp(pixel)).r * 65535.0);
            }

            float3 ColorAt(int2 pixel)
            {
                return LOAD_TEXTURE2D(_BlitTexture, Clamp(pixel)).rgb;
            }

            float Luma(float3 color)
            {
                float3 g = _ArborColorEncoded > 0.5 ? max(color, 0.0) : sqrt(max(color, 0.0));
                return dot(g, float3(0.2126, 0.7152, 0.0722));
            }

            // As ArborCutoutFill says: the kinds on, and a share of their subjects.
            bool IsSubject(float id)
            {
                if (id < 0.5) return false;

                int kind = id < 10000.0 ? 0 : id < 14000.0 ? 1 : id < 16000.0 ? 2 : id < 20000.0 ? 3 : id < 40000.0 ? 4 : 5;
                float on = kind < 4 ? _SubjectKinds[kind] : _SubjectScenicKinds[kind - 4];
                return on > 0.5 && Hash(Bits(id), Bits(_SubjectPick.x) + 7u) < _SubjectPick.y;
            }

            // Mosaic: each object one of five sizes, base + random * (1, 0.5, 0, -0.5, -1), the largest first. The
            // background (no id) keeps the base.
            int Level(float id)
            {
                if (id < 0.5 || _Mosaic.y <= 0.0) return 2;

                return min((int)floor(Hash(Bits(id), Bits(_Mosaic.z) * 7u + 11u) * 5.0), 4);
            }

            float CellSize(int level)
            {
                return max(1.0, round(_Mosaic.x + _Mosaic.y * (1.0 - level * 0.5)));
            }

            // The center of the cell of size s around the point (px), cells centered on the screen.
            int2 Snap(float2 position, float size)
            {
                if (size <= 1.0) return int2(floor(position));

                float2 center = Size() * 0.5;
                return Clamp(int2(floor((floor((position - center) / size) + 0.5) * size + center)));
            }

            // Where the point reads from: the center of the largest cell whose object has that cell's size, so every
            // object keeps its own cells and a blocky edge.
            int2 Resolve(float2 position)
            {
                if (_Mosaic.x <= 0.0) return int2(floor(position));

                [unroll]
                for (int level = 0; level < 5; level++)
                {
                    int2 cell = Snap(position, CellSize(level));
                    if (Level(IdAt(cell)) == level) return cell;
                }

                return Snap(position, CellSize(Level(IdAt(int2(floor(position))))));
            }

            // Vertical strips; a chosen one reads one column all across, up to reach strips away.
            float2 Stretch(float2 position)
            {
                if (_Stretch.x < 0.5) return position;

                float width = max(_Stretch.y, 1.0);
                uint strip = (uint)floor(position.x / width);
                uint seed = Bits(_Stretch.w);
                if (Hash(strip, seed * 3u) >= _Stretch.z) return position;

                float reach = _Stretch.x - 1.0;
                float from = strip + floor((Hash(strip, seed * 3u + 2u) * 2.0 - 1.0) * (reach + 0.999));
                float column = from * width + floor(Hash(strip, seed * 3u + 1u) * width);
                return float2(clamp(column, 0.0, Size().x - 1.0) + 0.5, position.y);
            }

            float3 ViewPosition(int2 pixel)
            {
                pixel = Clamp(pixel);
                float2 uv = (pixel + 0.5) / Size();
                float4 view = mul(_InverseProjection, float4(uv * 2.0 - 1.0, LOAD_TEXTURE2D(_ArborDepth, pixel).r, 1.0));
                return view.xyz / view.w;
            }

            // From the depth around, the side nearer in depth (and of the same object), facing the camera.
            float3 Normal(int2 pixel, float id)
            {
                float3 center = ViewPosition(pixel);
                float3 right = ViewPosition(pixel + int2(1, 0));
                float3 left = ViewPosition(pixel - int2(1, 0));
                float3 up = ViewPosition(pixel + int2(0, 1));
                float3 down = ViewPosition(pixel - int2(0, 1));
                bool useRight = IdAt(pixel + int2(1, 0)) == id &&
                    (IdAt(pixel - int2(1, 0)) != id || abs(right.z - center.z) < abs(center.z - left.z));
                bool useUp = IdAt(pixel + int2(0, 1)) == id &&
                    (IdAt(pixel - int2(0, 1)) != id || abs(up.z - center.z) < abs(center.z - down.z));
                float3 dx = useRight ? right - center : center - left;
                float3 dy = useUp ? up - center : center - down;
                float3 normal = normalize(cross(dx, dy) + 1e-6);
                return dot(normal, -center) < 0.0 ? -normal : normal;
            }

            float3 PaletteColor(float id)
            {
                int count = max((int)_PaletteInfo.x, 1);
                int background = (int)_PaletteInfo.y;
                bool skip = background >= 0 && count > 1;
                int available = skip ? count - 1 : count;
                int index = min((int)floor(Hash(Bits(id), Bits(_PaletteInfo.z) * 5u + 3u) * available), available - 1);
                if (skip && index >= background) index++;
                return Encode(_Palette[index].rgb);
            }

            // Lit from above left and a little from the front, the turn from light to shade made sharp, in steps; then
            // the frame's own brightness there (its light, texture and the cell's) pushed apart around the middle, so
            // each mosaic cell keeps its own tone.
            float Light(int2 pixel, float id, float3 source)
            {
                float3 normal = Normal(pixel, id);
                float lit = smoothstep(0.3, 0.7, dot(normal, normalize(float3(-0.7, 0.55, 0.45))) * 0.5 + 0.5);
                float steps = _Paint.z;
                if (steps > 0.5) lit = floor(lit * steps + 0.5) / steps;
                float light = lerp(1.0 - _Paint.y, 1.0, lit);
                float own = 1.0 + (Luma(source) - 0.6) * 2.5 * _Paint.w;
                return light * clamp(own, 0.15, 1.6);
            }

            // Where this object meets another (drawn on the front one) or the background, within the width.
            bool Outline(float2 position, float id, float depth)
            {
                float width = _Lines.x;
                if (width <= 0.0 || id < 0.5) return false;

                float2 directions[4] = { float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1) };
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    int2 cell = Resolve(position + directions[i] * width);
                    float other = IdAt(cell);
                    if (other == id) continue;
                    if (other < 0.5 || depth >= ViewPosition(cell).z) return true;
                }

                return false;
            }

            // Sobel on brightness; under the mosaic it steps a whole base cell, so the lines follow the cells.
            float Edge(float2 position)
            {
                if (_Lines.y < 0.5) return 0.0;

                float step = _Mosaic.x > 0.0 ? max(_Mosaic.x, 1.0) : 1.0;
                float tl = Luma(ColorAt(Resolve(position + float2(-step, step))));
                float t = Luma(ColorAt(Resolve(position + float2(0.0, step))));
                float tr = Luma(ColorAt(Resolve(position + float2(step, step))));
                float l = Luma(ColorAt(Resolve(position + float2(-step, 0.0))));
                float r = Luma(ColorAt(Resolve(position + float2(step, 0.0))));
                float bl = Luma(ColorAt(Resolve(position + float2(-step, -step))));
                float b = Luma(ColorAt(Resolve(position + float2(0.0, -step))));
                float br = Luma(ColorAt(Resolve(position + float2(step, -step))));
                float gx = (tr + 2.0 * r + br) - (tl + 2.0 * l + bl);
                float gy = (tl + 2.0 * t + tr) - (bl + 2.0 * b + br);
                return smoothstep(_Lines.z, _Lines.z * 1.5 + 1e-3, sqrt(gx * gx + gy * gy));
            }

            Output frag(Varyings input)
            {
                int2 pixel = int2(input.texcoord * Size());
                float2 position = pixel + 0.5;
                if (!IsSubject(IdAt(pixel))) position = Stretch(position);

                int2 cell = Resolve(position);
                float id = IdAt(cell);
                float3 color = ColorAt(cell);
                float alpha = LOAD_TEXTURE2D(_BlitTexture, Clamp(pixel)).a;

                if (id > 0.5 && _Paint.x > 0.0)
                {
                    // Under the mosaic each cell its own tone, so the cells read on flat faces too.
                    float tone = 1.0;
                    if (_Mosaic.x > 0.0)
                        tone += (Hash((uint)cell.x * 73856093u ^ (uint)cell.y * 19349663u, Bits(_Mosaic.z)) - 0.5) * _Mosaic.w;
                    color = lerp(color, PaletteColor(id) * Light(cell, id, color) * tone, _Paint.x);
                }
                else if (id < 0.5 && _PaletteInfo.y >= 0.0)
                    color = BackgroundColor();

                float3 lineColor = _Lines.w > 0.5 && id > 0.5 ? PaletteColor(id) : Encode(_LineColor.rgb);
                color = lerp(color, lineColor, Edge(position));
                if (Outline(position, id, ViewPosition(cell).z)) color = lineColor;

                Output output;
                output.color = half4(color, alpha);
                output.mask = IsSubject(id) ? 1.0 : 0.0;
                return output;
            }

            ENDHLSL
        }

        // Held frames: x = 1 the whole frame kept, 2 the background kept under the subjects as they are, 3 the
        // subjects kept over the background as it is (where the subjects are now and were not, the plain color if
        // on, else the frame as it is).
        Pass
        {
            Name "ArborHold"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off

            HLSLPROGRAM

            #pragma vertex Vert
            #pragma fragment frag
            #pragma target 4.5

            TEXTURE2D(_ArborLayerMask);
            TEXTURE2D(_ArborHeld);
            TEXTURE2D(_ArborHeldMask);
            float4 _Hold;

            half4 frag(Varyings input) : SV_Target
            {
                int2 pixel = int2(input.texcoord * _ArborFillIdsSize.xy);
                float4 look = LOAD_TEXTURE2D(_BlitTexture, pixel);
                float3 held = LOAD_TEXTURE2D(_ArborHeld, pixel).rgb;
                float mask = LOAD_TEXTURE2D(_ArborLayerMask, pixel).r;
                float heldMask = LOAD_TEXTURE2D(_ArborHeldMask, pixel).r;

                int mode = (int)round(_Hold.x);
                float3 color = held;
                if (mode == 2)
                {
                    color = lerp(held, look.rgb, mask);
                }
                else if (mode == 3)
                {
                    float3 under = _PaletteInfo.y >= 0.0 ? lerp(look.rgb, BackgroundColor(), mask) : look.rgb;
                    color = lerp(under, held, heldMask);
                }

                return half4(color, look.a);
            }

            ENDHLSL
        }

        // Feedback: the trails kept (premultiplied, half float), faded by keep and read zoomed, turned and moved
        // about the screen's center (read exactly when none of these), the subjects stamped over them when asked.
        // MRT 0: the background (the plain color where the subjects are now, if on) with the trails over it, the
        // last stamp on top; MRT 1: the trails for the next frame.
        Pass
        {
            Name "ArborFeedback"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off

            HLSLPROGRAM

            #pragma vertex Vert
            #pragma fragment frag
            #pragma target 4.5

            TEXTURE2D(_ArborLayerMask);
            TEXTURE2D(_ArborFeedbackPrevious);
            float _ArborFeedbackValid;
            float _ArborFeedbackStamp;
            // x = keep (0..1 a frame), y = zoom, z = turn (radians), all a frame.
            float4 _Feedback;
            // xy = move (px a frame).
            float4 _FeedbackDrift;

            struct Output
            {
                half4 color : SV_Target0;
                half4 trails : SV_Target1;
            };

            Output frag(Varyings input)
            {
                float2 size = _ArborFillIdsSize.xy;
                int2 pixel = int2(input.texcoord * size);
                float4 look = LOAD_TEXTURE2D(_BlitTexture, pixel);
                float mask = LOAD_TEXTURE2D(_ArborLayerMask, pixel).r;

                // Where this pixel was a frame ago, undoing the move, the turn and the zoom.
                float2 center = size * 0.5;
                float2 position = input.texcoord * size - center - _FeedbackDrift.xy;
                float angle = -_Feedback.z;
                position = float2(position.x * cos(angle) - position.y * sin(angle),
                                  position.x * sin(angle) + position.y * cos(angle));
                float2 uv = (position / max(_Feedback.y, 0.01) + center) / size;

                bool still = abs(_Feedback.y - 1.0) < 1e-4 && abs(_Feedback.z) < 1e-6 && all(abs(_FeedbackDrift.xy) < 1e-3);
                float4 previous = 0.0;
                if (_ArborFeedbackValid > 0.5 && still)
                    previous = LOAD_TEXTURE2D(_ArborFeedbackPrevious, pixel) * _Feedback.x;
                else if (_ArborFeedbackValid > 0.5 && all(uv >= 0.0) && all(uv <= 1.0))
                    previous = SAMPLE_TEXTURE2D_LOD(_ArborFeedbackPrevious, sampler_LinearClamp, uv, 0) * _Feedback.x;

                float4 trails = _ArborFeedbackStamp > 0.5 ? lerp(previous, float4(look.rgb, 1.0), mask) : previous;
                float3 under = _PaletteInfo.y >= 0.0 ? lerp(look.rgb, BackgroundColor(), mask) : look.rgb;

                Output output;
                output.trails = half4(trails);
                output.color = half4(under * (1.0 - trails.a) + trails.rgb, look.a);
                return output;
            }

            ENDHLSL
        }
    }
}
