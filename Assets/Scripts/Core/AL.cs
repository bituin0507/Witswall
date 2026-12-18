using UnityEngine;

namespace ArcLance
{
    /// <summary>Axis-aligned obstacle in arena (canvas-pixel) space, origin top-left, y down.</summary>
    public struct Box
    {
        public float x, y, w, h;
        public Box(float x, float y, float w, float h) { this.x = x; this.y = y; this.w = w; this.h = h; }
    }

    /// <summary>
    /// Shared constants and helpers. All gameplay runs in the same 1280x720 "canvas pixel" space as the
    /// original HTML (y down) and is converted to Unity world units (40 px = 1 unit, y up) only for rendering.
    /// </summary>
    public static class AL
    {
        public const float W = 1280f, H = 720f, T = 24f;
        public const float TAU = 6.28318531f;
        public const float U = 0.025f;               // world units per canvas pixel

        public const float Wind = 0.34f;             // charge time
        public const float Cool = 0.26f;             // cooldown

        // ---- bolt tuning ----
        public const float BoltFade = 0.35f;         // fade-out time at the end of a bolt's life

        // ---- castle ----
        // The keep has open approaches through the north, south and east walls.
        public const int FortressFirst = 4, FortressCount = 13;
        public const int StaticCount = FortressFirst + FortressCount;   // boundary + castle; obstacles follow
        public const float CoreX = 228f, CoreY = 350f, CoreR = 30f;
        public const float PlayerStartX = 228f, PlayerStartY = 400f;
        public const float GateHalfWidth = 38f, NorthWallY = 237f, SouthWallY = 439f, CurtainHeight = 24f;
        public const float FortressWestX = 109f, FortressEastX = 359f;
        const float GateLeft = CoreX - GateHalfWidth, GateRight = CoreX + GateHalfWidth;

        /// <summary>Boundary + castle walls. These never move.</summary>
        public static readonly Box[] StaticBoxes =
        {
            // arena boundary
            new Box(0, 0, W, T), new Box(0, H - T, W, T), new Box(0, 0, T, H), new Box(W - T, 0, T, H),
            // Curtain walls first, then corner and gate towers in painter's order.
            new Box(143, NorthWallY, GateLeft - 143, CurtainHeight),
            new Box(GateRight, NorthWallY, 311 - GateRight, CurtainHeight),
            new Box(143, SouthWallY, GateLeft - 143, CurtainHeight),
            new Box(GateRight, SouthWallY, 311 - GateRight, CurtainHeight),
            new Box(109, 253, 25, 193),
            new Box(326, 253, 23, 51), new Box(326, 396, 23, 50),
            new Box(109, 227, 47, 42), new Box(301, 227, 48, 42),
            new Box(109, 431, 47, 42), new Box(301, 431, 48, 42),
            new Box(320, 280, 39, 36), new Box(320, 384, 39, 36)
        };
        /// <summary>Everything solid right now: StaticBoxes followed by this wave's obstacles. Rebuilt every wave.</summary>
        public static Box[] Boxes = Compose(new Box[0]);

        static Box[] Compose(Box[] obstacles)
        {
            var all = new Box[StaticBoxes.Length + obstacles.Length];
            System.Array.Copy(StaticBoxes, all, StaticBoxes.Length);
            System.Array.Copy(obstacles, 0, all, StaticBoxes.Length, obstacles.Length);
            return all;
        }

        public static void SetObstacles(Box[] obstacles) { Boxes = Compose(obstacles); }

        public static Vector3 P(float x, float y) { return new Vector3(x * U - 16f, 9f - y * U, 0f); }
        public static float Rnd(float a, float b) { return Random.Range(a, b); }
        public static float Hyp(float a, float b) { return Mathf.Sqrt(a * a + b * b); }
        public static float EaseOut(float t) { float k = 1f - t; return 1f - k * k * k; }

        public static Color C(int r, int g, int b, float a = 1f) { return new Color(r / 255f, g / 255f, b / 255f, a); }

        public static Color Hsl(float h, float s, float l, float a = 1f)
        {
            h = (((h % 360f) + 360f) % 360f) / 360f;
            l = Mathf.Clamp01(l);
            float q = l < 0.5f ? l * (1f + s) : l + s - l * s;
            float p = 2f * l - q;
            return new Color(HueToRgb(p, q, h + 1f / 3f), HueToRgb(p, q, h), HueToRgb(p, q, h - 1f / 3f), a);
        }

        static float HueToRgb(float p, float q, float t)
        {
            if (t < 0f) t += 1f;
            if (t > 1f) t -= 1f;
            if (t < 1f / 6f) return p + (q - p) * 6f * t;
            if (t < 0.5f) return q;
            if (t < 2f / 3f) return p + (q - p) * (2f / 3f - t) * 6f;
            return p;
        }

        /// <summary>Index of the solid containing (x,y) (grown by pad), or -1.</summary>
        public static int InRect(float x, float y, float pad)
        {
            for (int i = 0; i < Boxes.Length; i++)
            {
                Box r = Boxes[i];
                if (x > r.x - pad && x < r.x + r.w + pad && y > r.y - pad && y < r.y + r.h + pad) return i;
            }
            return -1;
        }

        public static bool InCore(float x, float y) { return Hyp(x - CoreX, y - CoreY) < CoreR; }

        /// <summary>Returns the fraction of a shot's segment before it reaches the first wall that blocks it.</summary>
        public static float ShotFraction(float x, float y, float targetX, float targetY, bool ignoreFortress = false)
        {
            float dx = targetX - x, dy = targetY - y, nearest = 1f;
            for (int i = 0; i < Boxes.Length; i++)
            {
                if (ignoreFortress && i >= FortressFirst && i < StaticCount) continue;
                Box box = Boxes[i];
                float enter = 0f, exit = nearest;
                if (ClipShotAxis(x, dx, box.x, box.x + box.w, ref enter, ref exit) &&
                    ClipShotAxis(y, dy, box.y, box.y + box.h, ref enter, ref exit))
                    nearest = enter;
            }
            return nearest;
        }

        static bool ClipShotAxis(float start, float delta, float min, float max, ref float enter, ref float exit)
        {
            if (Mathf.Abs(delta) < 0.00001f) return start > min && start < max;
            float a = (min - start) / delta, b = (max - start) / delta;
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            exit = Mathf.Min(exit, Mathf.Max(a, b));
            return enter < exit;
        }

        /// <summary>Pushes a circle out of every solid.</summary>
        public static void PushOut(ref float ex, ref float ey, float er)
        {
            for (int i = 0; i < Boxes.Length; i++)
            {
                Box r = Boxes[i];
                float cx = Mathf.Clamp(ex, r.x, r.x + r.w), cy = Mathf.Clamp(ey, r.y, r.y + r.h);
                float dx = ex - cx, dy = ey - cy, d2 = dx * dx + dy * dy;
                if (d2 < er * er)
                {
                    if (d2 > 1e-6f)
                    {
                        float d = Mathf.Sqrt(d2), k = (er - d) / d;
                        ex += dx * k; ey += dy * k;
                    }
                    else
                    {
                        float l = ex - r.x, rr = r.x + r.w - ex, t = ey - r.y, b = r.y + r.h - ey;
                        float m = Mathf.Min(Mathf.Min(l, rr), Mathf.Min(t, b));
                        if (m == l) ex = r.x - er;
                        else if (m == rr) ex = r.x + r.w + er;
                        else if (m == t) ey = r.y - er;
                        else ey = r.y + r.h + er;
                    }
                }
            }
        }
    }
}
