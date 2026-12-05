using System;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// AI squadmate. Follows the player in a stack (or holds position on order), covers angles,
    /// orders visible suspects and civilians to comply, only opens fire on suspects who are a lethal
    /// threat, and restrains anyone compliant nearby when the area is clear.
    /// </summary>
    [RequireComponent(typeof(Soldier))]
    public sealed class OfficerAI : MonoBehaviour, ISoldierInput
    {
        public enum Order { Follow, Hold }

        /// <summary>Squad-wide order, set from the HUD.</summary>
        public static Order SquadOrder { get; private set; } = Order.Follow;
        public static event Action<Order> OrderChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { SquadOrder = Order.Follow; OrderChanged = null; }

        public static void SetOrder(Order o)
        {
            SquadOrder = o;
            OrderChanged?.Invoke(o);
        }

        public GridNavigator Navigator { get; set; }
        public Soldier Leader { get; set; }
        public int Slot { get; set; }
        public float Skill { get; set; } = 0.7f;

        static readonly Vector2[] Offsets =
        {
            new Vector2(-1.2f, 0.75f), new Vector2(-1.2f, -0.75f), new Vector2(-2.3f, 0.75f), new Vector2(-2.3f, -0.75f),
        };
        static readonly Func<Soldier, bool> ArmedSuspect = AIUtil.IsThreatToPolice;
        static readonly Func<Soldier, bool> ActiveCivilian = s => s.Team == Team.Civilians && s.Status == SoldierStatus.Active;

        Soldier self;
        PathFollower pf;
        Soldier threat, civilian, arrestTarget;
        Vector2 aimDir, holdPos;
        float perceptionTimer, reactionTimer, aimError, shoutTimer, repathTimer, seed;
        bool semiToggle, usePulse;

        void Awake()
        {
            self = GetComponent<Soldier>();
            seed = UnityEngine.Random.value * 100f;
        }

        void OnEnable() => OrderChanged += OnOrder;
        void OnDisable() => OrderChanged -= OnOrder;

        void OnOrder(Order o)
        {
            if (self != null && o == Order.Hold) holdPos = self.Position;
            if (pf != null) pf.Clear();
        }

        PathFollower Pf => pf ?? (pf = new PathFollower(self, Navigator));

        void Perceive()
        {
            Soldier t = AIUtil.ClosestVisible(self, ArmedSuspect, 18f);
            if (t != threat && t != null)
            {
                reactionTimer = Mathf.Lerp(0.45f, 0.2f, Skill) + UnityEngine.Random.value * 0.1f;
                aimError = Mathf.Lerp(10f, 5f, Skill);
            }
            threat = t;
            civilian = AIUtil.ClosestVisible(self, ActiveCivilian, Compliance.ShoutRange);

            if (threat == null)
            {
                // Someone to cuff? (surrendered or stunned, visible, close)
                arrestTarget = null;
                float best = 64f;
                foreach (Soldier s in Soldier.All)
                {
                    if (!s.IsAlive || s.Team == Team.Police || s.Status == SoldierStatus.Restrained) continue;
                    if (s.Status != SoldierStatus.Surrendered && !s.IsStunned) continue;
                    float d = (s.Position - self.Position).sqrMagnitude;
                    if (d < best && Vision.CanSee(self, s.Position)) { best = d; arrestTarget = s; }
                }
            }
            else arrestTarget = null;
        }

        static bool IsLethal(Soldier suspect)
        {
            if (Time.time - suspect.LastShotTime < 2.5f) return true;
            var ai = suspect.GetComponent<SuspectAI>();
            return ai != null && ai.IsHostile && Time.time - ai.LastHostileTime < 0.5f;
        }

        public SoldierCommand GetCommand(Soldier s)
        {
            var cmd = new SoldierCommand();
            if (Navigator == null) return cmd;
            float dt = Time.deltaTime;

            perceptionTimer -= dt;
            if (perceptionTimer <= 0f)
            {
                perceptionTimer = 0.12f + UnityEngine.Random.value * 0.04f;
                Perceive();
            }
            shoutTimer -= dt;

            Vector2 pos = self.Position;
            Vector2 move = Vector2.zero;
            Vector2 desiredAim = aimDir.sqrMagnitude > 0f ? aimDir : self.Facing;
            Door door = null;

            if (threat != null && threat.IsAlive && threat.Status == SoldierStatus.Active)
            {
                aimError = Mathf.MoveTowards(aimError, Mathf.Lerp(3f, 0.8f, Skill), 10f * dt);
                desiredAim = AIUtil.NoisyAim(pos, threat, aimError, Skill, seed);
                reactionTimer -= dt;

                WeaponState ws = self.Weapon.State;
                float dist = Vector2.Distance(pos, threat.Position);
                bool aligned = Vector2.Angle(self.Facing, threat.Position - pos) < 8f;
                if (IsLethal(threat))
                {
                    bool wantFire = reactionTimer <= 0f && aligned && dist <= ws.Stats.range && !ws.IsReloading &&
                                    (!ws.Stats.automatic || ws.CurrentSpread <= ws.Stats.baseSpread + (ws.Stats.maxSpread - ws.Stats.baseSpread) * 0.6f || dist < 4f);
                    if (ws.Stats.automatic) cmd.Fire = wantFire;
                    else { semiToggle = !semiToggle; cmd.Fire = wantFire && semiToggle; }
                }
                else if (shoutTimer <= 0f)
                {
                    shoutTimer = 1.2f;
                    cmd.Shout = true;
                }
                move = FormationMove(dt, pos, out door) * 0.35f;
            }
            else if (arrestTarget != null && arrestTarget.IsAlive && arrestTarget.Status != SoldierStatus.Restrained)
            {
                Vector2 to = arrestTarget.Position - pos;
                desiredAim = to;
                if (to.magnitude > Interaction.RestrainRange * 0.8f)
                {
                    repathTimer -= dt;
                    if (repathTimer <= 0f || !Pf.HasPath)
                    {
                        repathTimer = 0.6f;
                        Pf.SetDestination(arrestTarget.Position);
                    }
                    move = Pf.Tick(dt, out door);
                }
                else cmd.Use = true; // hold to cuff
            }
            else
            {
                if (civilian != null && shoutTimer <= 0f)
                {
                    shoutTimer = 1.5f;
                    cmd.Shout = true;
                    desiredAim = civilian.Position - pos;
                }
                move = FormationMove(dt, pos, out door);
                if (civilian == null)
                {
                    Vector2 cover = Leader != null ? Leader.Facing : self.Facing;
                    desiredAim = move.sqrMagnitude > 0.04f ? move : MathUtil.Rotate(cover, Slot % 2 == 0 ? 35f : -35f);
                }
            }

            if (door != null && !cmd.Use)
            {
                usePulse = !usePulse;
                cmd.Use = usePulse;
            }

            aimDir = MathUtil.RotateTowards(aimDir.sqrMagnitude > 0f ? aimDir : self.Facing, desiredAim, Mathf.Lerp(420f, 800f, Skill) * dt);
            cmd.Aim = aimDir;
            cmd.Move = Vector2.ClampMagnitude(move, 1f);
            return cmd;
        }

        Vector2 FormationMove(float dt, Vector2 pos, out Door door)
        {
            door = null;
            Vector2 goal;
            if (SquadOrder == Order.Hold || Leader == null || !Leader.IsAlive)
            {
                if (holdPos == Vector2.zero) holdPos = pos;
                goal = holdPos;
            }
            else
            {
                Vector2 f = Leader.Facing;
                Vector2 perp = new Vector2(-f.y, f.x);
                Vector2 off = Offsets[Slot % Offsets.Length];
                goal = Leader.Position + f * off.x + perp * off.y;
                if (Physics2D.OverlapCircle(goal, 0.3f, GameLayers.MoveBlockMask) != null ||
                    Physics2D.Linecast(Leader.Position, goal, GameLayers.WallMask).collider != null)
                    goal = Leader.Position - f * (1f + Slot * 0.6f);
            }

            Vector2 to = goal - pos;
            float dist = to.magnitude;
            if (dist < 0.9f)
            {
                Pf.Clear();
                return Vector2.zero;
            }

            // Direct when clear, pathfind otherwise.
            if (dist < 4f && Physics2D.CircleCast(pos, Soldier.Radius, to / dist, dist, GameLayers.MoveBlockMask).collider == null)
            {
                Pf.Clear();
                return (to / dist) * Mathf.Clamp01(dist / 1.5f);
            }

            repathTimer -= dt;
            if (!Pf.HasPath || repathTimer <= 0f || (Pf.Destination - goal).sqrMagnitude > 2.25f)
            {
                repathTimer = 0.5f;
                Pf.SetDestination(goal);
            }
            return Pf.Tick(dt, out door);
        }
    }
}
