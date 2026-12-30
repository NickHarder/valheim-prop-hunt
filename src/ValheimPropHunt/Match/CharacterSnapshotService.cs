using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Camera;
using ValheimPropHunt.Combat;
using ValheimPropHunt.Core;
using ValheimPropHunt.Disguise;
using ValheimPropHunt.Stealth;

namespace ValheimPropHunt.Match
{
    public static class CharacterSnapshotService
    {
        public struct SavedStatusEffect
        {
            public int NameHash;
            public float RemainingTime;
        }

        public struct SavedFoodEntry
        {
            public string PrefabName;
            public float RemainingTime;
            public float Health;
            public float Stamina;
            public float Eitr;
        }

        public sealed class PlayerSnapshot
        {
            public long WorldUid;
            public long PlayerId;
            public string PlayerName = string.Empty;
            public Vector3 Position;
            public Quaternion Rotation = Quaternion.identity;
            public float Health;
            public float MaxHealth;
            public float Stamina;
            public float MaxStamina;
            public float Eitr;
            public float MaxEitr;
            public bool PvpEnabled;
            public bool PublicRefPosition;
            public byte[] InventoryData;
            public List<Vector2i> EquippedGridPositions = new List<Vector2i>();
            public Dictionary<ItemDrop.ItemData, float> ItemDurabilitiesByRef = new Dictionary<ItemDrop.ItemData, float>();
            public Dictionary<string, float> ItemDurabilitiesBySlotAndName = new Dictionary<string, float>(StringComparer.Ordinal);
            public List<SavedStatusEffect> StatusEffects = new List<SavedStatusEffect>();
            public List<SavedFoodEntry> Foods = new List<SavedFoodEntry>();
        }

        private static readonly int s_hashSeWet = "Wet".GetStableHashCode();
        private static readonly int s_hashSeCold = "Cold".GetStableHashCode();
        private static readonly int s_hashSeFreezing = "Freezing".GetStableHashCode();

        private static PlayerSnapshot _localSnapshot;
        private static Coroutine _warpHoldCoroutine;
        private static bool _suppressWarpHold;
        private static string _activeRecoveryCachePath;

        public static bool HasActiveSnapshot => _localSnapshot != null;
        public static bool HasSavedInventory => _localSnapshot != null && _localSnapshot.InventoryData != null && _localSnapshot.InventoryData.Length > 0;
        public static bool IsWarpHoldActive => _warpHoldCoroutine != null;

        private static string LegacyRecoveryCachePath =>
            Path.Combine(BepInEx.Paths.CachePath, "ValheimPropHunt_snapshot.json");

        internal static string BuildSafeSnapshotKey(string playerName, long playerId)
        {
            string raw = playerName ?? string.Empty;
            var chars = new char[Math.Min(raw.Length, 32)];
            int len = 0;
            for (int i = 0; i < raw.Length && len < chars.Length; i++)
            {
                char c = raw[i];
                if ((c >= 'a' && c <= 'z') ||
                    (c >= 'A' && c <= 'Z') ||
                    (c >= '0' && c <= '9') ||
                    c == '-' ||
                    c == '_')
                {
                    chars[len++] = c;
                }
                else
                {
                    chars[len++] = '_';
                }
            }

            string sanitized = new string(chars, 0, len).Trim('_');
            if (string.IsNullOrEmpty(sanitized))
            {
                sanitized = "viking";
            }

            return playerId != 0L
                ? sanitized + "_" + playerId.ToString(CultureInfo.InvariantCulture)
                : sanitized;
        }

        private static string GetRecoveryCachePath(string playerName, long playerId)
        {
            string safeKey = BuildSafeSnapshotKey(playerName, playerId);
            return Path.Combine(BepInEx.Paths.CachePath, $"ValheimPropHunt_snapshot_{safeKey}.json");
        }

        public static void CaptureLocalSnapshot(Player player)
        {
            if (player == null || _localSnapshot != null)
            {
                return;
            }

            bool publicRefPos = ZNet.instance != null && ZNet.instance.IsReferencePositionPublic();

            var snap = new PlayerSnapshot
            {
                WorldUid = ZNet.instance != null ? ZNet.instance.GetWorldUID() : 0L,
                PlayerId = player.GetPlayerID(),
                PlayerName = player.GetPlayerName() ?? string.Empty,
                Position = player.transform.position,
                Rotation = player.transform.rotation,
                Health = player.GetHealth(),
                MaxHealth = player.GetMaxHealth(),
                Stamina = player.GetStamina(),
                MaxStamina = player.GetMaxStamina(),
                Eitr = player.GetEitr(),
                MaxEitr = player.GetMaxEitr(),
                PvpEnabled = player.IsPVPEnabled(),
                PublicRefPosition = publicRefPos
            };

            if (ZNet.instance != null)
            {
                ZNet.instance.SetPublicReferencePosition(false);
            }

            Inventory inv = player.GetInventory();
            if (inv != null)
            {
                var invPkg = new ZPackage();
                inv.Save(invPkg);
                snap.InventoryData = invPkg.GetArray();

                List<ItemDrop.ItemData> items = inv.GetAllItems();
                if (items != null)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        ItemDrop.ItemData item = items[i];
                        if (item != null)
                        {
                            snap.ItemDurabilitiesByRef[item] = item.m_durability;
                            snap.ItemDurabilitiesBySlotAndName[BuildItemFallbackKey(item)] = item.m_durability;
                            if (item.m_equipped || player.IsItemEquiped(item))
                            {
                                snap.EquippedGridPositions.Add(item.m_gridPos);
                            }
                        }
                    }
                }
            }

            List<Player.Food> activeFoods = player.GetFoods();
            if (activeFoods != null)
            {
                for (int i = 0; i < activeFoods.Count; i++)
                {
                    Player.Food food = activeFoods[i];
                    if (food == null || food.m_time <= 0.1f)
                    {
                        continue;
                    }

                    string prefabName = food.m_item?.m_dropPrefab?.name ?? food.m_name;
                    if (string.IsNullOrWhiteSpace(prefabName))
                    {
                        continue;
                    }

                    snap.Foods.Add(new SavedFoodEntry
                    {
                        PrefabName = prefabName,
                        RemainingTime = food.m_time,
                        Health = food.m_health,
                        Stamina = food.m_stamina,
                        Eitr = food.m_eitr
                    });
                }
            }

            SEMan seman = player.GetSEMan();
            if (seman != null)
            {
                List<StatusEffect> effects = seman.GetStatusEffects();
                if (effects != null)
                {
                    for (int i = 0; i < effects.Count; i++)
                    {
                        StatusEffect se = effects[i];
                        if (se == null)
                        {
                            continue;
                        }

                        int nameHash = se.NameHash();
                        if (nameHash == 0 || se.m_ttl <= 0f)
                        {
                            continue;
                        }

                        float remaining = se.m_ttl - se.m_time;
                        if (remaining > 0.1f)
                        {
                            snap.StatusEffects.Add(new SavedStatusEffect
                            {
                                NameHash = nameHash,
                                RemainingTime = remaining
                            });
                        }
                    }
                }

                seman.RemoveAllStatusEffects(true);
            }

            ClearMatchWeatherDebuffs(player);

            // Unequip survival gear immediately after snapshot capture so cape/armor/trinket
            // passives (e.g. Feather Cape slow-fall, set bonuses) never leak into sky-arena rounds.
            player.UnequipAllItems();
            if (seman != null)
            {
                seman.RemoveAllStatusEffects(true);
            }

            player.UpdateEquipmentStatusEffects();

            _localSnapshot = snap;
            TryWriteRecoveryCache(_localSnapshot);
        }

        /// <summary>
        /// Clears survival weather debuffs ("Wet", "Cold", "Freezing") quietly when entering an active
        /// Prop Hunt round so match movement/stamina are normalized. Pre-match status effects captured in
        /// the snapshot are still restored cleanly on match exit.
        /// </summary>
        public static void ClearMatchWeatherDebuffs(Player player)
        {
            if (player == null)
            {
                return;
            }

            SEMan seman = player.GetSEMan();
            if (seman == null)
            {
                return;
            }

            seman.RemoveStatusEffect(s_hashSeWet, true);
            seman.RemoveStatusEffect(s_hashSeCold, true);
            seman.RemoveStatusEffect(s_hashSeFreezing, true);
        }

        public static void CancelWarpHold()
        {
            if (_warpHoldCoroutine != null && Plugin.Instance != null)
            {
                Plugin.Instance.StopCoroutine(_warpHoldCoroutine);
            }

            _warpHoldCoroutine = null;
        }

        public static void WarpPlayerImmediate(Player player, Vector3 pos, Quaternion rot)
        {
            if (player == null)
            {
                return;
            }

            player.InvalidateCachedLiquidDepth();

            if (player.IsAttached())
            {
                player.AttachStop();
            }

            player.StopDoodadControl();

            player.m_teleporting = false;
            player.m_teleportTimer = 0f;
            player.m_teleportCooldown = 10f;

            player.m_maxAirAltitude = pos.y;
            player.transform.SetPositionAndRotation(pos, rot);
            if (player.m_body != null)
            {
                player.m_body.position = pos;
                player.m_body.rotation = rot;
                if (!player.m_body.isKinematic)
                {
                    player.m_body.linearVelocity = Vector3.zero;
                    player.m_body.angularVelocity = Vector3.zero;
                }
            }

            Physics.SyncTransforms();

            ZDO playerZdo = player.m_nview != null ? player.m_nview.GetZDO() : null;
            if (playerZdo != null && playerZdo.IsValid())
            {
                playerZdo.SetPosition(pos);
            }

            if (player == Player.m_localPlayer && ZNet.instance != null)
            {
                ZNet.instance.SetReferencePosition(pos);
            }

            if (player == Player.m_localPlayer)
            {
                CancelWarpHold();
                if (!_suppressWarpHold &&
                    !(Game.instance != null && Game.instance.m_shuttingDown) &&
                    Plugin.Instance != null)
                {
                    _warpHoldCoroutine = Plugin.Instance.StartCoroutine(HoldPlayerUntilFloorReadyRoutine(player, pos));
                }
            }
        }

        private static IEnumerator HoldPlayerUntilFloorReadyRoutine(Player player, Vector3 pos)
        {
            const float maxHoldSec = 5.0f;
            int floorMask = ~((1 << 9) | (1 << 26));
            bool isSkyTarget = pos.y >= PropHuntState.SkyArenaMinAltitudeY;
            Vector2s centerZone = ZoneSystem.GetZone(pos);
            float elapsed = 0f;

            try
            {
                while (elapsed < maxHoldSec)
                {
                    if (player == null ||
                        player != Player.m_localPlayer ||
                        (Game.instance != null && Game.instance.m_shuttingDown))
                    {
                        yield break;
                    }

                    if (ZoneSystem.instance != null)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            for (int dz = -1; dz <= 1; dz++)
                            {
                                var zone = new Vector2s((short)(centerZone.x + dx), (short)(centerZone.y + dz));
                                ZoneSystem.instance.PokeLocalZone(zone);
                            }
                        }
                    }

                    bool zoneLoaded = ZoneSystem.instance == null || ZoneSystem.instance.IsZoneLoaded(centerZone);
                    bool areaReady = ZNetScene.instance == null || ZNetScene.instance.IsAreaReady(pos);

                    bool hasGroundHeight = false;
                    float groundY = pos.y;
                    if (!isSkyTarget &&
                        ZoneSystem.instance != null &&
                        ZoneSystem.instance.GetGroundHeight(pos, out float sampledGroundY) &&
                        !float.IsNaN(sampledGroundY) &&
                        !float.IsInfinity(sampledGroundY) &&
                        sampledGroundY > -500f)
                    {
                        hasGroundHeight = true;
                        groundY = sampledGroundY;
                    }

                    bool hasPieceFloor = false;
                    if (Physics.Raycast(pos + Vector3.up * 1.0f, Vector3.down, out RaycastHit hit, 5f, floorMask) &&
                        hit.collider != null)
                    {
                        hasPieceFloor = isSkyTarget
                            ? (hit.collider.GetComponentInParent<Piece>() != null || hit.point.y >= PropHuntState.SkyArenaMinAltitudeY - 10f)
                            : hit.collider.GetComponentInParent<Piece>() != null;
                    }

                    Vector3 holdPos = pos;
                    if (!isSkyTarget && hasGroundHeight)
                    {
                        holdPos.y = Mathf.Max(pos.y, groundY + 0.35f);
                    }

                    bool floorReady = isSkyTarget
                        ? hasPieceFloor
                        : (hasPieceFloor || hasGroundHeight || ZoneSystem.instance == null);

                    ZDO zdo = player.m_nview != null ? player.m_nview.GetZDO() : null;
                    if (zoneLoaded && areaReady && floorReady)
                    {
                        player.transform.position = holdPos;
                        if (player.m_body != null)
                        {
                            player.m_body.position = holdPos;
                            if (!player.m_body.isKinematic)
                            {
                                player.m_body.linearVelocity = Vector3.zero;
                            }
                        }

                        Physics.SyncTransforms();
                        if (zdo != null && zdo.IsValid())
                        {
                            zdo.SetPosition(holdPos);
                        }

                        if (ZNet.instance != null)
                        {
                            ZNet.instance.SetReferencePosition(holdPos);
                        }

                        player.m_maxAirAltitude = holdPos.y;
                        yield break;
                    }

                    player.transform.position = holdPos;
                    if (player.m_body != null)
                    {
                        player.m_body.position = holdPos;
                        if (!player.m_body.isKinematic)
                        {
                            player.m_body.linearVelocity = Vector3.zero;
                        }
                    }

                    Physics.SyncTransforms();
                    if (zdo != null && zdo.IsValid())
                    {
                        zdo.SetPosition(holdPos);
                    }

                    if (ZNet.instance != null)
                    {
                        ZNet.instance.SetReferencePosition(holdPos);
                    }

                    player.m_maxAirAltitude = holdPos.y;

                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }

                // Final ground-arrival safety clamp on timeout so newly streamed terrain never buries the player.
                if (player != null &&
                    player == Player.m_localPlayer &&
                    !(Game.instance != null && Game.instance.m_shuttingDown))
                {
                    Vector3 finalPos = pos;
                    if (!isSkyTarget &&
                        ZoneSystem.instance != null &&
                        ZoneSystem.instance.GetGroundHeight(pos, out float gy) &&
                        !float.IsNaN(gy) &&
                        !float.IsInfinity(gy) &&
                        gy > -500f)
                    {
                        finalPos.y = Mathf.Max(pos.y, gy + 0.35f);
                    }

                    player.transform.position = finalPos;
                    if (player.m_body != null)
                    {
                        player.m_body.position = finalPos;
                        if (!player.m_body.isKinematic)
                        {
                            player.m_body.linearVelocity = Vector3.zero;
                        }
                    }

                    Physics.SyncTransforms();
                    ZDO finalZdo = player.m_nview != null ? player.m_nview.GetZDO() : null;
                    if (finalZdo != null && finalZdo.IsValid())
                    {
                        finalZdo.SetPosition(finalPos);
                    }

                    if (ZNet.instance != null)
                    {
                        ZNet.instance.SetReferencePosition(finalPos);
                    }

                    player.m_maxAirAltitude = finalPos.y;
                }
            }
            finally
            {
                _warpHoldCoroutine = null;
            }
        }

        public static void RestoreLocalSnapshot(Player player)
        {
            RestoreLocalSnapshotInternal(player, deleteRecoveryCache: true);
        }

        public static void RestoreAndSaveOnDisconnect(Player player)
        {
            if (!HasActiveSnapshot || player == null)
            {
                return;
            }

            CancelWarpHold();
            _suppressWarpHold = true;
            try
            {
                DisguiseVisualController.ClearAllDisguises();
                PropColliderController.RestoreAllColliders();
                SpectatorDeathPatches.ExitAllSpectators();
                PropOrbitCameraPatches.ResetOrbit();
                PropOrbitCameraPatches.ReleaseAllBodyLocks();
                HoverSpoofPatches.ClearAllSpoofProxies();

                RestoreLocalSnapshotInternal(player, deleteRecoveryCache: false);
                ForcedPvpPatches.ResetPvpLock();

                if (Game.instance != null)
                {
                    StatNormalizationPatches.BypassSaveBlock = true;
                    try
                    {
                        Game.instance.SavePlayerProfile(false, false);
                    }
                    finally
                    {
                        StatNormalizationPatches.BypassSaveBlock = false;
                    }
                }

                ClearSnapshot();
            }
            finally
            {
                _suppressWarpHold = false;
            }
        }

        private static void RestoreLocalSnapshotInternal(Player player, bool deleteRecoveryCache)
        {
            if (player == null || _localSnapshot == null)
            {
                return;
            }

            PlayerSnapshot snap = _localSnapshot;

            ForcedPvpPatches.EnsureLocalPvp(snap.PvpEnabled);

            if (ZNet.instance != null)
            {
                ZNet.instance.SetPublicReferencePosition(snap.PublicRefPosition);
            }

            RestoreFoodsFromSnapshot(player, snap);

            if (snap.MaxHealth > 0f)
            {
                player.SetMaxHealth(snap.MaxHealth);
            }

            if (snap.Health > 0f)
            {
                player.SetHealth(Mathf.Clamp(snap.Health, 1f, Mathf.Max(1f, player.GetMaxHealth())));
            }

            if (snap.MaxStamina > 0f)
            {
                player.SetMaxStamina(snap.MaxStamina, false);
            }

            player.m_stamina = Mathf.Clamp(snap.Stamina, 0f, Mathf.Max(0f, player.GetMaxStamina()));

            player.SetMaxEitr(Mathf.Max(0f, snap.MaxEitr), false);
            player.m_eitr = Mathf.Clamp(snap.Eitr, 0f, Mathf.Max(0f, player.GetMaxEitr()));

            SEMan seman = player.GetSEMan();
            if (seman != null)
            {
                seman.RemoveAllStatusEffects(true);
            }

            RestoreInventoryFromSnapshot(player, snap);

            if (seman != null && snap.StatusEffects != null)
            {
                for (int i = 0; i < snap.StatusEffects.Count; i++)
                {
                    SavedStatusEffect saved = snap.StatusEffects[i];
                    if (saved.NameHash == 0 || saved.RemainingTime <= 0f)
                    {
                        continue;
                    }

                    StatusEffect restored = seman.AddStatusEffect(
                        saved.NameHash,
                        resetTime: false,
                        itemLevel: 0,
                        skillLevel: 0f,
                        variant: 0);
                    if (restored != null && restored.m_ttl > 0f)
                    {
                        restored.m_time = Mathf.Clamp(restored.m_ttl - saved.RemainingTime, 0f, restored.m_ttl);
                    }
                }
            }

            player.UpdateEquipmentStatusEffects();

            WarpPlayerImmediate(player, snap.Position, snap.Rotation);
            if (deleteRecoveryCache)
            {
                ClearSnapshot();
            }
        }

        private static void RestoreInventoryFromSnapshot(Player player, PlayerSnapshot snap)
        {
            if (player == null || snap == null)
            {
                return;
            }

            SeekerLoadoutService.StripTemporaryKitItems(player);

            Inventory inv = player.GetInventory();
            if (inv != null)
            {
                if (snap.InventoryData != null && snap.InventoryData.Length > 0)
                {
                    player.UnequipAllItems();
                    inv.Load(new ZPackage(snap.InventoryData));

                    if (snap.EquippedGridPositions != null && snap.EquippedGridPositions.Count > 0)
                    {
                        for (int i = 0; i < snap.EquippedGridPositions.Count; i++)
                        {
                            Vector2i pos = snap.EquippedGridPositions[i];
                            ItemDrop.ItemData item = inv.GetItemAt(pos.x, pos.y);
                            if (item != null && !player.IsItemEquiped(item))
                            {
                                player.EquipItem(item, false);
                            }
                        }
                    }
                    else
                    {
                        player.EquipInventoryItems();
                    }
                }

                if ((snap.ItemDurabilitiesByRef != null && snap.ItemDurabilitiesByRef.Count > 0) ||
                    (snap.ItemDurabilitiesBySlotAndName != null && snap.ItemDurabilitiesBySlotAndName.Count > 0))
                {
                    List<ItemDrop.ItemData> items = inv.GetAllItems();
                    if (items != null)
                    {
                        for (int i = 0; i < items.Count; i++)
                        {
                            ItemDrop.ItemData item = items[i];
                            if (item == null)
                            {
                                continue;
                            }

                            if (snap.ItemDurabilitiesByRef != null &&
                                snap.ItemDurabilitiesByRef.TryGetValue(item, out float origDurability))
                            {
                                item.m_durability = origDurability;
                            }
                            else if (snap.ItemDurabilitiesBySlotAndName != null &&
                                     snap.ItemDurabilitiesBySlotAndName.TryGetValue(BuildItemFallbackKey(item), out float fallbackDurability))
                            {
                                item.m_durability = fallbackDurability;
                            }
                        }
                    }
                }
            }

            SeekerLoadoutService.StripTemporaryKitItems(player);
        }

        private static void RestoreFoodsFromSnapshot(Player player, PlayerSnapshot snap)
        {
            if (player == null || snap == null || snap.Foods == null)
            {
                return;
            }

            if (snap.Foods.Count == 0)
            {
                if (player.m_foods != null)
                {
                    player.m_foods.Clear();
                }

                return;
            }

            ObjectDB odb = ObjectDB.instance;
            if (odb == null)
            {
                return;
            }

            if (player.m_foods == null)
            {
                return;
            }

            player.m_foods.Clear();

            int maxSlots = Math.Max(1, Player.m_maxFoods);
            for (int i = 0; i < snap.Foods.Count && player.m_foods.Count < maxSlots; i++)
            {
                SavedFoodEntry entry = snap.Foods[i];
                if (string.IsNullOrWhiteSpace(entry.PrefabName) || entry.RemainingTime <= 0.1f)
                {
                    continue;
                }

                GameObject prefab = ResolveFoodPrefab(odb, entry.PrefabName);
                ItemDrop itemDrop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                if (itemDrop == null || itemDrop.m_itemData == null)
                {
                    continue;
                }

                ItemDrop.ItemData cloned = itemDrop.m_itemData.Clone();
                if (cloned == null)
                {
                    continue;
                }

                cloned.m_dropPrefab = prefab;
                ItemDrop.ItemData.SharedData shared = cloned.m_shared;
                float maxTime = shared != null && shared.m_foodBurnTime > 0f
                    ? shared.m_foodBurnTime
                    : Mathf.Max(entry.RemainingTime, 1f);
                float maxHealth = shared != null && shared.m_food > 0f
                    ? shared.m_food
                    : Mathf.Max(entry.Health, 0f);
                float maxStamina = shared != null && shared.m_foodStamina > 0f
                    ? shared.m_foodStamina
                    : Mathf.Max(entry.Stamina, 0f);
                float maxEitr = shared != null && shared.m_foodEitr > 0f
                    ? shared.m_foodEitr
                    : Mathf.Max(entry.Eitr, 0f);

                float clampedTime = Mathf.Clamp(entry.RemainingTime, 0f, maxTime);
                if (clampedTime <= 0.1f)
                {
                    continue;
                }

                player.m_foods.Add(new Player.Food
                {
                    m_name = shared != null && !string.IsNullOrEmpty(shared.m_name)
                        ? shared.m_name
                        : entry.PrefabName,
                    m_item = cloned,
                    m_time = clampedTime,
                    m_health = Mathf.Clamp(entry.Health, 0f, maxHealth),
                    m_stamina = Mathf.Clamp(entry.Stamina, 0f, maxStamina),
                    m_eitr = Mathf.Clamp(entry.Eitr, 0f, maxEitr)
                });
            }
        }

        private static GameObject ResolveFoodPrefab(ObjectDB odb, string prefabOrSharedName)
        {
            if (odb == null || string.IsNullOrWhiteSpace(prefabOrSharedName))
            {
                return null;
            }

            GameObject direct = odb.GetItemPrefab(prefabOrSharedName);
            if (direct != null)
            {
                return direct;
            }

            List<GameObject> items = odb.m_items;
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    GameObject go = items[i];
                    if (go == null)
                    {
                        continue;
                    }

                    ItemDrop drop = go.GetComponent<ItemDrop>();
                    if (drop?.m_itemData?.m_shared != null &&
                        string.Equals(drop.m_itemData.m_shared.m_name, prefabOrSharedName, StringComparison.Ordinal))
                    {
                        return go;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Clears in-RAM snapshot state and cancels any active warp hold on world disconnect
        /// without deleting an un-restored disk crash-recovery file.
        /// </summary>
        public static void ClearInMemorySessionOnDisconnect()
        {
            CancelWarpHold();
            _localSnapshot = null;
            _activeRecoveryCachePath = null;
        }

        public static void ClearSnapshot()
        {
            string cachedPath = _activeRecoveryCachePath;
            PlayerSnapshot prev = _localSnapshot;
            _localSnapshot = null;
            _activeRecoveryCachePath = null;

            if (!string.IsNullOrEmpty(cachedPath))
            {
                TryDeleteRecoveryCacheFile(cachedPath);
            }
            else if (prev != null)
            {
                TryDeleteRecoveryCacheFile(GetRecoveryCachePath(prev.PlayerName, prev.PlayerId));
            }

            TryDeleteRecoveryCacheFile(LegacyRecoveryCachePath);
        }

        private static string BuildItemFallbackKey(ItemDrop.ItemData item)
        {
            int slotKey = (item.m_gridPos.y << 16) | (item.m_gridPos.x & 0xFFFF);
            string sharedName = item.m_shared != null ? (item.m_shared.m_name ?? string.Empty) : string.Empty;
            return slotKey.ToString(CultureInfo.InvariantCulture) + "|" + sharedName;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.OnSpawned), new[] { typeof(bool) })]
        private static class OnSpawnedRecoveryPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Player __instance)
            {
                TryRecoverOrphanedSnapshot(__instance);
            }
        }

        [HarmonyPatch(typeof(Game), nameof(Game.Logout))]
        private static class GameLogoutRecoveryPatch
        {
            private static bool _didBypassSaveBlock;

            [HarmonyPrefix]
            private static void Prefix()
            {
                _didBypassSaveBlock = false;
                CancelWarpHold();

                Player local = Player.m_localPlayer;
                if (local != null && HasActiveSnapshot)
                {
                    RestoreAndSaveOnDisconnect(local);
                    StatNormalizationPatches.BypassSaveBlock = true;
                    _didBypassSaveBlock = true;
                }
            }

            [HarmonyFinalizer]
            private static void Finalizer()
            {
                if (_didBypassSaveBlock)
                {
                    StatNormalizationPatches.BypassSaveBlock = false;
                    _didBypassSaveBlock = false;
                }
            }
        }

        [HarmonyPatch(typeof(Game), nameof(Game.Shutdown), new[] { typeof(bool) })]
        private static class GameShutdownRecoveryPatch
        {
            private static bool _didBypassSaveBlock;

            [HarmonyPrefix]
            private static void Prefix()
            {
                _didBypassSaveBlock = false;
                CancelWarpHold();

                Player local = Player.m_localPlayer;
                if (local != null && HasActiveSnapshot)
                {
                    RestoreAndSaveOnDisconnect(local);
                    StatNormalizationPatches.BypassSaveBlock = true;
                    _didBypassSaveBlock = true;
                }
            }

            [HarmonyFinalizer]
            private static void Finalizer()
            {
                if (_didBypassSaveBlock)
                {
                    StatNormalizationPatches.BypassSaveBlock = false;
                    _didBypassSaveBlock = false;
                }
            }
        }

        private static void TryRecoverOrphanedSnapshot(Player __instance)
        {
            if (__instance == null || PropHuntState.IsInMatch || __instance != Player.m_localPlayer)
            {
                return;
            }

            long currentWorldUid = ZNet.instance != null ? ZNet.instance.GetWorldUID() : 0L;

            try
            {
                string playerCachePath = GetRecoveryCachePath(__instance.GetPlayerName(), __instance.GetPlayerID());
                string matchedPath = null;
                PlayerSnapshot recovered = null;

                if (File.Exists(playerCachePath))
                {
                    string raw = File.ReadAllText(playerCachePath);
                    if (TryDeserializeRecoverySnapshotFromJson(raw, out PlayerSnapshot parsed) &&
                        parsed.PlayerId == __instance.GetPlayerID() &&
                        (parsed.WorldUid == 0L || parsed.WorldUid == currentWorldUid))
                    {
                        recovered = parsed;
                        matchedPath = playerCachePath;
                    }
                }

                if (recovered == null && File.Exists(LegacyRecoveryCachePath))
                {
                    string raw = File.ReadAllText(LegacyRecoveryCachePath);
                    if (TryDeserializeRecoverySnapshotFromJson(raw, out PlayerSnapshot parsed) &&
                        parsed.PlayerId == __instance.GetPlayerID() &&
                        (parsed.WorldUid == 0L || parsed.WorldUid == currentWorldUid))
                    {
                        recovered = parsed;
                        matchedPath = LegacyRecoveryCachePath;
                    }
                }

                if (recovered != null)
                {
                    ForcedPvpPatches.EnsureLocalPvp(recovered.PvpEnabled);
                    RestoreFoodsFromSnapshot(__instance, recovered);

                    if (recovered.MaxHealth > 0f)
                    {
                        __instance.SetMaxHealth(recovered.MaxHealth);
                    }

                    if (recovered.Health > 0f)
                    {
                        __instance.SetHealth(Mathf.Clamp(recovered.Health, 1f, Mathf.Max(1f, __instance.GetMaxHealth())));
                    }

                    if (recovered.MaxStamina > 0f)
                    {
                        __instance.SetMaxStamina(recovered.MaxStamina, false);
                        __instance.m_stamina = Mathf.Clamp(recovered.Stamina, 0f, Mathf.Max(0f, __instance.GetMaxStamina()));
                    }

                    if (recovered.MaxEitr > 0f)
                    {
                        __instance.SetMaxEitr(recovered.MaxEitr, false);
                        __instance.m_eitr = Mathf.Clamp(recovered.Eitr, 0f, Mathf.Max(0f, __instance.GetMaxEitr()));
                    }

                    SEMan seman = __instance.GetSEMan();
                    if (seman != null)
                    {
                        seman.RemoveAllStatusEffects(true);
                    }

                    RestoreInventoryFromSnapshot(__instance, recovered);
                    __instance.UpdateEquipmentStatusEffects();

                    WarpPlayerImmediate(__instance, recovered.Position, recovered.Rotation);
                    TryDeleteRecoveryCacheFile(matchedPath);
                    Jotunn.Logger.LogInfo(
                        $"[CharacterSnapshotService] Recovered orphaned pre-match snapshot at {recovered.Position}.");
                    return;
                }
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning($"[CharacterSnapshotService] Error inspecting recovery cache: {ex.Message}");
            }

            if (__instance.transform.position.y >= PropHuntState.SkyArenaMinAltitudeY)
            {
                Vector3 safePos = Vector3.zero;
                bool foundHome = false;

                PlayerProfile profile = Game.instance != null ? Game.instance.GetPlayerProfile() : null;
                if (profile != null)
                {
                    Vector3 homePoint = profile.GetHomePoint();
                    if (homePoint.sqrMagnitude > 0.01f &&
                        homePoint.y < PropHuntState.SkyArenaMinAltitudeY &&
                        !float.IsNaN(homePoint.x) &&
                        !float.IsNaN(homePoint.y) &&
                        !float.IsNaN(homePoint.z))
                    {
                        safePos = homePoint + Vector3.up * 0.5f;
                        foundHome = true;
                    }
                }

                if (!foundHome)
                {
                    float groundY = 35f;
                    if (ZoneSystem.instance != null)
                    {
                        if (ZoneSystem.instance.GetGroundHeight(Vector3.zero, out float sampledY))
                        {
                            groundY = sampledY;
                        }
                        else
                        {
                            groundY = ZoneSystem.instance.GetGroundHeight(Vector3.zero);
                        }
                    }

                    safePos = new Vector3(0f, groundY + 1.5f, 0f);
                }

                WarpPlayerImmediate(__instance, safePos, Quaternion.identity);
                Jotunn.Logger.LogWarning(
                    $"[CharacterSnapshotService] Player spawned above Y={PropHuntState.SkyArenaMinAltitudeY} outside a match; returned safely to {safePos}.");
            }
        }

        internal static string SerializeRecoverySnapshotToJson(PlayerSnapshot snap)
        {
            if (snap == null)
            {
                return string.Empty;
            }

            string invBase64 = snap.InventoryData != null && snap.InventoryData.Length > 0
                ? Convert.ToBase64String(snap.InventoryData)
                : string.Empty;
            string escapedName = EscapeJsonString(snap.PlayerName ?? string.Empty);
            string foodsJson = SerializeFoodsToJsonArray(snap.Foods);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"worldUid\":{0},\"playerId\":{1},\"playerName\":\"{2}\",\"x\":{3:F3},\"y\":{4:F3},\"z\":{5:F3},\"qx\":{6:F5},\"qy\":{7:F5},\"qz\":{8:F5},\"qw\":{9:F5},\"hp\":{10:F2},\"maxHp\":{11:F2},\"stam\":{12:F2},\"maxStam\":{13:F2},\"eitr\":{14:F2},\"maxEitr\":{15:F2},\"pvp\":{16},\"publicRefPos\":{17},\"inventoryBase64\":\"{18}\",\"foods\":{19}}}",
                snap.WorldUid,
                snap.PlayerId,
                escapedName,
                snap.Position.x,
                snap.Position.y,
                snap.Position.z,
                snap.Rotation.x,
                snap.Rotation.y,
                snap.Rotation.z,
                snap.Rotation.w,
                snap.Health,
                snap.MaxHealth,
                snap.Stamina,
                snap.MaxStamina,
                snap.Eitr,
                snap.MaxEitr,
                snap.PvpEnabled ? "true" : "false",
                snap.PublicRefPosition ? "true" : "false",
                invBase64,
                foodsJson);
        }

        private static string SerializeFoodsToJsonArray(List<SavedFoodEntry> foods)
        {
            if (foods == null || foods.Count == 0)
            {
                return "[]";
            }

            var sb = new StringBuilder(foods.Count * 80);
            sb.Append('[');
            bool wroteAny = false;
            for (int i = 0; i < foods.Count; i++)
            {
                SavedFoodEntry f = foods[i];
                if (string.IsNullOrWhiteSpace(f.PrefabName) || f.RemainingTime <= 0f)
                {
                    continue;
                }

                if (wroteAny)
                {
                    sb.Append(',');
                }

                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{{\"prefab\":\"{0}\",\"time\":{1:F2},\"hp\":{2:F2},\"stam\":{3:F2},\"eitr\":{4:F2}}}",
                    EscapeJsonString(f.PrefabName),
                    f.RemainingTime,
                    f.Health,
                    f.Stamina,
                    f.Eitr);
                wroteAny = true;
            }

            sb.Append(']');
            return sb.ToString();
        }

        private static List<SavedFoodEntry> DeserializeFoodsFromJson(string json)
        {
            var result = new List<SavedFoodEntry>();
            if (string.IsNullOrWhiteSpace(json))
            {
                return result;
            }

            System.Text.RegularExpressions.Match arrayMatch = Regex.Match(
                json,
                "\"foods\"\\s*:\\s*\\[([^\\]]*)\\]",
                RegexOptions.Singleline);
            if (!arrayMatch.Success)
            {
                return result;
            }

            string inner = arrayMatch.Groups[1].Value;
            if (string.IsNullOrWhiteSpace(inner))
            {
                return result;
            }

            MatchCollection entryMatches = Regex.Matches(inner, "\\{[^\\}]*\\}");
            for (int i = 0; i < entryMatches.Count; i++)
            {
                string obj = entryMatches[i].Value;
                if (!TryExtractJsonString(obj, "prefab", out string rawPrefab) ||
                    string.IsNullOrWhiteSpace(rawPrefab))
                {
                    continue;
                }

                TryExtractJsonFloat(obj, "time", out float time);
                if (time <= 0f)
                {
                    continue;
                }

                TryExtractJsonFloat(obj, "hp", out float hp);
                TryExtractJsonFloat(obj, "stam", out float stam);
                TryExtractJsonFloat(obj, "eitr", out float eitr);

                result.Add(new SavedFoodEntry
                {
                    PrefabName = UnescapeJsonString(rawPrefab),
                    RemainingTime = time,
                    Health = Math.Max(0f, hp),
                    Stamina = Math.Max(0f, stam),
                    Eitr = Math.Max(0f, eitr)
                });
            }

            return result;
        }

        internal static bool TryDeserializeRecoverySnapshotFromJson(string json, out PlayerSnapshot snap)
        {
            snap = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            if (!TryExtractJsonLong(json, "playerId", out long playerId) ||
                !TryExtractJsonFloat(json, "x", out float x) ||
                !TryExtractJsonFloat(json, "y", out float y) ||
                !TryExtractJsonFloat(json, "z", out float z))
            {
                return false;
            }

            TryExtractJsonLong(json, "worldUid", out long worldUid);
            TryExtractJsonString(json, "playerName", out string rawName);
            TryExtractJsonFloat(json, "qx", out float qx);
            TryExtractJsonFloat(json, "qy", out float qy);
            TryExtractJsonFloat(json, "qz", out float qz);
            if (!TryExtractJsonFloat(json, "qw", out float qw))
            {
                qw = 1f;
            }

            Quaternion rot = new Quaternion(qx, qy, qz, qw);
            if (rot.x == 0f && rot.y == 0f && rot.z == 0f && rot.w == 0f)
            {
                rot = Quaternion.identity;
            }

            TryExtractJsonFloat(json, "hp", out float hp);
            TryExtractJsonFloat(json, "maxHp", out float maxHp);
            TryExtractJsonFloat(json, "stam", out float stam);
            TryExtractJsonFloat(json, "maxStam", out float maxStam);
            TryExtractJsonFloat(json, "eitr", out float eitr);
            TryExtractJsonFloat(json, "maxEitr", out float maxEitr);
            TryExtractJsonBool(json, "pvp", out bool pvp);
            TryExtractJsonBool(json, "publicRefPos", out bool publicRefPos);

            byte[] inventoryData = null;
            if (TryExtractJsonString(json, "inventoryBase64", out string invBase64) &&
                !string.IsNullOrEmpty(invBase64))
            {
                try
                {
                    inventoryData = Convert.FromBase64String(invBase64);
                }
                catch (FormatException)
                {
                    inventoryData = null;
                }
            }

            snap = new PlayerSnapshot
            {
                WorldUid = worldUid,
                PlayerId = playerId,
                PlayerName = UnescapeJsonString(rawName ?? string.Empty),
                Position = new Vector3(x, y, z),
                Rotation = rot,
                Health = hp,
                MaxHealth = maxHp,
                Stamina = stam,
                MaxStamina = maxStam,
                Eitr = eitr,
                MaxEitr = maxEitr,
                PvpEnabled = pvp,
                PublicRefPosition = publicRefPos,
                InventoryData = inventoryData,
                Foods = DeserializeFoodsFromJson(json)
            };

            return true;
        }

        private static string EscapeJsonString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\r", " ")
                .Replace("\n", " ");
        }

        private static string UnescapeJsonString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value
                .Replace("\\\"", "\"")
                .Replace("\\\\", "\\");
        }

        private static void TryWriteRecoveryCache(PlayerSnapshot snap)
        {
            try
            {
                string path = GetRecoveryCachePath(snap.PlayerName, snap.PlayerId);
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = SerializeRecoverySnapshotToJson(snap);
                string tmpPath = path + ".tmp";
                File.WriteAllText(tmpPath, json);

                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                File.Move(tmpPath, path);
                _activeRecoveryCachePath = path;
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning($"[CharacterSnapshotService] Unable to write snapshot recovery cache: {ex.Message}");
            }
        }

        private static bool TryExtractJsonString(string json, string key, out string value)
        {
            value = string.Empty;
            System.Text.RegularExpressions.Match m = Regex.Match(json, $"\"{key}\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            if (!m.Success)
            {
                return false;
            }

            value = m.Groups[1].Value;
            return true;
        }

        private static bool TryExtractJsonLong(string json, string key, out long value)
        {
            value = 0L;
            System.Text.RegularExpressions.Match m = Regex.Match(json, $"\"{key}\"\\s*:\\s*(-?\\d+)");
            return m.Success && long.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryExtractJsonFloat(string json, string key, out float value)
        {
            value = 0f;
            System.Text.RegularExpressions.Match m = Regex.Match(json, $"\"{key}\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?(?:[eE][+-]?\\d+)?)");
            return m.Success &&
                   float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                   !float.IsNaN(value) &&
                   !float.IsInfinity(value);
        }

        private static bool TryExtractJsonBool(string json, string key, out bool value)
        {
            value = false;
            System.Text.RegularExpressions.Match m = Regex.Match(json, $"\"{key}\"\\s*:\\s*(true|false)", RegexOptions.IgnoreCase);
            return m.Success && bool.TryParse(m.Groups[1].Value, out value);
        }

        private static void TryDeleteRecoveryCacheFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }

                string tmpPath = !string.IsNullOrEmpty(path) ? path + ".tmp" : null;
                if (!string.IsNullOrEmpty(tmpPath) && File.Exists(tmpPath))
                {
                    File.Delete(tmpPath);
                }
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning($"[CharacterSnapshotService] Unable to remove snapshot recovery cache: {ex.Message}");
            }
        }
    }
}
