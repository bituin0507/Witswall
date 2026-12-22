using UnityEngine;

namespace ArcLance
{
    /// <summary>The title page, drawn in the same style as the pause menu.</summary>
    public sealed partial class Game
    {
        static readonly Rect TitlePagePanel = new Rect(200f, 74f, 880f, 582f);
        static readonly Rect StartButton = new Rect(470f, 540f, 340f, 56f);
        const float TitleShakeY = 626f;
        const float IconAspect = 200f / 236f;

        static Texture2D titlePanelArt, buttonArt, cardArt, stripArt, keyArt;
        Texture2D[] menuIcons;
        bool menuOpen;      // the title page, opened from the gear during a run (the run stays paused underneath)

        void OpenMenu()
        {
            SetPaused(true);
            if (!paused) return;
            menuOpen = true;
            Sfx.Play(Sfx.Spawn, 0.45f);
        }

        void CloseMenu()
        {
            menuOpen = false;
            SetPaused(false);
        }

        void ReadMenuInput()
        {
            Vector2 point = ScreenToArena(Input.mousePosition);
            mouse = new Vector2(Mathf.Clamp(point.x, 0f, AL.W), Mathf.Clamp(point.y, 0f, AL.H));
            bool clicked = Input.GetMouseButtonDown(0);
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space) || (clicked && StartButton.Contains(mouse)))
                CloseMenu();
            else if (Input.GetKeyDown(KeyCode.V)) CycleScreenShake();
        }

        void EnsureMenuArt()
        {
            EnsurePauseArt();
            if (titlePanelArt != null) return;
            Color cyan = AL.C(70, 214, 255), gold = AL.C(255, 190, 92);
            titlePanelArt = PaintPanel(TitlePagePanel.width, TitlePagePanel.height);
            buttonArt = PaintPlate(340f, 56f, ButtonPad, 14f, AL.C(22, 115, 152), AL.C(7, 44, 72), cyan, 2f, 0.5f);
            cardArt = PaintPlate(264f, 112f, 0f, 12f, AL.C(13, 42, 68, 0.96f), AL.C(5, 17, 33, 0.96f), AL.C(46, 112, 150), 1.4f, 0f);
            stripArt = PaintPlate(820f, 36f, 0f, 10f, AL.C(70, 42, 18, 0.92f), AL.C(38, 22, 14, 0.92f), gold, 1.4f, 0f);
            keyArt = PaintPlate(34f, 30f, 0f, 6f, AL.C(48, 82, 108), AL.C(16, 34, 54), AL.C(150, 214, 240), 1.4f, 0f);
        }

        /// <summary>A soft breathing value for prompts, between 0.65 and 1.</summary>
        float MenuPulse => 0.825f + 0.175f * Mathf.Sin(Time.unscaledTime * 4f);

        void DrawTitlePage()
        {
            EnsureMenuArt();
            DrawMenuFrame(titlePanelArt, TitlePagePanel);
            float cx = AL.W * 0.5f;
            DrawMenuTitle(146f, 76f);
            Label("D E F E N D   T H E   K E E P", cx, 201f, 15f, AL.C(132, 232, 255), 2f, 0, true, null);

            DrawPauseArt(stripArt, new Rect(cx - 410f, 224f, 820f, 36f), 1f);
            Label("DEFEND THE CASTLE  -  IF ANY ENEMY REACHES THE CORE CIRCLE, YOU LOSE", cx, 242f, 15f,
                AL.C(255, 214, 140), 2f, 0, true, null);

            if (UseTouchControls)
            {
                DrawControlCard(0, "MOVE", "DRAG THE STICK");
                DrawControlCard(1, "AIM & FIRE", "TOUCH THE ARENA");
                DrawControlCard(2, "DEPLOY", "FROM WAVE " + DeploymentWave, "TAP");
            }
            else
            {
                DrawControlCard(0, "MOVE", "OR ARROW KEYS", "W", "A", "S", "D");
                DrawControlCard(1, "AIM & FIRE", "AIM, HOLD TO FIRE", "MOUSE", "CLICK");
                DrawControlCard(2, "DEPLOY", "FROM WAVE " + DeploymentWave, "7", "SPACE");
            }

            DrawArsenal(cx);

            DrawMenuButton(StartButton, menuOpen ? "RESUME GAME" : "ENTER THE ARENA");
            string level = shakeLevel == 2 ? "FULL" : shakeLevel == 1 ? "LOW" : "OFF";
            string prompt = UseTouchControls ? "TAP  SCREEN SHAKE:  " + level
                : (menuOpen ? "ESC OR SPACE TO RESUME" : "CLICK OR SPACE TO START") + "      V  SCREEN SHAKE:  " + level;
            Label(prompt, cx, TitleShakeY, 13f, AL.C(150, 190, 220), 2f, 0, true, null);
        }

        void DrawMenuFrame(Texture2D art, Rect panel)
        {
            TintPauseRect(new Rect(0f, 0f, Screen.width, Screen.height), AL.C(2, 7, 17, menuOpen ? 0.74f : 0.35f));
            DrawPauseArt(art, Grow(panel, PanelPad), 1f);
            // a light that sweeps slowly along the top edge
            float sweep = Mathf.Repeat(Time.unscaledTime * 0.25f, 1f);
            float x = Mathf.Lerp(panel.x + 60f, panel.xMax - 150f, sweep);
            TintPauseRect(PauseScreenRect(new Rect(x, panel.y, 90f, 2f)),
                HudAlpha(Color.white, 0.55f * Mathf.Sin(sweep * Mathf.PI)));
        }

        void DrawMenuTitle(float y, float size) =>
            DrawBlazeText(titleText, new Vector2(AL.W * 0.5f, y), size, 8f, AL.C(255, 253, 232),
                AL.C(255, 208, 92), AL.C(222, 122, 38), AL.C(40, 16, 6), logoStyle);

        void DrawDivider(float cx, float y)
        {
            for (int step = 0; step < 10; step++)
            {
                Color c = HudAlpha(HudCyan, 0.75f - step * 0.07f);
                TintPauseRect(PauseScreenRect(new Rect(cx + step * 18f, y, 18f, 1.5f)), c);
                TintPauseRect(PauseScreenRect(new Rect(cx - (step + 1) * 18f, y, 18f, 1.5f)), c);
            }
        }

        void DrawControlCard(int column, string heading, string detail, params string[] keys)
        {
            var card = new Rect(228f + column * 280f, 276f, 264f, 112f);
            DrawPauseArt(cardArt, card, 1f);
            float cx = card.center.x;
            Label(heading, cx, card.y + 22f, 15f, AL.C(255, 214, 140), 3f, 0, true, null);

            const float gap = 6f;
            float total = -gap;
            foreach (string key in keys) total += KeyWidth(key) + gap;
            float x = cx - total * 0.5f;
            foreach (string key in keys)
            {
                var cap = new Rect(x, card.y + 42f, KeyWidth(key), 30f);
                DrawPauseArt(keyArt, cap, 1f);
                Label(key, cap.center.x, cap.center.y, 13f, AL.C(240, 252, 255), 0.5f, 0, true, null);
                x += cap.width + gap;
            }
            Label(detail, cx, card.y + (keys.Length > 0 ? 92f : 64f), keys.Length > 0 ? 11f : 15f,
                AL.C(165, 205, 232), 2f, 0, true, null);
        }

        static float KeyWidth(string key) => key.Length == 1 ? 34f : 20f + key.Length * 9f;

        void DrawArsenal(float cx)
        {
            if (menuIcons == null || menuIcons.Length != weapons.Length)
            {
                menuIcons = new Texture2D[weapons.Length];
                for (int i = 0; i < weapons.Length; i++)
                    menuIcons[i] = Resources.Load<Texture2D>("SkillIcons/" + SkillCardName(weapons[i].kind));
            }

            Label("ARSENAL", 236f, 408f, 13f, HudCyan, 3f, -1, true, null);
            Label("SPECIAL AMMO:  3 USES, 3s+ RELOAD EACH", 1044f, 408f, 11f, AL.C(150, 190, 220), 1.5f, 1, true, null);

            const float spacing = 132f, height = 66f;
            for (int i = 0; i < weapons.Length; i++)
            {
                float x = cx + (i - (weapons.Length - 1) * 0.5f) * spacing;
                if (menuIcons[i] != null)
                    DrawPauseArt(menuIcons[i], new Rect(x - height * IconAspect * 0.5f, 422f, height * IconAspect, height), 1f);
                string caption = UseTouchControls ? weapons[i].DisplayName
                    : KeyLabel(weapons[i].key) + "  " + weapons[i].DisplayName;
                Label(caption, x, 503f, 12f, AL.C(214, 236, 252), 1.2f, 0, true, null);
            }
        }

        void DrawMenuButton(Rect area, string caption)
        {
            bool hovered = !UseTouchControls && area.Contains(mouse);
            Rect drawn = Raise(area, hovered ? -2f : 0f);
            if (hovered) DrawPauseArt(pauseGlowArt, Grow(drawn, 16f), HudAlpha(HudCyan, 0.6f));
            else DrawPauseArt(pauseGlowArt, Grow(drawn, 14f), HudAlpha(HudCyan, 0.3f * MenuPulse));
            DrawPauseArt(buttonArt, Grow(drawn, ButtonPad), 1f);
            Label(caption, drawn.center.x, drawn.center.y, 21f, AL.C(246, 252, 255), 4f, 0, true, null);
        }
    }
}
