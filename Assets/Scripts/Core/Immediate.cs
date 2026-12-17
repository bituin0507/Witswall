using System.Collections.Generic;
using UnityEngine;

namespace ArcLance
{
    /// <summary>
    /// A pool of SpriteRenderers / LineRenderers used like an immediate-mode canvas: call Begin(), issue
    /// draw calls in painter's order, call End(). Unused renderers are disabled, never destroyed.
    /// All coordinates are canvas pixels (y down); calls made later in a frame draw on top.
    /// </summary>
    public sealed class Immediate
    {
        const float Z = 0.0002f;

        readonly Transform parent;
        readonly int order;
        readonly List<SpriteRenderer> sprites = new List<SpriteRenderer>();
        readonly List<LineRenderer> lines = new List<LineRenderer>();
        int sUsed, sPrev, lUsed, lPrev, zi;
        readonly Vector2[] tmp = new Vector2[132];

        /// <summary>World-space position of the owning transform (children are placed relative to it).</summary>
        public Vector3 Origin;

        public Immediate(Transform parent, int sortingOrder)
        {
            this.parent = parent;
            order = sortingOrder;
        }

        public void Begin() { sUsed = 0; lUsed = 0; zi = 0; }

        public void End()
        {
            for (int i = sUsed; i < sPrev; i++) sprites[i].enabled = false;
            for (int i = lUsed; i < lPrev; i++) lines[i].enabled = false;
            sPrev = sUsed;
            lPrev = lUsed;
        }

        public void Clear() { Begin(); End(); }

        float NextZ() { return -(zi++) * Z; }

        // ------------------------------------------------------------------ sprites

        /// <summary>Draws a sprite scaled to wPx x hPx canvas pixels, centred (or pivoted) at (cx,cy).</summary>
        public void Spr(Sprite s, bool add, float cx, float cy, float wPx, float hPx, float rotDeg, Color c)
        {
            if (c.a <= 0.004f || wPx <= 0f || hPx <= 0f) return;
            SpriteRenderer r;
            if (sUsed < sprites.Count) r = sprites[sUsed];
            else
            {
                var go = new GameObject("Spr");
                if (!Application.isPlaying) go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(parent, false);
                r = go.AddComponent<SpriteRenderer>();
                r.sortingOrder = order;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                sprites.Add(r);
            }
            sUsed++;
            r.enabled = true;
            r.sprite = s;
            r.sharedMaterial = add ? Gfx.Add : Gfx.Alpha;
            r.color = c;
            Vector2 b = s.bounds.size;
            Transform t = r.transform;
            Vector3 p = AL.P(cx, cy) - Origin;
            p.z = NextZ();
            t.localPosition = p;
            t.localRotation = Quaternion.Euler(0f, 0f, rotDeg);
            t.localScale = new Vector3(wPx * AL.U / b.x, hPx * AL.U / b.y, 1f);
        }

        public void Disc(float cx, float cy, float radius, Color c, bool add)
        {
            Spr(Gfx.Disc, add, cx, cy, radius * 2f, radius * 2f, 0f, c);
        }

        public void Glow(float cx, float cy, float radius, Color c)
        {
            Spr(Gfx.Glow, true, cx, cy, radius * 2f, radius * 2f, 0f, c);
        }

        // ------------------------------------------------------------------ lines

        LineRenderer NextLine()
        {
            LineRenderer lr;
            if (lUsed < lines.Count) lr = lines[lUsed];
            else
            {
                var go = new GameObject("Line");
                if (!Application.isPlaying) go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(parent, false);
                lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.numCapVertices = 2;
                lr.numCornerVertices = 2;
                lr.alignment = LineAlignment.View;
                lr.textureMode = LineTextureMode.Stretch;
                lr.sortingOrder = order;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.generateLightingData = false;
                lines.Add(lr);
            }
            lUsed++;
            lr.enabled = true;
            return lr;
        }

        void Emit(int n, bool loop, float wPx, Color c, bool add)
        {
            if (c.a <= 0.004f || n < 2) return;
            LineRenderer lr = NextLine();
            lr.transform.localPosition = new Vector3(0f, 0f, NextZ());
            lr.loop = loop;
            lr.sharedMaterial = add ? Gfx.Add : Gfx.Alpha;
            float w = Mathf.Max(0.3f, wPx) * AL.U;
            lr.startWidth = w;
            lr.endWidth = w;
            lr.startColor = c;
            lr.endColor = c;
            lr.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = AL.P(tmp[i].x, tmp[i].y) - Origin;
                p.z = 0f;
                lr.SetPosition(i, p);
            }
        }

        public void Seg(float x0, float y0, float x1, float y1, float wPx, Color c, bool add)
        {
            tmp[0] = new Vector2(x0, y0);
            tmp[1] = new Vector2(x1, y1);
            Emit(2, false, wPx, c, add);
        }

        public void Path(Vector2[] pts, int n, bool loop, float wPx, Color c, bool add)
        {
            n = Mathf.Min(n, tmp.Length);
            for (int i = 0; i < n; i++) tmp[i] = pts[i];
            Emit(n, loop, wPx, c, add);
        }

        public void Circle(float cx, float cy, float r, float wPx, Color c, bool add)
        {
            int segs = Mathf.Clamp(Mathf.RoundToInt(r * 0.5f), 20, 96);
            for (int i = 0; i < segs; i++)
            {
                float a = (float)i / segs * AL.TAU;
                tmp[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
            }
            Emit(segs, true, wPx, c, add);
        }

        public void Arc(float cx, float cy, float r, float a0, float a1, float wPx, Color c, bool add)
        {
            int segs = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(a1 - a0) / AL.TAU * 48f), 4, 96);
            for (int i = 0; i <= segs; i++)
            {
                float a = Mathf.Lerp(a0, a1, (float)i / segs);
                tmp[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
            }
            Emit(segs + 1, false, wPx, c, add);
        }

        public void Poly(float cx, float cy, float r, float rot, int sides, float wPx, Color c, bool add)
        {
            for (int i = 0; i < sides; i++)
            {
                float a = rot + (float)i / sides * AL.TAU;
                tmp[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
            }
            Emit(sides, true, wPx, c, add);
        }
    }
}
