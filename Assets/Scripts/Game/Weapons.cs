using UnityEngine;

namespace ArcLance
{
    public enum WeaponKind
    {
        Lance,    // basic ricocheting bolt
        Pierce,   // fast, passes through every enemy it meets
        Nova,     // detonates on first contact, killing everything in a radius
        Fan,      // five-bolt spread
        Stasis,   // freezes enemies in a radius on contact
        Aegis     // restores the shield and blasts enemies away from the core
    }

    /// <summary>One ammo type. Edit these in the Game component's Inspector.</summary>
    [System.Serializable]
    public class WeaponDef
    {
        public string name = "LANCE";
        public WeaponKind kind = WeaponKind.Lance;
        public KeyCode key = KeyCode.Alpha1;
        [Range(0f, 360f)] public float hue = 190f;
        [Tooltip("Seconds before this ammo can be fired again. Every weapon except the basic Lance is forced to at least 3.")]
        public float cooldown = 0f;
        public float speed = 1500f;
        public float lifetime = 2.6f;
        [Tooltip("The bolt is spent on this many wall/obstacle hits (it reflects on all but the last).")]
        public int wallHits = 2;
        [Tooltip("Blast / freeze / knock-back radius in arena pixels (Nova, Stasis, Aegis).")]
        public float power = 150f;
        [Tooltip("Stored uses. Each use starts a reload of Cooldown seconds that restores one use. Ignored (unlimited) for the basic Lance.")]
        public int charges = 3;
        [Tooltip("Hit points taken from a leader per hit (regular enemies always die in one hit). Nova applies it to everything in its blast.")]
        public int damage = 1;

        public string DisplayName => (kind, name) switch
        {
            (WeaponKind.Lance, "LANCE") => "BALLISTA",
            (WeaponKind.Pierce, "PIERCE") => "CANNON",
            (WeaponKind.Nova, "NOVA") => "MORTAR",
            (WeaponKind.Fan, "FAN") => "FROST",
            (WeaponKind.Stasis, "STASIS") => "TESLA",
            (WeaponKind.Aegis, "AEGIS") => "BEACON",
            _ => name ?? string.Empty
        };

        /// <summary>Effective cooldown: non-basic ammo never goes below 3 seconds.</summary>
        public float Cooldown
        {
            get { return kind == WeaponKind.Lance ? Mathf.Max(0f, cooldown) : Mathf.Max(3f, cooldown); }
        }

        static WeaponDef W(string n, WeaponKind k, KeyCode key, float hue, float cd, float speed, float life, int hits, float power, int charges = 3, int damage = 1)
        {
            return new WeaponDef { name = n, kind = k, key = key, hue = hue, cooldown = cd, speed = speed, lifetime = life, wallHits = hits, power = power, charges = charges, damage = damage };
        }

        public static WeaponDef[] Defaults()
        {
            return new[]
            {
                W("LANCE",  WeaponKind.Lance,  KeyCode.Alpha1, 190f, 0f,   1500f, 2.6f, 2, 0f),
                W("PIERCE", WeaponKind.Pierce, KeyCode.U, 275f, 3.5f, 2200f, 1.4f, 1, 0f, 3, 2),
                W("NOVA",   WeaponKind.Nova,   KeyCode.I, 350f, 5f,   1100f, 2.0f, 1, 150f, 3, 3),
                W("FAN",    WeaponKind.Fan,    KeyCode.J, 135f, 4f,   1400f, 1.8f, 2, 0f),
                W("STASIS", WeaponKind.Stasis, KeyCode.K, 215f, 6f,   1300f, 2.2f, 1, 170f, 3, 0),
                W("AEGIS",  WeaponKind.Aegis,  KeyCode.L, 52f,  9f,   0f,    0f,   0, 300f, 3, 0)
            };
        }
    }
}
