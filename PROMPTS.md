# Autonomous Execution Prompts — Valheim Prop Hunt

Three copy-paste-ready autonomous prompts scoped to `/Users/nharder/Desktop/Games/valheim-mods/valheim-prop-hunt`. Always read `AGENTS.md` and `PLAN.md` before executing.

---

## 1. `/teamwork` Prompt (Parallel 5-Worker Subagent Build)

```text
/teamwork Build the complete Valheim 1.0 Prop Hunt mod in `/Users/nharder/Desktop/Games/valheim-mods/valheim-prop-hunt` strictly following `AGENTS.md` and `PLAN.md`.

### Coordinator Rules
- Read `AGENTS.md` and `PLAN.md` first.
- Launch 5 parallel subagents (`invoke_subagent`) with STRICT non-overlapping file ownership below.
- Do NOT edit files owned by workers until workers report completion.
- Keep `src/ValheimPropHunt/Plugin.cs`, `ValheimPropHunt.sln` final verification, `DepotDownloader` check (`../scripts/fetch-valheim-managed.sh`), `dotnet build -c Release`, `dotnet test`, and Thunderstore `.zip` packaging in the coordinator.

### Parallel Worker Ownership
1. **Worker 1 — Build, CI & Cecil Harness**
   - Owns: `ValheimPropHunt.sln`, `src/ValheimPropHunt/ValheimPropHunt.csproj`, `src/ValheimPropHunt/Config/PropHuntConfig.cs`, `packaging/manifest.json`, `packaging/icon.png` (256x256 PNG), `packaging/thunderstore.toml`, `.github/workflows/ci.yml`, `.github/workflows/daily-depot-check.yml`, `tests/ValheimPropHunt.Tests/ValheimPropHunt.Tests.csproj`, `tests/ValheimPropHunt.Tests/HookCheckTests.cs`.
   - Must configure `net48` + `JotunnLib 2.30.3` (`ExcludeAssets="build;buildTransitive" PrivateAssets="all"`), `BepInEx.Core 5.4.21`, `HarmonyX 2.10.2`, `BepInEx.AssemblyPublicizer.MSBuild 0.4.3`, `BepInEx.Analyzers 1.0.8`, `Microsoft.NETFramework.ReferenceAssemblies 1.0.3`, `ManagedDir` fallback (`../.valheim-server/valheim_server_Data/Managed` then `./.valheim-server/valheim_server_Data/Managed`), and full `Mono.Cecil 0.11.6` Harmony hook + CIL `assembly_*` member audit in `HookCheckTests.cs`.

2. **Worker 2 — Disguise & Prop Sampler**
   - Owns: `src/ValheimPropHunt/Config/PropWhitelist.cs`, `src/ValheimPropHunt/Disguise/PropCloneFactory.cs`, `src/ValheimPropHunt/Disguise/DisguiseVisualController.cs`, `src/ValheimPropHunt/Disguise/PropSampler.cs`, `src/ValheimPropHunt/Disguise/VisEquipmentPatches.cs`.
   - Must enforce inactive `PropVisualHolder` + `ZNetView.m_forceDisableInit = true` `try/finally`, 6-stage `DestroyImmediate` strip order, all Valheim 1.0 integer-hash `VisEquipment` slots + trinket + `m_bodyModel` + lights/particles hiding, `ShadowCastingMode.Off`, `AnimatorCullingMode.AlwaysAnimate`, `Character.SetVisible` Postfix + `m_lodVisible` reset, 45-prop tiered whitelist, and scan-time safe hover caching.

3. **Worker 3 — Camera, Colliders & Melee Verticality**
   - Owns: `src/ValheimPropHunt/Camera/PropOrbitCameraPatches.cs`, `src/ValheimPropHunt/Camera/PropColliderController.cs`, `src/ValheimPropHunt/Combat/MeleeVerticalityPatches.cs`.
   - Must implement native 3rd-person orbit using parameterless `ZInput.GetJoyRightStickX()`/`Y()`, `Character.UpdateRotation(float)` & `Player.FaceLookDirection()` Prefixes, `Q`/`E` 15° yaw rotation, `F` position freeze zeroing `movedir` + `m_body.linearVelocity`, `ZoneSystem.instance.GetGroundHeight` camera floor clamp, clamped `CapsuleCollider` (`r: 0.25..0.55f`, `h: 0.5..1.8f`, `center: (0, h*0.5f, 0)`) + `Player.UpdateCrouch(float)` Prefix returning `false`, and `Attack.GetMeleeAttackDir` Prefix + `Finalizer` setting `m_maxYAngle = 180f` for Seekers.

4. **Worker 4 — Stealth, Combat & Spectator**
   - Owns: `src/ValheimPropHunt/Stealth/StealthLeakPatches.cs`, `src/ValheimPropHunt/Stealth/HoverSpoofPatches.cs`, `src/ValheimPropHunt/Combat/ForcedPvpPatches.cs`, `src/ValheimPropHunt/Combat/ArenaDamagePatches.cs`, `src/ValheimPropHunt/Combat/SwingWrongHitDebouncer.cs`, `src/ValheimPropHunt/Combat/SpectatorDeathPatches.cs`, `tests/ValheimPropHunt.Tests/SwingDebounceTests.cs`.
   - Must implement all 6 stealth-leak patches with exact Valheim 1.0 overloads (`FootStep.OnFoot(Transform)`, `BaseAI.IsEnemy(Character, Character)`, `ZNet.RPC_PlayerList(ZRpc, ZPackage)`, 3-method `Hoverable`), forced PvP + disabled toggle, all 6 world damage RPC blocks (`MineRock5.RPC_Damage(long, HitData, int)`, `MineRock.RPC_Hit(long, HitData, int)`), swing-ID 5 HP whiff debouncer + xUnit tests, and tombstoneless/skill-safe Spectator (+ optional Infected Seeker) death handling.

5. **Worker 5 — Match FSM, Snapshots, UI, Audio & Sky Arenas**
   - Owns: `src/ValheimPropHunt/Core/MatchEnums.cs`, `src/ValheimPropHunt/Core/PropHuntState.cs`, `src/ValheimPropHunt/Match/MatchStateMachine.cs`, `src/ValheimPropHunt/Match/CharacterSnapshotService.cs`, `src/ValheimPropHunt/Match/StatNormalizationPatches.cs`, `src/ValheimPropHunt/Arena/BlueprintParser.cs`, `src/ValheimPropHunt/Arena/SkyArenaManager.cs`, `src/ValheimPropHunt/Arena/ZdoArenaCleaner.cs`, `src/ValheimPropHunt/Arena/DefaultArenas/TavernCourtyard.blueprint`, `src/ValheimPropHunt/UI/PropHuntHud.cs`, `src/ValheimPropHunt/Audio/TauntAudioManager.cs`, `tests/ValheimPropHunt.Tests/BlueprintParserTests.cs`.
   - Must implement ZDO keys + all 6 Jötunn CustomRPCs, host FSM (`Lobby -> PreHide(35s) -> ActiveHunt(240s) -> RoundEnd(12s) -> Reset`), `Game.SavePlayerProfile(bool, bool)` + `PlayerProfile.SavePlayerData` blocking, `GUIManager.CustomGUIFront` blindfold/HUD using 5-arg `Character.Message`, 3D `ZSFX` taunts routed to `AudioMan.instance.m_ambientMixer`, 9-col & 15-col + `0.5_a` `.blueprint` parser + unit tests, `Y = 5600m` sky arena with `Vector2s` zone pokes + `EnvMan` daylight + `m_persistent = false`, and `UpgradeWorld` ownership-claiming `ZDOMan` teardown.

### Coordinator Integration & Exit Gate
1. Write `src/ValheimPropHunt/Plugin.cs` wiring BepInEx metadata, `[NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]`, Jötunn RPCs, config, chat commands, and `Harmony.CreateAndPatchAll`.
2. Ensure Valheim 1.0 Managed DLLs exist (run `../scripts/fetch-valheim-managed.sh` if missing).
3. Run `dotnet build -c Release` and fix any cross-module compile issues.
4. Run `dotnet test -c Release` and assert: 0 Cecil Harmony hook failures, 0 unresolved CIL `assembly_*` member references, 100% unit tests passing.
5. Build `dist/ValheimPropHunt-1.0.0.zip` with POSIX forward slashes and verify root `manifest.json` (no BOM), `256x256` `icon.png`, `README.md`, and `plugins/ValheimPropHunt/ValheimPropHunt.dll`.
```

---

## 2. `/swarm` Prompt (Native Shared-Board Swarm Build)

```text
/swarm Coordinate a native swarm in `/Users/nharder/Desktop/Games/valheim-mods/valheim-prop-hunt` to build, verify, and package Valheim Prop Hunt for Valheim 1.0 per `AGENTS.md` and `PLAN.md`.

### Swarm Roster & Workspace Isolation
Spawn 5 builder workers with `workspace: "share"` and 1 verifier with `workspace: "inherit"`:
- `builder-infra` (`workspace: "share"`): Owns `ValheimPropHunt.sln`, `src/ValheimPropHunt/ValheimPropHunt.csproj`, `src/ValheimPropHunt/Config/PropHuntConfig.cs`, `packaging/*`, `.github/workflows/*`, `tests/ValheimPropHunt.Tests/ValheimPropHunt.Tests.csproj`, `tests/ValheimPropHunt.Tests/HookCheckTests.cs`.
- `builder-disguise` (`workspace: "share"`): Owns `src/ValheimPropHunt/Config/PropWhitelist.cs` and `src/ValheimPropHunt/Disguise/*`.
- `builder-camera` (`workspace: "share"`): Owns `src/ValheimPropHunt/Camera/*` and `src/ValheimPropHunt/Combat/MeleeVerticalityPatches.cs`.
- `builder-stealth-combat` (`workspace: "share"`): Owns `src/ValheimPropHunt/Stealth/*`, `src/ValheimPropHunt/Combat/{ForcedPvpPatches,ArenaDamagePatches,SwingWrongHitDebouncer,SpectatorDeathPatches}.cs`, `tests/ValheimPropHunt.Tests/SwingDebounceTests.cs`.
- `builder-match-arena` (`workspace: "share"`): Owns `src/ValheimPropHunt/Core/*`, `src/ValheimPropHunt/Match/*`, `src/ValheimPropHunt/Arena/*`, `src/ValheimPropHunt/UI/*`, `src/ValheimPropHunt/Audio/*`, `tests/ValheimPropHunt.Tests/BlueprintParserTests.cs`.
- `verifier-cecil` (`workspace: "inherit"`): Read/test specialist who runs `dotnet build -c Release`, `dotnet test -c Release` (`Mono.Cecil 0.11.6` Harmony + CIL audit + xUnit tests), and Thunderstore `.zip` verification after coordinator merges builder branches.

### Board Handoff Contracts
1. `builder-match-arena` posts the finalized public signatures of `Core/MatchEnums.cs` and `Core/PropHuntState.cs` on the swarm board immediately so `builder-disguise`, `builder-camera`, and `builder-stealth-combat` compile cleanly against exact state helpers (`PropHuntState.IsInMatch`, `IsLocalDisguised`, `GetRole(Player)`, `GetDisguiseHash(Player)`, `IsPositionLocked(Player)`, `GetLockedYaw(Player)`).
2. `builder-infra` posts the finalized `PropHuntConfig.cs` property names on the board.
3. Each builder runs local sanity checks on its own files and posts a completion report naming exact files touched.
4. Coordinator merges all 5 shared workspaces into the main workspace, writes `src/ValheimPropHunt/Plugin.cs`, ensures Valheim 1.0 Managed DLLs exist (`../scripts/fetch-valheim-managed.sh`), and hands off to `@verifier-cecil`.
5. If `@verifier-cecil` reports any compiler error, Cecil hook mismatch, unresolved CIL member, or failing unit test, coordinator routes targeted fixes back to the owning builder (or fixes `Plugin.cs`) and re-verifies until 100% green.
6. Coordinator builds and validates `dist/ValheimPropHunt-1.0.0.zip` (POSIX forward slashes, root `manifest.json` without BOM, `256x256` `icon.png`, `README.md`, `plugins/ValheimPropHunt/ValheimPropHunt.dll`) and tears down finished workers cleanly.
```

---

## 3. `/goal` Prompt (Overnight End-to-End Autonomous Delivery)

```text
/goal Deliver a production-ready, fully verified Valheim 1.0 Prop Hunt mod in `/Users/nharder/Desktop/Games/valheim-mods/valheim-prop-hunt` by executing Phases 1 through 4 of `PLAN.md` in compliance with all invariants in `AGENTS.md`. Do not stop until every automated verification gate passes with zero failures.

### Execution Phases
- **Phase 1 — Infrastructure & Verification Harness**:
  - Implement `ValheimPropHunt.sln`, `src/ValheimPropHunt/ValheimPropHunt.csproj` (`net48`, `JotunnLib 2.30.3` with `ExcludeAssets="build;buildTransitive" PrivateAssets="all"`, `BepInEx.AssemblyPublicizer.MSBuild 0.4.3`, `ManagedDir` fallback), `Config/PropHuntConfig.cs`, `packaging/{manifest.json,icon.png,thunderstore.toml}`, `.github/workflows/{ci.yml,daily-depot-check.yml}`, and `tests/ValheimPropHunt.Tests/{ValheimPropHunt.Tests.csproj,HookCheckTests.cs}`.
  - Ensure Valheim 1.0 Managed assemblies are present (invoke `../scripts/fetch-valheim-managed.sh` if needed).
- **Phase 2 — Core Disguise, Camera & Verticality**:
  - Fan out parallel subagents for `Disguise/` + `Config/PropWhitelist.cs` (45-prop tiered whitelist, zero-ZDO-leak inactive `PropVisualHolder` + `ZNetView.m_forceDisableInit`, 6-stage strip order, Valheim 1.0 `VisEquipment` + trinket hiding, `ShadowCastingMode.Off`, `AnimatorCullingMode.AlwaysAnimate`, `m_lodVisible` restore) and `Camera/` + `Combat/MeleeVerticalityPatches.cs` (parameterless `ZInput.GetJoyRightStickX/Y`, `Q`/`E` 15° yaw, `F` freeze, ground floor clamp, clamped `CapsuleCollider` + `UpdateCrouch` Prefix, `Attack.GetMeleeAttackDir` Prefix + `Finalizer` `m_maxYAngle = 180f`).
- **Phase 3 — Stealth & Asymmetric Combat**:
  - Implement all 6 `StealthLeakPatches` + `HoverSpoofPatches` (explicit `FootStep.OnFoot(Transform)` and `BaseAI.IsEnemy(Character, Character)` overloads, 3-method `Hoverable`), `ForcedPvpPatches`, `ArenaDamagePatches` (all 6 damage RPCs including 3-arg `MineRock5.RPC_Damage` & `MineRock.RPC_Hit`), `SwingWrongHitDebouncer` + `SwingDebounceTests.cs`, and `SpectatorDeathPatches`.
- **Phase 4 — Match FSM, Crash-Safe Snapshots, UI, 3D Taunts, Sky Arenas & Packaging**:
  - Implement `Core/`, `Match/` (`Game.SavePlayerProfile(bool, bool)` & `PlayerProfile.SavePlayerData` blocking, `UpdateFood`/`UseStamina` normalization), `Arena/` (9-col & 15-col + `0.5_a` `BlueprintParser` + `BlueprintParserTests.cs`, `TavernCourtyard.blueprint`, `Y = 5600m` `SkyArenaManager` with `Vector2s` zones + `EnvMan` daylight + `m_persistent = false`, `UpgradeWorld` ownership-claiming `ZdoArenaCleaner`), `UI/PropHuntHud.cs` (`GUIManager.CustomGUIFront`, 5-arg `Character.Message`), `Audio/TauntAudioManager.cs` (`AudioMan.instance.m_ambientMixer`), and `Plugin.cs`.

### Mandatory Exit Criteria (All Must Pass Before Stopping)
1. `dotnet build -c Release` succeeds with 0 errors and 0 analyzer blockers.
2. `dotnet test -c Release` passes 100%:
   - `HookCheckTests` (`Mono.Cecil 0.11.6`): every `[HarmonyPatch]` resolves cleanly against Valheim 1.0 `assembly_valheim.dll` / `assembly_utils.dll` / `assembly_guiutils.dll`, AND every CIL `MethodReference`/`FieldReference` targeting `assembly_*` resolves with zero missing members.
   - `BlueprintParserTests`: 9-col, 15-col, `0.5_a` chance groups, and `TavernCourtyard.blueprint` all pass.
   - `SwingDebounceTests`: whiff penalty, multi-prop single-penalty debounce, valid-Hider waiver, and air-swing rules all pass.
3. GitHub Actions workflow files (`.github/workflows/ci.yml` and `.github/workflows/daily-depot-check.yml`) are valid YAML targeting Steam `-app 896660 -depot 896662`.
4. `dist/ValheimPropHunt-1.0.0.zip` is generated and verified:
   - POSIX forward-slash entry paths only (`/` — zero backslashes).
   - Root `manifest.json` is valid JSON with **no UTF-8 BOM**.
   - Root `icon.png` is a valid `256x256` PNG.
   - Root `README.md` exists.
   - `plugins/ValheimPropHunt/ValheimPropHunt.dll` exists and matches the freshly built Release DLL.
```
