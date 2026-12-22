using UnityEngine;

namespace ArcLance
{
    /// <summary>The emblem at the foot of the screen: a castle shield with swept gold wings, painted with smooth edges.</summary>
    public sealed partial class Game
    {
        const float EmblemWidth = 240f, EmblemHeight = 52f, EmblemX = 864f, EmblemY = 686f;
        static Sprite footerEmblem;

        static readonly Vector2[] EmblemShield =
        {
            new Vector2(-16f, -15f), new Vector2(0f, -19f), new Vector2(16f, -15f), new Vector2(15f, 1f),
            new Vector2(10f, 10f), new Vector2(0f, 19f), new Vector2(-10f, 10f), new Vector2(-15f, 1f)
        };

        void DrawFooterEmblem(Immediate g)
        {
            if (footerEmblem == null)
            {
                Texture2D art = PaintArt(EmblemWidth, EmblemHeight, (x, y) => EmblemColour(x - EmblemWidth * 0.5f, y - EmblemHeight * 0.5f));
                footerEmblem = Sprite.Create(art, new Rect(0f, 0f, art.width, art.height), new Vector2(0.5f, 0.5f), 100f,
                    0, SpriteMeshType.FullRect);
                footerEmblem.hideFlags = HideFlags.HideAndDontSave;
            }
            g.Spr(footerEmblem, false, EmblemX, EmblemY, EmblemWidth, EmblemHeight, 0f, Color.white);
        }

        /// <summary>The emblem's colour at a point measured from its centre, y downwards.</summary>
        static Color EmblemColour(float x, float y)
        {
            Color pale = AL.C(255, 236, 178), deep = AL.C(190, 122, 50), cyan = AL.C(78, 224, 255);
            Color gold = Color.Lerp(pale, deep, Mathf.InverseLerp(-17f, 17f, y));
            float side = Mathf.Abs(x);                      // both halves are the same drawing
            Color c = Color.clear;

            // a cyan light on each side
            float light = Capsule(side, y, new Vector2(80f, 9f), new Vector2(106f, 9f), 1.5f, 1.5f);
            c = Over(c, cyan, 0.5f * Mathf.Pow(Mathf.Clamp01(1f - light / 6f), 2f));
            if (light <= 0f) c = Over(c, Color.Lerp(cyan, Color.white, Mathf.Clamp01(-light / 1.5f)), 1f);

            // the wing: down from the shoulder of the shield, then level, thinning to a point
            float wing = Mathf.Min(Capsule(side, y, new Vector2(15f, -13f), new Vector2(44f, 3f), 2f, 1.4f),
                Capsule(side, y, new Vector2(44f, 3f), new Vector2(68f, 3f), 1.4f, 0.5f));
            c = Over(c, Color.black, 0.45f * Mathf.Clamp01(1f - wing / 3f));
            if (wing <= 0f) c = Over(c, Color.Lerp(pale, deep, Mathf.InverseLerp(-14f, 8f, y)), 1f);
            // its fainter echo underneath
            float echo = Mathf.Min(Capsule(side, y, new Vector2(16f, -6f), new Vector2(35f, 9f), 0.8f, 0.8f),
                Capsule(side, y, new Vector2(35f, 9f), new Vector2(60f, 9f), 0.8f, 0.2f));
            if (echo <= 0f) c = Over(c, AL.C(108, 168, 208), 0.8f);
            // a gem where the wing ends
            float gem = (Mathf.Abs(side - 72f) + Mathf.Abs(y - 3f) - 4f) * 0.707f;
            if (gem <= 0f) c = Over(c, gold, 1f);

            // the shield: halo, gold rim, dark seam, steel line, night-blue field
            float d = PolygonDistance(x, y, EmblemShield);
            if (d > 0f)
            {
                c = Over(c, Color.black, 0.55f * Mathf.Clamp01(1f - d / 4f));
                return Over(c, AL.C(255, 190, 92), 0.28f * Mathf.Pow(Mathf.Clamp01(1f - d / 7f), 2f));
            }
            if (d > -2.6f) return gold;
            if (d > -3.8f) return AL.C(40, 24, 14);
            if (d > -4.8f) return AL.C(96, 156, 196);
            Color field = Color.Lerp(AL.C(24, 70, 108), AL.C(5, 17, 34), Mathf.InverseLerp(-15f, 14f, y));

            // the castle: curtain wall, two towers and a taller keep with a gate
            bool wall = side <= 8f && y >= 1f && y <= 7f;
            bool tower = side >= 4.6f && side <= 9f && y >= -4f && y <= 7f;
            bool towerTeeth = y >= -6.6f && y < -4f && ((side >= 4.6f && side <= 6f) || (side >= 7.6f && side <= 9f));
            bool keep = side <= 3.2f && y >= -7f && y <= 7f;
            bool keepTeeth = y >= -9.8f && y < -7f && (side <= 0.8f || (side >= 1.9f && side <= 3.2f));
            bool gate = (side <= 1.7f && y >= 3.6f && y <= 7f) || side * side + (y - 3.6f) * (y - 3.6f) <= 1.7f * 1.7f;
            if (gate) return AL.C(8, 20, 36);
            if (wall || tower || towerTeeth || keep || keepTeeth) return Color.Lerp(pale, deep, Mathf.InverseLerp(-9f, 13f, y));
            return field;
        }

        static Color Over(Color under, Color colour, float alpha)
        {
            float a = alpha + under.a * (1f - alpha);
            if (a <= 0f) return Color.clear;
            Color c = (colour * alpha + under * (under.a * (1f - alpha))) / a;
            c.a = a;
            return c;
        }

        /// <summary>Signed distance to a line with round ends whose radius changes from one end to the other.</summary>
        static float Capsule(float x, float y, Vector2 from, Vector2 to, float startRadius, float endRadius)
        {
            Vector2 p = new Vector2(x, y), line = to - from;
            float t = Mathf.Clamp01(Vector2.Dot(p - from, line) / line.sqrMagnitude);
            return (p - (from + line * t)).magnitude - Mathf.Lerp(startRadius, endRadius, t);
        }

        /// <summary>Distance to a polygon's edge, negative inside it.</summary>
        static float PolygonDistance(float x, float y, Vector2[] points)
        {
            bool inside = false;
            float nearest = float.MaxValue;
            for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
            {
                Vector2 a = points[i], b = points[j];
                nearest = Mathf.Min(nearest, Capsule(x, y, a, b, 0f, 0f));
                if (a.y > y != b.y > y && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside ? -nearest : nearest;
        }
    }
}
