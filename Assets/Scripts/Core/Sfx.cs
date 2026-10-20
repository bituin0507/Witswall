using UnityEngine;

namespace ArcLance
{
    /// <summary>Tiny offline synth: renders the original WebAudio blips into AudioClips at start-up.</summary>
    public static class Sfx
    {
        public static AudioClip Charge, Fire, Wall, Kill, Hurt, Spawn;
        static AudioSource src;

        struct Layer
        {
            public int type;          // 0 sine, 1 square, 2 saw, 3 triangle, 4 filtered noise
            public float f0, f1, dur, vol;
            public bool ramp;
        }

        static Layer Osc(int type, float f0, float f1, float dur, float vol, bool ramp = false)
        {
            return new Layer { type = type, f0 = f0, f1 = f1, dur = dur, vol = vol, ramp = ramp };
        }

        static Layer Noise(float dur, float vol, float cutoff)
        {
            return new Layer { type = 4, f0 = cutoff, f1 = cutoff, dur = dur, vol = vol };
        }

        public static void Init(AudioSource source)
        {
            src = source;
            if (Charge != null) return;
            Charge = Mix("charge", Osc(0, 220f, 1700f, AL.Wind, 0.09f, true), Osc(2, 110f, 900f, AL.Wind, 0.035f, true));
            Fire = Mix("fire", Osc(1, 1000f, 70f, 0.25f, 0.06f), Osc(2, 400f, 60f, 0.2f, 0.05f), Noise(0.18f, 0.12f, 6000f));
            Wall = Mix("wall", Noise(0.16f, 0.12f, 3500f), Osc(3, 260f, 50f, 0.16f, 0.1f));
            Kill = Mix("kill", Osc(2, 320f, 30f, 0.5f, 0.14f), Osc(0, 1300f, 300f, 0.22f, 0.06f), Noise(0.45f, 0.2f, 2600f));
            Hurt = Mix("hurt", Osc(1, 140f, 40f, 0.32f, 0.12f), Noise(0.2f, 0.1f, 1200f));
            Spawn = Mix("spawn", Osc(0, 300f, 900f, 0.3f, 0.025f));
        }

        public static void Play(AudioClip c, float volume = 1f)
        {
            if (src != null && c != null) src.PlayOneShot(c, volume);
        }

        static AudioClip Mix(string name, params Layer[] layers)
        {
            const int SR = 44100;
            float maxDur = 0f;
            for (int i = 0; i < layers.Length; i++) maxDur = Mathf.Max(maxDur, layers[i].dur);
            int n = Mathf.CeilToInt((maxDur + 0.03f) * SR);
            var data = new float[n];

            for (int li = 0; li < layers.Length; li++)
            {
                Layer l = layers[li];
                int len = Mathf.Min(n, Mathf.CeilToInt(l.dur * SR));
                if (l.type == 4)
                {
                    float k = 1f - Mathf.Exp(-AL.TAU * l.f0 / SR);
                    float lp = 0f;
                    for (int i = 0; i < len; i++)
                    {
                        float w = (Random.value * 2f - 1f) * (1f - (float)i / len);
                        lp += k * (w - lp);
                        data[i] += lp * l.vol;
                    }
                    continue;
                }

                double phase = 0.0;
                for (int i = 0; i < len; i++)
                {
                    float frac = (float)i / len;
                    float f = l.f0 * Mathf.Pow(l.f1 / l.f0, frac);
                    phase += AL.TAU * f / SR;
                    float cyc = (float)(phase / AL.TAU);
                    cyc -= Mathf.Floor(cyc);
                    float s;
                    switch (l.type)
                    {
                        case 1: s = cyc < 0.5f ? 1f : -1f; break;
                        case 2: s = cyc * 2f - 1f; break;
                        case 3: s = 4f * Mathf.Abs(cyc - 0.5f) - 1f; break;
                        default: s = Mathf.Sin(cyc * AL.TAU); break;
                    }
                    float env;
                    if (l.ramp)
                    {
                        env = frac < 0.9f
                            ? 0.0001f * Mathf.Pow(l.vol / 0.0001f, frac / 0.9f)
                            : l.vol * Mathf.Pow(0.0001f / l.vol, (frac - 0.9f) / 0.1f);
                    }
                    else env = l.vol * Mathf.Pow(0.0001f / l.vol, frac);
                    data[i] += s * env;
                }
            }
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, SR, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.HideAndDontSave;
            return clip;
        }
    }
}
