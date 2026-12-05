namespace BlackZone
{
    /// <summary>Fictional weapon roster. Primaries, secondaries and the unarmed placeholder.</summary>
    public static class WeaponCatalog
    {
        public static readonly WeaponStats[] Primaries =
        {
            new WeaponStats
            {
                id = "ar_k7", displayName = "AR-K7 Ranger", description = "Espingarda de assalto equilibrada",
                weaponClass = WeaponClass.AssaultRifle,
                damage = 26, roundsPerMinute = 650, automatic = true, magazineSize = 30, reserveAmmo = 150,
                reloadTime = 2.1f, range = 18, falloffStart = 12, minDamageMultiplier = 0.7f,
                baseSpread = 1.4f, spreadPerShot = 0.8f, maxSpread = 6.5f, spreadRecovery = 14f,
                movingSpreadMultiplier = 1.6f, mobility = 0.96f, noiseRadius = 22
            },
            new WeaponStats
            {
                id = "smg_vex9", displayName = "Vex-9", description = "Pistola-metralhadora compacta, ideal em interiores",
                weaponClass = WeaponClass.SMG,
                damage = 19, roundsPerMinute = 850, automatic = true, magazineSize = 30, reserveAmmo = 150,
                reloadTime = 1.8f, range = 12, falloffStart = 7, minDamageMultiplier = 0.6f,
                baseSpread = 2f, spreadPerShot = 0.6f, maxSpread = 8f, spreadRecovery = 18f,
                movingSpreadMultiplier = 1.2f, mobility = 1.04f, noiseRadius = 18
            },
            new WeaponStats
            {
                id = "sg_12", displayName = "SG-12 Breacher", description = "Caçadeira de bombeamento, devastadora a curta distância",
                weaponClass = WeaponClass.Shotgun,
                damage = 15, roundsPerMinute = 70, automatic = false, pellets = 8, magazineSize = 7, reserveAmmo = 35,
                reloadTime = 2.6f, range = 8, falloffStart = 3, minDamageMultiplier = 0.3f,
                baseSpread = 1f, spreadPerShot = 0f, maxSpread = 1f, spreadRecovery = 10f,
                movingSpreadMultiplier = 1.1f, pelletSpread = 8f, mobility = 1.0f, noiseRadius = 24
            },
            new WeaponStats
            {
                id = "dmr_7", displayName = "DMR-7 Warden", description = "Espingarda de precisão semiautomática",
                weaponClass = WeaponClass.Sniper,
                damage = 60, roundsPerMinute = 200, automatic = false, magazineSize = 15, reserveAmmo = 60,
                reloadTime = 2.5f, range = 24, falloffStart = 24, minDamageMultiplier = 1f,
                baseSpread = 0.3f, spreadPerShot = 2.5f, maxSpread = 7f, spreadRecovery = 9f,
                movingSpreadMultiplier = 6f, mobility = 0.92f, noiseRadius = 26
            },
            new WeaponStats
            {
                id = "mg_4", displayName = "MG-4 Bulwark", description = "Metralhadora ligeira de supressão",
                weaponClass = WeaponClass.LMG,
                damage = 23, roundsPerMinute = 700, automatic = true, magazineSize = 80, reserveAmmo = 160,
                reloadTime = 4.2f, range = 18, falloffStart = 12, minDamageMultiplier = 0.7f,
                baseSpread = 2f, spreadPerShot = 0.5f, maxSpread = 8f, spreadRecovery = 9f,
                movingSpreadMultiplier = 2.2f, mobility = 0.84f, noiseRadius = 24
            },
        };

        public static readonly WeaponStats[] Secondaries =
        {
            new WeaponStats
            {
                id = "p_17", displayName = "P-17", description = "Pistola de serviço, carregador de 15",
                weaponClass = WeaponClass.Pistol,
                damage = 28, roundsPerMinute = 320, automatic = false, magazineSize = 15, reserveAmmo = 60,
                reloadTime = 1.3f, range = 12, falloffStart = 7, minDamageMultiplier = 0.6f,
                baseSpread = 1.2f, spreadPerShot = 1.4f, maxSpread = 6f, spreadRecovery = 16f,
                movingSpreadMultiplier = 1.3f, mobility = 1.08f, noiseRadius = 16
            },
            new WeaponStats
            {
                id = "r_45", displayName = "R-45 Compact", description = "Pistola pesada, mais dano e menos balas",
                weaponClass = WeaponClass.Pistol,
                damage = 40, roundsPerMinute = 240, automatic = false, magazineSize = 8, reserveAmmo = 40,
                reloadTime = 1.4f, range = 12, falloffStart = 6, minDamageMultiplier = 0.6f,
                baseSpread = 1.4f, spreadPerShot = 2.2f, maxSpread = 7f, spreadRecovery = 14f,
                movingSpreadMultiplier = 1.35f, mobility = 1.08f, noiseRadius = 18
            },
            new WeaponStats
            {
                id = "taser_x2", displayName = "Taser X2", description = "Não letal: atordoa 4 s. Ideal para detenções",
                weaponClass = WeaponClass.Taser,
                damage = 0, stunSeconds = 4f, roundsPerMinute = 60, automatic = false, magazineSize = 1, reserveAmmo = 8,
                reloadTime = 1.6f, range = 6, falloffStart = 6, minDamageMultiplier = 1f,
                baseSpread = 1.5f, spreadPerShot = 0f, maxSpread = 1.5f, spreadRecovery = 10f,
                movingSpreadMultiplier = 1.5f, mobility = 1.1f, noiseRadius = 6
            },
        };

        /// <summary>Civilians carry this so every soldier always has a weapon object. Never fired.</summary>
        public static readonly WeaponStats Unarmed = new WeaponStats
        {
            id = "unarmed", displayName = "—", weaponClass = WeaponClass.Pistol, damage = 0,
            magazineSize = 1, reserveAmmo = 0, mobility = 1.0f, noiseRadius = 0
        };

        public static WeaponStats Primary(WeaponClass c)
        {
            foreach (var w in Primaries) if (w.weaponClass == c) return w;
            return Primaries[0];
        }

        /// <summary>Preferred engagement distance used by AI.</summary>
        public static float PreferredRange(WeaponClass c)
        {
            switch (c)
            {
                case WeaponClass.Shotgun: return 3.5f;
                case WeaponClass.Taser: return 4f;
                case WeaponClass.SMG: return 5.5f;
                case WeaponClass.Pistol: return 6f;
                case WeaponClass.LMG: return 9f;
                case WeaponClass.Sniper: return 12f;
                default: return 8f;
            }
        }
    }
}
