using System.Text;
using UnityEngine;

namespace ArcLance
{
    public sealed partial class Game
    {
        // the Device versions also report the simulated phone in the editor's Device Simulator
        static bool UseTouchControls => UnityEngine.Device.Application.isMobilePlatform;
        static readonly Rect ArenaTouchArea = new Rect(0f, 0f, AL.W, AL.H);
        static readonly Rect ContinueNameTouchArea = new Rect(440f, 435f, 400f, 70f);
        static readonly Vector2 IdleStickPosition = new Vector2(72f, 511f);
        const float MobileStickRadius = 48f;

        int moveFinger = -1, fireFinger = -1, skillFinger = -1;
        bool mobileShotPending;
        Vector2 mobileStickOrigin, mobileMovement;
        Vector2 touchAim = new Vector2(AL.PlayerStartX + 160f, AL.PlayerStartY);
        TouchScreenKeyboard nameKeyboard;

        void ResetMobileTouches()
        {
            moveFinger = fireFinger = skillFinger = -1;
            mobileMovement = Vector2.zero;
            mobileShotPending = false;
        }

        void OnApplicationPause(bool suspended)
        {
            if (suspended && UseTouchControls && State == GState.Play) SetPaused(true);
        }

        void ReadMobileInput()
        {
            if (State == GState.Name && nameKeyboard != null)
            {
                TouchScreenKeyboard.Status status = nameKeyboard.status;
                if (status == TouchScreenKeyboard.Status.Visible) return;
                if (status == TouchScreenKeyboard.Status.Done)
                {
                    PilotName = FilterMobileName(nameKeyboard.text);
                    ConfirmName();
                }
                nameKeyboard = null;
                return;
            }

            int count = Input.touchCount;
            bool consumed = false, movePresent = false, firePresent = false, skillPresent = false;
            for (int i = 0; i < count; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (!consumed || touch.fingerId == moveFinger || touch.fingerId == fireFinger || touch.fingerId == skillFinger)
                    consumed |= HandleMobileTouch(touch.fingerId, touch.phase, ScreenToArena(touch.position));
                movePresent |= touch.fingerId == moveFinger;
                firePresent |= touch.fingerId == fireFinger;
                skillPresent |= touch.fingerId == skillFinger;
            }

            if (!movePresent) { moveFinger = -1; mobileMovement = Vector2.zero; }
            if (!firePresent) fireFinger = -1;
            if (!skillPresent) skillFinger = -1;
            mouseDown = State == GState.Play && !paused && !DeploymentOpen && fireFinger >= 0 &&
                CurrentWeapon.kind != WeaponKind.Aegis;
            if (State == GState.Play && !DeploymentOpen) mouse = touchAim;
            nameDeny = Mathf.Max(0f, nameDeny - Time.unscaledDeltaTime);
        }

        bool HandleMobileTouch(int finger, TouchPhase phase, Vector2 point)
        {
            if (finger == moveFinger)
            {
                if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled)
                {
                    moveFinger = -1;
                    mobileMovement = Vector2.zero;
                }
                else mobileMovement = Vector2.ClampMagnitude((point - mobileStickOrigin) / MobileStickRadius, 1f);
                return false;
            }
            if (finger == fireFinger)
            {
                if (phase != TouchPhase.Canceled) touchAim = ClampTouchAim(point);
                if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled) fireFinger = -1;
                return false;
            }
            if (finger == skillFinger)
            {
                bool onTarget = ArenaTouchArea.Contains(point) && !IsHudExcluded(point);
                if (onTarget && phase != TouchPhase.Canceled && fireFinger < 0) touchAim = point;
                if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled)
                {
                    skillFinger = -1;
                    if (onTarget && phase == TouchPhase.Ended && fireFinger < 0) RequestMobileShot();
                }
                return false;
            }
            if (phase != TouchPhase.Began || !ArenaTouchArea.Contains(point)) return false;

            if (paused)
            {
                if (TouchBounds(ResumeControl, 10f).Contains(point)) SetPaused(false);
                else if (TouchBounds(ExitControl, 10f).Contains(point)) ExitGame();
                return true;
            }
            if (State == GState.Name)
            {
                if (ContinueNameTouchArea.Contains(point) && PilotName.Trim().Length > 0) ConfirmName();
                else if (PilotNameBox.Contains(point) && TouchScreenKeyboard.isSupported)
                    nameKeyboard = TouchScreenKeyboard.Open(PilotName, TouchScreenKeyboardType.Default,
                        false, false, false, false, "Pilot name", MaxNameLength);
                return true;
            }
            if (State == GState.Title || State == GState.Over)
            {
                float shakeY = AL.H * 0.5f + (State == GState.Title ? 179f : 126f);
                if (new Rect(440f, shakeY - 20f, 400f, 40f).Contains(point)) CycleScreenShake();
                else if (State == GState.Title || overT > 0.8f) StartMatch();
                return true;
            }

            if (TouchBounds(PauseControl, 10f).Contains(point))
            {
                SetPaused(true);
                return true;
            }
            if (TouchBounds(ShakeHitbox, 10f).Contains(point))
            {
                CycleScreenShake();
                return true;
            }
            // Ability slots come before the deployment picker, so one tap selects even while it is open.
            for (int i = 0; i < weapons.Length; i++)
            {
                if (!WeaponTouchArea(i).Contains(point)) continue;
                TouchSelectWeapon(i, finger);
                return false;
            }
            if (DeploymentSlot.Contains(point) || DeploymentOpen)
            {
                mouse = point;
                ReadDeploymentInput(true, false);
                if (DeploymentOpen) ResetMobileTouches();
                return true;
            }
            if (IsHudExcluded(point)) return false;

            if (moveFinger < 0 && (point - IdleStickPosition).sqrMagnitude <= 94f * 94f)
            {
                moveFinger = finger;
                mobileStickOrigin = point;
            }
            else if (fireFinger < 0)
            {
                fireFinger = finger;
                touchAim = ClampTouchAim(point);
                RequestMobileShot();
            }
            return false;
        }

        // The tap target covers the gaps between slots and the panel rim, so near misses still count.
        Rect WeaponTouchArea(int index) => AmmoHud.Place(Rect.MinMaxRect(SlotX(index) - SlotGap * 0.5f, SlotY - 12f,
            SlotX(index) + SlotW + SlotGap * 0.5f, SlotY + SlotH + 7f));

        void TouchSelectWeapon(int index, int finger)
        {
            skillFinger = -1;
            bool changed = index != Weapon;
            if (!SelectWeapon(index)) return;
            if (changed) mobileShotPending = false;

            if (weapons[index].kind == WeaponKind.Aegis) RequestMobileShot();
            else if (!Unlimited(index) && fireFinger < 0) skillFinger = finger;
        }

        void RequestMobileShot()
        {
            if (St == FireState.Cool) mobileShotPending = true;
            else StartCharge();
        }

        static Vector2 ClampTouchAim(Vector2 point) => new Vector2(Mathf.Clamp(point.x, 0f, AL.W), Mathf.Clamp(point.y, 0f, AL.H));

        static Rect TouchBounds(Rect rect, float padding) => Rect.MinMaxRect(rect.xMin - padding, rect.yMin - padding,
            rect.xMax + padding, rect.yMax + padding);

        static string FilterMobileName(string text)
        {
            var name = new StringBuilder(MaxNameLength);
            foreach (char character in text)
            {
                if (IsPilotNameCharacter(character)) name.Append(character);
                if (name.Length == MaxNameLength) break;
            }
            return name.ToString();
        }

        void DrawMobileStick(Immediate g)
        {
            Vector2 origin = moveFinger < 0 ? IdleStickPosition : mobileStickOrigin;
            Vector2 thumb = origin + mobileMovement * MobileStickRadius;
            g.Disc(origin.x, origin.y, MobileStickRadius, AL.C(3, 18, 33, 0.42f), false);
            g.Circle(origin.x, origin.y, MobileStickRadius, 1.8f, HudAlpha(HudCyan, 0.50f), true);
            g.Disc(thumb.x, thumb.y, 18f, AL.C(38, 127, 158, 0.54f), false);
            g.Circle(thumb.x, thumb.y, 18f, 1.5f, HudAlpha(HudCyan, 0.67f), true);
        }
    }
}
