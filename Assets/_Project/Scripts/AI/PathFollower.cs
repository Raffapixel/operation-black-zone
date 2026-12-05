using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Shared AI locomotion: A* path, string-pulling, stuck recovery and door handling
    /// (reports when a closed door blocks the way so the AI can press USE).
    /// </summary>
    public sealed class PathFollower
    {
        const float WaypointReach = 0.4f;
        const float PathClearance = 0.34f;

        readonly Soldier self;
        readonly GridNavigator nav;
        readonly List<Vector2> raw = new List<Vector2>();
        readonly List<Vector2> path = new List<Vector2>();
        int index;
        float stuckTimer;
        Vector2 stuckPos;
        int stuckCount;

        public bool HasPath { get; private set; }
        public Vector2 Destination { get; private set; }

        public PathFollower(Soldier self, GridNavigator nav)
        {
            this.self = self;
            this.nav = nav;
        }

        public void Clear()
        {
            HasPath = false;
            path.Clear();
        }

        public bool SetDestination(Vector2 world)
        {
            Destination = world;
            index = 0;
            path.Clear();
            stuckCount = 0;
            HasPath = nav != null && nav.FindPath(self.Position, world, raw);
            if (!HasPath) return false;

            Vector2 anchor = self.Position;
            int i = 0;
            while (i < raw.Count)
            {
                int best = i;
                for (int j = Mathf.Min(raw.Count - 1, i + 10); j > i; j--)
                {
                    if (IsClear(anchor, raw[j])) { best = j; break; }
                }
                path.Add(raw[best]);
                anchor = raw[best];
                i = best + 1;
            }
            return true;
        }

        static bool IsClear(Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return true;
            return Physics2D.CircleCast(a, PathClearance, d / len, len, GameLayers.MoveBlockMask).collider == null;
        }

        /// <summary>Direction to move this frame (zero when arrived). <paramref name="door"/> is a closed door in the way.</summary>
        public Vector2 Tick(float dt, out Door door)
        {
            door = null;
            if (!HasPath) return Vector2.zero;
            Vector2 pos = self.Position;

            while (index < path.Count && (path[index] - pos).sqrMagnitude < WaypointReach * WaypointReach)
                index++;
            if (index >= path.Count)
            {
                HasPath = false;
                return Vector2.zero;
            }

            Vector2 dir = (path[index] - pos).normalized;

            RaycastHit2D hit = Physics2D.Raycast(pos, dir, 1.1f, GameLayers.WallMask);
            if (hit.collider != null)
            {
                var d = hit.collider.GetComponent<Door>();
                if (d != null && !d.IsOpen) door = d;
            }

            // Stuck: wanted to move, didn't.
            stuckTimer += dt;
            if (stuckTimer > 0.8f)
            {
                if ((pos - stuckPos).sqrMagnitude < 0.12f * 0.12f && door == null)
                {
                    int tries = stuckCount + 1;
                    if (tries > 3) { HasPath = false; return Vector2.zero; }
                    SetDestination(Destination);
                    stuckCount = tries; // SetDestination resets it
                }
                stuckTimer = 0f;
                stuckPos = pos;
            }
            return dir;
        }
    }

    /// <summary>Perception helpers shared by all AI.</summary>
    public static class AIUtil
    {
        /// <summary>Closest living person matching <paramref name="filter"/> that <paramref name="self"/> can see.</summary>
        public static Soldier ClosestVisible(Soldier self, Func<Soldier, bool> filter, float maxDistance = 30f)
        {
            Soldier best = null;
            float bestD = maxDistance * maxDistance;
            foreach (Soldier s in Soldier.All)
            {
                if (s == self || !s.IsAlive || !filter(s)) continue;
                float d = (s.Position - self.Position).sqrMagnitude;
                if (d >= bestD) continue;
                if (!Vision.CanSee(self, s.Position)) continue;
                best = s;
                bestD = d;
            }
            return best;
        }

        public static bool IsThreatToPolice(Soldier s) =>
            s.Team == Team.Suspects && s.Status == SoldierStatus.Active && s.Armed;

        public static bool IsActivePolice(Soldier s) =>
            s.Team == Team.Police && s.Status == SoldierStatus.Active;

        /// <summary>Aim with a wobble that shrinks as the AI tracks (returns the aim direction).</summary>
        public static Vector2 NoisyAim(Vector2 from, Soldier target, float errorDeg, float skill, float seed)
        {
            Vector2 aimPoint = target.Position + target.Velocity * Mathf.Lerp(0f, 0.12f, skill);
            float wobble = Mathf.Sin(Time.time * 2.7f + seed) * errorDeg;
            return MathUtil.Rotate((aimPoint - from).normalized, wobble);
        }
    }
}
