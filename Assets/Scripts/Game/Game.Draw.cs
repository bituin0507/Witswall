using System.Collections.Generic;
using UnityEngine;

namespace ArcLance
{
    public sealed partial class Game
    {
        // ammo bar geometry (canvas px)
        const float SlotH = 104f, SlotGap = 6f, SlotY = 684f - SlotH, SlotX0 = 46f;
        const float SlotHeaderY = 11f, SlotArtTop = 19f, SlotArtBottom = 69f, SlotNameY = 78f, SlotStatusY = 91f;
        float SlotW => Mathf.Min(88f, (AL.W - 2f * SlotX0 + SlotGap) / (weapons.Length + 1) - SlotGap);
        const string ShakePreference = "ArcLance.ScreenShake";
        static readonly Rect ShakeControl = new Rect(1210f, 7f, 35f, 27f);
        static readonly Rect ScoreRail = new Rect(25f, 11f, 359f, 29f);
        static readonly Rect StatusRail = new Rect(897f, 11f, 356f, 29f);
        static readonly Rect ScorePanel = new Rect(33f, 54f, 295f, 86f);
        static readonly Rect StatusPanel = new Rect(932f, 54f, 320f, 86f);
        static readonly Rect TitlePanel = new Rect(461f, 20f, 358f, 43f);
        static readonly Rect WavePanel = new Rect(476f, 58f, 328f, 62f);
        static readonly Rect LayoutPanel = new Rect(550f, 110f, 180f, 24f);
        const float WestPennantX = 432f, EastPennantX = 848f;
        static Rect FlagArea(float x) => new Rect(x - 21f, 4f, 40f, 42f);
        static Rect PennantArea(float x) => new Rect(x - 22f, 53f, 44f, 83f);
        static readonly HudPlacement ScoreHud = new HudPlacement(25f, 12f, 0.70f);
        static readonly HudPlacement WaveHud = new HudPlacement(AL.W * 0.5f, 12f, 0.70f);
        static readonly HudPlacement StatusHud = new HudPlacement(1253f, 12f, 0.70f);
        static readonly HudPlacement DesktopAmmoHud = new HudPlacement(36f, 691f, 0.84f);
        static readonly HudPlacement MobileAmmoHud = new HudPlacement(36f, 691f, 0.96f);
        static HudPlacement AmmoHud => UseTouchControls ? MobileAmmoHud : DesktopAmmoHud;
        static readonly Rect PilotNameBox = new Rect(AL.W * 0.5f - 230f, AL.H * 0.5f + 1f, 460f, 58f);
        Rect EquipmentPanel => new Rect(SlotX0 - 10f, SlotY - 23f,
            SlotX(weapons.Length) + SlotW - SlotX0 + 20f, SlotH + 30f);
        static readonly Rect ShakeHitbox = StatusHud.Place(ShakeControl);
        const float MaxShakePixels = 8f;
        int shakeLevel = 2;
        readonly List<ShakePulse> shakePulses = new List<ShakePulse>();
        Immediate scoreImm, waveImm, statusImm, ammoImm;
        Transform ammoLayer;
        bool touchLayout;

        readonly struct HudPlacement
        {
            readonly Vector2 anchor;
            public readonly float Scale;

            public HudPlacement(float x, float y, float scale)
            {
                anchor = new Vector2(x, y);
                Scale = scale;
            }

            public Vector2 Place(Vector2 point) => anchor + (point - anchor) * Scale;

            public Rect Place(Rect rect) => new Rect(Place(rect.position), rect.size * Scale);

            public void Apply(Transform layer)
            {
                layer.localScale = new Vector3(Scale, Scale, 1f);
                layer.localPosition = AL.P(anchor.x, anchor.y) * (1f - Scale);
            }
        }

        Immediate MakeHudLayer(Transform parent, string label, HudPlacement placement)
        {
            Transform layer = Child(parent, label);
            placement.Apply(layer);
            return new Immediate(layer, 221);
        }

        struct ShakePulse
        {
            public float startedAt, duration, pixels;
            public Vector2 direction;
        }

        float SlotX(int i)
        {
            return SlotX0 + i * (SlotW + SlotGap);
        }

        int VisibleAmmoPips(int i)
        {
            return Mathf.Min(MaxCharges(i), Mathf.Max(0, Mathf.FloorToInt((SlotW - 39f) / 9f)));
        }

        // =====================================================================================
        //  per-frame rendering
        // =====================================================================================

        void Render()
        {
            world.localPosition = ScreenShakeOffset();

            fortImm.Begin();
            DrawCastle(fortImm);
            fortImm.End();

            if (kit != null) kit.Draw(this);
            DrawSoldiers();
            Player.Draw(this);
            for (int i = 0; i < Enemies.Count; i++) if (Enemies[i] != null && !Enemies[i].dead) Enemies[i].Draw(this);

            shieldImm.Begin();
            DrawShield(shieldImm);
            shieldImm.End();

            for (int i = 0; i < Bolts.Count; i++) if (Bolts[i] != null && !Bolts[i].dead) Bolts[i].Draw();

            fxImm.Begin();
            FX.Draw(fxImm);
            fxImm.End();

            topImm.Begin();
            if (!DeploymentOpen)
            {
                DrawGuide(topImm);
                DrawCharge(topImm);
            }
            topImm.End();

            // flash
            if (Flash > 0.01f)
            {
                flashSr.enabled = true;
                flashSr.color = AL.Hsl(FlashHue, 1f, 0.7f, Mathf.Clamp01(Flash * 0.28f));
            }
            else flashSr.enabled = false;

            // dim for title / game-over cards
            if (State == GState.Title || State == GState.Name) dim = 0.62f;
            else if (State == GState.Over) dim = 0.55f * Mathf.Clamp01(overT / 0.8f);
            else dim = 0f;
            dimSr.enabled = dim > 0.004f;
            dimSr.color = new Color(4f / 255f, 6f / 255f, 12f / 255f, dim);

            hudImm.Begin();
            DrawHudFrame(hudImm);
            if (State == GState.Name) DrawNameBox(hudImm);
            if (DeploymentOpen) DrawDeploymentButtons(hudImm);
            if (UseTouchControls && State == GState.Play && !DeploymentOpen) DrawMobileStick(hudImm);
            hudImm.End();

            scoreImm.Begin();
            waveImm.Begin();
            statusImm.Begin();
            ammoImm.Begin();
            DrawScoreRail(scoreImm);
            DrawStatusRail(statusImm);
            if (State != GState.Title && State != GState.Name)
            {
                DrawScorePanel(scoreImm);
                DrawWavePanel(waveImm);
                DrawStatusPanel(statusImm);
                DrawAmmoBar(ammoImm);
            }
            scoreImm.End();
            waveImm.End();
            statusImm.End();
            ammoImm.End();

            crossImm.Begin();
            if (State != GState.Title && State != GState.Name && !DeploymentOpen) DrawCrosshair(crossImm);
            crossImm.End();
        }

        void AddScreenShake(float pixels, float duration, float angle = AL.TAU * 0.25f)
        {
            var pulse = new ShakePulse
            {
                startedAt = Now,
                duration = duration,
                pixels = pixels,
                direction = new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle))
            };

            // A volley or explosion can land several hits during the same step.
            int last = shakePulses.Count - 1;
            if (last >= 0 && shakePulses[last].startedAt == Now)
            {
                if (pixels > shakePulses[last].pixels) shakePulses[last] = pulse;
            }
            else shakePulses.Add(pulse);
        }

        Vector3 ScreenShakeOffset()
        {
            const float attack = 0.25f;
            Vector2 offset = Vector2.zero;
            // Now advances during hitstop, so impacts can settle while the simulation is paused.
            for (int i = shakePulses.Count - 1; i >= 0; i--)
            {
                ShakePulse pulse = shakePulses[i];
                float progress = (Now - pulse.startedAt) / pulse.duration;
                if (progress >= 1f)
                {
                    shakePulses.RemoveAt(i);
                    continue;
                }

                float settle = Mathf.Clamp01((progress - attack) / (1f - attack));
                float envelope = Mathf.SmoothStep(1f, 0f, settle);
                float displacement = Mathf.SmoothStep(0f, 1f, progress / attack)
                    * envelope * envelope * Mathf.Cos(settle * AL.TAU);
                offset += pulse.direction * (pulse.pixels * displacement);
            }

            float intensity = Mathf.Clamp01(screenShakeIntensity) * (shakeLevel * 0.5f);
            return Vector2.ClampMagnitude(offset, MaxShakePixels) * (AL.U * intensity);
        }

        // =====================================================================================
        //  castle interior, gate lines, the core circle and the shield
        // =====================================================================================

        void DrawCastle(Immediate g)
        {
            // danger colour flips from cyan to red once breached
            float hue = breached ? 350f : 190f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Now * 3f);
            float cx = AL.CoreX, cy = AL.CoreY, R = AL.CoreR * 0.65f;
            DrawGateThreshold(g, AL.NorthWallY, -1f, hue, pulse);
            DrawGateThreshold(g, AL.SouthWallY, 1f, hue, pulse);
            g.Glow(cx, cy, 88f, AL.Hsl(hue, 1f, 0.50f, 0.34f));
            Sprite stonework = Gfx.Stonework;
            if (stonework != null)
            {
                // Placement maps the reference art onto the collision walls: its (166, 207) sits on the core.
                const float scale = 0.963f;
                Vector2 art = stonework.rect.size;
                g.Spr(stonework, false, cx + (art.x * 0.5f - 166f) * scale, cy + (art.y * 0.5f - 207f) * scale,
                    art.x * scale, art.y * scale, 0f, Color.white);
            }
            else DrawProceduralKeep(g, pulse);
            // the crystals on the wave walls breathe gently, out of step with one another
            for (int i = 0; i < obstacleLamps.Count; i++)
            {
                Vector2 lamp = obstacleLamps[i];
                float breath = 0.5f + 0.5f * Mathf.Sin(Now * 2.2f + i * 1.7f);
                g.Glow(lamp.x, lamp.y, 18f + 4f * breath, AL.Hsl(themeHue, 1f, 0.62f, (0.14f + 0.16f * breath) * layoutFade));
            }
            g.Glow(cx, cy, R * 2.1f + 8f * pulse, AL.Hsl(hue, 1f, 0.55f, 0.42f));
            g.Circle(cx, cy, R, 1.3f, AL.Hsl(hue, 1f, 0.62f, 0.27f + 0.3f * pulse), true);
            for (int i = 0; i < 12; i++)
            {
                float a0 = Now * 0.6f + i * AL.TAU / 12f;
                g.Arc(cx, cy, R + 7f, a0, a0 + 0.2f, 2f, AL.Hsl(hue, 1f, 0.7f, 0.5f), true);
            }
            g.Poly(cx, cy, R * 0.68f, Mathf.PI / 6f, 6, 1.5f, AL.Hsl(hue, 1f, 0.76f, 0.9f), true);
            for (int i = 0; i < 3; i++)
            {
                float spoke = Mathf.PI / 6f + i * AL.TAU / 3f;
                g.Seg(cx, cy, cx + Mathf.Cos(spoke) * R * 0.68f, cy + Mathf.Sin(spoke) * R * 0.68f,
                    1.25f, AL.Hsl(hue, 1f, 0.8f, 0.65f), true);
            }
            g.Poly(cx, cy, R * 0.3f, -Now * 1.1f, 6, 1.5f, AL.Hsl(hue, 1f, 0.85f, 0.8f), true);
            g.Glow(cx, cy, 12f, AL.Hsl(hue, 1f, 0.85f, 0.7f + 0.2f * pulse));
            g.Disc(cx, cy, 2f + pulse, Color.white, false);
        }

        void DrawProceduralKeep(Immediate g, float pulse)
        {
            float cx = AL.CoreX, cy = AL.CoreY;
            g.Spr(Gfx.Keep, false, cx, cy - 11.5f, 132f, 126f, 0f, Color.white);
            Sprite flag = Gfx.Art?.RampartFlag;
            DrawArt(g, flag, new Rect(cx - 36f, cy - 73f, 20f, 20f), Color.white);
            DrawArt(g, flag, new Rect(cx - 2f, cy - 76f, 31f, 31f), Color.white);
            DrawArt(g, flag, new Rect(cx + 33f, cy - 73f, 20f, 20f), Color.white);
            Sprite bannerArt = Gfx.Art?.LionBanner;
            DrawArt(g, bannerArt, new Rect(cx - 64f, cy - 20f, 21f, 39f), Color.white);
            DrawArt(g, bannerArt, new Rect(cx + 43f, cy - 20f, 21f, 39f), Color.white);
            DrawArt(g, bannerArt, new Rect(105f, cy - 22f, 32f, 56f), Color.white);
            for (int i = AL.FortressFirst; i < AL.StaticCount; i++)
            {
                Box section = AL.StaticBoxes[i];
                if (Gfx.IsFortressTower(section))
                    g.Glow(section.x + section.w * 0.5f, section.y + section.h * 0.5f - 1f, 21f,
                        AL.C(255, 145, 47, 0.54f + 0.12f * pulse));
            }
        }

        static void DrawGateThreshold(Immediate g, float wallY, float facing, float hue, float pulse)
        {
            float x = AL.CoreX, y = wallY + AL.CurtainHeight * 0.5f;
            float half = AL.GateHalfWidth;
            Color light = AL.Hsl(hue, 1f, 0.74f);
            g.Glow(x, y, 48f, HudAlpha(light, 0.24f));
            for (int side = -1; side <= 1; side += 2)
            {
                float jamb = x + side * half;
                g.Glow(jamb, y, 22f, HudAlpha(light, 0.48f + 0.1f * pulse));
                g.Seg(jamb, wallY + 2f, jamb, wallY + AL.CurtainHeight - 1f, 3f, light, true);
            }
            for (int step = 0; step < 8; step++)
            {
                float treadY = y + facing * (step * 5.5f - 12f);
                float span = half - 4f - step * 3f;
                float opacity = Mathf.Lerp(0.66f, 0.08f, step / 7f);
                g.Seg(x - span, treadY, x + span, treadY, 1.6f, HudAlpha(light, opacity), true);
            }
        }

        void DrawShield(Immediate g)
        {
            float cx = AL.CoreX, cy = AL.CoreY, R = shieldRadius;
            if (ShieldUp)
            {
                Sprite beacon = Gfx.Art?.AegisBeacon;
                float castProgress = Mathf.Clamp01((Now - aegisCastAt) / 0.85f);
                if (beacon != null && castProgress < 1f)
                {
                    float size = Mathf.Lerp(40f, 62f, AL.EaseOut(castProgress));
                    g.Spr(beacon, false, cx, cy, size, size, 30f * castProgress, AL.C(255, 255, 255, 1f - castProgress * castProgress));
                }
                float frac = ShieldHp / shieldMax;
                float hue = Mathf.Lerp(8f, 195f, frac);
                float al = 0.3f + 0.35f * frac + shieldFlash * 0.4f;
                g.Circle(cx, cy, R, 14f, AL.Hsl(hue, 1f, 0.6f, 0.09f + shieldFlash * 0.12f), true);
                g.Circle(cx, cy, R, 2.5f, AL.Hsl(hue, 1f, 0.66f, Mathf.Clamp01(al)), true);
                g.Circle(cx, cy, R - 6f, 1f, AL.Hsl(hue, 1f, 0.75f, Mathf.Clamp01(al * 0.62f)), true);
                g.Circle(cx, cy, R + 8f, 1f, AL.Hsl(hue, 1f, 0.59f, 0.42f), true);
                g.Circle(cx, cy, R + 15f, 0.8f, AL.Hsl(hue, 1f, 0.55f, 0.26f), true);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f;
                    float x = cx + Mathf.Cos(a) * (R + 9f), y = cy + Mathf.Sin(a) * (R + 9f);
                    g.Glow(x, y, 15f, AL.Hsl(hue, 1f, 0.63f, 0.45f));
                    g.Spr(Gfx.Square, true, x, y, 5f, 5f, 45f, AL.Hsl(hue, 1f, 0.84f, 0.85f));
                }
                for (int i = 0; i < 16; i++)
                {
                    float a0 = -Now * 0.35f + i * AL.TAU / 16f;
                    g.Arc(cx, cy, R, a0, a0 + 0.1f, 6f, AL.Hsl(hue, 1f, 0.8f, Mathf.Clamp01(al * 0.9f)), true);
                }
            }
            else if (ShieldCooling)
            {
                // cooling down: flickering dashed red ring
                float flick = 0.12f + 0.12f * Mathf.Abs(Mathf.Sin(Now * 14f));
                for (int i = 0; i < 24; i++)
                {
                    float a0 = i * AL.TAU / 24f;
                    g.Arc(cx, cy, R, a0, a0 + 0.1f, 2f, AL.Hsl(355f, 1f, 0.6f, flick), true);
                }
            }
            else
            {
                // ready and charging: one arc segment lights up per shot fired
                for (int i = 0; i < shotsToShield; i++)
                {
                    float seg = AL.TAU / shotsToShield;
                    float a0 = -Mathf.PI * 0.5f + i * seg + 0.06f;
                    bool lit = i < shieldShots;
                    g.Arc(cx, cy, R, a0, a0 + seg - 0.12f, lit ? 3f : 1.5f, AL.Hsl(190f, 1f, 0.65f, lit ? 0.8f : 0.14f), true);
                }
            }
        }
        // =====================================================================================
        //  aim guide + charge effect
        // =====================================================================================

        readonly Vector2[] bracket = new Vector2[3];
        readonly Vector2[] crackle = new Vector2[5];

        static Vector2 Rot(float cx, float cy, float ct, float st, float lx, float ly)
        {
            return new Vector2(cx + lx * ct - ly * st, cy + lx * st + ly * ct);
        }

        void DrawGuide(Immediate g)
        {
            if (St != FireState.Wind || State != GState.Play) return;
            float c = Mathf.Clamp01(StT / AL.Wind);
            float hue = CurrentWeapon.hue;
            Vector2 m = Muzzle();
            RayHit hit = Ray(m.x, m.y, Player.aim, 1800f);

            float dx = hit.x - m.x, dy = hit.y - m.y, len = AL.Hyp(dx, dy);
            if (len > 1f)
            {
                float ux = dx / len, uy = dy / len;
                float start = (Now * 120f) % 11f;
                for (float s = start; s < len; s += 11f)
                {
                    float t = s / len;
                    float s1 = Mathf.Min(len, s + 2f);
                    g.Seg(m.x + ux * s, m.y + uy * s, m.x + ux * s1, m.y + uy * s1, 1.5f,
                          AL.Hsl(hue, 1f, 0.6f, c * Mathf.Lerp(0.7f, 0.15f, t)), true);
                }
            }

            if (hit.e != null)
            {
                Enemy e = hit.e;
                float s = e.r + 12f - c * 4f;
                Color col = AL.C(255, 70, 120, 0.4f + c * 0.6f);
                for (int i = 0; i < 4; i++)
                {
                    float th = c * 1.2f + (i + 1) * Mathf.PI * 0.5f;
                    float ct = Mathf.Cos(th), st = Mathf.Sin(th);
                    bracket[0] = Rot(e.x, e.y, ct, st, s, s - 9f);
                    bracket[1] = Rot(e.x, e.y, ct, st, s, s);
                    bracket[2] = Rot(e.x, e.y, ct, st, s - 9f, s);
                    g.Path(bracket, 3, false, 2f, col, true);
                }
            }
            else
            {
                g.Circle(hit.x, hit.y, 7f * (1.4f - c * 0.4f), 2f, AL.Hsl(hue, 1f, 0.6f, 0.6f * c), true);
            }
        }

        void DrawCharge(Immediate g)
        {
            if (St != FireState.Wind || State != GState.Play) return;
            float c = Mathf.Clamp01(StT / AL.Wind);
            float hue = CurrentWeapon.hue;
            Vector2 m = Muzzle();

            // converging motes
            for (int i = 0; i < FX.Motes.Count; i++)
            {
                Fx.Mote o = FX.Motes[i];
                float k = o.age / o.life, rr = o.r0 * (1f - k) * (1f - k), a = o.a + o.spin * k;
                float x = m.x + Mathf.Cos(a) * rr, y = m.y + Mathf.Sin(a) * rr;
                float a0 = a - o.spin * 0.05f, r0 = o.r0 * (1f - k + 0.06f) * (1f - k + 0.06f);
                g.Seg(m.x + Mathf.Cos(a0) * r0, m.y + Mathf.Sin(a0) * r0, x, y, 1f + k * 1.6f,
                      AL.Hsl(hue, 1f, 0.65f + k * 0.25f, 0.2f + k * 0.8f), true);
            }

            // orb
            float r = 4f + AL.EaseOut(c) * 15f + Mathf.Sin(Now * 60f) * c * 1.2f;
            g.Glow(m.x, m.y, r * 3.2f, AL.Hsl(hue, 1f, 0.75f, 0.7f));
            g.Glow(m.x, m.y, r * 1.5f, AL.C(255, 255, 255, 0.85f));

            // rotating arc rings
            for (int i = 0; i < 2; i++)
            {
                float rr = r + 8f + i * 9f, a0 = Now * (i == 1 ? -9f : 7f) * (0.6f + c), len = 1.5f + c * 1.6f;
                Color col = AL.Hsl(hue, 1f, 0.82f, 0.5f + 0.5f * c);
                g.Arc(m.x, m.y, rr, a0, a0 + len, 2.2f, col, true);
                g.Arc(m.x, m.y, rr, a0 + Mathf.PI, a0 + Mathf.PI + len * 0.6f, 2.2f, col, true);
            }

            // crackle
            if (c > 0.35f)
            {
                for (int i = 0; i < 2; i++)
                {
                    float a = AL.Rnd(0f, AL.TAU);
                    float x = m.x + Mathf.Cos(a) * r, y = m.y + Mathf.Sin(a) * r;
                    crackle[0] = new Vector2(x, y);
                    for (int k = 1; k < 5; k++)
                    {
                        x += Mathf.Cos(a) * 6f + AL.Rnd(-5f, 5f);
                        y += Mathf.Sin(a) * 6f + AL.Rnd(-5f, 5f);
                        crackle[k] = new Vector2(x, y);
                    }
                    g.Path(crackle, 5, false, 1.2f, AL.Hsl(hue, 1f, 0.92f, 0.8f), true);
                }
            }
        }

        // =====================================================================================
        //  HUD shapes (text is drawn in Game.Gui.cs)
        // =====================================================================================

        static readonly Color HudCyan = AL.C(47, 218, 255);
        static readonly Color HudInk = AL.C(3, 13, 25, 0.87f);
        static readonly Color HudGold = AL.C(220, 163, 89);
        static readonly Color WaveCyan = AL.C(22, 213, 255);
        static readonly Color WaveGold = AL.C(239, 173, 88);
        static readonly Color WaveInk = AL.C(7, 23, 41, 0.98f);
        static readonly Color WaveSteel = AL.C(87, 125, 157);
        static readonly Color WaveCopper = AL.C(155, 105, 55);
        static readonly Color WaveIce = AL.C(128, 240, 255);
        static readonly Color[] WaveOuterRim =
        {
            WaveSteel, WaveCopper, WaveSteel, WaveGold, WaveCopper, WaveGold, WaveSteel, WaveCopper
        };
        static readonly Color[] WaveInnerRim =
        {
            AL.C(47, 116, 160), WaveCyan, WaveIce, WaveCyan, AL.C(32, 110, 155), WaveCyan, WaveIce, WaveCyan
        };
        readonly Vector2[] hudCorners = new Vector2[8];
        readonly Vector2[] hudBevel = new Vector2[8];
        static readonly Vector2[] frameCorners =
        {
            new Vector2(22f, 8f), new Vector2(1258f, 8f),
            new Vector2(1272f, 22f), new Vector2(1272f, 698f),
            new Vector2(1258f, 712f), new Vector2(22f, 712f),
            new Vector2(8f, 698f), new Vector2(8f, 22f)
        };

        static Color HudAlpha(Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }

        void DrawHudFrame(Immediate g)
        {
            g.Path(frameCorners, frameCorners.Length, true, 23f, AL.C(6, 16, 27), false);
            g.Path(frameCorners, frameCorners.Length, true, 16f, AL.C(25, 48, 68), false);
            g.Path(frameCorners, frameCorners.Length, true, 12f, AL.C(10, 24, 39), false);
            g.Path(frameCorners, frameCorners.Length, true, 7f, AL.C(35, 61, 82), false);
            g.Path(frameCorners, frameCorners.Length, true, 1f, HudAlpha(HudGold, 0.68f), true);
            for (int i = 0; i < frameCorners.Length; i++)
            {
                Vector2 point = frameCorners[i];
                hudBevel[i] = point + new Vector2(point.x < AL.W / 2f ? 8f : -8f, point.y < AL.H / 2f ? 8f : -8f);
            }
            g.Path(hudBevel, 8, true, 2f, AL.C(67, 109, 138), false);
            for (int i = 0; i < 8; i += 2)
            {
                Vector2 start = frameCorners[i], end = frameCorners[(i + 7) % 8];
                g.Seg(start.x, start.y, end.x, end.y, 3f, HudAlpha(HudGold, 0.88f), true);
            }
            DrawFooter(g);
            DrawHudLight(g, 243f, 706f, 294f, 706f, HudCyan);
            DrawHudLight(g, 1264f, 282f, 1264f, 330f, HudCyan);
            DrawHudLight(g, 16f, 282f, 16f, 330f, HudCyan);
        }

        void DrawFooter(Immediate g)
        {
            Color steel = AL.C(89, 132, 166);
            DrawHudPlate(g, 689f, 683f, 558f, 31f, steel, false, Gfx.FooterSurface, Gfx.FooterOutline);
            g.Seg(717f, 699f, 809f, 699f, 3f, AL.C(31, 58, 79), false);
            g.Seg(910f, 699f, 1024f, 699f, 3f, AL.C(31, 58, 79), false);
            g.Seg(1024f, 699f, 1040f, 710f, 2f, HudGold, false);
            g.Seg(1040f, 710f, 1215f, 710f, 1f, HudGold, false);
            g.Seg(727f, 688f, 1220f, 688f, 1f, HudAlpha(HudCyan, 0.38f), true);
            for (int i = 0; i < 32; i++)
                g.Disc(1040f + i * 5.5f, 681f, 0.7f, HudAlpha(HudCyan, 0.49f), true);
            DrawFooterEmblem(g);
        }

        void DrawCrest(Immediate g, float x, float y)
        {
            g.Spr(Gfx.CrestSurface, false, x, y, 42f, 47f, 0f, AL.C(49, 82, 110));
            g.Spr(Gfx.CrestSurface, false, x, y, 33f, 38f, 0f, AL.C(10, 28, 48));
            for (int i = 0; i < Gfx.CrestOutline.Length; i++)
            {
                Vector2 p = Gfx.CrestOutline[i];
                hudCorners[i] = new Vector2(x + p.x * 21f, y - p.y * 23.5f);
                hudBevel[i] = new Vector2(x + p.x * 17f, y - p.y * 19.5f);
            }
            g.Path(hudCorners, 8, true, 1.8f, HudGold, false);
            g.Path(hudBevel, 8, true, 1f, AL.C(124, 172, 206), false);
            g.Spr(Gfx.Square, false, x, y + 2f, 14f, 16f, 0f, AL.C(244, 193, 117));
            for (int i = -1; i <= 1; i++)
                g.Spr(Gfx.Square, false, x + 5f * i, y - 7f, 4f, 5f, 0f, HudGold);
            g.Spr(Gfx.Square, false, x, y + 8f, 5f, 7f, 0f, HudInk);
        }

        void DrawHudPlate(Immediate g, Rect area, Color edge, bool lit, Sprite surface = null, Vector2[] outline = null,
            Color? fill = null, Color[] rim = null)
            => DrawHudPlate(g, area.x, area.y, area.width, area.height, edge, lit, surface, outline, fill, rim);

        void DrawHudPlate(Immediate g, float x, float y, float w, float h, Color edge, bool lit,
            Sprite surface = null, Vector2[] outline = null, Color? fill = null, Color[] rim = null)
        {
            float cx = x + w * 0.5f, cy = y + h * 0.5f;
            surface ??= Gfx.HudSurface;
            outline ??= Gfx.HudOutline;
            g.Spr(surface, false, cx, cy + 3f, w, h, 0f, AL.C(0, 4, 11, 0.85f));
            g.Spr(surface, false, cx, cy, w, h, 0f, fill ?? AL.C(19, 39, 60, 0.96f));
            g.Spr(surface, true, cx, cy, w, h, 0f, HudAlpha(edge, lit ? 0.11f : 0.045f));
            float bevelX = Mathf.Max(0f, w * 0.5f - 3f), bevelY = Mathf.Max(0f, h * 0.5f - 3f);
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 p = outline[i];
                hudCorners[i] = new Vector2(cx + p.x * w * 0.5f, cy - p.y * h * 0.5f);
                hudBevel[i] = new Vector2(cx + p.x * bevelX, cy - p.y * bevelY);
            }
            Color rimShadow = AL.C(10, 22, 36);
            float rimWidth = lit ? 2f : 1.1f;
            if (rim == null)
            {
                if (lit) g.Path(hudCorners, 8, true, 8f, HudAlpha(edge, 0.14f), true);
                g.Path(hudCorners, 8, true, 4f, rimShadow, false);
                g.Path(hudBevel, 8, true, 1f, HudAlpha(edge, lit ? 0.35f : 0.22f), true);
                g.Path(hudCorners, 8, true, rimWidth, edge, true);
            }
            else
            {
                for (int i = 0; i < outline.Length; i++)
                {
                    int next = (i + 1) % outline.Length;
                    Vector2 a = hudCorners[i], b = hudCorners[next];
                    Vector2 c = hudBevel[i], d = hudBevel[next];
                    Color trim = rim[i];
                    if (lit)
                    {
                        float glow = i == 2 || i == 6 ? 0.46f : 0.09f;
                        g.Seg(a.x, a.y, b.x, b.y, 8f, HudAlpha(trim, glow * edge.a), true);
                    }
                    g.Seg(a.x, a.y, b.x, b.y, 4f, Color.Lerp(rimShadow, trim, lit ? 0.40f : 0.30f), false);
                    g.Seg(c.x, c.y, d.x, d.y, 1f, HudAlpha(trim, 0.35f * edge.a), true);
                    g.Seg(a.x, a.y, b.x, b.y, rimWidth, HudAlpha(trim, edge.a), true);
                }
            }
            g.Seg(hudCorners[0].x, y, hudCorners[0].x + w * 0.21f, y, 1.7f, HudAlpha(edge, 0.85f), true);
            g.Seg(hudCorners[4].x - w * 0.21f, y + h, hudCorners[4].x, y + h, 1.7f, HudAlpha(edge, 0.85f), true);
        }

        static void DrawHudLight(Immediate g, float x1, float y1, float x2, float y2, Color color)
        {
            g.Seg(x1, y1, x2, y2, 8f, HudAlpha(color, 0.15f), true);
            g.Seg(x1, y1, x2, y2, 3f, HudAlpha(color, 0.9f), true);
            g.Seg(x1, y1, x2, y2, 1f, AL.C(200, 251, 255, 0.9f), true);
        }

        void DrawScoreRail(Immediate g)
        {
            Color steel = AL.C(103, 175, 211);
            DrawHudPlate(g, ScoreRail, steel, false);
            g.Seg(112f, 26f, 188f, 26f, 1f, steel, false);
            DrawHudLight(g, 107f, 36f, 188f, 36f, HudCyan);
            DrawCrest(g, 76f, 24f);
        }

        void DrawStatusRail(Immediate g)
        {
            DrawHudPlate(g, StatusRail, AL.C(103, 175, 211), false);
            DrawHudLight(g, 1041f, 36f, 1157f, 36f, HudCyan);
        }

        void DrawStatusPanel(Immediate g)
        {
            DrawHudPlate(g, ShakeControl.x, ShakeControl.y, ShakeControl.width, ShakeControl.height,
                HudCyan, ShakeHitbox.Contains(mouse));
            Vector2 gear = ShakeControl.center;
            Color gearColor = AL.C(188, 237, 255);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * AL.TAU / 8f;
                g.Spr(Gfx.Square, false, gear.x + Mathf.Cos(angle) * 6f, gear.y - Mathf.Sin(angle) * 6f,
                    4f, 2.5f, angle * Mathf.Rad2Deg, gearColor);
            }
            g.Circle(gear.x, gear.y, 5f, 2.3f, gearColor, false);
            g.Seg(1121f, 17f, 1121f, 30f, 1f, AL.C(89, 132, 166), false);
            g.Circle(1145f, 23.5f, 5f, 1f, gearColor, false);
            g.Seg(1145f, 20.5f, 1145f, 23.5f, 1f, gearColor, false);
            g.Seg(1145f, 23.5f, 1148f, 23.5f, 1f, gearColor, false);
            Color outline = HudAlpha(HudCyan, 0.65f);
            DrawHudPlate(g, StatusPanel, HudGold, false, Gfx.StatusSurface, Gfx.StatusOutline);
            g.Seg(959f, 54f, 1115f, 54f, 2f, outline, true);
            g.Seg(957f, 92f, 1229f, 92f, 1f, HudAlpha(HudCyan, 0.28f), true);
            DrawHullPips(g);
            DrawShieldBar(g);
        }

        void DrawScorePanel(Immediate g)
        {
            Color outline = HudAlpha(HudCyan, 0.65f);
            DrawHudPlate(g, ScorePanel, HudGold, false, Gfx.ScoreSurface, Gfx.ScoreOutline);
            g.Seg(48f, 113f, 280f, 113f, 1f, HudAlpha(HudCyan, 0.4f), true);
            g.Seg(51f, 54f, 174f, 54f, 2f, outline, true);
            g.Seg(256f, 110f, 281f, 110f, 7f, HudAlpha(HudCyan, 0.35f), true);
            g.Seg(281f, 110f, 310f, 64f, 7f, HudAlpha(HudCyan, 0.35f), true);
            DrawHudLight(g, 255f, 110f, 281f, 110f, HudCyan);
            DrawHudLight(g, 281f, 110f, 294f, 89f, HudCyan);
            g.Seg(160f, 122f, 160f, 133f, 1f, outline, false);
        }

        void DrawWavePanel(Immediate g)
        {
            float flare = State == GState.Play ? Mathf.Clamp01(banner / 1.2f) : 0f;
            Color waveEdge = HudAlpha(WaveCyan, 0.88f + 0.12f * flare);
            g.Spr(Gfx.TitleRampart, false, 640f, 45f, 490f, 46f, 0f, AL.C(124, 157, 189));
            g.Glow(640f, 24f, 56f, HudAlpha(WaveCyan, 0.3f));
            DrawHudPlate(g, TitlePanel, WaveCopper, false, fill: AL.C(9, 23, 36));
            for (int i = 0; i < 21; i++)
            {
                float x = 480f + i * 16f;
                g.Spr(Gfx.Square, false, x, 16f, 10f, 8f, 0f, AL.C(29, 58, 87));
                g.Seg(x - 4f, 12f, x + 4f, 12f, 1f, WaveSteel, false);
            }
            DrawHudPlate(g, WavePanel, WaveCopper, false, Gfx.WaveSurface, Gfx.WaveOutline, AL.C(18, 36, 55), WaveOuterRim);
            DrawHudPlate(g, 488f, 64f, 304f, 50f, waveEdge, true, Gfx.WaveSurface, Gfx.WaveOutline, WaveInk, WaveInnerRim);
            DrawHudPlate(g, LayoutPanel, HudAlpha(WaveIce, 0.72f), false, fill: WaveInk);
            DrawPennant(g, WestPennantX);
            DrawPennant(g, EastPennantX);
            DrawHudLight(g, 596f, 62f, 684f, 62f, WaveCyan);
            g.Glow(640f, 62f, 36f, HudAlpha(WaveCyan, 0.27f));
        }

        void DrawPennant(Immediate g, float x)
        {
            DrawArt(g, Gfx.Art?.RampartFlag, FlagArea(x), Color.white);
            DrawArt(g, Gfx.Art?.LionBanner, PennantArea(x), AL.C(252, 224, 193));
            g.Glow(x - 21f, 55f, 22f, AL.C(255, 134, 31, 0.85f));
            g.Seg(x - 21f, 57f, x - 21f, 46f, 2f, AL.C(255, 237, 183), true);
        }

        void DrawHullPips(Immediate g)
        {
            int count = Mathf.Min(maxLives, 12);
            float spacing = Mathf.Min(29f, 142f / count);
            float r = Mathf.Min(10f, spacing * 0.39f);
            for (int i = 0; i < count; i++)
            {
                float x = 964f + i * spacing, y = 75f;
                bool on = i >= count - Mathf.CeilToInt((float)Player.hp * count / maxLives);
                if (on) g.Glow(x, y, r * 2.6f, HudAlpha(HudCyan, 0.55f));
                g.Spr(Gfx.Ngon(6), false, x, y, r * 2f, r * 2f, -30f,
                    on ? AL.C(20, 173, 218) : AL.C(12, 35, 54));
                g.Poly(x, y, r, Mathf.PI / 6f, 6, 1f,
                    on ? AL.C(185, 248, 255) : HudAlpha(HudCyan, 0.42f), true);
            }
        }

        void DrawShieldBar(Immediate g)
        {
            const float x = 1067f, y = 126f, w = 168f, h = 8f;
            float fraction = ShieldUp ? ShieldLifeFraction
                : ShieldCooling ? 1f - ShieldDownFraction : (float)shieldShots / shotsToShield;
            Color color = ShieldUp ? AL.Hsl(Mathf.Lerp(8f, 192f, ShieldHp / shieldMax), 1f, 0.64f)
                : ShieldCooling ? AL.C(255, 77, 123) : AL.C(81, 173, 233);
            Color emblem = ShieldUp || ShieldCooling ? AL.C(255, 58, 111) : color;
            const float badgeX = 1039f, badgeY = 113f;
            g.Glow(badgeX, badgeY, 26f, HudAlpha(emblem, 0.40f));
            g.Spr(Gfx.CrestSurface, false, badgeX, badgeY, 31f, 34f, 0f, HudAlpha(emblem, 0.27f));
            for (int i = 0; i < Gfx.CrestOutline.Length; i++)
            {
                Vector2 p = Gfx.CrestOutline[i];
                hudCorners[i] = new Vector2(badgeX + p.x * 15.5f, badgeY - p.y * 17f);
                hudBevel[i] = new Vector2(badgeX + p.x * 9f, badgeY - p.y * 10f);
            }
            g.Path(hudCorners, 8, true, 1.6f, emblem, true);
            g.Path(hudBevel, 8, true, 1.3f, emblem, true);
            g.Spr(Gfx.Square, true, badgeX, badgeY, 5f, 5f, 45f, HudAlpha(emblem, 0.95f));
            g.Spr(Gfx.Square, false, x + w * 0.5f, y, w + 2f, h + 2f, 0f, AL.C(58, 101, 138));
            g.Spr(Gfx.Square, false, x + w * 0.5f, y, w, h, 0f, AL.C(7, 25, 44));
            float filled = w * Mathf.Clamp01(fraction);
            if (filled > 0.01f)
            {
                g.Spr(Gfx.Square, true, x + filled * 0.5f, y, filled, h + 4f, 0f, HudAlpha(color, 0.13f));
                g.Spr(Gfx.Square, false, x + filled * 0.5f, y, filled, h, 0f, color);
                g.Spr(Gfx.Square, true, x + filled * 0.5f, y - 3f, filled, 1f, 0f, HudAlpha(color, 0.55f));
            }
        }

        void DrawNameBox(Immediate g)
        {
            bool deny = nameDeny > 0f;
            Color edge = deny ? AL.C(255, 70, 90, 0.95f) : AL.C(61, 230, 255, 0.85f);
            DrawHudPlate(g, PilotNameBox, edge, true);
        }

        // ability cards (Resources/SkillIcons): frame and artwork in one image; text, ammo and cooldown are drawn over it
        readonly Dictionary<WeaponKind, Sprite> skillCards = new Dictionary<WeaponKind, Sprite>();

        static string SkillCardName(WeaponKind kind) => kind switch
        {
            WeaponKind.Lance => "Ballista",
            WeaponKind.Pierce => "Cannon",
            WeaponKind.Nova => "Mortar",
            WeaponKind.Fan => "Frost",
            WeaponKind.Stasis => "Tesla",
            _ => "Beacon"
        };

        Sprite SkillCard(WeaponKind kind)
        {
            if (skillCards.TryGetValue(kind, out Sprite card) && card != null) return card;
            Texture2D texture = Resources.Load<Texture2D>("SkillIcons/" + SkillCardName(kind));
            if (texture == null) return null;
            card = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f,
                0, SpriteMeshType.FullRect);
            card.hideFlags = HideFlags.HideAndDontSave;
            skillCards[kind] = card;
            return card;
        }

        /// <summary>HUD colour matching each card's border. Weapon effects keep using the weapon's own hue.</summary>
        static float SlotHue(WeaponDef d) => d.kind switch
        {
            WeaponKind.Nova => 32f,
            WeaponKind.Fan => 172f,
            _ => d.hue
        };

        Sprite equipmentSurface;
        Vector2[] equipmentOutline;
        float equipmentWidth;

        bool IsEquipped(int i) => i == Weapon && !DeploymentOpen;

        /// <summary>Where a slot's card sits: the equipped one stands taller and wider than the rest.</summary>
        Rect CardRect(int i) => IsEquipped(i)
            ? new Rect(SlotX(i) - 3f, SlotY - 4f, SlotW + 6f, SlotH + 8f)
            : new Rect(SlotX(i), SlotY, SlotW, SlotH);

        void DrawAmmoBar(Immediate g)
        {
            float width = SlotW;
            // The bar is far wider than it is tall, so the stretched standard outline would slant across the end slots.
            Rect panel = EquipmentPanel;
            if (equipmentSurface == null || equipmentWidth != panel.width)
            {
                equipmentWidth = panel.width;
                equipmentSurface = Gfx.ChamferedPanel(panel.width, panel.height, 8f, out equipmentOutline);
            }
            DrawHudPlate(g, panel, AL.C(95, 134, 157), false, equipmentSurface, equipmentOutline);
            for (int i = 0; i < weapons.Length; i++)
            {
                WeaponDef d = weapons[i];
                Rect r = CardRect(i);
                float x = r.x, y = r.y;
                bool sel = IsEquipped(i);
                bool ready = HasCharge(i);
                bool denied = (sel && denyT > 0f) || (i == deniedSlot && Now < deniedUntil);
                int max = MaxCharges(i);

                float hue = SlotHue(d);
                Sprite card = SkillCard(d.kind);
                if (sel) g.Glow(r.center.x, r.center.y, 82f, AL.Hsl(hue, 1f, 0.60f, 0.55f + 0.2f * Mathf.Sin(Now * 5f)));
                if (card != null)
                {
                    // everything else is turned down so the equipped card is the only bright one
                    Color tint = sel ? Color.white : ready ? AL.C(138, 150, 178) : AL.C(92, 100, 122);
                    g.Spr(card, false, r.center.x, r.center.y, r.width, r.height, 0f, tint);
                    if (sel) DrawSelectionMarker(g, card, r, hue);
                    if (denied) DrawSlotFrame(g, r, 3f, AL.C(255, 70, 90, 0.95f));
                }
                else
                {
                    Color edge = denied ? AL.C(255, 70, 90, 0.95f) : sel ? HudCyan : AL.Hsl(hue, 0.84f, 0.65f, 0.75f);
                    DrawHudPlate(g, x, y, r.width, r.height, edge, sel || denied);
                    DrawArt(g, Gfx.Art?.WeaponIcon(d.kind),
                        new Rect(x + 7f, y + SlotArtTop, r.width - 14f, SlotArtBottom - SlotArtTop), Color.white);
                }

                float frac = Unlimited(i) || charges[i] >= max || cdTotal[i] <= 0f ? 1f : Mathf.Clamp01(1f - cd[i] / cdTotal[i]);
                float rail = Mathf.Max(0f, r.width - 20f);
                g.Spr(Gfx.Square, false, r.center.x, r.yMax - 6f, rail, 2f, 0f, AL.C(16, 38, 59));
                g.Spr(Gfx.Square, true, x + 10f + rail * frac * 0.5f, r.yMax - 6f, rail * frac, 2f, 0f,
                    AL.Hsl(hue, 1f, 0.62f, ready ? 0.95f : 0.55f));

                int pips = VisibleAmmoPips(i);
                if (pips < max && width >= 62f) continue;
                for (int c = 0; c < pips; c++)
                {
                    float px = r.xMax - 13f - (pips - 1 - c) * 9f, py = y + SlotHeaderY;
                    bool on = c < charges[i];
                    g.Spr(Gfx.Square, on, px, py, 5.5f, 5.5f, 45f,
                        on ? AL.Hsl(hue, 1f, 0.68f, 0.95f) : AL.C(44, 64, 89));
                }
            }
            DrawDeploymentSlot(g, width);

            // a bouncing arrow over whatever is in hand
            if (DeploymentOpen) DrawPointer(g, SlotX(weapons.Length) + width * 0.5f, HudCyan);
            else if (Weapon >= 0 && Weapon < weapons.Length)
                DrawPointer(g, CardRect(Weapon).center.x, AL.Hsl(SlotHue(weapons[Weapon]), 1f, 0.66f));
        }

        void DrawPointer(Immediate g, float x, Color accent)
        {
            float tip = SlotY - 24f - 3f * Mathf.Abs(Mathf.Sin(Now * 4f));
            g.Glow(x, tip - 7f, 24f, HudAlpha(accent, 0.6f));
            for (int i = 0; i < 12; i++)        // a solid downward triangle, one row at a time
            {
                float half = 12f * (i + 1) / 12f;
                g.Seg(x - half, tip - i, x + half, tip - i, 1.6f, i > 8 ? Color.white : accent, false);
            }
            g.Seg(x - 13f, tip - 12f, x, tip + 1f, 1.6f, Color.white, false);
            g.Seg(x + 13f, tip - 12f, x, tip + 1f, 1.6f, Color.white, false);
            g.Seg(x - 13f, tip - 12f, x + 13f, tip - 12f, 1.6f, Color.white, false);
        }

        /// <summary>Bright fill, double frame and a solid status tag on the equipped card, with a burst when picked.</summary>
        void DrawSelectionMarker(Immediate g, Sprite card, Rect r, float hue)
        {
            float flash = 1f - Mathf.Clamp01((Now - weaponSelectedAt) / SelectFlashDuration);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Now * 5f);
            Color accent = AL.Hsl(hue, 1f, 0.66f);
            g.Spr(card, true, r.center.x, r.center.y, r.width, r.height, 0f, HudAlpha(Color.white, 0.20f + 0.5f * flash));
            DrawSlotFrame(g, r, 3.5f, Color.white);
            DrawSlotFrame(g, new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), 3f,
                HudAlpha(accent, 0.7f + 0.3f * pulse));

            // the status text is drawn dark on top of this tag
            float tagY = r.y + SlotStatusY * r.height / SlotH;
            g.Spr(Gfx.Square, false, r.center.x, tagY, r.width - 10f, 16f, 0f, accent);
            g.Spr(Gfx.Square, false, r.center.x, tagY - 7f, r.width - 10f, 2f, 0f, Color.white);

            if (flash <= 0f) return;
            float grow = (1f - flash) * 14f;
            DrawSlotFrame(g, new Rect(r.x - grow, r.y - grow, r.width + grow * 2f, r.height + grow * 2f), 4f, HudAlpha(accent, flash));
        }

        /// <summary>Outlines a slot along the border drawn on its card (6px in, 14px corners on a 200px wide image).</summary>
        void DrawSlotFrame(Immediate g, Rect r, float thickness, Color color)
        {
            float inset = r.width * 0.03f, cut = r.width * 0.07f;
            float left = r.xMin + inset, right = r.xMax - inset, top = r.yMin + inset, bottom = r.yMax - inset;
            hudCorners[0] = new Vector2(left + cut, top); hudCorners[1] = new Vector2(right - cut, top);
            hudCorners[2] = new Vector2(right, top + cut); hudCorners[3] = new Vector2(right, bottom - cut);
            hudCorners[4] = new Vector2(right - cut, bottom); hudCorners[5] = new Vector2(left + cut, bottom);
            hudCorners[6] = new Vector2(left, bottom - cut); hudCorners[7] = new Vector2(left, top + cut);
            g.Path(hudCorners, 8, true, thickness, color, false);
        }

        void DrawDeploymentSlot(Immediate g, float width)
        {
            float x = SlotX(weapons.Length);
            float center = x + width * 0.5f;
            bool unlocked = Wave >= DeploymentWave;
            Color edge = DeploymentOpen ? HudCyan : unlocked ? HudGold : AL.C(88, 132, 157);
            DrawHudPlate(g, x, SlotY, width, SlotH, edge, DeploymentOpen);
            if (width < 42f) return;

            float size = Mathf.Min(SlotArtBottom - SlotArtTop, width - 14f);
            if (deploymentIcon != null)
            {
                DrawArt(g, deploymentIcon, new Rect(x + 7f, SlotY + SlotArtTop, width - 14f, SlotArtBottom - SlotArtTop),
                    unlocked ? Color.white : AL.C(168, 194, 213, 0.86f), DeploymentOpen ? 0.45f : 0.16f,
                    DeploymentOpen ? HudAlpha(HudCyan, 0.23f) : (Color?)null);
            }
            else
            {
                Color armor = unlocked ? HudCyan : AL.C(103, 152, 176);
                float iconY = SlotY + (SlotArtTop + SlotArtBottom) * 0.5f;
                DrawSoldierHelmet(g, center - size * 0.3f, iconY + 3f, size * 0.48f, armor);
                DrawSoldierHelmet(g, center + size * 0.3f, iconY + 3f, size * 0.48f, armor);
                DrawSoldierHelmet(g, center, iconY, size * 0.7f, armor);
            }
        }

        static void DrawArt(Immediate g, Sprite sprite, Rect area, Color color, float shine = 0f, Color? borderGlow = null)
        {
            if (sprite == null) return;
            Vector2 size = sprite.rect.size;
            size *= Mathf.Min(area.width / size.x, area.height / size.y);
            float x = area.center.x, y = area.yMax - size.y * 0.5f;
            if (borderGlow.HasValue)
            {
                // Draw the light behind the art so it follows the sprite's silhouette.
                Color rim = borderGlow.Value;
                Color halo = HudAlpha(rim, rim.a * 0.32f);
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * AL.TAU / 8f;
                    float dx = Mathf.Cos(angle), dy = Mathf.Sin(angle);
                    g.Spr(sprite, true, x + dx * 3f, y + dy * 3f, size.x, size.y, 0f, halo);
                    g.Spr(sprite, true, x + dx * 1.2f, y + dy * 1.2f, size.x, size.y, 0f, rim);
                }
            }
            g.Spr(sprite, false, x, y, size.x, size.y, 0f, color);
            g.Spr(sprite, true, x, y, size.x, size.y, 0f, HudAlpha(Color.white, shine));
        }

        void DrawCrosshair(Immediate g)
        {
            float c = St == FireState.Wind ? Mathf.Clamp01(StT / AL.Wind) : (St == FireState.Cool ? 1f - StT / AL.Cool : 1f);
            Color col = AL.Hsl(CurrentWeapon.hue, 1f, St == FireState.Wind ? Mathf.Lerp(0.62f, 0.80f, c) : 0.62f);
            if (St == FireState.Idle && !HasCharge(Weapon)) col = AL.C(130, 150, 180);   // not ready
            float r = St == FireState.Wind ? 22f - c * 8f : 16f;
            float mx = mouse.x, my = mouse.y;

            g.Glow(mx, my, r + 14f, new Color(col.r, col.g, col.b, 0.12f));
            for (int i = 0; i < 4; i++)
            {
                float a = (i + 1) * Mathf.PI * 0.5f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                g.Seg(mx + ca * (r + 3f), my + sa * (r + 3f), mx + ca * (r + 11f), my + sa * (r + 11f), 2f, col, false);
            }
            float top = -Mathf.PI * 0.5f;
            if (St == FireState.Wind)
            {
                if (c > 0.01f) g.Arc(mx, my, r + 1f, top, top + c * AL.TAU, 2f, col, false);
            }
            else if (St == FireState.Cool)
            {
                if (c > 0.01f) g.Arc(mx, my, r, top, top + c * AL.TAU, 2f, new Color(col.r, col.g, col.b, 0.5f), false);
            }
            else g.Circle(mx, my, r, 2f, new Color(col.r, col.g, col.b, 0.7f), false);
            g.Disc(mx, my, 1.8f, Color.white, false);
        }
    }
}
