using UnityEngine;

namespace ArcLance
{
    internal enum FortressApproach { Core, North, South }

    /// <summary>
    /// Flow field toward the fortress interior. Built once from the static obstacle layout so enemies
    /// find the gates instead of grinding against walls.
    /// </summary>
    public static class Nav
    {
        const float Cell = 10f, Clear = 20f;
        const int NX = 128, NY = 72;

        static float[] dist, northDist, southDist;
        static bool[] blocked, flankBlocked;

        internal static Vector2 FiringPost(FortressApproach approach) => new Vector2(AL.CoreX,
            approach == FortressApproach.North ? AL.NorthWallY - 42f : AL.SouthWallY + AL.CurtainHeight + 42f);

        public static void Build(System.Predicate<Vector2> actorExcluded = null)
        {
            int n = NX * NY;
            blocked = new bool[n];
            flankBlocked = new bool[n];

            for (int j = 0; j < NY; j++)
                for (int i = 0; i < NX; i++)
                {
                    float cx = (i + 0.5f) * Cell, cy = (j + 0.5f) * Cell;
                    bool b = false;
                    for (int k = 0; k < AL.Boxes.Length && !b; k++)
                    {
                        Box r = AL.Boxes[k];
                        float px = Mathf.Clamp(cx, r.x, r.x + r.w), py = Mathf.Clamp(cy, r.y, r.y + r.h);
                        if (AL.Hyp(cx - px, cy - py) < Clear) b = true;
                    }
                    if (!b && actorExcluded != null) b = actorExcluded(new Vector2(cx, cy));
                    int index = j * NX + i;
                    blocked[index] = b;
                    flankBlocked[index] = b || (cx >= AL.FortressWestX && cx <= AL.FortressEastX &&
                        cy >= AL.NorthWallY && cy <= AL.SouthWallY + AL.CurtainHeight);
                }

            dist = BuildField(FortressApproach.Core);
            northDist = BuildField(FortressApproach.North);
            southDist = BuildField(FortressApproach.South);
        }

        static float[] BuildField(FortressApproach approach)
        {
            var field = new float[NX * NY];
            Vector2 post = FiringPost(approach);
            bool[] walls = approach == FortressApproach.Core ? blocked : flankBlocked;
            for (int j = 0; j < NY; j++)
                for (int i = 0; i < NX; i++)
                {
                    float x = (i + 0.5f) * Cell, y = (j + 0.5f) * Cell;
                    bool atGoal = approach == FortressApproach.Core ? AL.InCore(x, y)
                        : AL.Hyp(x - post.x, y - post.y) <= Cell;
                    int index = j * NX + i;
                    field[index] = !walls[index] && atGoal ? 0f : float.MaxValue;
                }

            // chamfer sweeps until converged
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < 200)
            {
                changed = false;
                for (int j = 0; j < NY; j++) for (int i = 0; i < NX; i++) changed |= Relax(field, walls, i, j);
                for (int j = NY - 1; j >= 0; j--) for (int i = NX - 1; i >= 0; i--) changed |= Relax(field, walls, i, j);
            }
            return field;
        }

        static bool Free(bool[] walls, int i, int j) => i >= 0 && j >= 0 && i < NX && j < NY && !walls[j * NX + i];

        static bool Relax(float[] field, bool[] walls, int i, int j)
        {
            int idx = j * NX + i;
            if (walls[idx]) return false;
            float best = field[idx];
            bool ch = false;
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    if (di == 0 && dj == 0) continue;
                    int ni = i + di, nj = j + dj;
                if (!Free(walls, ni, nj)) continue;
                    bool diag = di != 0 && dj != 0;
                if (diag && (!Free(walls, i + di, j) || !Free(walls, i, j + dj))) continue;
                float nd = field[nj * NX + ni];
                    if (nd == float.MaxValue) continue;
                    float c = nd + (diag ? 1.41421356f : 1f);
                    if (c < best) { best = c; ch = true; }
                }
            if (ch) field[idx] = best;
            return ch;
        }

        /// <summary>A random open, reachable spot at least minDist from the core (fallback when random tries fail).</summary>
        public static bool RandomSpot(float minDist, out float x, out float y)
        {
            x = 0f; y = 0f;
            int count = 0;
            for (int j = 0; j < NY; j++)
                for (int i = 0; i < NX; i++)
                {
                    int idx = j * NX + i;
                    if (blocked[idx] || dist[idx] == float.MaxValue) continue;
                    float cx = (i + 0.5f) * Cell, cy = (j + 0.5f) * Cell;
                    if (AL.Hyp(cx - AL.CoreX, cy - AL.CoreY) < minDist) continue;
                    count++;
                    if (Random.Range(0, count) == 0) { x = cx; y = cy; }   // reservoir sampling
                }
            return count > 0;
        }

        /// <summary>True if (x,y) sits on open floor from which the fortress can be reached.</summary>
        public static bool Reachable(float x, float y)
        {
            int i = Mathf.Clamp((int)(x / Cell), 0, NX - 1), j = Mathf.Clamp((int)(y / Cell), 0, NY - 1);
            return !blocked[j * NX + i] && dist[j * NX + i] < float.MaxValue;
        }

        /// <summary>Unit direction an enemy at (x,y) should travel to follow the shortest path to the fortress.</summary>
        public static bool Dir(float x, float y, out float dx, out float dy)
            => Dir(x, y, FortressApproach.Core, out dx, out dy);

        internal static bool Dir(float x, float y, FortressApproach approach, out float dx, out float dy)
        {
            float[] field = approach switch
            {
                FortressApproach.North => northDist,
                FortressApproach.South => southDist,
                _ => dist
            };
            dx = 0f; dy = 0f;
            if (field == null) return false;
            bool[] walls = approach == FortressApproach.Core ? blocked : flankBlocked;
            int ci = Mathf.Clamp((int)(x / Cell), 0, NX - 1), cj = Mathf.Clamp((int)(y / Cell), 0, NY - 1);
            float best = float.MaxValue;
            float bx = 0f, by = 0f;
            for (int j = cj - 2; j <= cj + 2; j++)
                for (int i = ci - 2; i <= ci + 2; i++)
                {
                    if (!Free(walls, i, j)) continue;
                    float d = field[j * NX + i];
                    if (d == float.MaxValue) continue;
                    float tx = (i + 0.5f) * Cell, ty = (j + 0.5f) * Cell;
                    float cost = d + AL.Hyp(tx - x, ty - y) / Cell;
                    if (cost < best) { best = cost; bx = tx; by = ty; }
                }
            if (best == float.MaxValue) return false;
            dx = bx - x; dy = by - y;
            float l = AL.Hyp(dx, dy);
            if (l < 0.5f) return false;
            dx /= l; dy /= l;
            return true;
        }
    }
}
