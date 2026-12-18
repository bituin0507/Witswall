using UnityEngine;

namespace ArcLance
{
    /// <summary>Imported arena, character, weapon rack and castle sprites.</summary>
    public sealed class RampartArt : ScriptableObject
    {
        [SerializeField] Sprite ballista, cannon, mortar, frost, tesla, beacon;
        [SerializeField] Sprite lionBanner, rampartFlag;
        [SerializeField] Sprite background;
        [SerializeField] Texture2D pauseIcon;
        [SerializeField] Sprite defensiveOrb, alliedDefensiveOrb, alliedMineCore, alliedArcaneCrystal, alliedRuneBeacon;
        [SerializeField] Sprite siegeGun, rocketLauncher, flameTurret, arcTower, mortarLauncher, beamEmitter, frostTurret, spikeLauncher;

        public Sprite Background => background;
        internal Texture2D PauseIcon => pauseIcon;
        public Sprite LionBanner => lionBanner;
        public Sprite RampartFlag => rampartFlag;
        public Sprite PlayerBody => alliedDefensiveOrb != null ? alliedDefensiveOrb : defensiveOrb;
        internal Sprite AegisBeacon => alliedRuneBeacon;

        internal Sprite EnemyBody(EnemyArsenal arsenal) => arsenal switch
        {
            EnemyArsenal.SiegeGun => siegeGun,
            EnemyArsenal.RocketLauncher => rocketLauncher,
            EnemyArsenal.FlameTurret => flameTurret,
            EnemyArsenal.ArcTower => arcTower,
            EnemyArsenal.MortarLauncher => mortarLauncher,
            EnemyArsenal.BeamEmitter => beamEmitter,
            EnemyArsenal.FrostTurret => frostTurret,
            EnemyArsenal.SpikeLauncher => spikeLauncher,
            _ => null
        };

        internal Sprite PlayerProjectile(WeaponKind kind) => kind switch
        {
            WeaponKind.Pierce => alliedArcaneCrystal,
            WeaponKind.Nova => alliedMineCore,
            _ => null
        };

        public Sprite WeaponIcon(WeaponKind kind) => kind switch
        {
            WeaponKind.Lance => alliedDefensiveOrb != null ? alliedDefensiveOrb : ballista,
            WeaponKind.Pierce => alliedArcaneCrystal != null ? alliedArcaneCrystal : cannon,
            WeaponKind.Nova => alliedMineCore != null ? alliedMineCore : mortar,
            WeaponKind.Fan => frost,
            WeaponKind.Stasis => tesla,
            WeaponKind.Aegis => alliedRuneBeacon != null ? alliedRuneBeacon : beacon,
            _ => null
        };
    }
}
