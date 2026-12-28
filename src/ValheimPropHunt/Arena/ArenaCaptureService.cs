using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Arena
{
    /// <summary>
    /// Captures a nearby player-built base from live world ZDOs and serializes it into a
    /// self-contained, sky-safe Prop Hunt arena blueprint under CustomArenasDirectory.
    /// </summary>
    public static class ArenaCaptureService
    {
        private const float DefaultCaptureRadius = 28f;
        private const float MinCaptureRadius = 10f;
        private const float MaxCaptureRadius = 55f;
        private const float VerticalBelowLimit = 12f;
        private const float VerticalAboveLimit = 28f;

        private struct CapturedZdoEntry
        {
            public string PrefabName;
            public string Category;
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 Scale;
            public bool IsFloorLike;
        }

        public static bool TryCaptureNearbyBase(
            Vector3 worldCenter,
            float radius,
            string requestedName,
            string creatorName,
            out string savedArenaName,
            out string savedFilePath,
            out int capturedPieceCount,
            out string statusMessage)
        {
            savedArenaName = string.Empty;
            savedFilePath = string.Empty;
            capturedPieceCount = 0;
            statusMessage = string.Empty;

            if (ZDOMan.instance == null || ZNetScene.instance == null)
            {
                statusMessage = "Cannot capture base: world ZDO manager or ZNetScene is not ready.";
                return false;
            }

            if (worldCenter.y >= PropHuntState.SkyArenaMinAltitudeY)
            {
                statusMessage = "Cannot capture while inside a Sky Arena. Return to the main world first.";
                return false;
            }

            float effectiveRadius = radius <= 0f
                ? DefaultCaptureRadius
                : Mathf.Clamp(radius, MinCaptureRadius, MaxCaptureRadius);
            float radiusSq = effectiveRadius * effectiveRadius;
            float minY = worldCenter.y - VerticalBelowLimit;
            float maxY = worldCenter.y + VerticalAboveLimit;

            var captured = new List<CapturedZdoEntry>();
            var prefabAllowanceCache = new Dictionary<int, bool>();
            var prefabCategoryCache = new Dictionary<int, string>();

            foreach (ZDO zdo in ZDOMan.instance.m_objectsByID.Values)
            {
                if (zdo == null || !zdo.IsValid())
                {
                    continue;
                }

                Vector3 pos = zdo.GetPosition();
                if (pos.y < minY || pos.y > maxY)
                {
                    continue;
                }

                float dx = pos.x - worldCenter.x;
                float dz = pos.z - worldCenter.z;
                if ((dx * dx + dz * dz) > radiusSq)
                {
                    continue;
                }

                // Never capture active Prop Hunt arena pieces or players.
                if (zdo.GetInt(PropHuntState.HashArenaTag, 0) != 0 ||
                    zdo.GetInt(PropHuntState.HashRole, 0) != 0)
                {
                    continue;
                }

                int prefabHash = zdo.GetPrefab();
                if (prefabHash == 0)
                {
                    continue;
                }

                GameObject prefab = ZNetScene.instance.GetPrefab(prefabHash);
                if (prefab == null || string.IsNullOrWhiteSpace(prefab.name))
                {
                    continue;
                }

                if (!prefabAllowanceCache.TryGetValue(prefabHash, out bool allowed))
                {
                    allowed = IsCapturablePrefab(prefab, out string resolvedCategory);
                    prefabAllowanceCache[prefabHash] = allowed;
                    if (allowed)
                    {
                        prefabCategoryCache[prefabHash] = resolvedCategory;
                    }
                }

                if (!allowed)
                {
                    continue;
                }

                Vector3 scale = ReadZdoScale(zdo);
                string prefabName = prefab.name.Trim();
                captured.Add(new CapturedZdoEntry
                {
                    PrefabName = prefabName,
                    Category = prefabCategoryCache[prefabHash],
                    Position = pos,
                    Rotation = zdo.GetRotation(),
                    Scale = scale,
                    IsFloorLike = BlueprintParser.IsFloorLikePrefab(prefabName)
                });
            }

            if (captured.Count == 0)
            {
                statusMessage = $"No capturable build pieces or props found within {effectiveRadius:F0}m.";
                return false;
            }

            float baseY = ResolveBaseAnchorY(captured, worldCenter.y);
            var relativePieces = new List<BlueprintPiece>(captured.Count);

            for (int i = 0; i < captured.Count; i++)
            {
                CapturedZdoEntry entry = captured[i];
                relativePieces.Add(new BlueprintPiece
                {
                    Prefab = entry.PrefabName,
                    Category = entry.Category,
                    Position = new BlueprintVector3(
                        entry.Position.x - worldCenter.x,
                        entry.Position.y - baseY,
                        entry.Position.z - worldCenter.z),
                    Rotation = new BlueprintQuaternion(
                        entry.Rotation.x,
                        entry.Rotation.y,
                        entry.Rotation.z,
                        entry.Rotation.w),
                    Scale = new BlueprintVector3(entry.Scale.x, entry.Scale.y, entry.Scale.z),
                    Chance = 1f,
                    ColumnCount = 15
                });
            }

            savedArenaName = BlueprintParser.SanitizeArenaName(requestedName);
            BlueprintDefinition definition = BlueprintParser.BuildCapturedArenaDefinition(
                savedArenaName,
                creatorName,
                relativePieces);
            string serialized = BlueprintParser.Serialize(definition);

            try
            {
                string directory = SkyArenaManager.CustomArenasDirectory;
                Directory.CreateDirectory(directory);
                savedFilePath = Path.Combine(directory, savedArenaName + ".blueprint");
                File.WriteAllText(savedFilePath, serialized, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                SkyArenaManager.InvalidateCustomBlueprintCache(savedArenaName);
            }
            catch (Exception ex)
            {
                statusMessage = $"Failed to save captured arena '{savedArenaName}': {ex.Message}";
                Jotunn.Logger.LogError($"[ArenaCaptureService] {statusMessage}");
                return false;
            }

            capturedPieceCount = relativePieces.Count;
            statusMessage =
                $"Captured '{savedArenaName}' ({capturedPieceCount} pieces, {definition.Pieces.Count} total with enclosure) at radius {effectiveRadius:F0}m.";
            Jotunn.Logger.LogInfo($"[ArenaCaptureService] {statusMessage} -> {savedFilePath}");
            return true;
        }

        private static bool IsCapturablePrefab(GameObject prefab, out string category)
        {
            category = "Captured";
            if (prefab == null)
            {
                return false;
            }

            // Explicitly exclude living entities, portals, loot, terrain, dungeons, ships, and spawners.
            if (HasExcludedComponent(prefab))
            {
                return false;
            }

            string prefabName = prefab.name.Trim();
            Piece piece = prefab.GetComponent<Piece>();
            if (piece != null)
            {
                category = piece.m_category.ToString();
                return true;
            }

            if (PropCatalog.ByPrefabName.ContainsKey(prefabName))
            {
                category = "Furniture";
                return true;
            }

            if (PropCatalog.AllowedStructuralPrefabs.Contains(prefabName))
            {
                category = "Building";
                return true;
            }

            return false;
        }

        private static bool HasExcludedComponent(GameObject prefab)
        {
            return prefab.GetComponentInChildren<Player>(true) != null ||
                   prefab.GetComponentInChildren<Character>(true) != null ||
                   prefab.GetComponentInChildren<BaseAI>(true) != null ||
                   prefab.GetComponentInChildren<TeleportWorld>(true) != null ||
                   prefab.GetComponentInChildren<TombStone>(true) != null ||
                   prefab.GetComponentInChildren<ItemDrop>(true) != null ||
                   prefab.GetComponentInChildren<Ragdoll>(true) != null ||
                   prefab.GetComponentInChildren<LocationProxy>(true) != null ||
                   prefab.GetComponentInChildren<DungeonGenerator>(true) != null ||
                   prefab.GetComponentInChildren<TerrainComp>(true) != null ||
                   prefab.GetComponentInChildren<TerrainModifier>(true) != null ||
                   prefab.GetComponentInChildren<Ship>(true) != null ||
                   prefab.GetComponentInChildren<CreatureSpawner>(true) != null ||
                   prefab.GetComponentInChildren<SpawnArea>(true) != null;
        }

        private static Vector3 ReadZdoScale(ZDO zdo)
        {
            Vector3 vecScale = zdo.GetVec3(ZDOVars.s_scaleHash, Vector3.zero);
            if (vecScale.sqrMagnitude > 0.0001f)
            {
                return new Vector3(
                    Mathf.Clamp(vecScale.x, 0.1f, 10f),
                    Mathf.Clamp(vecScale.y, 0.1f, 10f),
                    Mathf.Clamp(vecScale.z, 0.1f, 10f));
            }

            float scalar = zdo.GetFloat(ZDOVars.s_scaleScalarHash, 1f);
            if (!float.IsNaN(scalar) && !float.IsInfinity(scalar) && scalar > 0.01f && Mathf.Abs(scalar - 1f) > 0.001f)
            {
                float clamped = Mathf.Clamp(scalar, 0.1f, 10f);
                return new Vector3(clamped, clamped, clamped);
            }

            return Vector3.one;
        }

        private static float ResolveBaseAnchorY(List<CapturedZdoEntry> entries, float worldCenterY)
        {
            float minAnchorY = worldCenterY - 4f;
            float maxAnchorY = worldCenterY + 0.5f;

            bool foundFloor = false;
            float lowestFloorY = float.MaxValue;
            bool foundAny = false;
            float lowestAnyY = float.MaxValue;

            for (int i = 0; i < entries.Count; i++)
            {
                float y = entries[i].Position.y;
                if (y < minAnchorY || y > maxAnchorY)
                {
                    continue;
                }

                if (entries[i].IsFloorLike)
                {
                    if (!foundFloor || y < lowestFloorY)
                    {
                        lowestFloorY = y;
                        foundFloor = true;
                    }
                }

                if (!foundAny || y < lowestAnyY)
                {
                    lowestAnyY = y;
                    foundAny = true;
                }
            }

            float resolved = foundFloor ? lowestFloorY : (foundAny ? lowestAnyY : worldCenterY);
            return Mathf.Clamp(resolved, minAnchorY, maxAnchorY);
        }
    }
}
