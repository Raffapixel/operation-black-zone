using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Authoritative soldier simulation: movement, facing, health/armour, weapon, grenades.
    /// Driven only by <see cref="SoldierCommand"/> from its <see cref="ISoldierInput"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public sealed class Soldier : MonoBehaviour
    {
        public const float Radius = 0.35f;
        public const float BaseSpeed = 4.2f;
        public const float SneakThreshold = 0.55f;
        public const float FiringSpeedMultiplier = 0.75f;
        public const float MaxHealth = 100f;
        public const float SpawnArmor = 50f;
        public const int MaxGrenades = 2;
        public const float FootstepNoiseRadius = 7f;
        public const float TurnSpeed = 720f; // deg/s when turning toward the movement direction

        public static readonly List<Soldier> All = new List<Soldier>();
        public static Soldier Local { get; private set; }
        /// <summary>False before the match starts and after it ends: soldiers ignore input.</summary>
        public static bool SimulationEnabled;

        public static event Action<Soldier, DamageInfo> AnyDamaged;
        public static event Action<Soldier, DamageInfo> AnyKilled;
        public static event Action<Soldier> AnyRespawned;
        public static event Action<Soldier, Grenade> AnyGrenadeThrown;

        public event Action<DamageInfo> Damaged;

        public Team Team { get; private set; }
        public string Callsign { get; private set; }
        public bool IsLocalPlayer { get; private set; }
        public float Health { get; private set; }
        public float Armor { get; private set; }
        public bool IsAlive { get; private set; }
        public int Grenades { get; private set; }
        public Vector2 Facing { get; private set; } = Vector2.right;
        public Vector2 Velocity { get; private set; }
        public bool IsMoving => Velocity.sqrMagnitude > 0.04f;
        public bool IsSneaking { get; private set; }
        public float DeathTime { get; private set; }
        public WeaponController Weapon { get; private set; }
        public ISoldierInput Input { get; set; }
        public SoldierView View { get; set; }

        public Vector2 Position => rb != null ? rb.position : (Vector2)transform.position;
        public Vector2 MuzzlePosition => Position + Facing * 0.62f;

        Rigidbody2D rb;
        CircleCollider2D body;
        SoldierCommand command;
        float stepTimer;
        float grenadeCooldown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
            Local = null;
            SimulationEnabled = false;
            AnyDamaged = null;
            AnyKilled = null;
            AnyRespawned = null;
            AnyGrenadeThrown = null;
        }

        public void Init(Team team, string callsign, bool isLocal, WeaponStats weapon)
        {
            Team = team;
            Callsign = callsign;
            IsLocalPlayer = isLocal;
            if (isLocal) Local = this;
            gameObject.layer = GameLayers.Actor;

            rb = GetComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

            body = GetComponent<CircleCollider2D>();
            body.radius = Radius;

            Weapon = new WeaponController(this);
            Weapon.Equip(weapon);
            ResetVitals();
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }
        void OnDestroy() { if (Local == this) Local = null; }

        void Update()
        {
            if (Weapon == null) return; // not initialised
            float dt = Time.deltaTime;
            Velocity = GetVelocity();

            if (!IsAlive)
            {
                command = default;
                return;
            }

            command = SimulationEnabled && Input != null ? Input.GetCommand(this) : default;

            if (command.Aim.sqrMagnitude > 1e-4f)
                Facing = command.Aim.normalized;
            else if (command.Move.sqrMagnitude > 0.01f && !Weapon.FiredRecently)
                Facing = MathUtil.RotateTowards(Facing, command.Move, TurnSpeed * dt);

            Weapon.Tick(dt, IsMoving, command.Fire);
            if (command.Reload) Weapon.State.StartReload();

            grenadeCooldown -= dt;
            if (command.ThrowGrenade && Grenades > 0 && grenadeCooldown <= 0f)
                ThrowGrenade(command.GrenadeDistance);

            if (IsMoving && !IsSneaking)
            {
                stepTimer -= dt;
                if (stepTimer <= 0f)
                {
                    stepTimer = 0.36f;
                    NoiseSystem.Emit(Position, FootstepNoiseRadius, this, NoiseKind.Footstep);
                }
            }
            else
            {
                stepTimer = Mathf.Min(stepTimer, 0.12f);
            }
        }

        void FixedUpdate()
        {
            if (rb == null) return;
            if (!IsAlive)
            {
                SetVelocity(Vector2.zero);
                return;
            }

            Vector2 move = Vector2.ClampMagnitude(command.Move, 1f);
            float mag = move.magnitude;
            IsSneaking = mag > 0.05f && mag <= SneakThreshold;

            float speed = BaseSpeed * Weapon.Stats.mobility * (Weapon.FiredRecently ? FiringSpeedMultiplier : 1f);
            SetVelocity(mag < 0.05f ? Vector2.zero : move * speed);
        }

        public void TakeDamage(DamageInfo info)
        {
            if (!IsAlive || info.Amount <= 0f) return;
            if (info.Attacker != null && info.Attacker != this && info.Attacker.Team == Team) return; // no friendly fire

            float h = Health, a = Armor;
            DamageModel.Apply(ref h, ref a, info.Amount);
            Health = Mathf.Max(0f, h);
            Armor = Mathf.Max(0f, a);

            Damaged?.Invoke(info);
            AnyDamaged?.Invoke(this, info);

            if (Health <= 0f) Die(info);
        }

        void Die(DamageInfo info)
        {
            IsAlive = false;
            DeathTime = Time.time;
            body.enabled = false;
            SetVelocity(Vector2.zero);
            Velocity = Vector2.zero;
            AnyKilled?.Invoke(this, info);
        }

        public void Respawn(Vector2 position, Vector2 facing)
        {
            rb.position = position;
            transform.position = position;
            Facing = facing.sqrMagnitude > 0f ? facing.normalized : Vector2.right;
            ResetVitals();
            body.enabled = true;
            AnyRespawned?.Invoke(this);
        }

        public void EquipWeapon(WeaponStats stats) => Weapon.Equip(stats);

        void ResetVitals()
        {
            Health = MaxHealth;
            Armor = SpawnArmor;
            Grenades = MaxGrenades;
            IsAlive = true;
            stepTimer = 0f;
            grenadeCooldown = 0f;
            Weapon.State.Refill();
        }

        void ThrowGrenade(float distance)
        {
            Grenades--;
            grenadeCooldown = 0.8f;
            var g = Grenade.Spawn(this, Position, Facing, Mathf.Clamp(distance, 2f, 10f));
            AnyGrenadeThrown?.Invoke(this, g);
        }

        Vector2 GetVelocity()
        {
            if (rb == null) return Vector2.zero;
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
#else
            return rb.velocity;
#endif
        }

        void SetVelocity(Vector2 v)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = v;
#else
            rb.velocity = v;
#endif
        }
    }
}
