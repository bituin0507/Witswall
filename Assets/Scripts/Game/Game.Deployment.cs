using UnityEngine;

namespace ArcLance
{
    public sealed partial class Game
    {
        const int DeploymentWave = 3, SoldiersPerGate = 3, SoldierLives = 3;
        const float GateSummonCooldown = 120f;
        const float SoldierRadius = 9f, SoldierRange = 285f;
        const float SoldierSpeed = 86f, SoldierRallyDepth = 24f, SoldierPatrolReach = 126f, SoldierFlankReach = 62f;
        const float SoldierStandOff = 112f, SoldierTurnSpeed = 280f, SoldierBarrelLength = 17f;
        static readonly Vector2[] GatePositions =
        {
            new Vector2(AL.CoreX, AL.NorthWallY + AL.CurtainHeight * 0.5f),
            new Vector2(AL.FortressEastX - 12f, AL.CoreY),
            new Vector2(AL.CoreX, AL.SouthWallY + AL.CurtainHeight * 0.5f)
        };
        static readonly Vector2[] GateDirections = { Vector2.up * -1f, Vector2.right, Vector2.up };
        static readonly float[] GateButtonOffsets = { 88f, 68f, 78f };
        static readonly string[] GateLabels = { "DEPLOY I", "DEPLOY II", "DEPLOY III" };
        static readonly WeaponKind[] SoldierEmblems = { WeaponKind.Aegis, WeaponKind.Pierce, WeaponKind.Nova, WeaponKind.Lance };
        static readonly WeaponDef SoldierOrb = WeaponDef.Defaults()[0];

        sealed class Soldier
        {
            public Vector2 Position;
            public Vector2 GateLane, Outward;
            public bool ReachedGateFront;
            public WeaponDef Weapon;
            public Sprite Emblem;
            public int Lives = SoldierLives;
            public float Cooldown, Invulnerability, Aim, PatrolPhase, Recoil;

            public Vector2 AimDirection
            {
                get
                {
                    float angle = Aim * Mathf.Deg2Rad;
                    return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                }
            }
        }

        readonly Soldier[,] soldiers = new Soldier[GatePositions.Length, SoldiersPerGate];
        readonly float[] gateReadyAt = new float[GatePositions.Length];
        bool choosingGate, deploymentClick;
        float deploymentNoticeUntil;
        Immediate soldierImm;
        Sprite deploymentIcon;
        readonly Sprite[] gateButtonArt = new Sprite[GatePositions.Length];

        Rect DeploymentSlot => AmmoHud.Place(new Rect(SlotX(weapons.Length), SlotY, SlotW, SlotH));
        bool DeploymentUnlocked => State == GState.Play && Wave >= DeploymentWave;
        bool DeploymentOpen => choosingGate && DeploymentUnlocked;

        void LoadGateButtonArt()
        {
            Sprite[] sprites = Resources.LoadAll<Sprite>("Deploy Gates");
            for (int i = 0; i < gateButtonArt.Length; i++)
                gateButtonArt[i] = System.Array.Find(sprites, sprite => sprite.name == GateLabels[i]);
        }

        void ResetDeployment()
        {
            System.Array.Clear(soldiers, 0, soldiers.Length);
            System.Array.Clear(gateReadyAt, 0, gateReadyAt.Length);
            choosingGate = deploymentClick = false;
            deploymentNoticeUntil = 0f;
        }

        Rect GateButton(int gate)
        {
            Vector2 anchor = GatePositions[gate] + GateDirections[gate] * GateButtonOffsets[gate];
            return new Rect(anchor.x - 42f, anchor.y - 37f, 192f, 74f);
        }

        bool GateUnderPointer(int gate) => GateButton(gate).Contains(mouse);

        int GateStrength(int gate)
        {
            int count = 0;
            for (int i = 0; i < SoldiersPerGate; i++)
                if (soldiers[gate, i] != null && soldiers[gate, i].Lives > 0) count++;
            return count;
        }

        float GateCooldownRemaining(int gate) => Mathf.Max(0f, gateReadyAt[gate] - Now);

        bool CanDeployAtGate(int gate) =>
            DeploymentUnlocked && GateCooldownRemaining(gate) <= 0f && GateStrength(gate) < SoldiersPerGate;

        bool ReadDeploymentInput(bool mousePressed, bool mouseHeld)
        {
            if (!mouseHeld) deploymentClick = false;
            // abilities are tapped on phones; a PC picks them with the keyboard only, never by clicking the slot
            bool slotClicked = UseTouchControls && mousePressed && DeploymentSlot.Contains(mouse);
            bool toggle = Input.GetKeyDown(KeyCode.Alpha7) || Input.GetKeyDown(KeyCode.Keypad7) ||
                Input.GetKeyDown(KeyCode.Space) || slotClicked;
            if (!DeploymentUnlocked)
            {
                choosingGate = false;
                if (toggle)
                {
                    deploymentClick |= slotClicked && mouseHeld;
                    deploymentNoticeUntil = Now + 1.8f;
                    Sfx.Play(Sfx.Wall, 0.4f);
                }
                return toggle || deploymentClick;
            }
            if (toggle)
            {
                deploymentClick |= mouseHeld;
                choosingGate = !choosingGate;
                deploymentNoticeUntil = 0f;
                if (choosingGate && St == FireState.Wind)
                {
                    St = FireState.Idle;
                    StT = 0f;
                    FX.Motes.Clear();
                }
                Sfx.Play(Sfx.Spawn, 0.45f);
                return true;
            }
            if (!choosingGate) return deploymentClick;
            if (mousePressed)
            {
                deploymentClick = true;
                for (int gate = 0; gate < GatePositions.Length; gate++)
                {
                    if (!GateUnderPointer(gate)) continue;
                    if (DeploySoldiers(gate)) choosingGate = false;
                    else Sfx.Play(Sfx.Wall, 0.4f);
                    return true;
                }
                choosingGate = false;
            }
            if (Input.GetKeyDown(KeyCode.Escape)) choosingGate = false;
            return true;
        }

        bool DeploySoldiers(int gate)
        {
            if (!CanDeployAtGate(gate)) return false;
            WeaponDef weapon = CurrentWeapon;
            if (weapon.kind == WeaponKind.Aegis)
                weapon = System.Array.Find(weapons, item => item.kind == WeaponKind.Lance) ?? SoldierOrb;
            Vector2 facing = GateDirections[gate];
            Vector2 lateral = new Vector2(-facing.y, facing.x);
            Vector2 core = new Vector2(AL.CoreX, AL.CoreY);
            for (int i = 0; i < SoldiersPerGate; i++)
            {
                if (soldiers[gate, i] != null && soldiers[gate, i].Lives > 0) continue;
                Vector2 spacing = lateral * ((i - 1) * 22f);
                Vector2 position = core + facing * 12f + spacing;
                soldiers[gate, i] = new Soldier
                {
                    Position = position, GateLane = GatePositions[gate] + spacing, Outward = facing, Weapon = weapon,
                    Emblem = Gfx.Art?.WeaponIcon(SoldierEmblems[(gate * SoldiersPerGate + i) % SoldierEmblems.Length]),
                    Cooldown = i * 0.18f,
                    Aim = Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg,
                    PatrolPhase = i * 1.1f + gate * 0.6f
                };
                FX.Ring(position.x, position.y, 3f, 28f, 0.38f, 2f, 192f);
            }
            gateReadyAt[gate] = Now + GateSummonCooldown;
            Sfx.Play(Sfx.Spawn, 0.75f);
            return true;
        }

        void UpdateSoldiers(float dt)
        {
            if (State != GState.Play) return;
            foreach (Soldier soldier in soldiers)
            {
                if (soldier == null || soldier.Lives <= 0) continue;
                soldier.Invulnerability = Mathf.Max(0f, soldier.Invulnerability - dt);
                soldier.Cooldown = Mathf.Max(0f, soldier.Cooldown - dt);
                soldier.Recoil = Mathf.MoveTowards(soldier.Recoil, 0f, 22f * dt);
                soldier.PatrolPhase += dt * 1.35f;

                Enemy target = FindSoldierTarget(soldier.Position);
                Vector2 targetPosition = target == null ? soldier.GateLane : new Vector2(target.x, target.y);
                MoveSoldier(soldier, target, targetPosition, dt);

                Vector2 aim = target == null ? soldier.Outward : targetPosition - soldier.Position;
                float desiredAim = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
                if (target == null) desiredAim += 34f * Mathf.Sin(soldier.PatrolPhase * 1.7f);
                soldier.Aim = Mathf.MoveTowardsAngle(soldier.Aim, desiredAim, SoldierTurnSpeed * dt);
                if (target == null || soldier.Cooldown > 0f || Mathf.Abs(Mathf.DeltaAngle(soldier.Aim, desiredAim)) > 3f) continue;

                Vector2 muzzle = SoldierMuzzle(soldier);
                if (AL.ShotFraction(muzzle.x, muzzle.y, target.x, target.y) < 1f ||
                    Vector2.Dot(targetPosition - muzzle, soldier.AimDirection) <= 0f) continue;

                soldier.Cooldown = soldier.Weapon.kind == WeaponKind.Lance ? 1.55f : soldier.Weapon.Cooldown;
                FireFriendlyVolley(muzzle, soldier.Aim * Mathf.Deg2Rad, soldier.Weapon, fromSoldier: true);
                soldier.Recoil = 4.5f;
                FX.Ring(muzzle.x, muzzle.y, 2f, 18f, 0.18f, 1.5f, soldier.Weapon.hue);
            }
        }

        static void MoveSoldier(Soldier soldier, Enemy target, Vector2 targetPosition, float dt)
        {
            Vector2 outward = soldier.Outward, lateral = new Vector2(-outward.y, outward.x);
            Vector2 rally = soldier.GateLane + outward * SoldierRallyDepth;
            Vector2 destination = rally;
            if (soldier.ReachedGateFront)
            {
                float phase = soldier.PatrolPhase;
                float depth = Mathf.Lerp(48f, SoldierPatrolReach, 0.5f + 0.5f * Mathf.Sin(phase * 0.7f));
                float flank = SoldierFlankReach * Mathf.Cos(phase * 0.58f);
                if (target != null)
                {
                    Vector2 offset = targetPosition - soldier.GateLane;
                    depth = Mathf.Clamp(Vector2.Dot(offset, outward) - SoldierStandOff, SoldierRallyDepth, SoldierPatrolReach);
                    flank = Mathf.Clamp(Vector2.Dot(offset, lateral) * 0.55f + 24f * Mathf.Sin(phase),
                        -SoldierFlankReach, SoldierFlankReach);
                }
                destination = soldier.GateLane + outward * depth + lateral * flank;
            }

            Vector2 next = Vector2.MoveTowards(soldier.Position, destination, SoldierSpeed * dt);
            AL.PushOut(ref next.x, ref next.y, SoldierRadius);
            soldier.Position = next;
            if (!soldier.ReachedGateFront && (next - rally).sqrMagnitude <= 1f)
                soldier.ReachedGateFront = true;
        }

        Enemy FindSoldierTarget(Vector2 position)
        {
            float nearest = SoldierRange;
            Enemy target = null;
            foreach (Enemy enemy in Enemies)
            {
                if (enemy.dead || enemy.spawn < 1f) continue;
                float distance = AL.Hyp(enemy.x - position.x, enemy.y - position.y);
                if (distance >= nearest || AL.ShotFraction(position.x, position.y, enemy.x, enemy.y) < 1f) continue;
                nearest = distance;
                target = enemy;
            }
            return target;
        }

        static Vector2 SoldierMuzzle(Soldier soldier)
        {
            Vector2 start = soldier.Position, direction = soldier.AimDirection;
            float length = SoldierBarrelLength - soldier.Recoil;
            Vector2 tip = start + direction * length;
            float clear = AL.ShotFraction(start.x, start.y, tip.x, tip.y);
            return clear >= 1f ? tip : start + direction * Mathf.Max(0f, length * clear - 0.5f);
        }

        bool TryEnemyTarget(Enemy enemy, float range, out Vector2 target)
        {
            target = new Vector2(Player.x, Player.y);
            bool found = CanEnemyTarget(enemy, target, Player.r, range, out float distance);
            float nearest = found ? distance : range;
            foreach (Soldier soldier in soldiers)
            {
                if (soldier == null || soldier.Lives <= 0) continue;
                if (!CanEnemyTarget(enemy, soldier.Position, SoldierRadius, nearest, out distance)) continue;
                target = soldier.Position;
                nearest = distance;
                found = true;
            }
            return found;
        }

        static bool CanEnemyTarget(Enemy enemy, Vector2 target, float radius, float range, out float distance)
        {
            distance = AL.Hyp(target.x - enemy.x, target.y - enemy.y);
            return distance > enemy.r + radius + 10f && distance < range &&
                AL.ShotFraction(enemy.x, enemy.y, target.x, target.y) == 1f;
        }

        void HurtSoldier(Soldier soldier)
        {
            if (soldier.Invulnerability > 0f) return;
            soldier.Lives--;
            soldier.Invulnerability = 0.70f;
            Vector2 p = soldier.Position;
            FX.Ring(p.x, p.y, 4f, soldier.Lives > 0 ? 24f : 40f, 0.32f, 2f, 350f);
        }

        bool HitSoldier(float x, float y)
        {
            foreach (Soldier soldier in soldiers)
            {
                if (soldier == null || soldier.Lives <= 0) continue;
                Vector2 p = soldier.Position;
                if (AL.Hyp(x - p.x, y - p.y) >= SoldierRadius + 3f || AL.ShotFraction(x, y, p.x, p.y) < 1f) continue;
                HurtSoldier(soldier);
                return true;
            }
            return false;
        }

        void HitSoldiersWithMortar(Vector2 target)
        {
            foreach (Soldier soldier in soldiers)
            {
                if (soldier == null || soldier.Lives <= 0) continue;
                Vector2 p = soldier.Position;
                if (Vector2.Distance(target, p) >= Enemy.MortarRadius + SoldierRadius ||
                    AL.ShotFraction(target.x, target.y, p.x, p.y) < 1f ||
                    InterceptHostileAttack(target.x, target.y, p.x, p.y)) continue;
                HurtSoldier(soldier);
            }
        }

        void HitSoldiersWithDash(Enemy enemy)
        {
            foreach (Soldier soldier in soldiers)
            {
                if (soldier == null || soldier.Lives <= 0) continue;
                Vector2 p = soldier.Position;
                if (AL.Hyp(enemy.x - p.x, enemy.y - p.y) < enemy.r + SoldierRadius &&
                    AL.ShotFraction(enemy.x, enemy.y, p.x, p.y) == 1f)
                    HurtSoldier(soldier);
            }
        }

        void DrawSoldiers()
        {
            soldierImm.Begin();
            foreach (Soldier soldier in soldiers)
            {
                if (soldier == null || soldier.Lives <= 0) continue;
                Vector2 p = soldier.Position;
                Color armor = soldier.Invulnerability > 0f && Mathf.Sin(Now * 32f) > 0f ? HudGold : HudCyan;
                Vector2 tip = SoldierMuzzle(soldier);
                Vector2 barrel = Vector2.MoveTowards(p, tip, 6f);
                soldierImm.Seg(barrel.x, barrel.y, tip.x, tip.y, 5f, AL.C(36, 53, 71), false);
                soldierImm.Seg(barrel.x, barrel.y, tip.x, tip.y, 2f, AL.Hsl(soldier.Weapon.hue, 0.9f, 0.72f), true);
                if (soldier.Emblem != null)
                    DrawArt(soldierImm, soldier.Emblem, new Rect(p.x - 12f, p.y - 12f, 24f, 24f), Color.white);
                else
                    DrawSoldierHelmet(soldierImm, p.x, p.y, 17f, armor);
                for (int i = 0; i < SoldierLives; i++)
                    soldierImm.Disc(p.x + (i - 1) * 5f, p.y - 15f, 1.7f, i < soldier.Lives ? armor : HudInk, false);
            }
            soldierImm.End();
        }

        static void DrawSoldierHelmet(Immediate g, float x, float y, float size, Color armor)
        {
            g.Glow(x, y, size * 0.85f, HudAlpha(armor, 0.28f));
            g.Spr(Gfx.CrestSurface, false, x, y, size * 0.85f, size, 0f, armor);
            g.Seg(x - size * 0.28f, y - size * 0.12f, x, y + size * 0.04f, size * 0.13f, HudInk, false);
            g.Seg(x, y + size * 0.04f, x + size * 0.28f, y - size * 0.12f, size * 0.13f, HudInk, false);
            g.Seg(x, y + size * 0.04f, x, y + size * 0.29f, size * 0.09f, HudInk, false);
        }

        void DrawDeploymentButtons(Immediate g)
        {
            for (int gate = 0; gate < GatePositions.Length; gate++)
            {
                Rect button = GateButton(gate);
                Vector2 badge = new Vector2(button.x + 42f, button.center.y);
                Vector2 point = GatePositions[gate], direction = GateDirections[gate];
                bool available = CanDeployAtGate(gate);
                bool hover = available && GateUnderPointer(gate);
                Color cyan = available ? HudCyan : AL.C(100, 145, 174);
                Vector2 lightStart = point + direction * 6f;
                DrawHudLight(g, lightStart.x, lightStart.y, badge.x, badge.y, cyan);
                DrawDeploymentGateMarker(g, point, direction, cyan);
                g.Glow(badge.x, badge.y, 60f, HudAlpha(cyan, hover ? 0.32f : 0.14f));

                Sprite plaque = gateButtonArt[gate];
                if (plaque != null)
                {
                    Color tint = available ? Color.white : AL.C(157, 175, 185);
                    g.Spr(plaque, false, button.center.x, button.center.y, button.width, button.height, 0f, tint);
                    if (hover)
                        g.Spr(plaque, true, button.center.x, button.center.y, button.width, button.height, 0f, HudAlpha(cyan, 0.17f));
                }
                else
                {
                    DrawHudPlate(g, button.x + 40f, button.y + 12f, button.width - 40f, 50f, HudGold, hover);
                    g.Spr(Gfx.Ngon(6), false, badge.x, badge.y, 79f, 83f, 30f, HudGold);
                    g.Spr(Gfx.Ngon(6), false, badge.x, badge.y, 72f, 76f, 30f, HudInk);
                    DrawSoldierHelmet(g, badge.x, badge.y, 29f, cyan);
                }
            }
        }

        static void DrawDeploymentGateMarker(Immediate g, Vector2 point, Vector2 direction, Color cyan)
        {
            Vector2 across = new Vector2(-direction.y, direction.x);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 outer = point + across * (side * 26f);
                Vector2 a = outer - direction * 8f, b = outer + direction * 8f;
                Vector2 inset = across * (side * 7f);
                g.Seg(a.x, a.y, b.x, b.y, 2f, HudGold, true);
                g.Seg(a.x, a.y, a.x - inset.x, a.y - inset.y, 2f, HudGold, true);
                g.Seg(b.x, b.y, b.x - inset.x, b.y - inset.y, 2f, HudGold, true);
            }

            for (int i = 0; i < 6; i++)
            {
                Vector2 center = point + direction * (10f + i * 4f);
                Vector2 width = across * (20f - i * 2.5f);
                g.Seg(center.x - width.x, center.y - width.y, center.x + width.x, center.y + width.y,
                    1f, HudAlpha(cyan, 0.32f - i * 0.04f), true);
            }
            g.Glow(point.x, point.y, 21f, HudAlpha(cyan, 0.52f));
            g.Disc(point.x, point.y, 6.5f, HudInk, false);
            g.Circle(point.x, point.y, 6.5f, 1.5f, cyan, true);
            g.Spr(Gfx.Square, true, point.x, point.y, 5.5f, 5.5f, 45f, cyan);
        }
    }
}
