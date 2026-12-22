using System;
using System.Collections.Generic;

namespace ArcLance
{
    /// <summary>
    /// Paints one connected group of obstacle walls: coping stones, a paved walkway, a front face for depth, a soft
    /// shadow, inlaid light strips and crystal lamps. The stone takes a muted shade of the wave hue and the lights a
    /// vivid one. Works on plain arrays (no engine types), so it can also be run outside Unity to preview the art.
    /// </summary>
    public static class RampartPainter
    {
        public const int Scale = 2;          // texels per canvas pixel
        public const int Margin = 16;        // canvas pixels around the walls, for shadow and lamp glow
        const float FaceHeight = 8f, Chamfer = 5f;

        public sealed class Art
        {
            public int Width, Height;                               // texels, rows from the top
            public float Left, Top;                                 // canvas position of the top-left texel
            public byte[] Rgba;
            public readonly List<float[]> Lamps = new List<float[]>();   // canvas x, y
        }

        struct Rgb
        {
            public float R, G, B;
            public Rgb(float r, float g, float b) { R = r; G = g; B = b; }
            public static Rgb Mix(Rgb a, Rgb b, float t)
            {
                return new Rgb(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
            }
        }

        /// <param name="boxes">Walls that touch each other, each as x, y, width, height in canvas pixels.</param>
        public static Art Paint(IList<float[]> boxes, float hue)
        {
            float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
            foreach (float[] b in boxes)
            {
                left = Math.Min(left, b[0]); top = Math.Min(top, b[1]);
                right = Math.Max(right, b[0] + b[2]); bottom = Math.Max(bottom, b[1] + b[3]);
            }
            var art = new Art { Left = left - Margin, Top = top - Margin };
            int w = art.Width = (int)Math.Ceiling((right - left + 2 * Margin) * Scale);
            int h = art.Height = (int)Math.Ceiling((bottom - top + 2 * Margin) * Scale);
            art.Rgba = new byte[w * h * 4];

            var solid = new bool[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float cx = art.Left + (x + 0.5f) / Scale, cy = art.Top + (y + 0.5f) / Scale;
                    foreach (float[] b in boxes)
                    {
                        float dx = Math.Min(cx - b[0], b[0] + b[2] - cx), dy = Math.Min(cy - b[1], b[1] + b[3] - cy);
                        if (dx < 0f || dy < 0f || dx + dy < Chamfer) continue;
                        solid[y * w + x] = true;
                        break;
                    }
                }

            // the walkable top is the footprint minus the strip at the bottom that shows the front face
            int face = (int)(FaceHeight * Scale);
            var deck = new bool[w * h];
            for (int i = 0; i < w * h; i++) deck[i] = solid[i] && i + face * w < w * h && solid[i + face * w];

            float[] inside = Distance(deck, w, h, true);      // from each top texel to the edge of the top
            float[] outside = Distance(solid, w, h, false);   // from each empty texel to the nearest wall

            float warm = hue % 360f > 15f && hue % 360f < 100f ? 0.8f : 1f;
            float saturation = 0.23f * warm;
            Rgb accent = Hsl(hue, 1f, 0.62f), accentCore = Hsl(hue, 1f, 0.90f), ink = Hsl(hue, 0.45f, 0.07f);

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float cx = art.Left + (x + 0.5f) / Scale, cy = art.Top + (y + 0.5f) / Scale;
                    if (deck[i])
                    {
                        float d = inside[i] / Scale;
                        float gx = inside[i + (x < w - 1 ? 1 : 0)] - inside[i - (x > 0 ? 1 : 0)];
                        float gy = inside[i + (y < h - 1 ? w : 0)] - inside[i - (y > 0 ? w : 0)];
                        Put(art, i, Top2(cx, cy, d, -gx, -gy, hue, saturation, ink), 1f);
                    }
                    else if (solid[i])
                    {
                        int below = 0;
                        while (below < face && y - below - 1 >= 0 && !deck[i - (below + 1) * w]) below++;
                        float f = below / (float)Scale;
                        float row = (float)Math.Floor(f / 4f);
                        float u = cx + row * 8f, joint = u - (float)Math.Floor(u / 16f) * 16f;
                        float light = 0.29f - f * 0.014f + (Noise((int)Math.Floor(u / 16f), (int)row) - 0.5f) * 0.07f;
                        if (f < 1f) light = 0.50f;
                        else if (joint < 0.9f || f % 4f < 0.6f) light *= 0.55f;
                        bool edge = i + w >= w * h || !solid[i + w] || !solid[i - 1] || !solid[i + 1];
                        Put(art, i, edge ? ink : Hsl(hue, saturation + 0.06f, light), 1f);
                    }
                    else
                    {
                        // soft drop shadow, thrown down and to the right
                        int sx = x - 4 * Scale, sy = y - 7 * Scale;
                        float cast = sx < 0 || sy < 0 ? 0f : Clamp(1f - outside[sy * w + sx] / Scale / 9f);
                        float contact = Clamp(1f - outside[i] / Scale / 4f);
                        Put(art, i, new Rgb(0f, 0.01f, 0.04f), Math.Max(cast * 0.55f, contact * 0.45f));
                    }
                }

            // light strips set into the longer walls
            foreach (float[] b in boxes)
            {
                bool across = b[2] >= b[3];
                float length = across ? b[2] : b[3], thickness = across ? b[3] : b[2];
                if (length < 90f || length < thickness * 2f) continue;
                float mid = across ? b[1] + b[3] * 0.5f - FaceHeight * 0.5f : b[0] + b[2] * 0.5f;
                float from = (across ? b[0] : b[1]) + thickness * 0.5f + 17f;
                float to = (across ? b[0] + b[2] : b[1] + b[3]) - thickness * 0.5f - 17f - (across ? 0f : FaceHeight * 0.5f);
                if (to - from < 12f) continue;
                Each(art, across ? from - 6f : mid - 7f, across ? mid - 7f : from - 6f, across ? to + 6f : mid + 7f,
                    across ? mid + 7f : to + 6f, (i, cx, cy) =>
                    {
                        if (!deck[i]) return;
                        float along = across ? cx : cy, off = Math.Abs((across ? cy : cx) - mid);
                        float past = Math.Max(0f, Math.Max(from - along, along - to));
                        float d = (float)Math.Sqrt(off * off + past * past);
                        Blend(art, i, ink, Clamp(3.2f - d));
                        Blend(art, i, accent, Clamp(1f - d / 7f) * 0.35f);
                        Blend(art, i, accent, Clamp(1.9f - d));
                        Blend(art, i, accentCore, Clamp(1.1f - d));
                    });
            }

            // crystal lamps at wall ends and on pillars; joints get only one
            foreach (float[] b in boxes)
            {
                bool across = b[2] >= b[3];
                float half = Math.Min(b[2], b[3]) * 0.5f;
                if (Math.Abs(b[2] - b[3]) < 12f) AddLamp(art, b[0] + b[2] * 0.5f, b[1] + b[3] * 0.5f);
                else
                {
                    AddLamp(art, b[0] + half, b[1] + half);
                    AddLamp(art, across ? b[0] + b[2] - half : b[0] + half, across ? b[1] + half : b[1] + b[3] - half);
                }
            }
            bool pillar = boxes.Count == 1 && Math.Abs(boxes[0][2] - boxes[0][3]) < 12f;
            foreach (float[] lamp in art.Lamps)
            {
                lamp[1] -= FaceHeight * 0.5f;
                Lamp(art, lamp[0], lamp[1], pillar ? 17f : 13.5f, hue, saturation, accent, accentCore, ink);
            }
            return art;
        }

        /// <summary>Colour of the top surface: outline, coping stones round the rim, then the paved walkway.</summary>
        static Rgb Top2(float x, float y, float d, float nx, float ny, float hue, float saturation, Rgb ink)
        {
            if (d < 1.3f) return ink;
            float length = (float)Math.Sqrt(nx * nx + ny * ny);
            if (length > 0f) { nx /= length; ny /= length; }
            if (d < 8.5f)
            {
                bool horizontal = Math.Abs(ny) >= Math.Abs(nx);
                float s = horizontal ? x : y;
                int block = (int)Math.Floor(s / 12f);
                float along = s - block * 12f;
                float lit = -(nx + ny) * 0.70710678f;                  // light comes from the top left
                float light = 0.53f + lit * 0.13f + (Noise(block, horizontal ? 1 : 2) - 0.5f) * 0.09f;
                light += (block & 1) == 0 ? 0.07f : -0.06f;             // alternate stones stand proud
                if (along < 1f) return Hsl(hue, saturation, 0.17f);
                if (d < 2.6f) light += 0.16f;
                else if (d > 7.2f) light -= 0.14f;
                else if (along < 2.4f) light += 0.08f;
                return Hsl(hue, saturation * 0.85f, light);
            }
            if (d < 10.2f) return Hsl(hue, saturation, 0.14f);

            int course = (int)Math.Floor(y / 10f);
            float u = x + (course & 1) * 9f;
            int stone = (int)Math.Floor(u / 18f);
            float ix = u - stone * 18f, iy = y - course * 10f;
            float tone = 0.34f + (Noise(stone, course) - 0.5f) * 0.11f + (Noise((int)(x * 1.7f), (int)(y * 1.7f)) - 0.5f) * 0.045f;
            if (ix < 1f || iy < 1f) return Hsl(hue, saturation, 0.18f);
            if (iy < 2.2f || ix < 2.2f) tone += 0.09f;
            else if (iy > 8.8f || ix > 16.8f) tone -= 0.07f;
            tone -= Clamp(1f - (d - 10.2f) / 5f) * 0.08f;              // the rim casts onto the walkway
            return Hsl(hue, saturation, tone);
        }

        static void AddLamp(Art art, float x, float y)
        {
            foreach (float[] other in art.Lamps)
                if (Math.Abs(other[0] - x) < 30f && Math.Abs(other[1] - y) < 30f) return;
            art.Lamps.Add(new[] { x, y });
        }

        /// <summary>An eight-sided stone plinth holding a glowing crystal.</summary>
        static void Lamp(Art art, float x, float y, float radius, float hue, float saturation, Rgb accent, Rgb core, Rgb ink)
        {
            float reach = radius + 9f;
            Each(art, x - reach, y - reach, x + reach, y + reach, (i, cx, cy) =>
            {
                float dx = cx - x, dy = cy - y, ax = Math.Abs(dx), ay = Math.Abs(dy);
                float oct = Math.Max(Math.Max(ax, ay), (ax + ay) * 0.70710678f);
                float round = (float)Math.Sqrt(dx * dx + dy * dy);
                float lit = -(dx + dy) / Math.Max(1f, round) * 0.70710678f;

                Blend(art, i, ink, Clamp((radius + 2.5f - oct) * 0.6f) * 0.7f);
                if (oct <= radius)
                {
                    float light = oct > radius - 1.2f ? 0.16f : oct > radius - 4f ? 0.62f + lit * 0.20f
                        : oct > radius - 5.4f ? 0.20f : 0.12f;
                    Blend(art, i, Hsl(hue, saturation, light), 1f);
                }

                float halo = Clamp(1f - round / reach);
                Blend(art, i, accent, halo * halo * 0.75f);

                float size = radius / 13.5f;
                float gem = ax / (4.6f * size) + ay / (7.2f * size);   // diamond
                if (gem < 1.15f) Blend(art, i, ink, Clamp((1.15f - gem) * 6f));
                if (gem < 1f)
                {
                    Rgb facet = Rgb.Mix(accent, core, dx < 0f ? (dy < 0f ? 0.85f : 0.45f) : (dy < 0f ? 0.30f : 0f));
                    Blend(art, i, facet, Clamp((1f - gem) * 7f));
                    Blend(art, i, core, Clamp(1f - gem * 2.4f));
                }
            });
        }

        static void Each(Art art, float x0, float y0, float x1, float y1, Action<int, float, float> paint)
        {
            int left = Math.Max(0, (int)((x0 - art.Left) * Scale)), right = Math.Min(art.Width - 1, (int)((x1 - art.Left) * Scale));
            int top = Math.Max(0, (int)((y0 - art.Top) * Scale)), bottom = Math.Min(art.Height - 1, (int)((y1 - art.Top) * Scale));
            for (int y = top; y <= bottom; y++)
                for (int x = left; x <= right; x++)
                    paint(y * art.Width + x, art.Left + (x + 0.5f) / Scale, art.Top + (y + 0.5f) / Scale);
        }

        /// <summary>Distance in texels to the nearest texel outside the mask (inward) or inside it (outward).</summary>
        static float[] Distance(bool[] mask, int w, int h, bool inward)
        {
            var d = new float[w * h];
            for (int i = 0; i < w * h; i++) d[i] = mask[i] == inward ? 1e6f : 0f;
            const float diagonal = 1.41421356f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (x > 0) d[i] = Math.Min(d[i], d[i - 1] + 1f);
                    if (y == 0) continue;
                    d[i] = Math.Min(d[i], d[i - w] + 1f);
                    if (x > 0) d[i] = Math.Min(d[i], d[i - w - 1] + diagonal);
                    if (x < w - 1) d[i] = Math.Min(d[i], d[i - w + 1] + diagonal);
                }
            for (int y = h - 1; y >= 0; y--)
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x;
                    if (x < w - 1) d[i] = Math.Min(d[i], d[i + 1] + 1f);
                    if (y == h - 1) continue;
                    d[i] = Math.Min(d[i], d[i + w] + 1f);
                    if (x < w - 1) d[i] = Math.Min(d[i], d[i + w + 1] + diagonal);
                    if (x > 0) d[i] = Math.Min(d[i], d[i + w - 1] + diagonal);
                }
            return d;
        }

        static void Put(Art art, int i, Rgb c, float alpha)
        {
            int o = i * 4;
            art.Rgba[o] = Byte(c.R); art.Rgba[o + 1] = Byte(c.G); art.Rgba[o + 2] = Byte(c.B); art.Rgba[o + 3] = Byte(alpha);
        }

        static void Blend(Art art, int i, Rgb c, float alpha)
        {
            if (alpha <= 0f) return;
            int o = i * 4;
            float under = art.Rgba[o + 3] / 255f, total = alpha + under * (1f - alpha), keep = under * (1f - alpha);
            art.Rgba[o] = Byte((c.R * alpha + art.Rgba[o] / 255f * keep) / total);
            art.Rgba[o + 1] = Byte((c.G * alpha + art.Rgba[o + 1] / 255f * keep) / total);
            art.Rgba[o + 2] = Byte((c.B * alpha + art.Rgba[o + 2] / 255f * keep) / total);
            art.Rgba[o + 3] = Byte(total);
        }

        static float Clamp(float v) { return v < 0f ? 0f : v > 1f ? 1f : v; }

        static byte Byte(float v) { return (byte)(Clamp(v) * 255f + 0.5f); }

        static float Noise(int x, int y)
        {
            unchecked
            {
                int n = x * 374761393 + y * 668265263;
                n = (n ^ (n >> 13)) * 1274126177;
                return ((n ^ (n >> 16)) & 1023) / 1023f;
            }
        }

        static Rgb Hsl(float h, float s, float l)
        {
            h = (h % 360f) / 360f;
            l = Clamp(l);
            float q = l < 0.5f ? l * (1f + s) : l + s - l * s, p = 2f * l - q;
            return new Rgb(Channel(p, q, h + 1f / 3f), Channel(p, q, h), Channel(p, q, h - 1f / 3f));
        }

        static float Channel(float p, float q, float t)
        {
            if (t < 0f) t += 1f;
            if (t > 1f) t -= 1f;
            if (t < 1f / 6f) return p + (q - p) * 6f * t;
            if (t < 0.5f) return q;
            if (t < 2f / 3f) return p + (q - p) * (2f / 3f - t) * 6f;
            return p;
        }
    }
}
