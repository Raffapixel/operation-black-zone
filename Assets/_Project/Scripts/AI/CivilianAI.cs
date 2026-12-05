using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Unarmed civilian. Hostages stay put and almost always comply. Free civilians panic at
    /// gunfire (run or freeze), and sometimes ignore orders and bolt. Everyone must be restrained
    /// by an officer to count as secured.
    /// </summary>
    [RequireComponent(typeof(Soldier))]
    public sealed class CivilianAI : MonoBehaviour, ISoldierInput, IComplianceAgent
    {
        enum State { Idle, Cower, Flee }

        public GridNavigator Navigator { get; set; }
        public bool IsHostage { get; set; }

        Soldier self;
        PathFollower pf;
        State state = State.Idle;
        Vector2 home, lookDir;
        float stateTimer, idleTimer, panic, lastShoutedAt = -99f;
        bool usePulse;

        void Awake() => self = GetComponent<Soldier>();

        void Start()
        {
            home = self.Position;
            lookDir = self.Facing;
            if (IsHostage) state = State.Cower;
        }

        void OnEnable() => NoiseSystem.Emitted += OnNoise;
        void OnDisable() => NoiseSystem.Emitted -= OnNoise;

        PathFollower Pf => pf ?? (pf = new PathFollower(self, Navigator));

        void OnNoise(NoiseEvent e)
        {
            if (self == null || !self.IsAlive || self.Status != SoldierStatus.Active) return;
            if (!NoiseSystem.CanHear(self.Position, e)) return;
            bool scary = e.Kind == NoiseKind.Gunshot || e.Kind == NoiseKind.Explosion || e.Kind == NoiseKind.Kick;
            if (!scary) return;

            panic = Mathf.Min(1f, panic + 0.35f);
            lookDir = (e.Position - self.Position).normalized;
            if (IsHostage || state == State.Flee) { state = State.Cower; return; }

            if (Random.value < 0.55f) StartFlee(e.Position);
            else { state = State.Cower; stateTimer = Random.Range(4f, 9f); Pf.Clear(); }
        }

        public void OnShoutedAt(Soldier officer)
        {
            if (!self.IsAlive || self.Status != SoldierStatus.Active) return;
            if (Time.time - lastShoutedAt < 0.6f) return;
            lastShoutedAt = Time.time;

            float chance = IsHostage ? 0.95f : 0.6f - panic * 0.2f + (self.IsStunned ? 0.3f : 0f) + officer.ComplianceBonus
                                                 + Mathf.Max(0, Compliance.OfficersCovering(self) - 1) * 0.1f;
            if (Random.value < Mathf.Clamp(chance, 0.1f, 0.98f))
            {
                self.Surrender(officer);
                Pf.Clear();
            }
            else StartFlee(officer.Position);
        }

        void StartFlee(Vector2 from)
        {
            state = State.Flee;
            stateTimer = 8f;
            Vector2 best = self.Position;
            float bestD = 0f;
            for (int i = 0; i < 5; i++)
            {
                Vector2 p = Navigator.RandomWalkablePoint();
                float d = (p - from).sqrMagnitude;
                if (d > bestD) { bestD = d; best = p; }
            }
            Pf.SetDestination(best);
        }

        public SoldierCommand GetCommand(Soldier s)
        {
            var cmd = new SoldierCommand();
            if (Navigator == null || self.Status != SoldierStatus.Active) return cmd;
            float dt = Time.deltaTime;
            panic = Mathf.Max(0f, panic - dt * 0.03f);
            Vector2 move = Vector2.zero;
            Door door = null;

            switch (state)
            {
                case State.Flee:
                    stateTimer -= dt;
                    move = Pf.Tick(dt, out door);
                    if (!Pf.HasPath || stateTimer <= 0f) { state = State.Cower; stateTimer = Random.Range(5f, 10f); }
                    break;

                case State.Cower:
                    if (!IsHostage)
                    {
                        stateTimer -= dt;
                        if (stateTimer <= 0f && panic < 0.3f) state = State.Idle;
                    }
                    break;

                default:
                    idleTimer -= dt;
                    if (idleTimer <= 0f)
                    {
                        idleTimer = Random.Range(3f, 7f);
                        lookDir = MathUtil.FromAngle(Random.Range(0f, 360f));
                        if (Random.value < 0.4f) Pf.SetDestination(home + Random.insideUnitCircle * 2f);
                    }
                    move = Pf.Tick(dt, out door) * 0.4f;
                    break;
            }

            if (door != null)
            {
                usePulse = !usePulse;
                cmd.Use = usePulse;
            }

            cmd.Move = move;
            cmd.Aim = move.sqrMagnitude > 0.01f ? move : lookDir;
            return cmd;
        }
    }
}
