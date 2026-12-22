using System.Collections.Generic;
using UnityEngine;

namespace ArcLance
{
    /// <summary>
    /// A projectile shared by player weapons and enemy launchers.
    /// Bolts hit masonry and obstacles and expire after their weapon's lifetime.
    /// </summary>
    public sealed class Bolt : MonoBehaviour
    {
        public float x, y, vx, vy, a, age;
        public int bounces;
        public bool dead;
        public bool Hostile { get; private set; }
        public WeaponDef def;

        readonly List<Vector2> trail = new List<Vector2>(48);
        readonly List<Enemy> pierced = new List<Enemy>();
        Game g;
        Immediate gfx;
        LineRenderer glowLine, coreLine;
        float hue;
        bool ignoreFortress;

        public void Init(Game game, float sx, float sy, float ang, WeaponDef d, bool hostile, float? hueOverride = null,
            bool fromSoldier = false)
        {
            g = game; def = d;
            Hostile = hostile;
            ignoreFortress = !Hostile && !fromSoldier;
            hue = hueOverride ?? def.hue;
            x = sx; y = sy; a = ang;
            vx = Mathf.Cos(a) * def.speed;
            vy = Mathf.Sin(a) * def.speed;
            trail.Add(new Vector2(x, y));

            glowLine = MakeTrail("Trail Glow", 4f, hostile ? 12f : 24f, AL.Hsl(hue, 1f, 0.58f), 0.35f, 131);
            coreLine = MakeTrail("Trail Core", 1f, hostile ? 3f : 5f, AL.Hsl(hue, 0.9f, 0.93f), 0.95f, 132);
            gfx = new Immediate(transform, 133);
            name = "Bolt (" + def.name + ")";
        }

        LineRenderer MakeTrail(string label, float minW, float maxW, Color c, float alpha, int sortOrder)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 3;
            lr.alignment = LineAlignment.View;
            lr.sharedMaterial = Gfx.Add;
            lr.sortingOrder = sortOrder;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.widthMultiplier = maxW * AL.U;
            lr.widthCurve = AnimationCurve.Linear(0f, minW / maxW, 1f, 1f);
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 1f) });
            lr.colorGradient = grad;
            lr.positionCount = 0;
            return lr;
        }

        bool Explosive => !Hostile && (def.kind == WeaponKind.Nova || def.kind == WeaponKind.Stasis);

        public void Tick(float dt)
        {
            if (dead) return;
            age += dt;

            float speed = AL.Hyp(vx, vy);
            int n = Mathf.Max(1, Mathf.CeilToInt(speed * dt / 5f));
            for (int i = 0; i < n && !dead; i++)
            {
                float oldX = x, oldY = y;
                // move one axis at a time so each wall face reflects exactly one velocity component
                float sx = vx * dt / n;
                if (AL.ShotFraction(x, y, x + sx, y, ignoreFortress) < 1f) Reflect(-Mathf.Sign(sx), 0f);
                else x += sx;
                if (dead) break;

                float sy = vy * dt / n;
                if (AL.ShotFraction(x, y, x, y + sy, ignoreFortress) < 1f) Reflect(0f, -Mathf.Sign(sy));
                else y += sy;
                if (dead) break;

                trail.Add(new Vector2(x, y));
                if (trail.Count > 46) trail.RemoveAt(0);

                if (Hostile)
                {
                    dead = g.HitWithHostileBolt(oldX, oldY, x, y, a, def);
                    continue;
                }

                // helix + ember trail (short-lived sparkle only)
                float ph = age * 55f + i * 0.4f, px = -Mathf.Sin(a), py = Mathf.Cos(a);
                for (int k = 0; k < 2; k++)
                {
                    float s = Mathf.Sin(ph + k * Mathf.PI) * 8f;
                    g.FX.Spark(x + px * s, y + py * s, AL.Rnd(-10f, 10f), AL.Rnd(-10f, 10f), 0.28f, hue + (k == 1 ? 10f : -15f), 0, 2.2f, 3f);
                }
                if (Random.value < 0.25f)
                    g.FX.Spark(x, y, AL.Rnd(-90f, 90f), AL.Rnd(-90f, 90f), 0.5f, hue, 1, 1.6f, 3f);

                for (int e = 0; e < g.Enemies.Count; e++)
                {
                    Enemy en = g.Enemies[e];
                    if (en.dead || en.spawn < 1f || AL.Hyp(x - en.x, y - en.y) >= en.r + 7f ||
                        AL.ShotFraction(x, y, en.x, en.y, ignoreFortress) < 1f) continue;

                    if (def.kind == WeaponKind.Pierce)
                    {
                        if (pierced.Contains(en)) continue;        // each enemy is hit once, then the bolt keeps flying
                        pierced.Add(en);
                        g.DamageEnemy(en, def.damage, x, y, a);
                        continue;
                    }
                    dead = true;
                    if (Explosive) g.Detonate(def, x, y, a); else g.DamageEnemy(en, def.damage, x, y, a);
                    break;
                }
            }

            if (!dead && age >= def.lifetime)
            {
                dead = true;
                if (Explosive) g.Detonate(def, x, y, a); else g.OnBoltExpired(x, y, hue);
            }

            // shrink the trail away as the bolt fades out
            if (!dead && def.lifetime - age < AL.BoltFade && trail.Count > 2) trail.RemoveAt(0);
        }

        void Reflect(float nx, float ny)
        {
            if (nx != 0f) vx = -vx; else vy = -vy;
            a = Mathf.Atan2(vy, vx);
            bounces++;
            if (Hostile) g.OnBoltExpired(x, y, hue);
            else g.OnBoltBounce(x, y, nx, ny, hue);
            if (bounces >= def.wallHits)
            {
                dead = true;                       // spent
                if (Explosive) g.Detonate(def, x, y, a);
            }
        }

        public void Draw()
        {
            transform.localPosition = AL.P(x, y);
            Vector3 o = transform.localPosition;
            gfx.Origin = o;

            SetTrail(glowLine, o);
            SetTrail(coreLine, o);

            float f = Mathf.Clamp01((def.lifetime - age) / AL.BoltFade);
            float sc = 0.35f + 0.65f * f;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            float big = def.kind == WeaponKind.Nova ? 1.5f : 1f;

            gfx.Begin();
            if (Hostile)
            {
                Color color = AL.Hsl(hue, 1f, 0.62f, f);
                gfx.Glow(x, y, 28f * sc, AL.Hsl(hue, 1f, 0.56f, 0.58f * f));
                gfx.Spr(Gfx.Disc, false, x, y, 19f * sc, 8f * sc, -a * Mathf.Rad2Deg, color);
                gfx.Seg(x - ca * 5f, y - sa * 5f, x + ca * 5f, y + sa * 5f, 2f, AL.Hsl(hue, 1f, 0.88f, f), true);
                gfx.End();
                return;
            }
            gfx.Glow(x, y, 180f * sc, AL.Hsl(hue, 1f, 0.6f, 0.22f * f));
            gfx.Glow(x, y, 46f * sc * big, AL.Hsl(hue, 1f, 0.72f, 0.7f * f));
            Sprite projectile = Gfx.Art?.PlayerProjectile(def.kind);
            if (projectile != null)
            {
                float size = (def.kind == WeaponKind.Nova ? 34f : 28f) * sc;
                gfx.Spr(projectile, false, x, y, size, size, -a * Mathf.Rad2Deg - 90f, new Color(1f, 1f, 1f, f));
                gfx.End();
                return;
            }
            gfx.Glow(x, y, 18f * sc * big, AL.C(255, 255, 255, 0.9f * f));
            gfx.Spr(Gfx.Disc, true, x, y, 30f * sc * big, 10f * sc * big, -a * Mathf.Rad2Deg, new Color(1f, 1f, 1f, f));

            Color line = AL.Hsl(hue, 1f, 0.9f, 0.9f * f);
            float back = (30f + AL.Rnd(0f, 10f)) * sc, front = 30f * sc;
            gfx.Seg(x - ca * back, y - sa * back, x + ca * front, y + sa * front, 1.5f, line, true);
            float side = (12f + AL.Rnd(0f, 4f)) * sc;
            gfx.Seg(x + sa * side, y - ca * side, x - sa * side, y + ca * side, 1.5f, line, true);
            gfx.End();
        }

        void SetTrail(LineRenderer lr, Vector3 origin)
        {
            int n = trail.Count;
            if (n < 2) { lr.positionCount = 0; return; }
            lr.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = AL.P(trail[i].x, trail[i].y) - origin;
                p.z = 0f;
                lr.SetPosition(i, p);
            }
        }
    }
}
