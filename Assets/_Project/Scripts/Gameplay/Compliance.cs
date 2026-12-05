using System;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// "Police! Get on the ground!": an officer's shout asks every visible suspect and civilian
    /// within range to comply. Each AI decides with <see cref="IComplianceAgent.OnShoutedAt"/>.
    /// </summary>
    public static class Compliance
    {
        public const float ShoutRange = 10f;
        public const float ShoutNoiseRadius = 12f;

        public static event Action<Soldier> Shouted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Shouted = null; }

        public static void Shout(Soldier officer)
        {
            NoiseSystem.Emit(officer.Position, ShoutNoiseRadius, officer, NoiseKind.Shout);
            Shouted?.Invoke(officer);

            Soldier[] snapshot = Soldier.All.ToArray();
            foreach (Soldier s in snapshot)
            {
                if (!s.IsAlive || s.Team == officer.Team || s.Status != SoldierStatus.Active) continue;
                if ((s.Position - officer.Position).sqrMagnitude > ShoutRange * ShoutRange) continue;
                if (!Vision.CanSee(officer, s.Position)) continue;
                var agent = s.GetComponent<IComplianceAgent>();
                agent?.OnShoutedAt(officer);
            }
        }

        /// <summary>Officers that can see <paramref name="target"/> and are pointing a weapon at it.</summary>
        public static int OfficersCovering(Soldier target, float maxDistance = 12f)
        {
            int n = 0;
            foreach (Soldier s in Soldier.All)
            {
                if (!s.IsAlive || s.Team != Team.Police || s.Status != SoldierStatus.Active) continue;
                Vector2 to = target.Position - s.Position;
                float d = to.magnitude;
                if (d > maxDistance || d < 0.01f) continue;
                if (Vector2.Angle(s.Facing, to) > 25f) continue;
                if (!Vision.CanSee(s, target.Position)) continue;
                n++;
            }
            return n;
        }
    }

    /// <summary>Context actions: restrain a compliant person, open / close / breach doors.</summary>
    public static class Interaction
    {
        public const float RestrainRange = 1.3f;
        public const float RestrainTime = 1.1f;
        public const float DoorRange = 1.5f;

        /// <summary>Closest surrendered or stunned non-officer within reach.</summary>
        public static Soldier FindRestrainTarget(Soldier officer)
        {
            Soldier best = null;
            float bestD = RestrainRange * RestrainRange;
            foreach (Soldier s in Soldier.All)
            {
                if (s == officer || !s.IsAlive || s.Team == officer.Team) continue;
                if (s.Status == SoldierStatus.Restrained) continue;
                if (s.Status != SoldierStatus.Surrendered && !s.IsStunned) continue;
                float d = (s.Position - officer.Position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        /// <summary>Closest door within reach, preferring the one in front.</summary>
        public static Door FindDoor(Soldier s)
        {
            Door best = null;
            float bestScore = float.MaxValue;
            foreach (Door d in Door.All)
            {
                Vector2 to = d.Center - s.Position;
                float dist = to.magnitude;
                if (dist > DoorRange) continue;
                float facingPenalty = dist > 0.01f && Vector2.Dot(s.Facing, to / dist) < -0.2f ? 1f : 0f;
                float score = dist + facingPenalty;
                if (score < bestScore) { bestScore = score; best = d; }
            }
            return best;
        }

        /// <summary>Label for the USE button, or null when there is nothing to do.</summary>
        public static string Prompt(Soldier s)
        {
            if (s == null || !s.CanAct) return null;
            if (FindRestrainTarget(s) != null) return "ALGEMAR";
            Door d = FindDoor(s);
            if (d == null) return null;
            if (d.IsOpen) return "FECHAR";
            return d.IsLocked ? "ARROMBAR" : "ABRIR";
        }
    }
}
