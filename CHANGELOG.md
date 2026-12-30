# Changelog

All notable changes to **Valheim Prop Hunt** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.7.0]

### Added
- **9th Built-In Sky Arena — `DeepNorthMeadhall`**:
  - Added `DeepNorthMeadhall.blueprint`, a Valheim 1.0 Deep North frost Jarl's meadhall and glacial courtyard embedded directly into `ValheimPropHunt.dll` and registered in `SkyArenaManager` (9 total built-in sky arenas).
- **Procedural `4x-SSAA` `64×64` SDF/Vector Icon Atlas (`PropHuntIconAtlas`) & Visual HUD/Menu Upgrade**:
  - Built a headless-safe (`GUIManager.IsHeadless()`), `HideFlags.HideAndDontSave`, `FilterMode.Bilinear`, `TextureWrapMode.Clamp`, `SpriteMeshType.FullRect` procedural 34-icon sprite atlas covering all **9** ability pills (`[G]`, `[F]`, `[T]`, `[X]`, `[Alt+X]`, `[C]`, `[R]`, `[K]`, `[U]`), **12** `MatchMode` crest badges, **4** Seeker weapon kits, **2** Seeker tactical utilities (`FrostTagBow`, `HarpoonTether`), and **7** Tactical Radar legend entries (`Ally`, `Seeker`, `Storm`, `Portal`, `Mead`, `Bell`, `Ping`) — with zero `m_shared.m_icons` vanilla mutations and zero new hotkeys (exact 12-hotkey contract preserved).
  - Wired `PropHuntIconAtlas` into `PropHuntHud` (visual uGUI ability pill strip with ready/cooldown/active tinting, top-bar `MatchMode` crest badge, and compact 7-icon Tactical Radar legend strip under the minimap) and `PropHuntMenuPanel` (mode crest icon + 4 Seeker kit & utility button icons) with clean `PropHuntIconAtlas.Dispose()` teardown.
- **Signature Prop Hunt Animations & `GuessWho` Villager Life**:
  - Upgraded `GuessWho` ambient villagers with bench sitting (`emote_sit`), workbench hammering (`swing_hammer` + zero-ZDO `vfx_SawDust`), hearth rest/relax, and expanded tavern emotes, with Hider mimic parity.
  - Added network-synced 360° pirouette + volume-preserving squash-and-stretch prop taunt animation (working cleanly while `[F]` position-locked) and `[Alt+X]` Mirage Swap 3-echo translucent Bifrost ghost afterimage trail with elastic arrival pop.
- **Expanded Valheim 1.0 Static Audit & Blueprint Regression Suite**:
  - Expanded `ArenaBlueprintValidationTests` to verify all **9** built-in sky arenas including `DeepNorthMeadhall`.
  - Added `ExpansionsV17Tests` (`Mono.Cecil 0.11.6`) verifying `VikingVisualCloneFactory` hashes `"onGround"` (zero `"onground"` typos) and `"swing_longsword0"`, `PropHuntIconAtlas` gates GPU allocations behind `GUIManager.IsHeadless()` with safe texture/sprite flags and 34 unique keys, zero writes to `m_shared.m_icons`, zero `"clap"` emotes, and exactly 12 `ConfigEntry<KeyCode>` hotkeys.

### Fixed
- **AI 2.0 `VikingVisualCloneFactory` Valheim 1.0 Animator Contract**: Fixed `"onground"` -> `"onGround"`, upgraded chain-indexed attack triggers (`"swing_longsword0"`, `"swing_hammer"`, `"bow_fire"`, `"crossbow_fire"`, `"throw_bomb"`, `"knife_stab0"`), added `"statei"`/`"statef"` upper-body weapon stance driving, and expanded the emote hash cache across verified Valheim 1.0 emotes.

## [1.6.1]

### Fixed & Hardened
- **Multi-Round `ValheimPartyHub` Legs (`Rounds >= 2`) & Config Snapshot/Restore**:
  - Fixed `AutoChainNextRoundRoutine` so multi-round PartyHub legs chain cleanly even when `AutoChainRounds` is `false`, preserving the leg's `MatchMode` (`_partyHubLegMode`) across chained rounds.
  - Re-asserted `"ValheimPartyMods.ActiveGamemode"` (`PropHuntState.SetCrossModActiveFlag(true)`) across the `1.5s` inter-round auto-chain delay and exposed `MatchStateMachine.IsPartyHubLegOrStartActive` so `PartyHubCoordinator` never aborts a multi-round leg between rounds.
  - Added `PropHuntConfig.CapturePartyHubConfigSnapshot()` and `RestorePartyHubConfigSnapshot()` so PartyHub twist/mode/bot overrides reset cleanly to a Classic baseline before applying a leg and restore pre-PartyHub host config (and sync to clients) when the leg completes or stops.
- **`PropHuntTacticalRadar` `_FogTex` Material & `uvRect` Lock**:
  - Saved and restored `Minimap.m_mapImageSmall`'s original `material` and `uvRect` alongside its texture, clearing `material = null` and locking `uvRect = (0, 0, 1, 1)` on swap, every radar frame, and via a nested `[HarmonyPatch(typeof(Minimap), nameof(Minimap.CenterMap), new[] { typeof(Vector3) })]` postfix so Valheim's fog-of-war shader/zoom never obscures the 128×128 tactical radar.
- **Loki's Mirage Swap (`[Alt+X]`), Destroyed Decoy HUD State & 2nd-World Disconnect Cleanup**:
  - Applied `PropHuntState.SetLockedYaw(local, newPlayerYaw)` on Mirage Swap so `DisguiseVisualController` immediately renders the swapped prop at the decoy's yaw.
  - Notified owning Hiders when a Seeker or AI Seeker Bot destroys their decoy clone (`ModeEventDecoyState`), clearing `PropHuntHud.SetLocalDecoyCloneActive(false)` and removing the stale decoy-charge fallback from the HUD status pill.
  - Added a clear `"Drop a Decoy Clone [X] first to Mirage Swap!"` center toast when pressing `[Alt+X]` without an active decoy (both locally and on server rejection).
  - Added `CharacterSnapshotService.ClearInMemorySessionOnDisconnect()` and invoked it alongside PartyHub leg state reset in `MatchStateMachine.ResetClientSessionState()` so abrupt disconnects never carry stale in-RAM snapshots into a second world while preserving un-restored disk recovery files.
- **Expanded Regression Suite**: Added unit tests for `ShouldAutoChainNextRound` across PartyHub multi-round legs and `Mono.Cecil` verification of the `Minimap.CenterMap(Vector3)` Harmony patch target.

## [1.6.0]

### Added
- **AI 2.0 — Zero-ZDO `VisEquipment` Vikings & `Y = 5600m` Sky NavMesh**:
  - Upgraded AI Seekers and *Guess Who* crowd villagers from primitive mannequins to authentic skinned Valheim 1.0 `VisEquipment` + `Animator` clones (`VikingVisualCloneFactory`, zero ZDOs, `animator.fireEvents = false`), with 1-to-1 client-side villager `VisEquipment` overrides for human *Guess Who* Hiders.
  - Added guarded `SkyArenaPathfindingPatches` (`Pathfinding.GetTilePos` & `Pathfinding.IsUnderTerrain`) shifting Recast NavMesh baking to `[0m, +6000m]` strictly within the active NE sky-arena quadrant while leaving survival world pathfinding untouched.
  - Upgraded **`GuessWhoSimulation` v2 Crowd Realism**: fake Rune-Touch `InspectTask` channeling near task beacons, `SocialChat` conversation clusters with staggered Valheim emotes, Seeker proximity reactive gaze & step-aside maneuvers, human-like `JogBurst` / redirect / `Hop` cadence variation, and non-omniscient `EvaluateSeekerSuspicionTarget` scoring both NPCs and Hiders equally by observable behavior.
  - Upgraded **Mode-Aware AI Bots**: `WispHunt` / fog / blizzard vision scaling (`WispHuntBotVisionRange`, `FogBotVisionRange`) with wall line-of-sight checks, `FreezeTag` AI bot petrification and ally thawing, `HunterRevenge` / Overdrive Ankle-Biter tackles, Bifrost Portal & Fermenter Mead usage, and AI Seekers actively hunting AI Hiders for complete mixed or spectator/demo matches.
- **Audio Atmosphere & Live `128×128` Tactical Minimap Radar**:
  - Added dynamic `MusicMan` tension cues during Final-30s Overdrive and Storm climax plus `AudioMan.SetIndoor(true)` high-altitude sky wind suppression (restoring prior audio/music state cleanly on exit).
  - Added a zero-GC `4 Hz` `128×128` Tactical Minimap Radar (`Minimap.m_mapImageSmall` swap with `Minimap.UpdateExplore` survival fog-of-war blocking and strict Seeker privacy filtering — Seekers see Storm Ring, allies, Taunt/Echo pings, and Ward Bell pulses, never hidden Hider positions).
- **4 Authentic Valheim 1.0 Signature Twists (Toggleable in `PropHuntBalance.json` & `[F4]`)**:
  - **Weather-Reactive Footprint Trails + Hearth Drying**: Stormy/wet/snowy weather leaves fading zero-ZDO footprints (`FootprintLifetimeSec`); Hiders dry off near burning hearths (`HearthDryRadiusMeters`) or gain permanent immunity when disguised as lit fire-source props.
  - **Loki's Mirage Swap (`[Alt+X]`)**: Reuses existing `[X]` hotkey (`0` new suite hotkeys) to atomically swap positions with an active Decoy Clone (`MirageSwapCooldownSec`), emitting simultaneous `vfx_odin_despawn` smoke puffs at both spots.
  - **"The Bees Are NOT Happy!" Beehive Booby-Decoys**: Armed decoy clones and beehives unleash a buzzing bee swarm distraction (`BeehiveDistractionDurationSec`) and Valheim toast when struck by a Seeker.
  - **Dvergr Ward Recon Bell (`DvergrWardBellInteractable`)**: Arena-center Valheim 1.0 3-method `Hoverable` + `Interactable` bell (`WardBellCooldownSec`) that shivers nearby Hiders while granting affected Hiders bonus Forsaken Surge charge for fair counterplay.
- **`ValheimPartyHub` Provider Bridge (`PartyHubBridge`)**: Added a zero-dependency pure-BCL `AppDomain` bridge registering `"PropHunt"` in `"ValheimPartyMods.Providers"` and publishing normalized round-completion summaries to `"ValheimPartyMods.OnRoundCompleted"` for `[F2]` Party Night playlist rotation.
- **Protocol v10 & Expanded Regression Suite**: Upgraded `PH_ConfigSync` to protocol v10 (syncing server balance profiles and v1.6 settings) and added `ExpansionsV16Tests` covering AI 2.0 crowd/suspicion logic, v1.6 balance JSON/clamping, `PartyHubBridge` round-trips, and `Mono.Cecil 0.11.6` Valheim 1.0 static audits (3-method `Hoverable`, `SkyArenaPathfindingPatches`, `PropSampler` GuessWho guard, zero `Time.set_timeScale`, zero `ZNet.IsDedicated`).

### Fixed & Hardened
- **`GuessWho` Remote Villager Disguise Sync (PH-1)**: Replicated per-Hider villager `VariantId` via `ph_gw_variant` ZDO + `ModeEventGuessWhoHiderVariants` broadcast (including late-join `SendFullSyncToPeer` and `[G]` body swaps) so Seekers and spectators render remote Hiders as villagers instead of armored Vikings.
- **`GuessWho` `[G]` Key Collision (PH-2)**: Guarded `PropSampler` (`ShouldBlockPropSampling`) and `HiderAbilityController` against `MatchMode.GuessWho` so pressing `[G]` cleanly executes Guess Who Body-Swap without triggering prop sampling or bogus cooldown toasts.
- **`GuessWho` + AI Hider Bots Instant Auto-Win (PH-3)**: Enabled AI Hider Villager Impostor Bots in `GuessWho` and added a post-assignment zero-Hider failsafe (`PromoteFallbackHiderFromSeekers`) so matches never launch with `0` Hiders.
- **`TagSwap` + AI Bot Role-Swap Parity & Camera Reset (PH-4)**: Fixed split-brain role counts when AI Seeker or AI Hider Bots score/suffer tags in `TagSwap`, and reset `SpectatorDeathPatches` bot-spectate camera latches whenever a TagSwap player revives into a swapped role.
- **Unified `MaxHiderSpeedMultiplier` & Remote `[F4]` Server Profile List (PH-5)**: Removed dual-cap `Mathf.Min` shadowing between `PropHuntConfig` and `PropHuntBalanceConfig` and synced server profile names in `PH_ConfigSync` so remote `[F4]` admins browse and save server profiles instead of local client disk.

## [1.5.0]

### Added
- **Guess Who Mode (`MatchMode.GuessWho = 11`, 12 Total Modes)**: Added Garry's Mod *Guess Who* social-blend crowd gameplay! Spawns `24–36` zero-ZDO AI villager proxies across 6 tunic/cloak variants synced at 10 Hz via a reusable `ZPackage` with 60+ FPS interpolation. Hiders blend into the crowd as matching villagers, press `[G]` within `5m` to Body-Swap with an NPC (`4s` CD), and complete 3 glowing cyan Rune-Touch objectives (`[E]`, `+30` pts + `+1` Smoke Puff, earning the *Crowd Impostor* award). Seekers striking an innocent villager take `1.5x` whiff penalty and trigger a `3.5s` crowd panic scatter!
- **Live Balance Studio (`PropHuntBalance.json` & `/ph profile`)**: Externalized all `40+` gameplay constants (Tackle, Ravens, Forsaken Surges, Portals, Mead, Freeze Tag, Speed Cap, AI Bots, and Guess Who) into hot-reloadable `BepInEx/config/ValheimPropHunt/PropHuntBalance.json`, synced to clients via `PH_BalanceSync` (gzip-compressed, `256 KiB` safety guard). Added `/ph profile <save|load|list|reset> [name]` and an in-game `[F4]` Profile Bar (`Save` / `Load` / `Reset`).
- **`[F4]` Host Menu Steppers & Full Mutator Controls**: Upgraded numeric rule controls in `[F4]` to non-wrapping `[-]` / `[+]` steppers (Seeker cap up to `6`), exposed `WisplightHuntEnabled`, `MaxHiderSpeedMultiplier`, `GuessWhoNpcCount`, and all v1.4/v1.5 mutators directly in the menu and `/ph set`.
- **Protocol v9 & Expanded Static Audits**: Upgraded `PH_ConfigSync` to protocol v9 with symmetric `ZPackage` CIL verification, zero-ZDO `Instantiate` verification, and **`397 / 397`** passing xUnit + Valheim 1.0 `Mono.Cecil` tests (`0` build errors, `0` warnings in `ValheimPropHunt.dll`).

### Fixed & Hardened
- **Unified Seeker Bonemass Surge (`[U]`)**: Removed duplicate Seeker `[U]` keypress handling and the passive proximity HP-drop loop; Bonemass's Resolve now triggers cleanly at `99.5%` threshold with `sfx_power_bonemass`, `"BONEMASS'S RESOLVE!"` HUD/VFX, and authoritative hit-based charge from `ForcedPvpPatches` and bot hit handlers.
- **Role-Transition & Stacking Guards**: Cleared Forsaken Surge & Mead buff state on Spectator entry, Infected/TagSwap conversion, and Freeze Tag petrification; capped combined Hider movement speed multipliers (`MaxHiderSpeedMultiplier = 1.55f`); locked `[X]`/`[C]` ability uses during `PreHide`; applied Bonemass whiff reduction directly in `SwingWrongHitDebouncer` before DamageText/HUD feedback.
- **Server-Authoritative Portals & Mead Taps**: Enforced `<= 4.5m` distance + alive/non-petrified checks + server cooldowns on both Bifrost Portals (arriving horizontally offset `2.2m` from the exit portal to avoid instant bounce) and Mead Hall Fermenter Taps (broadcasting shared 3D sip SFX).
- **AI Bot Combat, Storm Survival & Spectator Fallback**: Synced AI Seeker melee damage to `EffectiveSeekerMeleeDamage`, AI Hider HP to tier configs, and curated prop picks to `PropWhitelist.Entries`; added Odin's Storm ring evasion for settled AI Hider bots, Frost Tag Bow / Harpoon Tether hit detection on AI Hider bots, Munin camping notifications to AI Seeker bots, and `[LMB]`/`[RMB]` spectator fallback to follow live AI Bots when 0 human targets remain.
- **Expanded `/ph audit`**: Live prefab audit now checks all 12 v1.3–v1.5 prefabs (`vfx_GP_Eikthyr`, `vfx_GP_Bonemass`, `sfx_GP_Activation`, `sfx_power_eikthyr`, `sfx_potion_health_medium`, `vfx_portal`, `sfx_portal_pass`, `Hugin`, `Munin`, `portal_wood`, `vfx_ice_hit`, `Dverger`).

## [1.4.0]

### Added
- **Hugin & Munin — Odin's Tattletale & Bait Ravens**: Added `OdinRavensEnabled` and `MuninCampThresholdSeconds` (default `40s`; enabled by default in `PartyChaos` and `NightHunt`). Hiders camped within `2.5m` for `>40s` attract **Munin** circling and cawing overhead for `6s` (surviving earns `+40` Odin's Favor + `+1` Smoke Puff); double-tapping `[T]` dispatches **Hugin** to circle an active `[X]` Decoy Clone as bait (`20s` cooldown).
- **Forsaken Altar Surges (`[U]`)**: Added `ForsakenSurgesEnabled`, `ForsakenSurgeDurationSeconds` (default `8s`), and `ForsakenSurgeKey = U` (enabled by default in `PartyChaos`). Active play fills a `0–100%` Forsaken Meter unleashing `8s` of **Eikthyr's Bolt** for Hiders (`0` stamina drain, `+22%` move speed, frost immunity) or **Bonemass's Resolve** for Seekers (`-60%` whiff penalty, immunity to Booby-Trap Decoy slow and Ankle-Biter stun).
- **Mistlands "Wisplight & Shroud" Hunt (`MatchMode.WispHunt = 10`)**: Added the 11th match mode (`WispHunt`) plus the synced `WisplightHuntEnabled` mutator, blanketing the sky arena in dense Mistlands fog while Seekers carry orbiting cyan **Dvergr Wisplights** (`8.5m` clearing sphere) and sprinting Hiders shed faint cyan wisp sparks.
- **Bifrost Portal Pairs & Mead Hall Fermenter Taps**: Added `ArenaPortalsAndMeadEnabled` (enabled by default in `PartyChaos`), spawning a linked `portal_wood` pair on opposite arena wings (`12s` cooldown, audible `sfx_portal_pass`) plus up to 2 active `fermenter` Mead Taps granting `8s` alternating **Lightfoot Mead** (`+45%` jump) or **Ratatosk Mead** (`+18%` speed).
- **11 Match Modes, Sync Protocol v8 & 12 Conflict-Free Hotkeys**: Expanded to 11 total modes (9 competitive + 2 solo practice) across 8 built-in sky arenas, upgraded `PH_ConfigSync` to protocol v8, kept all 12 default hotkeys (`F4`, `F3`, `G`, `Q`, `E`, `F`, `T`, `X`, `C`, `R`, `K`, `U`) 100% conflict-free with `ValheimTTT`, and verified `0` build errors, `0` warnings in `ValheimPropHunt.dll`, and `387 / 387` passing xUnit + Valheim 1.0 `Mono.Cecil` static audit tests.

### Changed
- **Animations & VFX Polish**: Added smooth 60+ FPS Odin Storm Ring pillar rotation and radius interpolation; Freeze Tag petrified frost-cyan ice statue shaders with `vfx_ice_hit`/`sfx_ice_hit`; procedural local-space prop waddle, hop, landing-squash, and taunt-bounce (snapping strictly to zero when stationary or `[F]` locked); `0.12s` smooth Ankle-Biter lunge with `CapsuleCastNonAlloc`; Seeker bot `LeftArm` counter-swing, stride bob, and synced `isStunned` `22°` stagger wobble; Hider bot scurry hop; and `vfx_dverger_heal_start` on Seeker Echo `[R]`.
- **Zero-GC Hot-Path Performance & Cleanup**: Reused static `HashSet<int>` and `ZPackage` buffers across 10–12 Hz bot and storm syncs, moved decoy and practice mimic lookups to O(1) `ZDOID` maps, cached collider IDs and `EnvSetup` weather lookups, switched scoreboard formatting to 0-alloc `StringBuilder`, added `Destroy(instance, 5f)` cleanup on victory horn SFX, and added `PropHuntBotController.DestroyMaterials()` teardown.

### Fixed
- **Multiplayer & Edge-Case Hardening**: Fixed stale `PeerUid` state on mid-round disconnect -> reconnect, immediate `PreHide` abort when a team disconnects, `PinnedArenaZdos` client cleanup, `Game.Logout` snapshot recovery, `2.5s` airborne-wedge unstuck nudge, `OverlapCapsuleNonAlloc` spawn jitter validation, `48`-char stripped `disguiseName` sanitization, `TagSwap` `<= 9.5m` range enforcement, and per-peer RPC cooldowns.

## [1.3.0]

### Added
- **Hunter Revenge Mode & Ankle-Biter Tackle (`[K]`)**: Added `MatchMode.HunterRevenge` (*Hunter Revenge*) and the synced `AnkleBiterEnabled` mutator (`AnkleBiterCooldownSeconds = 14s`, `AnkleBiterStunSeconds = 1.5s`; enabled by default in `PartyChaos` and `TinyTerror` rule presets, off in `Classic`). Small-prop Hiders can lunge forward with `TackleKey = K` (de-conflicted from `ValheimTTT`'s `V` Proximity PTT) to trip Seekers with a `0.20x` slow stun and knockback, earning the *Ankle Breaker* end-of-round accolade.
- **AI Hider Bots (`0–6`)**: Added configurable `BotHiderCount` (`0–6`), `/ph hiderbots <0-6>`, and a `[F4]` host lobby selector for solo or co-op Seeker hunting against disguised AI Hider Bots that taunt, pop smoke, flee when threatened, and swap disguises.
- **Shrinking Odin's Storm Ring (`StormRoyale`)**: Added `MatchMode.StormRoyale` (*Odin's Storm*) and the synced `OdinStormRingEnabled` mutator (`OdinStormStartSeconds = 90s`, `OdinStormMinRadiusMeters = 7.5m`, `OdinStormDps = 6 DPS`), rendering a visible closing storm boundary in the sky arena with live HUD ring distance/radius indicators and periodic storm DPS outside the safe zone.
- **3 New Built-In Sky Arenas (8 Total)**: Added `AshlandsCitadel`, `MistlandsLibrary`, and `SunkenCryptCourtyard` embedded `.blueprint` arenas alongside `TavernCourtyard`, `BlackForestOutpost`, `VikingMeadhall`, `MountainKeep`, and `DvergrDockyard`.
- **10 Total Match Modes & 11 Zero-Overlap Hotkeys**: Expanded `MatchMode` to 10 total modes (8 competitive + 2 solo practice), upgraded `PH_ConfigSync` to protocol v7, and kept all 11 default hotkeys (`F4`, `F3`, `G`, `Q`, `E`, `F`, `T`, `X`, `C`, `R`, `K`) 100% conflict-free with `ValheimTTT`.
- **Verification**: Verified clean Release build (`0` errors) and `364 / 364` passing xUnit + Valheim 1.0 `Mono.Cecil` static audit tests.

## [1.2.0]

### Added
- **AI Seeker Bots & Solo Play**: Added server-driven AI Seeker bots via `/ph bots <0-4>`, automatic solo AI Seeker spawning for 1-player practice/play, and fleeing-mimic Arcade Target Hunt scoring with `S` / `A` / `B` / `C` ranks.
- **Seeker `[R]` Echo Recon Pulse**: Added a tactical recon ability for Seekers that emits a directional audio/visual ping to locate nearby disguised Hiders on a balanced cooldown.
- **Booby-Trap Decoy Clones**: Hider `[X]` decoy clones now arm as booby traps that trigger a brief feedback punish/slow when struck by an unsuspecting Seeker.
- **Possess Prop Swap-in-Place Mutator**: Added the Possess Prop mutator allowing Hiders to swap positions directly into a sampled world prop without breaking cover.
- **3-Tab `[F4]` Menu & Guide Tab**: Upgraded the `F4` menu to a 3-tab layout with `[1]`/`[2]`/`[3]` tab hotkeys and an in-game Guide tab, synced `ActiveRulePreset` display with automatic `Custom` detection, dynamic mode and preset descriptions, arena-aware Practice launching, and safe timestamped Base Capture naming.
- **Scoring & Superlatives**: Added `SurvivalScore` tracking, the *Tiny Daredevil* end-of-round award, a `Pts` column on the live scoreboard, and cumulative `TagSwap` hold-time tracking.
- **Late-Joiner Spectating**: Added `/ph spectate` so late-joining peers can safely observe an active round in the sky arena with full survival isolation from active players.
- **Dual-Mod Coexistence with `ValheimTTT`**: Shifted the default sky-arena origin to `(4096, 5600, 4096)` (clear of `(0, 0)` world spawn and separate from `ValheimTTT`'s arena zone) and added a shared `AppDomain` active-match mutex so both mods can coexist in the same Valheim installation without session collisions.

### Fixed & Hardened
- **Crash-Safe Per-Player Recovery**: Upgraded character snapshots to per-player atomic crash-recovery files, automatic disconnect recovery saves, and clean Hider gear unequip/restore across disguise and round boundaries.
- **Combat & Stealth Edge Cases**: Blocked `HarpoonTether` throws during invalid states and ensured harpoon pulls cleanly break `[F]` position lock; fixed long-range hover-snipe stealth leaks; wired `ColliderRadiusHint` into prop capsule collider sizing.
- **Security & Valheim 1.0 Static Audits**: Enforced `IsFromAuthoritativeServer` sender validation across all 11 client RPC handlers and expanded `Mono.Cecil` static audit tests to assert client RPC sender authorization and zero `ZNet.IsDedicated` calls.

## [1.1.0]

### Added
- **Six Competitive Game Modes**: Added `Standard`, `Infected`, `PropRoulette`, `Doppelganger`, `TagSwap`, and `FreezeTag` with mode-specific scoring, events, and end-of-round superlatives.
- **Seeker Weapon Kits & Tactical Utilities**: Added 4 Seeker weapon archetypes (`ScoutBlade`, `WardenSword`, `BreakerMace`, `SweeperPolearm`) and 2 non-lethal tactical utilities (`FrostTagBow`, `HarpoonTether`) via zero-ZDO temporary kit cloning and full inventory snapshots.
- **Six Weather Presets**: Added 6 configurable sky-arena lighting and atmosphere presets (`Clear`, night/storm variants, and automatic Seeker off-hand lantern in dark weather).
- **1-Click Rule Presets & Hot-Reload**: Added `Classic`, `PartyChaos`, `Hardcore`, `NightHunt`, and `TinyTerror` rule presets alongside admin-synced config hot-reload (`/ph reload`).
- **Live Base Capture**: Added `/ph capture` to snapshot nearby player builds into reusable, enclosed sky-arena `.blueprint` maps.
- **`F4` Lobby & Rules Menu**: Added an in-game Valheim woodpanel menu for loadout selection, map selection, voting, and live admin rule toggles.
- **Cross-Platform Installers & Packaging**: Added `scripts/install-windows.ps1`, hardened macOS modded harness scripts, `scripts/package-thunderstore.py`, and tag-verified GitHub Release automation.

## [1.0.0]

### Added
- **Initial Valheim 1.0 Release**: Drop-in, host-authoritative Prop Hunt minigame running in non-persistent sky arenas at `Y = 5600m` with listen-server and dedicated-server parity.
- **5 Embedded Sky Arenas**: Shipped `TavernCourtyard`, `BlackForestOutpost`, `VikingMeadhall`, `MountainKeep`, and `DvergrDockyard` blueprints with randomized prop-group spawning and `UpgradeWorld`-style ZDO teardown.
- **45 Curated Props**: Raycast prop sampling across Small, Medium, and Large Valheim 1.0 prefabs with zero-ZDO visual cloning, `VisEquipment` hiding, and clamped `CapsuleCollider` resizing.
- **3rd-Person Orbit Camera & Melee Verticality**: Added rotation-locked free-look camera (`Q`/`E` nudge, `F` position lock), gamepad right-stick support, and `m_maxYAngle = 180°` Seeker melee verticality.
- **6 Stealth-Leak Patches & Asymmetric Combat**: Suppressed EnemyHud nameplates, minimap pins, hover leaks, footsteps/VFX, mob aggro, and noise; added forced PvP, indestructible arenas, swing-ID debounced whiff penalties, and spectator deaths.
- **3D Spatial Taunts & Crash-Safe Snapshots**: Added rate-limited 3D spatial taunts, blocked save writes during matches, and implemented the `Mono.Cecil` static Harmony hook and CIL `assembly_*` audit suite.
