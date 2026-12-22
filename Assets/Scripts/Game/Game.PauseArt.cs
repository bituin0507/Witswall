using UnityEngine;

namespace ArcLance
{
    /// <summary>The pause menu's textures, painted once at twice canvas size so they stay sharp.</summary>
    public sealed partial class Game
    {
        const float PanelPad = 24f, ButtonPad = 8f;
        const int ArtScale = 2;
        static Texture2D pausePanelArt, pauseCrestArt, pauseStatArt, pauseResumeArt, pauseExitArt, pauseGlowArt,
            pausePlayIcon, pauseExitIcon;

        static void EnsurePauseArt()
        {
            if (pausePanelArt != null) return;
            Color cyan = AL.C(70, 214, 255), gold = AL.C(255, 190, 92);
            pausePanelArt = PaintPanel();
            pauseStatArt = PaintPlate(190f, 52f, 0f, 9f, AL.C(13, 40, 66, 0.95f), AL.C(6, 19, 36, 0.95f), AL.C(46, 112, 150), 1.2f, 0f);
            pauseResumeArt = PaintPlate(210f, 54f, ButtonPad, 14f, AL.C(22, 105, 140), AL.C(7, 40, 66), cyan, 2f, 0.5f);
            pauseExitArt = PaintPlate(210f, 54f, ButtonPad, 14f, AL.C(128, 72, 38), AL.C(52, 24, 22), gold, 2f, 0.5f);
            pauseGlowArt = PaintArt(242f, 86f, (x, y) =>
            {
                float d = Chamfered(x - 121f, y - 43f, 105f, 27f, 14f);
                return new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - Mathf.Max(0f, d) / 16f), 2f));
            });

            // a gold-rimmed hexagonal crest with the pause bars
            pauseCrestArt = PaintArt(72f, 72f, (x, y) =>
            {
                float dx = Mathf.Abs(x - 36f), dy = Mathf.Abs(y - 36f);
                float d = Mathf.Max(dx * 0.866f + dy * 0.5f, dy) - 28f;
                Color c = new Color(gold.r, gold.g, gold.b, Mathf.Clamp01(1f - d / 8f) * 0.35f * (d > 0f ? 1f : 0f));
                if (d <= 0f) c = d > -3f ? Color.Lerp(AL.C(186, 118, 46), AL.C(255, 232, 170), 1f - y / 72f)
                    : d > -5f ? AL.C(36, 22, 14) : Color.Lerp(AL.C(20, 66, 98), AL.C(6, 22, 42), y / 72f);
                if (dy < 11f && dx > 3.5f && dx < 10f) c = Color.Lerp(Color.white, AL.C(150, 232, 255), y / 72f);
                return c;
            });

            pausePlayIcon = PaintArt(26f, 26f, (x, y) =>
            {
                bool inside = x >= 6f && x <= 23f && Mathf.Abs(y - 13f) <= (23f - x) * 0.62f;
                return inside ? AL.C(196, 244, 255) : Color.clear;
            });
            // a doorway with an arrow leaving it
            pauseExitIcon = PaintArt(26f, 26f, (x, y) =>
            {
                bool door = (x >= 3f && x <= 6f && y >= 2f && y <= 24f) ||
                    (x >= 3f && x <= 15f && ((y >= 2f && y <= 5f) || (y >= 21f && y <= 24f)));
                bool shaft = x >= 10f && x <= 18f && Mathf.Abs(y - 13f) <= 2f;
                bool head = x >= 17f && x <= 25f && Mathf.Abs(y - 13f) <= (25f - x) * 0.85f;
                return door || shaft || head ? AL.C(255, 228, 184) : Color.clear;
            });
        }

        /// <summary>Distance outside (positive) or inside (negative) a box with cut corners, centred on the origin.</summary>
        static float Chamfered(float x, float y, float halfW, float halfH, float cut)
        {
            x = Mathf.Abs(x); y = Mathf.Abs(y);
            return Mathf.Max(Mathf.Max(x - halfW, y - halfH), (x + y - (halfW + halfH - cut)) * 0.70710678f);
        }

        static Texture2D PaintPanel()
        {
            float width = PauseModal.width, height = PauseModal.height;
            float halfW = width * 0.5f, halfH = height * 0.5f;
            Color cyan = AL.C(70, 214, 255), gold = AL.C(255, 190, 92);
            return PaintArt(width + PanelPad * 2f, height + PanelPad * 2f, (x, y) =>
            {
                float px = x - PanelPad - halfW, py = y - PanelPad - halfH;
                float d = Chamfered(px, py, halfW, halfH, 28f);
                if (d > 0f)
                {
                    // a cyan halo sitting on a soft dark shadow
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - d / PanelPad), 2f);
                    return Color.Lerp(AL.C(0, 3, 10, halo * 0.7f), new Color(cyan.r, cyan.g, cyan.b, halo * 0.55f), halo * halo);
                }

                float t = (py + halfH) / height;
                Color c = Color.Lerp(AL.C(17, 49, 78, 0.98f), AL.C(4, 13, 28, 0.98f), Mathf.Sqrt(t));
                // blueprint grid like the arena floor, fading towards the bottom
                if (Mathf.Repeat(px + 16f, 32f) < 1f || Mathf.Repeat(py, 32f) < 1f)
                    c = Color.Lerp(c, cyan, 0.07f * (1f - t));
                c = Color.Lerp(c, cyan, 0.16f * Mathf.Clamp01(1f - new Vector2(px / halfW, (py + halfH) / 130f).magnitude));

                // gold rim, dark gap, thin cyan inner line
                bool corner = Mathf.Abs(px) > halfW - 58f && Mathf.Abs(py) > halfH - 58f;
                if (d > (corner ? -5f : -2.5f)) return Color.Lerp(AL.C(255, 228, 160), AL.C(176, 110, 46), t);
                if (d > -8f) c = Color.Lerp(c, Color.black, 0.45f);
                else if (d > -9.4f) c = Color.Lerp(c, cyan, 0.55f);
                if (corner && d > -15f && d < -12.5f) c = gold;
                return c;
            });
        }

        static Texture2D PaintPlate(float width, float height, float pad, float cut, Color top, Color bottom, Color edge,
            float rim, float shine)
        {
            float halfW = width * 0.5f, halfH = height * 0.5f;
            return PaintArt(width + pad * 2f, height + pad * 2f, (x, y) =>
            {
                float px = x - pad - halfW, py = y - pad - halfH;
                float d = Chamfered(px, py, halfW, halfH, cut);
                if (d > 0f) return new Color(edge.r, edge.g, edge.b, pad <= 0f ? 0f : Mathf.Pow(Mathf.Clamp01(1f - d / pad), 2f) * 0.45f);
                float t = (py + halfH) / height;
                Color c = Color.Lerp(top, bottom, t);
                if (t < 0.46f) c = Color.Lerp(c, Color.white, shine * 0.22f * (1f - t));      // glassy upper half
                if (d > -rim) return Color.Lerp(edge, Color.white, shine * Mathf.Clamp01(1f - t * 2.2f));
                if (d > -rim - 3f) c = Color.Lerp(c, Color.black, 0.35f);
                if (shine > 0f && py > halfH - 7f && Mathf.Abs(px) < halfW * 0.36f && py < halfH - 4f) c = edge;   // foot light
                return c;
            });
        }

        /// <summary>Paints a texture from a function of canvas units (y down), two samples per texel for smooth edges.</summary>
        static Texture2D PaintArt(float width, float height, System.Func<float, float, Color> colour)
        {
            int w = Mathf.RoundToInt(width * ArtScale), h = Mathf.RoundToInt(height * ArtScale);
            var pixels = new Color32[w * h];
            for (int row = 0; row < h; row++)
                for (int col = 0; col < w; col++)
                {
                    float r = 0f, g = 0f, b = 0f, a = 0f;
                    for (int s = 0; s < 2; s++)
                    {
                        Color c = colour((col + 0.25f + s * 0.5f) / ArtScale, (row + 0.25f + s * 0.5f) / ArtScale);
                        r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                    }
                    if (a > 0f) pixels[(h - 1 - row) * w + col] = new Color(r / a, g / a, b / a, a * 0.5f);
                }
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
