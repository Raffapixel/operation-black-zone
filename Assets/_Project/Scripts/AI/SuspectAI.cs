using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Armed suspect. Holds a position in its room, reacts to what it hears (ambush the door or go
    /// look), fights officers it can see, and decides whether to comply when shouted at, based on
    /// morale, injuries, flashbangs and how many guns are pointed at it. Some fake their surrender.
    /// Knows only what it sees or hears.
    /// </summary>
    [RequireComponent(typeof(Soldier))]
    public sealed class SuspectAI : MonoBehaviour, ISoldierInput, IComplianceAgent
    {
        enum State { Idle, Alert, Search, Engage, Flee, Surrendered }

        public GridNavigator Navigator { get; set; }
        public float Skill { get; set; } = 0.5f;
        /// <summary>True while actively fighting officers. Officers treat this as a lethal threat.</summary>
        public bool IsHostile => state == State.Engage && self.Status == SoldierStatus.Active;
        public float LastHostileTime { get; private set; } = -99f;

        Soldier self;
        PathFollower pf;
        State state = State.Idle;
        Soldier target;
        Vector2 lastKnown, home, aimDir, lookDir;
        float lastSeen = -99f, morale = 1f, seed;
        float perceptionTimer, reactionTimer, aimError, strafeTimer, stateTimer, idleTimer, lastShoutedAt = -99f;
        float strafeSign = 1f;
        bool fake, semiToggle, usePulse;
        float fakeTimer;

        void Awake()
        {
            self = GetComponent<Soldier>();
            seed = Random.value * 100f;
        }

        void Start()
        {
            home = self.Position;
            aimDir = lookDir = self.Facing;
        }

        void OnEnable()
        {
            NoiseSystem.Emitted += OnNoise;
            Soldier.AnyDamaged += OnAnyDamaged;
            Soldier.AnyKilled += OnAnyKilled;
        }

        void OnDisable()
        {
            NoiseSystem.Emitted -= OnNoise;
            Soldier.AnyDamaged -= OnAnyDamaged;
            Soldier.AnyKilled -= OnAnyKilled;
        }

        PathFollower Pf => pf ?? (pf = new PathFollower(self, Navigator));

        // ================================================================== perception events

        void OnNoise(NoiseEvent e)
        {
            if (self == null || !self.IsAlive || self.Status != SoldierStatus.Active) return;
            if (e.Source == null || e.Source.Team != Team.Police) return;
            if (!NoiseSystem.CanHear(self.Position, e) || state == State.Engage) return;

            bool loud = e.Kind == NoiseKind.Gunshot || e.Kind == NoiseKind.Explosion || e.Kind == NoiseKind.Kick;
            if (loud) morale -= 0.04f;
            lookDir = (e.Position - self.Position).normalized;
            if (state == State.Flee) return;

            // Hold the angle (ambush) or go look. Braver, better suspects investigate.
            if (Random.value < 0.55f - 0.2f * Skill)
            {
                state = State.Alert;
                stateTimer = 10f;
                Pf.Clear();
            }
            else
            {
                state = State.Search;
                stateTimer = 12f;
                Pf.SetDestination(e.Position + Random.insideUnitCircle * 1.5f);
            }
        }

        void OnAnyDamaged(Soldier victim, DamageInfo info)
        {
            if (victim != self || !self.IsAlive) return;
            morale -= 0.2f + info.Amount / 250f;
            if (info.Attacker == null || state == State.Engage) return;
            lookDir = (info.Origin - self.Position).normalized;
            lastKnown = info.Origin;
            if (morale < 0.3f && Random.value < 0.5f) StartFlee(info.Origin);
            else
            {
                state = State.Search;
                stateTimer = 6f;
                Pf.SetDestination(info.Origin);
            }
        }

        void OnAnyKilled(Soldier victim, DamageInfo info)
        {
            if (victim == self || victim.Team != Team.Suspects) return;
            if ((victim.Position - self.Position).sqrMagnitude < 144f) morale -= 0.2f;
        }

        public void OnShoutedAt(Soldier officer)
        {
            if (!self.IsAlive || self.Status != SoldierStatus.Active) return;
            if (Time.time - lastShoutedAt < 0.7f) return;
            lastShoutedAt = Time.time;

            int covering = Compliance.OfficersCovering(self);
            float chance = 0.16f
                           + (1f - Mathf.Clamp01(morale)) * 0.35f
                           + (self.IsStunned ? 0.45f : 0f)
                           + (1f - self.Health / Soldier.MaxHealth) * 0.25f
                           + Mathf.Max(0, covering - 1) * 0.12f
                           + officer.ComplianceBonus
                           + (state == State.Engage ? -0.1f : 0.08f)
                           - (Skill - 0.5f) * 0.2f;
            chance = Mathf.Clamp(chance, 0.03f, 0.95f);

            if (Random.value < chance)
            {
                fake = Random.value < 0.1f + 0.12f * Skill;
                fakeTimer = Random.Range(2.5f, 6f);
                self.Surrender(officer);
                state = State.Surrendered;
                Pf.Clear();
                return;
            }

            morale -= 0.06f;
            if (morale < 0.45f && Random.value < 0.4f) StartFlee(officer.Position);
            else Engage(officer, 0.25f);
        }

        void Engage(Soldier t, float reaction)
        {
            bool fresh = state != State.Engage || target != t;
            target = t;
            state = State.Engage;
            if (fresh)
            {
                reactionTimer = reaction;
                aimError = Mathf.Lerp(16f, 8f, Skill);
            }
            lastKnown = t.Position;
            lastSeen = Time.time;
        }

        void StartFlee(Vector2 from)
        {
            state = State.Flee;
            stateTimer = 12f;
            Vector2 best = self.Position;
            float bestD = 0f;
            for (int i = 0; i < 6; i++)
            {
                Vector2 p = Navigator.RandomWalkablePoint();
                float d = (p - from).sqrMagnitude;
                if (d > bestD) { bestD = d; best = p; }
            }
            Pf.SetDestination(best);
        }

        void Perceive()
        {
            Soldier cop = AIUtil.ClosestVisible(self, AIUtil.IsActivePolice);
            if (cop != null)
            {
                if (state == State.Flee && morale < 0.35f) return; // keeps running
                float reaction = state == State.Alert ? Mathf.Lerp(0.35f, 0.15f, Skill) : Mathf.Lerp(0.6f, 0.28f, Skill);
                Engage(cop, reaction + Random.value * 0.12f);
            }
            else if (state == State.Engage && Time.time - lastSeen > 1.2f)
            {
                state = State.Search;
                stateTimer = 8f;
                Pf.SetDestination(lastKnown);
            }
        }

        // ================================================================== command

        public SoldierCommand GetCommand(Soldier s)
        {
            var cmd = new SoldierCommand();
            float dt = Time.deltaTime;
            if (Navigator == null) return cmd;

            if (self.Status == SoldierStatus.Surrendered)
            {
                if (fake)
                {
                    fakeTimer -= dt;
                    if (fakeTimer <= 0f)
                    {
                        if (Compliance.OfficersCovering(self, 15f) == 0)
                        {
                            fake = false;
                            self.Unsurrender();
                            state = State.Alert;
                            stateTimer = 6f;
                            morale = 0.6f;
                        }
                        else fakeTimer = 1f; // still covered: wait for a chance
                    }
                }
                return cmd;
            }
            if (self.Status != SoldierStatus.Active) return cmd;
            if (state == State.Surrendered) state = State.Alert;

            perceptionTimer -= dt;
            if (perceptionTimer <= 0f)
            {
                perceptionTimer = 0.12f + Random.value * 0.05f;
                Perceive();
            }

            Vector2 pos = self.Position;
            Vector2 move = Vector2.zero;
            Vector2 desiredAim = lookDir;
            float speed = 1f;
            Door door = null;

            switch (state)
            {
                case State.Engage:
                    EngageTick(dt, pos, ref cmd, ref move, ref desiredAim);
                    break;

                case State.Search:
                    stateTimer -= dt;
                    move = Pf.Tick(dt, out door);
                    speed = Skill > 0.5f ? 0.5f : 0.8f; // careful suspects creep quietly
                    desiredAim = move.sqrMagnitude > 0.01f ? move : lookDir;
                    if (!Pf.HasPath || stateTimer <= 0f) { state = State.Alert; stateTimer = 8f; }
                    break;

                case State.Flee:
                    stateTimer -= dt;
                    move = Pf.Tick(dt, out door);
                    desiredAim = move.sqrMagnitude > 0.01f ? move : lookDir;
                    if (!Pf.HasPath || stateTimer <= 0f) { state = State.Alert; stateTimer = 10f; home = pos; }
                    break;

                case State.Alert:
                    stateTimer -= dt;
                    desiredAim = MathUtil.Rotate(lookDir, Mathf.Sin(Time.time * 0.9f + seed) * 30f);
                    if (stateTimer <= 0f) { state = State.Idle; home = pos; }
                    break;

                default: // Idle: hang around home, glance around
                    idleTimer -= dt;
                    if (idleTimer <= 0f)
                    {
                        idleTimer = Random.Range(2f, 5f);
                        lookDir = MathUtil.FromAngle(Random.Range(0f, 360f));
                        if (Random.value < 0.3f)
                        {
                            Vector2 p = home + Random.insideUnitCircle * 2.5f;
                            Pf.SetDestination(p);
                        }
                    }
                    move = Pf.Tick(dt, out door) * 0.45f;
                    desiredAim = move.sqrMagnitude > 0.01f ? move : lookDir;
                    break;
            }

            if (door != null)
            {
                usePulse = !usePulse;
                cmd.Use = usePulse;
            }

            aimDir = MathUtil.RotateTowards(aimDir, desiredAim, (state == State.Engage ? Mathf.Lerp(360f, 700f, Skill) : 300f) * dt);
            cmd.Aim = aimDir;
            cmd.Move = move.sqrMagnitude > 1e-4f ? Vector2.ClampMagnitude(move, 1f) * speed : Vector2.zero;
            return cmd;
        }

        void EngageTick(float dt, Vector2 pos, ref SoldierCommand cmd, ref Vector2 move, ref Vector2 desiredAim)
        {
            if (target == null || !target.IsAlive || target.Status != SoldierStatus.Active)
            {
                target = null;
                state = State.Alert;
                stateTimer = 6f;
                return;
            }

            LastHostileTime = Time.time;
            WeaponState ws = self.Weapon.State;
            WeaponStats st = ws.Stats;
            Vector2 to = target.Position - pos;
            float dist = to.magnitude;
            Vector2 dirT = to / Mathf.Max(dist, 0.001f);

            aimError = Mathf.MoveTowards(aimError, Mathf.Lerp(4f, 1.2f, Skill), Mathf.Lerp(5f, 12f, Skill) * dt);
            desiredAim = AIUtil.NoisyAim(pos, target, aimError, Skill, seed);
            lookDir = dirT;

            reactionTimer -= dt;
            bool seen = Time.time - lastSeen < 0.3f;
            bool aligned = Vector2.Angle(self.Facing, dirT) < 12f;
            bool bloomOk = !st.automatic || dist < 4f ||
                           ws.CurrentSpread <= st.baseSpread + (st.maxSpread - st.baseSpread) * Mathf.Lerp(0.5f, 0.75f, Skill);
            bool wantFire = seen && reactionTimer <= 0f && dist <= st.range && aligned && bloomOk && !ws.IsReloading;

            if (st.automatic) cmd.Fire = wantFire;
            else
            {
                semiToggle = !semiToggle;
                cmd.Fire = wantFire && semiToggle;
            }

            // Suspects mostly hold ground: short side-steps, back off when crowded or reloading.
            strafeTimer -= dt;
            if (strafeTimer <= 0f)
            {
                strafeTimer = Random.Range(0.6f, 1.6f);
                strafeSign = Random.value < 0.5f ? -1f : 1f;
            }
            Vector2 perp = new Vector2(-dirT.y, dirT.x) * strafeSign;
            if (Physics2D.CircleCast(pos, Soldier.Radius, perp, 0.8f, GameLayers.MoveBlockMask).collider != null) strafeSign = -strafeSign;

            if (ws.IsReloading || dist < 2.2f) move = -dirT * 0.8f + perp * 0.4f;
            else move = perp * Mathf.Lerp(0.2f, 0.6f, Skill);

            if (morale < 0.15f && Random.value < dt * 0.5f) StartFlee(target.Position);
        }
    }
}
