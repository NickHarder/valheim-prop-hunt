# Valheim Prop Hunt (`v1.7.0`)

A crash-safe, Valheim 1.0 multiplayer **Prop Hunt** minigame mod designed for PC Steam friend groups (1–10 players, listen-server and dedicated-server compatible) featuring **10 competitive game modes + 2 solo practice modes (12 total, including *Guess Who* crowd stealth)**, **AI 2.0 (`VisEquipment` Vikings, `Y = 5600m` Sky NavMesh, realistic *Guess Who* crowds & mode-aware bots)**, **9 built-in sky arenas (including *Deep North Meadhall*)**, **procedural `4x-SSAA` `64×64` SDF HUD & `[F4]` menu icons**, **Live Balance Studio (`PropHuntBalance.json` + `/ph profile`)**, **dynamic `MusicMan` atmosphere & live `128×128` Tactical Minimap Radar with legend**, **8 authentic Valheim 1.0 signature twists** (**Hugin & Munin** ravens, **`[U]` Forsaken Altar Surges**, **Mistlands Wisplight & Shroud Hunt**, **Bifrost Portal Pairs & Mead Hall Fermenter Taps**, **Weather Footprints & Hearth Drying**, **`[Alt+X]` Loki's Mirage Swap**, **Beehive Booby-Decoys**, and **Dvergr Ward Recon Bell**), **Hunter Revenge** (`[K]` Small-prop Ankle-Biter Tackle), **Odin's Storm** shrinking storm ring, a **3-tab `[F4]` Valheim woodpanel with `[-]`/`[+]` steppers & server-synced Profile Bar**, **Seeker `[R]` Echo Recon Pulse**, **Possess Prop** swap-in-place mutator, **4 Seeker weapon archetypes + tactical utilities**, **6 sky-arena weather presets**, **1-click rule presets**, **`ValheimPartyHub` `[F2]` playlist provider integration**, and **crash-safe inventory + character snapshots**.

## Documentation & Engineering Specs
- **[PLAN.md](PLAN.md)** — Full architecture, `.csproj` & CI setup, network ZDO/RPC protocol, 45-prop whitelist, Valheim 1.0 Harmony signatures, sky arena blueprint spec, and playtest checklist.
- **[PROMPTS.md](PROMPTS.md)** — Ready-to-run `/teamwork`, `/swarm`, and `/goal` autonomous build prompts.
- **[AGENTS.md](AGENTS.md)** — Always-on engineering rules and non-negotiable Valheim 1.0 Prop Hunt invariants.
- **[../RESEARCH.md](../RESEARCH.md)** — Shared Valheim 1.0 modding research, verified API signatures, and headless depot tooling notes.

---

## Seamless Grounded, Open-World & Real-Village Valheim 1.0 Integration

Prop Hunt now integrates natively onto real Valheim 1.0 worlds out of the box—no sky-box isolation required—while keeping every survival world 100% untouched:

- **Grounded Biome Clearings (Default)**: Built-in arenas (`TavernCourtyard`, `VikingMeadhall`, `DeepNorthMeadhall`, and all other blueprints) automatically scout flat biome clearings on real Valheim terrain, seat cleanly with procedural stone/marble foundation skirts and exterior `stone_stair` entrance steps, and automatically hide and restore interior foliage (legacy `SkyPlatform` remains selectable via `ArenaPlacementMode`).
- **Open-World & Real Valheim Villages**: Launch directly in the world from **`[F4]`** with 1-click **`Play Right Here (Open World)`** (`/ph here [radius]`) or **`Real Valheim Village`** (`OpenWorldRealVillage`, scanning genuine `WoodVillage1`, `WoodFarm1`, `DraugrVillage`, and `DvergrTown` world locations with a `150m` player-ward exclusion zone). Includes a live `2.0s`-cached biome, ward, and nearest-village readiness badge, dynamic real-village **`[E]`/`[G]`** prop morphing, and **16 zero-ZDO Runic Boundary Wisp Stones** marking the arena perimeter.
- **100% Survival-Safe World Sandbox**: Active rounds suppress vanilla `RandEventSystem` raids, prevent death pins, skill drain, and tombstones, preserve crash-safe inventory/food/status-effect restoration, and protect tamed survival pets (`IsTamed`) alongside vanilla carts, ships, and player bases.
- **Grounded Bot AI 3.0**: `ObjectDB`-validated `VisEquipment` Viking bots and *Guess Who* villagers navigate grounded terrain and multi-story structures using dual-layer floor/stair snapping, 3-ray whisker obstacle steering, stuck-unwedge rotation, and water recovery.

---

## 5-Mod Party Suite Coexistence & `ValheimPartyHub` Integration

`ValheimPropHunt v1.7.0` coexists cleanly side-by-side with `ValheimTTT`, `ValheimFlood`, `ValheimDeathrun`, and **`ValheimPartyHub` (`[F2]`)** in the **same r2modman/Gale profile or dedicated server** with zero DLL swapping:
- **Disjoint Sky Arenas**: Prop Hunt builds in the NE quadrant at **`(4096, 5600, 4096)`** (`>= 8,192m` 2D separation from TTT SW, Flood NW, and Deathrun SE).
- **Zero Hotkey Collisions (12 Prop Hunt Defaults)**: Prop Hunt uses **`F4`** (Menu), **`F3`** (Scoreboard), **`G`/`Q`/`E`/`F`/`T`/`X`/`C`/`R`/`K`/`U`** (`[Alt+X]` Loki's Mirage Swap reuses `X`, keeping zero overlap with TTT, Flood, Deathrun, or PartyHub's `[F2]`).
- **Pure-BCL `AppDomain` Party Hub Bridge**: Registers `"PropHunt"` into `"ValheimPartyMods.Providers"` and emits normalized round summaries to `"ValheimPartyMods.OnRoundCompleted"` so `ValheimPartyHub` can rotate Prop Hunt legs cleanly across a party night with a `10s` snapshot-restore barrier — while remaining 100% standalone when installed alone.
- **Cross-Mod Session Guard**: Prop Hunt stays dormant until started via **`[F4]`**, **`[F2]`**, or `/ph start`, checks `"ValheimPartyMods.ActiveGamemode"`, blocks `Minimap.UpdateExplore` during matches, and leaves non-participating survival players untouched.

---

## What's New in `v1.7.0`

- **9th Built-In Sky Arena — `DeepNorthMeadhall`**: Explore a frost-swept Deep North Jarl's meadhall and glacial courtyard embedded directly into the mod alongside the 8 existing arenas.
- **Procedural `4x-SSAA` `64×64` SDF Icon Atlas (`PropHuntIconAtlas`)**: Adds crisp vector/SDF icons across the HUD (visual ability cooldown pill strip, top-bar `MatchMode` crest badge, and compact 7-icon Tactical Radar legend strip) and the `[F4]` woodpanel menu (mode crest badge + 4 Seeker kit & 2 utility button icons) — 100% headless-safe with zero vanilla `m_shared.m_icons` mutations and zero new hotkeys.
- **Signature Animations & AI 2.0 `VikingVisualCloneFactory` Fixes**: Fixes Valheim 1.0 Animator hashes (`"onGround"`, `"swing_longsword0"`, `"statei"`/`"statef"`), adds `GuessWho` bench sitting, workbench hammering, hearth rest/relax, and tavern emotes, plus a network-synced 360° squash-and-stretch prop taunt and 3-echo Bifrost Mirage Swap ghost trail.

## What's New in `v1.6.1`

- **Multi-Round `ValheimPartyHub` Legs (`Rounds >= 2`) & Config Snapshot/Restore**: Multi-round PartyHub legs now chain reliably even with `AutoChainRounds = false`, preserve the leg's `MatchMode` across rounds, keep `"ValheimPartyMods.ActiveGamemode"` asserted during the inter-round delay, and snapshot/restore pre-PartyHub host config cleanly when a leg ends or stops.
- **Tactical Radar Fog-of-War & Zoom Lock**: `PropHuntTacticalRadar` now clears `Minimap.m_mapImageSmall.material`, locks `uvRect = (0, 0, 1, 1)` via a `Minimap.CenterMap` postfix, and cleanly restores both on round end.
- **Mirage Swap (`[Alt+X]`), Destroyed Decoy HUD & Disconnect Hardening**: Syncs `LockedYaw` immediately on Mirage Swap, clears the Hider Mirage Swap HUD indicator when a decoy clone is destroyed (with a clear `"Drop a Decoy Clone [X] first to Mirage Swap!"` toast if pressed without a decoy), and clears stale in-RAM character snapshots on world disconnect without deleting disk crash-recovery files.

## What's New in `v1.6.0`

- **AI 2.0 (`VisEquipment` Vikings, `Y = 5600m` Sky NavMesh & Mode-Aware Brains)**:
  - Replaced primitive bot mannequins with zero-ZDO skinned Valheim 1.0 `VisEquipment` + `Animator` Vikings (`VikingVisualCloneFactory`) for AI Seekers and *Guess Who* villager crowds, plus 1-to-1 client `VisEquipment` villager overrides for human *Guess Who* Hiders.
  - Added guarded `SkyArenaPathfindingPatches` unlocking Recast NavMesh baking at `Y = 5600m` strictly inside the active NE sky-arena quadrant.
  - Upgraded **`GuessWhoSimulation` v2** with fake Rune-Touch `InspectTask` channeling, `SocialChat` emote clusters, Seeker proximity reactive gaze & step-aside, `JogBurst`/redirect/`Hop` cadence, and non-omniscient `EvaluateSeekerSuspicionTarget` scoring both NPCs and Hiders equally.
  - Added mode-aware bot vision scaling (`WispHuntBotVisionRange`, `FogBotVisionRange`) + wall LOS, `FreezeTag` bot petrification & ally rescues, `HunterRevenge` / Overdrive Ankle-Biter tackles, Bifrost Portal / Fermenter Mead usage, and AI Seekers hunting AI Hiders.
- **Audio Polish & Live `128×128` Tactical Minimap Radar**: Dynamic `MusicMan` tension cues during Overdrive/Storm climax, `AudioMan.SetIndoor(true)` sky-wind suppression, and a zero-GC `4 Hz` Tactical Minimap Radar with strict Seeker anti-leak privacy filtering.
- **4 New Authentic Valheim 1.0 Signature Twists (Toggleable in `PropHuntBalance.json` & `[F4]`)**:
  - **Weather-Reactive Footprint Trails + Hearth Drying** (`FootprintLifetimeSec`, `HearthDryRadiusMeters`, fire-prop immunity).
  - **Loki's Mirage Swap (`[Alt+X]`)** (`MirageSwapCooldownSec`) swapping positions with your active Decoy Clone in dual `vfx_odin_despawn` puffs.
  - **"The Bees Are NOT Happy!" Beehive Booby-Decoys** (`BeehiveDistractionDurationSec`) unleashing buzzing bee swarms on unsuspecting Seekers.
  - **Dvergr Ward Recon Bell (`DvergrWardBellInteractable`)** (`WardBellCooldownSec`) shivering nearby Hiders while granting affected Hiders bonus Forsaken Surge charge.
- **Multiplayer Hardening Sweep (PH-1..PH-5)**: Synced remote *Guess Who* Hider villager disguises across all peers & late-joiners, resolved `[G]` key collision in *Guess Who*, added AI Hider Villager Impostor Bots + zero-Hider start failsafe, fixed `TagSwap` AI bot role-swap & spectator camera resets, unified `MaxHiderSpeedMultiplier` caps, synced server profile lists to remote `[F4]` admins, and upgraded `PH_ConfigSync` to protocol v10.
- **`ValheimPartyHub` Provider Bridge**: Pure-BCL `AppDomain` registration (`PartyHubBridge`) enabling zero-dependency integration with `[F2]` Party Night variety playlists.

## What's New in `v1.5.0`

- **Guess Who Mode (`MatchMode.GuessWho = 11`, 12 Total Modes)**: Blend into a bustling crowd of `24–36` zero-ZDO AI villagers synced at 10 Hz with 60+ FPS interpolation! Hiders wear matching villager outfits, swap bodies with nearby NPCs (`[G]`, `4s` CD), and complete 3 glowing Rune-Touch tasks (`[E]`, `+30` pts + `+1` Smoke Puff, *Crowd Impostor* award), while Seekers hitting innocent villagers take `1.5x` whiff damage and trigger a crowd scatter.
- **Live Balance Studio (`PropHuntBalance.json` & `/ph profile`)**: Hot-reload `40+` balance parameters on disk with automatic `PH_BalanceSync` broadcast to all clients, save/load/reset named server profiles via `/ph profile <save|load|list|reset> [name]` or the new `[F4]` Profile Bar, and tune rules cleanly with non-wrapping `[-]`/`[+]` steppers.
- **Post-v1.4 Hardening**: Unified Seeker Bonemass Surge `[U]` (`99.5%` threshold, `sfx_power_bonemass`, authoritative hit charge), capped combined Hider speed (`1.55x`), server-validated Bifrost Portals (`2.2m` exit offset) & Mead Taps (`<= 4.5m` range), AI bot storm evasion + utility hit detection + spectator fallback, and expanded `/ph audit` across all 12 v1.3–v1.5 prefabs.
- **Verified Valheim 1.0 Release**: Sync protocol v9, `0` build errors, `0` warnings in `ValheimPropHunt.dll`, and **`397 / 397`** passing xUnit + `Mono.Cecil` static audit tests.

## What's New in `v1.4.0`

- **Hugin & Munin — Odin's Tattletale & Bait Ravens**: Synced `OdinRavensEnabled` & `MuninCampThresholdSeconds` mutators (enabled by default in `PartyChaos` & `NightHunt`). Hiders camped within `2.5m` for `>40s` attract **Munin** circling & cawing overhead for `6s` (surviving earns `+40` Odin's Favor + `+1` Smoke Puff); double-tapping **`[T]`** sends **Hugin** to circle an active **`[X]`** Decoy Clone as bait (`20s` cooldown).
- **Forsaken Altar Surges (`[U]`)**: Synced `ForsakenSurgesEnabled` & `ForsakenSurgeDurationSeconds` (`ForsakenSurgeKey = U`; enabled by default in `PartyChaos`). Active play charges a `0–100%` Forsaken Meter unleashing `8s` of **Eikthyr's Bolt** for Hiders (`0` stamina drain, `+22%` move speed, frost immunity) or **Bonemass's Resolve** for Seekers (`-60%` whiff penalty, immunity to Booby-Trap Decoy slow & Ankle-Biter stun).
- **Mistlands "Wisplight & Shroud" Hunt (`WispHunt`)**: New 11th match mode (`MatchMode.WispHunt = 10`, plus `WisplightHuntEnabled`) blankets the sky arena in dense Mistlands fog while Seekers carry orbiting cyan **Dvergr Wisplights** (`8.5m` clearing sphere) and sprinting Hiders shed faint cyan wisp sparks.
- **Bifrost Portal Pairs & Mead Hall Fermenter Taps**: Synced `ArenaPortalsAndMeadEnabled` mutator (enabled by default in `PartyChaos`) spawns a linked `portal_wood` pair on opposite wings (`12s` cooldown, audible `sfx_portal_pass`) plus up to 2 active `fermenter` Mead Taps granting `8s` alternating **Lightfoot Mead** (`+45%` jump) or **Ratatosk Mead** (`+18%` speed).
- **Animations & VFX Polish**: Smooth 60+ FPS Odin Storm Ring pillar rotation & radius interpolation, Freeze Tag petrified frost-cyan ice statue shaders (`vfx_ice_hit`/`sfx_ice_hit`), procedural prop waddle/hop/landing-squash/taunt-bounce (snapping strictly to zero when stationary or `[F]` locked), `0.12s` smooth Ankle-Biter lunge with `CapsuleCastNonAlloc`, Seeker bot `LeftArm` counter-swing + stride bob + synced `isStunned` `22°` stagger wobble, Hider bot scurry hop, and `vfx_dverger_heal_start` on Seeker Echo `[R]`.
- **Zero-GC Performance & Edge-Case Hardening**: Reused static `HashSet<int>` and `ZPackage` buffers on 10–12 Hz bot/storm syncs, O(1) decoy & practice mimic `ZDOID` lookups, cached collider IDs & `EnvSetup` lookups, 0-alloc `StringBuilder` scoreboard formatting, victory horn SFX auto-cleanup, and `PropHuntBotController.DestroyMaterials()`. Hardened mid-round disconnect/reconnect `PeerUid` handling, immediate `PreHide` team-disconnect abort, `PinnedArenaZdos` client cleanup, `Game.Logout` snapshot recovery, `2.5s` airborne-wedge unstuck nudge, `OverlapCapsuleNonAlloc` spawn jitter checks, `48`-char stripped `disguiseName` & `TagSwap` `<= 9.5m` range checks, and per-peer RPC cooldowns.
- **Verified Valheim 1.0 Release**: Sync protocol v8, `0` build errors, `0` warnings in `ValheimPropHunt.dll`, and **`387 / 387`** passing xUnit + `Mono.Cecil` static Valheim 1.0 audit tests.

---

## Cross-Platform Installation

### 1. Windows 1-Click Install & r2modman / Gale `.r2z` Profile Sharing
Recommended for Windows friend groups (PowerShell 5.1+ or PowerShell 7):

```powershell
# Auto-discovers active r2modman / Gale profiles or Steam Valheim and installs/updates ValheimPropHunt:
.\scripts\install-windows.ps1

# Or from the workspace root to install both Prop Hunt + TTT together:
..\scripts\install-windows.ps1 -Mods All

# Or target a specific profile / local release archive:
.\scripts\install-windows.ps1 -ProfilePath "$env:APPDATA\r2modmanPlus-local\Valheim\profiles\PropHunt"
.\scripts\install-windows.ps1 -ZipPath ".\dist\ValheimPropHunt-1.7.0.zip" -DryRun
```

**Sharing a local/GitHub mod setup with friends in r2modman / Gale:**
1. Create a fresh Valheim profile with dependencies `denikson-BepInExPack_Valheim` (`5.4.2360+`) and `ValheimModding-Jotunn` (`2.30.3+`).
2. Import `dist/ValheimPropHunt-1.7.0.zip` (**Settings -> Import local mod**) or run `scripts/install-windows.ps1`.
3. **Important:** Thunderstore profile codes do **not** include locally imported zips! Export a **`.r2z` profile file** (**Settings -> Export profile as a file**) and have friends import that `.r2z` file in 1 click — OR have everyone run `scripts/install-windows.ps1` so everyone stays on the exact same minor version (`EveryoneMustHaveMod`).

### 2. macOS Non-Destructive Modded Launch Harness
Playtest locally on macOS (Apple Silicon & Intel) without modifying a single file inside Steam's `Valheim.app`:
```bash
# One-command Release build + Thunderstore zip + refresh + launch:
bash scripts/launch-macos-modded.sh --build

# Or step-by-step:
bash scripts/setup-macos-modded.sh
bash scripts/verify-macos-harness.sh
bash scripts/launch-macos-modded.sh --dry-run
bash scripts/launch-macos-modded.sh
```
- Uses `${HOME}/Library/Application Support/Steam/steamapps/common/Valheim/Valheim.app` by default (override with `VALHEIM_APP_PATH`).
- Automatically detects Steam `Valheim.app` binary/`Info.plist` SHA-256 drift, re-copies & ad-hoc codesigns `.valheim-macos-profile/ValheimModded.app`, strips quarantine attributes (`xattr -crs`), and preserves vanilla `Valheim.app` 100% untouched.

### 3. Linux / Windows Headless Dedicated Server Setup
1. Install `denikson-BepInExPack_Valheim` (`5.4.2360+`), `ValheimModding-Jotunn` (`2.30.3+`), and copy `plugins/ValheimPropHunt/ValheimPropHunt.dll` into `BepInEx/plugins/ValheimPropHunt/`.
2. **Linux**: Always launch via **`./start_server_bepinex.sh`** (NOT `./valheim_server.x86_64`, which bypasses Doorstop/BepInEx) with **`-crossplay` disabled**:
   ```bash
   chmod +x ./start_server_bepinex.sh
   ./start_server_bepinex.sh -name "Valheim Prop Hunt" -port 2456 -world "PropHunt" -password "changeme" -public 0
   ```
3. **Firewall (`2456–2457/udp`)**: Open Valheim's game & query UDP ports (`2456–2458/udp` if also co-hosting `ValheimTTT`):
   ```bash
   # Linux (ufw):
   sudo ufw allow 2456:2457/udp
   ```
   ```powershell
   # Windows (elevated PowerShell):
   New-NetFirewallRule -DisplayName "Valheim Prop Hunt Server (UDP)" -Direction Inbound -Protocol UDP -LocalPort 2456-2457 -Action Allow
   ```
4. Add admin Steam64 IDs to **`adminlist.txt`** (in your Valheim server save directory). If an unauthorized player runs an admin command, Valheim Prop Hunt logs their exact `hostName` ID on the server console so you can paste it straight into `adminlist.txt`.
5. **Live Config Hot-Reload**: Edit `BepInEx/config/com.nharder.valheimprophunt.cfg` on disk (auto-reloaded via debounced `FileSystemWatcher`), adjust via Jötunn/BepInEx `ConfigurationManager`, or run `/ph reload` in-game — all changes immediately sync to connected clients.

---

## Game Modes (10 Competitive + 2 Solo Practice — 12 Total)

Switch modes in **`F4` -> `[1] Play & Loadout`** or via `/ph mode <name>`:
1. **Standard** — Classic Prop Hunt (`Small 60 HP`, `Medium 100 HP`, `Large 150 HP`, proportional mid-hunt swaps, Final-30s Overdrive). Supports optional AI Seeker Bots (`/ph bots <0-4>`) and AI Hider Bots (`/ph hiderbots <0-6>`), including an automatic solo AI Seeker when starting alone.
2. **Infected** — Starts with 1 Alpha Seeker; eliminated Hiders convert into Seekers after `3s` and add **`+15s`** to the hunt clock (capped at `ActiveHuntSeconds`).
3. **Prop Roulette** — Manual `[G]` swapping is disabled during Active Hunt; every `30s` (configurable `roulettesec`) all alive Hiders automatically morph into a random fitting prop with a 5-second countdown warning.
4. **Doppelganger** — Spawns `15` extra arena-themed mimic props (`mimics`) that emit fake 3D taunts every `15s` and bait Seekers for whiff damage; Hiders recharge `+1` Decoy Clone every `25s`.
5. **Tag Swap** — Zero Spectator downtime! Starts with 1 "It" Seeker; tagging a Hider immediately swaps roles (former Seeker warps to Hider spawn disguised; tagged Hider becomes the new Seeker after `3s`). Tracks **cumulative Hider disguise hold time** across swaps; whoever holds a Hider disguise at `0:00` wins!
6. **Freeze Tag** — Downed Hiders are **petrified in place** at `1 HP` (damage-immune) with frost-cyan ice statue shaders instead of eliminated. Any unfrozen Hider standing within `3m` for `2s` rescues them with `50% HP` + a `1.5s` speed burst (earning the *Team Savior* award)! Seekers win by petrifying all Hiders simultaneously.
7. **Hunter Revenge (`HunterRevenge`)** — Small-prop Hiders unlock **`[K]` Ankle-Biter Tackle** (`14s` default CD, `1.5s` stun) to lunge into Seekers, inflicting a `0.20x` slow stun + knockback and earning the *Ankle Breaker* end-of-round accolade. Also available as a synced mutator (`AnkleBiterEnabled`) across any mode.
8. **Odin's Storm (`StormRoyale`)** — A visible closing storm boundary contracts across the sky arena during the late hunt (`90s` start, `7.5m` min radius, `6 DPS` outside safe ring) with live HUD ring distance/radius indicators, forcing Hiders and Seekers inward. Also available as a synced mutator (`OdinStormRingEnabled`) across any mode.
9. **Mistlands Wisplight & Shroud (`WispHunt`)** — Dense Mistlands fog blankets the arena while Seekers carry orbiting cyan **Dvergr Wisplights** (`8.5m` clearing sphere) and sprinting Hiders shed faint cyan wisp sparks. Also available as a synced mutator (`WisplightHuntEnabled`) across any mode.
10. **Guess Who (`GuessWho`)** — Social-blend crowd stealth! Blend into `24–36` zero-ZDO `VisEquipment` AI villagers featuring fake task inspections, tavern chat clusters, reactive Seeker gaze, and jog bursts. Hiders wear matching villager outfits, press `[G]` within `5m` to Body-Swap (`4s` CD), and complete 3 Rune-Touch objectives (`[E]`), while Seekers striking innocent villagers suffer a `1.5x` whiff penalty and panic scatter.
11. **Solo Practice (`PracticeHider` & `PracticeSeeker`)**:
   - `/ph practice hider` — Sandbox prop testing (disguises, rotation, locking, escapes).
   - `/ph practice seeker` — **Arcade Target Hunt** against fleeing mimic decoys with live accuracy/time tracking and **`S` / `A` / `B` / `C` rank grading**!

---

## Seeker Weapon Kits, Utilities & Crash-Safe Inventory

During `PreHide` (even while blindfolded via **`1`–`4`**) or anytime in **`F4` -> `[1] Play & Loadout`** (`/ph kit <1-4|name>`), every Seeker picks a normalized zero-ZDO temporary kit (full survival inventory is serialized via `ZPackage` + Base64 crash-recovery cache and restored 100% verbatim on match end or alt-F4 recovery):

| Key | Archetype | Weapon | Primary / Secondary | Whiff Penalty | Speed / Reach | Special |
| --- | --- | --- | --- | --- | --- | --- |
| `[1]` | **Scout Blade** | `KnifeChitin` | `25` / `35` dmg | `-3` / `-4 HP` | `1.04x` / `2.25m` | Fast pursuit, low whiff risk |
| `[2]` | **Warden Sword** | `SwordIron` | `35` / `45` dmg | `-5` / `-7 HP` | `1.00x` / `2.25m` | Balanced baseline |
| `[3]` | **Breaker Mace** | `MaceIron` | `50` / `60` dmg | `-8` / `-10 HP` | `0.96x` / `2.25m` | 3-shots Large props, high whiff penalty |
| `[4]` | **Sweeper Polearm** | `AtgeirIron` | `30` / `30` dmg | `-7` / `-10 HP` | `0.98x` / `2.80m` | Unlocks secondary 360° area spin |

**Tactical Utilities** (non-lethal `5 HP` tag, never whiffs, `2.5s` `40%` frost slow):
- **Frost Tag Bow** (`BowHuntsman` + `ArrowFrost`, `12s` CD) — Ranged tag & slow against fleeing props.
- **Harpoon Tether** (`SpearChitin`, `15s` CD) — Short-range tag, slow & gentle pull toward the Seeker.
- **Echo Recon Pulse (`[R]`)** (`20s` default CD) — Emits a proximity ping (`<8m` Very Close / `8–18m` Nearby / `>18m` None) and warns Hiders grazed within `12m`.
- Dark/low-visibility weather presets (**`MidnightTorchlight`**, **`MistyFog`**, **`Thunderstorm`**, **`Blizzard`**) automatically equip an off-hand **`Lantern`** for 1-handed kits!

---

## 1-Click Rule Presets & Sky-Arena Weather

Apply via **`F4`** or `/ph preset <name>` (exact values from `PropCatalog.cs`):

| Preset | Weather | Pre-Hide / Hunt | Prop HP (S / M / L) | Whiff (Air) | Swaps (CD) | Decoy / Smoke (Booby-Trap) | Auto-Taunt / Heal | Seeker Spd / Echo CD | Ankle-Biter | Valheim Twists (Ravens / Surges / Portals&Mead) | Hider Jump / Sprint |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| **`classic`** | `ClearNoon` | `35s` / `240s` | `60 / 100 / 150` | `-5 HP` (Off) | Unlimited (`2s`) | `1` / `1` (On) | `60s` / `+8 HP` | `1.07x` / `20s` | Off | Off / Off / Off | On / On |
| **`partychaos`** | `GoldenSunset` | `25s` / `180s` | `70 / 110 / 160` | `-3 HP` (Off) | Unlimited (`1s`) | `3` / `3` (On) | `35s` / `+12 HP` | `1.12x` / `15s` | **On** | **On / On / On** | On / On |
| **`hardcore`** | `MistyFog` | `30s` / `210s` | `45 / 85 / 130` | `-12 HP` (**On**) | `1` (`5s`) | `0` / `0` (Off) | `45s` / `0 HP` | `1.05x` / `Off` | Off | Off / Off / Off | **Off** / On |
| **`nighthunt`** | `MidnightTorchlight` | `40s` / `240s` | `60 / 100 / 150` | `-6 HP` (Off) | `3` (`3s`) | `1` / `2` (On) | `45s` / `+8 HP` | `1.08x` / `18s` | Off | **On** / Off / Off | On / On |
| **`tinyterror`** | `ClearNoon` (`SmallOnly`) | `30s` / `180s` | `50 / 80 / 120` | `-4 HP` (Off) | `2` (`1.5s`) | `2` / `1` (On) | `30s` / `+5 HP` | `1.12x` / `15s` | **On** | Off / Off / Off | On / On |

**6 Weather Presets** (`/ph set weather <name>`): `ClearNoon`, `GoldenSunset`, `MidnightTorchlight`, `MistyFog`, `Thunderstorm`, `Blizzard`.

---

## Commands & Controls

- `/ph menu` / **`F4`** — 3-tab Valheim woodpanel (`[1] Play & Loadout`, `[2] Rules & Mutators`, `[3] Guide & Controls` — switch tabs live with `1`/`2`/`3`).
- `/ph start [arena|random]` — Launches the configured competitive mode across **9 built-in arenas** (`TavernCourtyard`, `BlackForestOutpost`, `VikingMeadhall`, `MountainKeep`, `DvergrDockyard`, `AshlandsCitadel`, `MistlandsLibrary`, `SunkenCryptCourtyard`, `DeepNorthMeadhall`) on grounded biome clearings (or legacy sky platforms) or custom captured bases.
- `/ph here [radius]` — Starts an instant **Open-World** match right at your current location bordered by 16 zero-ZDO Runic Boundary Wisp Stones.
- `/ph bots <0-4>` — Configures patrolling AI Seeker bots (`0` disables; solo starts automatically spawn 1 AI Seeker).
- `/ph hiderbots <0-6>` — Configures disguised AI Hider bots (`0` disables; bots taunt, pop smoke, flee, and swap disguises for solo or co-op Seeker hunts).
- `/ph spectate` — Opts a late-joining survival player into the active round as a Spectator.
- `/ph practice <hider|seeker> [arena]` — Solo Hider sandbox or fleeing-mimic Arcade Target Hunt with S/A/B/C grading.
- `/ph mode <standard|infected|proproulette|doppelganger|tagswap|freezetag|hunterrevenge|stormroyale|wisphunt>` — Switches competitive mode.
- `/ph preset <classic|partychaos|hardcore|nighthunt|tinyterror>` — Applies a 1-click rule preset.
- `/ph kit <1-4|scout|warden|breaker|sweeper|frost|harpoon>` — Selects your Seeker weapon kit or tactical utility.
- `/ph set <key> <value>` — Live-updates synced server rules (`weather`, `seekers`, `tierfilter`, `maxswaps`, `hiderjump`, `hidersprint`, `loadoutmode`, `roulettesec`, `mimics`, `possess`, `boobydecoys`, `echocd`, `bots`, `hiderbots`, `anklebiter`, `anklebitercd`, `anklebiterstun`, `stormring`, `stormstart`, `stormradius`, `stormdps`, `odinravens`, `muninsec`, `forsakensurge`, `surgesec`, `wisphunt`, `portalsmead`, `huntsec`, `autotaunt`, `whiff`, `airwhiff`, `autochain`, etc.).
- `/ph reload` — Reloads `com.nharder.valheimprophunt.cfg` on the server and syncs all clients.
- `/ph capture [radius] <ArenaName> [--save-only]` — Captures a nearby player base into a sky-safe `.blueprint`.
- `/ph vote <1-4>`, `/ph stop`, `/ph arenas`, `/ph status`, `/ph taunt`, `/ph audit`.

**Controls (12 Default Hotkeys — Zero Suite Overlap):**
- **Hiders**: **`G`** copy/possess prop (`8m`) or Body-Swap in *Guess Who* (`5m`), **`Q`/`E`** rotate `±15°` (`Shift` smooth; `[E]` completes Rune-Touch tasks in *Guess Who*), **`F`** lock position, **`T`** 3D taunt (`+8 HP` & `+15%` burst; double-tap **`[T]`** sends **Hugin** to bait an active decoy when Odin's Ravens are enabled), **`X`** Booby-Trap / Beehive Decoy Clone (**`[Alt+X]`** Loki's Mirage Swap with active decoy), **`C`** Smoke Puff, **`K`** Ankle-Biter Tackle (Small props in `HunterRevenge` or when `AnkleBiterEnabled`), **`U`** Forsaken Surge (**Eikthyr's Bolt** at 100% meter), **`F3`** scoreboard (`Pts` & stats), **`F4`** menu.
- **Seekers**: **`1`–`4`** hot-swap weapon kit during `PreHide` blindfold, **`LMB`/`MMB`** melee & utility attacks, **`E`** ring the arena Dvergr Ward Recon Bell (when enabled), **`R`** Echo Recon Pulse, **`U`** Forsaken Surge (**Bonemass's Resolve** at 100% meter), **`F3`** scoreboard, **`F4`** menu.
- **Spectators**: **`LMB`/`RMB`** cycle third-person follow-cam, **`WASD` + `Space`/`Ctrl`/`Shift`** free-fly.

---

## Local Build & Verification

```bash
export MANAGED_DIR="/path/to/valheim_server_Data/Managed"
dotnet build ValheimPropHunt.sln -c Release -p:ManagedDir="$MANAGED_DIR"
MANAGED_DIR="$MANAGED_DIR" dotnet test -c Release
python3 scripts/package-thunderstore.py --verify-versions
```
