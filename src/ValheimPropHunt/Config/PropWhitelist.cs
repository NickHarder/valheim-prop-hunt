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
        private static volatile bool _initialized;
        private static volatile bool _validatedWithZNetScene;
        private static volatile bool _includedNaturalOpenWorld;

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

        public static void Initialize()
        {
            lock (SyncLock)
            {
                var allEntries = new Dictionary<int, PropWhitelistEntry>();

                HashSet<string> exclusions = ParseExclusions(PropHuntConfig.EffectiveCustomWhitelistExclusions);
                ZNetScene scene = ZNetScene.instance;

                bool includeNaturalOpenWorld = ShouldIncludeNaturalOpenWorldProps();
                List<PropSeedDefinition> effectiveSeeds = PropCatalog.GetEffectivePropSeeds(includeNaturalOpenWorld);
                for (int i = 0; i < effectiveSeeds.Count; i++)
                {
                    PropSeedDefinition seed = effectiveSeeds[i];
                    if (exclusions.Contains(seed.PrefabName))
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
                _validatedWithZNetScene = scene != null;
                _includedNaturalOpenWorld = includeNaturalOpenWorld;
                _initialized = true;
                Generation++;
            }
        }

        private static bool ShouldIncludeNaturalOpenWorldProps()
        {
            return PropHuntState.IsInMatch &&
                   (PropHuntState.IsOpenWorldMatch ||
                    GroundedArenaLocator.IsOpenWorldArenaName(PropHuntState.ActiveArenaName));
        }

        private static bool MatchesTierFilter(PropSizeTier tier, PropTierFilter filter)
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

        public static bool TryGetEntry(int prefabHash, out PropWhitelistEntry entry)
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
            if (!_initialized ||
                (!_validatedWithZNetScene && ZNetScene.instance != null) ||
                _includedNaturalOpenWorld != wantNatural)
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
