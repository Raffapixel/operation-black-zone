# OPERATION: BLACK ZONE — Phase 1 setup and test guide

## Status: read this first

| Item | State |
|---|---|
| GDD, architecture, project structure | Written (`Docs/`) |
| Map layout | **Verified** by script: 60×40, mirrored, all 1,822 walkable cells reachable from both spawns, 5 spawns per team |
| C# scripts (30 files, about 4,200 lines) | Written for **Unity 6 LTS**. **Not yet compiled or play-tested.** The machine they were written on has no Unity editor and no C# compiler. Brace balance and MonoBehaviour file-name rules were checked automatically. |

Expect to fix a few compile errors on the first import. Paste the Console errors back and they get fixed in the next iteration.

## 1. Install
1. Unity Hub → install **Unity 6.3 LTS (6000.3.x)** with **Android Build Support** (include OpenJDK + Android SDK & NDK). Add **iOS Build Support** if you will build on a Mac.
2. Hub → New project → template **Universal 2D** (URP). Name it `OperationBlackZone`.

## 2. Import the code
1. Copy the `Assets/_Project` folder from this package into the new project's `Assets/` folder.
2. Copy `Docs/` next to `Assets/` (optional, for reference).
3. Wait for the import to finish and check the **Console**. It should show 0 errors.

## 3. Project settings
| Setting | Where | Value |
|---|---|---|
| Input | Edit → Project Settings → Player → Other Settings → *Active Input Handling* | **Input System Package (New)** or **Both**. The Unity 6 templates already include the Input System package; if not: Package Manager → *Input System* → Install |
| Layers (optional, cosmetic) | Project Settings → Tags and Layers | User Layer 8 = `Wall`, 9 = `Cover`, 10 = `Actor`. The code uses the indices, so naming them only helps debugging |
| Always-included shader (device builds) | Project Settings → Graphics → *Always Included Shaders* | Make sure **Sprites/Default** is in the list. Without it, sprites fall back to the default lit material |
| Orientation | Player → Resolution and Presentation | Default orientation **Auto Rotation**, only Landscape Left/Right allowed |
| Android | Player → Other Settings | Scripting backend **IL2CPP**, target architectures **ARM64**, minimum API level 24+ |

## 4. Scene
1. File → New Scene → *Basic 2D (URP)* (or Empty) → Save as `Assets/_Project/Scenes/Prototype.unity`.
2. GameObject → Create Empty → name it `Bootstrap` → Add Component → **Game Bootstrap**.
3. Leave the template's Main Camera and Global Light 2D in place. The bootstrap reuses the camera; the light is harmless.
4. File → Build Profiles / Build Settings → **Add Open Scenes**.
5. Press **Play**.

Inspector knobs on `GameBootstrap`: score to win, match minutes, respawn seconds, ally skill, enemy skill range.

## 5. Controls
| | Touch | Editor / PC |
|---|---|---|
| Move | Left stick (half push or less = **silent sneak**) | WASD (Shift = sneak) |
| Aim / fire | Right stick, fires past half deflection | Mouse / left button |
| Reload | RELOAD button | R |
| Grenade | FRAG button (throw distance = right-stick deflection) | G (lands at the cursor) |
| Weapon swap (prototype) | Loadout screen | 1–6 |
| Show touch sticks in the editor | — | **F1**, then drag the sticks with the mouse |

## 6. Manual test checklist (Phase 1 acceptance)
Run through this in the editor, then on an Android device.

**Boot and UI**
- [ ] Play shows the loadout screen over a dark map. Six weapon cards; clicking one highlights it.
- [ ] DEPLOY → "DEPLOYING IN 3…2…1" → match starts. Timer counts down from 5:00.
- [ ] HUD: score bar top centre, HP/armour bars bottom centre, ammo + weapon name next to them, kill feed top right.

**Movement and vision**
- [ ] WASD moves at about 4 m/s. You can't walk through walls, crates, sandbags, trucks or trees.
- [ ] Squadmates don't block you in doorways (actor–actor collision is off).
- [ ] Your light cone (90°, about 14 m) points at the mouse. Everything outside the cone and close circle is dark. Walls cast hard shadows.
- [ ] Enemies appear **only** inside your lit area. Allies are always visible.

**Shooting**
- [ ] Holding fire with the AR empties 30 rounds at about 10 rounds/s, then it auto-reloads (about 2.1 s, progress bar under the ammo).
- [ ] Spread visibly grows during long bursts and is wider while moving. The sniper is pinpoint standing still and wild while moving.
- [ ] Shotgun fires 8 pellets. Pistol, shotgun and sniper are semi-auto with the mouse (one shot per click).
- [ ] Standing right against a crate you can shoot over it. An enemy crouched behind a crate far from you is protected.
- [ ] Hit marker on hit; red marker and kill sound on kill. Kill feed entry appears.

**Sound and information**
- [ ] Enemy gunfire and footsteps outside your vision show **red rings** at roughly the right spot.
- [ ] Moving with Shift (or a light stick push) makes no footstep rings for enemies. Bots don't react to you.
- [ ] Sounds pan left/right correctly and fade with distance.

**Grenades**
- [ ] G throws a frag to the cursor (max 10 m). It bounces off walls, shows a pulsing red danger ring, and explodes after 1.6 s.
- [ ] The blast damages enemies in about 3.5 m but not through walls. It can damage you, not allies. 2 grenades per life.

**AI**
- [ ] Bots patrol toward the enemy side, investigate gunfire, engage with a short reaction delay, strafe, back off while reloading.
- [ ] Bots chase your last known position after you break line of sight, sometimes grenade it, and grenade you if you camp behind low cover.
- [ ] Bots never track you through walls unless you make noise.

**Death and match flow**
- [ ] On death: "K.I.A. — REDEPLOY IN x.x". After about 1.2 s the camera spectates the nearest living squadmate. Respawn after 3 s at the spawn farthest from enemies.
- [ ] First team to 30 kills (or the higher score at 0:00) ends the match. The results screen shows victory/defeat/draw and K / D / DMG for all 10 soldiers.
- [ ] REDEPLOY returns to the loadout screen. DEPLOY starts a fresh match with scores reset.

**Mobile**
- [ ] On device: both sticks work at the same time (multi-touch). Buttons respond while moving. The HUD stays inside notches (safe area).
- [ ] Holds 60 FPS on a mid-range Android phone (check with the Profiler or Android GPU Inspector).

## 7. Known limitations (by design for Phase 1)
- All art and sound are procedural placeholders, generated in code (no third-party assets, no licensing risk). Production art plugs into `ProceduralArt` / `ProceduralAudio`.
- Startup bakes a 1200×800 map texture on the main thread (expect roughly 0.1–0.4 s on mobile). Production uses imported tilemaps.
- Results table columns use the default proportional font, so the columns won't line up perfectly. A monospace TMP font comes with the UI art pass.
- No smoke/flash grenades, medkits, operators, attachments or multiplayer yet. These are Phase 2–4 per the roadmap.
- Bots use simple tactical rules, not utility-AI or squad coordination (Phase 2).

## 8. File map
```
Assets/_Project/Scripts/
  Core/         GameBootstrap (entry point), GameLayers + SortOrder, MathUtil
  Data/         WeaponStats, WeaponDefinition (ScriptableObject), WeaponCatalog (6 fictional weapons)
  Simulation/   WeaponState + DamageModel        ← pure C#, server-shareable
  Gameplay/     Soldier, SoldierCommand (+Team, DamageInfo, ISoldierInput), WeaponController (hitscan), Grenade
  Input/        PlayerInputSource (touch + KBM), VirtualJoystick
  AI/           BotBrain (state machine), GridNavigator (A*)
  Perception/   Vision + FogOfWar (shadow mesh), NoiseSystem, NoiseIndicators
  World/        MapLayout (Facility Kilo), MapBuilder (texture bake + merged colliders)
  Modes/        TeamDeathmatchMode
  Presentation/ ProceduralArt, ProceduralAudio, AudioFeedback, Effects, SoldierView, CameraRig
  UI/           HUD (HUD + loadout + results), UIFactory, SafeArea
```
