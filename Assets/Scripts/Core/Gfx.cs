using System.Collections.Generic;
using UnityEngine;

namespace ArcLance
{
    /// <summary>Shared sprites, textures and materials for the game renderer.</summary>
    public static partial class Gfx
    {
        public static Sprite Disc;       // filled circle, radius 1 unit
        public static Sprite Glow;       // radial falloff, radius 1 unit
        public static Sprite Square;     // 1x1 unit, centred
        public static Sprite Bar;        // 1x1 unit, pivot on the right-centre (extends backwards)
        public static Sprite GradV;      // 1x1 unit vertical fade, pivot bottom-centre
        public static Sprite Trapezoid;  // gun barrel
        public static Sprite ShardTri;   // enemy debris
        public static Sprite HudPlate;   // chamfered interface panel
        public static Sprite HudSurface { get; private set; }
        public static Sprite ScoreSurface { get; private set; }
        public static Sprite StatusSurface { get; private set; }
        public static Sprite WaveSurface { get; private set; }
        public static Sprite FooterSurface { get; private set; }
        public static Sprite CrestSurface { get; private set; }
        public static Sprite DefenseGrid;
        public static RampartArt Art { get; private set; }
        public static Material Alpha, Add;

        static readonly Dictionary<int, Sprite> ngons = new Dictionary<int, Sprite>();
        public static readonly Vector2[] HudOutline = PanelOutline(0.06f, 0.06f);
        public static readonly Vector2[] ScoreOutline =
        {
            new Vector2(-0.91f, 1f), new Vector2(0.97f, 1f), new Vector2(1f, 0.91f), new Vector2(0.72f, -0.76f),
            new Vector2(0.65f, -1f), new Vector2(-0.91f, -1f), new Vector2(-1f, -0.76f), new Vector2(-1f, 0.66f)
        };
        public static readonly Vector2[] StatusOutline =
        {
            new Vector2(-0.93f, 1f), new Vector2(0.93f, 1f), new Vector2(1f, 0.73f), new Vector2(1f, -0.76f),
            new Vector2(0.93f, -1f), new Vector2(-0.61f, -1f), new Vector2(-0.77f, -0.76f), new Vector2(-1f, 0.73f)
        };
        public static readonly Vector2[] WaveOutline =
        {
            new Vector2(-0.89f, 1f), new Vector2(0.89f, 1f), new Vector2(1f, 0.56f), new Vector2(0.77f, -0.77f),
            new Vector2(0.68f, -1f), new Vector2(-0.68f, -1f), new Vector2(-0.77f, -0.77f), new Vector2(-1f, 0.56f)
        };
        public static readonly Vector2[] FooterOutline =
        {
            new Vector2(-0.92f, 1f), new Vector2(0.94f, 1f), new Vector2(1f, 0.2f), new Vector2(0.96f, -0.45f),
            new Vector2(0.88f, -1f), new Vector2(-0.97f, -1f), new Vector2(-1f, -0.48f), new Vector2(-1f, -0.05f)
        };
        public static readonly Vector2[] CrestOutline =
        {
            new Vector2(-0.44f, 0.89f), new Vector2(0f, 1f), new Vector2(0.44f, 0.89f), new Vector2(1f, 0.71f),
            new Vector2(0.82f, -0.39f), new Vector2(0f, -1f), new Vector2(-0.82f, -0.39f), new Vector2(-1f, 0.71f)
        };

        public static void Init()
        {
            if (Disc != null && Alpha != null && Add != null) return;
            ngons.Clear();
            Art = Resources.Load<RampartArt>("RampartArt");

            Shader sh = Resources.Load<Shader>("ArcSprite");
            if (sh != null && sh.isSupported)
            {
                Alpha = new Material(sh);
                Alpha.SetFloat("_Src", 5f); Alpha.SetFloat("_Dst", 10f);
                Add = new Material(sh);
                Add.SetFloat("_Src", 5f); Add.SetFloat("_Dst", 1f);
            }
            else
            {
                Shader spr = Shader.Find("Sprites/Default");
                Shader add = Shader.Find("Legacy Shaders/Particles/Additive");
                Alpha = new Material(spr);
                Add = new Material(add != null ? add : spr);
            }
            Alpha.hideFlags = HideFlags.HideAndDontSave;
            Add.hideFlags = HideFlags.HideAndDontSave;

            Disc = MakeRadial(128, false);
            Glow = MakeRadial(128, true);
            Square = MakeSolid(new Vector2(0.5f, 0.5f));
            Bar = MakeSolid(new Vector2(1f, 0.5f));
            GradV = MakeGradV();
            Trapezoid = MakePoly(new[] { new Vector2(-1f, 1f), new Vector2(1f, 0.667f), new Vector2(1f, -0.667f), new Vector2(-1f, -1f) });
            ShardTri = MakePoly(new[] { new Vector2(1f, 0f), new Vector2(-0.6f, -0.7f), new Vector2(-0.4f, 0.8f) });
            HudPlate = MakePoly(HudOutline);
            HudSurface = MakePoly(HudOutline, true);
            ScoreSurface = MakePoly(ScoreOutline, true);
            StatusSurface = MakePoly(StatusOutline, true);
            WaveSurface = MakePoly(WaveOutline, true);
            FooterSurface = MakePoly(FooterOutline, true);
            CrestSurface = MakePoly(CrestOutline, true);
            DefenseGrid = MakeDefenseGrid();
            RampartFloor = MakeRampartFloor();
            Keep = MakeKeep();
            TitleRampart = MakeFortification(new Box(0f, 0f, 490f, 46f));
        }

        public static Sprite Ngon(int sides)
        {
            Sprite s;
            if (ngons.TryGetValue(sides, out s) && s != null) return s;
            var pts = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (float)i / sides * AL.TAU;
                pts[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            s = MakePoly(pts);
            ngons[sides] = s;
            return s;
        }

        // ---------------------------------------------------------------- sprite plumbing

        static Sprite Make(int w, int h, Color32[] px, float ppu, Vector2 pivot)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.hideFlags = HideFlags.HideAndDontSave;
            t.SetPixels32(px);
            t.Apply(false, !Application.isEditor);   // stay readable in the editor so the bake tool can save PNGs
            var s = Sprite.Create(t, new Rect(0, 0, w, h), pivot, ppu, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }

        static Sprite MakeRadial(int size, bool glow)
        {
            var px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / half - 1f, v = (y + 0.5f) / half - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = glow ? (d < 1f ? 1f - d : 0f) : Mathf.Clamp01((1f - d) * half + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            return Make(size, size, px, half, new Vector2(0.5f, 0.5f));
        }

        static Sprite MakeSolid(Vector2 pivot)
        {
            var px = new Color32[4];
            for (int i = 0; i < 4; i++) px[i] = new Color32(255, 255, 255, 255);
            return Make(2, 2, px, 2f, pivot);
        }

        static Sprite MakeGradV()
        {
            const int h = 64;
            var px = new Color32[2 * h];
            for (int y = 0; y < h; y++)
            {
                byte a = (byte)Mathf.RoundToInt((1f - (y + 0.5f) / h) * 255f);
                px[y * 2] = new Color32(255, 255, 255, a);
                px[y * 2 + 1] = new Color32(255, 255, 255, a);
            }
            return Make(2, h, px, 2f, new Vector2(0.5f, 0f));
        }

        /// <summary>Filled polygon whose points live in [-1,1]; the sprite is 2 units wide.</summary>
        static Vector2[] PanelOutline(float bottomLeft, float bottomRight)
        {
            return new[]
            {
                new Vector2(-0.88f, 1f), new Vector2(0.88f, 1f),
                new Vector2(1f, 0.76f), new Vector2(1f - 2f * bottomRight + 0.12f, -0.76f),
                new Vector2(1f - 2f * bottomRight, -1f), new Vector2(-1f + 2f * bottomLeft, -1f),
                new Vector2(-1f + 2f * bottomLeft - 0.12f, -0.76f), new Vector2(-1f, 0.76f)
            };
        }

        /// <summary>A panel whose corners are cut by the same number of pixels whatever its size.</summary>
        public static Sprite ChamferedPanel(float width, float height, float cut, out Vector2[] outline)
        {
            float x = 1f - 2f * cut / width, y = 1f - 2f * cut / height;
            outline = new[]
            {
                new Vector2(-x, 1f), new Vector2(x, 1f), new Vector2(1f, y), new Vector2(1f, -y),
                new Vector2(x, -1f), new Vector2(-x, -1f), new Vector2(-1f, -y), new Vector2(-1f, y)
            };
            return MakePoly(outline, true);
        }

        static Sprite MakePoly(Vector2[] pts, bool shaded = false)
        {
            const int size = 128, ss = 3;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int hit = 0;
                    for (int j = 0; j < ss; j++)
                        for (int i = 0; i < ss; i++)
                        {
                            float u = (x + (i + 0.5f) / ss) / size * 2f - 1f;
                            float v = (y + (j + 0.5f) / ss) / size * 2f - 1f;
                            if (Inside(pts, u, v)) hit++;
                        }
                    byte shade = shaded ? (byte)Mathf.Lerp(112f, 255f, (float)y / (size - 1)) : (byte)255;
                    px[y * size + x] = new Color32(shade, shade, shade, (byte)(hit * 255 / (ss * ss)));
                }
            return Make(size, size, px, size * 0.5f, new Vector2(0.5f, 0.5f));
        }

        static bool Inside(Vector2[] p, float x, float y)
        {
            bool c = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            {
                if ((p[i].y > y) != (p[j].y > y) &&
                    x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x) c = !c;
            }
            return c;
        }

        // ---------------------------------------------------------------- arena textures

        static float Cov(float d, float halfWidth, float pixel)
        {
            return Mathf.Clamp01((halfWidth - d) / pixel + 0.5f);
        }

        static Sprite MakeDefenseGrid()
        {
            const int width = (int)AL.W, height = (int)AL.H;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                int dy = Mathf.Abs((height - y - 165 + 5 * 87 + 43) % 87 - 43);
                for (int x = 0; x < width; x++)
                {
                    const int spacing = 114;
                    int dx = Mathf.Abs((x - 73 + spacing + spacing / 2) % spacing - spacing / 2);
                    bool marker = (dx == 0 && dy <= 5) || (dy == 0 && dx <= 5);
                    bool minor = dx == 19 || dx == 38 || dx == 57 || dy == 15 || dy == 29 || dy == 43;
                    int canvasY = height - 1 - y;
                    float fade = Mathf.SmoothStep(1f, 0.12f, Mathf.InverseLerp(490f, 660f, canvasY));
                    byte alpha = (byte)((marker ? 170 : dx == 0 || dy == 0 ? 27 : minor ? 8 : 0) * fade);
                    pixels[y * width + x] = new Color32(43, 184, 235, alpha);
                }
            }
            return Make(width, height, pixels, 40f, new Vector2(0.5f, 0.5f));
        }

        /// <summary>Radial floor gradient, tile grid and the two centre rings (2 texels per canvas pixel).</summary>
        public static Sprite MakeFloor()
        {
            const int K = 2;
            int tw = (int)AL.W * K, th = (int)AL.H * K;
            var px = new Color32[tw * th];
            const float px_ = 1f / K;

            for (int py = 0; py < th; py++)
            {
                float cy = AL.H - (py + 0.5f) / K;
                float gy = Mathf.Round(cy / 40f);
                float dyl = Mathf.Abs(cy - gy * 40f);
                float hA = dyl < 0.8f ? ((((int)gy) & 3) == 0 ? 0.16f : 0.07f) * Cov(dyl, 0.5f, px_) : 0f;
                float dyr = cy - AL.H * 0.5f;

                for (int x = 0; x < tw; x++)
                {
                    float cx = (x + 0.5f) / K;
                    float dxr = cx - AL.W * 0.5f;
                    float rr = Mathf.Sqrt(dxr * dxr + dyr * dyr);
                    float t = Mathf.Clamp01((rr - 80f) / 680f);
                    float R = Mathf.Lerp(15f, 7f, t), G = Mathf.Lerp(24f, 10f, t), B = Mathf.Lerp(48f, 20f, t);

                    float gx = Mathf.Round(cx / 40f);
                    float dxl = Mathf.Abs(cx - gx * 40f);
                    if (dxl < 0.8f)
                    {
                        float a = (((int)gx) & 3) == 0 ? 0.16f : 0.07f;
                        a *= Cov(dxl, 0.5f, px_);
                        R += (70f - R) * a; G += (120f - G) * a; B += (200f - B) * a;
                    }
                    if (hA > 0f)
                    {
                        R += (70f - R) * hA; G += (120f - G) * hA; B += (200f - B) * hA;
                    }

                    float d1 = Mathf.Abs(rr - 120f);
                    if (d1 < 2f)
                    {
                        float a = 0.10f * Cov(d1, 1f, px_);
                        R += (61f - R) * a; G += (230f - G) * a; B += (255f - B) * a;
                    }
                    float d2 = Mathf.Abs(rr - 200f);
                    if (d2 < 2f)
                    {
                        float ang = Mathf.Atan2(cy - AL.H * 0.5f, dxr);
                        if (ang < 0f) ang += AL.TAU;
                        float m = (ang * 200f) % 20f;
                        if (m < 6f)
                        {
                            float a = 0.10f * Cov(d2, 1f, px_);
                            R += (61f - R) * a; G += (230f - G) * a; B += (255f - B) * a;
                        }
                    }
                    px[py * tw + x] = new Color32((byte)R, (byte)G, (byte)B, 255);
                }
            }
            return Make(tw, th, px, K * 40f, new Vector2(0.5f, 0.5f));
        }

        /// <summary>Bevelled, hatched obstacle body with a glowing rim (2 texels per canvas pixel).</summary>
        static Vector3 Rgb(Color c) { return new Vector3(c.r * 255f, c.g * 255f, c.b * 255f); }

        /// <param name="fort">castle wall: fixed cyan palette; otherwise the palette follows <paramref name="hue"/></param>
        public static Sprite MakeWall(Box b, bool fort = false, float hue = 217f)
        {
            const int K = 2;
            int tw = Mathf.RoundToInt(b.w * K), th = Mathf.RoundToInt(b.h * K);
            var px = new Color32[tw * th];
            const float px_ = 1f / K;
            float w = b.w, h = b.h, den = w * w + h * h;

            // palette: gradient top/bottom, hatch, bevel, rim
            Vector3 c0, c1, ch, cb, cr;
            if (fort)
            {
                c0 = new Vector3(22f, 48f, 74f); c1 = new Vector3(12f, 30f, 52f);
                ch = new Vector3(80f, 140f, 230f); cb = new Vector3(140f, 230f, 255f); cr = new Vector3(40f, 170f, 210f);
            }
            else
            {
                c0 = Rgb(AL.Hsl(hue, 0.45f, 0.17f)); c1 = Rgb(AL.Hsl(hue, 0.5f, 0.10f));
                ch = Rgb(AL.Hsl(hue, 0.75f, 0.62f)); cb = Rgb(AL.Hsl(hue, 1f, 0.74f)); cr = Rgb(AL.Hsl(hue, 0.55f, 0.36f));
            }

            for (int py = 0; py < th; py++)
            {
                float ly = h - (py + 0.5f) / K;
                for (int x = 0; x < tw; x++)
                {
                    float lx = (x + 0.5f) / K;
                    float t = Mathf.Clamp01((lx * w + ly * h) / den);
                    float R = Mathf.Lerp(c0.x, c1.x, t), G = Mathf.Lerp(c0.y, c1.y, t), B = Mathf.Lerp(c0.z, c1.z, t);

                    float m = (lx + ly) % 22f;
                    float dm = Mathf.Min(m, 22f - m) / 1.41421356f;
                    if (dm < 3.5f)
                    {
                        float a = 0.10f * Cov(dm, 3f, px_);
                        R += (ch.x - R) * a; G += (ch.y - G) * a; B += (ch.z - B) * a;
                    }

                    float edge = Mathf.Min(Mathf.Min(lx, w - lx), Mathf.Min(ly, h - ly));
                    float db = Mathf.Abs(edge - 3.5f);
                    if (db < 1f)
                    {
                        float a = 0.35f * Cov(db, 0.5f, px_);
                        R += (cb.x - R) * a; G += (cb.y - G) * a; B += (cb.z - B) * a;
                    }
                    float dr = Mathf.Abs(edge - 1f);
                    if (dr < 2f)
                    {
                        float a = Cov(dr, 1f, px_);
                        R += (cr.x - R) * a; G += (cr.y - G) * a; B += (cr.z - B) * a;
                    }
                    px[py * tw + x] = new Color32((byte)Mathf.Clamp(R, 0f, 255f), (byte)Mathf.Clamp(G, 0f, 255f), (byte)Mathf.Clamp(B, 0f, 255f), 255);
                }
            }
            return Make(tw, th, px, K * 40f, new Vector2(0.5f, 0.5f));
        }
        const int ShadowMargin = 48;

        /// <summary>Soft drop shadow (blur 26, offset 8 down, 70% black) for an obstacle.</summary>
        public static Sprite MakeShadow(Box b)
        {
            int tw = Mathf.RoundToInt(b.w) + ShadowMargin * 2, th = Mathf.RoundToInt(b.h) + ShadowMargin * 2;
            var px = new Color32[tw * th];
            const float sigma = 13f;
            float inv = 1f / (sigma * 1.41421356f);

            for (int py = 0; py < th; py++)
            {
                float ly = (th - 1 - py) + 0.5f - ShadowMargin;       // canvas y relative to the box top (y down)
                float fy = 0.5f * (Erf((ly - 8f) * inv) - Erf((ly - (b.h + 8f)) * inv));
                for (int x = 0; x < tw; x++)
                {
                    float lx = x + 0.5f - ShadowMargin;
                    float fx = 0.5f * (Erf(lx * inv) - Erf((lx - b.w) * inv));
                    px[py * tw + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(Mathf.Clamp01(0.7f * fx * fy) * 255f));
                }
            }
            return Make(tw, th, px, 40f, new Vector2(0.5f, 0.5f));
        }

        public static Vector2 ShadowSizePx(Box b)
        {
            return new Vector2(Mathf.RoundToInt(b.w) + ShadowMargin * 2, Mathf.RoundToInt(b.h) + ShadowMargin * 2);
        }

        /// <summary>Screen-edge darkening, 2 canvas pixels per texel; covers exactly the 32x18 unit arena.</summary>
        public static Sprite MakeVignette()
        {
            const int w = 640, h = 360;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float cy = AL.H - (y + 0.5f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float cx = (x + 0.5f) * 2f;
                    float dx = cx - AL.W * 0.5f, dy = cy - AL.H * 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 0.6f * Mathf.Clamp01((r - AL.H * 0.45f) / (AL.W * 0.75f - AL.H * 0.45f));
                    px[y * w + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            return Make(w, h, px, 20f, new Vector2(0.5f, 0.5f));
        }

        static float Erf(float x)
        {
            float s = x < 0f ? -1f : 1f;
            x = Mathf.Abs(x);
            float t = 1f / (1f + 0.3275911f * x);
            float y = 1f - (((((1.061405429f * t - 1.453152027f) * t) + 1.421413741f) * t - 0.284496736f) * t + 0.254829592f) * t * Mathf.Exp(-x * x);
            return s * y;
        }
    }
}
