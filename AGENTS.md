# Valheim Prop Hunt — Always-On Engineering Rules

Project-specific guardrails for `/Users/nharder/Desktop/Games/valheim-mods/valheim-prop-hunt`.

## 1. Parallel Subagent Default
- Automatically fan out parallel subagents (`invoke_subagent`) with **strict non-overlapping file ownership** whenever work spans two or more independent modules:
  - `src/ValheimPropHunt/Core/` & `src/ValheimPropHunt/Config/`
  - `src/ValheimPropHunt/Disguise/`
  - `src/ValheimPropHunt/Camera/`
  - `src/ValheimPropHunt/Stealth/`
  - `src/ValheimPropHunt/Combat/`
  - `src/ValheimPropHunt/Match/`
  - `src/ValheimPropHunt/Arena/`
  - `src/ValheimPropHunt/UI/`
  - `src/ValheimPropHunt/Audio/`
  - `tests/ValheimPropHunt.Tests/`
- Keep `src/ValheimPropHunt/Plugin.cs` wiring, `ValheimPropHunt.sln` integration, packaging verification, and final `dotnet build` / `dotnet test` verification in the **coordinator**.

## 2. Non-Negotiable Valheim 1.0 Prop Hunt Invariants

### Invariant 1 — Zero ZDO Leak Visual Cloning
- Always instantiate disguise clones under an **inactive** `PropVisualHolder` (`holder.SetActive(false)`) wrapped in:
  ```csharp
  ZNetView.m_forceDisableInit = true;
  try
  {
      clone = UnityEngine.Object.Instantiate(prefab, holder.transform, false);
  }
  finally
  {
      ZNetView.m_forceDisableInit = false;
  }
  ```
- Strip components using `DestroyImmediate` in **strict dependency order** before activating `holder`:
  1. `ZNetView` dependents (`Piece`, `WearNTear`, `Destructible`, `Container`, `Fireplace`, `Smelter`, `Fermenter`, `Beehive`, `CraftingStation`, `StationExtension`, `Door`, `Sign`, `Bed`, `Chair`, `PrivateArea`, `MineRock`, `MineRock5`, `TreeBase`, `TreeLog`, `Pickable`, `Plant`, `ItemDrop`, `ZSyncTransform`, `ZSyncAnimation`)
  2. `ZNetView`
  3. AI / Character / World simulation (`BaseAI`, `Character`, `Tameable`, `VisEquipment`, `FootStep`, `Ragdoll`, `StaticPhysics`, `Floating`, `Ship`, `Vagon`, `SpawnArea`, `CreatureSpawner`)
  4. `Hoverable` & `Interactable` interface sweep across all child `MonoBehaviour` components
  5. Physics chain: `Joint` -> `Collider` -> `Rigidbody`
  6. Audio & LOD: `ZSFX`, `AudioSource`, `LODGroup`
- Only call `holder.SetActive(true)` after stripping completes. Never allow a visual disguise clone to register a ZDO with `ZDOMan`.

### Invariant 2 — Guaranteed Visual Restoration
- Hide all Valheim 1.0 `VisEquipment` integer-hash slots (including the 1.0 trinket slot `m_currentTrinketItemHash` and back-item slots), `m_bodyModel`, hair/beard instances, and attached `Light`/`ParticleSystem` components on disguised players.
- Force `ShadowCastingMode.Off` on hidden player renderers and `AnimatorCullingMode.AlwaysAnimate` on the player `Animator` while disguised so animation events and transforms never stall.
- Postfix `VisEquipment.UpdateEquipmentVisuals`, `VisEquipment.UpdateLodgroup`, and `Character.SetVisible` to keep hidden players suppressed while disguised.
- On undisguise, restore `ShadowCastingMode`, clear/reset `m_lodVisible` before calling `Character.SetVisible(true)`, destroy `PropVisualHolder`, and force a `VisEquipment` refresh.

### Invariant 3 — Collider & Crouch Safety
- Resize and clamp the disguised player's `CapsuleCollider` to safe physics bounds:
  - `radius`: `Mathf.Clamp(r, 0.25f, 0.55f)`
  - `height`: `Mathf.Clamp(h, 0.50f, 1.80f)`
  - `center`: `new Vector3(0f, height * 0.5f, 0f)`
- Prefix `Player.UpdateCrouch(float dt)` returning `false` while disguised so crouching never overrides the clamped prop capsule or triggers sneak animations.
- Restore the exact original `radius`, `height`, and `center` on undisguise, death, or match end.

### Invariant 4 — Valheim 1.0 Exact Method Signatures
Always target verified Valheim 1.0 API signatures (never legacy pre-1.0 overloads):
- `Hoverable` interface has **3** methods: `GetHoverText()`, `GetHoverName()`, and `GetHoverOffset()`.
- `ZInput.GetJoyRightStickX()` and `ZInput.GetJoyRightStickY()` are **parameterless** (Valheim 1.0.14+).
- `Character.Message` takes **5 arguments**: `(MessageHud.MessageType, string, int, Sprite, bool)`.
- `ZoneSystem.GetZone(Vector3)` returns `Vector2s` (not `Vector2i`).
- `Game.SavePlayerProfile(bool, bool)` takes **2 arguments**.
- `MineRock5.RPC_Damage(long, HitData, int)` and `MineRock.RPC_Hit(long, HitData, int)` take **3 arguments**.
- `FootStep.OnFoot` (`new[] { typeof(Transform) }`) and `BaseAI.IsEnemy` (`new[] { typeof(Character), typeof(Character) }`) **must** specify explicit overload `Type[]` arrays in `[HarmonyPatch]`.

### Invariant 5 — Crash-Safe World & Character Protection
- Block `Game.SavePlayerProfile(bool, bool)` and `PlayerProfile.SavePlayerData(Player)` while a Prop Hunt match is active so a crash or disconnect never persists match health, position, or normalized stats to the player's save file.
- Mark every arena-spawned ZDO non-persistent (`m_persistent = false` on the prefab/ZNetView and `zdo.Persistent = false` on the live ZDO).
- Tear down arena ZDOs exclusively via the `UpgradeWorld` ownership-claiming `ZDOMan` teardown pattern (`zdo.SetOwner(ZDOMan.GetSessionUID())` -> `ZDOMan.instance.DestroyZDO(zdo)`).
- Host sky arenas at the default origin `(4096, 5600, 4096)` (safely above vanilla `Y = 5000m` dungeons, offset horizontally from `(0, 0)` world spawn so 2D `ZoneSystem.GetZone` never overlaps starter bases, and isolated for dual-mod coexistence with `ValheimTTT`) with host-first entry for zone ownership and `PokeLocalZone` / `IsAreaReady` gating.

### Invariant 6 — Required Verification Gate
No implementation task is complete until all three checks pass:
1. `dotnet build -c Release` succeeds with zero errors.
2. `dotnet test` passes 100%, including `Mono.Cecil 0.11.6` Harmony target verification and full CIL `assembly_*` member audit against Valheim 1.0 `valheim_server_Data/Managed` DLLs.
3. Packaged Thunderstore archive (`dist/ValheimPropHunt-*.zip`) is verified to use POSIX forward-slash entry paths, valid root `manifest.json` (no UTF-8 BOM), `256x256` `icon.png`, `README.md`, `CHANGELOG.md`, and `plugins/ValheimPropHunt/ValheimPropHunt.dll`.
