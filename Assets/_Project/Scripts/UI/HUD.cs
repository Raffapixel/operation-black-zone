using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BlackZone
{
    /// <summary>
    /// In-match HUD + pre-match loadout screen + results screen, built in code.
    /// Reads simulation state; the only things it writes are UI events (deploy, restart, buttons).
    /// </summary>
    public sealed class HUD : MonoBehaviour
    {
        public VirtualJoystick MoveStick { get; private set; }
        public VirtualJoystick AimStick { get; private set; }

        public event Action<WeaponStats> DeployRequested;
        public event Action RestartRequested;

        public Soldier Spectating { get; set; }

        TeamDeathmatchMode mode;
        PlayerInputSource input;
        Camera cam;
        RectTransform canvasRT, safe, touchRoot;

        Text scoreA, scoreB, timerText, centerText, ammoText, weaponText, vitalsText, grenadeLabel;
        Image hpFill, armorFill, reloadFill, damageFlash;
        RectTransform hitMarker, damagePivot;
        Image[] hitMarkerBars;
        Image damageArrow;
        float hitAlpha, flashAlpha, arrowAlpha;

        const int FeedSize = 5;
        readonly Text[] feed = new Text[FeedSize];
        readonly float[] feedTime = new float[FeedSize];

        GameObject lobby, results;
        Text resultTitle, resultVanguard, resultIronCrest;
        readonly List<KeyValuePair<Outline, WeaponStats>> loadoutCards = new List<KeyValuePair<Outline, WeaponStats>>();
        WeaponStats selected = WeaponCatalog.All[0];

        int lastA = -1, lastB = -1, lastSeconds = -1, lastAmmo = -1, lastReserve = -1, lastHp = -1, lastArmor = -1, lastGrenades = -1;
        string lastWeapon;

        static readonly string VanguardHex = "#" + ColorUtility.ToHtmlStringRGB(ProceduralArt.VanguardAccent);
        static readonly string IronCrestHex = "#" + ColorUtility.ToHtmlStringRGB(ProceduralArt.IronCrestAccent);

        public static HUD Create(TeamDeathmatchMode mode, PlayerInputSource input, Camera cam)
        {
            Canvas canvas = UIFactory.CreateCanvas("HUD", 10);
            var hud = canvas.gameObject.AddComponent<HUD>();
            hud.mode = mode;
            hud.input = input;
            hud.cam = cam;
            hud.Build((RectTransform)canvas.transform);
            return hud;
        }

        // ================================================================== build

        void Build(RectTransform root)
        {
            canvasRT = root;

            var flash = UIFactory.Stretch("DamageFlash", root);
            damageFlash = UIFactory.AddImage(flash, new Color(0.6f, 0.05f, 0.03f, 0f));

            safe = UIFactory.Stretch("SafeArea", root);
            safe.gameObject.AddComponent<SafeArea>();

            BuildTouchControls();
            BuildTopBar();
            BuildFeed();
            BuildVitals();
            BuildIndicators(root);

            centerText = UIFactory.Label("Center", safe, "", 38, TextAnchor.MiddleCenter, UIFactory.Frame,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 170), new Vector2(900, 120));
            centerText.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.8f);

            BuildLobby(root);
            BuildResults(root);

            mode.KillReported += OnKill;
            Soldier.AnyDamaged += OnDamaged;
        }

        void OnDestroy()
        {
            if (mode != null) mode.KillReported -= OnKill;
            Soldier.AnyDamaged -= OnDamaged;
        }

        void BuildTouchControls()
        {
            touchRoot = UIFactory.Stretch("Touch", safe);

            MoveStick = MakeStick("MoveZone", new Vector2(0f, 0f), new Vector2(0.45f, 0.8f), new Vector2(0.28f, 0.3f));
            AimStick = MakeStick("AimZone", new Vector2(0.55f, 0f), new Vector2(1f, 0.8f), new Vector2(0.7f, 0.3f));

            // Buttons after the zones so they sit on top and win the raycast.
            UIFactory.MakeButton("Reload", touchRoot, "RELOAD", 20, new Vector2(1f, 0f), new Vector2(-115f, 560f), new Vector2(130f, 130f),
                () => input.QueueReload(), ProceduralArt.Circle);
            var g = UIFactory.MakeButton("Grenade", touchRoot, "FRAG", 20, new Vector2(1f, 0f), new Vector2(-285f, 600f), new Vector2(130f, 130f),
                () => input.QueueGrenade(), ProceduralArt.Circle);
            grenadeLabel = g.GetComponentInChildren<Text>();
        }

        VirtualJoystick MakeStick(string name, Vector2 min, Vector2 max, Vector2 rest)
        {
            var zone = UIFactory.MakeRect(name, touchRoot, min, max, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            zone.offsetMin = zone.offsetMax = Vector2.zero;
            UIFactory.AddImage(zone, new Color(1f, 1f, 1f, 0f), null, true); // invisible touch catcher

            var b = UIFactory.MakeRect("Base", zone, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240f, 240f));
            UIFactory.AddImage(b, new Color(0.85f, 0.85f, 0.75f, 0.2f), ProceduralArt.Ring);
            var k = UIFactory.MakeRect("Knob", b, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110f, 110f));
            UIFactory.AddImage(k, new Color(0.85f, 0.82f, 0.7f, 0.4f), ProceduralArt.Circle);

            var stick = zone.gameObject.AddComponent<VirtualJoystick>();
            stick.Zone = zone;
            stick.Base = b;
            stick.Knob = k;
            stick.RestFraction = rest;
            stick.Radius = 110f;
            return stick;
        }

        void BuildTopBar()
        {
            var bar = UIFactory.MakeRect("ScoreBar", safe, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(600, 84));
            UIFactory.Panel(bar);
            scoreA = UIFactory.Label("ScoreA", bar, "", 40, TextAnchor.MiddleLeft, UIFactory.TextMain,
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(200, 80));
            scoreB = UIFactory.Label("ScoreB", bar, "", 40, TextAnchor.MiddleRight, UIFactory.TextMain,
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-22, 0), new Vector2(200, 80));
            timerText = UIFactory.Label("Timer", bar, "", 36, TextAnchor.MiddleCenter, UIFactory.Frame,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160, 80));
            UIFactory.Label("Goal", safe, $"TEAM DEATHMATCH · FIRST TO {mode.ScoreToWin}", 18, TextAnchor.MiddleCenter, UIFactory.TextDim,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -102), new Vector2(600, 24));
        }

        void BuildFeed()
        {
            for (int i = 0; i < FeedSize; i++)
            {
                feed[i] = UIFactory.Label("Feed" + i, safe, "", 22, TextAnchor.MiddleRight, UIFactory.TextMain,
                    new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -20 - i * 34), new Vector2(640, 30));
                feed[i].gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.9f);
                feedTime[i] = -99f;
            }
        }

        void BuildVitals()
        {
            Vector2 bc = new Vector2(0.5f, 0f);
            vitalsText = UIFactory.Label("Vitals", safe, "", 22, TextAnchor.MiddleCenter, UIFactory.TextMain,
                bc, bc, new Vector2(0.5f, 0f), new Vector2(0, 82), new Vector2(380, 28));
            vitalsText.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.9f);
            hpFill = UIFactory.Bar("HP", safe, bc, new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(380, 26), new Color(0.56f, 0.76f, 0.44f));
            armorFill = UIFactory.Bar("Armor", safe, bc, new Vector2(0.5f, 0f), new Vector2(0, 28), new Vector2(380, 18), new Color(0.5f, 0.7f, 0.9f));

            weaponText = UIFactory.Label("Weapon", safe, "", 18, TextAnchor.LowerLeft, UIFactory.TextDim,
                bc, bc, new Vector2(0f, 0f), new Vector2(215, 80), new Vector2(300, 24));
            ammoText = UIFactory.Label("Ammo", safe, "", 40, TextAnchor.LowerLeft, UIFactory.TextMain,
                bc, bc, new Vector2(0f, 0f), new Vector2(215, 30), new Vector2(300, 50));
            ammoText.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.9f);
            reloadFill = UIFactory.Bar("Reload", safe, bc, new Vector2(0f, 0f), new Vector2(215, 22), new Vector2(180, 8), UIFactory.Frame);
        }

        void BuildIndicators(RectTransform root)
        {
            hitMarker = UIFactory.MakeRect("HitMarker", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
            hitMarkerBars = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                float a = 45f + i * 90f;
                Vector2 dir = MathUtil.FromAngle(a);
                var bar = UIFactory.MakeRect("Tick", hitMarker, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dir * 14f, new Vector2(14, 3));
                bar.localRotation = Quaternion.Euler(0, 0, a);
                hitMarkerBars[i] = UIFactory.AddImage(bar, Color.white, ProceduralArt.Square);
            }

            damagePivot = UIFactory.MakeRect("DamagePivot", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var arrow = UIFactory.MakeRect("Arrow", damagePivot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 210), new Vector2(110, 14));
            damageArrow = UIFactory.AddImage(arrow, new Color(1f, 0.25f, 0.15f, 0f), ProceduralArt.Square);
        }

        void BuildLobby(RectTransform root)
        {
            var panel = UIFactory.Stretch("Lobby", root);
            UIFactory.AddImage(panel, new Color(0.02f, 0.025f, 0.025f, 0.94f), null, true);
            lobby = panel.gameObject;
            Vector2 c = new Vector2(0.5f, 0.5f);

            UIFactory.Label("Title", panel, "OPERATION: BLACK ZONE", 64, TextAnchor.MiddleCenter, UIFactory.Frame, c, c, c, new Vector2(0, 360), new Vector2(1400, 80));
            UIFactory.Label("Sub", panel, "TEAM DEATHMATCH  ·  5 v 5  ·  FACILITY KILO  ·  VS AI", 24, TextAnchor.MiddleCenter, UIFactory.TextDim, c, c, c, new Vector2(0, 300), new Vector2(1400, 30));
            UIFactory.Label("Select", panel, "SELECT PRIMARY", 22, TextAnchor.MiddleCenter, UIFactory.Olive, c, c, c, new Vector2(0, 225), new Vector2(600, 30));

            for (int i = 0; i < WeaponCatalog.All.Length; i++)
            {
                WeaponStats w = WeaponCatalog.All[i];
                int col = i % 3, row = i / 3;
                string label = $"<b>{w.displayName.ToUpperInvariant()}</b>\n<size=17>{ClassName(w.weaponClass)}  ·  DMG {w.damage * Mathf.Max(1, w.pellets):0}  ·  {w.roundsPerMinute:0} RPM  ·  MAG {w.magazineSize}</size>";
                var b = UIFactory.MakeButton("Card" + i, panel, label, 26, c, new Vector2(-400 + col * 400, 120 - row * 140), new Vector2(380, 120), null);
                var outline = b.GetComponent<Outline>();
                loadoutCards.Add(new KeyValuePair<Outline, WeaponStats>(outline, w));
                b.onClick.AddListener(() => Select(w));
            }
            Select(selected);

            UIFactory.MakeButton("Deploy", panel, "<b>DEPLOY</b>", 40, c, new Vector2(0, -190), new Vector2(380, 96),
                () => DeployRequested?.Invoke(selected));

            UIFactory.Label("Help", panel,
                "TOUCH  —  left stick: move (light push = silent sneak)  ·  right stick: aim, push past half to fire\n" +
                "PC  —  WASD move · mouse aim/fire · Shift sneak · R reload · G grenade · 1-6 swap weapon · F1 toggle touch controls\n" +
                "Enemies are only visible in your light cone. Red rings = enemy sounds. Firing reveals you.",
                19, TextAnchor.MiddleCenter, UIFactory.TextDim, c, c, c, new Vector2(0, -330), new Vector2(1700, 110));
        }

        void BuildResults(RectTransform root)
        {
            var panel = UIFactory.Stretch("Results", root);
            UIFactory.AddImage(panel, new Color(0.02f, 0.025f, 0.025f, 0.92f), null, true);
            results = panel.gameObject;
            Vector2 c = new Vector2(0.5f, 0.5f);

            resultTitle = UIFactory.Label("Title", panel, "", 60, TextAnchor.MiddleCenter, UIFactory.Frame, c, c, c, new Vector2(0, 360), new Vector2(1400, 80));
            resultVanguard = UIFactory.Label("Vanguard", panel, "", 26, TextAnchor.UpperLeft, UIFactory.TextMain, c, c, new Vector2(0.5f, 1f), new Vector2(-420, 270), new Vector2(760, 420));
            resultIronCrest = UIFactory.Label("IronCrest", panel, "", 26, TextAnchor.UpperLeft, UIFactory.TextMain, c, c, new Vector2(0.5f, 1f), new Vector2(420, 270), new Vector2(760, 420));
            resultVanguard.horizontalOverflow = resultIronCrest.horizontalOverflow = HorizontalWrapMode.Wrap;

            UIFactory.MakeButton("Again", panel, "<b>REDEPLOY</b>", 36, c, new Vector2(0, -340), new Vector2(380, 90), () => RestartRequested?.Invoke());
            results.SetActive(false);
        }

        static string ClassName(WeaponClass c)
        {
            switch (c)
            {
                case WeaponClass.AssaultRifle: return "RIFLE";
                case WeaponClass.LMG: return "LMG";
                case WeaponClass.SMG: return "SMG";
                default: return c.ToString().ToUpperInvariant();
            }
        }

        void Select(WeaponStats w)
        {
            selected = w;
            foreach (var kv in loadoutCards)
            {
                bool on = kv.Value == w;
                kv.Key.effectColor = on ? UIFactory.Frame : new Color(0.35f, 0.35f, 0.3f, 0.6f);
                kv.Key.effectDistance = on ? new Vector2(4f, -4f) : new Vector2(1.5f, -1.5f);
            }
        }

        // ================================================================== runtime

        public void SetTouchControls(bool on) => touchRoot.gameObject.SetActive(on);
        public void ShowLobby(bool on) => lobby.SetActive(on);
        public void HideResults() => results.SetActive(false);

        void OnKill(Soldier killer, Soldier victim, string source)
        {
            for (int i = FeedSize - 1; i > 0; i--)
            {
                feed[i].text = feed[i - 1].text;
                feedTime[i] = feedTime[i - 1];
            }
            string v = Name(victim);
            feed[0].text = killer == null || killer == victim
                ? $"{v}  <color=#9a9a90>[{source}]</color>"
                : $"{Name(killer)}  <color=#9a9a90>[{source}]</color>  {v}";
            feedTime[0] = Time.time;
        }

        static string Name(Soldier s)
        {
            string hex = s.Team == Team.Vanguard ? VanguardHex : IronCrestHex;
            string n = s.IsLocalPlayer ? "<b>" + s.Callsign + "</b>" : s.Callsign;
            return $"<color={hex}>{n}</color>";
        }

        void OnDamaged(Soldier victim, DamageInfo info)
        {
            Soldier local = Soldier.Local;
            if (local == null) return;

            if (info.Attacker == local && victim != local)
            {
                hitAlpha = 1f;
                bool killed = victim.Health <= 0f; // fired before the death is applied
                foreach (var b in hitMarkerBars) b.color = killed ? new Color(1f, 0.3f, 0.2f) : Color.white;
                Vector2 screen = cam.WorldToScreenPoint(victim.transform.position);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRT, screen, null, out Vector2 local2))
                    hitMarker.anchoredPosition = local2;
            }

            if (victim == local)
            {
                flashAlpha = Mathf.Min(0.35f, flashAlpha + info.Amount / 150f);
                Vector2 dir = info.Origin - local.Position;
                if (dir.sqrMagnitude > 0.01f)
                {
                    damagePivot.localRotation = Quaternion.Euler(0, 0, MathUtil.Angle(dir) - 90f);
                    arrowAlpha = 1f;
                }
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Soldier local = Soldier.Local;

            // Score & timer (texts only rebuilt when values change: no per-frame garbage).
            int a = mode.ScoreOf(Team.Vanguard), b = mode.ScoreOf(Team.IronCrest);
            if (a != lastA) { lastA = a; scoreA.text = $"<size=16><color={VanguardHex}>VANGUARD</color></size>\n{a}"; }
            if (b != lastB) { lastB = b; scoreB.text = $"<size=16><color={IronCrestHex}>IRON CREST</color></size>\n{b}"; }
            int secs = Mathf.CeilToInt(mode.TimeLeft);
            if (secs != lastSeconds) { lastSeconds = secs; timerText.text = $"{secs / 60}:{secs % 60:00}"; }

            if (local != null)
            {
                int hp = Mathf.CeilToInt(local.Health), ar = Mathf.CeilToInt(local.Armor);
                if (hp != lastHp || ar != lastArmor)
                {
                    lastHp = hp; lastArmor = ar;
                    vitalsText.text = $"{hp} <size=15>HP</size>   ·   {ar} <size=15>ARMOR</size>";
                }
                hpFill.fillAmount = local.Health / Soldier.MaxHealth;
                armorFill.fillAmount = local.Armor / 100f;

                WeaponState ws = local.Weapon.State;
                if (ws.Ammo != lastAmmo || ws.Reserve != lastReserve)
                {
                    lastAmmo = ws.Ammo; lastReserve = ws.Reserve;
                    string col = ws.Ammo <= ws.Stats.magazineSize / 4 ? "#e0553f" : "#e0e4d6";
                    ammoText.text = $"<color={col}>{ws.Ammo}</color> <size=24>/ {ws.Reserve}</size>";
                }
                if (lastWeapon != ws.Stats.displayName)
                {
                    lastWeapon = ws.Stats.displayName;
                    weaponText.text = lastWeapon.ToUpperInvariant();
                }
                reloadFill.fillAmount = ws.IsReloading ? ws.ReloadProgress : 0f;
                if (local.Grenades != lastGrenades)
                {
                    lastGrenades = local.Grenades;
                    grenadeLabel.text = $"FRAG\n<size=26>{local.Grenades}</size>";
                }
            }

            // Centre message.
            string msg = "";
            switch (mode.CurrentPhase)
            {
                case TeamDeathmatchMode.Phase.Countdown:
                    msg = $"DEPLOYING IN {Mathf.CeilToInt(mode.CountdownLeft)}";
                    break;
                case TeamDeathmatchMode.Phase.Live:
                    if (local != null && !local.IsAlive)
                    {
                        msg = $"K.I.A.  —  REDEPLOY IN {mode.RespawnIn(local):0.0}";
                        if (Spectating != null && Spectating != local)
                            msg += $"\n<size=22>SPECTATING  {Spectating.Callsign}</size>";
                    }
                    break;
            }
            if (centerText.text != msg) centerText.text = msg;

            // Feed fade.
            for (int i = 0; i < FeedSize; i++)
            {
                float age = Time.time - feedTime[i];
                var c = feed[i].color;
                c.a = Mathf.Clamp01(1f - (age - 5f) / 1.5f);
                feed[i].color = c;
            }

            // Indicators.
            hitAlpha = Mathf.MoveTowards(hitAlpha, 0f, dt * 4f);
            foreach (var bar in hitMarkerBars) { var c = bar.color; c.a = hitAlpha; bar.color = c; }
            flashAlpha = Mathf.MoveTowards(flashAlpha, local != null && local.IsAlive && local.Health < 35f ? 0.12f : 0f, dt * 0.8f);
            damageFlash.color = new Color(0.6f, 0.05f, 0.03f, flashAlpha);
            arrowAlpha = Mathf.MoveTowards(arrowAlpha, 0f, dt * 1.2f);
            damageArrow.color = new Color(1f, 0.25f, 0.15f, arrowAlpha);

            if (mode.CurrentPhase == TeamDeathmatchMode.Phase.Ended && !results.activeSelf) ShowResults();
        }

        void ShowResults()
        {
            Team? w = mode.Winner;
            Soldier local = Soldier.Local;
            if (w == null) resultTitle.text = "DRAW";
            else if (local != null && w == local.Team) resultTitle.text = "MISSION COMPLETE  —  VICTORY";
            else resultTitle.text = "MISSION FAILED  —  DEFEAT";

            resultVanguard.text = Table(Team.Vanguard);
            resultIronCrest.text = Table(Team.IronCrest);
            results.SetActive(true);
        }

        string Table(Team t)
        {
            var list = new List<Soldier>();
            foreach (var s in Soldier.All) if (s.Team == t) list.Add(s);
            list.Sort((x, y) => mode.StatsOf(y).Kills.CompareTo(mode.StatsOf(x).Kills));

            string hex = t == Team.Vanguard ? VanguardHex : IronCrestHex;
            var sb = new System.Text.StringBuilder();
            sb.Append($"<color={hex}><b>{(t == Team.Vanguard ? "VANGUARD" : "IRON CREST")}   {mode.ScoreOf(t)}</b></color>\n");
            sb.Append("<color=#9a9a90><size=20>CALLSIGN                    K      D      DMG</size></color>\n");
            foreach (var s in list)
            {
                var st = mode.StatsOf(s);
                string name = s.Callsign.Length > 22 ? s.Callsign.Substring(0, 22) : s.Callsign;
                string line = $"{name,-24}{st.Kills,5}{st.Deaths,7}{Mathf.RoundToInt(st.Damage),9}";
                sb.Append(s.IsLocalPlayer ? $"<color=#e8c66a>{line}</color>\n" : line + "\n");
            }
            return sb.ToString();
        }
    }
}
