using UnityEngine;
using Screen = UnityEngine.Device.Screen;   // simulated in the Device Simulator

namespace ArcLance
{
    public sealed partial class Game
    {
        static readonly Rect PauseControl = new Rect(1165f, 596f, 84f, 84f);
        static readonly Rect PauseModal = new Rect(380f, 205f, 520f, 310f);
        static readonly Rect ResumeControl = new Rect(420f, 409f, 210f, 54f);
        static readonly Rect ExitControl = new Rect(650f, 409f, 210f, 54f);
        static readonly Vector2[] PauseOutline =
        {
            new Vector2(0f, 1f), new Vector2(0.88f, 0.5f), new Vector2(0.88f, -0.5f),
            new Vector2(0f, -1f), new Vector2(-0.88f, -0.5f), new Vector2(-0.88f, 0.5f)
        };

        bool paused;
        bool audioWasPaused;
        float pausedAt;

        void SetPaused(bool value)
        {
            if (paused == value || (value && State != GState.Play)) return;
            if (value) audioWasPaused = AudioListener.pause;
            AudioListener.pause = value || audioWasPaused;
            paused = value;
            pausedAt = Time.unscaledTime;
            ResetMobileTouches();
            mouseDown = false;
            suppressFireUntilRelease = true;
            UpdateCursor(Application.isFocused);
        }

        void DrawPauseControls(bool repaint)
        {
            if (State != GState.Play) return;
            if (!paused)
            {
                Rect button = PauseScreenRect(PauseControl);
                if (!UseTouchControls && GUI.Button(button, GUIContent.none, GUIStyle.none)) SetPaused(true);
                if (!repaint) return;

                Texture2D icon = Gfx.Art?.PauseIcon;
                if (icon != null)
                {
                    Color previous = GUI.color;
                    if (button.Contains(Event.current.mousePosition)) GUI.color = AL.C(255, 242, 199);
                    GUI.DrawTexture(button, icon, ScaleMode.ScaleToFit);
                    GUI.color = previous;
                }
                else
                    Label("Ⅱ", PauseControl.center.x, PauseControl.center.y, 32f, HudCyan, 0f, 0, true, null);
                return;
            }

            float since = Time.unscaledTime - pausedAt;
            float open = Mathf.SmoothStep(0f, 1f, since / 0.18f);
            if (repaint) DrawPauseMenu(open, since);

            if (PauseButton(ResumeControl, "RESUME", pauseResumeArt, pausePlayIcon, HudCyan, repaint, open)) SetPaused(false);
            if (PauseButton(ExitControl, "EXIT", pauseExitArt, pauseExitIcon, HudGold, repaint, open)) ExitGame();
        }

        void DrawPauseMenu(float open, float since)
        {
            EnsurePauseArt();
            float rise = (1f - open) * 14f;
            float breath = 0.5f + 0.5f * Mathf.Sin(since * 2.4f);
            float cx = PauseModal.center.x, top = PauseModal.y + rise;

            TintPauseRect(new Rect(0f, 0f, Screen.width, Screen.height), AL.C(2, 7, 17, 0.74f * open));
            DrawPauseArt(pausePanelArt, Grow(Raise(PauseModal, rise), PanelPad), open);

            // a light that sweeps slowly along the top edge
            float sweep = Mathf.Repeat(since * 0.35f, 1f);
            float glint = Mathf.Sin(sweep * Mathf.PI) * open;
            float gx = Mathf.Lerp(PauseModal.x + 60f, PauseModal.xMax - 130f, sweep);
            TintPauseRect(PauseScreenRect(new Rect(gx, top, 70f, 2f)), HudAlpha(Color.white, 0.55f * glint));

            // crest straddling the top edge
            DrawPauseArt(pauseCrestArt, new Rect(cx - 36f, top - 36f, 72f, 72f), open);

            Rect title = PauseScreenRect(new Rect(PauseModal.x, top + 36f, PauseModal.width, 60f));
            DrawGoldText("P A U S E D", title, Mathf.Max(8, Mathf.RoundToInt(52f * gs)), open);

            // wave and terrain name between two fading rules
            float y = top + 112f;
            string where = "WAVE " + Wave + "   \u2022   " + layoutName.ToUpperInvariant();
            Label(where, cx, y, 15f, AL.C(132, 232, 255, open), 2.5f, 0, true, null);
            for (int step = 0; step < 8; step++)
            {
                float alpha = (0.75f - step * 0.085f) * open;
                TintPauseRect(PauseScreenRect(new Rect(cx - 146f - step * 12f, y, 12f, 1.5f)), HudAlpha(HudCyan, alpha));
                TintPauseRect(PauseScreenRect(new Rect(cx + 134f + step * 12f, y, 12f, 1.5f)), HudAlpha(HudCyan, alpha));
            }

            DrawPauseStat("SCORE", Score.ToString("000000"), cx - 105f, top + 132f, open);
            DrawPauseStat("BEST", Best.ToString("000000"), cx + 105f, top + 132f, open);

            if (!UseTouchControls)
                Label("PRESS  ESC  TO RESUME", cx, top + PauseModal.height - 24f, 12f,
                    AL.C(150, 182, 212, (0.55f + 0.35f * breath) * open), 2f, 0, true, null);
        }

        void DrawPauseStat(string caption, string value, float cx, float y, float open)
        {
            DrawPauseArt(pauseStatArt, new Rect(cx - 95f, y, 190f, 52f), open);
            Label(caption, cx, y + 14f, 11f, AL.C(120, 205, 235, open), 3f, 0, true, null);
            Label(value, cx, y + 34f, 21f, AL.C(240, 250, 255, open), 2f, 0, true, null);
        }

        bool PauseButton(Rect area, string caption, Texture2D art, Texture2D icon, Color accent, bool repaint, float open)
        {
            Rect button = PauseScreenRect(area);
            bool clicked = !UseTouchControls && GUI.Button(button, GUIContent.none, GUIStyle.none);
            if (repaint)
            {
                bool hovered = !UseTouchControls && button.Contains(Event.current.mousePosition);
                Rect drawn = Raise(area, (1f - open) * 14f - (hovered ? 2f : 0f));
                if (hovered) DrawPauseArt(pauseGlowArt, Grow(drawn, 16f), HudAlpha(accent, 0.55f * open));
                DrawPauseArt(art, Grow(drawn, ButtonPad), open);
                if (hovered) DrawPauseArt(art, Grow(drawn, ButtonPad), 0.35f * open);   // lights the face up
                DrawPauseArt(icon, new Rect(drawn.x + 26f, drawn.center.y - 13f, 26f, 26f), open);
                Label(caption, drawn.center.x + 18f, drawn.center.y, 22f, AL.C(246, 252, 255, open), 3.5f, 0, true,
                    HudAlpha(accent, (hovered ? 0.45f : 0.18f) * open));
            }
            return clicked;
        }

        static Rect Raise(Rect r, float by) => new Rect(r.x, r.y + by, r.width, r.height);

        static Rect Grow(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f);

        void DrawPauseArt(Texture2D art, Rect area, float alpha) => DrawPauseArt(art, area, new Color(1f, 1f, 1f, alpha));

        void DrawPauseArt(Texture2D art, Rect area, Color tint)
        {
            Color previous = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(PauseScreenRect(area), art, ScaleMode.StretchToFill, true);
            GUI.color = previous;
        }

        Rect PauseScreenRect(Rect area) => new Rect(gx0 + area.x * gs, gy0 + area.y * gs, area.width * gs, area.height * gs);

        static void TintPauseRect(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void ExitGame()
        {
            PlayerPrefs.Save();
            if (UseTouchControls)
            {
                SetPaused(false);
                ResetRun();
                State = GState.Title;
                return;
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
