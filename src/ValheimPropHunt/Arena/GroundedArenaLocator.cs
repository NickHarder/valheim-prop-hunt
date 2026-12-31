using System;
using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Arena
{
    /// <summary>
    /// Runtime Valheim 1.0 terrain & biome site scout for Grounded and Open-World Prop Hunt arenas.
    /// Deterministically scans Prop Hunt's NE Quadrant (X in [1500, 6200], Z in [1500, 6200]) using
    /// WorldGenerator.instance, avoiding water and player PrivateArea (guard_stone) wards within 150m,
    /// caching results per (worldSeed, arenaName).
    /// </summary>
    public static partial class GroundedArenaLocator
    {
        private static readonly int HashGuardStonePrefab = "guard_stone".GetStableHashCode();
        private static readonly Dictionary<string, Vector3> CachedSitesBySeedAndArena =
            new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);

        public static void ClearSiteCache()
        {
            CachedSitesBySeedAndArena.Clear();
        }

        public static GroundedBiomeKind MapValheimBiome(Heightmap.Biome biome)
        {
            switch (biome)
            {
                case Heightmap.Biome.Meadows:
                    return GroundedBiomeKind.Meadows;
                case Heightmap.Biome.BlackForest:
                    return GroundedBiomeKind.BlackForest;
                case Heightmap.Biome.Swamp:
                    return GroundedBiomeKind.Swamp;
                case Heightmap.Biome.Mountain:
                    return GroundedBiomeKind.Mountain;
                case Heightmap.Biome.Plains:
                    return GroundedBiomeKind.Plains;
                case Heightmap.Biome.Mistlands:
                    return GroundedBiomeKind.Mistlands;
                case Heightmap.Biome.AshLands:
                    return GroundedBiomeKind.AshLands;
                default:
                    return GroundedBiomeKind.Other;
            }
        }

        public static bool TryScoutBiomeSite(string arenaName, out Vector3 sitePos)
        {
            return TryScoutBiomeSite(arenaName, default, out sitePos);
        }

        public static bool TryScoutBiomeSite(string arenaName, FootprintBounds footprint, out Vector3 sitePos)
        {
            sitePos = Vector3.zero;
            WorldGenerator wg = WorldGenerator.instance;
            if (wg == null)
            {
                return false;
            }

            string normalizedArena = string.IsNullOrWhiteSpace(arenaName)
                ? SkyArenaManager.DefaultArenaName
                : arenaName.Trim();
            int worldSeed = wg.GetSeed();
            string cacheKey = $"{worldSeed}:{normalizedArena}";

            List<Vector2> privateAreaPositions = CollectPrivateAreaPositionsXZ();
            bool protectVanillaLocations = !IsOpenWorldArenaName(normalizedArena);

            if (CachedSitesBySeedAndArena.TryGetValue(cacheKey, out Vector3 cachedSite))
            {
                if (!IsBlockedByPrivateArea(cachedSite.x, cachedSite.z, privateAreaPositions))
                {
                    sitePos = cachedSite;
                    return true;
                }

                CachedSitesBySeedAndArena.Remove(cacheKey);
            }

            ArenaBiomeProfile baseProfile = GetBiomeProfileForArena(normalizedArena);

            Func<float, float, GroundedBiomeKind> biomeSampler = (x, z) => MapValheimBiome(wg.GetBiome(x, z));
            Func<float, float, float> heightSampler = (x, z) => wg.GetHeight(x, z);
            Func<float, float, bool> privateAreaBlocked = (x, z) => IsBlockedByPrivateArea(x, z, privateAreaPositions);

            // 3-tier location preference when protecting vanilla locations:
            //   1) 3x3 zone block free of vanilla locations (preferred);
            //   2) center 1x1 zone free of vanilla locations;
            //   3) unconstrained (never silently fall back to sky when real terrain exists).
            Func<float, float, bool>[] locationTiers = protectVanillaLocations
                ? new Func<float, float, bool>[]
                {
                    IsBlockedByVanillaLocationGrid,
                    IsCenterZoneBlockedByVanillaLocation,
                    null
                }
                : new Func<float, float, bool>[] { null };

            bool found = false;
            float bestX = 0f;
            float bestY = 0f;
            float bestZ = 0f;
            ArenaBiomeProfile profile = baseProfile;
            Func<float, float, bool> activeLocationBlocked = null;
            string locationTierLabel = protectVanillaLocations ? "none" : "open";

            for (int tierIdx = 0; tierIdx < locationTiers.Length && !found; tierIdx++)
            {
                Func<float, float, bool> tierLocationBlocked = locationTiers[tierIdx];
                ArenaBiomeProfile tierProfile = baseProfile;

                // Pass 1: coarse deterministic sweep over NE quadrant [1500, 6200] x [1500, 6200]
                bool tierFound = TrySelectBestSite(
                    NeScanMinCoord,
                    NeScanMaxCoord,
                    step: 100f,
                    profile: tierProfile,
                    biomeSampler: biomeSampler,
                    heightSampler: heightSampler,
                    privateAreaBlocked: privateAreaBlocked,
                    locationBlocked: tierLocationBlocked,
                    out float tierX,
                    out float tierY,
                    out float tierZ,
                    out float tierScore);

                // If target exotic biome isn't present or only yields rugged terrain (relief > 6m),
                // also check Meadows/BlackForest flat clearings and keep the flatter higher-scoring site.
                float coarseRelief = tierFound
                    ? SampleFootprintRelief(tierX, tierZ, footprint, heightSampler, out _)
                    : float.PositiveInfinity;
                if (!tierFound ||
                    (coarseRelief > PreferredFlatReliefMeters &&
                     tierProfile.PrimaryBiome != GroundedBiomeKind.Meadows &&
                     tierProfile.FallbackBiome != GroundedBiomeKind.Meadows))
                {
                    var fallbackProfile = new ArenaBiomeProfile(
                        GroundedBiomeKind.Meadows,
                        GroundedBiomeKind.BlackForest,
                        preferCoastal: tierProfile.PreferCoastal,
                        minGroundY: tierProfile.MinGroundY,
                        maxGroundY: tierProfile.MaxGroundY,
                        preferHighland: tierProfile.PreferHighland,
                        useBlackMarbleSkirt: tierProfile.UseBlackMarbleSkirt);

                    if (TrySelectBestSite(
                        NeScanMinCoord,
                        NeScanMaxCoord,
                        step: 100f,
                        profile: fallbackProfile,
                        biomeSampler: biomeSampler,
                        heightSampler: heightSampler,
                        privateAreaBlocked: privateAreaBlocked,
                        locationBlocked: tierLocationBlocked,
                        out float fbX,
                        out float fbY,
                        out float fbZ,
                        out float fbScore))
                    {
                        if (!tierFound || fbScore > tierScore)
                        {
                            tierFound = true;
                            tierX = fbX;
                            tierY = fbY;
                            tierZ = fbZ;
                            tierProfile = fallbackProfile;
                        }
                    }
                }

                if (tierFound)
                {
                    found = true;
                    bestX = tierX;
                    bestY = tierY;
                    bestZ = tierZ;
                    profile = tierProfile;
                    activeLocationBlocked = tierLocationBlocked;
                    if (protectVanillaLocations)
                    {
                        locationTierLabel = tierIdx == 0 ? "3x3" : (tierIdx == 1 ? "1x1" : "unconstrained");
                    }
                }
            }

            if (!found)
            {
                return false;
            }

            // Pass 2: fine refinement pass (+/-120m at 16m step) scoring full footprint relief
            float fineMinX = Mathf.Max(NeScanMinCoord, bestX - 120f);
            float fineMaxX = Mathf.Min(NeScanMaxCoord, bestX + 120f);
            float fineMinZ = Mathf.Max(NeScanMinCoord, bestZ - 120f);
            float fineMaxZ = Mathf.Min(NeScanMaxCoord, bestZ + 120f);

            var footprintSamples = new List<float>(32);
            float bestFineScore = float.NegativeInfinity;
            float bestRelief = float.PositiveInfinity;

            // Re-evaluate Pass 1 winner with the exact same full-footprint grid for apples-to-apples comparison.
            {
                GroundedBiomeKind initBiome = biomeSampler(bestX, bestZ);
                bool initPrimary = initBiome == profile.PrimaryBiome;
                bool initFallback = initBiome == profile.FallbackBiome;
                CollectFootprintHeightSamples(bestX, bestZ, footprint, heightSampler, footprintSamples);
                SiteCandidateEvaluation initEval = EvaluateSiteCandidate(
                    bestY,
                    footprintSamples,
                    initPrimary,
                    initFallback,
                    hasNearbyPrivateArea: false,
                    profile);
                if (initEval.Accepted)
                {
                    bestFineScore = initEval.Score;
                    bestRelief = initEval.SlopeRange;
                }
            }

            for (float x = fineMinX; x <= fineMaxX + 0.01f; x += 16f)
            {
                for (float z = fineMinZ; z <= fineMaxZ + 0.01f; z += 16f)
                {
                    GroundedBiomeKind biome = biomeSampler(x, z);
                    bool primary = biome == profile.PrimaryBiome;
                    bool fallback = biome == profile.FallbackBiome;
                    if (!primary && !fallback)
                    {
                        continue;
                    }

                    if (privateAreaBlocked(x, z) || (activeLocationBlocked != null && activeLocationBlocked(x, z)))
                    {
                        continue;
                    }

                    float centerY = heightSampler(x, z);
                    if (centerY < profile.MinGroundY || centerY > profile.MaxGroundY)
                    {
                        continue;
                    }

                    CollectFootprintHeightSamples(x, z, footprint, heightSampler, footprintSamples);
                    SiteCandidateEvaluation eval = EvaluateSiteCandidate(
                        centerY,
                        footprintSamples,
                        primary,
                        fallback,
                        hasNearbyPrivateArea: false,
                        profile);

                    if (eval.Accepted && eval.Score > bestFineScore)
                    {
                        bestFineScore = eval.Score;
                        bestRelief = eval.SlopeRange;
                        bestX = x;
                        bestY = centerY;
                        bestZ = z;
                    }
                }
            }

            if (float.IsInfinity(bestRelief))
            {
                bestRelief = SampleFootprintRelief(bestX, bestZ, footprint, heightSampler, out _);
            }

            sitePos = new Vector3(bestX, bestY, bestZ);
            CachedSitesBySeedAndArena[cacheKey] = sitePos;
            Jotunn.Logger.LogInfo(
                $"[GroundedArenaLocator] Scouted grounded site for '{normalizedArena}' at ({bestX:0.0}, {bestY:0.0}, {bestZ:0.0}) [biome={wg.GetBiome(bestX, bestZ)}, relief={bestRelief:0.0}m, score={bestFineScore:0.0}, locTier={locationTierLabel}].");
            return true;
        }

        public static bool TryLocateRealValheimVillage(
            Vector3 nearPos,
            out Vector3 villageCenter,
            out string locationName)
        {
            return TryLocateRealValheimVillage(nearPos, out villageCenter, out locationName, logResult: true);
        }

        public static bool TryLocateRealValheimVillage(
            Vector3 nearPos,
            out Vector3 villageCenter,
            out string locationName,
            bool logResult)
        {
            villageCenter = Vector3.zero;
            locationName = string.Empty;

            if (ZoneSystem.instance == null)
            {
                return false;
            }

            Dictionary<Vector2s, ZoneSystem.LocationInstance>.ValueCollection locations = ZoneSystem.instance.GetLocationList();
            if (locations == null || locations.Count == 0)
            {
                return false;
            }

            List<Vector2> privateAreas = CollectPrivateAreaPositionsXZ();
            var candidates = new List<RealVillageCandidate>(32);

            foreach (ZoneSystem.LocationInstance locInst in locations)
            {
                if (locInst.m_location == null)
                {
                    continue;
                }

                string rawName = !string.IsNullOrWhiteSpace(locInst.m_location.m_prefabName)
                    ? locInst.m_location.m_prefabName
                    : locInst.m_location.m_name;

                if (!IsRealValheimVillageLocationName(rawName))
                {
                    continue;
                }

                Vector3 pos = locInst.m_position;
                float groundY = TrySampleGroundHeight(pos, out float sampledY) ? sampledY : pos.y;
                GroundedBiomeKind biome = WorldGenerator.instance != null
                    ? MapValheimBiome(WorldGenerator.instance.GetBiome(pos.x, pos.z))
                    : MapValheimBiome(locInst.m_location.m_biome);
                bool hasPrivateArea = IsBlockedByPrivateArea(pos.x, pos.z, privateAreas);

                candidates.Add(new RealVillageCandidate(
                    rawName,
                    pos.x,
                    groundY,
                    pos.z,
                    biome,
                    locInst.m_placed,
                    hasPrivateArea));
            }

            if (!TrySelectBestRealVillage(candidates, nearPos.x, nearPos.z, out RealVillageCandidate best, out float bestScore))
            {
                return false;
            }

            villageCenter = new Vector3(best.X, best.Y, best.Z);
            locationName = best.LocationName;
            if (logResult)
            {
                Jotunn.Logger.LogInfo(
                    $"[GroundedArenaLocator] Located real vanilla Valheim village '{locationName}' at ({best.X:0.0}, {best.Y:0.0}, {best.Z:0.0}) [biome={best.Biome}, placed={best.IsPlaced}, score={bestScore:0.0}].");
            }
            return true;
        }

        /// <summary>
        /// Lightweight active-ward clearance check within <paramref name="radiusMeters"/> (default 150m)
        /// around <paramref name="worldPos"/> in XZ, scanning only loaded <see cref="PrivateArea.m_allAreas"/>.
        /// </summary>
        public static bool IsWardClearNear(Vector3 worldPos, float radiusMeters = PrivateAreaExclusionRadius)
        {
            if (PrivateArea.m_allAreas == null || PrivateArea.m_allAreas.Count == 0)
            {
                return true;
            }

            float safeRadius = radiusMeters > 0f ? radiusMeters : PrivateAreaExclusionRadius;
            float radiusSq = safeRadius * safeRadius;
            for (int i = 0; i < PrivateArea.m_allAreas.Count; i++)
            {
                PrivateArea area = PrivateArea.m_allAreas[i];
                if (area == null)
                {
                    continue;
                }

                Vector3 p = area.transform.position;
                if (p.y >= PropHuntState.SkyArenaMinAltitudeY)
                {
                    continue;
                }

                float dx = worldPos.x - p.x;
                float dz = worldPos.z - p.z;
                if ((dx * dx + dz * dz) <= radiusSq)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsCenterZoneBlockedByVanillaLocation(float x, float z)
        {
            if (ZoneSystem.instance == null)
            {
                return false;
            }

            return ZoneSystem.instance.ZoneHasLocation(ZoneSystem.GetZone(new Vector3(x, 0f, z)));
        }

        private static bool IsBlockedByVanillaLocationGrid(float x, float z)
        {
            if (ZoneSystem.instance == null)
            {
                return false;
            }

            Vector2s centerZone = ZoneSystem.GetZone(new Vector3(x, 0f, z));
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (ZoneSystem.instance.ZoneHasLocation(new Vector2s((short)(centerZone.x + dx), (short)(centerZone.y + dz))))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void CollectFootprintHeightSamples(
            float centerX,
            float centerZ,
            FootprintBounds footprint,
            Func<float, float, float> heightSampler,
            List<float> samplesOut)
        {
            samplesOut.Clear();
            float minX = footprint.Valid ? footprint.MinX : -SiteSlopeSampleHalfSpan;
            float maxX = footprint.Valid ? footprint.MaxX : SiteSlopeSampleHalfSpan;
            float minZ = footprint.Valid ? footprint.MinZ : -SiteSlopeSampleHalfSpan;
            float maxZ = footprint.Valid ? footprint.MaxZ : SiteSlopeSampleHalfSpan;

            const int gridSegments = 4; // 5x5 grid across full footprint
            float stepX = (maxX - minX) / gridSegments;
            float stepZ = (maxZ - minZ) / gridSegments;

            for (int ix = 0; ix <= gridSegments; ix++)
            {
                float sx = centerX + minX + stepX * ix;
                for (int iz = 0; iz <= gridSegments; iz++)
                {
                    float sz = centerZ + minZ + stepZ * iz;
                    samplesOut.Add(heightSampler(sx, sz));
                }
            }
        }

        private static float SampleFootprintRelief(
            float centerX,
            float centerZ,
            FootprintBounds footprint,
            Func<float, float, float> heightSampler,
            out float maxY)
        {
            var tmp = new List<float>(32);
            CollectFootprintHeightSamples(centerX, centerZ, footprint, heightSampler, tmp);
            float minY = heightSampler(centerX, centerZ);
            maxY = minY;
            for (int i = 0; i < tmp.Count; i++)
            {
                float h = tmp[i];
                if (h < minY) minY = h;
                if (h > maxY) maxY = h;
            }

            return maxY - minY;
        }

        public static bool TrySampleGroundHeight(Vector3 worldPos, out float groundY)
        {
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(worldPos, out float zoneY))
            {
                if (!float.IsNaN(zoneY) && !float.IsInfinity(zoneY) && zoneY > -500f)
                {
                    groundY = zoneY;
                    return true;
                }
            }

            if (WorldGenerator.instance != null)
            {
                float wgY = WorldGenerator.instance.GetHeight(worldPos.x, worldPos.z);
                if (!float.IsNaN(wgY) && !float.IsInfinity(wgY))
                {
                    groundY = wgY;
                    return true;
                }
            }

            groundY = worldPos.y;
            return false;
        }

        public static void SampleFootprintGroundHeights(
            Vector3 candidate,
            FootprintBounds footprint,
            out float minGroundY,
            out float maxGroundY)
        {
            float fallbackY = TrySampleGroundHeight(candidate, out float centerY) ? centerY : candidate.y;
            minGroundY = fallbackY;
            maxGroundY = fallbackY;

            if (!footprint.Valid)
            {
                return;
            }

            float step = FootprintGridStepMeters;
            for (float lx = footprint.MinX; lx <= footprint.MaxX + 0.01f; lx += step)
            {
                float sampleX = candidate.x + Mathf.Min(lx, footprint.MaxX);
                for (float lz = footprint.MinZ; lz <= footprint.MaxZ + 0.01f; lz += step)
                {
                    float sampleZ = candidate.z + Mathf.Min(lz, footprint.MaxZ);
                    if (TrySampleGroundHeight(new Vector3(sampleX, fallbackY, sampleZ), out float h))
                    {
                        if (h < minGroundY) minGroundY = h;
                        if (h > maxGroundY) maxGroundY = h;
                    }
                }
            }
        }

        public static bool ResolveOpenWorldHereOrigin(Vector3? explicitAnchor, out Vector3 origin)
        {
            Vector3 anchor = Vector3.zero;
            bool hasAnchor = false;

            if (explicitAnchor.HasValue && explicitAnchor.Value.y < PropHuntState.SkyArenaMinAltitudeY)
            {
                anchor = explicitAnchor.Value;
                hasAnchor = true;
            }
            else if (!GUIManager.IsHeadless() &&
                     Player.m_localPlayer != null &&
                     !Player.m_localPlayer.IsDead() &&
                     Player.m_localPlayer.transform.position.y < PropHuntState.SkyArenaMinAltitudeY)
            {
                anchor = Player.m_localPlayer.transform.position;
                hasAnchor = true;
            }
            else if (ZNet.instance != null && ZDOMan.instance != null)
            {
                List<ZNetPeer> peers = ZNet.instance.GetPeers();
                if (peers != null)
                {
                    for (int i = 0; i < peers.Count; i++)
                    {
                        ZNetPeer peer = peers[i];
                        if (peer == null || !peer.IsReady() || peer.m_characterID.IsNone())
                        {
                            continue;
                        }

                        ZDO zdo = ZDOMan.instance.GetZDO(peer.m_characterID);
                        if (zdo != null && zdo.IsValid())
                        {
                            Vector3 pos = zdo.GetPosition();
                            if (pos.y < PropHuntState.SkyArenaMinAltitudeY)
                            {
                                anchor = pos;
                                hasAnchor = true;
                                break;
                            }
                        }
                    }
                }
            }

            if (hasAnchor)
            {
                float groundY = TrySampleGroundHeight(anchor, out float sampledY) ? sampledY : anchor.y;
                if (groundY >= WaterAvoidanceY)
                {
                    origin = new Vector3(anchor.x, groundY, anchor.z);
                    return true;
                }
            }

            if (TryScoutBiomeSite(OpenWorldMeadowsName, out Vector3 scouted))
            {
                origin = scouted;
                return true;
            }

            origin = SkyArenaManager.GetConfiguredArenaOrigin();
            return false;
        }

        public static bool ShouldSnapOutdoorPropToTerrain(
            string prefabName,
            float localY,
            float localX,
            float localZ,
            IReadOnlyList<Vector2> floorTileXZ,
            float floorSnapRadius = 2.35f)
        {
            if (float.IsNaN(localY) || float.IsInfinity(localY) || localY > 0.60f ||
                float.IsNaN(localX) || float.IsInfinity(localX) ||
                float.IsNaN(localZ) || float.IsInfinity(localZ) ||
                IsStructuralArenaPiecePrefab(prefabName))
            {
                return false;
            }

            if (floorTileXZ != null && floorTileXZ.Count > 0)
            {
                float clampedRadius = Math.Max(0f, floorSnapRadius);
                float radiusSq = clampedRadius * clampedRadius;
                for (int i = 0; i < floorTileXZ.Count; i++)
                {
                    float dx = localX - floorTileXZ[i].x;
                    float dz = localZ - floorTileXZ[i].y;
                    if ((dx * dx + dz * dz) <= radiusSq)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public static int HideOverlappingWorldFoliage(
            Vector3 origin,
            FootprintBounds footprint,
            List<GameObject> hiddenOut)
        {
            if (hiddenOut == null || !footprint.Valid)
            {
                return 0;
            }

            float minX = origin.x + footprint.MinX - FoliageHideMarginMeters;
            float maxX = origin.x + footprint.MaxX + FoliageHideMarginMeters;
            float minZ = origin.z + footprint.MinZ - FoliageHideMarginMeters;
            float maxZ = origin.z + footprint.MaxZ + FoliageHideMarginMeters;

            var seen = new HashSet<int>();
            for (int i = 0; i < hiddenOut.Count; i++)
            {
                GameObject existing = hiddenOut[i];
                if (existing != null)
                {
                    seen.Add(existing.GetInstanceID());
                }
            }

            int hiddenCount = 0;

            hiddenCount += HideMatchingComponents<TreeBase>(minX, maxX, minZ, maxZ, origin.y, seen, hiddenOut);
            hiddenCount += HideMatchingComponents<TreeLog>(minX, maxX, minZ, maxZ, origin.y, seen, hiddenOut);
            hiddenCount += HideMatchingComponents<MineRock>(minX, maxX, minZ, maxZ, origin.y, seen, hiddenOut);
            hiddenCount += HideMatchingComponents<MineRock5>(minX, maxX, minZ, maxZ, origin.y, seen, hiddenOut);
            hiddenCount += HideMatchingComponents<Pickable>(minX, maxX, minZ, maxZ, origin.y, seen, hiddenOut);
            hiddenCount += HideMatchingDestructibleFoliage(minX, maxX, minZ, maxZ, origin.y, seen, hiddenOut);

            return hiddenCount;
        }

        public static void RestoreHiddenWorldFoliage(List<GameObject> hiddenList)
        {
            if (hiddenList == null || hiddenList.Count == 0)
            {
                return;
            }

            for (int i = 0; i < hiddenList.Count; i++)
            {
                GameObject go = hiddenList[i];
                if (go != null)
                {
                    go.SetActive(true);
                }
            }

            hiddenList.Clear();
        }

        private static bool IsTaggedArenaOrDecoy(GameObject go)
        {
            if (go == null)
            {
                return false;
            }

            ZNetView nview = go.GetComponentInParent<ZNetView>();
            if (nview == null || !nview.IsValid())
            {
                return false;
            }

            ZDO zdo = nview.GetZDO();
            if (zdo == null)
            {
                return false;
            }

            return zdo.GetInt(PropHuntState.HashArenaTag, 0) != 0 ||
                   zdo.GetInt(PropHuntState.HashDecoyTag, 0) != 0;
        }

        private static int HideMatchingComponents<T>(
            float minX,
            float maxX,
            float minZ,
            float maxZ,
            float originY,
            HashSet<int> seen,
            List<GameObject> hiddenOut) where T : Component
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
            if (found == null || found.Length == 0)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < found.Length; i++)
            {
                T comp = found[i];
                if (comp == null || comp.gameObject == null || !comp.gameObject.activeSelf)
                {
                    continue;
                }

                GameObject go = comp.gameObject;
                int id = go.GetInstanceID();
                if (!seen.Add(id))
                {
                    continue;
                }

                Vector3 pos = go.transform.position;
                if (pos.x < minX || pos.x > maxX || pos.z < minZ || pos.z > maxZ)
                {
                    continue;
                }

                if (Mathf.Abs(pos.y - originY) > 18f)
                {
                    continue;
                }

                if (IsTaggedArenaOrDecoy(go))
                {
                    continue;
                }

                go.SetActive(false);
                hiddenOut.Add(go);
                count++;
            }

            return count;
        }

        private static int HideMatchingDestructibleFoliage(
            float minX,
            float maxX,
            float minZ,
            float maxZ,
            float originY,
            HashSet<int> seen,
            List<GameObject> hiddenOut)
        {
            Destructible[] found = UnityEngine.Object.FindObjectsByType<Destructible>(FindObjectsSortMode.None);
            if (found == null || found.Length == 0)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < found.Length; i++)
            {
                Destructible dest = found[i];
                if (dest == null || dest.gameObject == null || !dest.gameObject.activeSelf)
                {
                    continue;
                }

                GameObject go = dest.gameObject;
                int id = go.GetInstanceID();
                if (!seen.Add(id))
                {
                    continue;
                }

                Vector3 pos = go.transform.position;
                if (pos.x < minX || pos.x > maxX || pos.z < minZ || pos.z > maxZ)
                {
                    continue;
                }

                if (Mathf.Abs(pos.y - originY) > 18f)
                {
                    continue;
                }

                if (IsTaggedArenaOrDecoy(go))
                {
                    continue;
                }

                if (go.GetComponentInParent<Piece>() != null ||
                    go.GetComponentInParent<WearNTear>() != null ||
                    go.GetComponentInParent<Character>() != null)
                {
                    continue;
                }

                bool isFoliage =
                    dest.m_destructibleType == DestructibleType.Tree ||
                    go.GetComponentInParent<Pickable>() != null ||
                    IsShrubOrBushDestructibleName(go.name);

                if (!isFoliage)
                {
                    continue;
                }

                go.SetActive(false);
                hiddenOut.Add(go);
                count++;
            }

            return count;
        }

        private static List<Vector2> CollectPrivateAreaPositionsXZ()
        {
            var result = new List<Vector2>(16);

            if (ZDOMan.instance != null && ZDOMan.instance.m_objectsByID != null)
            {
                foreach (ZDO zdo in ZDOMan.instance.m_objectsByID.Values)
                {
                    if (zdo == null || !zdo.IsValid() || zdo.GetPrefab() != HashGuardStonePrefab)
                    {
                        continue;
                    }

                    Vector3 p = zdo.GetPosition();
                    if (p.y < PropHuntState.SkyArenaMinAltitudeY)
                    {
                        result.Add(new Vector2(p.x, p.z));
                    }
                }
            }

            if (PrivateArea.m_allAreas != null)
            {
                for (int i = 0; i < PrivateArea.m_allAreas.Count; i++)
                {
                    PrivateArea area = PrivateArea.m_allAreas[i];
                    if (area == null)
                    {
                        continue;
                    }

                    Vector3 p = area.transform.position;
                    if (p.y < PropHuntState.SkyArenaMinAltitudeY)
                    {
                        result.Add(new Vector2(p.x, p.z));
                    }
                }
            }

            return result;
        }

        private static bool IsBlockedByPrivateArea(float x, float z, List<Vector2> privateAreas)
        {
            if (privateAreas == null || privateAreas.Count == 0)
            {
                return false;
            }

            float radiusSq = PrivateAreaExclusionRadius * PrivateAreaExclusionRadius;
            for (int i = 0; i < privateAreas.Count; i++)
            {
                float dx = x - privateAreas[i].x;
                float dz = z - privateAreas[i].y;
                if ((dx * dx + dz * dz) <= radiusSq)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
