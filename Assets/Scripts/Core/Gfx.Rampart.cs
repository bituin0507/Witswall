using UnityEngine;

namespace ArcLance
{
    public static partial class Gfx
    {
        public static Sprite RampartFloor { get; private set; }
        public static Sprite Keep { get; private set; }
        public static Sprite TitleRampart { get; private set; }

        // Stonework cut from the castle reference art (Resources/Castle). It is stored as raw PNG bytes so the
        // pixels stay readable (the wave obstacles are assembled from them) whatever the texture import settings are.
        static Texture2D stoneTexture;
        static Sprite stonework;

        /// <summary>The whole castle ring and keep, or null if the art is missing (procedural stone is used then).</summary>
        public static Sprite Stonework
        {
            get
            {
                if (stonework != null) return stonework;
                TextAsset bytes = Resources.Load<TextAsset>("Castle/Stonework");
                if (bytes == null) return null;
                stoneTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                stoneTexture.LoadImage(bytes.bytes);
                stoneTexture.wrapMode = TextureWrapMode.Clamp;
                stoneTexture.hideFlags = HideFlags.HideAndDontSave;
                stonework = UnityEngine.Sprite.Create(stoneTexture, new Rect(0f, 0f, stoneTexture.width, stoneTexture.height),
                    new Vector2(0.5f, 0.5f), 40f, 0, SpriteMeshType.FullRect);
                stonework.hideFlags = HideFlags.HideAndDontSave;
                return stonework;
            }
        }

        static Sprite MakeRampartFloor()
        {
            const int w = (int)AL.W, h = (int)AL.H;
            var pixels = new Color32[w * h];
            for (int x = 0; x < w; x++)
            {
                float valley = Mathf.Sin(x * 0.0025f) * 58f;
                float ridge = 510f + valley + Mathf.PerlinNoise(x * 0.013f, 3f) * 56f;
                float foothill = 550f + valley + Mathf.PerlinNoise(x * 0.022f, 8f) * 56f;
                float foreground = 635f - Mathf.Pow(Mathf.Clamp01((x - 700f) / 580f), 1.7f) * 109f
                    + Mathf.PerlinNoise(x * 0.009f, 10f) * 40f;
                float rightFort = foreground - 16f;
                bool tower = (x >= 1104 && x < 1122) || (x >= 1180 && x < 1202) || (x >= 1238 && x < 1258);
                if (tower) rightFort -= 21f;
                if (x % 7 < 3) rightFort -= 4f;
                for (int y = 0; y < h; y++)
                {
                    float dx = (x - 637f) / 700f, dy = (y - 350f) / 510f;
                    float light = Mathf.Clamp01(1f - dx * dx - dy * dy);
                    float horizon = Mathf.Exp(-Mathf.Abs(ridge - y) * 0.063f);
                    float r = 3f + 4f * light, g = 12f + 20f * light, b = 26f + 34f * light;
                    g += 20f * horizon;
                    b += 29f * horizon;
                    if (y >= ridge)
                    {
                        float rim = Mathf.Exp((ridge - y) * 0.16f);
                        r = 9f + 9f * rim; g = 29f + 33f * rim; b = 53f + 42f * rim;
                    }
                    if (y >= foothill)
                    {
                        float rim = Mathf.Exp((foothill - y) * 0.1f);
                        r = 5f + 4f * rim; g = 19f + 17f * rim; b = 37f + 28f * rim;
                    }
                    if (x > 1030 && y >= rightFort && y < foreground)
                    {
                        bool window = x % 23 == 7 && y > rightFort + 7f && y < rightFort + 13f;
                        r = window ? 233f : 14f;
                        g = window ? 159f : 33f;
                        b = window ? 67f : 56f;
                    }
                    if (y >= foreground)
                    {
                        float edge = Mathf.Exp((foreground - y) * 0.12f);
                        r = 4f + edge * 7f; g = 13f + edge * 21f; b = 24f + edge * 37f;
                    }
                    float radius = AL.Hyp(x - 640f, y - 382f);
                    bool inner = Mathf.Abs(radius - 97f) < 0.65f;
                    bool outer = Mathf.Abs(radius - 140f) < 1f && Mathf.Abs(Mathf.Atan2(y - 382f, x - 640f) * 140f % 7f) < 1.4f;
                    if (inner || outer) { r += 6f; g += outer ? 116f : 31f; b += outer ? 145f : 48f; }
                    pixels[(h - y - 1) * w + x] = new Color32((byte)r, (byte)g, (byte)b, 255);
                }
            }
            return Make(w, h, pixels, 40f, new Vector2(0.5f, 0.5f));
        }

        static bool IsCurtain(Box box) => box.h <= AL.CurtainHeight || box.w > box.h * 2f;

        public static bool IsFortressTower(Box box) => !IsCurtain(box) && box.w >= 28f;

        public static Sprite MakeFortification(Box box)
        {
            int w = Mathf.RoundToInt(box.w), h = Mathf.RoundToInt(box.h);
            var art = new StoneArt(w, h);
            const float hue = 214f;
            if (IsCurtain(box))
            {
                art.Masonry(0, 5, w, h - 5, hue, 0.32f);
                art.Battlements(0, 0, w, hue);
                art.Rect(2, h - 4, w - 4, 3, AL.C(14, 148, 204));
                art.Rect(5, h - 4, w - 10, 1, AL.C(132, 238, 255));
            }
            else if (w < 28)
            {
                art.Masonry(0, 0, w, h, hue, 0.31f);
                art.Masonry(1, 1, 6, h - 2, hue, 0.47f);
                art.Rect(w - 4, 2, 2, h - 4, AL.C(22, 193, 234));
            }
            else
            {
                art.Masonry(0, 7, w, h - 9, hue, 0.32f);
                art.Masonry(4, 3, w - 8, h - 12, hue, 0.43f);
                art.Rect(9, 9, w - 18, h - 25, AL.C(8, 19, 31));
                art.Battlements(1, 0, w - 2, hue);
                art.Battlements(1, h - 13, w - 2, hue);
                art.Rect(2, 12, 2, h - 18, AL.Hsl(hue, 0.49f, 0.52f));
                art.Rect(w - 4, 11, 2, h - 17, AL.Hsl(hue, 0.43f, 0.23f));
                art.Torch(w / 2, h / 2 + 1);
                art.BevelCorners(6);
            }
            return art.Sprite();
        }

        /// <summary>One sprite for a group of touching obstacle walls, so their joints are seamless.</summary>
        public static Sprite MakeObstacle(System.Collections.Generic.IList<float[]> walls, float hue, out RampartPainter.Art art)
        {
            art = RampartPainter.Paint(walls, hue);
            int w = art.Width, h = art.Height;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 4;       // the painter's rows run top down, a texture's bottom up
                    pixels[(h - 1 - y) * w + x] = new Color32(art.Rgba[i], art.Rgba[i + 1], art.Rgba[i + 2], art.Rgba[i + 3]);
                }
            return Make(w, h, pixels, 40f * RampartPainter.Scale, new Vector2(0.5f, 0.5f));
        }

        static Sprite MakeKeep()
        {
            var art = new StoneArt(236, 225);
            const float hue = 214f;
            art.Masonry(42, 58, 152, 143, hue, 0.24f);
            art.Battlements(42, 51, 152, hue);
            art.Masonry(4, 86, 43, 106, hue, 0.22f);
            art.Masonry(189, 86, 43, 106, hue, 0.22f);
            art.Battlements(4, 79, 43, hue);
            art.Battlements(189, 79, 43, hue);
            art.Tower(36, 42, hue);
            art.Tower(160, 42, hue);
            art.Arch(118, 133, 42, 50, false);
            art.Arch(118, 166, 28, 34, true);
            for (int j = 0; j < 5; j++)
            {
                int stepWidth = 66 + j * 8;
                art.Masonry(118 - stepWidth / 2, 200 + j * 4, stepWidth, 4, hue, 0.25f);
            }
            art.Torch(57, 158);
            art.Torch(178, 158);
            art.Torch(82, 189);
            art.Torch(154, 189);
            return art.Sprite();
        }

        sealed class StoneArt
        {
            readonly int width, height;
            readonly Color32[] pixels;

            public StoneArt(int width, int height)
            {
                this.width = width;
                this.height = height;
                pixels = new Color32[width * height];
            }

            public Sprite Sprite() => Make(width, height, pixels, 40f, new Vector2(0.5f, 0.5f));

            public void Rect(int x, int y, int w, int h, Color color)
            {
                for (int row = Mathf.Max(0, y); row < Mathf.Min(y + h, height); row++)
                    for (int col = Mathf.Max(0, x); col < Mathf.Min(x + w, width); col++)
                        pixels[(height - row - 1) * width + col] = color;
            }

            public void BevelCorners(int size)
            {
                for (int row = 0; row < size; row++)
                {
                    int inset = size - row;
                    Rect(0, row, inset, 1, Color.clear);
                    Rect(width - inset, row, inset, 1, Color.clear);
                    Rect(0, height - 1 - row, inset, 1, Color.clear);
                    Rect(width - inset, height - 1 - row, inset, 1, Color.clear);
                }
            }

            public void Masonry(int x, int y, int w, int h, float hue, float value)
            {
                Rect(x, y, w, h, AL.C(6, 14, 27));
                for (int row = 1; row < h - 1; row += 8)
                {
                    for (int col = ((row / 8) % 2) * -7; col < w - 1; col += 15)
                    {
                        int start = Mathf.Max(1, col), end = Mathf.Min(w - 1, col + 14);
                        float light = value + (Mathf.PerlinNoise((x + col) * 0.31f, (y + row) * 0.65f) - 0.5f) * 0.2f;
                        int brickHeight = Mathf.Min(7, h - row - 1);
                        Rect(x + start, y + row, end - start, brickHeight, AL.Hsl(hue, 0.39f, light));
                        Rect(x + start, y + row, end - start, 1, AL.Hsl(hue, 0.42f, light + 0.17f));
                        if (brickHeight < 3 || end - start < 3) continue;
                        Rect(x + start, y + row + 1, 1, brickHeight - 2, AL.Hsl(hue, 0.41f, light + 0.10f));
                        Rect(x + end - 1, y + row + 1, 1, brickHeight - 1, AL.Hsl(hue, 0.37f, light * 0.66f));
                        Rect(x + start, y + row + brickHeight - 1, end - start, 1, AL.Hsl(hue, 0.42f, light * 0.69f));
                    }
                }
                Rect(x, y, 1, h - 1, AL.Hsl(hue, 0.41f, value + 0.17f));
            }

            public void Battlements(int x, int y, int w, float hue)
            {
                for (int col = 0; col < w; col += 13)
                {
                    int tooth = Mathf.Min(w - col, 9);
                    Masonry(x + col, y, tooth, 10, hue, 0.40f);
                    Rect(x + col, y, tooth, 2, AL.Hsl(hue, 0.45f, 0.77f));
                }
                Rect(x, y + 9, w, 1, AL.Hsl(hue, 0.45f, 0.64f));
                Rect(x, y + 10, w, 2, AL.Hsl(hue, 0.45f, 0.31f));
            }

            public void Tower(int x, int y, float hue)
            {
                Masonry(x + 5, y + 6, 35, 130, hue, 0.27f);
                Masonry(x, y + 119, 45, 37, hue, 0.25f);
                Masonry(x - 2, y + 2, 49, 15, hue, 0.35f);
                Battlements(x - 2, y - 5, 49, hue);
                Rect(x + 17, y + 28, 10, 23, AL.C(11, 19, 30));
                Torch(x + 22, y + 43);
            }

            public void Arch(int cx, int cy, int radius, int depth, bool gate)
            {
                for (int y = cy - radius; y < cy + depth; y++)
                    for (int x = cx - radius; x <= cx + radius; x++)
                    {
                        float distance = AL.Hyp(x - cx, Mathf.Min(0, y - cy));
                        if (distance > radius) continue;
                        float edge = radius - distance;
                        bool rim = edge < 8f;
                        Color color = edge < 2f ? AL.C(122, 180, 216) : edge < 6f ? AL.C(55, 96, 138)
                            : rim ? AL.C(29, 52, 76) : AL.C(8, 26, 45);
                        if (gate && !rim)
                        {
                            float light = 1f - Mathf.Clamp01(distance / radius);
                            color = (x - cx + radius) % 5 < 2
                                ? Color.Lerp(AL.C(27, 143, 206), AL.C(162, 244, 255), light)
                                : Color.Lerp(color, AL.C(15, 90, 129), light);
                        }
                        if (rim && edge >= 2f && (x + y) % 13 == 0) color = AL.C(38, 67, 96);
                        Rect(x, y, 1, 1, color);
                    }
            }

            public void Torch(int x, int y)
            {
                for (int row = y - 17; row <= y + 12; row++)
                    for (int col = x - 15; col <= x + 15; col++)
                    {
                        if (col < 0 || col >= width || row < 0 || row >= height) continue;
                        int index = (height - row - 1) * width + col;
                        if (pixels[index].a == 0) continue;
                        float glow = Mathf.Clamp01(1f - AL.Hyp(col - x, (row - y + 2f) * 0.8f) / 15f);
                        pixels[index] = Color.Lerp(pixels[index], AL.C(255, 143, 34), glow * glow * 0.82f);
                    }
                Rect(x - 3, y + 4, 7, 2, AL.C(98, 59, 34));
                for (int row = -9; row <= 3; row++)
                {
                    int halfWidth = row < -3 ? (row + 9) / 3 : 2;
                    int center = row < -5 ? x + 1 : x;
                    Rect(center - halfWidth, y + row, 2 * halfWidth + 1, 1, AL.C(255, 152, 40));
                    if (halfWidth > 0) Rect(center, y + row, 1, 1, AL.C(255, 246, 200));
                }
            }
        }
    }
}
