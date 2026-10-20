using UnityEngine;

namespace ArcLance
{
    /// <summary>A first-aid kit that sometimes drops after a kill. Touch it to gain a life; it expires if ignored.</summary>
    public sealed class MedKit : MonoBehaviour
    {
        public const float Radius = 15f;

        public float x, y, life, maxLife, born;
        Immediate gfx;

        public void Init(float px, float py, float lifetime, float now)
        {
            x = px; y = py; life = maxLife = lifetime; born = now;
            gfx = new Immediate(transform, 108);
            name = "First Aid Kit";
            transform.localPosition = AL.P(x, y);
        }

        public void Draw(Game g)
        {
            transform.localPosition = AL.P(x, y);
            gfx.Origin = transform.localPosition;
            gfx.Begin();

            // blink faster as it is about to vanish
            bool blinkOff = life < 3.5f && Mathf.FloorToInt(g.Now * (life < 1.5f ? 14f : 7f)) % 2 == 0;
            if (!blinkOff)
            {
                float age = g.Now - born;
                float appear = AL.EaseOut(Mathf.Clamp01(age / 0.35f));
                float bob = Mathf.Sin(g.Now * 3.5f) * 2f;
                float pulse = 0.5f + 0.5f * Mathf.Sin(g.Now * 4f);
                Color green = AL.C(70, 255, 150);

                // arrival beam
                if (age < 0.6f)
                    gfx.Spr(Gfx.GradV, true, x, y + 10f, 30f * (1f - age / 0.6f) + 6f, 200f, 0f, AL.C(90, 255, 160, 0.7f * (1f - age / 0.6f)));

                gfx.Glow(x, y + bob, (34f + 8f * pulse) * appear, new Color(green.r, green.g, green.b, 0.28f));
                gfx.Circle(x, y + bob, (Radius + 7f + 3f * pulse) * appear, 1.5f, new Color(green.r, green.g, green.b, 0.55f), true);

                // white case with a red cross
                float s = Radius * 2f * appear;
                gfx.Spr(Gfx.Square, false, x, y + bob, s, s * 0.82f, 0f, AL.C(240, 248, 250));
                gfx.Spr(Gfx.Square, false, x, y + bob, s * 0.62f, s * 0.2f, 0f, AL.C(230, 40, 60));
                gfx.Spr(Gfx.Square, false, x, y + bob, s * 0.2f, s * 0.62f, 0f, AL.C(230, 40, 60));
                gfx.Spr(Gfx.Square, false, x, y + bob + s * 0.5f, s * 0.36f, s * 0.12f, 0f, AL.C(170, 180, 190));   // handle
            }
            gfx.End();
        }
    }
}
