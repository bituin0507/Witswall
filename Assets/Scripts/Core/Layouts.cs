using UnityEngine;

namespace ArcLance
{
    /// <summary>
    /// The terrain shapes and colour themes cycled through, one per wave. Every shape sits on the open floor east of
    /// the castle, clear of the HUD. Walls either join into one piece or leave a passage at least 68 pixels wide.
    /// </summary>
    public static class Layouts
    {
        public const int Count = 16;
        public const int MaxBoxes = 28;

        public static readonly string[] Names =
        {
            "CLASSIC", "PILLARS", "CROSSFIRE", "TWIN RINGS", "SLALOM", "CHEVRONS", "SALTIRE", "BUNKERS",
            "SPIRAL", "LABYRINTH", "PINWHEEL", "DIAMOND", "ISLANDS", "ROOMS", "COMB", "DIAGONALS"
        };

        static readonly float[] Hues = { 217f, 285f, 150f, 22f, 335f, 52f, 175f, 250f };

        /// <summary>Wall hue for the given wave (1-based). Cycles through the themes, shifting each time round.</summary>
        public static float Hue(int wave)
        {
            int i = wave - 1;
            return Hues[i % Hues.Length] + 14f * (i / Hues.Length);
        }

        public static string Name(int wave) { return Names[(wave - 1) % Count]; }

        // ------------------------------------------------------------------ shapes

        const float CentreX = 820f, CentreY = 340f;      // middle of the open floor

        // One row per name above; each wall is x, y (its centre, relative to the floor's centre), width, height.
        static readonly float[][] Shapes =
        {
            // CLASSIC
            new float[] { 290, 115, 40, 150,  -290, 115, 40, 150,  290, -115, 40, 150,  -290, -115, 40, 150,  0, 0, 200, 40,  0, 165, 160, 40,  0, -165, 160, 40 },
            // PILLARS
            new float[] { 110, 160, 48, 48,  330, 160, 48, 48,  -110, 160, 48, 48,  -330, 160, 48, 48,  110, -160, 48, 48,  330, -160, 48, 48,  -110, -160, 48, 48,  -330, -160, 48, 48,  110, 0, 48, 48,  330, 0, 48, 48,  -110, 0, 48, 48,  -330, 0, 48, 48 },
            // CROSSFIRE
            new float[] { 0, 0, 220, 40,  0, 0, 40, 220,  300, 150, 56, 56,  -300, 150, 56, 56,  300, -150, 56, 56,  -300, -150, 56, 56 },
            // TWIN RINGS
            new float[] { -303, -105, 80, 40,  -323, -85, 40, 80,  -303, 105, 80, 40,  -323, 85, 40, 80,  -153, -105, 80, 40,  -133, -85, 40, 80,  -153, 105, 80, 40,  -133, 85, 40, 80,  153, -105, 80, 40,  133, -85, 40, 80,  153, 105, 80, 40,  133, 85, 40, 80,  303, -105, 80, 40,  323, -85, 40, 80,  303, 105, 80, 40,  323, 85, 40, 80,  0, 0, 48, 48 },
            // SLALOM
            new float[] { -300, -85, 40, 240,  -100, 85, 40, 240,  100, -85, 40, 240,  300, 85, 40, 240 },
            // CHEVRONS
            new float[] { -310, 0, 48, 48,  -205, 92, 48, 48,  -100, 184, 48, 48,  70, 0, 48, 48,  175, 92, 48, 48,  280, 184, 48, 48,  -205, -92, 48, 48,  -100, -184, 48, 48,  175, -92, 48, 48,  280, -184, 48, 48 },
            // SALTIRE
            new float[] { 0, 0, 56, 56,  125, 90, 48, 48,  250, 180, 48, 48,  -125, 90, 48, 48,  -250, 180, 48, 48,  125, -90, 48, 48,  250, -180, 48, 48,  -125, -90, 48, 48,  -250, -180, 48, 48 },
            // BUNKERS
            new float[] { -325, 0, 40, 180,  -300, -70, 90, 40,  -300, 70, 90, 40,  325, 0, 40, 180,  300, -70, 90, 40,  300, 70, 90, 40,  0, 150, 180, 40,  0, -150, 180, 40,  0, 0, 60, 60 },
            // SPIRAL
            new float[] { 0, -180, 440, 40,  200, 0, 40, 400,  0, 180, 440, 40,  -200, 80, 40, 240,  -65, -20, 310, 40,  70, 20, 40, 120 },
            // LABYRINTH
            new float[] { 280, -170, 200, 40,  175, -50, 230, 40,  280, 70, 200, 40,  175, 185, 230, 40,  -280, -170, 200, 40,  -175, -50, 230, 40,  -280, 70, 200, 40,  -175, 185, 230, 40,  0, -170, 160, 40,  0, 70, 160, 40 },
            // PINWHEEL
            new float[] { 120, -90, 160, 40,  180, -135, 40, 130,  90, 120, 40, 160,  135, 180, 130, 40,  -120, 90, 160, 40,  -180, 135, 40, 130,  -90, -120, 40, 160,  -135, -180, 130, 40,  320, 120, 48, 48,  -320, 120, 48, 48,  320, -120, 48, 48,  -320, -120, 48, 48 },
            // DIAMOND
            new float[] { 0, 180, 56, 56,  0, -180, 56, 56,  170, 90, 56, 56,  -170, 90, 56, 56,  170, -90, 56, 56,  -170, -90, 56, 56,  340, 0, 56, 56,  -340, 0, 56, 56,  0, 0, 130, 48 },
            // ISLANDS
            new float[] { 275, 170, 150, 40,  330, 125, 40, 130,  -275, 170, 150, 40,  -330, 125, 40, 130,  275, -170, 150, 40,  330, -125, 40, 130,  -275, -170, 150, 40,  -330, -125, 40, 130,  0, -30, 180, 40,  0, 20, 40, 140 },
            // ROOMS
            new float[] { -220, -120, 240, 40,  -220, 120, 240, 40,  -320, 0, 40, 280,  -120, -95, 40, 90,  -120, 95, 40, 90,  220, -120, 240, 40,  220, 120, 240, 40,  320, 0, 40, 280,  120, -95, 40, 90,  120, 95, 40, 90,  0, 150, 48, 48,  0, -150, 48, 48 },
            // COMB
            new float[] { 0, -185, 640, 40,  100, -115, 40, 180,  300, -115, 40, 180,  -100, -115, 40, 180,  -300, -115, 40, 180,  200, 130, 48, 48,  -200, 130, 48, 48,  0, 130, 48, 48 },
            // DIAGONALS
            new float[] { -320, -180, 100, 40,  -250, -60, 100, 40,  -180, 60, 100, 40,  -110, 180, 100, 40,  320, -180, 100, 40,  250, -60, 100, 40,  180, 60, 100, 40,  110, 180, 100, 40,  0, -90, 56, 56 },
        };

        // ------------------------------------------------------------------ public API

        /// <summary>Obstacle footprints for a wave. Each later pass through the list is mirrored.</summary>
        public static Box[] Get(int wave)
        {
            int i = wave - 1;
            float[] shape = Shapes[i % Count];
            int pass = i / Count % 4;
            float flipX = (pass & 1) != 0 ? -1f : 1f, flipY = (pass & 2) != 0 ? -1f : 1f;

            var boxes = new Box[shape.Length / 4];
            for (int b = 0; b < boxes.Length; b++)
            {
                float w = shape[b * 4 + 2], h = shape[b * 4 + 3];
                boxes[b] = new Box(CentreX + shape[b * 4] * flipX - w * 0.5f, CentreY + shape[b * 4 + 1] * flipY - h * 0.5f, w, h);
            }
            return boxes;
        }
    }
}
