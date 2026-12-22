using System.Collections.Generic;
using UnityEngine;

namespace ArcLance
{
    /// <summary>Particles, shockwave rings, debris shards, charge motes and floating score text.</summary>
    public sealed class Fx
    {
        public sealed class Part { public float x, y, vx, vy, life, max, hue, size, drag; public int kind; }
        public sealed class RingFx { public float x, y, r0, r1, life, max, w, hue; public bool glow; }
        public sealed class Shard { public float x, y, vx, vy, rot, vr, life, max, s, hue; }
        public sealed class Mote { public float a, r0, age, life, spin; }
        public sealed class Pop { public float x, y, t, hue; public string txt; }

        public readonly List<Part> Parts = new List<Part>(1024);
        public readonly List<RingFx> Rings = new List<RingFx>(64);
        public readonly List<Shard> Shards = new List<Shard>(64);
        public readonly List<Mote> Motes = new List<Mote>(64);
        public readonly List<Pop> Pops = new List<Pop>(16);

        const int MaxParts = 1600;

        public void Clear()
        {
            Parts.Clear(); Rings.Clear(); Shards.Clear(); Motes.Clear(); Pops.Clear();
        }

        // ------------------------------------------------------------------ spawning

        public void Burst(float x, float y, float ang, float spread, float smin, float smax, int n, float hue,
                          float life, int kind, float size, float drag = 2.4f)
        {
            for (int i = 0; i < n && Parts.Count < MaxParts; i++)
            {
                float a = ang + AL.Rnd(-spread, spread), s = AL.Rnd(smin, smax), l = AL.Rnd(0.45f, 1f) * life;
                Parts.Add(new Part
                {
                    x = x, y = y, vx = Mathf.Cos(a) * s, vy = Mathf.Sin(a) * s, life = l, max = l,
                    hue = hue + AL.Rnd(-14f, 14f), kind = kind, size = size, drag = drag
                });
            }
        }

        public void Spark(float x, float y, float vx, float vy, float life, float hue, int kind, float size, float drag)
        {
            if (Parts.Count >= MaxParts) return;
            Parts.Add(new Part { x = x, y = y, vx = vx, vy = vy, life = life, max = life, hue = hue, kind = kind, size = size, drag = drag });
        }

        public void Ring(float x, float y, float r0, float r1, float life, float w, float hue, bool glow = false)
        {
            Rings.Add(new RingFx { x = x, y = y, r0 = r0, r1 = r1, life = life, max = life, w = w, hue = hue, glow = glow });
        }

        public void AddShard(float x, float y, float vx, float vy, float hue)
        {
            Shards.Add(new Shard
            {
                x = x, y = y, vx = vx, vy = vy, rot = AL.Rnd(0f, AL.TAU), vr = AL.Rnd(-12f, 12f),
                life = AL.Rnd(0.8f, 1.4f), max = 1.4f, s = AL.Rnd(6f, 13f), hue = hue
            });
        }

        public void AddMote(float a, float r0, float life, float spin)
        {
            Motes.Add(new Mote { a = a, r0 = r0, age = 0f, life = life, spin = spin });
        }

        public void PopText(float x, float y, string txt, float hue)
        {
            Pops.Add(new Pop { x = x, y = y, txt = txt, hue = hue, t = 0f });
        }

        // ------------------------------------------------------------------ simulation

        public void Tick(float dt)
        {
            for (int i = Motes.Count - 1; i >= 0; i--)
            {
                Motes[i].age += dt;
                if (Motes[i].age >= Motes[i].life) RemoveAtSwap(Motes, i);
            }
            for (int i = Parts.Count - 1; i >= 0; i--)
            {
                Part o = Parts[i];
                o.life -= dt;
                if (o.life <= 0f) { RemoveAtSwap(Parts, i); continue; }
                float k = Mathf.Exp(-o.drag * dt);
                o.vx *= k; o.vy *= k; o.x += o.vx * dt; o.y += o.vy * dt;
            }
            for (int i = Rings.Count - 1; i >= 0; i--)
            {
                Rings[i].life -= dt;
                if (Rings[i].life <= 0f) RemoveAtSwap(Rings, i);
            }
            for (int i = Shards.Count - 1; i >= 0; i--)
            {
                Shard s = Shards[i];
                s.life -= dt;
                if (s.life <= 0f) { RemoveAtSwap(Shards, i); continue; }
                float k = Mathf.Exp(-2.2f * dt);
                s.vx *= k; s.vy *= k; s.x += s.vx * dt; s.y += s.vy * dt; s.rot += s.vr * dt; s.vr *= k;
                AL.PushOut(ref s.x, ref s.y, 3f);
            }
        }

        public void TickPops(float rdt)
        {
            for (int i = Pops.Count - 1; i >= 0; i--)
            {
                Pops[i].t += rdt;
                if (Pops[i].t > 1.1f) Pops.RemoveAt(i);
            }
        }

        static void RemoveAtSwap<T>(List<T> list, int i)
        {
            int last = list.Count - 1;
            list[i] = list[last];
            list.RemoveAt(last);
        }

        // ------------------------------------------------------------------ drawing (all additive)

        public void Draw(Immediate g)
        {
            for (int i = 0; i < Rings.Count; i++)
            {
                RingFx r = Rings[i];
                float a = r.life / r.max;
                float k = AL.EaseOut(1f - a), rad = r.r0 + (r.r1 - r.r0) * k;
                if (r.glow)
                {
                    if (rad < 1f) continue;
                    g.Glow(r.x, r.y, rad, AL.Hsl(r.hue, 1f, 0.7f, a * 0.55f));
                    g.Glow(r.x, r.y, rad * 0.4f, AL.Hsl(r.hue, 1f, 0.9f, a * 0.45f));
                }
                else if (r.w > 0f)
                {
                    g.Circle(r.x, r.y, Mathf.Max(0.5f, rad), Mathf.Max(0.5f, r.w * a),
                             AL.Hsl(r.hue, 1f, r.hue == 0f ? 1f : 0.7f, a), true);
                }
            }

            for (int i = 0; i < Parts.Count; i++)
            {
                Part o = Parts[i];
                float a = o.life / o.max;
                if (o.kind == 1)
                {
                    float len = AL.Hyp(o.vx, o.vy) * 0.035f;
                    if (len < 0.6f) len = 0.6f;
                    float rot = Mathf.Atan2(-o.vy, o.vx) * Mathf.Rad2Deg;
                    g.Spr(Gfx.Bar, true, o.x, o.y, len, Mathf.Max(0.5f, o.size * a), rot, AL.Hsl(o.hue, 1f, 0.6f + a * 0.3f, a));
                }
                else
                {
                    float rad = Mathf.Max(0.3f, o.size * (0.3f + 0.7f * a));
                    g.Disc(o.x, o.y, rad, AL.Hsl(o.hue, 1f, 0.65f, a * 0.9f), true);
                }
            }

            for (int i = 0; i < Shards.Count; i++)
            {
                Shard s = Shards[i];
                float a = Mathf.Clamp01(s.life / 0.5f);
                g.Spr(Gfx.ShardTri, true, s.x, s.y, s.s * 2f, s.s * 2f, -s.rot * Mathf.Rad2Deg, AL.Hsl(s.hue, 1f, 0.5f, a * 0.25f));
                float c = Mathf.Cos(s.rot), n = Mathf.Sin(s.rot);
                var pts = shardPts;
                Local(pts, 0, s, c, n, s.s, 0f);
                Local(pts, 1, s, c, n, -s.s * 0.6f, s.s * 0.7f);
                Local(pts, 2, s, c, n, -s.s * 0.4f, -s.s * 0.8f);
                g.Path(pts, 3, true, 2f, AL.Hsl(s.hue, 1f, 0.65f, a), true);
            }
        }

        readonly Vector2[] shardPts = new Vector2[3];

        static void Local(Vector2[] pts, int i, Shard s, float c, float n, float lx, float ly)
        {
            pts[i] = new Vector2(s.x + lx * c - ly * n, s.y + lx * n + ly * c);
        }
    }
}
