using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.Rendering;
using ValheimPropHunt.Audio;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;

namespace ValheimPropHunt.Arena
{
    public static class SkyArenaManager
    {
        public const string DefaultArenaName = "TavernCourtyard";
        private const string EmbeddedPrefix = "ValheimPropHunt.Arena.DefaultArenas.";
        private const float ArenaCleanupRadius = 120f;
        private const float OutOfBoundsRadius = 85f;
        private const float OutOfBoundsDropY = 10f;
        private const int DefaultBuildPiecesPerFrame = 96;
        private const int OdinStormBeaconCount = 16;
        private const float OdinStormPillarHeight = 14f;
        private const float OdinStormPillarDiameter = 0.28f;
        private const float OdinStormPulseIntervalSeconds = 2.4f;
        private const string OdinStormPrimaryVfxPrefab = "vfx_odin_despawn";
        private const string OdinStormFallbackVfxPrefab = "fx_Lightning";

        public sealed class ArenaBuildResult
        {
            public bool Success;
            public Vector3 Origin;
            public Vector3 HiderSpawn;
            public Vector3 SeekerSpawn;
            public BlueprintDefinition Definition;
            public int SpawnedCount;
        }

        private sealed class CachedFileBlueprint
        {
            public DateTime LastWriteUtc;
            public BlueprintDefinition Definition;
        }

        private static readonly string[] BuiltInArenaNames =
        {
            "TavernCourtyard",
            "BlackForestOutpost",
            "VikingMeadhall",
            "MountainKeep",
            "DvergrDockyard",
            "AshlandsCitadel",
            "MistlandsLibrary",
            "SunkenCryptCourtyard"
        };

        private static readonly string[] PreferredDecoyPrefabs =
        {
            "piece_chest_barrel",
            "piece_chair",
            "piece_chair02",
            "piece_chest_wood",
            "piece_chest_private",
            "piece_workbench_ext1",
            "piece_beehive",
            "Rock_3",
            "piece_chest",
            "piece_table_round",
            "piece_bench01",
            "piece_logbench01",
            "wood_stack",
            "stone_pile",
            "fermenter"
        };

        private static readonly List<ZDOID> ActiveDecoyZdoIds = new List<ZDOID>();
        private static readonly List<ZDOID> ActiveMimicZdoIds = new List<ZDOID>();
        private static readonly List<ZDOID> ActiveServerArenaZdoIds = new List<ZDOID>();
        private static readonly List<ZDO> PinnedArenaZdos = new List<ZDO>();
        private static readonly HashSet<ZDO> PinnedArenaZdoSet = new HashSet<ZDO>();
        private static readonly List<Rigidbody> SharedRigidbodies = new List<Rigidbody>(8);
        private static readonly List<CinderSpawner> SharedCinderSpawners = new List<CinderSpawner>(4);
        private static readonly Dictionary<string, BlueprintDefinition> EmbeddedBlueprintCache =
            new Dictionary<string, BlueprintDefinition>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, CachedFileBlueprint> CustomBlueprintCache =
            new Dictionary<string, CachedFileBlueprint>(StringComparer.OrdinalIgnoreCase);

        private static int _nextArenaInstanceId = 1;
        private static int _activeArenaInstanceId;
        private static int _arrivedArenaRound = -1;
        private static bool _forceDaylightOverride;
        private static bool _savedEnvState;
        private static string _prevDebugEnv = string.Empty;
        private static bool _prevDebugTimeOfDay;
        private static float _prevDebugTime;

        private static GameObject _stormRingRoot;
        private static readonly GameObject[] StormRingBeacons = new GameObject[OdinStormBeaconCount];
        private static Material _stormPillarMaterial;
        private static float _nextStormPulseTime;
        private static int _stormPulseIndex;

        public static int ActiveArenaInstanceId => _activeArenaInstanceId;

        public static string CustomArenasDirectory =>
            Path.Combine(BepInEx.Paths.ConfigPath, "ValheimPropHunt", "Arenas");

        public static void InvalidateCustomBlueprintCache(string arenaName = null)
        {
            if (string.IsNullOrWhiteSpace(arenaName))
            {
                CustomBlueprintCache.Clear();
                return;
            }

            string trimmed = arenaName.Trim();
            string normalizedKey = MatchSessionEngine.NormalizeArenaKey(trimmed);
            var keysToRemove = new List<string>();

            foreach (string pathKey in CustomBlueprintCache.Keys)
            {
                string fileStem = Path.GetFileNameWithoutExtension(pathKey);
                if (string.Equals(pathKey, trimmed, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(fileStem, trimmed, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(normalizedKey) &&
                     string.Equals(MatchSessionEngine.NormalizeArenaKey(fileStem), normalizedKey, StringComparison.Ordinal)))
                {
                    keysToRemove.Add(pathKey);
                }
            }

            for (int i = 0; i < keysToRemove.Count; i++)
            {
                CustomBlueprintCache.Remove(keysToRemove[i]);
            }
        }

        public static List<string> GetAvailableArenas()
        {
            var arenas = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < BuiltInArenaNames.Length; i++)
            {
                if (seen.Add(BuiltInArenaNames[i]))
                {
                    arenas.Add(BuiltInArenaNames[i]);
                }
            }

            try
            {
                Assembly asm = typeof(SkyArenaManager).Assembly;
                string[] resources = asm.GetManifestResourceNames();
                for (int i = 0; i < resources.Length; i++)
                {
                    string res = resources[i];
                    if (res.StartsWith(EmbeddedPrefix, StringComparison.OrdinalIgnoreCase) &&
                        res.EndsWith(".blueprint", StringComparison.OrdinalIgnoreCase))
                    {
                        string name = res.Substring(
                            EmbeddedPrefix.Length,
                            res.Length - EmbeddedPrefix.Length - ".blueprint".Length);
                        if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
                        {
                            arenas.Add(name);
                        }
                    }
                }

                if (Directory.Exists(CustomArenasDirectory))
                {
                    string[] files = Directory.GetFiles(CustomArenasDirectory, "*.blueprint", SearchOption.TopDirectoryOnly);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < files.Length; i++)
                    {
                        string name = Path.GetFileNameWithoutExtension(files[i]);
                        if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
                        {
                            arenas.Add(name);
                        }
                    }
                }

                List<string> pluginFiles = EnumeratePluginArenaBlueprintFiles();
                for (int i = 0; i < pluginFiles.Count; i++)
                {
                    string name = Path.GetFileNameWithoutExtension(pluginFiles[i]);
                    if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
                    {
                        arenas.Add(name);
                    }
                }
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning($"[SkyArenaManager] Error enumerating arenas: {ex.Message}");
            }

            return arenas;
        }

        public static Vector3 GetConfiguredArenaOrigin()
        {
            float x = PropHuntConfig.ArenaCenterX != null ? PropHuntConfig.ArenaCenterX.Value : 4096f;
            float y = PropHuntConfig.ArenaAltitudeY != null ? Mathf.Max(5500f, PropHuntConfig.ArenaAltitudeY.Value) : 5600f;
            float z = PropHuntConfig.ArenaCenterZ != null ? PropHuntConfig.ArenaCenterZ.Value : 4096f;
            return new Vector3(x, y, z);
        }

        public static void PokeArenaZones(Vector3 origin)
        {
            if (ZoneSystem.instance == null)
            {
                return;
            }

            Vector2s centerZone = ZoneSystem.GetZone(origin);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    var zone = new Vector2s((short)(centerZone.x + dx), (short)(centerZone.y + dz));
                    ZoneSystem.instance.PokeLocalZone(zone);
                }
            }
        }

        public static bool IsArenaAreaReady(Vector3 origin)
        {
            if (ZNetScene.instance != null && !ZNetScene.instance.IsAreaReady(origin))
            {
                return false;
            }

            if (ZoneSystem.instance != null)
            {
                Vector2s centerZone = ZoneSystem.GetZone(origin);
                return ZoneSystem.instance.IsZoneLoaded(centerZone);
            }

            return true;
        }

        public static bool BuildArenaServer(
            string arenaName,
            out Vector3 origin,
            out Vector3 hiderSpawn,
            out Vector3 seekerSpawn)
        {
            return BuildArenaServer(arenaName, out origin, out hiderSpawn, out seekerSpawn, out _);
        }

        public static bool BuildArenaServer(
            string arenaName,
            out Vector3 origin,
            out Vector3 hiderSpawn,
            out Vector3 seekerSpawn,
            out BlueprintDefinition builtDefinition)
        {
            origin = GetConfiguredArenaOrigin();
            hiderSpawn = origin + new Vector3(6f, 0.5f, -2f);
            seekerSpawn = origin + new Vector3(-7f, 0.5f, 0f);
            builtDefinition = null;

            if (!PrepareArenaBuild(arenaName, origin, out BlueprintDefinition definition, out List<BlueprintPiece> pieces))
            {
                return false;
            }

            int spawnedCount = 0;
            for (int i = 0; i < pieces.Count; i++)
            {
                if (SpawnSingleArenaPiece(pieces[i], origin, _activeArenaInstanceId))
                {
                    spawnedCount++;
                }
            }

            FinalizeArenaBuild(arenaName, definition, origin, spawnedCount, ref hiderSpawn, ref seekerSpawn);
            builtDefinition = definition;
            return spawnedCount > 0;
        }

        public static IEnumerator BuildArenaServerRoutine(
            string arenaName,
            ArenaBuildResult result,
            int piecesPerFrame = DefaultBuildPiecesPerFrame)
        {
            if (result == null)
            {
                yield break;
            }

            Vector3 origin = GetConfiguredArenaOrigin();
            Vector3 hiderSpawn = origin + new Vector3(6f, 0.5f, -2f);
            Vector3 seekerSpawn = origin + new Vector3(-7f, 0.5f, 0f);

            result.Success = false;
            result.Origin = origin;
            result.HiderSpawn = hiderSpawn;
            result.SeekerSpawn = seekerSpawn;
            result.Definition = null;
            result.SpawnedCount = 0;

            if (!PrepareArenaBuild(arenaName, origin, out BlueprintDefinition definition, out List<BlueprintPiece> pieces))
            {
                yield break;
            }

            int batchSize = Math.Max(1, piecesPerFrame);
            int spawnedCount = 0;

            for (int i = 0; i < pieces.Count; i++)
            {
                if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null)
                {
                    yield break;
                }

                if (SpawnSingleArenaPiece(pieces[i], origin, _activeArenaInstanceId))
                {
                    spawnedCount++;
                }

                if (((i + 1) % batchSize) == 0 && (i + 1) < pieces.Count)
                {
                    yield return null;
                }
            }

            FinalizeArenaBuild(arenaName, definition, origin, spawnedCount, ref hiderSpawn, ref seekerSpawn);

            result.Origin = origin;
            result.HiderSpawn = hiderSpawn;
            result.SeekerSpawn = seekerSpawn;
            result.Definition = definition;
            result.SpawnedCount = spawnedCount;
            result.Success = spawnedCount > 0;
        }

        private static bool PrepareArenaBuild(
            string arenaName,
            Vector3 origin,
            out BlueprintDefinition definition,
            out List<BlueprintPiece> pieces)
        {
            definition = null;
            pieces = null;

            if (ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return false;
            }

            if (ZNetScene.instance == null)
            {
                Jotunn.Logger.LogError("[SkyArenaManager] ZNetScene.instance is null; cannot build arena.");
                return false;
            }

            CleanupCurrentArena(origin);
            PokeArenaZones(origin);

            definition = LoadBlueprint(arenaName);
            if (definition == null)
            {
                Jotunn.Logger.LogError($"[SkyArenaManager] Failed to load blueprint '{arenaName ?? DefaultArenaName}'.");
                return false;
            }

            _activeArenaInstanceId = ++_nextArenaInstanceId;
            if (_activeArenaInstanceId == 0)
            {
                _activeArenaInstanceId = ++_nextArenaInstanceId;
            }

            int seed = Environment.TickCount ^ (_activeArenaInstanceId * 397);
            pieces = BlueprintParser.ResolvePieces(definition, new System.Random(seed));
            return true;
        }

        private static bool SpawnSingleArenaPiece(BlueprintPiece piece, Vector3 origin, int arenaInstanceId)
        {
            GameObject prefab = ZNetScene.instance.GetPrefab(piece.Prefab);
            if (prefab == null)
            {
                Jotunn.Logger.LogWarning($"[SkyArenaManager] Prefab '{piece.Prefab}' missing in ZNetScene; skipping.");
                return false;
            }

            Vector3 worldPos = origin + new Vector3(piece.Position.X, piece.Position.Y, piece.Position.Z);
            Quaternion worldRot = new Quaternion(piece.Rotation.X, piece.Rotation.Y, piece.Rotation.Z, piece.Rotation.W);
            if (worldRot.x == 0f && worldRot.y == 0f && worldRot.z == 0f && worldRot.w == 0f)
            {
                worldRot = Quaternion.identity;
            }

            GameObject instance = InstantiateNonPersistentArenaPiece(prefab, worldPos, worldRot);
            if (instance == null)
            {
                return false;
            }

            bool hasNonUnitScale =
                Mathf.Abs(piece.Scale.X - 1f) > 0.001f ||
                Mathf.Abs(piece.Scale.Y - 1f) > 0.001f ||
                Mathf.Abs(piece.Scale.Z - 1f) > 0.001f;
            Vector3 scale = hasNonUnitScale
                ? new Vector3(piece.Scale.X, piece.Scale.Y, piece.Scale.Z)
                : Vector3.one;

            if (hasNonUnitScale)
            {
                instance.transform.localScale = scale;
            }

            ConfigureSpawnedArenaInstance(instance, arenaInstanceId, isDecoy: false, hasNonUnitScale, scale);
            return true;
        }

        private static void FinalizeArenaBuild(
            string arenaName,
            BlueprintDefinition definition,
            Vector3 origin,
            int spawnedCount,
            ref Vector3 hiderSpawn,
            ref Vector3 seekerSpawn)
        {
            if (definition.TryGetSnapPoint("HiderSpawn", out BlueprintSnapPoint hiderSnap))
            {
                hiderSpawn = origin + new Vector3(hiderSnap.Position.X, Mathf.Max(0.35f, hiderSnap.Position.Y), hiderSnap.Position.Z);
            }

            if (definition.TryGetSnapPoint("SeekerSpawn", out BlueprintSnapPoint seekerSnap))
            {
                seekerSpawn = origin + new Vector3(seekerSnap.Position.X, Mathf.Max(0.35f, seekerSnap.Position.Y), seekerSnap.Position.Z);
            }

            PropHuntState.ArenaOrigin = origin;
            PropHuntState.ActiveArenaName = !string.IsNullOrWhiteSpace(definition.Name)
                ? definition.Name
                : (string.IsNullOrWhiteSpace(arenaName) ? DefaultArenaName : arenaName.Trim());
            PropHuntState.HiderSpawnPos = hiderSpawn;
            PropHuntState.SeekerSpawnPos = seekerSpawn;

            Jotunn.Logger.LogInfo(
                $"[SkyArenaManager] Built arena '{PropHuntState.ActiveArenaName}' (tag={_activeArenaInstanceId}, pieces={spawnedCount}) at {origin}.");
        }

        public static int SpawnPracticeDecoysServer(Vector3 origin, BlueprintDefinition def, int count = 6)
        {
            ActiveDecoyZdoIds.Clear();
            PropHuntState.DecoysTotal = 0;
            PropHuntState.DecoysRemaining = 0;

            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null || count <= 0)
            {
                return 0;
            }

            List<Vector3> candidatePositions = CollectOpenFloorPositions(origin, def);
            var rng = new System.Random(Environment.TickCount ^ (_activeArenaInstanceId * 919));
            ShuffleList(candidatePositions, rng);

            List<GameObject> validPrefabs = CollectThemedPropPrefabs(def);

            if (validPrefabs.Count == 0 || candidatePositions.Count == 0)
            {
                return 0;
            }

            int target = Math.Min(count, candidatePositions.Count);
            for (int i = 0; i < target; i++)
            {
                GameObject prefab = validPrefabs[rng.Next(0, validPrefabs.Count)];
                Vector3 basePos = candidatePositions[i];
                float jitterX = (float)(rng.NextDouble() * 0.9 - 0.45);
                float jitterZ = (float)(rng.NextDouble() * 0.9 - 0.45);
                Vector3 pos = basePos + new Vector3(jitterX, 0f, jitterZ);
                Quaternion rot = Quaternion.Euler(0f, rng.Next(0, 24) * 15f, 0f);

                GameObject instance = InstantiateNonPersistentArenaPiece(prefab, pos, rot);
                if (instance == null)
                {
                    continue;
                }

                ZDO zdo = ConfigureSpawnedArenaInstance(instance, _activeArenaInstanceId, isDecoy: true, hasNonUnitScale: false, Vector3.one);
                if (zdo != null && !zdo.m_uid.IsNone())
                {
                    ActiveDecoyZdoIds.Add(zdo.m_uid);
                }
            }

            PropHuntState.DecoysTotal = ActiveDecoyZdoIds.Count;
            PropHuntState.DecoysRemaining = ActiveDecoyZdoIds.Count;
            Jotunn.Logger.LogInfo($"[SkyArenaManager] Spawned {ActiveDecoyZdoIds.Count} practice decoy prop(s).");
            return ActiveDecoyZdoIds.Count;
        }

        public static int SpawnDoppelgangerMimicsServer(Vector3 origin, BlueprintDefinition def, int count)
        {
            ActiveMimicZdoIds.Clear();

            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null || count <= 0)
            {
                return 0;
            }

            List<Vector3> candidatePositions = CollectOpenFloorPositions(origin, def, Math.Max(12, count));
            var rng = new System.Random(Environment.TickCount ^ (_activeArenaInstanceId * 1307));
            ShuffleList(candidatePositions, rng);

            List<GameObject> validPrefabs = CollectThemedPropPrefabs(def);
            if (validPrefabs.Count == 0 || candidatePositions.Count == 0)
            {
                return 0;
            }

            int target = Math.Min(count, candidatePositions.Count);
            for (int i = 0; i < target; i++)
            {
                GameObject prefab = validPrefabs[rng.Next(0, validPrefabs.Count)];
                Vector3 basePos = candidatePositions[i];
                float jitterX = (float)(rng.NextDouble() * 0.9 - 0.45);
                float jitterZ = (float)(rng.NextDouble() * 0.9 - 0.45);
                Vector3 pos = basePos + new Vector3(jitterX, 0f, jitterZ);
                Quaternion rot = Quaternion.Euler(0f, rng.Next(0, 24) * 15f, 0f);

                GameObject instance = InstantiateNonPersistentArenaPiece(prefab, pos, rot);
                if (instance == null)
                {
                    continue;
                }

                ZDO zdo = ConfigureSpawnedArenaInstance(instance, _activeArenaInstanceId, isDecoy: false, hasNonUnitScale: false, Vector3.one);
                if (zdo != null && zdo.IsValid() && !zdo.m_uid.IsNone())
                {
                    zdo.Set(PropHuntState.HashDecoyTag, PropHuntState.DecoyTagHiderClone);
                    zdo.Set(PropHuntState.HashDecoyOwner, 0L);
                    ActiveMimicZdoIds.Add(zdo.m_uid);
                }
            }

            Jotunn.Logger.LogInfo($"[SkyArenaManager] Spawned {ActiveMimicZdoIds.Count} Doppelganger mimic prop(s).");
            return ActiveMimicZdoIds.Count;
        }

        public static bool TryGetRandomMimicPosition(out Vector3 pos)
        {
            pos = Vector3.zero;
            if (ZDOMan.instance == null)
            {
                return false;
            }

            PruneInvalidMimics();
            if (ActiveMimicZdoIds.Count == 0)
            {
                return false;
            }

            int idx = UnityEngine.Random.Range(0, ActiveMimicZdoIds.Count);
            ZDO zdo = ZDOMan.instance.GetZDO(ActiveMimicZdoIds[idx]);
            if (zdo == null || !zdo.IsValid())
            {
                return false;
            }

            pos = zdo.GetPosition();
            return true;
        }

        public static bool TryDestroyDecoyServer(ZDOID zdoId, out int remaining)
        {
            remaining = ActiveDecoyZdoIds.Count;
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZDOMan.instance == null || zdoId.IsNone())
            {
                return false;
            }

            bool tracked = ActiveDecoyZdoIds.Remove(zdoId);
            ZDO zdo = ZDOMan.instance.GetZDO(zdoId);
            bool isTaggedDecoy = zdo != null && zdo.IsValid() && zdo.GetInt(PropHuntState.HashDecoyTag, 0) == PropHuntState.DecoyTagPractice;

            if (!tracked && !isTaggedDecoy)
            {
                return false;
            }

            if (zdo != null && zdo.IsValid())
            {
                if (!zdo.IsOwner())
                {
                    zdo.SetOwner(ZDOMan.GetSessionID());
                }

                zdo.Set(PropHuntState.HashDecoyTag, 0);
                zdo.Set(PropHuntState.HashArenaTag, 0);
                ZDOMan.instance.DestroyZDO(zdo);
            }

            PruneInvalidDecoys();
            remaining = ActiveDecoyZdoIds.Count;
            PropHuntState.DecoysRemaining = remaining;
            return true;
        }

        public static ZDOID SpawnHiderCloneDecoyServer(
            int prefabHash,
            Vector3 worldPos,
            float yawDegrees,
            float scaleHint,
            long ownerPlayerId)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null || prefabHash == 0)
            {
                return ZDOID.None;
            }

            GameObject prefab = ZNetScene.instance.GetPrefab(prefabHash);
            if (prefab == null)
            {
                Jotunn.Logger.LogWarning($"[SkyArenaManager] Cannot spawn Hider clone decoy: prefab hash {prefabHash} not found.");
                return ZDOID.None;
            }

            GameObject instance = InstantiateNonPersistentArenaPiece(prefab, worldPos, Quaternion.Euler(0f, yawDegrees, 0f));
            if (instance == null)
            {
                return ZDOID.None;
            }

            float clampedScale = (!float.IsNaN(scaleHint) && !float.IsInfinity(scaleHint) && scaleHint > 0.01f)
                ? Mathf.Clamp(scaleHint, 0.25f, 3f)
                : 1f;
            bool hasNonUnitScale = Mathf.Abs(clampedScale - 1f) > 0.001f;
            Vector3 scaleVec = hasNonUnitScale
                ? new Vector3(clampedScale, clampedScale, clampedScale)
                : Vector3.one;

            if (hasNonUnitScale)
            {
                instance.transform.localScale = scaleVec;
            }

            ZDO zdo = ConfigureSpawnedArenaInstance(instance, _activeArenaInstanceId, isDecoy: false, hasNonUnitScale, scaleVec);
            if (zdo == null || !zdo.IsValid() || zdo.m_uid.IsNone())
            {
                return ZDOID.None;
            }

            zdo.Set(PropHuntState.HashDecoyTag, PropHuntState.DecoyTagHiderClone);
            zdo.Set(PropHuntState.HashDecoyOwner, ownerPlayerId);
            return zdo.m_uid;
        }

        public static bool TryDestroyHiderCloneDecoyServer(ZDOID zdoId, out long ownerPlayerId)
        {
            ownerPlayerId = 0L;
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZDOMan.instance == null || zdoId.IsNone())
            {
                return false;
            }

            ZDO zdo = ZDOMan.instance.GetZDO(zdoId);
            if (zdo == null || !zdo.IsValid())
            {
                return false;
            }

            if (zdo.GetInt(PropHuntState.HashDecoyTag, 0) != PropHuntState.DecoyTagHiderClone)
            {
                return false;
            }

            ownerPlayerId = zdo.GetLong(PropHuntState.HashDecoyOwner, 0L);

            if (!zdo.IsOwner())
            {
                zdo.SetOwner(ZDOMan.GetSessionID());
            }

            zdo.Set(PropHuntState.HashDecoyTag, 0);
            zdo.Set(PropHuntState.HashDecoyOwner, 0L);
            zdo.Set(PropHuntState.HashArenaTag, 0);
            ZDOMan.instance.DestroyZDO(zdo);
            ActiveServerArenaZdoIds.Remove(zdoId);
            ActiveMimicZdoIds.Remove(zdoId);
            return true;
        }

        public static bool TryGetRandomDecoyPosition(out Vector3 pos)
        {
            pos = Vector3.zero;
            if (ZDOMan.instance == null)
            {
                return false;
            }

            PruneInvalidDecoys();
            if (ActiveDecoyZdoIds.Count == 0)
            {
                return false;
            }

            int idx = UnityEngine.Random.Range(0, ActiveDecoyZdoIds.Count);
            ZDO zdo = ZDOMan.instance.GetZDO(ActiveDecoyZdoIds[idx]);
            if (zdo == null || !zdo.IsValid())
            {
                return false;
            }

            pos = zdo.GetPosition();
            return true;
        }

        public static void CleanupCurrentArena(Vector3 center)
        {
            ActiveDecoyZdoIds.Clear();
            ActiveMimicZdoIds.Clear();
            PropHuntState.DecoysRemaining = 0;
            PropHuntState.DecoysTotal = 0;
            ClearOdinStormRingVisual();

            if (ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return;
            }

            if (ActiveServerArenaZdoIds.Count > 0)
            {
                ZdoArenaCleaner.DestroyTrackedZdos(ActiveServerArenaZdoIds);
                ActiveServerArenaZdoIds.Clear();
            }

            if (_activeArenaInstanceId != 0)
            {
                ZdoArenaCleaner.CleanupArena(_activeArenaInstanceId, center, ArenaCleanupRadius);
            }

            _activeArenaInstanceId = 0;
            PinnedArenaZdos.Clear();
            PinnedArenaZdoSet.Clear();
        }

        public static void ResetDaylightOverride()
        {
            _forceDaylightOverride = false;
            _arrivedArenaRound = -1;
            ClearOdinStormRingVisual();
            RestoreEnvManOverride();
        }

        public static void UpdateOdinStormRingVisual(bool active, Vector3 center, float radius)
        {
            if (!active ||
                radius <= 0.5f ||
                GUIManager.IsHeadless() ||
                float.IsNaN(radius) ||
                float.IsInfinity(radius) ||
                float.IsNaN(center.x) ||
                float.IsNaN(center.y) ||
                float.IsNaN(center.z))
            {
                ClearOdinStormRingVisual();
                return;
            }

            EnsureOdinStormRingVisuals();
            if (_stormRingRoot == null)
            {
                return;
            }

            float time = Time.time;
            float angleOffset = time * 0.12f;
            float pulse = 0.85f + 0.15f * Mathf.Sin(time * 3.2f);
            float baseHalfHeight = OdinStormPillarHeight * 0.5f;

            if (_stormPillarMaterial != null)
            {
                _stormPillarMaterial.color = new Color(0.18f, 0.78f, 1.00f, 0.55f + 0.25f * pulse);
            }

            for (int i = 0; i < OdinStormBeaconCount; i++)
            {
                GameObject beacon = StormRingBeacons[i];
                if (beacon == null)
                {
                    continue;
                }

                float angle = angleOffset + (i * (Mathf.PI * 2f / OdinStormBeaconCount));
                float x = center.x + Mathf.Cos(angle) * radius;
                float z = center.z + Mathf.Sin(angle) * radius;
                float y = center.y + baseHalfHeight;

                beacon.transform.position = new Vector3(x, y, z);
                float width = OdinStormPillarDiameter * (0.90f + 0.20f * Mathf.Sin(time * 4.0f + i * 0.7f));
                beacon.transform.localScale = new Vector3(width, baseHalfHeight, width);
                if (!beacon.activeSelf)
                {
                    beacon.SetActive(true);
                }
            }

            if (time >= _nextStormPulseTime && ZNetScene.instance != null)
            {
                _nextStormPulseTime = time + OdinStormPulseIntervalSeconds;
                int idx = _stormPulseIndex % OdinStormBeaconCount;
                _stormPulseIndex = (_stormPulseIndex + 1) % OdinStormBeaconCount;
                GameObject beacon = StormRingBeacons[idx];
                if (beacon != null)
                {
                    Vector3 pulsePos = new Vector3(beacon.transform.position.x, center.y + 0.35f, beacon.transform.position.z);
                    SpawnOdinStormRingVfxPulse(pulsePos);
                }
            }
        }

        public static void ClearOdinStormRingVisual()
        {
            for (int i = 0; i < StormRingBeacons.Length; i++)
            {
                if (StormRingBeacons[i] != null)
                {
                    UnityEngine.Object.Destroy(StormRingBeacons[i]);
                    StormRingBeacons[i] = null;
                }
            }

            if (_stormRingRoot != null)
            {
                UnityEngine.Object.Destroy(_stormRingRoot);
                _stormRingRoot = null;
            }

            if (_stormPillarMaterial != null)
            {
                UnityEngine.Object.Destroy(_stormPillarMaterial);
                _stormPillarMaterial = null;
            }

            _nextStormPulseTime = 0f;
            _stormPulseIndex = 0;
        }

        private static void EnsureOdinStormRingVisuals()
        {
            if (_stormRingRoot == null)
            {
                _stormRingRoot = new GameObject("PH_OdinStormRing");
            }

            if (_stormPillarMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default")
                                ?? Shader.Find("Unlit/Color")
                                ?? Shader.Find("Standard")
                                ?? Shader.Find("Hidden/Internal-Colored");
                _stormPillarMaterial = shader != null ? new Material(shader) : null;
                if (_stormPillarMaterial != null)
                {
                    _stormPillarMaterial.color = new Color(0.20f, 0.78f, 1.00f, 0.72f);
                }
            }

            for (int i = 0; i < OdinStormBeaconCount; i++)
            {
                if (StormRingBeacons[i] != null)
                {
                    continue;
                }

                GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pillar.name = $"PH_OdinStormBeacon_{i}";
                pillar.transform.SetParent(_stormRingRoot.transform, false);

                Collider col = pillar.GetComponent<Collider>();
                if (col != null)
                {
                    UnityEngine.Object.Destroy(col);
                }

                Renderer rend = pillar.GetComponent<Renderer>();
                if (rend != null)
                {
                    if (_stormPillarMaterial != null)
                    {
                        rend.sharedMaterial = _stormPillarMaterial;
                    }

                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                }

                StormRingBeacons[i] = pillar;
            }
        }

        private static void SpawnOdinStormRingVfxPulse(Vector3 position)
        {
            if (ZNetScene.instance == null)
            {
                return;
            }

            GameObject prefab = ZNetScene.instance.GetPrefab(OdinStormPrimaryVfxPrefab)
                                ?? ZNetScene.instance.GetPrefab(OdinStormFallbackVfxPrefab);
            if (prefab == null)
            {
                return;
            }

            GameObject instance = null;
            ZNetView.m_forceDisableInit = true;
            try
            {
                instance = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
            }
            finally
            {
                ZNetView.m_forceDisableInit = false;
            }

            if (instance != null)
            {
                UnityEngine.Object.Destroy(instance, 2.5f);
            }
        }

        public static void HandleArenaWarpClient(
            Vector3 targetPos,
            Quaternion targetRot,
            bool forceDaylight,
            bool returnToSnapshot)
        {
            _forceDaylightOverride = forceDaylight;
            if (!forceDaylight)
            {
                RestoreEnvManOverride();
            }

            if (returnToSnapshot)
            {
                _arrivedArenaRound = -1;
                ClearOdinStormRingVisual();
            }
            else
            {
                _arrivedArenaRound = PropHuntState.RoundNumber;
            }

            Player local = Player.m_localPlayer;
            if (local == null)
            {
                return;
            }

            if (returnToSnapshot)
            {
                if (CharacterSnapshotService.HasActiveSnapshot)
                {
                    CharacterSnapshotService.RestoreLocalSnapshot(local);
                }

                return;
            }

            CharacterSnapshotService.WarpPlayerImmediate(local, targetPos, targetRot);
        }

        public static void CheckLocalOutOfBounds()
        {
            if (!PropHuntState.IsRoundActive || !PropHuntState.IsLocalParticipant)
            {
                return;
            }

            if (_arrivedArenaRound != PropHuntState.RoundNumber)
            {
                return;
            }

            Vector3 origin = PropHuntState.ArenaOrigin;
            if (origin.y < PropHuntState.SkyArenaMinAltitudeY)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null || local.IsDead())
            {
                return;
            }

            PlayerRole role = PropHuntState.GetRole(local);
            if (role == PlayerRole.None || role == PlayerRole.Spectator)
            {
                return;
            }

            Vector3 pos = local.transform.position;
            float dx = pos.x - origin.x;
            float dz = pos.z - origin.z;
            bool outOfBounds = pos.y < (origin.y - OutOfBoundsDropY) ||
                               (dx * dx + dz * dz) > (OutOfBoundsRadius * OutOfBoundsRadius);

            if (!outOfBounds)
            {
                return;
            }

            if (PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt &&
                PropHuntState.CurrentMode.IsCompetitive() &&
                PropHuntState.CurrentMode != MatchMode.TagSwap &&
                PropHuntState.CurrentMode != MatchMode.FreezeTag &&
                role == PlayerRole.Hider &&
                PropHuntState.IsAlive(local))
            {
                local.SetHealth(0f);
                local.OnDeath();
                return;
            }

            Vector3 returnPos = role == PlayerRole.Seeker
                ? (PropHuntState.SeekerSpawnPos.sqrMagnitude > 1f ? PropHuntState.SeekerSpawnPos : origin + Vector3.up * 1.5f)
                : (PropHuntState.HiderSpawnPos.sqrMagnitude > 1f ? PropHuntState.HiderSpawnPos : origin + Vector3.up * 1.5f);

            CharacterSnapshotService.WarpPlayerImmediate(local, returnPos, local.transform.rotation);

            bool applyOobPenalty =
                PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt &&
                role == PlayerRole.Hider &&
                PropHuntState.IsAlive(local) &&
                (PropHuntState.CurrentMode == MatchMode.TagSwap || PropHuntState.CurrentMode == MatchMode.FreezeTag) &&
                !PropHuntState.IsPlayerPetrified(local);

            if (applyOobPenalty)
            {
                float currentHp = local.GetHealth();
                float penalizedHp = currentHp > 5f ? Mathf.Max(5f, currentHp - 15f) : currentHp;
                local.SetHealth(penalizedHp);
                local.Message(
                    MessageHud.MessageType.Center,
                    "Out of bounds! Returned to spawn (-15 HP penalty).",
                    0,
                    null,
                    false);
                return;
            }

            local.Message(MessageHud.MessageType.TopLeft, "Out of bounds! Returned to arena.", 0, null, false);
        }

        public static string RunLivePrefabAudit()
        {
            if (ZNetScene.instance == null)
            {
                return "Live Prefab Audit skipped: ZNetScene.instance is not loaded yet.";
            }

            var missingCatalog = new List<string>();
            for (int i = 0; i < PropCatalog.DefaultProps.Count; i++)
            {
                string prefabName = PropCatalog.DefaultProps[i].PrefabName;
                if (ZNetScene.instance.GetPrefab(prefabName) == null)
                {
                    missingCatalog.Add(prefabName);
                }
            }

            int structuralTotal = 0;
            var missingStructural = new List<string>();
            if (PropCatalog.AllowedStructuralPrefabs != null)
            {
                foreach (string prefabName in PropCatalog.AllowedStructuralPrefabs)
                {
                    structuralTotal++;
                    if (ZNetScene.instance.GetPrefab(prefabName) == null)
                    {
                        missingStructural.Add(prefabName);
                    }
                }
            }

            int tauntTotal = 0;
            var missingTaunts = new List<string>();
            if (TauntAudioManager.RegisteredTauntPrefabs != null)
            {
                foreach (string prefabName in TauntAudioManager.RegisteredTauntPrefabs)
                {
                    tauntTotal++;
                    if (ZNetScene.instance.GetPrefab(prefabName) == null)
                    {
                        missingTaunts.Add(prefabName);
                    }
                }
            }

            int vfxTotal = 0;
            var missingVfx = new List<string>();
            if (PropCatalog.VerifiedVfxPrefabs != null)
            {
                for (int i = 0; i < PropCatalog.VerifiedVfxPrefabs.Count; i++)
                {
                    string prefabName = PropCatalog.VerifiedVfxPrefabs[i];
                    vfxTotal++;
                    if (ZNetScene.instance.GetPrefab(prefabName) == null)
                    {
                        missingVfx.Add(prefabName);
                    }
                }
            }

            int weaponTotal = 0;
            var missingWeapons = new List<string>();
            if (PropCatalog.VerifiedWeaponAndUtilityPrefabs != null)
            {
                for (int i = 0; i < PropCatalog.VerifiedWeaponAndUtilityPrefabs.Count; i++)
                {
                    string prefabName = PropCatalog.VerifiedWeaponAndUtilityPrefabs[i];
                    weaponTotal++;
                    bool found = (ObjectDB.instance != null && ObjectDB.instance.GetItemPrefab(prefabName) != null) ||
                                 ZNetScene.instance.GetPrefab(prefabName) != null;
                    if (!found)
                    {
                        missingWeapons.Add(prefabName);
                    }
                }
            }

            int blueprintsChecked = 0;
            var missingBlueprintPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var blueprintErrors = new List<string>();

            for (int i = 0; i < BuiltInArenaNames.Length; i++)
            {
                string arenaName = BuiltInArenaNames[i];
                BlueprintDefinition def = LoadEmbeddedBlueprintOnly(arenaName);
                if (def == null)
                {
                    blueprintErrors.Add($"{arenaName}(missing)");
                    continue;
                }

                blueprintsChecked++;
                for (int p = 0; p < def.Pieces.Count; p++)
                {
                    string prefabName = def.Pieces[p].Prefab;
                    if (ZNetScene.instance.GetPrefab(prefabName) == null)
                    {
                        missingBlueprintPrefabs.Add($"{arenaName}:{prefabName}");
                    }
                }
            }

            int customBlueprintsTotal = 0;
            int customBlueprintsChecked = 0;
            var missingCustomBlueprintPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var customBlueprintErrors = new List<string>();

            try
            {
                if (Directory.Exists(CustomArenasDirectory))
                {
                    string[] customFiles = Directory.GetFiles(CustomArenasDirectory, "*.blueprint", SearchOption.TopDirectoryOnly);
                    Array.Sort(customFiles, StringComparer.OrdinalIgnoreCase);
                    customBlueprintsTotal = customFiles.Length;

                    for (int i = 0; i < customFiles.Length; i++)
                    {
                        string filePath = customFiles[i];
                        string arenaName = Path.GetFileNameWithoutExtension(filePath);
                        try
                        {
                            BlueprintDefinition def = LoadCachedFileBlueprint(filePath);
                            if (def == null)
                            {
                                customBlueprintErrors.Add($"{arenaName}(null)");
                                continue;
                            }

                            customBlueprintsChecked++;
                            for (int p = 0; p < def.Pieces.Count; p++)
                            {
                                string prefabName = def.Pieces[p].Prefab;
                                if (ZNetScene.instance.GetPrefab(prefabName) == null)
                                {
                                    missingCustomBlueprintPrefabs.Add($"{arenaName}:{prefabName}");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            customBlueprintErrors.Add($"{arenaName}({ex.GetType().Name})");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                customBlueprintErrors.Add($"CustomDir({ex.GetType().Name})");
            }

            var sb = new StringBuilder();
            sb.Append($"Prefab Audit: Catalog {PropCatalog.DefaultProps.Count - missingCatalog.Count}/{PropCatalog.DefaultProps.Count} OK, ");
            sb.Append($"Structural {structuralTotal - missingStructural.Count}/{structuralTotal} OK, ");
            sb.Append($"Taunts {tauntTotal - missingTaunts.Count}/{tauntTotal} OK, ");
            sb.Append($"VFX {vfxTotal - missingVfx.Count}/{vfxTotal} OK, ");
            sb.Append($"Weapons {weaponTotal - missingWeapons.Count}/{weaponTotal} OK, ");
            sb.Append($"Blueprints {blueprintsChecked}/{BuiltInArenaNames.Length} checked, ");
            sb.Append($"CustomBlueprints {customBlueprintsChecked}/{customBlueprintsTotal} checked");

            if (missingCatalog.Count == 0 &&
                missingStructural.Count == 0 &&
                missingTaunts.Count == 0 &&
                missingVfx.Count == 0 &&
                missingWeapons.Count == 0 &&
                missingBlueprintPrefabs.Count == 0 &&
                blueprintErrors.Count == 0 &&
                missingCustomBlueprintPrefabs.Count == 0 &&
                customBlueprintErrors.Count == 0)
            {
                sb.Append(" — PASS (0 missing prefabs).");
            }
            else
            {
                sb.Append(" — MISSING:");
                if (missingCatalog.Count > 0)
                {
                    sb.Append(" Catalog=[");
                    sb.Append(string.Join(", ", missingCatalog));
                    sb.Append(']');
                }

                if (missingStructural.Count > 0)
                {
                    sb.Append(" Structural=[");
                    sb.Append(string.Join(", ", missingStructural));
                    sb.Append(']');
                }

                if (missingTaunts.Count > 0)
                {
                    sb.Append(" Taunts=[");
                    sb.Append(string.Join(", ", missingTaunts));
                    sb.Append(']');
                }

                if (missingVfx.Count > 0)
                {
                    sb.Append(" VFX=[");
                    sb.Append(string.Join(", ", missingVfx));
                    sb.Append(']');
                }

                if (missingWeapons.Count > 0)
                {
                    sb.Append(" Weapons=[");
                    sb.Append(string.Join(", ", missingWeapons));
                    sb.Append(']');
                }

                if (missingBlueprintPrefabs.Count > 0)
                {
                    sb.Append(" Blueprints=[");
                    sb.Append(string.Join(", ", missingBlueprintPrefabs));
                    sb.Append(']');
                }

                if (blueprintErrors.Count > 0)
                {
                    sb.Append(" LoadErrors=[");
                    sb.Append(string.Join(", ", blueprintErrors));
                    sb.Append(']');
                }

                if (missingCustomBlueprintPrefabs.Count > 0)
                {
                    sb.Append(" CustomBlueprints=[");
                    sb.Append(string.Join(", ", missingCustomBlueprintPrefabs));
                    sb.Append(']');
                }

                if (customBlueprintErrors.Count > 0)
                {
                    sb.Append(" CustomErrors=[");
                    sb.Append(string.Join(", ", customBlueprintErrors));
                    sb.Append(']');
                }
            }

            return sb.ToString();
        }

        private static GameObject InstantiateNonPersistentArenaPiece(GameObject prefab, Vector3 worldPos, Quaternion worldRot)
        {
            ZNetView prefabNview = prefab.GetComponent<ZNetView>();
            bool prevPrefabPersistent = prefabNview != null && prefabNview.m_persistent;
            if (prefabNview != null)
            {
                prefabNview.m_persistent = false;
            }

            try
            {
                return UnityEngine.Object.Instantiate(prefab, worldPos, worldRot);
            }
            finally
            {
                if (prefabNview != null)
                {
                    prefabNview.m_persistent = prevPrefabPersistent;
                }
            }
        }

        private static ZDO ConfigureSpawnedArenaInstance(
            GameObject instance,
            int arenaInstanceId,
            bool isDecoy,
            bool hasNonUnitScale,
            Vector3 scale)
        {
            SharedRigidbodies.Clear();
            instance.GetComponentsInChildren(true, SharedRigidbodies);
            for (int i = 0; i < SharedRigidbodies.Count; i++)
            {
                if (SharedRigidbodies[i] != null)
                {
                    SharedRigidbodies[i].isKinematic = true;
                }
            }
            SharedRigidbodies.Clear();

            SharedCinderSpawners.Clear();
            instance.GetComponentsInChildren(true, SharedCinderSpawners);
            for (int i = 0; i < SharedCinderSpawners.Count; i++)
            {
                CinderSpawner cs = SharedCinderSpawners[i];
                if (cs != null)
                {
                    UnityEngine.Object.Destroy(cs);
                }
            }
            SharedCinderSpawners.Clear();

            WearNTear wnt = instance.GetComponent<WearNTear>();
            if (wnt != null)
            {
                wnt.m_noSupportWear = true;
                wnt.m_noRoofWear = true;
            }

            ZNetView nview = instance.GetComponent<ZNetView>();
            if (nview != null)
            {
                nview.m_persistent = false;
                if (hasNonUnitScale)
                {
                    nview.SetLocalScale(scale);
                }

                ZDO zdo = nview.GetZDO();
                if (zdo != null)
                {
                    zdo.Persistent = false;
                    zdo.Set(PropHuntState.HashArenaTag, arenaInstanceId);
                    if (isDecoy)
                    {
                        zdo.Set(PropHuntState.HashDecoyTag, PropHuntState.DecoyTagPractice);
                    }

                    TrackPinnedArenaZdo(zdo);
                    if (!zdo.m_uid.IsNone())
                    {
                        ActiveServerArenaZdoIds.Add(zdo.m_uid);
                    }

                    return zdo;
                }
            }

            return null;
        }

        private static void TrackPinnedArenaZdo(ZDO zdo)
        {
            if (zdo != null && zdo.IsValid() && PinnedArenaZdoSet.Add(zdo))
            {
                PinnedArenaZdos.Add(zdo);
            }
        }

        private static List<Vector3> CollectOpenFloorPositions(Vector3 origin, BlueprintDefinition def, int minFallbackPositions = 12)
        {
            var results = new List<Vector3>();
            Vector2 seekerXz = Vector2.zero;
            BlueprintSnapPoint seekerSnap = default;
            bool hasSeeker = def != null && def.TryGetSnapPoint("SeekerSpawn", out seekerSnap);
            if (hasSeeker)
            {
                seekerXz = new Vector2(seekerSnap.Position.X, seekerSnap.Position.Z);
            }

            if (def != null)
            {
                var floors = new List<BlueprintPiece>();
                var obstacles = new List<Vector3>();

                for (int i = 0; i < def.Pieces.Count; i++)
                {
                    BlueprintPiece p = def.Pieces[i];
                    if (IsGroundFloorPrefab(p.Prefab) && p.Position.Y >= -0.5f && p.Position.Y <= 3.5f)
                    {
                        floors.Add(p);
                    }
                    else if (p.Position.Y >= -0.25f && p.Position.Y <= 5.5f)
                    {
                        obstacles.Add(new Vector3(p.Position.X, p.Position.Y, p.Position.Z));
                    }
                }

                for (int i = 0; i < floors.Count; i++)
                {
                    BlueprintPiece f = floors[i];
                    var fxz = new Vector2(f.Position.X, f.Position.Z);

                    if (hasSeeker && Vector2.Distance(fxz, seekerXz) < 3.5f)
                    {
                        continue;
                    }

                    bool blocked = false;
                    for (int j = 0; j < obstacles.Count; j++)
                    {
                        Vector3 obs = obstacles[j];
                        if (Mathf.Abs(obs.y - f.Position.Y) > 2.2f)
                        {
                            continue;
                        }

                        float dx = fxz.x - obs.x;
                        float dz = fxz.y - obs.z;
                        if ((dx * dx + dz * dz) < (1.35f * 1.35f))
                        {
                            blocked = true;
                            break;
                        }
                    }

                    if (!blocked)
                    {
                        results.Add(origin + new Vector3(f.Position.X, f.Position.Y, f.Position.Z));
                    }
                }

                if (results.Count < Math.Max(6, minFallbackPositions))
                {
                    int targetFallback = Math.Max(12, minFallbackPositions);
                    for (int i = 0; i < floors.Count && results.Count < targetFallback; i++)
                    {
                        BlueprintPiece f = floors[i];
                        var fxz = new Vector2(f.Position.X, f.Position.Z);
                        if (hasSeeker && Vector2.Distance(fxz, seekerXz) < 2.5f)
                        {
                            continue;
                        }

                        Vector3 worldPos = origin + new Vector3(f.Position.X, f.Position.Y, f.Position.Z);
                        if (!results.Contains(worldPos))
                        {
                            results.Add(worldPos);
                        }
                    }
                }
            }

            if (results.Count == 0)
            {
                for (int x = -6; x <= 6; x += 3)
                {
                    for (int z = -6; z <= 6; z += 3)
                    {
                        if (x == 0 && z == 0)
                        {
                            continue;
                        }

                        if (hasSeeker && Vector2.Distance(new Vector2(x, z), seekerXz) < 3.0f)
                        {
                            continue;
                        }

                        results.Add(origin + new Vector3(x, 0f, z));
                    }
                }
            }

            return results;
        }

        private static bool IsGroundFloorPrefab(string prefab)
        {
            if (string.IsNullOrEmpty(prefab))
            {
                return false;
            }

            return string.Equals(prefab, "stone_floor_2x2", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(prefab, "wood_floor", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(prefab, "wood_floor_1x1", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(prefab, "blackmarble_floor", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(prefab, "blackmarble_floor_large", StringComparison.OrdinalIgnoreCase) ||
                   prefab.IndexOf("_floor", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void PruneInvalidDecoys()
        {
            if (ZDOMan.instance == null)
            {
                return;
            }

            for (int i = ActiveDecoyZdoIds.Count - 1; i >= 0; i--)
            {
                ZDO zdo = ZDOMan.instance.GetZDO(ActiveDecoyZdoIds[i]);
                if (zdo == null || !zdo.IsValid())
                {
                    ActiveDecoyZdoIds.RemoveAt(i);
                }
            }

            PropHuntState.DecoysRemaining = ActiveDecoyZdoIds.Count;
        }

        private static void PruneInvalidMimics()
        {
            if (ZDOMan.instance == null)
            {
                return;
            }

            for (int i = ActiveMimicZdoIds.Count - 1; i >= 0; i--)
            {
                ZDO zdo = ZDOMan.instance.GetZDO(ActiveMimicZdoIds[i]);
                if (zdo == null || !zdo.IsValid())
                {
                    ActiveMimicZdoIds.RemoveAt(i);
                }
            }
        }

        private static List<GameObject> CollectThemedPropPrefabs(BlueprintDefinition def)
        {
            HashSet<string> blueprintPrefabs = null;
            if (def != null && def.Pieces.Count > 0)
            {
                blueprintPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < def.Pieces.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(def.Pieces[i].Prefab))
                    {
                        blueprintPrefabs.Add(def.Pieces[i].Prefab);
                    }
                }
            }

            var validPrefabs = new List<GameObject>();
            if (blueprintPrefabs != null && blueprintPrefabs.Count > 0)
            {
                for (int i = 0; i < PreferredDecoyPrefabs.Length; i++)
                {
                    if (!blueprintPrefabs.Contains(PreferredDecoyPrefabs[i]))
                    {
                        continue;
                    }

                    GameObject pf = ZNetScene.instance.GetPrefab(PreferredDecoyPrefabs[i]);
                    if (pf != null)
                    {
                        validPrefabs.Add(pf);
                    }
                }

                if (validPrefabs.Count == 0)
                {
                    for (int i = 0; i < PropCatalog.DefaultProps.Count; i++)
                    {
                        string prefabName = PropCatalog.DefaultProps[i].PrefabName;
                        if (!blueprintPrefabs.Contains(prefabName))
                        {
                            continue;
                        }

                        GameObject pf = ZNetScene.instance.GetPrefab(prefabName);
                        if (pf != null)
                        {
                            validPrefabs.Add(pf);
                        }
                    }
                }
            }

            if (validPrefabs.Count == 0)
            {
                for (int i = 0; i < PreferredDecoyPrefabs.Length; i++)
                {
                    GameObject pf = ZNetScene.instance.GetPrefab(PreferredDecoyPrefabs[i]);
                    if (pf != null)
                    {
                        validPrefabs.Add(pf);
                    }
                }
            }

            if (validPrefabs.Count == 0)
            {
                for (int i = 0; i < PropCatalog.DefaultProps.Count; i++)
                {
                    GameObject pf = ZNetScene.instance.GetPrefab(PropCatalog.DefaultProps[i].PrefabName);
                    if (pf != null)
                    {
                        validPrefabs.Add(pf);
                    }
                }
            }

            return validPrefabs;
        }

        private static List<string> EnumeratePluginArenaBlueprintFiles()
        {
            var results = new List<string>();
            try
            {
                string pluginRoot = BepInEx.Paths.PluginPath;
                if (string.IsNullOrWhiteSpace(pluginRoot) || !Directory.Exists(pluginRoot))
                {
                    return results;
                }

                string[] arenaDirs = Directory.GetDirectories(pluginRoot, "Arenas", SearchOption.AllDirectories);
                Array.Sort(arenaDirs, StringComparer.OrdinalIgnoreCase);

                for (int d = 0; d < arenaDirs.Length; d++)
                {
                    string[] files = Directory.GetFiles(arenaDirs[d], "*.blueprint", SearchOption.TopDirectoryOnly);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    for (int f = 0; f < files.Length; f++)
                    {
                        results.Add(files[f]);
                    }
                }
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning($"[SkyArenaManager] Error scanning plugin Arenas directories: {ex.Message}");
            }

            return results;
        }

        private static BlueprintDefinition LoadCachedFileBlueprint(string path)
        {
            DateTime mtime = File.GetLastWriteTimeUtc(path);
            if (CustomBlueprintCache.TryGetValue(path, out CachedFileBlueprint cached) &&
                cached.LastWriteUtc == mtime &&
                cached.Definition != null)
            {
                return cached.Definition;
            }

            BlueprintDefinition parsed = BlueprintParser.ParseFile(path);
            CustomBlueprintCache[path] = new CachedFileBlueprint
            {
                LastWriteUtc = mtime,
                Definition = parsed
            };
            return parsed;
        }

        private static BlueprintDefinition LoadBlueprint(string arenaName)
        {
            string requested = string.IsNullOrWhiteSpace(arenaName) ? DefaultArenaName : arenaName.Trim();
            string normalizedKey = MatchSessionEngine.NormalizeArenaKey(requested);

            try
            {
                if (Directory.Exists(CustomArenasDirectory))
                {
                    string customPath = Path.Combine(CustomArenasDirectory, requested + ".blueprint");
                    if (!File.Exists(customPath) && !string.IsNullOrEmpty(normalizedKey))
                    {
                        string[] files = Directory.GetFiles(CustomArenasDirectory, "*.blueprint", SearchOption.TopDirectoryOnly);
                        for (int i = 0; i < files.Length; i++)
                        {
                            string baseName = Path.GetFileNameWithoutExtension(files[i]);
                            if (string.Equals(MatchSessionEngine.NormalizeArenaKey(baseName), normalizedKey, StringComparison.Ordinal))
                            {
                                customPath = files[i];
                                break;
                            }
                        }
                    }

                    if (File.Exists(customPath))
                    {
                        return LoadCachedFileBlueprint(customPath);
                    }
                }

                List<string> pluginFiles = EnumeratePluginArenaBlueprintFiles();
                string matchedPluginPath = null;
                for (int i = 0; i < pluginFiles.Count; i++)
                {
                    string baseName = Path.GetFileNameWithoutExtension(pluginFiles[i]);
                    if (string.Equals(baseName, requested, StringComparison.OrdinalIgnoreCase))
                    {
                        matchedPluginPath = pluginFiles[i];
                        break;
                    }

                    if (matchedPluginPath == null &&
                        !string.IsNullOrEmpty(normalizedKey) &&
                        string.Equals(MatchSessionEngine.NormalizeArenaKey(baseName), normalizedKey, StringComparison.Ordinal))
                    {
                        matchedPluginPath = pluginFiles[i];
                    }
                }

                if (!string.IsNullOrEmpty(matchedPluginPath) && File.Exists(matchedPluginPath))
                {
                    return LoadCachedFileBlueprint(matchedPluginPath);
                }

                BlueprintDefinition embedded = LoadEmbeddedBlueprintOnly(requested);
                if (embedded != null)
                {
                    return embedded;
                }

                if (!string.IsNullOrEmpty(normalizedKey))
                {
                    for (int i = 0; i < BuiltInArenaNames.Length; i++)
                    {
                        if (string.Equals(MatchSessionEngine.NormalizeArenaKey(BuiltInArenaNames[i]), normalizedKey, StringComparison.Ordinal))
                        {
                            embedded = LoadEmbeddedBlueprintOnly(BuiltInArenaNames[i]);
                            if (embedded != null)
                            {
                                return embedded;
                            }
                        }
                    }
                }

                return LoadEmbeddedBlueprintOnly(DefaultArenaName);
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogError($"[SkyArenaManager] Failed to parse blueprint '{requested}': {ex}");
            }

            return null;
        }

        private static BlueprintDefinition LoadEmbeddedBlueprintOnly(string arenaName)
        {
            if (string.IsNullOrWhiteSpace(arenaName))
            {
                return null;
            }

            if (EmbeddedBlueprintCache.TryGetValue(arenaName, out BlueprintDefinition cached))
            {
                return cached;
            }

            Assembly asm = typeof(SkyArenaManager).Assembly;
            string resourceName = EmbeddedPrefix + arenaName + ".blueprint";
            using (Stream stream = asm.GetManifestResourceStream(resourceName))
            {
                if (stream != null)
                {
                    using (var reader = new StreamReader(stream))
                    {
                        BlueprintDefinition parsed = BlueprintParser.Parse(reader.ReadToEnd());
                        EmbeddedBlueprintCache[arenaName] = parsed;
                        return parsed;
                    }
                }
            }

            return null;
        }

        private static void RestoreEnvManOverride()
        {
            if (!_savedEnvState || EnvMan.instance == null)
            {
                _savedEnvState = false;
                return;
            }

            EnvMan.instance.m_debugEnv = _prevDebugEnv ?? string.Empty;
            EnvMan.instance.m_debugTimeOfDay = _prevDebugTimeOfDay;
            EnvMan.instance.m_debugTime = _prevDebugTime;
            _savedEnvState = false;
        }

        private static void ShuffleList<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(0, i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        private static (string EnvName, float TimeOfDay) ResolveWeatherPreset(ArenaWeatherPreset preset)
        {
            switch (preset)
            {
                case ArenaWeatherPreset.GoldenSunset:
                    return ("Clear", 0.73f);
                case ArenaWeatherPreset.MidnightTorchlight:
                    return ("Clear", 0.00f);
                case ArenaWeatherPreset.MistyFog:
                    return ("Misty", 0.38f);
                case ArenaWeatherPreset.Thunderstorm:
                    return ("ThunderStorm", 0.22f);
                case ArenaWeatherPreset.Blizzard:
                    return ("SnowStorm", 0.45f);
                case ArenaWeatherPreset.ClearNoon:
                default:
                    return ("Clear", 0.50f);
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.FixedUpdate))]
        private static class EnvManDaylightPatch
        {
            private static void Prefix(EnvMan __instance)
            {
                if (!PropHuntState.IsInMatch)
                {
                    if (_savedEnvState)
                    {
                        RestoreEnvManOverride();
                    }

                    if (_stormRingRoot != null)
                    {
                        ClearOdinStormRingVisual();
                    }

                    return;
                }

                if (__instance == null)
                {
                    return;
                }

                Player local = Player.m_localPlayer;
                bool inSkyMatch = _forceDaylightOverride ||
                                  (local != null && local.transform.position.y >= PropHuntState.SkyArenaMinAltitudeY);

                if (inSkyMatch)
                {
                    if (!_savedEnvState)
                    {
                        _prevDebugEnv = __instance.m_debugEnv;
                        _prevDebugTimeOfDay = __instance.m_debugTimeOfDay;
                        _prevDebugTime = __instance.m_debugTime;
                        _savedEnvState = true;
                    }

                    (string targetEnv, float targetTime) = ResolveWeatherPreset(PropHuntConfig.EffectiveWeatherPreset);
                    string resolvedEnv = __instance.GetEnv(targetEnv) != null ? targetEnv : "Clear";
                    __instance.m_debugEnv = resolvedEnv;
                    __instance.m_debugTimeOfDay = true;
                    __instance.m_debugTime = targetTime;
                }
                else if (_savedEnvState)
                {
                    RestoreEnvManOverride();
                }
            }
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.UpdateWear))]
        private static class SkyArenaSupportPatch
        {
            private static bool Prefix(WearNTear __instance)
            {
                if (PropHuntState.IsInMatch &&
                    __instance != null &&
                    __instance.transform.position.y >= PropHuntState.SkyArenaMinAltitudeY)
                {
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(ZNetView), nameof(ZNetView.Awake), new Type[0])]
        private static class SkyArenaClientZNetViewPinPatch
        {
            [HarmonyPostfix]
            private static void Postfix(ZNetView __instance)
            {
                if (__instance == null || __instance.transform.position.y < PropHuntState.SkyArenaMinAltitudeY)
                {
                    return;
                }

                ZDO zdo = __instance.GetZDO();
                if (zdo != null && zdo.GetInt(PropHuntState.HashArenaTag, 0) != 0)
                {
                    TrackPinnedArenaZdo(zdo);
                }
            }
        }

        [HarmonyPatch(typeof(ZNetScene), nameof(ZNetScene.RemoveObjects), new[] { typeof(List<ZDO>), typeof(List<ZDO>) })]
        private static class SkyArenaZNetScenePinPatch
        {
            private static void Prefix()
            {
                if (PinnedArenaZdos.Count == 0)
                {
                    return;
                }

                byte earmark = (byte)(Time.frameCount & 255);
                for (int i = PinnedArenaZdos.Count - 1; i >= 0; i--)
                {
                    ZDO zdo = PinnedArenaZdos[i];
                    if (zdo == null || !zdo.IsValid())
                    {
                        PinnedArenaZdos.RemoveAt(i);
                        if (zdo != null)
                        {
                            PinnedArenaZdoSet.Remove(zdo);
                        }

                        continue;
                    }

                    zdo.TempRemoveEarmark = earmark;
                }
            }
        }

        [HarmonyPatch(typeof(StaticPhysics), nameof(StaticPhysics.SUpdate), new[] { typeof(float), typeof(Vector2s) })]
        private static class SkyArenaStaticPhysicsPatch
        {
            private static bool Prefix(StaticPhysics __instance)
            {
                return !(PropHuntState.IsInMatch &&
                         __instance != null &&
                         __instance.transform.position.y >= PropHuntState.SkyArenaMinAltitudeY);
            }
        }

        [HarmonyPatch(typeof(Plant), nameof(Plant.SUpdate), new[] { typeof(float), typeof(Vector2s) })]
        private static class SkyArenaPlantPatch
        {
            private static bool Prefix(Plant __instance)
            {
                return !(PropHuntState.IsInMatch &&
                         __instance != null &&
                         __instance.transform.position.y >= PropHuntState.SkyArenaMinAltitudeY);
            }
        }

        [HarmonyPatch(typeof(SmokeSpawner), nameof(SmokeSpawner.CustomUpdate), new[] { typeof(float), typeof(float) })]
        private static class SkyArenaSmokeSpawnerPatch
        {
            private static bool Prefix(SmokeSpawner __instance)
            {
                return !(PropHuntState.IsInMatch &&
                         __instance != null &&
                         __instance.transform.position.y >= PropHuntState.SkyArenaMinAltitudeY);
            }
        }
    }
}
