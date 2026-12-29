# Changelog

All notable changes to **Valheim Prop Hunt** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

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
