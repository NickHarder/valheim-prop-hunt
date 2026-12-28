using System;
using System.Collections.Generic;
using UnityEngine;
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
                var nextEntries = new Dictionary<int, PropWhitelistEntry>();

                HashSet<string> exclusions = ParseExclusions(PropHuntConfig.EffectiveCustomWhitelistExclusions);
                ZNetScene scene = ZNetScene.instance;

                IReadOnlyList<PropSeedDefinition> defaultProps = PropCatalog.DefaultProps;
                for (int i = 0; i < defaultProps.Count; i++)
                {
                    PropSeedDefinition seed = defaultProps[i];
                    if (exclusions.Contains(seed.PrefabName))
                    {
                        continue;
                    }

                    RegisterEntryInternal(
                        nextEntries,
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
                        RegisterEntryInternal(nextEntries, prefabName, tier, GetDefaultHpForTier(tier), radiusHint, heightHint, scene);
                    }
                }

                _entriesSnapshot = nextEntries;
                _validatedWithZNetScene = scene != null;
                _initialized = true;
                Generation++;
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
                    return 85f;
            }
        }

        private static void EnsureInitialized()
        {
            if (!_initialized || (!_validatedWithZNetScene && ZNetScene.instance != null))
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
            switch (tier)
            {
                case PropSizeTier.Small:
                    return 50f;
                case PropSizeTier.Medium:
                    return 85f;
                case PropSizeTier.Large:
                    return 120f;
                default:
                    return 85f;
            }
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
