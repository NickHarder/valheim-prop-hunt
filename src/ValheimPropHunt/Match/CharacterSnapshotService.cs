using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
        }

        private static PlayerSnapshot _localSnapshot;
        private static Coroutine _warpHoldCoroutine;
        private static bool _suppressWarpHold;

        public static bool HasActiveSnapshot => _localSnapshot != null;
        public static bool HasSavedInventory => _localSnapshot != null && _localSnapshot.InventoryData != null && _localSnapshot.InventoryData.Length > 0;

        private static string RecoveryCachePath =>
            Path.Combine(BepInEx.Paths.CachePath, "ValheimPropHunt_snapshot.json");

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

            _localSnapshot = snap;
            TryWriteRecoveryCache(_localSnapshot);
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
            if (player.m_body != null && !player.m_body.isKinematic)
            {
                player.m_body.linearVelocity = Vector3.zero;
            }

            player.transform.SetPositionAndRotation(pos, rot);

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
            const float maxHoldSec = 3.5f;
            int floorMask = ~((1 << 9) | (1 << 26));
            bool isSkyTarget = pos.y >= PropHuntState.SkyArenaMinAltitudeY;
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
                        ZoneSystem.instance.PokeLocalZone(ZoneSystem.GetZone(pos));
                    }

                    bool areaReady = ZNetScene.instance == null || ZNetScene.instance.IsAreaReady(pos);
                    bool floorReady;
                    if (isSkyTarget)
                    {
                        floorReady = Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, 4f, floorMask);
                    }
                    else
                    {
                        floorReady = ZoneSystem.instance == null ||
                                     ZoneSystem.instance.IsZoneLoaded(ZoneSystem.GetZone(pos));
                    }

                    if (areaReady && floorReady)
                    {
                        player.m_maxAirAltitude = pos.y;
                        if (player.m_body != null && !player.m_body.isKinematic)
                        {
                            player.m_body.linearVelocity = Vector3.zero;
                        }

                        yield break;
                    }

                    player.transform.position = pos;
                    player.m_maxAirAltitude = pos.y;
                    if (player.m_body != null && !player.m_body.isKinematic)
                    {
                        player.m_body.linearVelocity = Vector3.zero;
                    }

                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            finally
            {
                _warpHoldCoroutine = null;
            }
        }

        public static void RestoreLocalSnapshot(Player player)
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

            RestoreInventoryFromSnapshot(player, snap);

            SEMan seman = player.GetSEMan();
            if (seman != null)
            {
                seman.RemoveAllStatusEffects(true);
                if (snap.StatusEffects != null)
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
            }

            WarpPlayerImmediate(player, snap.Position, snap.Rotation);
            ClearSnapshot();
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

        public static void ClearSnapshot()
        {
            _localSnapshot = null;
            TryDeleteRecoveryCache();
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
                    _suppressWarpHold = true;
                    try
                    {
                        DisguiseVisualController.ClearAllDisguises();
                        PropColliderController.RestoreAllColliders();
                        SpectatorDeathPatches.ExitAllSpectators();
                        PropOrbitCameraPatches.ResetOrbit();
                        PropOrbitCameraPatches.ReleaseAllBodyLocks();
                        HoverSpoofPatches.ClearAllSpoofProxies();

                        RestoreLocalSnapshot(local);
                        ForcedPvpPatches.ResetPvpLock();
                    }
                    finally
                    {
                        _suppressWarpHold = false;
                    }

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
                if (File.Exists(RecoveryCachePath))
                {
                    string raw = File.ReadAllText(RecoveryCachePath);
                    if (TryParseRecoveryCache(raw, out PlayerSnapshot recovered) &&
                        recovered.PlayerId == __instance.GetPlayerID() &&
                        (recovered.WorldUid == 0L || recovered.WorldUid == currentWorldUid))
                    {
                        ForcedPvpPatches.EnsureLocalPvp(recovered.PvpEnabled);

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

                        RestoreInventoryFromSnapshot(__instance, recovered);

                        WarpPlayerImmediate(__instance, recovered.Position, recovered.Rotation);
                        TryDeleteRecoveryCache();
                        Jotunn.Logger.LogInfo(
                            $"[CharacterSnapshotService] Recovered orphaned pre-match snapshot at {recovered.Position}.");
                        return;
                    }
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

        private static void TryWriteRecoveryCache(PlayerSnapshot snap)
        {
            try
            {
                string dir = Path.GetDirectoryName(RecoveryCachePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string invBase64 = snap.InventoryData != null && snap.InventoryData.Length > 0
                    ? Convert.ToBase64String(snap.InventoryData)
                    : string.Empty;

                string json = string.Format(
                    CultureInfo.InvariantCulture,
                    "{{\"worldUid\":{0},\"playerId\":{1},\"x\":{2:F3},\"y\":{3:F3},\"z\":{4:F3},\"qx\":{5:F5},\"qy\":{6:F5},\"qz\":{7:F5},\"qw\":{8:F5},\"hp\":{9:F2},\"maxHp\":{10:F2},\"stam\":{11:F2},\"maxStam\":{12:F2},\"eitr\":{13:F2},\"maxEitr\":{14:F2},\"pvp\":{15},\"inventoryBase64\":\"{16}\"}}",
                    snap.WorldUid,
                    snap.PlayerId,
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
                    invBase64);

                File.WriteAllText(RecoveryCachePath, json);
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning($"[CharacterSnapshotService] Unable to write snapshot recovery cache: {ex.Message}");
            }
        }

        private static bool TryParseRecoveryCache(string json, out PlayerSnapshot snap)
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
                Position = new Vector3(x, y, z),
                Rotation = rot,
                Health = hp,
                MaxHealth = maxHp,
                Stamina = stam,
                MaxStamina = maxStam,
                Eitr = eitr,
                MaxEitr = maxEitr,
                PvpEnabled = pvp,
                InventoryData = inventoryData
            };

            return true;
        }

        private static bool TryExtractJsonString(string json, string key, out string value)
        {
            value = string.Empty;
            System.Text.RegularExpressions.Match m = Regex.Match(json, $"\"{key}\"\\s*:\\s*\"([^\"]*)\"");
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

        private static void TryDeleteRecoveryCache()
        {
            try
            {
                if (File.Exists(RecoveryCachePath))
                {
                    File.Delete(RecoveryCachePath);
                }
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning($"[CharacterSnapshotService] Unable to remove snapshot recovery cache: {ex.Message}");
            }
        }
    }
}
