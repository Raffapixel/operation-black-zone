using UnityEngine;

namespace BlackZone
{
    /// <summary>Default fictional weapon roster (GDD section 5.3).</summary>
    public static class WeaponCatalog
    {
        public static readonly WeaponStats[] All =
        {
            new WeaponStats
            {
                id = "ar_k7", displayName = "AR-K7 Ranger", weaponClass = WeaponClass.AssaultRifle,
                damage = 24, roundsPerMinute = 600, automatic = true, magazineSize = 30, reserveAmmo = 120,
                reloadTime = 2.1f, range = 16, falloffStart = 10, minDamageMultiplier = 0.65f,
                baseSpread = 1.5f, spreadPerShot = 0.9f, maxSpread = 7f, spreadRecovery = 14f,
                movingSpreadMultiplier = 1.7f, mobility = 0.95f, noiseRadius = 22
            },
            new WeaponStats
            {
                id = "smg_vex9", displayName = "Vex-9", weaponClass = WeaponClass.SMG,
                damage = 17, roundsPerMinute = 900, automatic = true, magazineSize = 32, reserveAmmo = 128,
                reloadTime = 1.8f, range = 11, falloffStart = 6, minDamageMultiplier = 0.55f,
                baseSpread = 2.5f, spreadPerShot = 0.7f, maxSpread = 9f, spreadRecovery = 18f,
                movingSpreadMultiplier = 1.2f, mobility = 1.05f, noiseRadius = 18
            },
            new WeaponStats
            {
                id = "sg_12", displayName = "SG-12 Breacher", weaponClass = WeaponClass.Shotgun,
                damage = 14, roundsPerMinute = 75, automatic = false, pellets = 8, magazineSize = 6, reserveAmmo = 30,
                reloadTime = 2.6f, range = 7, falloffStart = 3, minDamageMultiplier = 0.3f,
                baseSpread = 1f, spreadPerShot = 0f, maxSpread = 1f, spreadRecovery = 10f,
                movingSpreadMultiplier = 1.1f, pelletSpread = 9f, mobility = 1.0f, noiseRadius = 24
            },
            new WeaponStats
            {
                id = "lr_50", displayName = "LR-50 Warden", weaponClass = WeaponClass.Sniper,
                damage = 95, roundsPerMinute = 45, automatic = false, magazineSize = 5, reserveAmmo = 20,
                reloadTime = 2.8f, range = 26, falloffStart = 26, minDamageMultiplier = 1f,
                baseSpread = 0.2f, spreadPerShot = 6f, maxSpread = 8f, spreadRecovery = 7f,
                movingSpreadMultiplier = 30f, mobility = 0.85f, noiseRadius = 28
            },
            new WeaponStats
            {
                id = "mg_4", displayName = "MG-4 Bulwark", weaponClass = WeaponClass.LMG,
                damage = 22, roundsPerMinute = 700, automatic = true, magazineSize = 80, reserveAmmo = 160,
                reloadTime = 4.2f, range = 18, falloffStart = 12, minDamageMultiplier = 0.7f,
                baseSpread = 2f, spreadPerShot = 0.5f, maxSpread = 8f, spreadRecovery = 9f,
                movingSpreadMultiplier = 2.2f, mobility = 0.82f, noiseRadius = 24
            },
            new WeaponStats
            {
                id = "p_17", displayName = "P-17", weaponClass = WeaponClass.Pistol,
                damage = 30, roundsPerMinute = 300, automatic = false, magazineSize = 12, reserveAmmo = 60,
                reloadTime = 1.3f, range = 12, falloffStart = 7, minDamageMultiplier = 0.6f,
                baseSpread = 1.2f, spreadPerShot = 1.5f, maxSpread = 6f, spreadRecovery = 16f,
                movingSpreadMultiplier = 1.3f, mobility = 1.1f, noiseRadius = 16
            },
        };

        public static WeaponStats Get(WeaponClass c)
        {
            foreach (var w in All) if (w.weaponClass == c) return w;
            return All[0];
        }

        /// <summary>Preferred engagement distance used by bots.</summary>
        public static float PreferredRange(WeaponClass c)
        {
            switch (c)
            {
                case WeaponClass.Shotgun: return 3.5f;
                case WeaponClass.SMG: return 6.5f;
                case WeaponClass.Pistol: return 7f;
                case WeaponClass.LMG: return 11f;
                case WeaponClass.Sniper: return 15f;
                default: return 9.5f;
            }
        }
    }
}
