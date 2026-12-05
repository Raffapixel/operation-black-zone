using System;

namespace BlackZone
{
    /// <summary>
    /// Runtime state of one weapon: magazine, reserve, fire cooldown, reload timer and bloom.
    /// Pure C#: deterministic given the same inputs, usable by a dedicated server for validation.
    /// </summary>
    public sealed class WeaponState
    {
        public WeaponStats Stats { get; }
        public int Ammo { get; private set; }
        public int Reserve { get; private set; }
        public float CurrentSpread { get; private set; }
        public bool IsReloading => reloadTimer > 0f;
        public float ReloadProgress => IsReloading ? 1f - reloadTimer / Stats.reloadTime : 0f;
        public bool IsEmpty => Ammo <= 0 && Reserve <= 0;

        public event Action ReloadStarted;
        public event Action ReloadFinished;

        float cooldown;
        float reloadTimer;
        bool triggerWasHeld;

        public WeaponState(WeaponStats stats)
        {
            Stats = stats ?? throw new ArgumentNullException(nameof(stats));
            Refill();
        }

        public void Refill()
        {
            Ammo = Stats.magazineSize;
            Reserve = Stats.reserveAmmo;
            CurrentSpread = Stats.baseSpread;
            cooldown = 0f;
            reloadTimer = 0f;
            triggerWasHeld = false;
        }

        public void Tick(float dt)
        {
            if (cooldown > 0f) cooldown -= dt;

            if (reloadTimer > 0f)
            {
                reloadTimer -= dt;
                if (reloadTimer <= 0f)
                {
                    reloadTimer = 0f;
                    int take = Math.Min(Stats.magazineSize - Ammo, Reserve);
                    Ammo += take;
                    Reserve -= take;
                    ReloadFinished?.Invoke();
                }
            }
            else if (Ammo <= 0 && Reserve > 0 && cooldown <= 0f)
            {
                StartReload(); // auto-reload on empty magazine
            }

            CurrentSpread = Math.Max(Stats.baseSpread, CurrentSpread - Stats.spreadRecovery * dt);
        }

        public bool StartReload()
        {
            if (IsReloading || Ammo >= Stats.magazineSize || Reserve <= 0) return false;
            reloadTimer = Stats.reloadTime;
            ReloadStarted?.Invoke();
            return true;
        }

        /// <summary>
        /// Attempts to fire. Semi-automatic weapons need the trigger released between shots.
        /// </summary>
        /// <param name="spreadDegrees">Half-angle of the random cone for this shot.</param>
        public bool TryFire(bool triggerHeld, bool moving, out float spreadDegrees)
        {
            spreadDegrees = 0f;
            bool pull = triggerHeld && (Stats.automatic || !triggerWasHeld);
            triggerWasHeld = triggerHeld;

            if (!pull || IsReloading || cooldown > 0f) return false;
            if (Ammo <= 0)
            {
                StartReload();
                return false;
            }

            Ammo--;
            // Keep a small carry-over so the real fire rate is close to RPM at any frame rate,
            // but never bank time while idle.
            cooldown = Math.Max(cooldown, -0.02f) + Stats.FireInterval;

            spreadDegrees = CurrentSpread * (moving ? Stats.movingSpreadMultiplier : 1f);
            CurrentSpread = Math.Min(Stats.maxSpread, CurrentSpread + Stats.spreadPerShot);
            return true;
        }
    }

    /// <summary>Armour absorbs a share of incoming damage until depleted (GDD 5.1).</summary>
    public static class DamageModel
    {
        public const float ArmorAbsorption = 0.6f;

        /// <returns>Damage dealt to health.</returns>
        public static float Apply(ref float health, ref float armor, float damage)
        {
            if (damage <= 0f) return 0f;
            float absorbed = Math.Min(armor, damage * ArmorAbsorption);
            armor -= absorbed;
            float toHealth = damage - absorbed;
            health -= toHealth;
            return toHealth;
        }
    }
}
