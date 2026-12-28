# Valheim Prop Hunt

A crash-safe, Valheim 1.0 multiplayer **Prop Hunt** minigame mod designed for PC Steam friend groups (3–10 players, listen-server and dedicated-server compatible) featuring **6 competitive game modes**, **4 Seeker weapon archetypes + tactical utilities**, **6 sky-arena weather presets**, **1-click rule presets**, and **crash-safe inventory + character snapshots**.

## Documentation & Engineering Specs
- **[PLAN.md](PLAN.md)** — Full architecture, `.csproj` & CI setup, network ZDO/RPC protocol, 45-prop whitelist, Valheim 1.0 Harmony signatures, sky arena blueprint spec, v1.1.0 systems, and playtest checklist.
- **[PROMPTS.md](PROMPTS.md)** — Ready-to-run `/teamwork`, `/swarm`, and `/goal` autonomous build prompts.
- **[AGENTS.md](AGENTS.md)** — Always-on engineering rules and non-negotiable Valheim 1.0 Prop Hunt invariants.
- **[../RESEARCH.md](../RESEARCH.md)** — Shared Valheim 1.0 modding research, verified API signatures, and headless depot tooling notes.

---

## Cross-Platform Installation

### 1. Windows 1-Click Install & r2modman / Gale `.r2z` Profile Sharing
Recommended for Windows friend groups (PowerShell 5.1+ or PowerShell 7):

```powershell
# Auto-discovers active r2modman / Gale profiles or Steam Valheim and installs/updates ValheimPropHunt:
.\scripts\install-windows.ps1

# Or target a specific profile / local release archive:
.\scripts\install-windows.ps1 -ProfilePath "$env:APPDATA\r2modmanPlus-local\Valheim\profiles\PropHunt"
.\scripts\install-windows.ps1 -ZipPath ".\dist\ValheimPropHunt-1.1.0.zip" -DryRun
```

**Sharing a local/GitHub mod setup with friends in r2modman / Gale:**
1. Create a fresh Valheim profile with dependencies `denikson-BepInExPack_Valheim` (`5.4.2360+`) and `ValheimModding-Jotunn` (`2.30.3+`).
2. Import `dist/ValheimPropHunt-1.1.0.zip` (**Settings -> Import local mod**) or run `scripts/install-windows.ps1`.
3. **Important:** Thunderstore profile codes do **not** include locally imported zips! To share your exact profile with friends, export a **`.r2z` profile file** (**Settings -> Export profile as a file**) and have friends import that `.r2z` file — OR have everyone run `scripts/install-windows.ps1` so everyone stays on the exact same minor version (`EveryoneMustHaveMod`).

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
1. Install `denikson-BepInExPack_Valheim`, `ValheimModding-Jotunn` (`2.30.3+`), and copy `plugins/ValheimPropHunt/ValheimPropHunt.dll` into `BepInEx/plugins/ValheimPropHunt/`.
2. Launch your dedicated server with **`-crossplay` disabled** (PC Steam direct networking for lowest latency and full ZDO reliability).
3. Add admin Steam64 IDs to **`adminlist.txt`** (in your Valheim server save directory). If a player runs an admin command without permission, Valheim Prop Hunt logs their exact `hostName` ID on the server console so you can paste it straight into `adminlist.txt`.
4. **Live Config Hot-Reload:** Edit `BepInEx/config/com.nharder.valheimprophunt.cfg` on disk (auto-reloaded on the main thread via debounced `FileSystemWatcher`), adjust via Jötunn/BepInEx `ConfigurationManager`, or run `/ph reload` in-game — all changes immediately sync to connected clients in both Lobby and active matches.

---

## Game Modes (6 Competitive + 2 Solo Practice)

Switch modes in **`F4` -> Play & Loadout** or via `/ph mode <name>`:
1. **Standard** — Classic Prop Hunt (`Small 60 HP`, `Medium 100 HP`, `Large 150 HP`, proportional mid-hunt swaps, Final-30s Overdrive).
2. **Infected** — Starts with 1 Alpha Seeker; eliminated Hiders convert into Seekers after `3s` and add **`+15s`** to the hunt clock (capped at `ActiveHuntSeconds`).
3. **Prop Roulette** — Manual `[G]` swapping is disabled during Active Hunt; every `30s` (configurable `roulettesec`) all alive Hiders automatically morph into a random fitting prop with a 5-second countdown warning!
4. **Doppelganger** — Spawns `15` extra arena-themed mimic props (`mimics`) that emit fake 3D taunts every `15s` and bait Seekers for whiff damage; Hiders recharge `+1` Decoy Clone every `25s`.
5. **Tag Swap** — Zero Spectator downtime! Starts with 1 "It" Seeker; tagging a Hider immediately swaps roles (former Seeker warps to Hider spawn disguised; tagged Hider becomes the new Seeker after `3s`). Whoever holds a Hider disguise at `0:00` wins!
6. **Freeze Tag** — Downed Hiders are **petrified in place** at `1 HP` (damage-immune) instead of eliminated. Any unfrozen Hider standing within `3m` for `2s` rescues them with `50% HP` + a `1.5s` speed burst (earning the *Team Savior* award)! Seekers win by petrifying all Hiders simultaneously.
7. **Solo Practice** (`/ph practice hider` & `/ph practice seeker`) — Sandbox prop testing or 6-decoy Seeker target hunt.

---

## Seeker Weapon Kits, Utilities & Crash-Safe Inventory

During `PreHide` (even while blindfolded via **`1`–`4`**) or anytime in **`F4` -> Play & Loadout** (`/ph kit <1-4|name>`), every Seeker picks a normalized zero-ZDO temporary kit (full survival inventory is serialized via `ZPackage` + Base64 crash-recovery cache and restored 100% verbatim on match end or alt-F4 recovery):

| Key | Archetype | Weapon | Primary / Secondary | Whiff Penalty | Speed / Reach | Special |
| --- | --- | --- | --- | --- | --- | --- |
| `[1]` | **Scout Blade** | `KnifeChitin` | `25` / `35` dmg | `-3` / `-4 HP` | `1.04x` / `2.25m` | Fast pursuit, low whiff risk |
| `[2]` | **Warden Sword** | `SwordIron` | `35` / `45` dmg | `-5` / `-7 HP` | `1.00x` / `2.25m` | Balanced baseline |
| `[3]` | **Breaker Mace** | `MaceIron` | `50` / `60` dmg | `-8` / `-10 HP` | `0.96x` / `2.25m` | 3-shots Large props, high whiff penalty |
| `[4]` | **Sweeper Polearm** | `AtgeirIron` | `30` / `30` dmg | `-7` / `-10 HP` | `0.98x` / `2.80m` | Unlocks secondary 360° area spin |

**Tactical Utilities** (non-lethal `5 HP` tag, never whiffs, `2.5s` `40%` frost slow):
- **Frost Tag Bow** (`BowHuntsman` + `ArrowFrost`, `12s` CD) — Ranged tag & slow against fleeing props.
- **Harpoon Tether** (`SpearChitin`, `15s` CD) — Short-range tag, slow & gentle pull toward the Seeker.
- Dark weather presets (`MidnightTorchlight`, `Thunderstorm`, `Blizzard`) automatically equip an off-hand `Lantern` for 1-handed kits!

---

## 1-Click Rule Presets & Sky-Arena Weather

Apply via **`F4`** or `/ph preset <name>`:
- **`classic`** — Balanced `ClearNoon` baseline (`240s` hunt, `-5 HP` whiff, `60/100/150` HP, unlimited swaps).
- **`partychaos`** — `GoldenSunset`, fast `180s` hunt, `-3 HP` whiff, `2` Decoy & `2` Smoke charges, frequent `30s` auto-taunts.
- **`hardcore`** — `MistyFog`, `-10 HP` whiff + air-whiff penalties, `0` mid-hunt disguise swaps, no Hider jump/sprint.
- **`nighthunt`** — `MidnightTorchlight` lantern atmosphere with moody `210s` stalking.
- **`tinyterror`** — `ClearNoon`, `SmallOnly` prop tier filter (`45 HP`), fast `150s` chaos.

**6 Weather Presets** (`/ph set weather <name>`): `ClearNoon`, `GoldenSunset`, `MidnightTorchlight`, `MistyFog`, `Thunderstorm`, `Blizzard`.

---

## Commands & Controls

- `/ph menu` / **`F4`** — 2-tab Valheim woodpanel (`[1] Play & Loadout` for everyone + `[2] Rules & Mutators` for admins).
- `/ph start [arena|random]` — Launches the configured competitive mode across 5 built-in arenas (`TavernCourtyard`, `BlackForestOutpost`, `VikingMeadhall`, `MountainKeep`, `DvergrDockyard`) or custom captured bases.
- `/ph mode <standard|infected|proproulette|doppelganger|tagswap|freezetag>` — Switches competitive mode.
- `/ph preset <classic|partychaos|hardcore|nighthunt|tinyterror>` — Applies a 1-click rule preset.
- `/ph kit <1-4|scout|warden|breaker|sweeper|frost|harpoon>` — Selects your Seeker weapon kit or tactical utility.
- `/ph set <key> <value>` — Live-updates 31 synced rules (`weather`, `seekers`, `tierfilter`, `maxswaps`, `hiderjump`, `hidersprint`, `loadoutmode`, `roulettesec`, `mimics`, `huntsec`, `autotaunt`, `whiff`, `autochain`, etc.).
- `/ph reload` — Reloads `com.nharder.valheimprophunt.cfg` on the server and syncs all clients.
- `/ph capture [radius] <ArenaName> [--save-only]` — Captures a nearby player base into a sky-safe `.blueprint`.
- `/ph vote <1-4>`, `/ph stop`, `/ph arenas`, `/ph status`, `/ph taunt`, `/ph audit`.

**Controls:**
- **Hiders**: **`G`** copy prop (`8m`), **`Q`/`E`** rotate `±15°` (`Shift` smooth), **`F`** lock position, **`T`** 3D taunt (`+8 HP` & `+15%` burst), **`X`** Decoy Clone, **`C`** Smoke Puff, **`F3`** scoreboard, **`F4`** menu.
- **Seekers**: **`1`–`4`** hot-swap weapon kit during `PreHide` blindfold, **`LMB`/`MMB`** melee & utility attacks, **`F3`** scoreboard, **`F4`** menu.
- **Spectators**: **`LMB`/`RMB`** cycle third-person follow-cam, **`WASD` + `Space`/`Ctrl`/`Shift`** free-fly.

---

## Local Build & Verification

```bash
export MANAGED_DIR="/path/to/valheim_server_Data/Managed"
dotnet build ValheimPropHunt.sln -c Release -p:ManagedDir="$MANAGED_DIR"
MANAGED_DIR="$MANAGED_DIR" dotnet test -c Release
python3 scripts/package-thunderstore.py --verify-versions
```
