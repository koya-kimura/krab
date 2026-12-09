Shader "Hidden/Krab/Shows/ShirtMeetsLausbub/WorldLayerEffects"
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

        // The look, by layer (0 the background, 1 the subjects, 2 the arrangement in front; a pixel's layer is its own object's): the background
        // reads through the stretch; then the layer's pattern lays a screen grid of cells (split finer where the picture
        // changes, with the quadtree), each drawing a shape, letter or X in the color at its center (painted, inked,
        // monochrome, posterized) over the layer's ground color, sized by its brightness. Outlines on top.
        // MRT 1 is the layer mask (1 where the subject layer is).
        Pass
        {
            Name "WorldLook"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off

            HLSLPROGRAM

            #pragma vertex Vert
            #pragma fragment frag
            #pragma target 4.5

            #define PATTERN_FLAT 0
            #define PATTERN_SQUARE 1
            #define PATTERN_DOT 2
            #define PATTERN_SHAPE 3
            #define PATTERN_LETTER 4
            #define PATTERN_CROSS 5

            float4 _LineColor;
            // By layer: x = pattern, y = shape (7 random), z = cell (px), w = line width (of the cell).
            float4 _LayerPattern[3];
            // x = size by brightness on, y = quadtree levels (0 off), z = its threshold, w = ground (palette index).
            float4 _LayerCells[3];
            // x = paint on, y = ink (palette index, -1 off), z = monochrome on, w = posterize levels (0 off).
            float4 _LayerColor[3];
            // x = outline width (px, 0 off), y = X lines (0 both, 1 /, 2 \).
            float4 _LayerLines[3];
            // x = 0 off, else 1 + reach (how many strips away the column may be read), y = strip width (px),
            // z = share of the strips drawn out, w = seed.
            float4 _Stretch;
            // Kinds in the subject layer: animals, sea life, cars, buckets; then buildings, trees.
            float4 _SubjectKinds;
            float4 _SubjectScenicKinds;
            // x = which subjects the share picks, y = the share.
            float4 _SubjectPick;
            float4x4 _InverseProjection;

            // A 5 x 7 font for the letters, darkest last: " .:-=+*#%@", a row a number (bit 4 the left column).
            static const uint Glyphs[70] =
            {
                0, 0, 0, 0, 0, 0, 0,
                0, 0, 0, 0, 0, 12, 12,
                0, 12, 12, 0, 12, 12, 0,
                0, 0, 0, 31, 0, 0, 0,
                0, 0, 31, 0, 31, 0, 0,
                0, 4, 4, 31, 4, 4, 0,
                0, 21, 14, 31, 14, 21, 0,
                10, 10, 31, 10, 31, 10, 10,
                25, 26, 2, 4, 8, 11, 19,
                14, 17, 23, 21, 23, 16, 15
            };

            struct Output
            {
                half4 color : SV_Target0;
                half mask : SV_Target1;
            };

            struct Cell
            {
                float2 origin;
                float size;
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

            // As ArborCutoutFill says: the kinds on, and a share of their subjects. WorldArrangement's copies
            // (WorldCutoutIds.Arranged on) always.
            bool IsSubject(float id)
            {
                if (id < 0.5) return false;
                if (id >= 60000.0) return true;

                int kind = id < 10000.0 ? 0 : id < 14000.0 ? 1 : id < 16000.0 ? 2 : id < 20000.0 ? 3 : id < 40000.0 ? 4 : 5;
                float on = kind < 4 ? _SubjectKinds[kind] : _SubjectScenicKinds[kind - 4];
                return on > 0.5 && Hash(Bits(id), Bits(_SubjectPick.x) + 7u) < _SubjectPick.y;
            }

            // 0 the background, 1 the subjects, 2 what is held in front (WorldArrangement's copies), with a look of
            // its own; held frames treat it as a subject.
            int LayerOf(float id)
            {
                if (id >= 60000.0) return 2;
                return IsSubject(id) ? 1 : 0;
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

            float3 PaletteAt(int index)
            {
                return Encode(_Palette[clamp(index, 0, 4)].rgb);
            }

            // Each object one of the palette's colors, never the layer's ground.
            float3 PaletteColor(float id, int ground)
            {
                int count = max((int)_PaletteInfo.x, 1);
                bool skip = count > 1;
                int available = skip ? count - 1 : count;
                int index = min((int)floor(Hash(Bits(id), Bits(_PaletteInfo.z) * 5u + 3u) * available), available - 1);
                if (skip && index >= ground) index++;
                return PaletteAt(index);
            }

            // The layer's color for what is at the pixel: painted (objects their palette color, the rest the ground),
            // or one ink, then monochrome and posterized.
            float3 LayerColor(int layer, int2 pixel)
            {
                float4 settings = _LayerColor[layer];
                int ground = (int)_LayerCells[layer].w;
                float id = IdAt(pixel);
                float3 color = ColorAt(pixel);
                if (settings.y >= 0.0)
                    color = id > 0.5 || settings.x < 0.5 ? PaletteAt((int)settings.y) : PaletteAt(ground);
                else if (settings.x > 0.5)
                    color = id > 0.5 ? PaletteColor(id, ground) : PaletteAt(ground);

                if (settings.z > 0.5) color = Luma(color);
                if (settings.w > 1.5)
                {
                    float levels = settings.w - 1.0;
                    color = floor(saturate(color) * levels + 0.5) / levels;
                }

                return color;
            }

            // How much the picture changes in the cell: the brightness's spread over four points, and whether they
            // see different objects.
            float Detail(Cell cell)
            {
                float quarter = cell.size * 0.25;
                float2 center = cell.origin + cell.size * 0.5;
                int2 a = int2(floor(center + float2(-quarter, -quarter)));
                int2 b = int2(floor(center + float2(quarter, -quarter)));
                int2 c = int2(floor(center + float2(-quarter, quarter)));
                int2 d = int2(floor(center + float2(quarter, quarter)));
                float la = Luma(ColorAt(a)), lb = Luma(ColorAt(b)), lc = Luma(ColorAt(c)), ld = Luma(ColorAt(d));
                float spread = max(max(la, lb), max(lc, ld)) - min(min(la, lb), min(lc, ld));
                float ia = IdAt(a);
                bool objects = ia != IdAt(b) || ia != IdAt(c) || ia != IdAt(d);
                return spread + (objects ? 1.0 : 0.0);
            }

            // The grid's cell around the point (cells from the screen's center), split into quarters while the picture
            // changes much in it, down to the levels.
            Cell Find(float2 position, int layer)
            {
                float size = _LayerPattern[layer].z;
                float2 center = Size() * 0.5;
                Cell cell;
                cell.size = size;
                cell.origin = floor((position - center) / size) * size + center;

                int levels = (int)_LayerCells[layer].y;
                [loop]
                for (int level = 0; level < levels; level++)
                {
                    if (cell.size < 4.0 || Detail(cell) < _LayerCells[layer].z) break;

                    cell.size *= 0.5;
                    cell.origin += floor((position - cell.origin) / cell.size) * cell.size;
                }

                return cell;
            }

            float Star(float2 p, float radius)
            {
                // Five points: fold the angle into one tenth of a turn and measure against the point-to-notch line.
                float angle = atan2(p.x, p.y);
                float sector = 6.2831853 / 5.0;
                float a = abs(fmod(angle + 6.2831853 * 2.0 + sector * 0.5, sector) - sector * 0.5);
                float2 q = length(p) * float2(cos(a), sin(a));
                float2 tip = float2(radius, 0.0);
                float2 notch = radius * 0.45 * float2(cos(sector * 0.5), sin(sector * 0.5));
                float2 edge = notch - tip;
                float2 normal = normalize(float2(edge.y, -edge.x));
                return dot(q - tip, -normal);
            }

            // Signed distance to the shape (in the cell, p from -1 to 1), negative inside.
            float ShapeDistance(int shape, float2 p, float radius, float width)
            {
                switch (shape)
                {
                    case 1: return max(abs(p.x), abs(p.y)) - radius;
                    case 2:
                    {
                        // Pointing up, its base and sides at the radius.
                        float2 q = float2(abs(p.x), p.y + radius * 0.25);
                        return max(q.y - radius * 0.75, (q.x * 0.866 - q.y * 0.5) - radius * 0.5) ;
                    }
                    case 3: return (abs(p.x) + abs(p.y)) * 0.7071 - radius * 0.7071;
                    case 4: return min(max(abs(p.x) - width, abs(p.y) - radius), max(abs(p.y) - width, abs(p.x) - radius));
                    case 5: return Star(p, radius * 1.1);
                    case 6: return abs(length(p) - radius * 0.8) - width * 0.6;
                    default: return length(p) - radius;
                }
            }

            // How much of the pixel the letter covers: its brightness picks one of ten, drawn in pixels of the font.
            float Letter(float2 uv, float darkness)
            {
                int glyph = clamp((int)floor(darkness * 10.0), 0, 9);
                int column = (int)floor(uv.x * 7.0) - 1;
                int row = 6 - ((int)floor(uv.y * 9.0) - 1);
                if (column < 0 || column > 4 || row < 0 || row > 6) return 0.0;

                return (Glyphs[glyph * 7 + row] >> (4 - column)) & 1u;
            }

            // How much of the pixel the cell's mark covers.
            float Coverage(int layer, Cell cell, float2 position, float darkness)
            {
                float4 pattern = _LayerPattern[layer];
                int kind = (int)pattern.x;
                float2 uv = (position - cell.origin) / cell.size;
                float2 p = uv * 2.0 - 1.0;
                float aa = 2.0 / cell.size;
                bool halftone = _LayerCells[layer].x > 0.5;
                float scale = halftone ? lerp(0.12, 1.0, saturate(darkness)) : 1.0;
                float width = pattern.w * (halftone ? lerp(0.4, 1.4, saturate(darkness)) : 1.0);

                if (kind == PATTERN_LETTER) return Letter(uv, darkness);

                float distance = 1.0;
                if (kind == PATTERN_SQUARE)
                {
                    distance = max(abs(p.x), abs(p.y)) - scale;
                }
                else if (kind == PATTERN_CROSS)
                {
                    float slash = abs(p.x - p.y) * 0.7071;
                    float back = abs(p.x + p.y) * 0.7071;
                    int lines = (int)_LayerLines[layer].y;
                    float stroke = lines == 1 ? slash : lines == 2 ? back : min(slash, back);
                    distance = stroke - width;
                }
                else
                {
                    int shape = kind == PATTERN_DOT ? 0 : (int)pattern.y;
                    if (shape >= 7)
                        shape = (int)floor(Hash(Bits(cell.origin.x) * 31u + Bits(cell.origin.y), Bits(cell.size) + 17u) * 7.0);
                    distance = ShapeDistance(shape, p, scale * 0.92, width);
                }

                return saturate(0.5 - distance / aa);
            }

            // Where this object meets another (drawn on the front one) or the background, within the width.
            bool Outline(int2 pixel, float id, float width)
            {
                if (width <= 0.0 || id < 0.5) return false;

                float depth = ViewPosition(pixel).z;
                int2 directions[4] = { int2(1, 0), int2(-1, 0), int2(0, 1), int2(0, -1) };
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    int2 other = pixel + directions[i] * (int)round(width);
                    float otherId = IdAt(other);
                    if (otherId == id) continue;
                    if (otherId < 0.5 || depth >= ViewPosition(other).z) return true;
                }

                return false;
            }

            Output frag(Varyings input)
            {
                int2 pixel = int2(input.texcoord * Size());
                float own = IdAt(pixel);
                int layer = LayerOf(own);
                float2 position = pixel + 0.5;
                if (layer == 0) position = Stretch(position);
                int2 at = Clamp(int2(floor(position)));
                float alpha = LOAD_TEXTURE2D(_BlitTexture, Clamp(pixel)).a;

                float3 color;
                if ((int)_LayerPattern[layer].x == PATTERN_FLAT)
                {
                    color = LayerColor(layer, at);
                }
                else
                {
                    // The cell's color is at its center; where that is the other layer's, this pixel's own.
                    Cell cell = Find(position, layer);
                    int2 center = Clamp(int2(floor(cell.origin + cell.size * 0.5)));
                    int2 from = LayerOf(IdAt(center)) == layer ? center : at;
                    float3 ink = LayerColor(layer, from);
                    // Stretched, as the world is mostly pale: white is none, a mid gray nearly full.
                    float darkness = saturate((0.92 - Luma(ColorAt(from))) * 1.8);
                    float3 ground = PaletteAt((int)_LayerCells[layer].w);
                    color = lerp(ground, ink, Coverage(layer, cell, position, darkness));
                }

                if (Outline(pixel, own, _LayerLines[layer].x)) color = Encode(_LineColor.rgb);

                Output output;
                output.color = half4(color, alpha);
                output.mask = layer > 0 ? 1 : 0;
                return output;
            }

            ENDHLSL
        }

        // Held frames: x = 1 the whole frame kept, 2 the background kept under the subjects as they are, 3 the
        // subjects kept over the background as it is (where the subjects are now and were not, the plain color if
        // on, else the frame as it is).
        Pass
        {
            Name "WorldHold"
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
            Name "WorldFeedback"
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
