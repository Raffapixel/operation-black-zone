using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Team Deathmatch 5v5 rules: first to <see cref="ScoreToWin"/> kills or highest score when
    /// time runs out. Respawn after a delay at the safest team spawn. Authoritative: in
    /// multiplayer this component runs on the server only.
    /// </summary>
    public sealed class TeamDeathmatchMode : MonoBehaviour
    {
        public enum Phase { Lobby, Countdown, Live, Ended }

        public sealed class PlayerStats
        {
            public int Kills, Deaths;
            public float Damage;
        }

        public int ScoreToWin = 30;
        public float Duration = 300f;
        public float RespawnDelay = 3f;
        public float CountdownTime = 3f;

        public Phase CurrentPhase { get; private set; } = Phase.Lobby;
        public float TimeLeft { get; private set; }
        public float CountdownLeft { get; private set; }
        public Team? Winner { get; private set; }
        public int ScoreOf(Team t) => score[(int)t];
        public PlayerStats StatsOf(Soldier s) => stats.TryGetValue(s, out var p) ? p : (stats[s] = new PlayerStats());

        /// <summary>killer (may be null or the victim), victim, weapon/source name.</summary>
        public event Action<Soldier, Soldier, string> KillReported;
        public event Action MatchEnded;
        public event Action MatchStarted;

        readonly int[] score = new int[2];
        readonly Dictionary<Soldier, PlayerStats> stats = new Dictionary<Soldier, PlayerStats>();
        readonly Dictionary<Soldier, float> respawnAt = new Dictionary<Soldier, float>();
        readonly List<Soldier> dueBuffer = new List<Soldier>();
        MapLayout map;
        List<Vector2>[] spawns;

        public void Setup(MapLayout layout)
        {
            map = layout;
            spawns = new[] { layout.SpawnPoints(Team.Vanguard), layout.SpawnPoints(Team.IronCrest) };
        }

        void OnEnable()
        {
            Soldier.AnyKilled += OnKilled;
            Soldier.AnyDamaged += OnDamaged;
        }

        void OnDisable()
        {
            Soldier.AnyKilled -= OnKilled;
            Soldier.AnyDamaged -= OnDamaged;
        }

        public float RespawnIn(Soldier s) =>
            respawnAt.TryGetValue(s, out float t) ? Mathf.Max(0f, t - Time.time) : 0f;

        public void Begin()
        {
            score[0] = score[1] = 0;
            stats.Clear();
            respawnAt.Clear();
            Winner = null;
            TimeLeft = Duration;
            CountdownLeft = CountdownTime;
            CurrentPhase = Phase.Countdown;
            Soldier.SimulationEnabled = false;

            int[] next = new int[2];
            foreach (Soldier s in Soldier.All)
            {
                int t = (int)s.Team;
                List<Vector2> list = spawns[t];
                Vector2 p = list[next[t]++ % list.Count];
                s.Respawn(p, map.WorldCenter - p);
                StatsOf(s);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            switch (CurrentPhase)
            {
                case Phase.Countdown:
                    CountdownLeft -= dt;
                    if (CountdownLeft <= 0f)
                    {
                        CurrentPhase = Phase.Live;
                        Soldier.SimulationEnabled = true;
                        MatchStarted?.Invoke();
                    }
                    break;

                case Phase.Live:
                    TimeLeft -= dt;
                    if (TimeLeft <= 0f)
                    {
                        TimeLeft = 0f;
                        End();
                        break;
                    }

                    dueBuffer.Clear();
                    foreach (var kv in respawnAt)
                        if (Time.time >= kv.Value) dueBuffer.Add(kv.Key);
                    foreach (Soldier s in dueBuffer)
                    {
                        respawnAt.Remove(s);
                        Vector2 p = BestSpawn(s.Team);
                        s.Respawn(p, map.WorldCenter - p);
                    }
                    break;
            }
        }

        void OnDamaged(Soldier victim, DamageInfo info)
        {
            if (CurrentPhase != Phase.Live || info.Attacker == null || info.Attacker == victim) return;
            StatsOf(info.Attacker).Damage += info.Amount;
        }

        void OnKilled(Soldier victim, DamageInfo info)
        {
            if (CurrentPhase != Phase.Live) return;

            StatsOf(victim).Deaths++;
            Soldier killer = info.Attacker;
            if (killer != null && killer != victim && killer.Team != victim.Team)
            {
                StatsOf(killer).Kills++;
                score[(int)killer.Team]++;
            }
            KillReported?.Invoke(killer, victim, info.Source);
            respawnAt[victim] = Time.time + RespawnDelay;

            if (score[0] >= ScoreToWin || score[1] >= ScoreToWin) End();
        }

        void End()
        {
            if (CurrentPhase == Phase.Ended) return;
            CurrentPhase = Phase.Ended;
            Soldier.SimulationEnabled = false;
            Winner = score[0] > score[1] ? Team.Vanguard : score[1] > score[0] ? Team.IronCrest : (Team?)null;
            MatchEnded?.Invoke();
        }

        /// <summary>Spawn point farthest from living enemies (anti spawn-camping), skipping occupied points.</summary>
        Vector2 BestSpawn(Team team)
        {
            List<Vector2> list = spawns[(int)team];
            Vector2 best = list[0];
            float bestScore = float.MinValue;
            foreach (Vector2 p in list)
            {
                float nearestEnemy = 999f;
                bool occupied = false;
                foreach (Soldier s in Soldier.All)
                {
                    if (!s.IsAlive) continue;
                    float d = Vector2.Distance(s.Position, p);
                    if (d < 0.8f) occupied = true;
                    if (s.Team != team) nearestEnemy = Mathf.Min(nearestEnemy, d);
                }
                float sc = nearestEnemy + UnityEngine.Random.value * 2f - (occupied ? 100f : 0f);
                if (sc > bestScore) { bestScore = sc; best = p; }
            }
            return best;
        }
    }
}
