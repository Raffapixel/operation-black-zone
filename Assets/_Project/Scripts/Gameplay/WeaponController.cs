using System;
using UnityEngine;

namespace BlackZone
{
    public enum ImpactKind { None, Wall, Cover, Body }

    public struct ShotInfo
    {
        public Soldier Shooter;
        public Vector2 From;
        public Vector2 To;
        public ImpactKind Impact;
        public bool FirstPellet; // one muzzle flash/sound per trigger pull, not per pellet
    }

    /// <summary>
    /// Hitscan shooting with spread, damage falloff and the low-cover rule (GDD 5.2).
    /// Plain class owned by <see cref="Soldier"/>.
    /// </summary>
    public sealed class WeaponController
    {
        /// <summary>A shooter this close to low cover shoots over it.</summary>
        public const float CoverPeekDistance = 1.2f;

        public static event Action<ShotInfo> ShotFired;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { ShotFired = null; filterReady = false; }

        public WeaponState State { get; private set; }
        public WeaponStats Stats => State.Stats;
        public float LastShotTime { get; private set; } = -10f;
        public bool FiredRecently => Time.time - LastShotTime < 0.35f;

        readonly Soldier owner;
        static readonly RaycastHit2D[] hitBuffer = new RaycastHit2D[24];
        static ContactFilter2D shotFilter;
        static bool filterReady;

        public WeaponController(Soldier owner, WeaponStats stats)
        {
            this.owner = owner;
            Equip(stats);
        }

        public void Equip(WeaponStats stats)
        {
            if (State != null) State.ReloadStarted -= OnReloadStarted;
            State = new WeaponState(stats);
            State.ReloadStarted += OnReloadStarted;
        }

        void OnReloadStarted()
        {
            if (owner.Armed) NoiseSystem.Emit(owner.Position, 5f, owner, NoiseKind.Reload);
        }

        public void Tick(float dt, bool moving, bool trigger)
        {
            State.Tick(dt);
            if (!State.TryFire(trigger, moving, out float spread)) return;

            LastShotTime = Time.time;
            Vector2 origin = owner.Position; // cast from the body centre so a muzzle poking through a wall can't shoot through it
            int pellets = Mathf.Max(1, Stats.pellets);
            for (int p = 0; p < pellets; p++)
            {
                float angle = MathUtil.Triangular() * spread;
                if (pellets > 1) angle += UnityEngine.Random.Range(-Stats.pelletSpread, Stats.pelletSpread);
                Trace(origin, MathUtil.Rotate(owner.Facing, angle), p == 0);
            }
            NoiseSystem.Emit(origin, Stats.noiseRadius, owner, NoiseKind.Gunshot);
        }

        void Trace(Vector2 origin, Vector2 dir, bool firstPellet)
        {
            if (!filterReady)
            {
                shotFilter = new ContactFilter2D();
                shotFilter.SetLayerMask(GameLayers.ShotMask);
                shotFilter.useTriggers = false;
                filterReady = true;
            }

            int n = Physics2D.Raycast(origin, dir, shotFilter, hitBuffer, Stats.range);
            SortByDistance(n);

            Vector2 end = origin + dir * Stats.range;
            ImpactKind impact = ImpactKind.None;
            Soldier victim = null;

            for (int i = 0; i < n; i++)
            {
                RaycastHit2D h = hitBuffer[i];
                Collider2D c = h.collider;
                if (c == null) continue;
                int layer = c.gameObject.layer;

                if (layer == GameLayers.Actor)
                {
                    var s = c.GetComponent<Soldier>();
                    if (s == null || s == owner || !s.IsAlive || s.Team == owner.Team) continue; // bullets pass allies
                    victim = s;
                    end = h.point;
                    impact = ImpactKind.Body;
                    break;
                }
                if (layer == GameLayers.Cover)
                {
                    if (h.distance < CoverPeekDistance) continue; // shooter is hugging this cover
                    end = h.point;
                    impact = ImpactKind.Cover;
                    break;
                }
                end = h.point;
                impact = ImpactKind.Wall;
                break;
            }

            if (victim != null && Stats.IsNonLethal)
            {
                victim.Stun(Stats.stunSeconds);
            }
            else if (victim != null)
            {
                victim.TakeDamage(new DamageInfo
                {
                    Attacker = owner,
                    Amount = Stats.DamageAt(Vector2.Distance(origin, end)),
                    Origin = origin,
                    Source = Stats.displayName,
                });
            }

            Vector2 from = Vector2.Distance(origin, end) > 0.65f ? owner.MuzzlePosition : origin;
            ShotFired?.Invoke(new ShotInfo { Shooter = owner, From = from, To = end, Impact = impact, FirstPellet = firstPellet });
        }

        static void SortByDistance(int n)
        {
            for (int i = 1; i < n; i++)
            {
                var key = hitBuffer[i];
                int j = i - 1;
                while (j >= 0 && hitBuffer[j].distance > key.distance)
                {
                    hitBuffer[j + 1] = hitBuffer[j];
                    j--;
                }
                hitBuffer[j + 1] = key;
            }
        }
    }
}
