using System;

namespace BlackZone
{
    public enum WeaponClass { AssaultRifle, SMG, Shotgun, Sniper, LMG, Pistol, Taser }

    /// <summary>
    /// Pure data for one weapon. Plain serializable class (no UnityEngine types) so the same
    /// table can be loaded by a headless server and validated there.
    /// </summary>
    [Serializable]
    public class WeaponStats
    {
        public string id = "ar_k7";
        public string displayName = "AR-K7 Ranger";
        public string description = "";
        public WeaponClass weaponClass = WeaponClass.AssaultRifle;

        public float damage = 24f;
        public float roundsPerMinute = 600f;
        public bool automatic = true;
        public int pellets = 1;

        public int magazineSize = 30;
        public int reserveAmmo = 120;
        public float reloadTime = 2.1f;

        public float range = 16f;
        public float falloffStart = 10f;
        public float minDamageMultiplier = 0.65f;

        // Spread in degrees (half-angle). Bloom grows per shot and recovers over time: the
        // top-down equivalent of recoil.
        public float baseSpread = 1.5f;
        public float spreadPerShot = 0.9f;
        public float maxSpread = 7f;
        public float spreadRecovery = 14f;
        public float movingSpreadMultiplier = 1.7f;
        public float pelletSpread = 0f; // extra fixed cone for shotguns

        public float mobility = 0.95f;    // multiplier on base move speed
        public float noiseRadius = 22f;   // how far the shot is heard (metres)

        /// <summary>Non-lethal: seconds of stun applied on hit (taser). Damage is ignored when > 0.</summary>
        public float stunSeconds = 0f;

        public bool IsNonLethal => stunSeconds > 0f;
        public float FireInterval => 60f / Math.Max(1f, roundsPerMinute);

        public float DamageAt(float distance)
        {
            if (distance <= falloffStart) return damage;
            float t = (distance - falloffStart) / Math.Max(0.01f, range - falloffStart);
            t = Math.Min(1f, Math.Max(0f, t));
            return damage * (1f - t * (1f - minDamageMultiplier));
        }

        public WeaponStats Clone() => (WeaponStats)MemberwiseClone();
    }
}
