using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace ValheimPropHunt.Core
{
    /// <summary>
    /// Zero-dependency pure-BCL AppDomain bus adapter connecting ValheimPropHunt to ValheimPartyHub.
    /// Uses only mscorlib/System types so Prop Hunt loads identically with or without PartyHub installed.
    /// </summary>
    public static class PartyHubBridge
    {
        public const string ProvidersKey = "ValheimPartyMods.Providers";
        public const string RoundCompletedKey = "ValheimPartyMods.OnRoundCompleted";
        public const string ModId = "PropHunt";

        private static readonly object BusInitLock = new object();

        public static void Register(
            string displayName,
            string version,
            string menuKey,
            string[] subModes,
            Func<string[]> getArenas,
            Func<IDictionary<string, object>, bool> startLegServer,
            Action<string> stopLegServer,
            Func<bool> isActive)
        {
            ConcurrentDictionary<string, IDictionary<string, object>> providers = GetOrCreateProviders();
            providers[ModId] = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
            {
                ["ModId"] = ModId,
                ["DisplayName"] = string.IsNullOrWhiteSpace(displayName) ? "Prop Hunt" : displayName,
                ["Version"] = version ?? string.Empty,
                ["MenuKey"] = string.IsNullOrWhiteSpace(menuKey) ? "F4" : menuKey,
                ["SubModes"] = subModes ?? Array.Empty<string>(),
                ["GetArenas"] = getArenas,
                ["StartLegServer"] = startLegServer,
                ["StopLegServer"] = stopLegServer,
                ["IsActive"] = isActive
            };
        }

        public static void Unregister()
        {
            if (AppDomain.CurrentDomain.GetData(ProvidersKey) is ConcurrentDictionary<string, IDictionary<string, object>> providers)
            {
                providers.TryRemove(ModId, out _);
            }
        }

        public static void PublishRoundCompleted(IDictionary<string, object> summary)
        {
            if (summary == null)
            {
                return;
            }

            if (!(AppDomain.CurrentDomain.GetData(RoundCompletedKey) is IList<Action<IDictionary<string, object>>> listeners))
            {
                return;
            }

            Action<IDictionary<string, object>>[] snapshot;
            lock (listeners)
            {
                if (listeners.Count == 0)
                {
                    return;
                }

                snapshot = new Action<IDictionary<string, object>>[listeners.Count];
                listeners.CopyTo(snapshot, 0);
            }

            for (int i = 0; i < snapshot.Length; i++)
            {
                try
                {
                    snapshot[i]?.Invoke(summary);
                }
                catch
                {
                    // Isolate subscriber exceptions so round completion can never break Prop Hunt.
                }
            }
        }

        public static IDictionary<string, object> BuildRoundCompletedPayload(
            string subMode,
            string arena,
            int roundIndex,
            int targetRounds,
            bool isLegComplete,
            IList<IDictionary<string, object>> humanPlayers)
        {
            int safeRoundIndex = roundIndex < 1 ? 1 : roundIndex;
            int safeTargetRounds = targetRounds < 1 ? 1 : targetRounds;

            return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
            {
                ["ModId"] = ModId,
                ["SubMode"] = string.IsNullOrWhiteSpace(subMode) ? "Standard" : subMode,
                ["Arena"] = arena ?? string.Empty,
                ["RoundIndex"] = safeRoundIndex,
                ["TargetRounds"] = safeTargetRounds,
                ["IsLegComplete"] = isLegComplete,
                ["Players"] = humanPlayers ?? new List<IDictionary<string, object>>()
            };
        }

        public static IDictionary<string, object> BuildPlayerEntry(
            string steamId,
            string displayName,
            bool wonRound,
            int placement,
            float rawScore,
            bool isMvp,
            string mvpTitle = "")
        {
            float safeScore = float.IsNaN(rawScore) || float.IsInfinity(rawScore) ? 0f : rawScore;
            return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
            {
                ["SteamId"] = steamId ?? string.Empty,
                ["DisplayName"] = displayName ?? string.Empty,
                ["WonRound"] = wonRound,
                ["Placement"] = placement < 0 ? 0 : placement,
                ["RawScore"] = safeScore,
                ["IsMvp"] = isMvp,
                ["MvpTitle"] = mvpTitle ?? string.Empty
            };
        }

        private static ConcurrentDictionary<string, IDictionary<string, object>> GetOrCreateProviders()
        {
            if (AppDomain.CurrentDomain.GetData(ProvidersKey) is ConcurrentDictionary<string, IDictionary<string, object>> existing)
            {
                return existing;
            }

            lock (BusInitLock)
            {
                if (AppDomain.CurrentDomain.GetData(ProvidersKey) is ConcurrentDictionary<string, IDictionary<string, object>> rechecked)
                {
                    return rechecked;
                }

                var created = new ConcurrentDictionary<string, IDictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
                AppDomain.CurrentDomain.SetData(ProvidersKey, created);
                return created;
            }
        }
    }
}
