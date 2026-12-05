using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Bot controller. Produces <see cref="SoldierCommand"/>s exactly like a human would, and only
    /// knows what it can see (<see cref="Vision"/>) or hear (<see cref="NoiseSystem"/>): no wallhacks.
    ///
    /// States: Patrol, then Investigate (heard something), then Engage (sees an enemy), then Hunt
    /// (lost sight: go to the last known position, maybe grenade it), then back to Patrol.
    /// </summary>
    [RequireComponent(typeof(Soldier))]
    public sealed class BotBrain : MonoBehaviour, ISoldierInput
    {
        enum State { Patrol, Investigate, Engage, Hunt }

        public GridNavigator Navigator { get; set; }
        /// <summary>0 = recruit, 1 = veteran. Affects reaction time, aim error, tracking and tactics.</summary>
        public float Skill { get; set; } = 0.5f;

        const float WaypointReach = 0.45f;
        const float PathClearance = 0.36f;

        Soldier self;
        State state = State.Patrol;
        Soldier target;
        Vector2 lastKnown;
        float lastSeen = -99f;

        readonly List<Vector2> rawPath = new List<Vector2>();
        readonly List<Vector2> path = new List<Vector2>();
        int pathIndex;
        Vector2 destination;
        bool hasDestination;

        float perceptionTimer, reactionTimer, aimError, strafeTimer, stateTimer, repathTimer;
        float strafeSign = 1f;
        float seed;
        bool semiAutoToggle;
        Vector2 aimDir = Vector2.right;
        Vector2 lookOverride;
        float lookOverrideTimer;
        float lookAroundTimer;
        float stuckTimer;
        Vector2 stuckCheckPos;
        bool pendingGrenade;
        Vector2 grenadeTarget;
        float grenadeConsiderTimer;

        public string StateName => state.ToString();

        void Awake()
        {
            self = GetComponent<Soldier>();
            seed = Random.value * 100f;
        }

        void OnEnable()
        {
            NoiseSystem.Emitted += OnNoise;
            Soldier.AnyRespawned += OnRespawned;
            Soldier.AnyDamaged += OnAnyDamaged;
        }

        void OnDisable()
        {
            NoiseSystem.Emitted -= OnNoise;
            Soldier.AnyRespawned -= OnRespawned;
            Soldier.AnyDamaged -= OnAnyDamaged;
        }

        void OnRespawned(Soldier s)
        {
            if (s != self) return;
            state = State.Patrol;
            target = null;
            hasDestination = false;
            path.Clear();
            pendingGrenade = false;
            aimDir = self.Facing;
            lookOverrideTimer = 0f;
        }

        // ------------------------------------------------------------------ perception

        void OnNoise(NoiseEvent e)
        {
            if (self == null || !self.IsAlive || e.Source == null || e.Source.Team == self.Team) return;
            if (!NoiseSystem.CanHear(self.Position, e)) return;
            if (state == State.Engage) return;
            if (state == State.Hunt && e.Kind == NoiseKind.Footstep) return; // already chasing a stronger cue

            float d = Vector2.Distance(self.Position, e.Position);
            Vector2 guess = e.Position + Random.insideUnitCircle * Mathf.Min(2.5f, d * 0.1f);
            Look(e.Position - self.Position, 0.8f + (1f - Skill) * 0.5f);
            state = State.Investigate;
            stateTimer = 7f;
            SetDestination(guess);
        }

        void OnAnyDamaged(Soldier victim, DamageInfo info)
        {
            if (victim != self || !self.IsAlive) return;
            if (info.Attacker == null || info.Attacker.Team == self.Team) return;
            if (state == State.Engage) return;
            Look(info.Origin - self.Position, 1.2f);
            lastKnown = info.Origin;
            state = State.Hunt;
            stateTimer = 4f;
            SetDestination(info.Origin);
        }

        void Perceive()
        {
            Soldier best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < Soldier.All.Count; i++)
            {
                Soldier s = Soldier.All[i];
                if (s == self || !s.IsAlive || s.Team == self.Team) continue;
                float d = (s.Position - self.Position).sqrMagnitude;
                if (d >= bestD) continue;
                if (Vision.CanSee(self, s.Position)) { best = s; bestD = d; }
            }

            if (best != null)
            {
                if (state != State.Engage || target != best)
                {
                    bool switching = state == State.Engage;
                    target = best;
                    state = State.Engage;
                    reactionTimer = switching ? 0.12f : Mathf.Lerp(0.5f, 0.22f, Skill) + Random.value * 0.12f;
                    aimError = Mathf.Lerp(16f, 8f, Skill);
                }
                lastKnown = best.Position;
                lastSeen = Time.time;
            }
            else if (state == State.Engage)
            {
                state = State.Hunt;
                stateTimer = 5f;
                float d = Vector2.Distance(self.Position, lastKnown);
                if (self.Grenades > 0 && d > 4f && d < 10f && Random.value < 0.25f + 0.35f * Skill)
                {
                    pendingGrenade = true;
                    grenadeTarget = lastKnown;
                }
                SetDestination(lastKnown);
            }
        }

        // ------------------------------------------------------------------ command

        public SoldierCommand GetCommand(Soldier s)
        {
            float dt = Time.deltaTime;
            var cmd = new SoldierCommand();
            if (Navigator == null) return cmd;

            perceptionTimer -= dt;
            if (perceptionTimer <= 0f)
            {
                perceptionTimer = 0.1f + Random.value * 0.05f;
                Perceive();
            }
            lookOverrideTimer -= dt;

            Vector2 pos = self.Position;
            Vector2 move = Vector2.zero;
            Vector2 desiredAim = aimDir;
            float speed = 1f;
            float turnRate = 420f;

            switch (state)
            {
                case State.Engage:
                    turnRate = Mathf.Lerp(380f, 760f, Skill);
                    Engage(dt, pos, ref cmd, ref move, ref desiredAim);
                    break;

                case State.Hunt:
                {
                    stateTimer -= dt;
                    move = FollowPath(pos);
                    float d = Vector2.Distance(pos, lastKnown);
                    desiredAim = d < 9f ? lastKnown - pos : MoveOrLook(move);
                    if (d < 7f && Skill > 0.35f) speed = 0.5f; // sneak in for the kill
                    if (pendingGrenade)
                    {
                        Vector2 to = grenadeTarget - pos;
                        desiredAim = to;
                        move = Vector2.zero;
                        if (Vector2.Angle(self.Facing, to) < 6f)
                        {
                            cmd.ThrowGrenade = true;
                            cmd.GrenadeDistance = to.magnitude;
                            pendingGrenade = false;
                        }
                    }
                    if (!hasDestination || stateTimer <= 0f) state = State.Patrol;
                    break;
                }

                case State.Investigate:
                {
                    stateTimer -= dt;
                    move = FollowPath(pos);
                    if (Vector2.Distance(pos, destination) < 6f && Skill > 0.3f) speed = 0.5f;
                    desiredAim = MoveOrLook(move);
                    if (!hasDestination)
                    {
                        // arrived: check around for a moment
                        lookAroundTimer += dt;
                        desiredAim = MathUtil.FromAngle(MathUtil.Angle(aimDir) + 140f * dt * Mathf.Sign(Mathf.Sin(seed)));
                        if (lookAroundTimer > 1.6f) { lookAroundTimer = 0f; state = State.Patrol; }
                    }
                    if (stateTimer <= 0f) state = State.Patrol;
                    break;
                }

                default: // Patrol
                    if (!hasDestination) PickPatrolDestination();
                    move = FollowPath(pos);
                    desiredAim = MoveOrLook(move);
                    break;
            }

            if (state != State.Engage) cmd.Fire = false;

            // Stuck detection: intended to move but didn't.
            stuckTimer += dt;
            if (stuckTimer > 0.7f)
            {
                if (move.sqrMagnitude > 0.1f && (pos - stuckCheckPos).sqrMagnitude < 0.15f * 0.15f && hasDestination)
                    SetDestination(destination);
                stuckTimer = 0f;
                stuckCheckPos = pos;
            }

            aimDir = MathUtil.RotateTowards(aimDir, desiredAim, turnRate * dt);
            cmd.Aim = aimDir;
            cmd.Move = move.sqrMagnitude > 1e-4f ? Vector2.ClampMagnitude(move, 1f) * speed : Vector2.zero;
            return cmd;
        }

        void Engage(float dt, Vector2 pos, ref SoldierCommand cmd, ref Vector2 move, ref Vector2 desiredAim)
        {
            if (target == null || !target.IsAlive)
            {
                target = null;
                state = State.Patrol;
                hasDestination = false;
                return;
            }

            WeaponState ws = self.Weapon.State;
            WeaponStats st = ws.Stats;
            Vector2 tpos = target.Position;
            Vector2 to = tpos - pos;
            float dist = to.magnitude;
            Vector2 dirT = to / Mathf.Max(dist, 0.001f);

            // Aim: lead the target a little, with an error that shrinks while tracking.
            Vector2 aimPoint = tpos + target.Velocity * Mathf.Lerp(0f, 0.12f, Skill);
            aimError = Mathf.MoveTowards(aimError, Mathf.Lerp(3.5f, 1f, Skill), Mathf.Lerp(6f, 14f, Skill) * dt);
            float wobble = Mathf.Sin(Time.time * 2.7f + seed) * aimError;
            desiredAim = MathUtil.Rotate((aimPoint - pos).normalized, wobble);

            reactionTimer -= dt;
            bool inRange = dist <= st.range * 1.05f;
            bool aligned = Vector2.Angle(self.Facing, dirT) < 10f;
            bool bloomOk = !st.automatic || dist < 5f ||
                           ws.CurrentSpread <= st.baseSpread + (st.maxSpread - st.baseSpread) * Mathf.Lerp(0.45f, 0.75f, Skill);
            bool readyToShoot = reactionTimer <= 0f && inRange && aligned;
            bool wantFire = readyToShoot && bloomOk && !ws.IsReloading;

            if (st.automatic) cmd.Fire = wantFire;
            else
            {
                semiAutoToggle = !semiAutoToggle; // semi-auto needs trigger release between shots
                cmd.Fire = wantFire && semiAutoToggle;
            }

            // Movement: hold preferred range, strafe, back off while reloading.
            strafeTimer -= dt;
            if (strafeTimer <= 0f)
            {
                strafeTimer = Random.Range(0.5f, 1.4f);
                strafeSign = Random.value < 0.5f ? -1f : 1f;
            }
            Vector2 perp = new Vector2(-dirT.y, dirT.x) * strafeSign;
            if (Physics2D.CircleCast(pos, Soldier.Radius, perp, 0.8f, GameLayers.MoveBlockMask).collider != null)
            {
                strafeSign = -strafeSign;
                perp = -perp;
            }

            float pref = WeaponCatalog.PreferredRange(st.weaponClass);
            if (ws.IsReloading)
            {
                move = -dirT + perp * 0.6f;
            }
            else if (dist > pref + 2f)
            {
                repathTimer -= dt;
                if (repathTimer <= 0f || !hasDestination)
                {
                    repathTimer = 0.6f;
                    SetDestination(tpos);
                }
                move = FollowPath(pos) + perp * 0.35f;
            }
            else if (dist < pref - 2f)
            {
                move = -dirT * 0.8f + perp * 0.5f;
            }
            else
            {
                move = perp * Mathf.Lerp(0.5f, 0.9f, Skill);
            }

            // Snipers plant their feet to keep their accuracy.
            if (st.weaponClass == WeaponClass.Sniper && readyToShoot) move = Vector2.zero;

            // Flush a target that hugs low cover with a grenade.
            grenadeConsiderTimer -= dt;
            if (grenadeConsiderTimer <= 0f)
            {
                grenadeConsiderTimer = 1.5f;
                if (self.Grenades > 0 && dist > 4f && dist < 10f)
                {
                    RaycastHit2D cover = Physics2D.Linecast(pos, tpos, GameLayers.CoverMask);
                    if (cover.collider != null && cover.distance > WeaponController.CoverPeekDistance &&
                        Random.value < 0.2f + 0.3f * Skill)
                    {
                        cmd.ThrowGrenade = true;
                        cmd.GrenadeDistance = dist;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ navigation

        void PickPatrolDestination()
        {
            int w = Navigator.Map.Width;
            bool west = self.Team == Team.Vanguard;
            float roll = Random.value;
            Vector2 p;
            if (roll < 0.5f) p = west ? Navigator.RandomWalkablePoint(w / 2, w - 1) : Navigator.RandomWalkablePoint(0, w / 2 - 1);
            else if (roll < 0.8f) p = Navigator.RandomWalkablePoint(w / 2 - 10, w / 2 + 10);
            else p = Navigator.RandomWalkablePoint();
            SetDestination(p);
        }

        void SetDestination(Vector2 world)
        {
            destination = world;
            pathIndex = 0;
            path.Clear();
            hasDestination = Navigator != null && Navigator.FindPath(self.Position, world, rawPath);
            if (!hasDestination) return;

            // String-pulling: skip waypoints that are directly reachable.
            Vector2 anchor = self.Position;
            int i = 0;
            while (i < rawPath.Count)
            {
                int best = i;
                for (int j = Mathf.Min(rawPath.Count - 1, i + 12); j > i; j--)
                {
                    if (IsClear(anchor, rawPath[j])) { best = j; break; }
                }
                path.Add(rawPath[best]);
                anchor = rawPath[best];
                i = best + 1;
            }
        }

        static bool IsClear(Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return true;
            return Physics2D.CircleCast(a, PathClearance, d / len, len, GameLayers.MoveBlockMask).collider == null;
        }

        Vector2 FollowPath(Vector2 pos)
        {
            if (!hasDestination) return Vector2.zero;
            while (pathIndex < path.Count && (path[pathIndex] - pos).sqrMagnitude < WaypointReach * WaypointReach)
                pathIndex++;
            if (pathIndex >= path.Count)
            {
                hasDestination = false;
                return Vector2.zero;
            }
            return (path[pathIndex] - pos).normalized;
        }

        Vector2 MoveOrLook(Vector2 move)
        {
            if (lookOverrideTimer > 0f) return lookOverride;
            return move.sqrMagnitude > 0.01f ? move : aimDir;
        }

        void Look(Vector2 dir, float duration)
        {
            if (dir.sqrMagnitude < 1e-4f) return;
            lookOverride = dir.normalized;
            lookOverrideTimer = duration;
        }
    }
}
