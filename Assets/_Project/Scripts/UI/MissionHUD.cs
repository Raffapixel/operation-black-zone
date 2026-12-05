using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BlackZone
{
    /// <summary>
    /// In-mission HUD: touch controls, objectives, squad status and orders, event feed, vitals,
    /// ammo, context prompt with hold progress, hit/damage indicators, flashbang whiteout.
    /// Reads simulation state; writes only through <see cref="PlayerInputSource"/> and squad orders.
    /// </summary>
    public sealed class MissionHUD : MonoBehaviour
    {
        public VirtualJoystick MoveStick { get; private set; }
        public VirtualJoystick AimStick { get; private set; }

        MissionDirector director;
        PlayerInputSource input;
        Camera cam;
        RectTransform canvasRT, safe, touchRoot;
        HoldButton useButton;

        Text objectives, vitals, ammo, weaponName, prompt, tacticalLabel, orderLabel, stunText;
        Image hpFill, armorFill, reloadFill, holdFill, damageFlash, whiteout;
        RectTransform hitMarker, damagePivot, holdBar;
        Image[] hitBars;
        Image damageArrow;
        float hitAlpha, flashAlpha, arrowAlpha, whiteAlpha;

        const int FeedSize = 5;
        readonly Text[] feed = new Text[FeedSize];
        readonly float[] feedTime = new float[FeedSize];
        readonly List<Text> squadLines = new List<Text>();

        int lastAmmo = -1, lastReserve = -1, lastHp = -1, lastArmor = -1, lastGrenades = -1, lastSecSus = -1, lastSecCiv = -1, lastSeconds = -1;
        WeaponStats lastWeapon;
        string lastPrompt = "?";

        public static MissionHUD Create(MissionDirector director, PlayerInputSource input, Camera cam)
        {
            Canvas canvas = UIFactory.CreateCanvas("MissionHUD", 10);
            var hud = canvas.gameObject.AddComponent<MissionHUD>();
            hud.director = director;
            hud.input = input;
            hud.cam = cam;
            hud.Build((RectTransform)canvas.transform);
            return hud;
        }

        void Build(RectTransform root)
        {
            canvasRT = root;
            damageFlash = UIFactory.AddImage(UIFactory.Stretch("DamageFlash", root), new Color(0.6f, 0.05f, 0.03f, 0f));

            safe = UIFactory.Stretch("SafeArea", root);
            safe.gameObject.AddComponent<SafeArea>();

            BuildTouch();
            BuildTop();
            BuildBottom();
            BuildIndicators(root);

            whiteout = UIFactory.AddImage(UIFactory.Stretch("Whiteout", root), new Color(1f, 1f, 0.97f, 0f));
            stunText = UIFactory.Label("Stun", root, "", 34, TextAnchor.MiddleCenter, new Color(0.2f, 0.2f, 0.2f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 140), new Vector2(800, 60));

            director.Feed += OnFeed;
            Soldier.AnyDamaged += OnDamaged;
            Soldier.AnyStunned += OnStunned;
            OfficerAI.OrderChanged += OnOrder;
            OnOrder(OfficerAI.SquadOrder);
        }

        void OnDestroy()
        {
            if (director != null) director.Feed -= OnFeed;
            Soldier.AnyDamaged -= OnDamaged;
            Soldier.AnyStunned -= OnStunned;
            OfficerAI.OrderChanged -= OnOrder;
        }

        // ------------------------------------------------------------------ build

        void BuildTouch()
        {
            touchRoot = UIFactory.Stretch("Touch", safe);
            MoveStick = MakeStick("MoveZone", new Vector2(0f, 0f), new Vector2(0.45f, 0.75f), new Vector2(0.28f, 0.32f));
            AimStick = MakeStick("AimZone", new Vector2(0.55f, 0f), new Vector2(1f, 0.75f), new Vector2(0.62f, 0.32f));

            Vector2 br = new Vector2(1f, 0f);
            Sprite circle = ProceduralArt.Circle;
            UIFactory.MakeButton("Shout", touchRoot, "<b>GRITAR</b>", 22, br, new Vector2(-110f, 520f), new Vector2(150f, 150f), () => input.QueueShout(), circle);

            var use = UIFactory.MakeButton("Use", touchRoot, "<b>USAR</b>", 22, br, new Vector2(-280f, 580f), new Vector2(150f, 150f), null, circle);
            useButton = use.gameObject.AddComponent<HoldButton>();

            UIFactory.MakeButton("Reload", touchRoot, "RECARREGAR", 16, br, new Vector2(-100f, 700f), new Vector2(115f, 115f), () => input.QueueReload(), circle);
            var tac = UIFactory.MakeButton("Tactical", touchRoot, "TÁTICO", 16, br, new Vector2(-240f, 745f), new Vector2(115f, 115f), () => input.QueueGrenade(), circle);
            tacticalLabel = tac.GetComponentInChildren<Text>();
            UIFactory.MakeButton("Swap", touchRoot, "TROCAR\nARMA", 16, br, new Vector2(-380f, 720f), new Vector2(115f, 115f), () => input.QueueSwap(), circle);
        }

        VirtualJoystick MakeStick(string name, Vector2 min, Vector2 max, Vector2 rest)
        {
            var zone = UIFactory.MakeRect(name, touchRoot, min, max, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            zone.offsetMin = zone.offsetMax = Vector2.zero;
            UIFactory.AddImage(zone, new Color(1f, 1f, 1f, 0f), null, true);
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

        void BuildTop()
        {
            Vector2 tc = new Vector2(0.5f, 1f), tl = new Vector2(0f, 1f), tr = new Vector2(1f, 1f);

            var bar = UIFactory.MakeRect("Objectives", safe, tc, tc, tc, new Vector2(0, -10), new Vector2(720, 56));
            UIFactory.Panel(bar);
            objectives = UIFactory.Label("Text", bar, "", 24, TextAnchor.MiddleCenter, UIFactory.TextMain,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Squad panel
            var squad = UIFactory.MakeRect("Squad", safe, tl, tl, tl, new Vector2(14, -10), new Vector2(330, 214));
            UIFactory.Panel(squad);
            for (int i = 0; i < 5; i++)
            {
                var t = UIFactory.Label("Member" + i, squad, "", 20, TextAnchor.MiddleLeft, UIFactory.TextMain,
                    tl, tl, tl, new Vector2(14, -10 - i * 30), new Vector2(310, 28));
                squadLines.Add(t);
            }
            var order = UIFactory.MakeButton("Order", squad, "", 18, new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(300, 40),
                () => OfficerAI.SetOrder(OfficerAI.SquadOrder == OfficerAI.Order.Follow ? OfficerAI.Order.Hold : OfficerAI.Order.Follow));
            orderLabel = order.GetComponentInChildren<Text>();

            // Feed + abort
            UIFactory.MakeButton("Abort", safe, "ABORTAR", 16, tr, new Vector2(-80, -34), new Vector2(130, 44), () => director.Abort());
            for (int i = 0; i < FeedSize; i++)
            {
                feed[i] = UIFactory.Label("Feed" + i, safe, "", 21, TextAnchor.MiddleRight, UIFactory.TextMain,
                    tr, tr, tr, new Vector2(-20, -70 - i * 30), new Vector2(640, 28));
                feed[i].gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.9f);
                feedTime[i] = -99f;
            }
        }

        void BuildBottom()
        {
            Vector2 bc = new Vector2(0.5f, 0f);
            prompt = UIFactory.Label("Prompt", safe, "", 26, TextAnchor.MiddleCenter, UIFactory.Frame,
                bc, bc, bc, new Vector2(0, 150), new Vector2(600, 34));
            prompt.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.9f);
            holdFill = UIFactory.Bar("Hold", safe, bc, bc, new Vector2(0, 126), new Vector2(240, 12), new Color(0.5f, 0.9f, 0.55f));
            holdBar = (RectTransform)holdFill.transform.parent;

            vitals = UIFactory.Label("Vitals", safe, "", 22, TextAnchor.MiddleCenter, UIFactory.TextMain, bc, bc, bc, new Vector2(0, 82), new Vector2(380, 28));
            vitals.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.9f);
            hpFill = UIFactory.Bar("HP", safe, bc, bc, new Vector2(0, 50), new Vector2(380, 26), new Color(0.56f, 0.76f, 0.44f));
            armorFill = UIFactory.Bar("Armor", safe, bc, bc, new Vector2(0, 28), new Vector2(380, 18), new Color(0.5f, 0.7f, 0.9f));

            weaponName = UIFactory.Label("Weapon", safe, "", 18, TextAnchor.LowerLeft, UIFactory.TextDim, bc, bc, new Vector2(0f, 0f), new Vector2(215, 80), new Vector2(300, 24));
            ammo = UIFactory.Label("Ammo", safe, "", 40, TextAnchor.LowerLeft, UIFactory.TextMain, bc, bc, new Vector2(0f, 0f), new Vector2(215, 30), new Vector2(300, 50));
            ammo.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.9f);
            reloadFill = UIFactory.Bar("Reload", safe, bc, new Vector2(0f, 0f), new Vector2(215, 22), new Vector2(180, 8), UIFactory.Frame);
        }

        void BuildIndicators(RectTransform root)
        {
            Vector2 c = new Vector2(0.5f, 0.5f);
            hitMarker = UIFactory.MakeRect("HitMarker", root, c, c, c, Vector2.zero, new Vector2(40, 40));
            hitBars = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                float a = 45f + i * 90f;
                var bar = UIFactory.MakeRect("Tick", hitMarker, c, c, c, MathUtil.FromAngle(a) * 14f, new Vector2(14, 3));
                bar.localRotation = Quaternion.Euler(0, 0, a);
                hitBars[i] = UIFactory.AddImage(bar, Color.white, ProceduralArt.Square);
            }
            damagePivot = UIFactory.MakeRect("DamagePivot", root, c, c, c, Vector2.zero, Vector2.zero);
            var arrow = UIFactory.MakeRect("Arrow", damagePivot, c, c, c, new Vector2(0, 210), new Vector2(110, 14));
            damageArrow = UIFactory.AddImage(arrow, new Color(1f, 0.25f, 0.15f, 0f), ProceduralArt.Square);
        }

        // ------------------------------------------------------------------ events

        public void SetTouchControls(bool on) => touchRoot.gameObject.SetActive(on);

        void OnOrder(OfficerAI.Order o)
        {
            if (orderLabel != null)
                orderLabel.text = o == OfficerAI.Order.Follow ? "EQUIPA: <b>SEGUIR</b>  (toca p/ manter)" : "EQUIPA: <b>MANTER POSIÇÃO</b>";
        }

        void OnFeed(string msg, Color color)
        {
            for (int i = FeedSize - 1; i > 0; i--)
            {
                feed[i].text = feed[i - 1].text;
                feed[i].color = feed[i - 1].color;
                feedTime[i] = feedTime[i - 1];
            }
            feed[0].text = msg;
            feed[0].color = color;
            feedTime[0] = Time.time;
        }

        void OnDamaged(Soldier victim, DamageInfo info)
        {
            Soldier local = Soldier.Local;
            if (local == null) return;
            if (info.Attacker == local && victim != local)
            {
                hitAlpha = 1f;
                bool killed = victim.Health <= 0f;
                foreach (var b in hitBars) b.color = killed ? new Color(1f, 0.3f, 0.2f) : Color.white;
                Vector2 screen = cam.WorldToScreenPoint(victim.transform.position);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRT, screen, null, out Vector2 lp))
                    hitMarker.anchoredPosition = lp;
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

        void OnStunned(Soldier s, float seconds)
        {
            if (s.IsLocalPlayer) whiteAlpha = Mathf.Max(whiteAlpha, Mathf.Clamp01(seconds / 3f));
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            float dt = Time.deltaTime;
            Soldier local = Soldier.Local;
            input.UseButtonHeld = useButton != null && useButton.IsHeld;

            int ss = director.SuspectsSecured, cs = director.CiviliansSecured, secs = Mathf.FloorToInt(director.Elapsed);
            if (ss != lastSecSus || cs != lastSecCiv || secs != lastSeconds)
            {
                lastSecSus = ss; lastSecCiv = cs; lastSeconds = secs;
                objectives.text = $"SUSPEITOS <b>{ss}/{director.Suspects.Count}</b>   ·   CIVIS <b>{cs}/{director.Civilians.Count}</b>   ·   {secs / 60:00}:{secs % 60:00}";
            }

            for (int i = 0; i < squadLines.Count; i++)
            {
                if (i >= director.Officers.Count) { squadLines[i].text = ""; continue; }
                Soldier o = director.Officers[i];
                string role = o.Operator != null ? o.Operator.RoleName : "";
                string state = !o.IsAlive ? "<color=#e0553f>ABATIDO</color>" : $"{Mathf.CeilToInt(o.Health)}";
                string name = o.IsLocalPlayer ? $"<color=#e8c66a>{o.Callsign}</color>" : o.Callsign;
                squadLines[i].text = $"{name} <size=15><color=#9a9a90>{role}</color></size>  {state}";
            }

            if (local != null)
            {
                int hp = Mathf.CeilToInt(local.Health), ar = Mathf.CeilToInt(local.Armor);
                if (hp != lastHp || ar != lastArmor)
                {
                    lastHp = hp; lastArmor = ar;
                    vitals.text = $"{hp} <size=15>VIDA</size>   ·   {ar} <size=15>COLETE</size>";
                }
                hpFill.fillAmount = local.Health / Soldier.MaxHealth;
                armorFill.fillAmount = local.MaxArmor > 0f ? local.Armor / local.MaxArmor : 0f;

                WeaponState ws = local.Weapon.State;
                if (ws.Ammo != lastAmmo || ws.Reserve != lastReserve || lastWeapon != ws.Stats)
                {
                    lastAmmo = ws.Ammo; lastReserve = ws.Reserve;
                    string col = ws.Ammo <= Mathf.Max(1, ws.Stats.magazineSize / 4) ? "#e0553f" : "#e0e4d6";
                    ammo.text = $"<color={col}>{ws.Ammo}</color> <size=24>/ {ws.Reserve}</size>";
                }
                if (lastWeapon != ws.Stats)
                {
                    lastWeapon = ws.Stats;
                    weaponName.text = ws.Stats.displayName.ToUpperInvariant() + (ws.Stats.IsNonLethal ? "  <color=#e8c66a>(NÃO LETAL)</color>" : "");
                }
                reloadFill.fillAmount = ws.IsReloading ? ws.ReloadProgress : 0f;

                if (local.Grenades != lastGrenades)
                {
                    lastGrenades = local.Grenades;
                    string t = local.Tactical == TacticalType.Smoke ? "FUMO" : "FLASH";
                    tacticalLabel.text = $"{t}\n<size=24>{local.Grenades}</size>";
                }

                string p = Interaction.Prompt(local);
                if (p != lastPrompt)
                {
                    lastPrompt = p;
                    prompt.text = p == null ? "" : $"[USAR]  {p}";
                }
                holdBar.gameObject.SetActive(local.InteractProgress > 0f);
                holdFill.fillAmount = local.InteractProgress;

                stunText.text = local.IsStunned ? "ATORDOADO" : "";
            }

            for (int i = 0; i < FeedSize; i++)
            {
                var c = feed[i].color;
                c.a = Mathf.Clamp01(1f - (Time.time - feedTime[i] - 6f) / 1.5f);
                feed[i].color = c;
            }

            hitAlpha = Mathf.MoveTowards(hitAlpha, 0f, dt * 4f);
            foreach (var bar in hitBars) { var c = bar.color; c.a = hitAlpha; bar.color = c; }
            flashAlpha = Mathf.MoveTowards(flashAlpha, local != null && local.IsAlive && local.Health < 35f ? 0.12f : 0f, dt * 0.8f);
            damageFlash.color = new Color(0.6f, 0.05f, 0.03f, flashAlpha);
            arrowAlpha = Mathf.MoveTowards(arrowAlpha, 0f, dt * 1.2f);
            damageArrow.color = new Color(1f, 0.25f, 0.15f, arrowAlpha);

            float targetWhite = local != null && local.IsStunned ? Mathf.Clamp01(local.StunTimeLeft / 2.5f) * 0.95f : 0f;
            whiteAlpha = Mathf.MoveTowards(whiteAlpha, targetWhite, dt * 0.6f);
            whiteout.color = new Color(1f, 1f, 0.97f, whiteAlpha);
        }
    }
}
