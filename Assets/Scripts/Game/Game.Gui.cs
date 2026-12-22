using System.Collections.Generic;
using UnityEngine;
using Screen = UnityEngine.Device.Screen;   // simulated in the Device Simulator

namespace ArcLance
{
    /// <summary>All on-screen text. IMGUI is used so no UI package or font asset is required.</summary>
    public sealed partial class Game
    {
        GUIStyle style;
        GUIStyle bannerStyle;
        GUIStyle waveStyle;
        GUIStyle waveNumberStyle;
        GUIStyle logoStyle;
        GUIStyle tagStyle;
        GUIStyle deploymentStyle;
        GUIStyle startupProgressStyle;
        Texture2D startupBar;
        Color32[] startupBarPixels;
        int displayedStartupFill = -1;
        Font font;
        readonly Dictionary<(GUIStyle, int, char), float> charWidths = new Dictionary<(GUIStyle, int, char), float>();
        readonly Dictionary<char, GUIContent> charContent = new Dictionary<char, GUIContent>();
        string titleText;
        static readonly Color[] TitleGoldBands =
        {
            AL.C(255, 245, 203), AL.C(255, 221, 149), AL.C(245, 188, 98), AL.C(211, 139, 60)
        };

        void EnsureGui()
        {
            if (style != null) return;
            titleText = Application.productName.ToUpperInvariant();
            font = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI Semibold", "Segoe UI", "Arial", "Roboto", "Helvetica Neue", "sans-serif" }, 32);
            style = new GUIStyle(GUI.skin.label);
            if (font != null) style.font = font;
            style.fontStyle = FontStyle.Bold;
            style.richText = false;
            style.wordWrap = false;
            style.clipping = TextClipping.Overflow;
            style.padding = new RectOffset(0, 0, 0, 0);
            style.margin = new RectOffset(0, 0, 0, 0);
            bannerStyle = new GUIStyle(style)
            {
                font = Font.CreateDynamicFontFromOSFont(new[] { "Palatino Linotype", "Georgia", "Times New Roman" }, 32) ?? font,
                alignment = TextAnchor.MiddleCenter
            };
            waveStyle = new GUIStyle(style)
            {
                font = Font.CreateDynamicFontFromOSFont(new[] { "Verdana", "Arial" }, 32) ?? font
            };
            waveNumberStyle = new GUIStyle(waveStyle) { fontStyle = FontStyle.BoldAndItalic };
            EnsurePauseArt();      // painted up front, so the first pause doesn't stall
            // heavy slanted lettering for the title stack at the top of the screen
            logoStyle = new GUIStyle(style)
            {
                font = Font.CreateDynamicFontFromOSFont(new[] { "Impact", "DIN Condensed", "Arial Black", "Roboto Condensed", "Arial" }, 32) ?? font,
                fontStyle = FontStyle.Italic
            };
            tagStyle = new GUIStyle(style) { fontStyle = FontStyle.BoldAndItalic };
            deploymentStyle = new GUIStyle(style)
            {
                fontStyle = FontStyle.BoldAndItalic,
                alignment = TextAnchor.MiddleCenter
            };
        }

        void OnGUI()
        {
            bool repaint = Event.current.type == EventType.Repaint;
            if (startupArtwork != null)
            {
                if (repaint) DrawStartupScreen();
                return;
            }

            if (world == null) return;
            EnsureGui();
            if (!repaint)
            {
                DrawPauseControls(false);
                return;
            }

            if (State != GState.Title && State != GState.Name) DrawHudText(1f - dim);
            if (DeploymentOpen) DrawDeploymentText();

            // Score pops follow the arena through impact motion.
            Vector3 offset = world.localPosition / AL.U;
            for (int i = 0; i < FX.Pops.Count; i++)
            {
                Fx.Pop t = FX.Pops[i];
                float k = t.t / 1.1f;
                Color col = AL.Hsl(t.hue, 1f, 0.75f, 1f - k * k);
                Label(t.txt, t.x + offset.x, t.y - offset.y - AL.EaseOut(k) * 40f - 8f, 24f, col, 2f, 0, true,
                    AL.Hsl(t.hue, 1f, 0.55f, 1f - k * k));
            }

            // One confirmation at a time, next to the player, so quick switching does not stack labels.
            float noticeAge = Now - weaponNoticeAt;
            if (State == GState.Play && weaponNotice != null && noticeAge < WeaponNoticeDuration)
            {
                float fade = Mathf.Clamp01((WeaponNoticeDuration - noticeAge) / 0.3f);
                Label(weaponNotice, Player.x + offset.x, Player.y - offset.y - 52f, 18f,
                    AL.Hsl(weaponNoticeHue, 1f, 0.82f, fade), 1.5f, 0, true, AL.C(2, 8, 18, 0.9f * fade));
            }

            DrawOverlayText();
            DrawPauseControls(true);
        }

        void DrawStartupScreen()
        {
            // The artwork's progress track is laid out on a 1672 x 941 canvas.
            const float artWidth = 1672f;
            const float artHeight = 941f;
            Rect area = FitCanvas(GameScreenArea, artWidth, artHeight);
            float scale = area.width / artWidth;
            float x = area.x;
            float y = Screen.height - area.yMax;

            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.blackTexture);
            GUI.DrawTexture(new Rect(x, y, artWidth * scale, artHeight * scale), startupArtwork, ScaleMode.StretchToFill, false);

            UpdateStartupBar();
            GUI.DrawTexture(new Rect(x + 396f * scale, y + 760f * scale,
                startupBar.width * scale, startupBar.height * scale), startupBar);

            startupProgressStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.BoldAndItalic,
                normal = { textColor = Color.white }
            };
            startupProgressStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(29f * scale));
            GUI.Label(new Rect(x + 1171f * scale, y + 759f * scale, 88f * scale, 37f * scale),
                Mathf.FloorToInt(startupProgress * 100f) + "%", startupProgressStyle);
        }

        void UpdateStartupBar()
        {
            const int width = 768;
            const int height = 36;
            int fill = Mathf.RoundToInt(startupProgress * width);
            if (displayedStartupFill == fill) return;

            if (startupBar == null)
            {
                startupBar = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                startupBarPixels = new Color32[width * height];
            }

            var darkCyan = new Color32(0, 194, 241, 255);
            var brightCyan = new Color32(14, 239, 255, 255);
            var edge = new Color32(184, 255, 255, 255);
            for (int row = 0; row < height; row++)
            {
                float down = 1f - row / (height - 1f);
                float left = 2f + 16f * Mathf.Abs(2f * down - 1f);
                float right = width - 2f - 21f * down;
                float leadingEdge = Mathf.Lerp(18f, width - 2f, fill / (float)width) - 21f * down;
                float stripeOffset = down * 23f;
                for (int column = 0; column < width; column++)
                {
                    float distance = leadingEdge - column;
                    Color32 pixel = Color.clear;
                    if (column >= left && column <= right)
                    {
                        bool outline = row < 2 || row >= height - 2 || right - column < 1.5f;
                        if (fill > 0 && distance >= 0f)
                        {
                            Color stripe = (column + stripeOffset) % 24f < 12f ? brightCyan : darkCyan;
                            float glow = Mathf.Clamp01(1f - distance / 17f);
                            pixel = outline || column - left < 1.5f ? edge : (Color32)Color.Lerp(stripe, edge, glow);
                        }
                        else if (outline)
                        {
                            pixel = new Color32(0, 171, 216, 196);
                        }
                    }
                    startupBarPixels[row * width + column] = pixel;
                }
            }
            startupBar.SetPixels32(startupBarPixels);
            startupBar.Apply();
            displayedStartupFill = fill;
        }

        void ReleaseStartupBar()
        {
            if (startupBar != null) Destroy(startupBar);
            startupBar = null;
            startupBarPixels = null;
            displayedStartupFill = -1;
        }

        void DrawHudText(float alpha)
        {
            Color title = AL.C(225, 248, 255, alpha);
            Color label = AL.C(153, 206, 239, 0.9f * alpha);
            Color cyan = HudAlpha(HudCyan, alpha);
            HudLabel(ScoreHud, "// DEFENSE GAME  v" + Application.version, 342f, 24f, 10f, label, 1.2f, 1);
            HudLabel(StatusHud, PilotName.ToUpperInvariant(), 1107f, 24f, 10f, cyan, 0.7f, 1);
            HudLabel(StatusHud, System.DateTime.Now.ToString("HH:mm"), 1195f, 24f, 12f, title, 0.5f, 1);
            DrawWaveTitle(alpha);

            HudLabel(ScoreHud, "SCORE", 56f, 69f, 14f, cyan, 1.8f, -1);
            string score = Score.ToString("D6");
            HudLabel(ScoreHud, score, 54f, 94f, Mathf.Min(36f, 250f / score.Length), title, 2.6f, -1);
            string waveRecord = "WAVE " + DisplayWave.ToString("D2");
            string bestRecord = "BEST " + Best;
            HudLabel(ScoreHud, waveRecord, 66f, 127f, Mathf.Min(13f, 126f / waveRecord.Length), label, 1f, -1);
            HudLabel(ScoreHud, bestRecord, 185f, 127f, Mathf.Min(13f, 144f / bestRecord.Length), label, 1f, -1);
            if (Combo > 1)
                HudLabel(ScoreHud, "COMBO ×" + Combo, 313f, 164f, 12f, AL.C(255, 192, 112, alpha), 1.4f, 1);

            float announce = Mathf.Clamp01(banner / 1.2f) * alpha;
            DrawWaveNumber(alpha, announce);
            HudLabel(WaveHud, layoutName.ToUpperInvariant(), AL.W * 0.5f, 121f, 14f,
                AL.C(120, 255, 232, alpha), 5f, 0, AL.C(0, 130, 190, 0.45f * alpha), tagStyle);
            if (announce > 0f && leaderLabel.Length > 0)
                HudLabel(WaveHud, leaderLabel, AL.W * 0.5f, 151f, 12f, AL.Hsl(leaderHue, 1f, 0.75f, announce), 2f, 0);

            HudLabel(StatusHud, "LIVES", 1105f, 75f, 15f, label, 1.4f, -1);
            HudLabel(StatusHud, Player.hp + " / " + maxLives, 1225f, 75f, 17f, title, 1.2f, 1);
            HudLabel(StatusHud, "SHIELD", 1087f, 106f, 14f,
                ShieldCooling ? AL.C(255, 112, 150, alpha) : label, 1.1f, -1);
            string shieldValue = ShieldUp ? (ShieldLifeFraction * shieldDuration).ToString("0.0") + "s"
                : ShieldCooling ? shieldT.ToString("0.0") + "s" : shieldShots + " / " + shotsToShield + " SHOTS";
            HudLabel(StatusHud, shieldValue, 1225f, 106f, Mathf.Min(14f, 112f / shieldValue.Length), title, 0.7f, 1);
            if (ShakeHitbox.Contains(mouse))
            {
                string level = shakeLevel == 2 ? "FULL" : shakeLevel == 1 ? "LOW" : "OFF";
                HudLabel(StatusHud, "SCREEN SHAKE  " + level, 1245f, 46f, 10f, title, 0.8f, 1);
            }

            float width = SlotW;
            HudLabel(AmmoHud, "EQUIPMENT", SlotX0 + 10f, SlotY - 14f, 12f, cyan, 1.4f, -1);
            for (int i = 0; i < weapons.Length; i++)
            {
                WeaponDef d = weapons[i];
                Rect r = CardRect(i);
                float x = r.x, tall = r.height / SlotH;
                bool ready = HasCharge(i);
                bool selected = IsEquipped(i);
                float a = alpha * (selected ? 1f : 0.62f);
                float center = r.center.x;
                if (!UseTouchControls && width >= 42f)
                    HudLabel(AmmoHud, KeyLabel(d.key), x + 10f, r.y + SlotHeaderY, 12f, HudAlpha(label, a), 0f, -1);
                string weaponName = d.DisplayName;
                HudLabel(AmmoHud, weaponName, center, r.y + SlotNameY * tall, Mathf.Min(14f, width / Mathf.Max(4, weaponName.Length) * 1.4f),
                    HudAlpha(title, a), width >= 70f ? 0.9f : 0f, 0);

                int max = MaxCharges(i);
                bool reloading = !Unlimited(i) && charges[i] < max;
                string status = reloading ? (ready ? "+1 IN " : "") + cd[i].ToString("0.0") + "s"
                    : selected ? "SELECTED" : "READY";
                if (max > VisibleAmmoPips(i) && width >= 62f)
                    HudLabel(AmmoHud, charges[i] + "/" + max, r.xMax - 10f, r.y + SlotHeaderY, 12f, HudAlpha(label, a), 0f, 1);
                HudLabel(AmmoHud, status, center, r.y + SlotStatusY * tall, Mathf.Min(12f, width / 7f),
                    selected ? AL.C(4, 14, 30, a) : ready ? AL.Hsl(SlotHue(d), 1f, 0.72f, a) : AL.C(255, 168, 116, a), 0.5f, 0);
            }
            float deployX = SlotX(weapons.Length);
            float deployCenter = deployX + width * 0.5f;
            if (!UseTouchControls && width >= 42f)
                HudLabel(AmmoHud, "7", deployX + 10f, SlotY + SlotHeaderY, 12f, label, 0f, -1);
            HudLabel(AmmoHud, "DEPLOY", deployCenter, SlotY + SlotNameY, Mathf.Min(14f, width / 6f), title, 0.6f, 0);
            HudLabel(AmmoHud, Wave >= DeploymentWave ? (UseTouchControls ? "TAP" : "SPACE") : "WAVE " + DeploymentWave,
                deployCenter, SlotY + SlotStatusY, Mathf.Min(12f, width / 7f), Wave >= DeploymentWave ? cyan : label, 0.5f, 0);
            if (Now < deploymentNoticeUntil)
                HudLabel(AmmoHud, "DEPLOY UNLOCKS IN WAVE " + DeploymentWave, deployCenter, SlotY - 34f, 13f, title, 0.6f, 0);
        }

        void DrawWaveTitle(float alpha)
        {
            Vector2 center = WaveHud.Place(new Vector2(AL.W * 0.5f, 41f));
            // white-hot at the top, through amber, to ember orange
            DrawBlazeText(titleText, center, 33f * WaveHud.Scale, 3.5f * WaveHud.Scale, AL.C(255, 253, 226, alpha),
                AL.C(255, 196, 54, alpha), AL.C(255, 98, 24, alpha), AL.C(46, 12, 4, alpha), logoStyle);
        }

        /// <summary>Gradient lettering with a dark outline, centred on a canvas point.</summary>
        void DrawBlazeText(string text, Vector2 center, float size, float tracking, Color top, Color middle, Color bottom,
            Color outline, GUIStyle labelStyle)
        {
            if (top.a <= 0.003f) return;
            int pixels = Mathf.Max(6, Mathf.RoundToInt(size * gs));
            float spacing = tracking * gs;
            labelStyle.fontSize = pixels;
            labelStyle.alignment = TextAnchor.MiddleLeft;
            float width = LabelWidth(text, pixels, spacing, labelStyle);
            float height = pixels * 1.6f;
            float x = gx0 + center.x * gs - width * 0.5f, y = gy0 + center.y * gs - height * 0.5f;

            float o = Mathf.Max(1f, 1.4f * gs);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * AL.TAU / 8f;
                DrawRun(text, x + Mathf.Cos(angle) * o, y + Mathf.Sin(angle) * o, height, pixels, spacing, outline, labelStyle);
            }
            DrawRun(text, x, y + o * 2f, height, pixels, spacing, outline, labelStyle);

            const int bands = 12;
            float capTop = y + height * 0.5f - pixels * 0.4f, step = pixels * 0.8f / bands;
            for (int band = 0; band < bands; band++)
            {
                float start = band == 0 ? y - o : Mathf.Round(capTop + band * step);
                float end = band == bands - 1 ? y + height + o : Mathf.Round(capTop + (band + 1) * step);
                if (end <= start) continue;
                float t = band / (bands - 1f);
                Color colour = t < 0.5f ? Color.Lerp(top, middle, t * 2f) : Color.Lerp(middle, bottom, t * 2f - 1f);
                GUI.BeginClip(new Rect(x - pixels, start, width + pixels * 2f, end - start));
                DrawRun(text, pixels, y - start, height, pixels, spacing, colour, labelStyle);
                GUI.EndClip();
            }
        }

        /// <summary>Serif lettering in banded gold with a dark drop shadow, centred in a screen rectangle.</summary>
        void DrawGoldText(string text, Rect bounds, int size, float alpha)
        {
            bannerStyle.fontSize = size;
            Ink(bannerStyle, AL.C(34, 18, 10, alpha));
            GUI.Label(new Rect(bounds.x, bounds.y + gs, bounds.width, bounds.height), text, bannerStyle);

            // Color the serif glyphs from a pale gold highlight to a warmer, shaded foot.
            float top = bounds.center.y - 0.36f * size;
            float bandHeight = 0.68f * size / TitleGoldBands.Length;
            for (int band = 0; band < TitleGoldBands.Length; band++)
            {
                float start = band == 0 ? bounds.yMin : Mathf.Round(top + band * bandHeight);
                float end = band == TitleGoldBands.Length - 1 ? bounds.yMax : Mathf.Round(top + (band + 1) * bandHeight);
                start = Mathf.Max(bounds.yMin, start);
                end = Mathf.Min(bounds.yMax, end);
                if (end <= start) continue;
                GUI.BeginClip(new Rect(bounds.x, start, bounds.width, end - start));
                Ink(bannerStyle, HudAlpha(TitleGoldBands[band], alpha));
                GUI.Label(new Rect(0f, bounds.y - start, bounds.width, bounds.height), text, bannerStyle);
                GUI.EndClip();
            }
        }

        void DrawWaveNumber(float alpha, float announce)
        {
            const string prefix = "WAVE ";
            string number = DisplayWave.ToString();
            float size = Mathf.Min(40f, 292f / (prefix.Length + number.Length)) * WaveHud.Scale;
            float tracking = 4.8f * WaveHud.Scale;
            logoStyle.fontSize = Mathf.Max(6, Mathf.RoundToInt(size * gs));
            float prefixWidth = LabelWidth(prefix, logoStyle.fontSize, tracking * gs, logoStyle) / gs;
            float numberWidth = LabelWidth(number, logoStyle.fontSize, tracking * gs, logoStyle) / gs;
            Vector2 center = WaveHud.Place(new Vector2(AL.W * 0.5f, 88f));
            float left = center.x - (prefixWidth + numberWidth + tracking) * 0.5f;

            // ice for the word, electric aqua for the number; both brighten as a wave is announced
            Color ink = AL.C(2, 18, 46, alpha);
            DrawBlazeText(prefix.TrimEnd(), new Vector2(left + prefixWidth * 0.5f, center.y), size, tracking,
                AL.C(255, 255, 255, alpha), AL.C(170, 240, 255, alpha), AL.C(48, 168, 255, alpha), ink, logoStyle);
            DrawBlazeText(number, new Vector2(left + prefixWidth + tracking + numberWidth * 0.5f, center.y), size, tracking,
                AL.C(236, 255, 250, alpha), Color.Lerp(AL.C(62, 255, 214, alpha), new Color(1f, 1f, 1f, alpha), announce * 0.5f),
                AL.C(0, 160, 255, alpha), ink, logoStyle);
        }

        void DrawDeploymentText()
        {
            deploymentStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(17f * gs));
            for (int gate = 0; gate < GatePositions.Length; gate++)
            {
                Rect button = GateButton(gate);
                bool available = CanDeployAtGate(gate);
                Ink(deploymentStyle, available ? AL.C(238, 250, 255) : AL.C(149, 184, 204));
                var label = new Rect(gx0 + (button.x + 81f) * gs, gy0 + (button.center.y - 14f) * gs, 92f * gs, 28f * gs);
                int seconds = Mathf.CeilToInt(GateCooldownRemaining(gate));
                string caption = seconds > 0 ? (seconds / 60) + ":" + (seconds % 60).ToString("00")
                    : available ? GateLabels[gate] : "FULL";
                GUI.Label(label, caption, deploymentStyle);
            }
        }

        void HudLabel(HudPlacement placement, string text, float x, float y, float size, Color color,
            float spacing, int align, Color? glow = null, GUIStyle labelStyle = null)
        {
            Vector2 point = placement.Place(new Vector2(x, y));
            Label(text, point.x, point.y, size * placement.Scale, color, spacing * placement.Scale, align, true, glow, labelStyle);
        }

        static string KeyLabel(KeyCode k)
        {
            if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return ((int)k - (int)KeyCode.Alpha0).ToString();
            return k.ToString().ToUpper();
        }
        void DrawOverlayText()
        {
            if (State == GState.Name)
            {
                CenterText(titleText, AL.H * 0.5f - 150f, 84f, AL.C(234, 255, 255), 10f, AL.C(61, 230, 255, 0.55f));
                CenterText("ENTER YOUR PILOT NAME", AL.H * 0.5f - 52f, 24f, AL.C(160, 200, 245, 0.95f), 6f, null);
                bool cursor = Mathf.Repeat(Now * 1.6f, 1f) < 0.55f;
                string shown = UseTouchControls && PilotName.Length == 0 ? "TAP TO TYPE" :
                    PilotName + (!UseTouchControls && cursor && PilotName.Length < MaxNameLength ? "_" : "");
                CenterText(shown, AL.H * 0.5f + 30f, 30f, AL.C(234, 255, 255), 3f, null);
                float a = 0.55f + Mathf.Sin(Now * 4f) * 0.35f;
                string nameHint = PilotName.Trim().Length == 0 ? "TYPE A NAME  (UP TO 12 CHARACTERS)" :
                    UseTouchControls ? "TAP TO CONTINUE" : "PRESS ENTER TO CONTINUE";
                CenterText(nameHint, AL.H * 0.5f + 110f, 18f, AL.C(61, 230, 255, a), 5f, null);
            }
            else if (State == GState.Title)
            {
                CenterText(titleText, AL.H * 0.5f - 56f, 92f, AL.C(234, 255, 255), 10f, AL.C(61, 230, 255, 0.55f));
                CenterText(UseTouchControls ? "DRAG THE STICK TO MOVE     TOUCH THE ARENA TO AIM AND FIRE" :
                    "WASD  MOVE     MOUSE  AIM     CLICK  FIRE     7 / SPACE  DEPLOY FROM WAVE 3",
                    AL.H * 0.5f + 30f, 17f, AL.C(160, 200, 245, 0.85f), 2f, null);
                CenterText("DEFEND THE CASTLE  -  IF ANY ENEMY REACHES THE CORE CIRCLE, YOU LOSE", AL.H * 0.5f + 66f, 18f, AL.C(255, 176, 46, 0.9f), 3f, null);
                CenterText(UseTouchControls ? "TAP A SKILL THEN AIM     OR DRAG IT TO A TARGET     TAP BEACON TO CAST" :
                    "1  " + weapons[0].DisplayName + "        U I J K L  SPECIAL AMMO  -  3 USES, 3S+ RELOAD EACH",
                    AL.H * 0.5f + 92f, 16f, AL.C(160, 200, 245, 0.75f), 3f, null);
                float a = 0.55f + Mathf.Sin(Now * 4f) * 0.35f;
                CenterText(UseTouchControls ? "TAP TO ENTER THE ARENA" : "CLICK OR SPACE TO ENTER THE ARENA",
                    AL.H * 0.5f + 140f, 22f, AL.C(61, 230, 255, a), 6f, null);
                DrawShakePreference(AL.H * 0.5f + 179f, 0.85f);
            }
            else if (State == GState.Over)
            {
                float k = Mathf.Clamp01(overT / 0.8f);
                CenterText(overReason, AL.H * 0.5f - 50f, breached ? 70f : 78f, AL.C(255, 232, 240, k), 10f, AL.C(255, 61, 129, 0.55f * k));
                CenterText("SCORE " + Score + "      BEST " + Best + "      WAVE " + Wave, AL.H * 0.5f + 24f, 22f, AL.C(190, 215, 250, 0.9f * k), 4f, null);
                if (overT > 0.8f)
                    CenterText((UseTouchControls ? "TAP" : "CLICK OR SPACE") + " TO RETRY FROM WAVE " + CheckpointWave(DisplayWave), AL.H * 0.5f + 86f, 22f,
                        AL.C(61, 230, 255, 0.55f + Mathf.Sin(Now * 4f) * 0.35f), 6f, null);
                DrawShakePreference(AL.H * 0.5f + 126f, 0.85f * k);
            }
        }

        void DrawShakePreference(float y, float alpha)
        {
            string level = shakeLevel == 2 ? "FULL" : shakeLevel == 1 ? "LOW" : "OFF";
            CenterText((UseTouchControls ? "TAP  SCREEN SHAKE  " : "V  SCREEN SHAKE  ") + level,
                y, 16f, AL.C(160, 200, 245, alpha), 3f, null);
        }

        void CenterText(string s, float y, float size, Color col, float spacing, Color? glow)
        {
            Label(s, AL.W * 0.5f, y, size, col, spacing, 0, true, glow);
        }

        // ---------------------------------------------------------------------------------
        //  letter-spaced text drawing (canvas px -> screen px)
        // ---------------------------------------------------------------------------------

        GUIContent Content(char ch)
        {
            GUIContent gc;
            if (!charContent.TryGetValue(ch, out gc))
            {
                gc = new GUIContent(ch.ToString());
                charContent[ch] = gc;
            }
            return gc;
        }

        float CharW(char ch, int fs, GUIStyle labelStyle)
        {
            if (ch == ' ') return fs * 0.32f;
            var key = (labelStyle, fs, ch);
            float w;
            if (!charWidths.TryGetValue(key, out w))
            {
                w = labelStyle.CalcSize(Content(ch)).x;
                charWidths[key] = w;
            }
            return w;
        }

        float LabelWidth(string text, int size, float spacing, GUIStyle labelStyle)
        {
            float width = 0f;
            for (int i = 0; i < text.Length; i++) width += CharW(text[i], size, labelStyle) + spacing;
            return width - spacing;
        }

        /// <param name="align">-1 left, 0 centre, 1 right</param>
        /// <param name="middle">true: y is the vertical centre of the text; false: y is its top edge</param>
        void Label(string s, float x, float y, float size, Color col, float spacing, int align, bool middle, Color? glow,
            GUIStyle labelStyle = null)
        {
            if (col.a <= 0.003f) return;
            labelStyle ??= style;
            int fs = Mathf.Max(6, Mathf.RoundToInt(size * gs));
            labelStyle.fontSize = fs;
            labelStyle.alignment = middle ? TextAnchor.MiddleLeft : TextAnchor.UpperLeft;
            float sp = spacing * gs;

            float total = LabelWidth(s, fs, sp, labelStyle);
            float px = gx0 + x * gs;
            if (align == 0) px -= total * 0.5f; else if (align > 0) px -= total;
            float h = fs * 1.6f;
            float py = gy0 + y * gs - (middle ? h * 0.5f : 0f);

            if (glow.HasValue)
            {
                Color gcol = glow.Value;
                float o = Mathf.Max(1.5f, 2.5f * gs);
                DrawRun(s, px - o, py, h, fs, sp, gcol, labelStyle);
                DrawRun(s, px + o, py, h, fs, sp, gcol, labelStyle);
                DrawRun(s, px, py - o, h, fs, sp, gcol, labelStyle);
                DrawRun(s, px, py + o, h, fs, sp, gcol, labelStyle);
            }
            DrawRun(s, px, py, h, fs, sp, col, labelStyle);
        }

        /// <summary>
        /// Gives lettering one colour in every state. Each letter is its own label, so a skin's hover colour
        /// would otherwise repaint whichever letter is under the pointer.
        /// </summary>
        static void Ink(GUIStyle s, Color colour)
        {
            s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = colour;
        }

        void DrawRun(string s, float px, float py, float h, int fs, float sp, Color col, GUIStyle labelStyle)
        {
            Ink(labelStyle, col);
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                float w = CharW(ch, fs, labelStyle);
                if (ch != ' ') GUI.Label(new Rect(px, py, w + 8f, h), Content(ch), labelStyle);
                px += w + sp;
            }
        }
    }
}
