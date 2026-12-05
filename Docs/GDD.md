# OPERATION: BLACK ZONE — Game Design Document (v0.1)

> Status: living document. Sections marked **[P1]** are implemented in the current prototype. Everything else is design intent for later phases.

---

## 1. Vision

**One-liner:** A top-down, real-time tactical shooter where *information* is the main weapon: what you can see, what you can hear, and what the enemy knows about you.

**Pillars**
1. **Information warfare.** You only see what your flashlight cone and line of sight reveal. Everything else comes from sound. Firing gives away your position. Moving slowly does not.
2. **Short and decisive.** Matches last 3–6 minutes. Time-to-kill is about 0.5–0.9 s with an assault rifle at mid range. Good positioning beats fast thumbs.
3. **Readable realism.** Muted military palette, believable kit and weapon behaviour, but every silhouette and every threat stays readable on a 6" phone screen.
4. **Fair by design.** Every money-backed item is cosmetic. Competitive power comes only from skill and from free, earnable progression whose stat effects are capped and normalised in ranked play.

**Target audience:** players aged 16–35 on mid-range Android and iOS phones who like competitive shooters and want sessions they can play in a commute.

**Rating target:** PEGI 16 / ESRB T. Realistic military theme, no gore, no real-world conflicts, factions or insignia.

---

## 2. Setting and identity

- **World:** a near-future (2030s) private-military conflict over "Black Zones": quarantined industrial regions that no government controls. Two fictional factions:
  - **VANGUARD Task Force** (Team A): olive and tan kit, structured, NATO-style but fictional.
  - **IRON CREST Contractors** (Team B): charcoal and slate kit, mercenary-modular.
- **Visual language:** desaturated earth tones. Faction colour appears only as an armband or helmet stripe plus a team ring under each soldier, so teams stay readable without cartoon colours. Saturated colour is reserved for gameplay signals: red for enemy noise, amber for objectives, cyan for allies.
- **UI identity:** a "command terminal" style. Monospace numerals, thin 1 px frames, corner brackets, amber/olive accents on near-black panels.

---

## 3. Core loop

```
Deploy → Scout (light & sound) → Engage / Reposition → Kill or Die → (Respawn | Spectate) → Match end
   ↑                                                                                          │
   └──────── XP, mastery, missions, cosmetics ← Results screen ← ─────────────────────────────┘
```

---

## 4. Controls [P1]

| Action | Touch | PC (dev / testing) |
|---|---|---|
| Move | Left virtual stick (floating, appears where the thumb lands) | WASD |
| Sneak (silent) | Push the left stick less than 50% | Hold Left Shift |
| Aim | Right virtual stick | Mouse |
| Fire | Right stick pushed past 50% fires automatically. A dead zone lets you aim without firing | Left mouse button |
| Reload | Reload button (also automatic on an empty magazine) | R |
| Grenade | Grenade button: thrown along the aim direction, distance set by the right stick | G (lands at the cursor) |
| Change primary (prototype only) | Loadout panel before deploy | 1–6 |

Design notes:
- Firing from the stick (as in many mobile top-down shooters) removes the "aim + press a third button" thumb problem.
- **Sneak is the key tactical input.** Walking at half speed or less makes no footstep noise.

---

## 5. Combat model [P1 unless noted]

### 5.1 Health and armour
- HP 100. Armour 0–100 (the prototype spawns with 50).
- Armour absorbs **60%** of incoming damage until it is depleted (`DamageModel.Apply`).
- No passive regeneration in TDM (respawns handle recovery). Medkits come in Phase 2 (Equipment) and with the Medic operator.

### 5.2 Weapons (hitscan)
Bullets are **hitscan with visual tracers**. This is a deliberate choice:
- Server-side validation and lag compensation are much simpler and cheaper (one rewind and one raycast) than simulating projectiles.
- At top-down engagement ranges (under 20 m) travel time is not something players perceive.
- Snipers may switch to fast projectiles later if their design needs it.

Each shot:
1. `WeaponState` checks the cooldown, magazine and reload state (pure C#, shared with a future server).
2. The spread angle is `baseSpread + bloom`, ×`movingMultiplier` while moving. Bloom grows per shot and recovers over time. This is the top-down equivalent of recoil.
3. A ray is cast from the muzzle. **Cover rule:** low cover (crates, sandbags) blocks a shot *unless the shooter is within 1.2 m of it*. Hugging cover lets you shoot over it, and a target hugging cover is protected from the far side.
4. Damage falls off linearly from `falloffStart` to `range`, down to `minDamageMultiplier`.

### 5.3 Weapon roster (prototype stats; balance pass pending)

| Weapon (fictional) | Class | Dmg | RPM | Mag | Reload | Range | Mobility | Role |
|---|---|---|---|---|---|---|---|---|
| AR-K7 Ranger | Assault rifle | 24 | 600 | 30 | 2.1 s | 16 m | 0.95 | All-rounder |
| Vex-9 | SMG | 17 | 900 | 32 | 1.8 s | 11 m | 1.05 | Close range, mobile |
| SG-12 Breacher | Shotgun | 14 ×8 pellets | 75 | 6 | 2.6 s | 7 m | 1.00 | Rooms, corners |
| LR-50 Warden | Sniper | 95 | 45 | 5 | 2.8 s | 26 m | 0.85 | Lanes. Very inaccurate while moving |
| MG-4 Bulwark | LMG | 22 | 700 | 80 | 4.2 s | 18 m | 0.82 | Suppression, anchoring |
| P-17 | Pistol | 30 | 300 (semi) | 12 | 1.3 s | 12 m | 1.10 | Fallback |

Time-to-kill check (AR vs 100 HP + 50 armour): effective HP ≈ 100 + 50/0.6 ≈ 133 → 6 hits → 5 intervals × 0.1 s = 0.5 s at perfect accuracy. In practice 0.6–0.9 s. That is the intended "decisive but reactable" window.

### 5.4 Grenades [P1: frag only]
- Frag: 2 per life, 1.6 s fuse, bounces off walls, 3.5 m radius, 120 damage with linear falloff. Walls block the blast (line-of-sight check from the centre).
- Phase 2: smoke (blocks vision rays: a dynamic vision blocker), flash (blinds whoever is facing it and within line of sight).

### 5.5 Movement
- Base speed 4.2 m/s × weapon mobility. Firing applies a ×0.75 slow. Sneaking: ×0.5 speed and silent.
- Phase 4: equipment weight (armour tier, LMG) changes speed: Heavy ×0.9, Recon ×1.05.

---

## 6. Perception: vision and sound [P1]

### Vision
- Each soldier has a **flashlight cone** (90°, 14 m) and **close awareness** (360°, 3 m).
- Walls and trees block vision. Low cover does not.
- **Enemies outside your vision are not rendered at all.** This is the core fog of war. In multiplayer the server will *not even send* their positions (anti-wallhack, see the architecture doc).
- Everything outside your visible area is darkened by a shadow mesh built from about 160 rays each frame.

### Sound
`NoiseSystem` emits events with a radius:

| Source | Radius |
|---|---|
| Footsteps (normal) | 7 m |
| Footsteps (sneak) | 0 (silent) |
| Gunshot | 22 m (suppressor in Phase 4: 8 m) |
| Reload | 5 m |
| Grenade explosion | 30 m |

- Players see a **red noise ping** at the approximate location (±0.7 m jitter) of enemy sounds they hear but cannot see.
- Bots use the same system to investigate. They do not cheat: they never read positions they cannot see or hear.

---

## 7. Game modes

| Mode | Phase | Summary |
|---|---|---|
| **Team Deathmatch 5v5** | **P1 (playable vs bots)** | First to 30 kills or highest after 5:00. 3 s respawn at team spawn. |
| Solo Survival | P4 | 10 players, no respawn, shrinking zone. Gear found on the map. |
| Squad Battle | P4 | 3v3v3 elimination rounds, best of 5. |
| Extraction | P4+ | Collect intel cases, reach the extraction point, PvPvE. |
| Ranked | P3/P4 | TDM and Squad Battle with MMR, normalised loadouts, season ranks. |
| Special Operations | P4+ | Objective missions (plant/defuse, VIP escort), PvE co-op variants. |

---

## 8. Operators (Phase 4)

All operators share 100 HP. Differences are **small, situational and countered by something**.

| Operator | Speed | Armour | Ability (cooldown) | Counter-play |
|---|---|---|---|---|
| Assault | 1.00 | 50 | **Adrenal**: +15% move speed and faster reload for 4 s (35 s) | Noisy during the ability |
| Recon | 1.05 | 25 | **Pulse scanner**: reveals enemies in 12 m for 1 s, shown to the team (40 s) | Revealed enemies get a warning |
| Sniper | 0.95 | 25 | **Steady**: zero bloom for 3 s while standing still (30 s) | Must stand still |
| Heavy | 0.90 | 100 | **Deploy shield**: 1.5 m frontal cover (45 s) | Grenades, flanking |
| Medic | 1.00 | 50 | **Field heal**: +40 HP in a 4 m area over 3 s (40 s) | Loud and visible zone |
| Engineer | 1.00 | 50 | **Motion sensor**: pings enemies passing a doorway (30 s) | Sensor can be shot |

Progression per operator: levels 1–30 unlock **only** cosmetics, voice lines, ability *visual* variants and a mastery badge. No stat increases.

---

## 9. Weapon customisation (Phase 4)

Attachments are **sidegrades** with a clear trade-off. Each slot changes stats by at most about 10%.

| Slot | Example | Up | Down |
|---|---|---|---|
| Optic | 2× scope | +2 m vision range in the cone | −10° cone width |
| Muzzle | Suppressor | Gunshot noise 22 → 8 m | −8% range |
| Stock | Heavy stock | −15% bloom per shot | −5% mobility |
| Magazine | Extended | +30% magazine size | +15% reload time |
| Laser | Tactical laser | −15% base spread | Visible laser line reveals you |

Attachments unlock through **weapon mastery** (kills with that weapon). They cannot be bought. Ranked play uses the same attachment set for everyone who has unlocked it, and new players get "standard kit" presets equal in power.

---

## 10. Maps

### 10.1 Facility Kilo [P1]: 60 × 40 m industrial compound, mirrored for TDM fairness
```
Hidden service tunnel (north edge) ───────────── connects both NW yards to the north forest
┌──── NW yard ────┬──── Warehouse (2 halls, 5 doors) ────┬──── North forest (trees block LoS) ────┐
│ Spawn bunker A  │  Mid yard: trucks, crates, sandbags  │  Centre: 4×4 container + crate ring    │
│ (2 east doors,  │  ← long sightlines (sniper lanes) →  │                                         │
│ N & S exits)    │                                       │                                         │
├──── SW yard ────┼──── Offices (4 rooms, tight doors) ──┼──── SE yard (crate clusters) ──────────┤
└──────────────── South road (flank route, parked car) ────────────────────────────────────────────┘
```
Tactical intent:
- **Three lanes:** north (warehouse interior, CQB), middle (open, long range), south (offices, CQB with corners).
- **Choke points:** spawn doors, warehouse doors, office doors.
- **Hidden route:** the service tunnel lets a sneaking player reach the north forest unheard. It is a high-risk flank because the tunnel itself has no cover.
- **Low cover** in the mid yard rewards "hug and peek" play (section 5.2).

### 10.2 Future maps (Phase 4)
- **Night Harbor:** night lighting, flashlight-only vision (cone 10 m, awareness 2 m), NVG equipment.
- **Pinewood Outpost:** forest base, dense trees, high-ground watchtowers modelled as a vision bonus.
- **Sublevel 9:** underground bunker, all interior, many doors, destructible plywood walls.
- **Ashfall District:** abandoned city blocks, alleys and apartments.

---

## 11. Progression (Phase 4)

| System | Rule |
|---|---|
| Player level | 1–100. XP = participation (50) + kills (10) + assists (5) + objective (20) + win (40). About 15 matches per early level, scaling gently. |
| Weapon mastery | 10 tiers per weapon. Unlocks attachments (tiers 1–5) and mastery camos (6–10). |
| Operator level | 1–30. Cosmetics only. |
| Daily missions | 3 per day, each about 1 match. Rewards: free currency + battle pass XP. |
| Weekly missions | 5 per week, about 2–3 sessions. Rewards: larger free currency and pass XP. |
| Achievements | Permanent, give titles and profile frames. |
| Seasons | 8 weeks. Battle pass with 50 tiers. Ranked reset (soft, down 4 divisions). |
| Ranked tiers | Recruit → Specialist → Sergeant → Lieutenant → Captain → Major → Commander (3 divisions each). Glicko-2 MMR hidden underneath. |

Anti-grind rule: a player who plays 4 matches a day finishes the free pass track by about week 6 of 8.

---

## 12. Economy and monetization (Phase 5)

**Principle: no item that can be bought changes combat outcomes.** Enforced technically: the server's weapon/operator stat tables have no fields that cosmetic SKUs can touch.

| Currency | Earned by | Spent on |
|---|---|---|
| **Credits** (free) | Matches, missions, pass free track | Operator unlocks, weapon unlocks, some cosmetics |
| **Black Coins** (premium) | Purchase. Small amounts on the pass free track | Cosmetics, battle pass |

- **Battle Pass:** free track + premium track (about 950 Black Coins). The premium track pays back about 1,000 coins if completed, so the next pass is free for players who finish it.
- **Black Zone Membership (subscription):** about $4.99 a month. Monthly exclusive outfit, +2 cosmetic loadout slots, profile frame, +20% *cosmetic* pass XP (not player level XP), premium cosmetic missions. Cancel at any time. Restore purchases on iOS.
- **Shop:** rotating cosmetic bundles, prices always shown in local currency *and* coins. No loot boxes and no random paid rewards (legally safer in BE/NL and better for trust).
- **Safeguards:** a purchase confirmation sheet for every coin spend above 0, an optional parental PIN, age-gated spending limits where platform policy requires them, a refund-friendly support flow.
- **Integration:** Unity IAP (Google Play Billing + StoreKit) with **server-side receipt validation** before granting currency.

---

## 13. UI and UX screen list

Main menu (Deploy, Operators, Armory, Pass, Store, Profile) · Operator select · Weapon customisation · Mode select · Matchmaking (ETA, cancel, party) · **In-game HUD [P1]** · **Results [P1]** · Settings (graphics tier, sensitivity, stick layout editor, audio) · Store · Battle Pass · Profile and history · Friends and party · Ranked leaderboard.

HUD rules [P1]: safe-area aware, thumb zones kept clear, minimum 44 pt touch targets, no information in the top centre except score and timer.

---

## 14. Audio

- Gunfire, footsteps, reloads, explosions and hit feedback are **procedurally synthesised** in the prototype (no third-party assets). For production, replace them with recorded or licensed foley.
- 3D-positional audio (stereo pan + distance attenuation) so the source direction can be heard.
- Phase 4: radio barks ("Contact north!", "Reloading!"), ambience per map, occlusion low-pass through walls.

---

## 15. Success metrics (soft launch)

D1 ≥ 40%, D7 ≥ 15%, D30 ≥ 6% · Matchmaking < 30 s at p90 · Crash-free sessions ≥ 99.5% · Payer conversion 2–4% · ARPDAU in the cosmetic-only benchmark range · Hard-to-fake fairness KPI: win rate of payers vs non-payers at equal MMR is within ±1%.
