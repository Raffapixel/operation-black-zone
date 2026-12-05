using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Single entry point for the prototype. Put this on one empty GameObject in an empty scene
    /// and press Play: it builds the map, camera, fog of war, audio, 10 soldiers (you + 4 bot
    /// allies vs 5 bots), the TDM rules and the HUD, all in code.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Header("Match")]
        [SerializeField] string playerCallsign = "You";
        [SerializeField, Range(5, 100)] int scoreToWin = 30;
        [SerializeField, Range(1, 15)] float matchMinutes = 5f;
        [SerializeField, Range(1, 10)] float respawnSeconds = 3f;

        [Header("Bots")]
        [SerializeField, Range(0f, 1f)] float allySkill = 0.5f;
        [SerializeField, Range(0f, 1f)] float enemySkillMin = 0.35f;
        [SerializeField, Range(0f, 1f)] float enemySkillMax = 0.7f;

        static readonly string[] AllyNames = { "Sgt. Reyes", "Cpl. Okafor", "Spc. Lindqvist", "Pvt. Tanaka" };
        static readonly string[] EnemyNames = { "Viper", "Kovac", "Drake", "Moreau", "Sato" };

        MapLayout map;
        TeamDeathmatchMode mode;
        CameraRig rig;
        FogOfWar fog;
        HUD hud;
        PlayerInputSource input;
        Soldier player;
        Soldier spectating;
        bool touchControls;

        void Awake()
        {
            // --- platform
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;

            // --- physics: top-down, rays ignore the collider they start in (shooter's own body)
            Physics2D.gravity = Vector2.zero;
            Physics2D.queriesStartInColliders = false;
            Physics2D.queriesHitTriggers = false;
            Physics2D.IgnoreLayerCollision(GameLayers.Actor, GameLayers.Actor, true); // squadmates don't jam doorways

            ProceduralArt.Init();
            ProceduralAudio.Init();

            // --- world
            map = MapLayout.FacilityKilo();
            MapBuilder.Build(map, transform);
            var nav = new GridNavigator(map);

            // --- camera, listener, perception & presentation
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camGo.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.024f, 0.028f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;

            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) l.enabled = false;
            var listener = new GameObject("AudioListener").AddComponent<AudioListener>();

            rig = new GameObject("CameraRig").AddComponent<CameraRig>();
            rig.Cam = cam;
            rig.Listener = listener.transform;

            fog = new GameObject("FogOfWar").AddComponent<FogOfWar>();
            new GameObject("NoiseIndicators").AddComponent<NoiseIndicators>().Fog = fog;
            new GameObject("Effects").AddComponent<Effects>().Rig = rig;
            new GameObject("Audio").AddComponent<AudioFeedback>();

            // --- rules
            mode = gameObject.AddComponent<TeamDeathmatchMode>();
            mode.ScoreToWin = scoreToWin;
            mode.Duration = matchMinutes * 60f;
            mode.RespawnDelay = respawnSeconds;
            mode.Setup(map);

            // --- soldiers
            input = gameObject.AddComponent<PlayerInputSource>();
            input.Cam = cam;

            List<Vector2> spawnA = map.SpawnPoints(Team.Vanguard);
            List<Vector2> spawnB = map.SpawnPoints(Team.IronCrest);

            player = SpawnSoldier(Team.Vanguard, playerCallsign, true, WeaponCatalog.All[0], nav, spawnA[0], 0f);
            player.Input = input;
            for (int i = 0; i < AllyNames.Length; i++)
                SpawnSoldier(Team.Vanguard, AllyNames[i], false, RandomBotWeapon(), nav, spawnA[(i + 1) % spawnA.Count], allySkill);
            for (int i = 0; i < EnemyNames.Length; i++)
                SpawnSoldier(Team.IronCrest, EnemyNames[i], false, RandomBotWeapon(), nav, spawnB[i % spawnB.Count],
                             Random.Range(enemySkillMin, enemySkillMax));

            foreach (Soldier s in Soldier.All) SoldierView.Create(s, player.Team);

            // --- UI
            hud = HUD.Create(mode, input, cam);
            input.MoveStick = hud.MoveStick;
            input.AimStick = hud.AimStick;
            SetTouchControls(Application.isMobilePlatform);

            input.ToggleTouchControls += () => SetTouchControls(!touchControls);
            input.WeaponHotkey += i => player.EquipWeapon(WeaponCatalog.All[i]);
            hud.DeployRequested += weapon =>
            {
                player.EquipWeapon(weapon);
                hud.ShowLobby(false);
                mode.Begin();
                rig.Snap();
            };
            hud.RestartRequested += () =>
            {
                hud.HideResults();
                hud.ShowLobby(true);
            };

            rig.Target = player;
            fog.Viewer = player;
            rig.Snap();
            hud.ShowLobby(true);
        }

        void SetTouchControls(bool on)
        {
            touchControls = on;
            input.TouchControls = on;
            hud.SetTouchControls(on);
        }

        Soldier SpawnSoldier(Team team, string callsign, bool local, WeaponStats weapon, GridNavigator nav, Vector2 pos, float skill)
        {
            var go = new GameObject(callsign);
            go.transform.position = pos;
            var s = go.AddComponent<Soldier>();
            s.Init(team, callsign, local, weapon);
            s.Respawn(pos, map.WorldCenter - pos);
            if (!local)
            {
                var brain = go.AddComponent<BotBrain>();
                brain.Navigator = nav;
                brain.Skill = skill;
                s.Input = brain;
            }
            return s;
        }

        static WeaponStats RandomBotWeapon()
        {
            // Weighted toward rifles; pistol is a sidearm only.
            float r = Random.value;
            if (r < 0.34f) return WeaponCatalog.Get(WeaponClass.AssaultRifle);
            if (r < 0.56f) return WeaponCatalog.Get(WeaponClass.SMG);
            if (r < 0.72f) return WeaponCatalog.Get(WeaponClass.Shotgun);
            if (r < 0.86f) return WeaponCatalog.Get(WeaponClass.LMG);
            return WeaponCatalog.Get(WeaponClass.Sniper);
        }

        void Update()
        {
            if (player == null) return;

            // Spectate a living squadmate while dead (after a short beat on your own corpse).
            Soldier view = player;
            if (!player.IsAlive && Time.time - player.DeathTime > 1.2f)
            {
                if (spectating == null || !spectating.IsAlive) spectating = NearestLivingAlly();
                if (spectating != null) view = spectating;
            }
            else if (player.IsAlive)
            {
                spectating = null;
            }

            if (rig.Target != view) rig.Target = view;
            fog.Viewer = view;
            hud.Spectating = view;
        }

        Soldier NearestLivingAlly()
        {
            Soldier best = null;
            float bestD = float.MaxValue;
            foreach (Soldier s in Soldier.All)
            {
                if (s == player || !s.IsAlive || s.Team != player.Team) continue;
                float d = (s.Position - player.Position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }
    }
}
