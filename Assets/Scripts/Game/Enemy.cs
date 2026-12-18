using UnityEngine;

namespace ArcLance
{
    internal enum EnemyArsenal
    {
        SiegeGun, RocketLauncher, FlameTurret, ArcTower, MortarLauncher, BeamEmitter, FrostTurret, SpikeLauncher
    }

    /// <summary>
    /// Drifting hunter. Regular enemies come in slow and fast variants and die to any hit. Leaders are bigger,
    /// have hit points and grow stronger every round. Both use the attack assigned to their arsenal.
    /// </summary>
    public sealed class Enemy : MonoBehaviour
    {
        public const int KindCount = 4;
        internal const float MortarRadius = 48f;
        internal const float DashWindup = 0.7f, DashDuration = 0.60f;
        public static readonly string[] KindNames = { "SIEGE GUN", "ROCKET LAUNCHER", "MORTAR LAUNCHER", "SPIKE LAUNCHER" };
        static readonly EnemyArsenal[] StandardArsenal =
            { EnemyArsenal.SiegeGun, EnemyArsenal.BeamEmitter, EnemyArsenal.ArcTower, EnemyArsenal.FrostTurret };
        static readonly EnemyArsenal[] LeaderArsenal =
            { EnemyArsenal.SiegeGun, EnemyArsenal.RocketLauncher, EnemyArsenal.MortarLauncher, EnemyArsenal.SpikeLauncher };
        static readonly float[] KindRadius = { 26f, 22f, 22f, 20f };
        static readonly int[] KindHp = { 5, 3, 3, 2 };
        static readonly float[] KindSpeed = { 55f, 62f, 50f, 66f };
        static readonly int[] KindSides = { 8, 5, 6, 3 };

        public float x, y, vx, vy, r, spawn, phase, speed;
        public float frozen;          // seconds left frozen solid (Stasis ammo)
        public float stun;            // seconds left reeling from a shield bounce / Aegis blast
        public bool wasOutside = true; // was outside the shield ring last frame
        public bool fast, dead;
        internal float attackCooldown, shotWindup;
        internal Vector2 shotTarget;
        internal FortressApproach approach;
        internal float postHold;
        internal EnemyArsenal Arsenal { get; private set; }
        internal float WeaponWindup => Arsenal == EnemyArsenal.MortarLauncher ? 0.95f : 0.48f;
        internal float DashSpeed => speed * (leader ? 4.2f : 2.7f);
        float bodyAngle;

        // ---- leaders ----
        public bool leader;
        public int kind, hp, maxHp;
        public float hitFlash;
        internal int dashPhase;                         // 0 idle, 1 wind-up, 2 dash
        internal float dashT;
        internal Vector2 dashDirection;

        Immediate gfx;

        public static string KindName(int k) { return KindNames[k % KindCount]; }

        public void Init(float px, float py, bool isFast, float ph, float spd, int variant = 0)
        {
            x = px; y = py; fast = isFast; phase = ph; speed = spd;
            Arsenal = fast ? (variant % 2 == 0 ? EnemyArsenal.FlameTurret : EnemyArsenal.SpikeLauncher)
                : StandardArsenal[Mathf.Abs(variant % StandardArsenal.Length)];
            r = fast ? 12f : 17f;
            spawn = 0f; dead = false; frozen = 0f; stun = 0f; wasOutside = true; leader = false;
            bodyAngle = 0f;
            attackCooldown = 0.7f + ph / AL.TAU; shotWindup = 0f;
            dashPhase = 0; dashT = 0f;
            approach = FortressApproach.Core; postHold = 0f;
            hp = maxHp = 1;
            gfx = new Immediate(transform, 100);
            name = fast ? "Enemy (Fast)" : "Enemy";
            transform.localPosition = AL.P(x, y);
        }

        /// <summary>Makes this a leader of the given kind. Hit points, speed and aura grow with the wave number.</summary>
        public void InitLeader(float px, float py, int k, int wave, float ph)
        {
            kind = k % KindCount;
            x = px; y = py; fast = false; phase = ph;
            leader = true;
            Arsenal = LeaderArsenal[kind];
            r = KindRadius[kind];
            maxHp = hp = KindHp[kind] + wave;
            speed = KindSpeed[kind] + 3f * wave;
            spawn = 0f; dead = false; frozen = 0f; stun = 0f; wasOutside = true;
            bodyAngle = 0f;
            attackCooldown = 0.7f + ph / AL.TAU; shotWindup = 0f;
            dashPhase = 0; dashT = 0f;
            approach = FortressApproach.Core; postHold = 0f;
            gfx = new Immediate(transform, 100);
            name = "Leader (" + KindName(kind) + ")";
            transform.localPosition = AL.P(x, y);
        }

        public float Hue => Arsenal switch
        {
            EnemyArsenal.RocketLauncher => 302f,
            EnemyArsenal.FlameTurret => 31f,
            EnemyArsenal.ArcTower => 186f,
            EnemyArsenal.MortarLauncher => 90f,
            EnemyArsenal.BeamEmitter => 332f,
            EnemyArsenal.FrostTurret => 203f,
            EnemyArsenal.SpikeLauncher => 38f,
            _ => 355f
        };
        Color BodyColor => AL.Hsl(Hue, 1f, 0.60f);

        public void Draw(Game g)
        {
            transform.localPosition = AL.P(x, y);
            gfx.Origin = transform.localPosition;
            gfx.Begin();
            if (!dead)
            {
                Sprite body = Gfx.Art?.EnemyBody(Arsenal);
                if (leader) DrawLeader(g, body); else DrawRegular(g, body);
                if (spawn >= 1f && Arsenal != EnemyArsenal.SpikeLauncher) DrawLauncher(g, body != null);
                if (dashPhase == 1 && frozen <= 0f && stun <= 0f) DrawDashWarning();
            }
            gfx.End();
        }

        internal Vector2 WeaponMuzzle(Vector2 target)
        {
            Vector2 center = new Vector2(x, y);
            Vector2 tip = center + (target - center).normalized * (r + 8f);
            return AL.ShotFraction(x, y, tip.x, tip.y) < 1f ? center : tip;
        }

        void DrawLauncher(Game g, bool integrated)
        {
            bool charging = g.State == GState.Play && shotWindup > 0f;
            if (integrated && !charging) return;
            Vector2 target = charging ? shotTarget : new Vector2(g.Player.x, g.Player.y);
            Vector2 muzzle = WeaponMuzzle(target);
            Color edge = frozen > 0f ? AL.C(141, 208, 242) : BodyColor;
            if (!integrated)
            {
                Vector2 start = Vector2.Lerp(new Vector2(x, y), muzzle, 0.37f);
                gfx.Seg(start.x, start.y, muzzle.x, muzzle.y, leader ? 9f : 6f, edge, false);
                gfx.Seg(start.x, start.y, muzzle.x, muzzle.y, leader ? 6f : 3f, AL.C(43, 24, 39), false);
            }
            gfx.Disc(muzzle.x, muzzle.y, 2.2f, edge, false);
            if (!charging) return;

            float charge = 1f - shotWindup / WeaponWindup;
            if (Arsenal == EnemyArsenal.MortarLauncher)
            {
                gfx.Circle(target.x, target.y, MortarRadius, 2f, new Color(edge.r, edge.g, edge.b, 0.45f + charge * 0.5f), true);
                gfx.Glow(target.x, target.y, MortarRadius, new Color(edge.r, edge.g, edge.b, charge * 0.35f));
                return;
            }
            Vector2 stop = Vector2.Lerp(muzzle, target, AL.ShotFraction(muzzle.x, muzzle.y, target.x, target.y));
            gfx.Glow(muzzle.x, muzzle.y, 16f + 9f * charge, new Color(edge.r, edge.g, edge.b, 0.65f));
            gfx.Seg(muzzle.x, muzzle.y, stop.x, stop.y, 1.3f, new Color(edge.r, edge.g, edge.b, 0.22f + charge * 0.35f), true);
        }

        void DrawRegular(Game g, Sprite body)
        {
            bool ice = frozen > 0f;
            float hue = ice ? 200f : Hue;
            Color col = ice ? AL.C(150, 225, 255) : BodyColor;

            // spawn beam
            if (spawn < 1f)
            {
                float k = 1f - spawn;
                float w = 40f * k + 4f;
                gfx.Spr(Gfx.GradV, true, x, y, w, 220f, 0f, AL.Hsl(hue, 1f, 0.65f, 0.6f * k + 0.2f));
            }

            float sc = AL.EaseOut(spawn);
            float ga = 0.25f + 0.75f * spawn;
            int sides = fast ? 4 : 6;
            float rad = r * sc;
            float rot = ice ? 0.6f : g.Now * (fast ? 3f : 0.8f);

            if (rad > 0.2f)
            {
                gfx.Glow(x, y, rad * 2.1f, new Color(col.r, col.g, col.b, 0.32f * ga));

                if (body != null)
                {
                    DrawBodySprite(g, body, rad, ga);
                }
                else
                {
                    Color fill = ice ? AL.C(14, 34, 52) : (fast ? AL.C(42, 24, 7) : AL.C(42, 10, 26));
                    fill.a = ga;
                    gfx.Spr(Gfx.Ngon(sides), false, x, y, rad * 2f, rad * 2f, -rot * Mathf.Rad2Deg, fill);
                    gfx.Poly(x, y, rad, rot, sides, 2.5f * sc, new Color(col.r, col.g, col.b, ga), false);
                    gfx.Poly(x, y, rad * 0.58f, ice ? -0.6f : -g.Now * 1.6f, sides, 1.4f * sc, AL.Hsl(hue, 1f, 0.75f, 0.8f * ga), false);
                    Color marker = AL.Hsl(hue, 1f, 0.81f, 0.66f * ga);
                    for (int i = 0; i < 4; i++)
                    {
                        float bearing = i * Mathf.PI * 0.5f;
                        float dx = Mathf.Cos(bearing), dy = Mathf.Sin(bearing);
                        gfx.Seg(x + dx * (rad + 3f), y + dy * (rad + 3f),
                            x + dx * (rad + 8f), y + dy * (rad + 8f), 1.2f, marker, true);
                    }
                    DrawEye(g, col, rad, ga, ice);
                }

                if (ice) gfx.Circle(x, y, rad + 5f, 1.5f, AL.C(190, 240, 255, 0.7f), true);
            }
        }

        void DrawEye(Game g, Color col, float rad, float ga, bool ice)
        {
            float a = Mathf.Atan2(g.Player.y - y, g.Player.x - x);
            float pulse = ice ? 0.6f : 0.75f + Mathf.Sin(g.Now * 6f + phase) * 0.25f;
            float ex = x + Mathf.Cos(a) * rad * 0.22f, ey = y + Mathf.Sin(a) * rad * 0.22f;
            float er = (r * 0.2f * pulse + 1.5f) * (rad / r);
            gfx.Glow(ex, ey, er * 3f, new Color(col.r, col.g, col.b, 0.45f * ga));
            gfx.Disc(ex, ey, er, new Color(1f, 1f, 1f, ga), false);
        }

        void DrawLeader(Game g, Sprite body)
        {
            bool ice = frozen > 0f;
            float hue = ice ? 200f : Hue;
            Color col = ice ? AL.Hsl(hue, 1f, 0.6f) : BodyColor;
            float sc = AL.EaseOut(spawn);
            float ga = 0.25f + 0.75f * spawn;
            float rad = r * sc;

            // spawn beam, brighter and wider than for regular enemies
            if (spawn < 1f)
            {
                float k = 1f - spawn;
                gfx.Spr(Gfx.GradV, true, x, y, 70f * k + 8f, 260f, 0f, AL.Hsl(hue, 1f, 0.7f, 0.7f * k + 0.25f));
            }
            if (rad < 0.5f) return;

            float rot = Arsenal == EnemyArsenal.SpikeLauncher ? Mathf.Atan2(vy, vx) : g.Now * 0.5f;
            float ratio = (float)hp / Mathf.Max(1, maxHp);
            gfx.Glow(x, y, rad * 2.6f, AL.Hsl(hue, 1f, 0.55f, 0.38f * ga));

            if (body != null)
            {
                DrawBodySprite(g, body, rad, ga);
                if (hitFlash > 0f) gfx.Glow(x, y, rad * 1.2f, AL.C(255, 255, 255, Mathf.Clamp01(hitFlash / 0.15f) * 0.55f));
            }
            else
            {
                int sides = KindSides[kind];
                Color fill = ice ? AL.C(14, 34, 52) : AL.Hsl(hue, 0.6f, 0.13f);
                if (hitFlash > 0f) fill = Color.Lerp(fill, Color.white, Mathf.Clamp01(hitFlash / 0.15f));
                fill.a = ga;
                gfx.Spr(Gfx.Ngon(sides), false, x, y, rad * 2f, rad * 2f, -rot * Mathf.Rad2Deg, fill);
                float lw = kind == 0 ? 4.5f : 3.2f;
                gfx.Poly(x, y, rad, rot, sides, lw * sc, new Color(col.r, col.g, col.b, ga), false);
                gfx.Poly(x, y, rad * 1.22f, -rot * 0.7f, sides, 1.5f, AL.Hsl(hue, 1f, 0.75f, 0.6f * ga), true);
                gfx.Poly(x, y, rad * 0.55f, -rot * 1.6f, sides, 1.6f, AL.Hsl(hue, 1f, 0.8f, 0.85f * ga), false);
                DrawEye(g, col, rad, ga, ice);
            }

            if (ice) gfx.Circle(x, y, rad + 6f, 2f, AL.C(190, 240, 255, 0.8f), true);

            // hit-point bar
            if (spawn >= 1f)
            {
                float bw = 54f, by = y - rad - 15f;
                gfx.Spr(Gfx.Square, false, x, by, bw + 2f, 6f, 0f, AL.C(5, 8, 16, 0.85f));
                gfx.Spr(Gfx.Square, true, x - bw * 0.5f + bw * ratio * 0.5f, by, Mathf.Max(0.5f, bw * ratio), 4f, 0f, AL.Hsl(hue, 1f, 0.62f, 0.95f));
                for (int i = 1; i < maxHp && maxHp <= 20; i++)
                    gfx.Spr(Gfx.Square, false, x - bw * 0.5f + bw * i / maxHp, by, 1f, 4f, 0f, AL.C(5, 8, 16, 0.9f));
            }
        }

        void DrawDashWarning()
        {
            float charge = 1f - dashT / DashWindup;
            Vector2 tip = new Vector2(x, y) + dashDirection * (DashSpeed * DashDuration);
            tip = Vector2.Lerp(new Vector2(x, y), tip, AL.ShotFraction(x, y, tip.x, tip.y));
            gfx.Seg(x, y, tip.x, tip.y, 3f + 5f * charge, AL.C(255, 100, 60, 0.25f + 0.5f * charge), true);
        }

        void DrawBodySprite(Game g, Sprite body, float radius, float alpha)
        {
            if (frozen <= 0f)
            {
                Vector2 facing = dashPhase != 0 ? dashDirection : shotWindup > 0f
                    ? shotTarget - new Vector2(x, y) : new Vector2(g.Player.x - x, g.Player.y - y);
                bodyAngle = -Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg - 90f;
            }
            float size = radius * 2.7f;
            if (frozen <= 0f && (Arsenal == EnemyArsenal.ArcTower || Arsenal == EnemyArsenal.FrostTurret))
                gfx.Circle(x, y, radius * 1.13f, 1.25f, AL.C(255, 85, 117, 0.68f * alpha), true);
            gfx.Spr(body, false, x, y, size, size, bodyAngle,
                frozen > 0f ? AL.C(162, 224, 255, alpha) : new Color(1f, 1f, 1f, alpha));
        }
    }
}
