using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Hostage-rescue operation: spawns the squad, a random set of suspects, hostages and
    /// civilians, tracks objectives, judges use of force and grades the result.
    /// Authoritative: in multiplayer this runs on the server only.
    /// </summary>
    public sealed class MissionDirector : MonoBehaviour
    {
        public enum Phase { Briefing, Live, Ended }

        public sealed class Report
        {
            public bool Success;
            public string FailReason = "";
            public int SuspectsTotal, SuspectsArrested, SuspectsKilled, UnjustifiedKills;
            public int CiviliansTotal, CiviliansRescued, CiviliansKilledByPolice, CiviliansKilledBySuspects;
            public int OfficersDown;
            public float Seconds;
            public int Score, MaxScore;
            public string Grade = "F";
        }

        public int SuspectCount = 8;
        public int HostageCount = 4;
        public int CivilianCount = 3;

        public Phase CurrentPhase { get; private set; } = Phase.Briefing;
        public float Elapsed { get; private set; }
        public Report Result { get; private set; }

        public readonly List<Soldier> Officers = new List<Soldier>();
        public readonly List<Soldier> Suspects = new List<Soldier>();
        public readonly List<Soldier> Civilians = new List<Soldier>();

        /// <summary>Short status line for the HUD feed, e.g. "Suspeito detido".</summary>
        public event Action<string, Color> Feed;
        public event Action MissionEnded;

        MapLayout map;
        GridNavigator nav;
        float endTimer = -1f;
        string pendingFail;
        readonly System.Random rng = new System.Random();
        readonly HashSet<Soldier> civilianKilledByPolice = new HashSet<Soldier>();

        public void Setup(MapLayout layout, GridNavigator navigator)
        {
            map = layout;
            nav = navigator;
        }

        void OnEnable()
        {
            Soldier.AnyKilled += OnKilled;
            Soldier.AnyStatusChanged += OnStatus;
        }

        void OnDisable()
        {
            Soldier.AnyKilled -= OnKilled;
            Soldier.AnyStatusChanged -= OnStatus;
        }

        // ================================================================== spawning

        public Soldier Begin(Loadout player, IList<OperatorDefinition> squad)
        {
            List<Vector2> starts = map.Markers('O');
            Vector2 facing = Vector2.up;

            Soldier p = SpawnPerson(Team.Police, player.Operator.Callsign, true, player.Operator.Look, starts[0], facing);
            p.EquipLoadout(player);
            Officers.Add(p);

            for (int i = 0; i < squad.Count && i + 1 < starts.Count; i++)
            {
                OperatorDefinition op = squad[i];
                Soldier o = SpawnPerson(Team.Police, op.Callsign, false, op.Look, starts[i + 1], facing);
                o.EquipLoadout(Loadout.Default(op));
                var ai = o.gameObject.AddComponent<OfficerAI>();
                ai.Navigator = nav;
                ai.Leader = p;
                ai.Slot = i;
                o.Input = ai;
                Officers.Add(o);
            }

            foreach (Vector2 pos in Pick(map.Markers('S'), SuspectCount))
            {
                Soldier s = SpawnPerson(Team.Suspects, "Suspeito", false, Appearance.RandomSuspect(rng), pos, MathUtil.FromAngle(rng.Next(360)));
                s.EquipWeapons(RandomSuspectWeapon(), null, rng.NextDouble() < 0.3 ? 25f : 0f);
                var ai = s.gameObject.AddComponent<SuspectAI>();
                ai.Navigator = nav;
                ai.Skill = 0.3f + (float)rng.NextDouble() * 0.45f;
                s.Input = ai;
                Suspects.Add(s);
            }

            foreach (Vector2 pos in Pick(map.Markers('H'), HostageCount)) SpawnCivilian(pos, true);
            foreach (Vector2 pos in Pick(map.Markers('C'), CivilianCount)) SpawnCivilian(pos, false);

            Elapsed = 0f;
            CurrentPhase = Phase.Live;
            Soldier.SimulationEnabled = true;
            Feed?.Invoke("Operação iniciada. Entrem pela porta principal ou pelas laterais.", UIFactory.Frame);
            return p;
        }

        void SpawnCivilian(Vector2 pos, bool hostage)
        {
            Soldier c = SpawnPerson(Team.Civilians, hostage ? "Refém" : "Civil", false, Appearance.RandomCivilian(rng), pos, MathUtil.FromAngle(rng.Next(360)));
            c.EquipWeapons(WeaponCatalog.Unarmed, null);
            var ai = c.gameObject.AddComponent<CivilianAI>();
            ai.Navigator = nav;
            ai.IsHostage = hostage;
            c.Input = ai;
            Civilians.Add(c);
        }

        Soldier SpawnPerson(Team team, string name, bool local, Appearance look, Vector2 pos, Vector2 facing)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var s = go.AddComponent<Soldier>();
            s.Init(team, name, local, look);
            s.PlaceAt(pos, facing);
            SoldierView.Create(s, Team.Police);
            return s;
        }

        WeaponStats RandomSuspectWeapon()
        {
            double r = rng.NextDouble();
            if (r < 0.3) return WeaponCatalog.Primary(WeaponClass.AssaultRifle);
            if (r < 0.55) return WeaponCatalog.Primary(WeaponClass.SMG);
            if (r < 0.7) return WeaponCatalog.Primary(WeaponClass.Shotgun);
            return WeaponCatalog.Secondaries[rng.Next(2)]; // pistols
        }

        List<Vector2> Pick(List<Vector2> pool, int count)
        {
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
            if (pool.Count > count) pool.RemoveRange(count, pool.Count - count);
            return pool;
        }

        // ================================================================== tracking

        void OnKilled(Soldier victim, DamageInfo info)
        {
            if (CurrentPhase != Phase.Live) return;
            Soldier killer = info.Attacker;
            bool byPolice = killer != null && killer.Team == Team.Police;

            switch (victim.Team)
            {
                case Team.Suspects:
                    bool justified = victim.StatusAtDeath == SoldierStatus.Active && victim.ArmedAtDeath;
                    if (byPolice && !justified) Feed?.Invoke("USO DE FORÇA NÃO AUTORIZADO", UIFactory.Danger);
                    else Feed?.Invoke("Suspeito neutralizado", UIFactory.TextMain);
                    break;
                case Team.Civilians:
                    if (byPolice) civilianKilledByPolice.Add(victim);
                    Feed?.Invoke(byPolice ? "CIVIL ABATIDO PELA POLÍCIA" : "Civil morto por um suspeito", UIFactory.Danger);
                    break;
                case Team.Police:
                    Feed?.Invoke($"{victim.Callsign} abatido!", UIFactory.Danger);
                    if (victim.IsLocalPlayer) { pendingFail = "Foste abatido."; endTimer = 2.5f; }
                    break;
            }
        }

        void OnStatus(Soldier s, SoldierStatus status, Soldier by)
        {
            if (CurrentPhase != Phase.Live) return;
            if (status == SoldierStatus.Surrendered)
                Feed?.Invoke(s.Team == Team.Suspects ? "Suspeito rendeu-se: algema-o" : "Civil cooperante: algema-o", new Color(1f, 0.85f, 0.3f));
            else if (status == SoldierStatus.Restrained)
                Feed?.Invoke(s.Team == Team.Suspects ? "Suspeito detido" : "Civil em segurança", new Color(0.5f, 0.9f, 0.55f));
            else if (status == SoldierStatus.Active && s.Team == Team.Suspects)
                Feed?.Invoke("O suspeito fingiu render-se!", UIFactory.Danger);
        }

        public int SuspectsSecured
        {
            get
            {
                int n = 0;
                foreach (var s in Suspects) if (!s.IsAlive || s.Status == SoldierStatus.Restrained) n++;
                return n;
            }
        }

        public int CiviliansSecured
        {
            get
            {
                int n = 0;
                foreach (var c in Civilians) if (!c.IsAlive || c.Status == SoldierStatus.Restrained) n++;
                return n;
            }
        }

        void Update()
        {
            if (CurrentPhase != Phase.Live) return;
            Elapsed += Time.deltaTime;

            if (endTimer > 0f)
            {
                endTimer -= Time.deltaTime;
                if (endTimer <= 0f) End(pendingFail);
                return;
            }

            if (SuspectsSecured == Suspects.Count && CiviliansSecured == Civilians.Count)
            {
                Feed?.Invoke("Edifício seguro. Missão concluída.", new Color(0.5f, 0.9f, 0.55f));
                pendingFail = null;
                endTimer = 2f;
            }
        }

        public void Abort() => End("Operação abortada.");

        void End(string failReason)
        {
            if (CurrentPhase == Phase.Ended) return;
            CurrentPhase = Phase.Ended;
            Soldier.SimulationEnabled = false;
            Result = BuildReport(failReason);
            MissionEnded?.Invoke();
        }

        Report BuildReport(string failReason)
        {
            var r = new Report { Seconds = Elapsed, SuspectsTotal = Suspects.Count, CiviliansTotal = Civilians.Count };

            foreach (var s in Suspects)
            {
                if (s.IsAlive && s.Status == SoldierStatus.Restrained) r.SuspectsArrested++;
                else if (!s.IsAlive)
                {
                    r.SuspectsKilled++;
                    if (!(s.StatusAtDeath == SoldierStatus.Active && s.ArmedAtDeath)) r.UnjustifiedKills++;
                }
            }
            foreach (var c in Civilians)
            {
                if (c.IsAlive && c.Status == SoldierStatus.Restrained) r.CiviliansRescued++;
                else if (!c.IsAlive)
                {
                    if (civilianKilledByPolice.Contains(c)) r.CiviliansKilledByPolice++;
                    else r.CiviliansKilledBySuspects++;
                }
            }
            foreach (var o in Officers) if (!o.IsAlive) r.OfficersDown++;

            r.Success = failReason == null;
            r.FailReason = failReason ?? "";

            r.MaxScore = r.SuspectsTotal * 10 + r.CiviliansTotal * 10 + 20;
            int score = r.SuspectsArrested * 10 + (r.SuspectsKilled - r.UnjustifiedKills) * 5 - r.UnjustifiedKills * 15
                        + r.CiviliansRescued * 10 - r.CiviliansKilledByPolice * 25 - r.CiviliansKilledBySuspects * 5
                        - r.OfficersDown * 10 + (r.Success ? 20 : 0);
            r.Score = Mathf.Clamp(score, 0, r.MaxScore);
            float pct = r.MaxScore > 0 ? (float)r.Score / r.MaxScore : 0f;
            r.Grade = !r.Success ? "F" : pct >= 0.95f ? "S" : pct >= 0.85f ? "A" : pct >= 0.7f ? "B" : pct >= 0.55f ? "C" : pct >= 0.4f ? "D" : "F";
            return r;
        }
    }
}
