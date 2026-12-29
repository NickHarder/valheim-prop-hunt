# Valheim Prop Hunt — Engineering & Architecture Plan (Valheim 1.0)

## Section 1 — Executive Scope & Friend-Group Design Pillars

**Valheim Prop Hunt** is a lightweight, crash-safe multiplayer Prop Hunt minigame mod built for **Valheim 1.0** on PC Steam for trusted friend groups (**3–10 players**, `-crossplay` disabled).

### Design Pillars
1. **Drop-In Play on Existing Worlds**: Run rounds in dedicated **Sky Arenas at `Y = 5600m`** (600m above vanilla `Y = 5000m` dungeons) without risking any permanent builds, terrain, or character saves.
2. **Listen-Server & Dedicated-Server Parity**: Host-authoritative state machine (`ZNet.instance.IsServer()`) works identically whether hosted from a player's client ("Start Server") or a headless Linux/Windows Valheim dedicated server.
3. **Zero Save Corruption**: Player save writes (`Game.SavePlayerProfile`, `PlayerProfile.SavePlayerData`) are blocked during active rounds, and every arena ZDO is non-persistent (`Persistent = false`) so even a hard server crash leaves the world untouched.
4. **Zero Stealth Leaks**: Every vanilla Valheim system that reveals players—EnemyHud nameplates/HP bars, map pins & player list, hover tooltips, footsteps & wet/smoke VFX, mob aggro, and noise events—is cleanly suppressed for disguised Hiders.
5. **Trusted Friend-Group Scope**: No heavy server-side anti-cheat over-engineering, no custom asset bundles required for v1.0 (uses vanilla Valheim prefabs, SFX, and Jötunn `GUIManager` UI), and simple `[NetworkCompatibility]` minor-version enforcement via Jötunn.

---

## Section 2 — Target Solution & File Tree

```text
valheim-prop-hunt/
├── .gitignore
├── nuget.config
├── AGENTS.md
├── PLAN.md
├── PROMPTS.md
├── README.md
├── ValheimPropHunt.sln
├── .github/
│   └── workflows/
│       ├── ci.yml
│       └── daily-depot-check.yml
├── packaging/
│   ├── manifest.json
│   ├── icon.png
│   └── thunderstore.toml
├── scripts/
│   ├── setup-macos-modded.sh
│   ├── launch-macos-modded.sh
│   └── verify-macos-harness.sh
├── src/
│   └── ValheimPropHunt/
│       ├── ValheimPropHunt.csproj
│       ├── Plugin.cs
│       ├── Config/
│       │   ├── PropCatalog.cs
│       │   ├── PropHuntConfig.cs
│       │   └── PropWhitelist.cs
│       ├── Core/
│       │   ├── MatchEnums.cs
│       │   └── PropHuntState.cs
│       ├── Disguise/
│       │   ├── PropCloneFactory.cs
│       │   ├── DisguiseVisualController.cs
│       │   ├── PropSampler.cs
│       │   ├── HiderAbilityController.cs
│       │   └── VisEquipmentPatches.cs
│       ├── Camera/
│       │   ├── PropOrbitCameraPatches.cs
│       │   └── PropColliderController.cs
│       ├── Stealth/
│       │   ├── StealthLeakPatches.cs
│       │   └── HoverSpoofPatches.cs
│       ├── Combat/
│       │   ├── ForcedPvpPatches.cs
│       │   ├── ArenaDamagePatches.cs
│       │   ├── MeleeVerticalityPatches.cs
│       │   ├── SwingWrongHitDebouncer.cs
│       │   └── SpectatorDeathPatches.cs
│       ├── Match/
│       │   ├── MatchSessionEngine.cs
│       │   ├── MatchStateMachine.cs
│       │   ├── CharacterSnapshotService.cs
│       │   └── StatNormalizationPatches.cs
│       ├── Arena/
│       │   ├── BlueprintParser.cs
│       │   ├── ArenaCaptureService.cs
│       │   ├── SkyArenaManager.cs
│       │   ├── ZdoArenaCleaner.cs
│       │   └── DefaultArenas/
│       │       ├── TavernCourtyard.blueprint
│       │       ├── BlackForestOutpost.blueprint
│       │       ├── VikingMeadhall.blueprint
│       │       ├── MountainKeep.blueprint
│       │       └── DvergrDockyard.blueprint
│       ├── UI/
│       │   ├── PropHuntHud.cs
│       │   └── PropHuntMenuPanel.cs
│       └── Audio/
│           └── TauntAudioManager.cs
└── tests/
    └── ValheimPropHunt.Tests/
        ├── ValheimPropHunt.Tests.csproj
        ├── HookCheckTests.cs
        ├── ConfigAndInvariantTests.cs
        ├── ArenaBlueprintValidationTests.cs
        ├── ArenaCaptureTests.cs
        ├── BlueprintParserTests.cs
        ├── HiderAbilityAndTierTests.cs
        ├── MatchAwardsAndVoteTests.cs
        ├── MatchSessionEngineTests.cs
        ├── SwingDebounceTests.cs
        └── SmokeSimulationTests.cs
```

---

## Section 3 — Exact `.csproj`, NuGet & Headless CI Build Configuration

### 3.1 `src/ValheimPropHunt/ValheimPropHunt.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net48</TargetFramework>
    <AssemblyName>ValheimPropHunt</AssemblyName>
    <RootNamespace>ValheimPropHunt</RootNamespace>
    <Version>1.0.0</Version>
    <LangVersion>latest</LangVersion>
    <Nullable>disable</Nullable>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <CopyLocalLockFileAssemblies>false</CopyLocalLockFileAssemblies>
    <DebugType>portable</DebugType>
    <Deterministic>true</Deterministic>
    <RepoRoot>$([System.IO.Path]::GetFullPath('$(MSBuildProjectDirectory)/../..'))</RepoRoot>
  </PropertyGroup>

  <!-- Optional local override -->
  <Import Project="$(RepoRoot)/Environment.props" Condition="Exists('$(RepoRoot)/Environment.props')" />

  <!-- ManagedDir resolution: explicit MSBuild property / env var -> ../.valheim-server -> ./.valheim-server -->
  <PropertyGroup>
    <ManagedDir Condition="'$(ManagedDir)' == '' and '$(MANAGED_DIR)' != ''">$(MANAGED_DIR)</ManagedDir>
    <ManagedDir Condition="'$(ManagedDir)' == '' and Exists('$(RepoRoot)/../.valheim-server/valheim_server_Data/Managed/assembly_valheim.dll')">$(RepoRoot)/../.valheim-server/valheim_server_Data/Managed</ManagedDir>
    <ManagedDir Condition="'$(ManagedDir)' == '' and Exists('$(RepoRoot)/.valheim-server/valheim_server_Data/Managed/assembly_valheim.dll')">$(RepoRoot)/.valheim-server/valheim_server_Data/Managed</ManagedDir>
  </PropertyGroup>

  <Target Name="ValidateManagedDir" BeforeTargets="ResolveAssemblyReferences">
    <Error Condition="'$(ManagedDir)' == '' or !Exists('$(ManagedDir)/assembly_valheim.dll')"
           Text="Valheim 1.0 Managed assemblies not found. Set -p:ManagedDir=... or MANAGED_DIR, or populate ../.valheim-server/valheim_server_Data/Managed or ./.valheim-server/valheim_server_Data/Managed." />
  </Target>

  <ItemGroup>
    <PackageReference Include="JotunnLib" Version="2.30.3" ExcludeAssets="build;buildTransitive" PrivateAssets="all" />
    <PackageReference Include="BepInEx.Core" Version="5.4.21" PrivateAssets="all" />
    <PackageReference Include="HarmonyX" Version="2.10.2" PrivateAssets="all" />
    <PackageReference Include="BepInEx.AssemblyPublicizer.MSBuild" Version="0.4.3" PrivateAssets="all" />
    <PackageReference Include="BepInEx.Analyzers" Version="1.0.8" PrivateAssets="all" />
    <PackageReference Include="Microsoft.NETFramework.ReferenceAssemblies" Version="1.0.3" PrivateAssets="all" />
  </ItemGroup>

  <ItemGroup>
    <!-- Publicized Valheim assemblies -->
    <Reference Include="assembly_valheim" HintPath="$(ManagedDir)/assembly_valheim.dll" Publicize="true" Private="false" />
    <Reference Include="assembly_utils" HintPath="$(ManagedDir)/assembly_utils.dll" Publicize="true" Private="false" />
    <Reference Include="assembly_guiutils" HintPath="$(ManagedDir)/assembly_guiutils.dll" Publicize="true" Private="false" />

    <!-- Core Unity / Valheim runtime assemblies -->
    <Reference Include="SoftReferenceableAssets" HintPath="$(ManagedDir)/SoftReferenceableAssets.dll" Private="false" />
    <Reference Include="Splatform" HintPath="$(ManagedDir)/Splatform.dll" Private="false" />
    <Reference Include="UnityEngine" HintPath="$(ManagedDir)/UnityEngine.dll" Private="false" />
    <Reference Include="UnityEngine.CoreModule" HintPath="$(ManagedDir)/UnityEngine.CoreModule.dll" Private="false" />
    <Reference Include="UnityEngine.PhysicsModule" HintPath="$(ManagedDir)/UnityEngine.PhysicsModule.dll" Private="false" />
    <Reference Include="UnityEngine.AnimationModule" HintPath="$(ManagedDir)/UnityEngine.AnimationModule.dll" Private="false" />
    <Reference Include="UnityEngine.AudioModule" HintPath="$(ManagedDir)/UnityEngine.AudioModule.dll" Private="false" />
    <Reference Include="UnityEngine.InputLegacyModule" HintPath="$(ManagedDir)/UnityEngine.InputLegacyModule.dll" Private="false" />
    <Reference Include="UnityEngine.UI" HintPath="$(ManagedDir)/UnityEngine.UI.dll" Private="false" />
    <Reference Include="UnityEngine.UIModule" HintPath="$(ManagedDir)/UnityEngine.UIModule.dll" Private="false" />
    <Reference Include="UnityEngine.TextRenderingModule" HintPath="$(ManagedDir)/UnityEngine.TextRenderingModule.dll" Private="false" />
    <Reference Include="UnityEngine.ImageConversionModule" HintPath="$(ManagedDir)/UnityEngine.ImageConversionModule.dll" Private="false" />
    <Reference Include="UnityEngine.ParticleSystemModule" HintPath="$(ManagedDir)/UnityEngine.ParticleSystemModule.dll" Private="false" />
    <Reference Include="UnityEngine.IMGUIModule" HintPath="$(ManagedDir)/UnityEngine.IMGUIModule.dll" Private="false" />
    <Reference Include="Unity.TextMeshPro" HintPath="$(ManagedDir)/Unity.TextMeshPro.dll" Private="false" />
  </ItemGroup>

  <ItemGroup>
    <EmbeddedResource Include="Arena/DefaultArenas/*.blueprint" />
  </ItemGroup>
</Project>
```

### 3.2 `tests/ValheimPropHunt.Tests/ValheimPropHunt.Tests.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <IsPackable>false</IsPackable>
    <IsTestProject>true</IsTestProject>
    <RepoRoot>$([System.IO.Path]::GetFullPath('$(MSBuildProjectDirectory)/../..'))</RepoRoot>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.11.1" />
    <PackageReference Include="xunit" Version="2.9.2" />
    <PackageReference Include="xunit.runner.visualstudio" Version="2.8.2" />
    <PackageReference Include="Mono.Cecil" Version="0.11.6" />
  </ItemGroup>

  <!-- Compile pure-logic classes directly (no UnityEngine runtime dependency) -->
  <ItemGroup>
    <Compile Include="../../src/ValheimPropHunt/Arena/BlueprintParser.cs" Link="Linked/BlueprintParser.cs" />
    <Compile Include="../../src/ValheimPropHunt/Combat/SwingWrongHitDebouncer.cs" Link="Linked/SwingWrongHitDebouncer.cs" />
  </ItemGroup>
</Project>
```

> [!NOTE]
> `HookCheckTests.cs` loads the built `src/ValheimPropHunt/bin/Release/net48/ValheimPropHunt.dll` (falling back to `Debug`) and Valheim 1.0 `ManagedDir` assemblies using `Mono.Cecil 0.11.6` (metadata-only inspection—never executing Unity runtime code). It asserts:
> 1. Every `[HarmonyPatch]` class/method resolves to an exact method + parameter list in Valheim 1.0 `assembly_valheim.dll` / `assembly_utils.dll` / `assembly_guiutils.dll`.
> 2. Every Harmony prefix/postfix/finalizer parameter (`__instance`, `__result`, `__state`, `__exception`, `ref` params, named parameters) matches the target signature and types.
> 3. Every CIL `MethodReference` and `FieldReference` across all IL bodies in `ValheimPropHunt.dll` targeting any `assembly_*` assembly resolves to an existing member in the Valheim 1.0 Managed DLLs (catching renamed fields, removed overloads, and signature drift automatically).

### 3.3 `.github/workflows/ci.yml` & `.github/workflows/daily-depot-check.yml`

- **`ci.yml`** (triggers on `push`, `pull_request`, `workflow_dispatch`):
  1. Checks out repository on `ubuntu-latest`, installs `.NET 8.0` SDK.
  2. Downloads Valheim 1.0 Linux Dedicated Server Managed DLLs anonymously via `SteamRE/DepotDownloader`:
     ```bash
     ./DepotDownloader -app 896660 -depot 896662 -filelist depot-managed-filelist.txt -dir .valheim-server
     ```
     (cached by Valheim depot manifest/date or downloaded cleanly into `.valheim-server/valheim_server_Data/Managed`).
  3. Runs `dotnet build -c Release -p:ManagedDir=$PWD/.valheim-server/valheim_server_Data/Managed`.
  4. Runs `MANAGED_DIR=$PWD/.valheim-server/valheim_server_Data/Managed dotnet test -c Release`.
  5. Packages `dist/ValheimPropHunt-1.0.0.zip` with Python `zipfile` (ensuring POSIX forward-slash paths, UTF-8 without BOM `manifest.json`, `256x256` `icon.png`, `README.md`, `plugins/ValheimPropHunt/ValheimPropHunt.dll`) and verifies zip entries.
- **`daily-depot-check.yml`** (triggers on `schedule: cron: '0 9 * * *'` and `workflow_dispatch`):
  1. Pulls fresh `-app 896660 -depot 896662` Managed DLLs without stale cache.
  2. Builds `Release` and executes `HookCheckTests` via `dotnet test` to detect any Valheim 1.0.x patch breaking Harmony hooks or IL member references within 24 hours.

---

## Section 4 — Network State & RPC Protocol Schema

### 4.1 Mod Compatibility Attribute
Applied on `Plugin`:
```csharp
[NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
```

### 4.2 Player ZDO Keys (Persistent Per-Player Replicated State)
Written by the owning player (or server when transitioning roles via RPC) onto `player.m_nview.GetZDO()` using cached `StringExtensionMethods.GetStableHashCode()` keys:

| ZDO Key | Type | Values / Semantics |
| --- | --- | --- |
| `ph_role` | `int` | `0 = None/Lobby`, `1 = Hider`, `2 = Seeker`, `3 = Spectator` |
| `ph_disguiseHash` | `int` | Stable prefab hash of active prop disguise (`0` = undisguised human) |
| `ph_lockedYaw` | `float` | World-space Y rotation (degrees) locked for disguised prop |
| `ph_posLocked` | `bool` | `true` when Hider froze position (`F` key) |
| `ph_alive` | `bool` | `true` while active in round; `false` when eliminated/spectating |
| `ph_hoverText` | `string` | Cached vanilla hover label captured at scan time (e.g. `"Wooden Chest"`) |
| `ph_scaleHint` | `float` | Effective prop height/tier hint (`0.5..1.8`) for collider & HUD scaling |

### 4.3 Jötunn `CustomRPC` Protocol
Registered in `Plugin.Awake()` via `NetworkManager.Instance.AddRPC(...)`:

| RPC Name | Direction | Payload (`ZPackage`) | Purpose |
| --- | --- | --- | --- |
| `PH_MatchState` | Server -> All | `int phase`, `float phaseRemainingSec`, `int roundNumber`, `int hidersAlive`, `int seekersCount`, `int arenaIndex`, `Vector3 arenaOrigin`, `string roleAssignmentsCsv` | Authoritative FSM transition, role assignment, HUD timer sync |
| `PH_RoundEnd` | Server -> All | `int winningTeam` (`1=Hiders, 2=Seekers, 0=Draw`), `string summaryLine`, `float resetCountdownSec` | End-of-round banner, winner audio sting, reveal all Hiders |
| `PH_TriggerTaunt` | Client -> Server -> All | `long senderZdoId`, `Vector3 worldPos`, `int tauntIndex`, `float pitch` | Server rate-limits (cooldown check) and rebroadcasts spatial 3D taunt SFX |
| `PH_ArenaWarp` | Server -> Client/All | `Vector3 targetPos`, `Quaternion targetRot`, `bool forceDaylight`, `bool returnToSnapshot` | Safe warp to `Y = 5600m` sky arena (after host zone poke) or return to pre-match snapshot |
| `PH_Scoreboard` | Server -> All | `int count`, repeated `(string playerName, int role, int wins, int eliminations, bool alive)` | Synchronized friend-group scoreboard overlay (`F3`) |
| `PH_ConfigSync` | Server -> All | `ZPackage` of synced config values (protocol v4: timers, `60/100/150` HP tiers, whiff penalty, infected mode, Overdrive tuning, clutch ability charges, custom whitelist delta) | Guarantees all clients obey server match rules |
| `PH_ClutchAbility` | Client -> Server (-> All) | Client: `(int abilityType, int prefabHash, Vector3 pos, float yaw, float scaleHint)`; Server broadcast (Smoke): `(int abilityType, Vector3 pos)` | Server-authoritative Hider `[X]` Decoy Clone Drop & `[C]` Smoke Puff VFX |
| `PH_MapVote` | Client -> Server -> All | Client: `int optionIndex`; Server: `int count`, repeated `(string arenaName, int votes)` | End-of-round 4-slot map vote (`[1-4]` / `F4`) with optional Auto-Chain |

---

## Section 5 — Deep Subsystem Specifications

### 5.1 Visual Disguise Cloning & `VisEquipment` Hiding
**Files**: `Disguise/PropCloneFactory.cs`, `Disguise/DisguiseVisualController.cs`, `Disguise/VisEquipmentPatches.cs`

#### Zero-ZDO-Leak Clone Pattern (`PropCloneFactory.cs`)
```csharp
public static GameObject CreateVisualPropClone(int prefabHash, Transform parent)
{
    GameObject prefab = ZNetScene.instance?.GetPrefab(prefabHash);
    if (prefab == null) return null;

    var holder = new GameObject("PropVisualHolder");
    holder.SetActive(false); // CRITICAL: Keep inactive until all network/physics scripts are stripped
    holder.transform.SetParent(parent, false);
    holder.transform.localPosition = Vector3.zero;
    holder.transform.localRotation = Quaternion.identity;

    GameObject clone = null;
    ZNetView.m_forceDisableInit = true;
    try
    {
        clone = UnityEngine.Object.Instantiate(prefab, holder.transform, false);
    }
    finally
    {
        ZNetView.m_forceDisableInit = false;
    }

    StripInDependencyOrder(clone);
    AlignBottomToGround(clone);
    holder.SetActive(true);
    return holder;
}
```

#### Strict 6-Stage `DestroyImmediate` Component Strip Order
1. **Stage 1 — `ZNetView` Dependents**: `Piece`, `WearNTear`, `Destructible`, `Container`, `Fireplace`, `Smelter`, `Fermenter`, `Beehive`, `CraftingStation`, `StationExtension`, `Door`, `Sign`, `TeleportWorld`, `Bed`, `Chair`, `PrivateArea`, `ItemStand`, `ArmorStand`, `MineRock`, `MineRock5`, `TreeBase`, `TreeLog`, `Pickable`, `Plant`, `ItemDrop`, `ZSyncTransform`, `ZSyncAnimation`.
2. **Stage 2 — Network Identity**: `ZNetView`.
3. **Stage 3 — AI / Character / World Simulation**: `BaseAI`, `Character`, `Tameable`, `Procreation`, `Growup`, `VisEquipment`, `FootStep`, `Ragdoll`, `StaticPhysics`, `Floating`, `Ship`, `Vagon`, `SpawnArea`, `CreatureSpawner`, `EffectArea`, `GuidePoint`.
4. **Stage 4 — Interface Sweep**: Iterate `clone.GetComponentsInChildren<MonoBehaviour>(true)` and `DestroyImmediate` any remaining component implementing `Hoverable` or `Interactable`.
5. **Stage 5 — Physics Chain**: `Joint` -> `Collider` -> `Rigidbody` (strict order so Unity does not warn about joint/collider dependencies).
6. **Stage 6 — Audio & LOD**: `ZSFX`, `AudioSource`, `LODGroup` (ensure all surviving `MeshRenderer` / `SkinnedMeshRenderer` stay enabled with natural shadows).

#### Valheim 1.0 `VisEquipment` Hiding & Guaranteed Restoration (`DisguiseVisualController.cs` + `VisEquipmentPatches.cs`)
- Track per-player state in `ConditionalWeakTable<Player, DisguiseVisualState>` (stores original renderer `ShadowCastingMode`, original `Animator.cullingMode`, hidden `Light`/`ParticleSystem` states, active `PropVisualHolder`, and active `prefabHash`).
- On disguise activation:
  - Disable `visEq.m_bodyModel` (`SkinnedMeshRenderer`), hair (`m_hairItemInstance`), beard (`m_beardItemInstance`), and every Valheim 1.0 equipment visual instance driven by integer-hash slots (`m_currentLeftItemHash`, `m_currentRightItemHash`, `m_currentChestItemHash`, `m_currentLegItemHash`, `m_currentHelmetItemHash`, `m_currentShoulderItemHash`, `m_currentUtilityItemHash`, `m_currentTrinketItemHash`, `m_currentLeftBackItemHash`, `m_currentRightBackItemHash` -> toggle all `m_*ItemInstances` / `m_*ItemInstance` GameObjects & renderers).
  - Force `ShadowCastingMode.Off` on all player renderers (outside `PropVisualHolder`) so no human shadow leaks under a barrel.
  - Disable all player-owned `Light` and `ParticleSystem` components (outside `PropVisualHolder`), e.g., Wishbone, Megingjord, torches, wet drips.
  - Set `player.m_animator.cullingMode = AnimatorCullingMode.AlwaysAnimate`.
- Harmony Postfixes in `VisEquipmentPatches.cs`:
  - `[HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.UpdateEquipmentVisuals))]` Postfix: if owner `Player` is disguised, re-suppress player visuals immediately.
  - `[HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.UpdateLodgroup))]` Postfix: keep hidden renderers suppressed.
  - `[HarmonyPatch(typeof(Character), nameof(Character.SetVisible), new[] { typeof(bool) })]` Postfix: if `Character` is a disguised `Player`, re-enforce hidden player body/equipment renderers.
- On undisguise (or disconnect/death/round end):
  - Destroy `PropVisualHolder`.
  - Restore original `ShadowCastingMode` for every cached renderer, restore `Light`/`ParticleSystem` states, restore `Animator.cullingMode`.
  - Clear/reset `player.m_lodVisible = true` (resetting cached LOD visibility state) **before** calling `player.SetVisible(true)`.
  - Force `visEq.UpdateEquipmentVisuals()` so weapons, armor, and Valheim 1.0 trinkets reappear cleanly.

---

### 5.2 Raycast Prop Sampling, 45-Prop Whitelist & `CapsuleCollider` Resizing
**Files**: `Config/PropWhitelist.cs`, `Disguise/PropSampler.cs`, `Camera/PropColliderController.cs`

#### Raycast Prop Sampling (`PropSampler.cs`)
- Triggered when a Hider presses the configured Disguise key (default `E` or `G`—configurable so it never fights doors, default `G`) during `PreHide` or `ActiveHunt` (subject to disguise cooldown, e.g. `2.0s`).
- Casts `Physics.Raycast` from `GameCamera.instance.transform` up to `8.0m` using explicit layer mask:
  - **Included Layers**: Layer `10` (`piece`), Layer `15` (`Default_small`), Layer `20` (`terrain` / `static_solid` props if piece-backed, specifically `piece` = 10, `Default_small` = 15, `static_solid` = 20 -> `(1 << 10) | (1 << 15) | (1 << 20)`).
  - **Excluded Layers**: Layer `9` (`character`), Layer `11` (`terrain`), Layer `21` (`piece_nonsolid`), Layer `26` (`character_trigger`).
- Resolves root `ZNetView` on hit collider -> extracts `prefabHash = nview.GetZDO().GetPrefab()` -> validates against `PropWhitelist.TryGetEntry(prefabHash, out var entry)`.
- **Scan-Time Safe Hover Caching**: Before committing the disguise, queries `hitRoot.GetComponentInParent<Hoverable>()` (if present) and caches a sanitized `GetHoverName()` (stripping `[<color>...]` key prompts like `"[E] Open"` so Seekers see natural object names without bogus interact prompts) into `ph_hoverText`.
- Applies disguise HP scaling (`Small = 50 HP`, `Medium = 85 HP`, `Large = 120 HP`) preserving current HP ratio during `ActiveHunt` (preventing free healing by re-disguising) and healing to full tier HP during `PreHide`.

#### Curated 45-Prop Valheim 1.0 Whitelist (`PropCatalog.cs` / `PropWhitelist.cs`)

| Tier | Max HP | Verified Valheim 1.0 Prefab Names (15 per tier = 45 total) |
| --- | --- | --- |
| **Small** | `50` | `piece_chair`, `piece_chair02`, `piece_chair03`, `piece_chest_wood`, `piece_chest_private`, `piece_chest_barrel`, `piece_workbench_ext1`, `forge_ext1`, `forge_ext3`, `piece_workbench_ext3`, `piece_groundtorch_wood`, `piece_brazierfloor01`, `guard_stone`, `piece_beehive`, `Rock_3` |
| **Medium** | `85` | `piece_chest`, `piece_table`, `piece_table_round`, `piece_bench01`, `piece_logbench01`, `piece_workbench`, `piece_stonecutter`, `piece_workbench_ext2`, `forge_ext2`, `forge_ext4`, `fermenter`, `wood_stack`, `stone_pile`, `RaspberryBush`, `Beech_Sapling` |
| **Large** | `120` | `piece_table_oak`, `bed`, `piece_bed02`, `piece_spinningwheel`, `piece_artisanstation`, `forge`, `piece_oven`, `piece_bathtub`, `hearth`, `bonfire`, `Cart`, `smelter`, `charcoal_kiln`, `Rock_4`, `piece_cartographytable` |

Each entry stores `(string PrefabName, PropSizeTier Tier, float DefaultMaxHp, float ColliderRadiusHint, float ColliderHeightHint)`. At runtime, `PropWhitelist.Initialize()` hashes every name via `GetStableHashCode()`, verifies existence in `ZNetScene.instance`, and merges any server-configured additions/exclusions.

#### `CapsuleCollider` Resizing & Crouch Safety (`PropColliderController.cs`)
- Computes local `Bounds` across all active `Renderer` components inside `PropVisualHolder`.
- Maps bounds to safe Valheim character controller physics limits:
  - `float targetRadius = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z), 0.25f, 0.55f);`
  - `float targetHeight = Mathf.Clamp(bounds.size.y, 0.50f, 1.80f);`
  - Ensure `targetHeight = Mathf.Max(targetHeight, targetRadius * 2f);`
  - `capsule.radius = targetRadius;`
  - `capsule.height = targetHeight;`
  - `capsule.center = new Vector3(0f, targetHeight * 0.5f, 0f);`
- Harmony Prefix:
  - `[HarmonyPatch(typeof(Player), nameof(Player.UpdateCrouch), new[] { typeof(float) })]` Prefix returns `false` whenever `__instance` is disguised (prevents vanilla crouch logic from overwriting `CapsuleCollider.height` or setting sneak animator flags).
- Always snapshots original `(radius, height, center)` per `Player` and restores verbatim on undisguise.

---

### 5.3 Rotation-Locked 3rd-Person Free-Look & Melee Verticality
**Files**: `Camera/PropOrbitCameraPatches.cs`, `Combat/MeleeVerticalityPatches.cs`

#### Native 3rd-Person Prop Orbit Camera (`PropOrbitCameraPatches.cs`)
- When local player is a disguised Hider:
  - **Free-Look Orbit**: Maintain `OrbitYaw` and `OrbitPitch` updated from mouse delta (`ZInput.GetMouseDelta()` / `Player.SetMouseLook`) and gamepad right stick using Valheim 1.0.14+ **parameterless** calls: `ZInput.GetJoyRightStickX()` and `ZInput.GetJoyRightStickY()`.
  - **Rotation Lock**:
    - `[HarmonyPatch(typeof(Character), nameof(Character.UpdateRotation), new[] { typeof(float) })]` Prefix: if disguised Hider, force `__instance.transform.rotation = Quaternion.Euler(0f, lockedYaw, 0f)` and return `false`.
    - `[HarmonyPatch(typeof(Player), nameof(Player.FaceLookDirection))]` Prefix: return `false` while disguised so attacks/camera look never snap the prop toward the camera.
  - **Manual Yaw Nudge**: Pressing `Q` / `E` rotates `lockedYaw` by `-15°` / `+15°` (or smooth rotate while holding `Shift`), immediately writing `ph_lockedYaw` to the player ZDO.
  - **Freeze-in-Place (`F` key)**: Toggles `ph_posLocked`. In `[HarmonyPatch(typeof(Player), nameof(Player.SetControls))]` Prefix, when `ph_posLocked` is `true`, zero `movedir = Vector3.zero`, suppress `jump`/`crouch`/`run`, and zero horizontal `m_body.linearVelocity` (`new Vector3(0f, vel.y, 0f)`) so the prop stays rock-solid on slopes or ledges.
  - **Camera Floor Clamp**: In `[HarmonyPatch(typeof(GameCamera), nameof(GameCamera.UpdateCamera), new[] { typeof(float) })]` Postfix, compute orbit position around `player.transform.position + Vector3.up * Mathf.Max(0.45f, propHeight * 0.65f)`, raycast against geometry to prevent wall clipping, and clamp `camPos.y >= ZoneSystem.instance.GetGroundHeight(camPos) + 0.35f` (with sky-arena floor awareness when `player.transform.position.y > 5000f`).

#### Seeker Melee Verticality (`MeleeVerticalityPatches.cs`)
- Vanilla Valheim restricts melee attack vertical pitch via `Attack.m_maxYAngle` (preventing Seekers from easily hitting short `0.5m` stools/rocks right at their feet).
- Patch `[HarmonyPatch(typeof(Attack), nameof(Attack.GetMeleeAttackDir))]`:
  - **Prefix**: If `__instance.m_character` is a Seeker in an active match, save original `__state = __instance.m_maxYAngle` and set `__instance.m_maxYAngle = 180f`.
  - **Finalizer** (`Exception __exception, float __state`): Always restore `__instance.m_maxYAngle = __state` (guaranteed restoration even if an exception occurs inside `GetMeleeAttackDir`), returning `__exception` unmodified.

---

### 5.4 All 6 Stealth-Leak Patches
**Files**: `Stealth/StealthLeakPatches.cs`, `Stealth/HoverSpoofPatches.cs`

| # | Leak Vector | Harmony Target(s) & Exact 1.0 Signatures | Behavior |
| --- | --- | --- | --- |
| 1 | Nameplates & Health Bars | `EnemyHud.TestShow(Character c, bool isVisible)` (Prefix) & `EnemyHud.ShowHud(Character c, bool isMount)` (Prefix) | Return `false` if `c` is a Hider (disguised or hidden from Seekers). On role transition / match start, purge Hider entries from `EnemyHud.instance.m_huds` (`Destroy(hud.m_gui)` + remove key). |
| 2 | Minimap Pins & Player List | `ZNet.SetPublicReferencePosition(bool pub)` (Prefix), `ZNet.UpdatePlayerList()` (Postfix), `ZNet.RPC_PlayerList(ZRpc rpc, ZPackage pkg)` (Postfix) | Force `pub = false` during active rounds; scrub `m_publicPosition = false` and zero `m_position` for Hiders in `ZNet.m_players` so map pins and F2/minimap trackers never reveal Hiders. |
| 3 | Crosshair Hover Text | `Player.UpdateHover()` (Postfix) + `HoverSpoofPatches.cs` | When a Seeker hovers over a disguised Hider, replace `m_hoveringCreature` / hover text with the Hider's cached `ph_hoverText` (using 3-method `Hoverable` semantics: `GetHoverText()`, `GetHoverName()`, `GetHoverOffset()`). Never show `"PlayerName"` or `"Damage"` prompts. |
| 4 | Footsteps, Landing & Env VFX | `FootStep.OnFoot(Transform)` (`new[] { typeof(Transform) }`), `FootStep.OnLand(Vector3)` (`new[] { typeof(Vector3) }`), `Player.UpdateEnvStatusEffects(float dt)` | Skip footstep dust/decals/audio and landing puffs when the owning `Character` is a disguised Hider; suppress Wet/Cold/Freezing/Smoked particle status visuals on disguised Hiders. |
| 5 | Mob Aggro / Targeting | `BaseAI.IsEnemy(Character a, Character b)` (`new[] { typeof(Character), typeof(Character) }`) & `BaseAI.FindEnemy()` | Return `false` if either character is a disguised Hider (and during sky-arena matches suppress stray mob targeting entirely). |
| 6 | Noise Emission | `Character.AddNoise(float amount)` & `Character.RPC_AddNoise(long sender, float amount)` | Return `false` when target `Character` is a disguised Hider so stealth meters and nearby wildlife never react. |

---

### 5.5 Asymmetric Combat, Arena Protection, Swing-ID Wrong-Hit Debouncer & Spectator/Infected Deaths
**Files**: `Combat/ForcedPvpPatches.cs`, `Combat/ArenaDamagePatches.cs`, `Combat/SwingWrongHitDebouncer.cs`, `Combat/SpectatorDeathPatches.cs`

#### Forced PvP (`ForcedPvpPatches.cs`)
- When match enters `ActiveHunt`: call `Player.m_localPlayer.SetPVP(true)` on all Hiders and Seekers.
- Patch `Player.SetPVP(bool enabled)` Prefix: while in `ActiveHunt`, prevent turning PvP off (`if (!enabled) return false;`).
- Patch `InventoryGui.Update()` / `Show()`: set `InventoryGui.instance.m_pvp.interactable = false` during active rounds so players cannot accidentally disable PvP.
- Block friendly-fire between Seekers (`Seeker -> Seeker`) and between Hiders (`Hider -> Hider`), and prevent Hiders from damaging Seekers during normal rounds via `Character.Damage(HitData hit)` Prefix.

#### Arena Indestructibility (`ArenaDamagePatches.cs`)
While a match is active (or inside the sky arena `Y >= 5000f`), Prefix and cancel (`return false`) all **6** Valheim 1.0 world/prop damage RPCs:
1. `WearNTear.RPC_Damage(long sender, HitData hit)`
2. `Destructible.RPC_Damage(long sender, HitData hit)`
3. `TreeBase.RPC_Damage(long sender, HitData hit)`
4. `TreeLog.RPC_Damage(long sender, HitData hit)`
5. `MineRock5.RPC_Damage(long sender, HitData hit, int hitAreaIndex)`
6. `MineRock.RPC_Hit(long sender, HitData hit, int hitAreaIndex)`

#### Swing-ID Wrong-Hit Debouncer (`SwingWrongHitDebouncer.cs`)
- Pure C# stateful tracker (`SwingDebounceTracker`, unit-tested in `SwingDebounceTests.cs`) paired with Harmony hooks on `Attack.DoMeleeAttack()` (Prefix/Postfix) and `Character.Damage(HitData)` (Postfix when a Seeker hits a valid Hider):
  - **Prefix `Attack.DoMeleeAttack()`**: Only for local Seeker in `ActiveHunt`. Increments `currentSwingId`, calls `tracker.BeginSwing(currentSwingId)`.
  - **Hit Confirmation**: Whenever that swing hits a valid Hider (`Character.Damage`), calls `tracker.RecordValidHiderHit(currentSwingId)`.
  - **Prop / World Contact**: Whenever an attack ray/sphere strikes a non-Hider piece/prop/destructible during the swing, calls `tracker.RecordWrongPropHit(currentSwingId)`.
  - **Postfix `Attack.DoMeleeAttack()`**: Evaluates `tracker.ResolveSwingPenalty(currentSwingId, penaltyHp)`:
    - Returns `0f` if the swing hit **at least one real Hider** (waived even if the cleave also clipped a barrel!).
    - Returns `penaltyHp` (default `5f` HP) **at most once per swing ID** if the swing hit one or more wrong props/world objects and zero Hiders.
    - Returns `0f` for pure air swings (or optionally configurable via `PenalizeAirSwings`, default `false`).
  - Applies self-damage cleanly without triggering armor/stagger stun loops; if Seeker HP drops to `<= 0`, triggers Seeker self-KO / respawn or spectator per config.

#### Spectator & Optional Infected Deaths (`SpectatorDeathPatches.cs`)
- Patch `Player.OnDeath()`, `Player.CreateTombStone()`, and `Skills.OnDeath()`:
  - During an active match: **never** drop a tombstone (`CreateTombStone` returns `false`), **never** drain skills (`Skills.OnDeath` returns `false`), and intercept `Player.OnDeath` before normal respawn flow.
  - When a Hider reaches `<= 0 HP`:
    - Strip disguise immediately, set `ph_alive = false`, notify server via RPC.
    - **Default Mode (Spectator)**: Set `ph_role = Spectator`, hide player visuals + disable collisions (`CharacterController`/layer), allow free-fly spectator camera bounded to the arena, and show remaining Hiders/Seekers HUD.
    - **Optional `InfectedMode` Config Toggle**: Reassign eliminated Hider to `ph_role = Seeker`, refill HP/stamina, warp to Seeker spawn after a `3s` delay, and join the hunt.

---

### 5.6 Server Match FSM, Blindfold/Timer HUD, 3D Spatial Taunts, Crash-Safe Snapshots & `Y = 5600m` Blueprint Arenas

#### Server-Authoritative Match FSM (`Match/MatchStateMachine.cs`)
- States (`Core/MatchEnums.cs`): `Lobby` -> `PreHide (35s)` -> `ActiveHunt (240s)` -> `RoundEnd (12s)` -> `Reset` -> `Lobby`.
- Chat / console commands (host-only for start/stop, anyone for `/ph status` or `/ph taunt`):
  - `/ph start [arenaName]` — Snapshot all players, build sky arena at `Y = 5600m`, assign Seekers (default `Math.Max(1, playerCount / 4)`, rotating fairly so nobody is Seeker twice in a row), warp players, enter `PreHide`.
  - `/ph stop` — Gracefully abort round, restore snapshots, tear down arena ZDOs.
  - `/ph arenas` — Lists built-in + custom `.blueprint` arenas from `BepInEx/config/ValheimPropHunt/Arenas/`.
- Win conditions evaluated every `0.5s` on server:
  - All Hiders eliminated -> **Seekers Win** (`PH_RoundEnd`).
  - `ActiveHunt` timer hits `0` with `>= 1` Hider alive -> **Hiders Win** (`PH_RoundEnd`).
  - All Seekers disconnected or KO'd -> **Hiders Win**.

#### Blindfold, Role & Timer HUD (`UI/PropHuntHud.cs`)
- Built entirely on Jötunn's `GUIManager.CustomGUIFront` (zero external asset bundles):
  - **Seeker Blindfold Overlay**: Full-screen dark vignette (`Image` alpha `0.985`, blocks world sight while keeping chat & countdown readable) active exclusively for Seekers during `PreHide (35s)`, with large countdown + `"SEEKERS RELEASE IN 00:35"`.
  - **Top-Center Match Bar**: Phase badge, `MM:SS` timer, alive counters (`Hiders: 4 | Seekers: 2`).
  - **Bottom-Left Hider Controls Hint**: `[G] Copy Prop  [Q/E] Rotate  [F] Lock Position  [T] Taunt (Cooldown)`.
  - **End-of-Round Banner**: Winner title, MVP/survivor list, reset countdown.
  - **Scoreboard (`Tab`)**: Live table driven by `PH_Scoreboard`.
- Uses `Character.Message(MessageHud.MessageType.Center, msg, 0, null, true)` (exact 5-argument Valheim 1.0 signature) for crisp role notifications.

#### 3D Spatial Taunts (`Audio/TauntAudioManager.cs`)
- Triggered by Hiders via `T` (configurable) with a `10s` cooldown, plus optional automatic periodic taunt nudge if a Hider hasn't taunted in `60s`.
- Client sends `PH_TriggerTaunt` -> Server validates cooldown & alive Hider role -> broadcasts to all clients.
- Each client instantiates a curated vanilla Valheim sound prefab (e.g., `sfx_greydwarf_alert`, `sfx_boar_alert`, `sfx_neck_alert`, `sfx_deer_alert`, `sfx_barrel_break`, `sfx_coin_pickup`) at the Hider's world position as a temporary `ZSFX` / `AudioSource` routed to `AudioMan.instance.m_ambientMixer`, spatial blend `1.0` (3D rolloff `minDistance = 4f`, `maxDistance = 45f`), auto-destroyed after clip completion.

#### Crash-Safe Snapshots & Stat Normalization (`Match/CharacterSnapshotService.cs`, `Match/StatNormalizationPatches.cs`)
- Before warping to the sky arena:
  - Snapshot `position`, `rotation`, `health`, `maxHealth`, `stamina`, `pvpEnabled`, and equipped loadout/food summary in memory (and optional recovery JSON in `BepInEx/cache/` if desired, never touching `.fch`).
- **Save Blocking**:
  - `[HarmonyPatch(typeof(Game), nameof(Game.SavePlayerProfile), new[] { typeof(bool), typeof(bool) })]` Prefix: return `false` while `PropHuntState.IsInMatch`.
  - `[HarmonyPatch(typeof(PlayerProfile), nameof(PlayerProfile.SavePlayerData), new[] { typeof(Player) })]` Prefix: return `false` while `PropHuntState.IsInMatch`.
- **Stat Normalization (`StatNormalizationPatches.cs`)**:
  - `[HarmonyPatch(typeof(Player), nameof(Player.UpdateFood))]` Prefix/Postfix: freeze food decay timers during match and enforce role-based base HP/Stamina (`Seeker = 150 HP / 150 Stamina`, `Hider = tier HP / 140 Stamina`).
  - `[HarmonyPatch(typeof(Player), nameof(Player.UseStamina))]`: scale stamina consumption for balanced Hider/Seeker chase pacing without mutating skills or gear.
- On `Reset` / `/ph stop`: restore saved `position`, `rotation`, `health`, `pvpEnabled`, re-enable saves, and trigger a clean `Game.instance.SavePlayerProfile(false, false)` after restoration completes.

#### Blueprint Parser, `Y = 5600m` Sky Arenas & `UpgradeWorld` ZDO Teardown (`Arena/`)
- **`BlueprintParser.cs`** (pure C#, unit-tested in `BlueprintParserTests.cs`):
  - Parses standard PlanBuild/Valheim `.blueprint` files (`#Name`, `#Creator`, `#Description`, `#Category`, `#CenterPiece`, `#SnapPoints`, `#Pieces`).
  - Supports **both** legacy **9-column** (`prefab;category;x;y;z;qx;qy;qz;qw`) and extended **15-column** (`prefab;category;x;y;z;qx;qy;qz;qw;additionalInfo;scaleX;scaleY;scaleZ;chance;group`) piece rows.
  - Supports mutually exclusive randomized prop groups via `0.5_a` chance tokens (`<probability>_<groupId>`): all entries sharing group `a` roll together so at most one variant spawns per slot, keeping prop layouts fresh every round!
  - Ships embedded `Arena/DefaultArenas/TavernCourtyard.blueprint` (enclosed cobblestone & wood tavern courtyard with barrels, crates, tables, benches, stalls, forge corner, and bushes—guaranteed valid Valheim 1.0 prefabs).
- **`SkyArenaManager.cs`**:
  - Spawns arenas at `new Vector3(arenaCenterX, 5600f, arenaCenterZ)` (well above vanilla `Y = 5000m` dungeons and below Unity float-precision limits).
  - **Host-First Zone Loading Sequence**:
    1. Host warps to `(arenaCenterX, 5602f, arenaCenterZ)` first (or dedicated server pokes all arena zones) and calls `ZoneSystem.instance.PokeLocalZone(zone)` using Valheim 1.0 `Vector2s` zone coordinates (`ZoneSystem.GetZone(pos)`).
    2. Polls `ZoneSystem.instance.IsAreaReady(origin, radius)` before spawning blueprint pieces.
    3. Spawns each piece prefab with `nview.m_persistent = false` and `zdo.Persistent = false`, tagging `zdo.Set(HashArenaTag, activeArenaInstanceId)` for deterministic cleanup.
    4. Broadcasts `PH_ArenaWarp` to clients only after the floor & boundary walls are instantiated.
  - **Daylight Override**: While player `Y >= 5000f` and `IsInMatch`, Postfix/override `EnvMan` environment to `"Clear"` bright daylight so sky arenas never turn pitch-black or stormy.
- **`ZdoArenaCleaner.cs`** (`UpgradeWorld` Ownership-Claiming Teardown):
  - Iterates arena zones (`Vector2s` grid covering arena bounding box) and queries `ZDOMan.instance.GetZDOs(zone)` (or `m_objectsByID` filtered by `HashArenaTag == instanceId` or `pos.y >= 5500f && !zdo.Persistent`).
  - For each arena ZDO:
    ```csharp
    long myUid = ZDOMan.GetSessionUID();
    if (!zdo.IsOwner())
    {
        zdo.SetOwner(myUid);
    }
    ZDOMan.instance.DestroyZDO(zdo);
    ```
  - Runs automatically on `Reset`, `/ph stop`, and server startup sweep (cleaning any orphaned non-persistent `Y >= 5500m` ZDOs if a peer previously migrated ownership).

---

## Section 6 — Phased Build Roadmap & Verification / Playtest Acceptance Checklist

### Phase 1 — Foundation, Build Pipeline & Cecil Audit Harness
- Create `ValheimPropHunt.sln`, `ValheimPropHunt.csproj`, `Core/`, `Config/`, `packaging/`, `.github/workflows/{ci.yml,daily-depot-check.yml}`, and `tests/ValheimPropHunt.Tests/HookCheckTests.cs`.
- Fetch Valheim 1.0 Managed DLLs via `DepotDownloader` (`-app 896660 -depot 896662`) and verify clean `dotnet build -c Release` and `dotnet test`.

### Phase 2 — Disguise Engine, Prop Sampler, Orbit Camera & Melee Verticality
- Implement `PropCloneFactory`, `DisguiseVisualController`, `VisEquipmentPatches`, `PropWhitelist` (45 props), `PropSampler`, `PropColliderController`, `PropOrbitCameraPatches`, and `MeleeVerticalityPatches`.
- Verify zero ZDO creation on disguise clones and 100% Cecil hook validation.

### Phase 3 — Stealth Suppression, Asymmetric Combat & Debounced Whiff Penalty
- Implement all 6 `StealthLeakPatches` + `HoverSpoofPatches`, `ForcedPvpPatches`, `ArenaDamagePatches` (all 6 damage RPCs), `SwingWrongHitDebouncer` + `SwingDebounceTests`, and `SpectatorDeathPatches`.

### Phase 4 — Match FSM, Crash-Safe Snapshots, UI, 3D Taunts, Sky Arenas & Packaging
- Implement `MatchStateMachine`, `CharacterSnapshotService`, `StatNormalizationPatches`, `BlueprintParser` + `BlueprintParserTests` + `TavernCourtyard.blueprint`, `SkyArenaManager`, `ZdoArenaCleaner`, `PropHuntHud`, `TauntAudioManager`, and final `Plugin.cs` wiring.
- Build and validate Thunderstore `.zip` package (`dist/ValheimPropHunt-1.0.0.zip`).

### Phase 5 — Party Polish, Clutch Kit, Base Capture, F4 Lobby Menu & Non-Destructive macOS Harness
- **Non-Destructive macOS Launch Harness (`scripts/`)**: Stages `.valheim-macos-profile/ValheimModded.app` overlay bundle, BepInEx + Doorstop, Jotunn 2.30.3, and `ValheimPropHunt.dll` without modifying Steam `Valheim.app`.
- **Hider Clutch Escape Kit & Tier Rebalance (`HiderAbilityController`, `PropCatalog`, `StatNormalizationPatches`)**: `[X]` Decoy Clone Drop (server-authoritative charges, non-persistent `DecoyTagHiderClone = 2` baiting Seekers for `-5 HP` whiff penalty, sit-emote suppressed), `[C]` Smoke Puff (`vfx_odin_despawn` + `+20%` 1.5s speed burst), `60/100/150` tier HP with proportional mid-hunt swaps (zero heal-farming), and smooth camera zoom + stair step-up assist.
- **`F4` Lobby, Live Rules & End-of-Round Map Vote (`PropHuntMenuPanel`, `MatchSessionEngine`)**: Valheim woodpanel UI with refcount-safe `GUIManager.BlockInput`, live admin rule toggles (`/ph set`), quick `[1-4]` Round-End map voting, and optional `Auto-Chain Rounds`.
- **Base Capture Sky Arenas (`ArenaCaptureService`, `BlueprintParser`)**: `/ph capture [radius] <name> [--save-only]` snapshots nearby player builds (excluding portals/tombstones/creatures/loot), adds a solid `stone_floor_2x2` courtyard baseplate + gap-free `8m` perimeter wall + `>= 12m` spawns, and launches at `Y = 5600m`.
- **Final-30s Overdrive & Party Superlatives (`TauntAudioManager`, `MatchSessionEngine`, `PropHuntHud`)**: `10s` Overdrive auto-taunts, Seeker speed boost + `0` melee attack stamina (`Attack.GetAttackStamina`), localized custom 3D taunt rolloff, and end-of-round awards (*Hidden in Plain Sight*, *Boldest Taunter*, *Furniture Destroyer*, *Master Trickster*).

### Automated Verification Gate (CI & Local)
- [ ] `dotnet build -c Release` exits `0` with zero errors.
- [ ] `HookCheckTests` (`Mono.Cecil 0.11.6`): 100% of `[HarmonyPatch]` attributes resolve to exact Valheim 1.0 methods & signatures; 0 unresolved CIL `assembly_*` member references.
- [ ] `BlueprintParserTests`: 9-column rows, 15-column rows, `0.5_a` mutually exclusive chance groups, and embedded `TavernCourtyard.blueprint` all parse cleanly.
- [ ] `SwingDebounceTests`: single whiff applies `5 HP` once per swing ID; multi-prop cleave applies penalty once; cleave hitting prop + real Hider waives penalty; air swing applies `0 HP`.
- [ ] Thunderstore `.zip` check: root `manifest.json` (valid JSON, no UTF-8 BOM), `256x256` `icon.png`, `README.md`, `plugins/ValheimPropHunt/ValheimPropHunt.dll`, POSIX forward-slash paths only.

### 2–8 Player In-Game Playtest Acceptance Checklist
- [ ] **Listen-Server & Dedicated Server**: 2–8 players join, run `/ph start`, warp cleanly to `Y = 5600m` `TavernCourtyard`, and see daylight + solid floor with zero fall-through.
- [ ] **Disguise Integrity**: Hiders copy small/medium/large props from the 45-prop whitelist; zero extra ZDOs appear in F2 ZDO count; no human shadow, weapon, trinket, or particle leaks.
- [ ] **Camera & Movement**: Free-look 3rd-person orbit works on mouse & gamepad right stick; `Q`/`E` rotates prop `15°`; `F` locks prop solidly on ledges; crouching does not resize collider.
- [ ] **Stealth Audit**: Seekers see zero nameplates/HP bars, zero minimap pins, zero footprints/dust, zero mob aggro, and see spoofed prop hover names when aiming at Hiders.
- [ ] **Combat & Penalties**: Seekers can hit `0.5m` stools at their feet (`m_maxYAngle = 180f`); arena pieces take `0` damage; whiffing props deals `5 HP` once per swing; hitting a real Hider deals full damage with zero self-penalty.
- [ ] **Elimination & Taunts**: `T` plays 3D spatial taunt audible by direction/distance; eliminated Hiders transition cleanly to Spectator (or Infected Seeker when toggled) with zero tombstones or skill loss.
- [ ] **Crash-Safe Teardown**: After `RoundEnd` -> `Reset` (and after force-killing a client mid-round), player returns with exact pre-match gear/HP/position and zero persistent arena ZDOs remain at `Y = 5600m`.


---

## Section 7 — v1.1.0 Milestone Summary

`v1.1.0` expands Valheim Prop Hunt across four major pillars while preserving all 6 Valheim 1.0 engineering invariants:

1. **Cross-Platform Install, macOS Harness Hardening & Release Automation (`scripts/`, `.github/workflows/`)**:
   - Added `scripts/package-thunderstore.py` (strict POSIX forward-slash zip builder, UTF-8 no-BOM `manifest.json` validator, 4-way version parity check, `.sha256` generator, and archive re-open verification).
   - Added `scripts/install-windows.ps1` (PS 5.1+/7 1-click installer with r2modman, Gale, and Steam auto-discovery + GitHub Release / local `.zip` staging).
   - Hardened `scripts/setup-macos-modded.sh`, `launch-macos-modded.sh`, and `verify-macos-harness.sh` (`${HOME}` default path, Steam `Valheim.app` binary & `Info.plist` SHA-256 drift detection with ad-hoc `codesign`, Doorstop-only macOS dylib extraction, post-stage `xattr -crs`, mtime-based DLL-vs-zip selection, `--build` one-command flow, and Steam/Rosetta 2 preflight warnings).
   - Added `.github/workflows/release.yml` for automated tag-verified GitHub Releases attaching `.zip`, `.zip.sha256`, and `install-windows.ps1`.
2. **Seeker Weapon Kits, Tactical Utilities & Crash-Safe Inventory Snapshots (`Combat/`, `Match/CharacterSnapshotService.cs`)**:
   - Added pure-C# `SeekerWeaponCatalog` (4 archetypes: `ScoutBlade`/`KnifeChitin`, `WardenSword`/`SwordIron`, `BreakerMace`/`MaceIron`, `SweeperPolearm`/`AtgeirIron` + `FrostTagBow`/`HarpoonTether` non-lethal 5 HP slow utilities) and zero-ZDO `SeekerLoadoutService` (cloning `ItemDrop.m_itemData` tagged `ph_temp_kit` directly into `Inventory` without `Object.Instantiate`, blocking `Humanoid.DropItem`, `Player.AddAdrenaline`, and `Attack.m_selfDamage`, with automatic `Lantern` off-hand in dark weather).
   - Upgraded `CharacterSnapshotService` to serialize/restore complete player inventories via `ZPackage` + Base64 crash-recovery JSON, guarded by `HasSavedInventory` and defensive `StripTemporaryKitItems` sweeps.
3. **Sync Protocol v5, Hot-Reloadable Rules, 1-Click Presets, 6 Weather Presets & 2-Tab `F4` Menu (`Config/`, `Arena/`, `UI/`)**:
   - Added `[SynchronizationMode(AdminOnlyStrictness.IfOnServer)]`, Jotunn `ConfigurationManagerAttributes { IsAdminOnly = true }`, debounced `FileSystemWatcher` + main-thread `PollPendingDiskReload`, `/ph reload`, `TryApplyRulePreset` (`Classic`, `PartyChaos`, `Hardcore`, `NightHunt`, `TinyTerror`), 6 `ArenaWeatherPreset` environments in `SkyArenaManager`, `PropTierFilter`, `MaxHuntDisguiseSwaps`, `AllowHiderJump`/`AllowHiderSprint`, lobby-level `PH_ConfigSync` + `ServerAvailableArenas` sync (persisted between rounds), PlayFab/Steam prefix-tolerant admin checks with server ID logging, and visible client `TopLeft` + `Chat` admin replies.
   - Upgraded `PropHuntMenuPanel` to a 2-tab `680x580` Valheim woodpanel (`Play & Loadout` + admin-gated `Rules & Mutators`) and updated `PropHuntHud` with dynamic weapon/whiff/utility cooldown readouts, `PreHide` `[1-4]` kit selector, and mode indicators.
4. **Six Competitive Game Modes (`Core/MatchEnums.cs`, `Match/MatchSessionEngine.cs`, `Match/MatchStateMachine.cs`, `Combat/SpectatorDeathPatches.cs`)**:
   - Implemented `Standard`, `Infected` (`+15s` conversion bonus), `PropRoulette` (timed bounds-checked auto-morphs via `PH_ModeEvent`), `Doppelganger` (extra arena mimics + 15s mimic taunts + 25s Hider decoy recharges), `TagSwap` (zero-Spectator instant role reversal on tag), and `FreezeTag` (1 HP petrification immunity + 3m/2s cooperative teammate rescue with 50% HP restore, speed burst, and *Team Savior* superlative).

---

## v1.2.0 Architecture & Hardening Summary

`v1.2.0` hardens multiplayer security, solo/bot replayability, tactical depth, and cross-mod coexistence across the codebase:

- **Sync Protocol v6 & Dual-Mod Coexistence**: Upgraded `PH_ConfigSync` to protocol v6 (syncing `ActiveRulePreset` + `Custom` detection, AI bot counts, Echo Recon, Booby-Trap Decoys, and Possess Prop mutator flags). Shifted the default sky-arena origin to `(4096, 5600, 4096)` so 2D `ZoneSystem.GetZone` stays isolated from `(0, 0)` world spawn and `ValheimTTT`, backed by a shared `AppDomain` active-match mutex preventing concurrent minigame conflicts.
- **AI Seeker Bots (`PropHuntBotController`) & Solo Arcade Target Hunt**: Added server-driven AI Seeker bots (`/ph bots <0-4>`) with patrol/investigate/chase loops, automatic solo AI Seeker spawning, and fleeing-mimic Arcade Target Hunt scoring with `S` / `A` / `B` / `C` ranks.
- **Tactical Mechanics (`[R]` Echo Recon, Booby-Trap Decoys, Possess Prop)**: Added Seeker `[R]` Echo Recon Pulse for directional recon pings, upgraded Hider `[X]` Decoy Clones into armed booby traps when struck, and added the Possess Prop swap-in-place mutator.
- **3-Tab `[F4]` Menu & Late-Joiner `/ph spectate`**: Expanded `PropHuntMenuPanel` to a 3-tab woodpanel (`[1]`/`[2]`/`[3]` tab hotkeys + Guide tab) with dynamic mode/preset descriptions, arena-aware Practice launch, and safe timestamped Base Capture naming. Added `/ph spectate` with full survival isolation for late joiners, `SurvivalScore` (*Tiny Daredevil* award + `Pts` scoreboard column), cumulative `TagSwap` hold-time tracking, per-player atomic crash-recovery snapshots, `HarpoonTether` throw/lock-break fixes, hover-snipe stealth hardening, and `ColliderRadiusHint` wiring.
- **Expanded `Mono.Cecil` Static Security & Valheim 1.0 Audits**: Added automated `Mono.Cecil` invariants asserting `IsFromAuthoritativeServer` sender validation on all 11 client RPC handlers and zero calls to `ZNet.IsDedicated()` (enforcing `ZNet.instance.IsServer()` across listen and dedicated servers).

---

## v1.3.0 Feature & Expansion Summary

`v1.3.0` expands Valheim Prop Hunt to **10 total match modes** (8 competitive + 2 solo practice), **8 built-in sky arenas**, **AI Hider Bots**, **Hunter Revenge**, and **Odin's Storm**, while preserving all Valheim 1.0 engineering invariants and dual-mod coexistence with `ValheimTTT`:

- **Hunter Revenge (`MatchMode.HunterRevenge`) & Ankle-Biter Tackle (`TackleKey = KeyCode.K`)**: Added the *Hunter Revenge* mode and synced `AnkleBiterEnabled` mutator (`AnkleBiterCooldownSeconds = 14s`, `AnkleBiterStunSeconds = 1.5s`; enabled by default in `PartyChaos` and `TinyTerror`, off in `Classic`). Small-prop Hiders lunge forward via `[K]` (de-conflicted from `ValheimTTT`'s `V` Proximity PTT) to trip Seekers with a `0.20x` slow stun and knockback, earning the *Ankle Breaker* end-of-round accolade.
- **AI Hider Bots (`BotHiderCount` `0–6`)**: Added server-driven AI Hider Bots configurable via `/ph hiderbots <0-6>` and the `[F4]` host lobby selector, supporting solo or co-op Seeker hunting against disguised bots that taunt, pop smoke, flee when threatened, and swap disguises.
- **Shrinking Odin's Storm Ring (`MatchMode.StormRoyale`)**: Added *Odin's Storm* mode and the synced `OdinStormRingEnabled` mutator (`OdinStormStartSeconds = 90s`, `OdinStormMinRadiusMeters = 7.5m`, `OdinStormDps = 6 DPS`) with a visible closing storm boundary in the sky arena, live HUD ring radius/distance readouts, and periodic storm DPS outside the safe zone.
- **3 New Embedded Sky Arenas (8 Total)**: Added `AshlandsCitadel.blueprint`, `MistlandsLibrary.blueprint`, and `SunkenCryptCourtyard.blueprint` alongside `TavernCourtyard`, `BlackForestOutpost`, `VikingMeadhall`, `MountainKeep`, and `DvergrDockyard`.
- **Sync Protocol v7, 11 Default Hotkeys & Verification Gate**: Upgraded `PH_ConfigSync` to protocol v7 for all new mutators and AI Hider bot settings, kept all 11 default hotkeys (`F4`, `F3`, `G`, `Q`, `E`, `F`, `T`, `X`, `C`, `R`, `K`) conflict-free with `ValheimTTT`, and verified `0` build errors with `364 / 364` xUnit + Valheim 1.0 `Mono.Cecil` static audit tests passing.

---

## v1.4.0 Valheim Twists, Visual Polish & Hardening Summary

`v1.4.0` expands Valheim Prop Hunt to **11 total match modes** (9 competitive + 2 solo practice), **8 built-in sky arenas**, and **12 ValheimTTT-conflict-free default hotkeys** (`F4`, `F3`, `G`, `Q`, `E`, `F`, `T`, `X`, `C`, `R`, `K`, `U`), introducing 4 configurable Valheim-themed twists alongside visual/animation polish, zero-GC hot-path optimization, and multiplayer edge-case hardening:

- **4 Authentic Valheim-Themed Twists (Mutator-Gated & Synced in Protocol v8)**:
  1. **Hugin & Munin — Odin's Tattletale & Bait Ravens (`OdinRavensEnabled`, `MuninCampThresholdSeconds = 40s`; enabled in `PartyChaos` & `NightHunt`)**: Hiders camped within `2.5m` for `>40s` attract **Munin** circling & cawing overhead for `6s` (surviving awards `+40` Odin's Favor + `+1` Smoke Puff); double-tapping `[T]` sends **Hugin** to circle an active `[X]` Decoy Clone as bait (`20s` cooldown).
  2. **Forsaken Altar Surges (`ForsakenSurgesEnabled`, `ForsakenSurgeDurationSeconds = 8s`, `ForsakenSurgeKey = KeyCode.U`; enabled in `PartyChaos`)**: Active play builds a `0–100%` Forsaken Meter unleashing `8s` of **Eikthyr's Bolt** for Hiders (`0` stamina drain, `+22%` move speed, frost immunity) or **Bonemass's Resolve** for Seekers (`-60%` whiff penalty, immunity to Booby-Trap Decoy slow & Ankle-Biter stun).
  3. **Mistlands "Wisplight & Shroud" Hunt (`MatchMode.WispHunt = 10`, plus `WisplightHuntEnabled`)**: Blankets the sky arena in dense Mistlands fog while Seekers carry orbiting cyan **Dvergr Wisplights** (`8.5m` clearing sphere) and sprinting Hiders shed faint cyan wisp sparks.
  4. **Bifrost Portal Pairs & Mead Hall Fermenter Taps (`ArenaPortalsAndMeadEnabled`; enabled in `PartyChaos`)**: Spawns a linked `portal_wood` pair on opposite arena wings (`12s` cooldown, audible `sfx_portal_pass`) plus up to 2 active `fermenter` Mead Taps granting `8s` alternating **Lightfoot Mead** (`+45%` jump) or **Ratatosk Mead** (`+18%` speed).
- **Animations & VFX Polish**: Smooth 60+ FPS Odin Storm Ring pillar rotation & radius interpolation, Freeze Tag petrified frost-cyan ice statue shaders with `vfx_ice_hit`/`sfx_ice_hit`, procedural local-space prop waddle/hop/landing-squash/taunt-bounce (snapping strictly to zero when stationary or `[F]` locked), `0.12s` smooth Ankle-Biter lunge with `CapsuleCastNonAlloc`, Seeker bot `LeftArm` counter-swing + stride bob + synced `isStunned` `22°` stagger wobble, Hider bot scurry hop, and `vfx_dverger_heal_start` on Seeker Echo `[R]`.
- **Zero-GC Performance & Edge-Case Hardening**: Reused static `HashSet<int>` and `ZPackage` buffers on 10–12 Hz bot/storm syncs, O(1) decoy & practice mimic `ZDOID` lookups, cached collider IDs & `EnvSetup` weather lookups, 0-alloc `StringBuilder` scoreboard formatting, `Destroy(instance, 5f)` on victory horn SFX, and `PropHuntBotController.DestroyMaterials()` cleanup. Fixed mid-round disconnect -> reconnect stale `PeerUid` state, immediate `PreHide` team-disconnect abort, `PinnedArenaZdos` client cleanup, `Game.Logout` snapshot recovery, `2.5s` airborne-wedge unstuck nudge, `OverlapCapsuleNonAlloc` spawn jitter checks, `48`-char stripped `disguiseName` & `TagSwap` `<= 9.5m` range checks, and per-peer RPC cooldowns.
- **Sync Protocol v8 & Verification Gate**: Upgraded `PH_ConfigSync` to protocol v8 and verified `0` build errors, `0` warnings in `ValheimPropHunt.dll`, and `387 / 387` xUnit + Valheim 1.0 `Mono.Cecil` static audit tests passing.
