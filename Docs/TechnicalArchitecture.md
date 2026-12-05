# OPERATION: BLACK ZONE — Technical Architecture (v0.1)

## 1. Stack decision

| Layer | Choice | Why | Rejected alternatives |
|---|---|---|---|
| Engine | **Unity 6.3 LTS (6000.3.x)**, C# | Mature 2D + mobile pipeline, a single codebase for Android and iOS, headless Linux server builds from the same code | Godot (weaker console/mobile ad and IAP ecosystem, fewer netcode options); custom engine (cost) |
| Rendering | **URP 2D Renderer** (Universal 2D template) | 2D lights for night maps, SRP batcher, per-tier quality assets | Built-in RP (being phased out) |
| Input | **Input System package** + custom UGUI virtual sticks | Multi-touch, rebinding, gamepad support for free | Legacy Input Manager (still supported in code through `#if`) |
| Netcode | **Photon Fusion 2 in Dedicated Server mode** (recommended) | Tick-based, server-authoritative, built-in client prediction, **lag-compensated hitbox raycasts** (exactly what hitscan needs), interest management (needed to hide enemies in the fog of war) | **Netcode for GameObjects**: free but no built-in lag compensation or prediction, so we would write them ourselves. **Mirror/FishNet**: viable, FishNet has prediction, but you run more infrastructure yourself |
| Server hosting | Headless Unity Linux servers on a game-server orchestrator (Edgegap, Hathora, or Agones on your own Kubernetes) | Pay per session-minute at launch, move to your own fleet once CCU is predictable | Player-hosted (no anti-cheat) |
| Backend (accounts, inventory, economy, matchmaking) | **Nakama** (open source, self-hostable) *or* PlayFab | Accounts, friends, parties, leaderboards, storage, matchmaker, server-authoritative economy RPCs | Writing it from scratch (12+ months) |
| IAP | Unity IAP 4.x → Google Play Billing + StoreKit, **receipts validated server-side** in Nakama/PlayFab | Store-compliant, restore purchases | Client-side grants (fraud) |
| Analytics / crash | Unity Analytics or GameAnalytics + Firebase Crashlytics | Free tiers, mobile-standard | — |

> Pricing and plan limits for Photon, hosting providers and backends change often. Check the current price sheets before you commit. The architecture below keeps the netcode behind interfaces so the choice can be revisited until Phase 3.

## 2. Key architectural rule: Simulation ≠ Presentation ≠ Input

```
           ┌────────────── ISoldierInput ───────────────┐
           │  PlayerInputSource (touch/KBM)  BotBrain   │  ← later: NetworkInputSource
           └───────────────┬────────────────────────────┘
                           │ SoldierCommand  (move, aim, fire, reload, grenade)  ← this struct is the network input packet
                           ▼
 ┌────────────────── Simulation (authoritative) ──────────────────┐
 │ Soldier (movement, health)    WeaponController → WeaponState    │  pure-C# parts: WeaponState, DamageModel,
 │ Hitscan + cover rule          Grenade            NoiseSystem    │  WeaponStats, GridNavigator, MapLayout
 │ TeamDeathmatchMode (rules, score, respawn)                      │
 └───────────────┬─────────────────────────────────────────────────┘
                 │ C# events (OnShot, OnDamaged, OnDied, OnNoise, OnKill)
                 ▼
 ┌──────────── Presentation (client only) ─────────────┐
 │ SoldierView, Effects (tracers, flashes), Audio, FOV  │
 │ shadow mesh, NoiseIndicators, CameraRig, HUD         │
 └──────────────────────────────────────────────────────┘
```

- **Commands in, events out.** Gameplay only reacts to `SoldierCommand`. A bot, a human and (later) a network packet are interchangeable. In Fusion this maps to `INetworkInput` + `FixedUpdateNetwork`.
- **Presentation never mutates simulation.** The dedicated server build strips Presentation entirely (`#if !UNITY_SERVER` or a separate assembly).
- **Pure C# cores** (`WeaponState`, `DamageModel`, `GridNavigator`, `MapLayout`) have no `MonoBehaviour` dependency, so they can be unit-tested with the Unity Test Framework (EditMode) and run identically on the server.

## 3. Multiplayer design (Phase 3)

| Concern | Approach |
|---|---|
| Authority | Server owns positions, HP, ammo, hits, score. Clients send only `SoldierCommand` per tick. |
| Tick rate | 30 Hz simulation, 20 Hz snapshots to clients (tunable). |
| Movement | Client-side prediction + server reconciliation (Fusion built-in). |
| Shooting | Client plays the tracer and sound immediately (cosmetic). The server performs a **lag-compensated** raycast at the client's view tick (capped at about 200 ms rewind) and is the only one to apply damage. |
| Fog of war / anti-wallhack | **Interest management:** the server computes each player's visibility (same rules as `FieldOfView.CanSee`) and does not replicate enemy state it cannot see. Noise events are sent with server-side jitter applied. |
| Anti-cheat | Server-side validation of fire rate, ammo, movement speed (with tolerance), grenade count. Statistical flags (headless aim analysis on hit-rate outliers). Obfuscation and integrity checks on the client (secondary). Signed builds; Play Integrity / App Attest at login. |
| Reconnection | Player slot kept for 60 s. On rejoin the server sends a full snapshot and the player's input authority is restored. |
| Matchmaking | Nakama matchmaker (MMR ± widening window, region by ping, party size) → allocates a server through the orchestrator → returns IP/port + join token. |
| Accounts | Device ID (guest) → link to Google Play Games / Game Center / Sign in with Apple. Server-side sessions. |
| Persistence | Nakama storage: inventory, progression, match history. All grants run in server RPCs. |

## 4. Performance budget (mid-range Android, e.g. Snapdragon 6-series / 4 GB)

| Item | Budget | Prototype approach |
|---|---|---|
| Frame | 16.6 ms (60 FPS), 33 ms floor on low tier | Target frame rate set to 60, VSync off on mobile |
| Draw calls | < 150 | Procedural map uses a few shared sprites (batched). Production: Tilemap + SpriteAtlas |
| Physics | < 2 ms | Static colliders, about 10 dynamic bodies, raycast-only bullets |
| FOV mesh | < 0.6 ms | 160 rays and one mesh reused each frame (no GC allocations) |
| GC | 0 B/frame in steady state | Pools for tracers, flashes, noise pings; `RaycastNonAlloc` |
| Network | < 8 KB/s per client down | Delta snapshots + interest management |
| Battery | 30 FPS menu cap, 60 FPS in match, low tier caps at 30 | `Application.targetFrameRate` per scene |

Graphics tiers: Low (no 2D lights, no shadows, 30 FPS cap), Medium, High (2D lights, soft shadows, more particles).

## 5. Unity project structure

```
Assets/_Project/
  Scripts/
    Core/          GameBootstrap, GameLayers, MatchConfig
    Data/          WeaponStats, WeaponDefinition (ScriptableObject), WeaponCatalog
    Simulation/    WeaponState, DamageModel          (pure C#, server-shareable)
    Gameplay/      Soldier, SoldierCommand, WeaponController, Grenade, Team
    Input/         ISoldierInput, PlayerInputSource, VirtualJoystick
    AI/            BotBrain, GridNavigator
    Perception/    NoiseSystem, FieldOfView, NoiseIndicators
    World/         MapLayout, MapBuilder
    Modes/         TeamDeathmatchMode
    Presentation/  ProceduralArt, ProceduralAudio, Effects, CameraRig, SoldierView
    UI/            HUD, UIFactory
  Art/  Audio/  Prefabs/  Scenes/  Settings/   (populated as art arrives)
Docs/  GDD.md  TechnicalArchitecture.md  SETUP.md
```

Assembly definitions are added in Phase 3, when the server build needs them: `BlackZone.Simulation` (no Unity rendering references), `BlackZone.Presentation`, `BlackZone.UI`, `BlackZone.Net`.

## 6. Prototype trade-offs (Phase 1, deliberate)

| Decision | Why now | Plan later |
|---|---|---|
| Everything is built in code by `GameBootstrap` (no prefabs or scene setup) | Zero manual Unity setup and no binary asset merge conflicts. Every system can be reviewed as code | Convert to prefabs + ScriptableObjects once artists join. `MapLayout` becomes a Tilemap importer |
| Procedural sprites and sounds | No licensing risk. The prototype runs with zero assets | Replace with commissioned art and foley through the same `ProceduralArt`/`ProceduralAudio` entry points |
| Static C# events and registries (`Soldier.All`, `NoiseSystem`) | Simple and fast for one local match | Become per-match services injected through a `MatchContext` when networking arrives |
| Grid A* (1 m cells) | The map is grid-based and A* is deterministic and cheap | Keep. Add a flow field if bot count goes above 20 |
