using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Authoritative simulation of one person (officer, suspect or civilian): movement, facing,
    /// health/armour, weapons, tactical devices, compliance status, stun, interactions.
    /// Driven only by <see cref="SoldierCommand"/> from its <see cref="ISoldierInput"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public sealed class Soldier : MonoBehaviour
    {
        public const float Radius = 0.35f;
        public const float BaseSpeed = 3.8f;
        public const float SneakThreshold = 0.55f;
        public const float FiringSpeedMultiplier = 0.75f;
        public const float MaxHealth = 100f;
        public const float FootstepNoiseRadius = 6f;
        public const float TurnSpeed = 720f;
        const float ShoutCooldown = 1f;
        const float KickCooldown = 0.8f;

        public static readonly List<Soldier> All = new List<Soldier>();
        public static Soldier Local { get; private set; }
        /// <summary>False before the mission starts and after it ends: everyone ignores input.</summary>
        public static bool SimulationEnabled;

        public static event Action<Soldier, DamageInfo> AnyDamaged;
        public static event Action<Soldier, DamageInfo> AnyKilled;
        public static event Action<Soldier, Grenade> AnyGrenadeThrown;
        /// <summary>person, new status, officer responsible (may be null).</summary>
        public static event Action<Soldier, SoldierStatus, Soldier> AnyStatusChanged;
        /// <summary>person, seconds.</summary>
        public static event Action<Soldier, float> AnyStunned;

        public event Action<DamageInfo> Damaged;

        public Team Team { get; private set; }
        public string Callsign { get; private set; }
        public bool IsLocalPlayer { get; private set; }
        public Appearance Look { get; private set; }
        public OperatorDefinition Operator { get; private set; }

        public float Health { get; private set; }
        public float Armor { get; private set; }
        public float MaxArmor { get; private set; }
        public bool IsAlive { get; private set; }
        public float DeathTime { get; private set; }
        public SoldierStatus StatusAtDeath { get; private set; }
        public bool ArmedAtDeath { get; private set; }
        public float LastDamagedTime { get; private set; } = -99f;

        public SoldierStatus Status { get; private set; } = SoldierStatus.Active;
        public bool Armed { get; private set; }
        public float StunTimeLeft { get; private set; }
        public bool IsStunned => StunTimeLeft > 0f;

        public WeaponController Primary { get; private set; }
        public WeaponController Secondary { get; private set; }
        public WeaponController Weapon { get; private set; }
        public TacticalType Tactical { get; private set; }
        public int Grenades { get; private set; }

        public float SpeedMultiplier { get; private set; } = 1f;
        public float VisionMultiplier { get; private set; } = 1f;
        public float ComplianceBonus { get; private set; }

        public Vector2 Facing { get; private set; } = Vector2.right;
        public Vector2 Velocity { get; private set; }
        public bool IsMoving => Velocity.sqrMagnitude > 0.04f;
        public bool IsSneaking { get; private set; }

        /// <summary>0..1 progress of a held interaction (restraining).</summary>
        public float InteractProgress { get; private set; }
        public ISoldierInput Input { get; set; }
        public SoldierView View { get; set; }

        public Vector2 Position => rb != null ? rb.position : (Vector2)transform.position;
        public Vector2 MuzzlePosition => Position + Facing * 0.62f;
        public float LastShotTime => Mathf.Max(Primary != null ? Primary.LastShotTime : -99f, Secondary != null ? Secondary.LastShotTime : -99f);
        public bool CanAct => IsAlive && Status == SoldierStatus.Active && !IsStunned;

        Rigidbody2D rb;
        CircleCollider2D body;
        SoldierCommand command;
        float stepTimer, grenadeCooldown, shoutCooldown, kickCooldown;
        bool useHeld, swapHeld, shoutHeld;
        Soldier restrainTarget;
        float regenPerSecond;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
            Local = null;
            SimulationEnabled = false;
            AnyDamaged = null;
            AnyKilled = null;
            AnyGrenadeThrown = null;
            AnyStatusChanged = null;
            AnyStunned = null;
        }

        // ================================================================== setup

        public void Init(Team team, string callsign, bool isLocal, Appearance look)
        {
            Team = team;
            Callsign = callsign;
            IsLocalPlayer = isLocal;
            Look = look;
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

            Health = MaxHealth;
            IsAlive = true;
            EquipWeapons(WeaponCatalog.Unarmed, null);
        }

        /// <summary>Officer kit: operator perks, two weapons, armour, tactical devices.</summary>
        public void EquipLoadout(Loadout l)
        {
            Operator = l.Operator;
            OperatorDefinition op = l.Operator;
            Primary = new WeaponController(this, ApplyPerks(l.Primary, op));
            Secondary = l.Secondary != null ? new WeaponController(this, ApplyPerks(l.Secondary, op)) : null;
            Weapon = Primary;
            Armed = true;

            MaxArmor = Loadout.ArmorValue(l.Armor) + (op != null ? op.ArmorBonus : 0f);
            Armor = MaxArmor;
            SpeedMultiplier = Loadout.ArmorSpeed(l.Armor) * (op != null ? op.SpeedMultiplier : 1f);
            VisionMultiplier = op != null ? op.VisionMultiplier : 1f;
            ComplianceBonus = op != null ? op.ComplianceBonus : 0f;
            regenPerSecond = op != null ? op.RegenPerSecond : 0f;
            Tactical = l.Tactical;
            Grenades = l.TacticalCount;
        }

        /// <summary>NPC kit. Pass <see cref="WeaponCatalog.Unarmed"/> for civilians.</summary>
        public void EquipWeapons(WeaponStats primary, WeaponStats secondary, float armor = 0f)
        {
            Primary = new WeaponController(this, primary);
            Secondary = secondary != null ? new WeaponController(this, secondary) : null;
            Weapon = Primary;
            Armed = primary != WeaponCatalog.Unarmed;
            MaxArmor = armor;
            Armor = armor;
            Grenades = 0;
        }

        static WeaponStats ApplyPerks(WeaponStats s, OperatorDefinition op)
        {
            if (op == null) return s;
            WeaponStats c = s.Clone();
            c.spreadPerShot *= op.SpreadMultiplier;
            c.spreadRecovery *= op.RecoveryMultiplier;
            return c;
        }

        public void PlaceAt(Vector2 position, Vector2 facing)
        {
            rb.position = position;
            transform.position = position;
            Facing = facing.sqrMagnitude > 0f ? facing.normalized : Vector2.right;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }
        void OnDestroy() { if (Local == this) Local = null; }

        // ================================================================== loop

        void Update()
        {
            if (Weapon == null) return;
            float dt = Time.deltaTime;
            Velocity = GetVelocity();
            if (!IsAlive) { command = default; return; }

            if (StunTimeLeft > 0f) StunTimeLeft = Mathf.Max(0f, StunTimeLeft - dt);
            command = SimulationEnabled && Input != null ? Input.GetCommand(this) : default;
            if (Status != SoldierStatus.Active) command = default;

            // Facing (stunned people stagger around).
            if (IsStunned)
                Facing = MathUtil.Rotate(Facing, Mathf.Sin(Time.time * 7f) * 90f * dt);
            else if (command.Aim.sqrMagnitude > 1e-4f)
                Facing = command.Aim.normalized;
            else if (command.Move.sqrMagnitude > 0.01f && !Weapon.FiredRecently)
                Facing = MathUtil.RotateTowards(Facing, command.Move, TurnSpeed * dt);

            bool canShoot = Armed && CanAct;
            Weapon.Tick(dt, IsMoving, canShoot && command.Fire);
            if (Secondary != null && Secondary != Weapon) Secondary.Tick(dt, false, false);
            if (Primary != Weapon) Primary.Tick(dt, false, false);

            if (CanAct)
            {
                if (command.Reload) Weapon.State.StartReload();

                if (command.Swap && !swapHeld && Secondary != null)
                    Weapon = Weapon == Primary ? Secondary : Primary;

                grenadeCooldown -= dt;
                if (command.ThrowGrenade && Grenades > 0 && grenadeCooldown <= 0f)
                    ThrowGrenade(command.GrenadeDistance);

                shoutCooldown -= dt;
                if (command.Shout && !shoutHeld && shoutCooldown <= 0f && Team == Team.Police)
                {
                    shoutCooldown = ShoutCooldown;
                    Compliance.Shout(this);
                }

                HandleUse(command.Use, dt);
            }
            else
            {
                InteractProgress = 0f;
                restrainTarget = null;
            }
            swapHeld = command.Swap;
            shoutHeld = command.Shout;

            // Medic: self regen and heal nearby officers when out of combat.
            if (regenPerSecond > 0f && Time.time - LastDamagedTime > 4f)
            {
                Health = Mathf.Min(MaxHealth, Health + regenPerSecond * dt);
                foreach (Soldier s in All)
                    if (s != this && s.IsAlive && s.Team == Team && (s.Position - Position).sqrMagnitude < 16f)
                        s.Health = Mathf.Min(MaxHealth, s.Health + regenPerSecond * 0.5f * dt);
            }

            if (IsMoving && !IsSneaking)
            {
                stepTimer -= dt;
                if (stepTimer <= 0f)
                {
                    stepTimer = 0.38f;
                    NoiseSystem.Emit(Position, FootstepNoiseRadius, this, NoiseKind.Footstep);
                }
            }
            else stepTimer = Mathf.Min(stepTimer, 0.12f);
        }

        void HandleUse(bool use, float dt)
        {
            bool pressed = use && !useHeld;
            useHeld = use;
            kickCooldown -= dt;

            Soldier target = Team == Team.Police ? Interaction.FindRestrainTarget(this) : null;
            if (use && target != null)
            {
                if (target != restrainTarget)
                {
                    restrainTarget = target;
                    InteractProgress = 0f;
                }
                InteractProgress += dt / Interaction.RestrainTime;
                if (InteractProgress >= 1f)
                {
                    target.Restrain(this);
                    InteractProgress = 0f;
                    restrainTarget = null;
                }
                return;
            }

            restrainTarget = null;
            InteractProgress = 0f;
            if (!pressed) return;

            Door door = Interaction.FindDoor(this);
            if (door == null) return;
            if (door.IsLocked && Team == Team.Police)
            {
                if (kickCooldown > 0f) return;
                kickCooldown = KickCooldown;
                door.Kick(this);
            }
            else door.Toggle(this);
        }

        void FixedUpdate()
        {
            if (rb == null) return;
            if (!IsAlive || Status != SoldierStatus.Active)
            {
                SetVelocity(Vector2.zero);
                return;
            }

            Vector2 move = Vector2.ClampMagnitude(command.Move, 1f);
            float mag = move.magnitude;
            IsSneaking = mag > 0.05f && mag <= SneakThreshold;

            float speed = BaseSpeed * Weapon.Stats.mobility * SpeedMultiplier *
                          (Weapon.FiredRecently ? FiringSpeedMultiplier : 1f) * (IsStunned ? 0.35f : 1f);
            SetVelocity(mag < 0.05f ? Vector2.zero : move * speed);
        }

        // ================================================================== state changes

        public void TakeDamage(DamageInfo info)
        {
            if (!IsAlive || info.Amount <= 0f) return;
            if (info.Attacker != null && info.Attacker != this && info.Attacker.Team == Team) return; // no friendly fire

            float h = Health, a = Armor;
            DamageModel.Apply(ref h, ref a, info.Amount);
            Health = Mathf.Max(0f, h);
            Armor = Mathf.Max(0f, a);
            LastDamagedTime = Time.time;

            Damaged?.Invoke(info);
            AnyDamaged?.Invoke(this, info);

            if (Health <= 0f) Die(info);
        }

        void Die(DamageInfo info)
        {
            StatusAtDeath = Status;
            ArmedAtDeath = Armed;
            IsAlive = false;
            DeathTime = Time.time;
            body.enabled = false;
            SetVelocity(Vector2.zero);
            Velocity = Vector2.zero;
            AnyKilled?.Invoke(this, info);
        }

        public void Stun(float seconds)
        {
            if (!IsAlive || seconds <= 0f) return;
            StunTimeLeft = Mathf.Max(StunTimeLeft, seconds);
            AnyStunned?.Invoke(this, seconds);
        }

        /// <summary>Hands up, weapon on the floor.</summary>
        public void Surrender(Soldier officer)
        {
            if (!IsAlive || Status != SoldierStatus.Active) return;
            Status = SoldierStatus.Surrendered;
            Armed = false;
            AnyStatusChanged?.Invoke(this, Status, officer);
        }

        /// <summary>Fake surrender ends: grabs the weapon again.</summary>
        public void Unsurrender()
        {
            if (!IsAlive || Status != SoldierStatus.Surrendered) return;
            Status = SoldierStatus.Active;
            Armed = Primary.Stats != WeaponCatalog.Unarmed;
            AnyStatusChanged?.Invoke(this, Status, null);
        }

        public void Restrain(Soldier officer)
        {
            if (!IsAlive || Status == SoldierStatus.Restrained) return;
            Status = SoldierStatus.Restrained;
            Armed = false;
            StunTimeLeft = 0f;
            AnyStatusChanged?.Invoke(this, Status, officer);
        }

        void ThrowGrenade(float distance)
        {
            Grenades--;
            grenadeCooldown = 0.8f;
            GrenadeType type = Tactical == TacticalType.Smoke ? GrenadeType.Smoke : GrenadeType.Flashbang;
            var g = Grenade.Spawn(this, Position, Facing, Mathf.Clamp(distance, 2f, 10f), type);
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
