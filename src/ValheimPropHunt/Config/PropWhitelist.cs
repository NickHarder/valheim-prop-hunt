using System;
using System.Collections.Generic;
using UnityEngine;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Config
{
    public sealed class PropWhitelistEntry
    {
        public PropWhitelistEntry(
            string prefabName,
            int prefabHash,
            PropSizeTier tier,
            float defaultMaxHp,
            float colliderRadiusHint,
            float colliderHeightHint)
        {
            PrefabName = prefabName;
            PrefabHash = prefabHash;
            Tier = tier;
            DefaultMaxHp = defaultMaxHp;
            ColliderRadiusHint = colliderRadiusHint;
            ColliderHeightHint = colliderHeightHint;
        }

        public string PrefabName { get; }
        public int PrefabHash { get; }
        public PropSizeTier Tier { get; }
        public float DefaultMaxHp { get; }
        public float ColliderRadiusHint { get; }
        public float ColliderHeightHint { get; }
    }

    public static class PropWhitelist
    {
        private static readonly object SyncLock = new object();
        private static volatile Dictionary<int, PropWhitelistEntry> _entriesSnapshot = new Dictionary<int, PropWhitelistEntry>();
        private static readonly Dictionary<int, PropWhitelistEntry> _dynamicOpenWorldEntries = new Dictionary<int, PropWhitelistEntry>();
        private static readonly HashSet<int> _rejectedDynamicHashes = new HashSet<int>();
        private static volatile bool _initialized;
        private static volatile bool _validatedWithZNetScene;
        private static volatile bool _includedNaturalOpenWorld;
        private static volatile bool _includedWildernessOnly;
        private static volatile bool _excludedOutdoorNature;

        public static int Generation { get; private set; }

        public static IReadOnlyCollection<PropWhitelistEntry> Entries
        {
            get
            {
                EnsureInitialized();
                Dictionary<int, PropWhitelistEntry> snapshot = _entriesSnapshot;
                return new List<PropWhitelistEntry>(snapshot.Values);
            }
        }

        public static void Rebuild()
        {
            Initialize();
        }

        public static void Initialize()
        {
            lock (SyncLock)
            {
                var allEntries = new Dictionary<int, PropWhitelistEntry>();

                HashSet<string> exclusions = ParseExclusions(PropHuntConfig.EffectiveCustomWhitelistExclusions);
                ZNetScene scene = ZNetScene.instance;

                bool includeNaturalOpenWorld = ShouldIncludeNaturalOpenWorldProps();
                bool wildernessOnly = ShouldUseWildernessNaturalPropsOnly();
                bool excludeOutdoorNature = ShouldExcludeOutdoorNatureProps();
                List<PropSeedDefinition> effectiveSeeds = PropCatalog.GetEffectivePropSeeds(includeNaturalOpenWorld);
                for (int i = 0; i < effectiveSeeds.Count; i++)
                {
                    PropSeedDefinition seed = effectiveSeeds[i];
                    if (exclusions.Contains(seed.PrefabName))
                    {
                        continue;
                    }

                    if (wildernessOnly && !GroundedArenaLocator.IsWildernessNaturalPropName(seed.PrefabName))
                    {
                        continue;
                    }

                    if (excludeOutdoorNature && GroundedArenaLocator.IsOutdoorNaturePropName(seed.PrefabName))
                    {
                        continue;
                    }

                    RegisterEntryInternal(
                        allEntries,
                        seed.PrefabName,
                        seed.Tier,
                        seed.DefaultMaxHp,
                        seed.RadiusHint,
                        seed.HeightHint,
                        scene);
                }

                if (wildernessOnly)
                {
                    // Ensure curated outdoor wilderness prefabs (shrub_2, Beech_small1, fire_pit) are always registered
                    // in wilderness Open-World matches without mutating PropCatalog.DefaultProps (45) or NaturalOpenWorldProps (14).
                    RegisterWildernessOutdoorSeedIfMissing(allEntries, exclusions, "shrub_2", PropSizeTier.Small, 60f, 0.36f, 0.70f, scene);
                    RegisterWildernessOutdoorSeedIfMissing(allEntries, exclusions, "Beech_small1", PropSizeTier.Large, 150f, 0.45f, 1.50f, scene);
                    RegisterWildernessOutdoorSeedIfMissing(allEntries, exclusions, "fire_pit", PropSizeTier.Small, 60f, 0.42f, 0.55f, scene);
                }

                // Merge authentic Valheim 1.0 biome & feast-hall vanilla props only when present in ZNetScene at runtime.
                if (scene != null)
                {
                    IReadOnlyList<PropSeedDefinition> biomeVanilla = PropCatalog.BiomeAndFeastHallVanillaProps;
                    for (int i = 0; i < biomeVanilla.Count; i++)
                    {
                        PropSeedDefinition seed = biomeVanilla[i];
                        if (exclusions.Contains(seed.PrefabName))
                        {
                            continue;
                        }

                        if (wildernessOnly && !GroundedArenaLocator.IsWildernessNaturalPropName(seed.PrefabName))
                        {
                            continue;
                        }

                        if (excludeOutdoorNature && GroundedArenaLocator.IsOutdoorNaturePropName(seed.PrefabName))
                        {
                            continue;
                        }

                        int hash = StringExtensionMethods.GetStableHashCode(seed.PrefabName);
                        if (allEntries.ContainsKey(hash) || scene.GetPrefab(hash) == null)
                        {
                            continue;
                        }

                        allEntries[hash] = new PropWhitelistEntry(
                            seed.PrefabName,
                            hash,
                            seed.Tier,
                            seed.DefaultMaxHp,
                            seed.RadiusHint,
                            seed.HeightHint);
                    }
                }

                string additionsRaw = PropHuntConfig.EffectiveCustomWhitelistAdditions;
                if (!string.IsNullOrWhiteSpace(additionsRaw))
                {
                    string[] tokens = additionsRaw.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < tokens.Length; i++)
                    {
                        string token = tokens[i].Trim();
                        if (string.IsNullOrEmpty(token))
                        {
                            continue;
                        }

                        string prefabName = token;
                        PropSizeTier tier = PropSizeTier.Medium;

                        int sepIdx = token.IndexOf(':');
                        if (sepIdx >= 0)
                        {
                            prefabName = token.Substring(0, sepIdx).Trim();
                            string tierStr = token.Substring(sepIdx + 1).Trim();
                            if (Enum.TryParse(tierStr, true, out PropSizeTier parsedTier) &&
                                Enum.IsDefined(typeof(PropSizeTier), parsedTier))
                            {
                                tier = parsedTier;
                            }
                        }

                        if (string.IsNullOrEmpty(prefabName) || exclusions.Contains(prefabName))
                        {
                            continue;
                        }

                        (float radiusHint, float heightHint) = GetDefaultColliderHints(tier);
                        RegisterEntryInternal(allEntries, prefabName, tier, GetDefaultHpForTier(tier), radiusHint, heightHint, scene);
                    }
                }

                PropTierFilter tierFilter = PropHuntConfig.EffectivePropTierFilter;
                Dictionary<int, PropWhitelistEntry> nextEntries;
                if (tierFilter == PropTierFilter.All)
                {
                    nextEntries = allEntries;
                }
                else
                {
                    nextEntries = new Dictionary<int, PropWhitelistEntry>(allEntries.Count);
                    foreach (KeyValuePair<int, PropWhitelistEntry> kvp in allEntries)
                    {
                        if (MatchesTierFilter(kvp.Value.Tier, tierFilter))
                        {
                            nextEntries[kvp.Key] = kvp.Value;
                        }
                    }

                    if (nextEntries.Count == 0 && allEntries.Count > 0)
                    {
                        Jotunn.Logger.LogWarning(
                            $"[PropWhitelist] TierFilter '{tierFilter}' yielded 0 whitelisted props; falling back to all tiers.");
                        nextEntries = allEntries;
                    }
                }

                _entriesSnapshot = nextEntries;
                _dynamicOpenWorldEntries.Clear();
                _rejectedDynamicHashes.Clear();
                _validatedWithZNetScene = scene != null;
                _includedNaturalOpenWorld = includeNaturalOpenWorld;
                _includedWildernessOnly = wildernessOnly;
                _excludedOutdoorNature = excludeOutdoorNature;
                _initialized = true;
                Generation++;
            }
        }

        internal static bool ShouldIncludeNaturalOpenWorldProps()
        {
            return PropHuntState.IsInMatch &&
                   (PropHuntState.IsOpenWorldMatch ||
                    GroundedArenaLocator.IsOpenWorldArenaName(PropHuntState.ActiveArenaName));
        }

        internal static bool ShouldUseWildernessNaturalPropsOnly()
        {
            return PropHuntState.IsInMatch &&
                   GroundedArenaLocator.IsWildernessOpenWorldArenaName(PropHuntState.ActiveArenaName);
        }

        internal static bool ShouldExcludeOutdoorNatureProps()
        {
            return PropHuntState.IsInMatch &&
                   GroundedArenaLocator.IsIndoorHallArenaName(PropHuntState.ActiveArenaName);
        }

        private static void RegisterWildernessOutdoorSeedIfMissing(
            Dictionary<int, PropWhitelistEntry> target,
            HashSet<string> exclusions,
            string prefabName,
            PropSizeTier tier,
            float defaultHp,
            float radiusHint,
            float heightHint,
            ZNetScene scene)
        {
            if (exclusions.Contains(prefabName))
            {
                return;
            }

            int hash = StringExtensionMethods.GetStableHashCode(prefabName);
            if (!target.ContainsKey(hash))
            {
                RegisterEntryInternal(target, prefabName, tier, defaultHp, radiusHint, heightHint, scene);
            }
        }

        internal static bool MatchesTierFilter(PropSizeTier tier, PropTierFilter filter)
        {
            switch (filter)
            {
                case PropTierFilter.SmallOnly:
                    return tier == PropSizeTier.Small;
                case PropTierFilter.MediumOnly:
                    return tier == PropSizeTier.Medium;
                case PropTierFilter.LargeOnly:
                    return tier == PropSizeTier.Large;
                case PropTierFilter.SmallAndMedium:
                    return tier == PropSizeTier.Small || tier == PropSizeTier.Medium;
                case PropTierFilter.MediumAndLarge:
                    return tier == PropSizeTier.Medium || tier == PropSizeTier.Large;
                case PropTierFilter.All:
                default:
                    return true;
            }
        }

        public static bool IsWhitelisted(int prefabHash)
        {
            return TryGetEntry(prefabHash, out _);
        }

        internal static bool TryGetStaticEntry(int prefabHash, out PropWhitelistEntry entry)
        {
            if (prefabHash == 0)
            {
                entry = null;
                return false;
            }

            EnsureInitialized();
            Dictionary<int, PropWhitelistEntry> snapshot = _entriesSnapshot;
            return snapshot.TryGetValue(prefabHash, out entry);
        }

        public static void RegisterDynamicOpenWorldEntry(PropWhitelistEntry entry)
        {
            if (entry == null || entry.PrefabHash == 0 || !ShouldIncludeNaturalOpenWorldProps())
            {
                return;
            }

            EnsureInitialized();
            lock (SyncLock)
            {
                _rejectedDynamicHashes.Remove(entry.PrefabHash);
                _dynamicOpenWorldEntries[entry.PrefabHash] = entry;
            }
        }

        public static bool TryGetEntry(int prefabHash, out PropWhitelistEntry entry)
        {
            if (prefabHash == 0)
            {
                entry = null;
                return false;
            }

            EnsureInitialized();
            Dictionary<int, PropWhitelistEntry> snapshot = _entriesSnapshot;
            if (snapshot.TryGetValue(prefabHash, out entry))
            {
                return true;
            }

            if (!ShouldIncludeNaturalOpenWorldProps())
            {
                entry = null;
                return false;
            }

            lock (SyncLock)
            {
                if (_dynamicOpenWorldEntries.TryGetValue(prefabHash, out entry))
                {
                    return true;
                }

                if (_rejectedDynamicHashes.Contains(prefabHash))
                {
                    entry = null;
                    return false;
                }

                ZNetScene scene = ZNetScene.instance;
                if (scene != null)
                {
                    GameObject prefab = scene.GetPrefab(prefabHash);
                    if (TryBuildDynamicOpenWorldEntryFromPrefab(prefab, prefabHash, out PropWhitelistEntry dynamicEntry))
                    {
                        _dynamicOpenWorldEntries[prefabHash] = dynamicEntry;
                        entry = dynamicEntry;
                        return true;
                    }

                    _rejectedDynamicHashes.Add(prefabHash);
                }
            }

            entry = null;
            return false;
        }

        private static bool TryBuildDynamicOpenWorldEntryFromPrefab(
            GameObject prefab,
            int prefabHash,
            out PropWhitelistEntry entry)
        {
            entry = null;
            if (prefab == null || prefabHash == 0)
            {
                return false;
            }

            bool isCharacterOrPlayer =
                prefab.GetComponentInChildren<Player>(true) != null ||
                prefab.GetComponentInChildren<Character>(true) != null;
            bool isDoorOrPortal =
                prefab.GetComponentInChildren<Door>(true) != null ||
                prefab.GetComponentInChildren<TeleportWorld>(true) != null;

            if (isCharacterOrPlayer || isDoorOrPortal ||
                prefab.GetComponentInChildren<Bed>(true) != null ||
                prefab.GetComponentInChildren<Ship>(true) != null ||
                prefab.GetComponentInChildren<Vagon>(true) != null ||
                prefab.GetComponentInChildren<TombStone>(true) != null ||
                prefab.GetComponentInChildren<PrivateArea>(true) != null ||
                prefab.GetComponentInChildren<MineRock5>(true) != null)
            {
                return false;
            }

            if (!TryMeasurePrefabLocalSize(prefab, out Vector3 size))
            {
                return false;
            }

            float maxAxis = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            float minAxis = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
            if (!PropCatalog.IsSafeDynamicVillagePropNameAndBounds(
                    prefab.name,
                    maxAxis,
                    minAxis,
                    isCharacterOrPlayer,
                    isDoorOrPortal))
            {
                return false;
            }

            PropSizeTier tier = PropCatalog.ClassifyDynamicPropTier(maxAxis);
            if (!MatchesTierFilter(tier, PropHuntConfig.EffectivePropTierFilter))
            {
                return false;
            }

            float radiusHint = Mathf.Clamp(Mathf.Max(size.x, size.z) * 0.45f, 0.28f, 0.55f);
            float heightHint = Mathf.Clamp(size.y, 0.50f, 1.80f);
            entry = new PropWhitelistEntry(
                prefab.name,
                prefabHash,
                tier,
                PropCatalog.GetDefaultTierMaxHp(tier),
                radiusHint,
                heightHint);
            return true;
        }

        private static bool TryMeasurePrefabLocalSize(GameObject prefab, out Vector3 size)
        {
            size = Vector3.zero;
            if (prefab == null)
            {
                return false;
            }

            bool hasBounds = false;
            Bounds combined = default;
            Matrix4x4 rootWorldToLocal = prefab.transform.worldToLocalMatrix;

            MeshFilter[] meshFilters = prefab.GetComponentsInChildren<MeshFilter>(false);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null)
                {
                    continue;
                }

                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled)
                {
                    continue;
                }

                EncapsulateLocalBounds(ref combined, ref hasBounds, mf.sharedMesh.bounds, rootWorldToLocal * mf.transform.localToWorldMatrix);
            }

            if (!hasBounds)
            {
                SkinnedMeshRenderer[] skinned = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(false);
                for (int i = 0; i < skinned.Length; i++)
                {
                    SkinnedMeshRenderer smr = skinned[i];
                    if (smr == null || smr.sharedMesh == null || !smr.enabled)
                    {
                        continue;
                    }

                    EncapsulateLocalBounds(ref combined, ref hasBounds, smr.sharedMesh.bounds, rootWorldToLocal * smr.transform.localToWorldMatrix);
                }
            }

            if (!hasBounds)
            {
                Collider[] colliders = prefab.GetComponentsInChildren<Collider>(false);
                for (int i = 0; i < colliders.Length; i++)
                {
                    Collider col = colliders[i];
                    if (col == null || col.isTrigger)
                    {
                        continue;
                    }

                    Bounds cb = col.bounds;
                    if (cb.size.sqrMagnitude > 1e-5f)
                    {
                        if (!hasBounds)
                        {
                            combined = cb;
                            hasBounds = true;
                        }
                        else
                        {
                            combined.Encapsulate(cb);
                        }
                    }
                }
            }

            if (!hasBounds)
            {
                return false;
            }

            size = combined.size;
            return size.sqrMagnitude > 1e-5f;
        }

        private static void EncapsulateLocalBounds(ref Bounds combined, ref bool hasBounds, Bounds localBounds, Matrix4x4 matrix)
        {
            Vector3 min = localBounds.min;
            Vector3 max = localBounds.max;

            for (int x = 0; x < 2; x++)
            {
                float px = x == 0 ? min.x : max.x;
                for (int y = 0; y < 2; y++)
                {
                    float py = y == 0 ? min.y : max.y;
                    for (int z = 0; z < 2; z++)
                    {
                        float pz = z == 0 ? min.z : max.z;
                        Vector3 pt = matrix.MultiplyPoint3x4(new Vector3(px, py, pz));
                        if (!hasBounds)
                        {
                            combined = new Bounds(pt, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            combined.Encapsulate(pt);
                        }
                    }
                }
            }
        }

        public static float GetMaxHp(PropSizeTier tier)
        {
            switch (tier)
            {
                case PropSizeTier.Small:
                    return Mathf.Max(1f, PropHuntConfig.EffectiveSmallPropHp);
                case PropSizeTier.Medium:
                    return Mathf.Max(1f, PropHuntConfig.EffectiveMediumPropHp);
                case PropSizeTier.Large:
                    return Mathf.Max(1f, PropHuntConfig.EffectiveLargePropHp);
                default:
                    return PropCatalog.GetDefaultTierMaxHp(tier);
            }
        }

        private static void EnsureInitialized()
        {
            bool wantNatural = ShouldIncludeNaturalOpenWorldProps();
            bool wantWildernessOnly = ShouldUseWildernessNaturalPropsOnly();
            bool wantExcludeOutdoorNature = ShouldExcludeOutdoorNatureProps();
            if (!_initialized ||
                (!_validatedWithZNetScene && ZNetScene.instance != null) ||
                _includedNaturalOpenWorld != wantNatural ||
                _includedWildernessOnly != wantWildernessOnly ||
                _excludedOutdoorNature != wantExcludeOutdoorNature)
            {
                Initialize();
            }
        }

        private static void RegisterEntryInternal(
            Dictionary<int, PropWhitelistEntry> target,
            string prefabName,
            PropSizeTier tier,
            float defaultHp,
            float radiusHint,
            float heightHint,
            ZNetScene scene)
        {
            int hash = StringExtensionMethods.GetStableHashCode(prefabName);
            if (scene != null && scene.GetPrefab(hash) == null)
            {
                Jotunn.Logger.LogWarning($"[PropWhitelist] Prefab '{prefabName}' (hash {hash}) was not found in ZNetScene; skipping.");
                return;
            }

            target[hash] = new PropWhitelistEntry(
                prefabName,
                hash,
                tier,
                defaultHp,
                radiusHint,
                heightHint);
        }

        private static HashSet<string> ParseExclusions(string exclusionsRaw)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(exclusionsRaw))
            {
                return set;
            }

            string[] tokens = exclusionsRaw.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                string trimmed = tokens[i].Trim();
                if (!string.IsNullOrEmpty(trimmed))
                {
                    set.Add(trimmed);
                }
            }

            return set;
        }

        private static float GetDefaultHpForTier(PropSizeTier tier)
        {
            return PropCatalog.GetDefaultTierMaxHp(tier);
        }

        private static (float Radius, float Height) GetDefaultColliderHints(PropSizeTier tier)
        {
            switch (tier)
            {
                case PropSizeTier.Small:
                    return (0.35f, 0.70f);
                case PropSizeTier.Medium:
                    return (0.45f, 1.10f);
                case PropSizeTier.Large:
                    return (0.55f, 1.50f);
                default:
                    return (0.45f, 1.10f);
            }
        }
    }
}
