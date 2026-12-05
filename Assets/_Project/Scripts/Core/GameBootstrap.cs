using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlackZone
{
    /// <summary>
    /// Single entry point. Put this on one empty GameObject in an empty scene and press Play: it
    /// builds the building, doors, camera, fog of war, audio and menus in code. The menus hand
    /// over a loadout, and <see cref="MissionDirector"/> runs the operation.
    /// "Retry" and "Menu" reload the scene so every mission starts clean.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Header("Mission")]
        [SerializeField, Range(3, 14)] int suspects = 8;
        [SerializeField, Range(0, 9)] int hostages = 4;
        [SerializeField, Range(0, 7)] int civilians = 3;
        [SerializeField, Range(0f, 0.6f)] float extraLockedDoors = 0.2f;

        /// <summary>Survives the scene reload: when set, skip the menus and redeploy with it.</summary>
        static Loadout pendingRetry;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { pendingRetry = null; }

        MapLayout map;
        GridNavigator nav;
        MissionDirector director;
        CameraRig rig;
        FogOfWar fog;
        Menus menus;
        MissionHUD hud;
        PlayerInputSource input;
        Camera cam;
        Soldier player, spectating;
        Loadout lastLoadout;
        bool touchControls;

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;

            Physics2D.gravity = Vector2.zero;
            Physics2D.queriesStartInColliders = false;
            Physics2D.queriesHitTriggers = false;
            Physics2D.IgnoreLayerCollision(GameLayers.Actor, GameLayers.Actor, true); // squadmates don't jam doorways
            Physics2D.IgnoreLayerCollision(GameLayers.Smoke, GameLayers.Actor, true); // smoke blocks sight, not bodies

            Soldier.SimulationEnabled = false;
            OfficerAI.SetOrder(OfficerAI.Order.Follow);
            ProceduralArt.Init();
            ProceduralAudio.Init();

            map = MapLayout.Kestrel();
            MapBuilder.Build(map, transform, extraLockedDoors);
            nav = new GridNavigator(map);

            cam = Camera.main;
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
            cam.transform.position = new Vector3(map.WorldCenter.x, map.WorldCenter.y, -10f);

            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) l.enabled = false;
            var listener = new GameObject("AudioListener").AddComponent<AudioListener>();

            rig = new GameObject("CameraRig").AddComponent<CameraRig>();
            rig.Cam = cam;
            rig.Listener = listener.transform;

            fog = new GameObject("FogOfWar").AddComponent<FogOfWar>();
            new GameObject("NoiseIndicators").AddComponent<NoiseIndicators>().Fog = fog;
            new GameObject("Effects").AddComponent<Effects>().Rig = rig;
            new GameObject("Audio").AddComponent<AudioFeedback>();

            director = gameObject.AddComponent<MissionDirector>();
            director.SuspectCount = suspects;
            director.HostageCount = hostages;
            director.CivilianCount = civilians;
            director.Setup(map, nav);
            director.MissionEnded += OnMissionEnded;

            input = gameObject.AddComponent<PlayerInputSource>();
            input.Cam = cam;

            menus = Menus.Create();
            menus.DeployRequested += Deploy;
            menus.RetryRequested += () => { pendingRetry = lastLoadout; Reload(); };
            menus.MenuRequested += () => { pendingRetry = null; Reload(); };

            if (pendingRetry != null)
            {
                Loadout l = pendingRetry;
                pendingRetry = null;
                menus.QuickDeploy(l);
            }
        }

        static void Reload()
        {
            Soldier.SimulationEnabled = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void Deploy(Loadout loadout, List<OperatorDefinition> squad)
        {
            lastLoadout = loadout;
            player = director.Begin(loadout, squad);
            player.Input = input;

            hud = MissionHUD.Create(director, input, cam);
            input.MoveStick = hud.MoveStick;
            input.AimStick = hud.AimStick;
            SetTouchControls(Application.isMobilePlatform);
            input.ToggleTouchControls += () => SetTouchControls(!touchControls);
            input.ToggleSquadOrder += () =>
                OfficerAI.SetOrder(OfficerAI.SquadOrder == OfficerAI.Order.Follow ? OfficerAI.Order.Hold : OfficerAI.Order.Follow);

            rig.Target = player;
            fog.Viewer = player;
            rig.Snap();
        }

        void SetTouchControls(bool on)
        {
            touchControls = on;
            input.TouchControls = on;
            if (hud != null) hud.SetTouchControls(on);
        }

        void OnMissionEnded()
        {
            if (hud != null) hud.gameObject.SetActive(false);
            menus.ShowReport(director.Result);
        }

        void Update()
        {
            if (player == null) return;

            // While dead, watch a living squadmate.
            Soldier view = player;
            if (!player.IsAlive && Time.time - player.DeathTime > 1.2f)
            {
                if (spectating == null || !spectating.IsAlive) spectating = NearestLivingOfficer();
                if (spectating != null) view = spectating;
            }
            if (rig.Target != view) rig.Target = view;
            fog.Viewer = view;
        }

        Soldier NearestLivingOfficer()
        {
            Soldier best = null;
            float bestD = float.MaxValue;
            foreach (Soldier s in director.Officers)
            {
                if (s == player || !s.IsAlive) continue;
                float d = (s.Position - player.Position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }
    }
}
