# Valheim Prop Hunt

A crash-safe, Valheim 1.0 multiplayer **Prop Hunt** minigame mod designed for PC Steam friend groups (3–10 players, listen-server and dedicated-server compatible).

## Documentation & Engineering Specs
- **[PLAN.md](PLAN.md)** — Full architecture, `.csproj` & CI setup, network ZDO/RPC protocol, 45-prop whitelist, Valheim 1.0 Harmony signatures, sky arena blueprint spec, and playtest checklist.
- **[PROMPTS.md](PROMPTS.md)** — Ready-to-run `/teamwork`, `/swarm`, and `/goal` autonomous build prompts.
- **[AGENTS.md](AGENTS.md)** — Always-on engineering rules and non-negotiable Valheim 1.0 Prop Hunt invariants.
- **[../RESEARCH.md](../RESEARCH.md)** — Shared Valheim 1.0 modding research, verified API signatures, and headless depot tooling notes.

## Local Build & Verification

### 1. Fetch Valheim 1.0 Managed Assemblies
Populate either `../.valheim-server/valheim_server_Data/Managed` (shared across mods) or `./.valheim-server/valheim_server_Data/Managed` via Steam `DepotDownloader` (`-app 896660 -depot 896662`), or point `MANAGED_DIR` to an existing Valheim 1.0 installation:

```bash
export MANAGED_DIR="/path/to/valheim_server_Data/Managed"
```

### 2. Build & Run Cecil + Unit Tests
```bash
dotnet build -c Release -p:ManagedDir="$MANAGED_DIR"
MANAGED_DIR="$MANAGED_DIR" dotnet test -c Release
```

`dotnet test` runs:
- **`HookCheckTests`** (`Mono.Cecil 0.11.6`): Validates every `[HarmonyPatch]` signature and every CIL `assembly_*` member reference directly against Valheim 1.0 Managed DLLs.
- **`BlueprintParserTests`**: Validates 9-column, 15-column, `0.5_a` chance-group parsing, and the embedded `TavernCourtyard.blueprint`.
- **`SwingDebounceTests`**: Validates once-per-swing wrong-hit penalties and valid-Hider hit waivers.

## Friend-Group Setup (r2modman / Gale)

1. Install **r2modman** or **Gale** and create a fresh Valheim profile for your group.
2. Install dependencies:
   - `denikson-BepInExPack_Valheim`
   - `ValheimModding-Jotunn` (`2.30.3+`)
3. Import `dist/ValheimPropHunt-1.0.0.zip` (**Settings -> Import local mod**) and share the profile code with friends so everyone has the exact same minor version (`EveryoneMustHaveMod`).
4. Launch Valheim on PC Steam with **Crossplay disabled** (both listen-server and dedicated-server supported).
5. In-game (host or dedicated-server admin):
   - `/ph start [arena|random]` — Snapshots all players, spawns a `Y = 5600m` sky arena (cycles across 5 built-in multi-biome maps: `TavernCourtyard`, `BlackForestOutpost`, `VikingMeadhall`, `MountainKeep`, `DvergrDockyard`), blindfolds Seekers for `35s`, and starts the round. Solo players automatically enter Hider Practice mode.
   - `/ph practice [hider|seeker] [arena]` — Solo sandbox to test Hider prop-copying/controls or Seeker Decoy Hunt (`6` randomized taunting decoy props).
   - `/ph stop` — Safely aborts the round, restores snapshots (position, HP/stamina/eitr, item durabilities), and cleans up all non-persistent arena ZDOs.
   - `/ph arenas` — Lists built-in and custom `.blueprint` arenas.
   - `/ph audit` — Runs a live `ZNetScene` prefab verification across all 45 whitelist props and 5 built-in arenas.
6. Controls:
   - **Hiders**: **`G`** copy prop (`8m`, auto-aligns yaw), **`Q` / `E`** rotate `±15°` (`Shift` for smooth), **`F`** grounded position lock, **`T`** 3D taunt (`+8 HP` & `+15%` burst speed), **`F3`** match scoreboard.
   - **Spectators**: **`LMB` / `RMB`** cycle third-person player follow-cam, **`WASD` + `Space`/`Ctrl`/`Shift`** detach into free-fly.
