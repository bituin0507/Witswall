using UnityEngine;

namespace ArcLance
{
    /// <summary>The player's gun-drone: simulation state plus its neon rendering.</summary>
    public sealed class PlayerShip : MonoBehaviour
    {
        public float x = 150f, y = 360f, vx, vy, r = 14f, inv, aim, recoil, trailT;
        public int hp = 3;
        internal float chill;

        Immediate gfx;
        readonly Vector2[] barrel = new Vector2[4];

        public void Init()
        {
            gfx = new Immediate(transform, 110);
            ResetState();
        }

        public void ResetState()
        {
            x = AL.PlayerStartX; y = AL.PlayerStartY; vx = vy = 0f; hp = 3; inv = 0f; recoil = 0f; trailT = 0f;
            chill = 0f;
        }

        internal float BarrelLength(WeaponKind kind) => (kind switch
        {
            WeaponKind.Pierce => 32f,
            WeaponKind.Nova => 23f,
            WeaponKind.Fan => 23f,
            WeaponKind.Stasis => 27f,
            WeaponKind.Aegis => 22f,
            _ => 26f
        }) - recoil;

        public void Draw(Game g)
        {
            transform.localPosition = AL.P(x, y);
            gfx.Origin = transform.localPosition;
            gfx.Begin();

            Sprite body = Gfx.Art?.PlayerBody;
            bool hidden = g.State == GState.Over || (body == null && inv > 0f && Mathf.FloorToInt(g.Now * 18f) % 2 == 0);
            if (!hidden)
            {
                if (chill > 0f)
                    gfx.Circle(x, y, r * 2.1f, 1.6f, AL.C(160, 226, 255, Mathf.Clamp01(chill * 2f)), true);
                WeaponDef weapon = g.CurrentWeapon;
                float c = g.St == FireState.Wind ? Mathf.Clamp01(g.StT / AL.Wind) : 0f;
                Vector2 muzzle = g.Muzzle();
                float bl = Mathf.Max(7f, Vector2.Distance(new Vector2(x, y), muzzle));
                float ca = Mathf.Cos(aim), sa = Mathf.Sin(aim);

                if (body != null)
                {
                    float visibility = inv > 0f ? 0.78f + 0.22f * Mathf.Cos(g.Now * 36f) : 1f;
                    float size = r * 3.6f;
                    float track = size * 0.52f;
                    gfx.Spr(Gfx.Glow, false, x, y + 3f, size * 1.25f, size * 1.08f, 0f, AL.C(3, 10, 20, 0.8f));
                    gfx.Glow(x, y, track + 10f + 7f * c, AL.C(26, 207, 255, (0.25f + 0.16f * c) * visibility));
                    Color rim = AL.C(131, 239, 255, (0.55f + 0.18f * c) * visibility);
                    gfx.Arc(x, y, track, aim + 0.6f, aim + 2.25f, 1.3f, rim, true);
                    gfx.Arc(x, y, track, aim - 2.25f, aim - 0.6f, 1.3f, rim, true);

                    float kick = recoil * 0.25f;
                    gfx.Spr(body, false, x - ca * kick, y - sa * kick, size, size, -aim * Mathf.Rad2Deg,
                        new Color(1f, 1f, 1f, visibility));
                    SetLocal(0, track, -3.5f, ca, sa);
                    SetLocal(1, track + 4f, 0f, ca, sa);
                    SetLocal(2, track, 3.5f, ca, sa);
                    gfx.Path(barrel, 3, false, 1.4f, AL.C(195, 250, 255, 0.85f * visibility), true);
                    if (c > 0f && bl > r)
                        gfx.Glow(muzzle.x, muzzle.y, 8f + 8f * c, AL.Hsl(weapon.hue, 1f, 0.65f, 0.6f * c));
                }
                else
                {
                    gfx.Glow(x, y, 70f + c * 40f, AL.C(61, 230, 255, 0.16f + c * 0.18f));
                    gfx.Glow(x, y, 32f + c * 12f, AL.C(61, 230, 255, 0.22f + c * 0.22f));
                    Color stroke = AL.Hsl(weapon.hue, 1f, 0.63f + c * 0.25f);
                    float tipWidth = weapon.kind switch
                    {
                        WeaponKind.Nova => 7f,
                        WeaponKind.Fan => 8f,
                        WeaponKind.Pierce => 3f,
                        _ => 4f
                    };
                    float mid = (6f + bl) * 0.5f;
                    gfx.Spr(Gfx.Square, false, x + ca * mid, y + sa * mid, bl - 6f, 12f, -aim * Mathf.Rad2Deg, AL.C(16, 36, 60));
                    SetLocal(0, 6f, -6f, ca, sa); SetLocal(1, bl, -tipWidth, ca, sa);
                    SetLocal(2, bl, tipWidth, ca, sa); SetLocal(3, 6f, 6f, ca, sa);
                    gfx.Path(barrel, 4, true, 2f, stroke, false);
                    if (bl > r)
                    {
                        gfx.Spr(Gfx.Disc, false, muzzle.x, muzzle.y, 4f, tipWidth * 1.7f, -aim * Mathf.Rad2Deg, stroke);
                        gfx.Glow(muzzle.x, muzzle.y, 10f + 8f * c, AL.Hsl(weapon.hue, 1f, 0.6f, 0.25f + 0.5f * c));
                    }

                    gfx.Disc(x, y, r, AL.C(13, 27, 48), false);
                    gfx.Circle(x, y, r, 2f, stroke, false);
                    gfx.Arc(x, y, r - 4f, aim + 0.6f, aim + AL.TAU - 0.6f, 1f, AL.C(120, 230, 255, 0.5f), false);

                    float cx = x + ca, cy = y + sa;
                    gfx.Glow(cx, cy, 13f + c * 3f, AL.C(61, 230, 255, 0.55f));
                    gfx.Disc(cx, cy, 4f + c * 2f, AL.Hsl(190f, 1f, 0.7f + c * 0.28f), false);
                }
            }
            gfx.End();
        }

        void SetLocal(int i, float lx, float ly, float ca, float sa)
        {
            barrel[i] = new Vector2(x + lx * ca - ly * sa, y + lx * sa + ly * ca);
        }
    }
}
