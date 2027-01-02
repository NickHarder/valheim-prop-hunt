using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Disguise;

namespace ValheimPropHunt.Stealth
{
    /// <summary>
    /// Valheim 1.0 3-method Hoverable proxy attached to a child GameObject of a disguised Hider
    /// so Seekers hovering over the Hider see the cached prop name instead of player info.
    /// </summary>
    public sealed class SpoofedPropHoverable : MonoBehaviour, Hoverable
    {
        private WeakReference<Player> _targetRef;

        public string StaticSpoofText { get; set; }

        public Player TargetPlayer
        {
            get
            {
                if (_targetRef != null && _targetRef.TryGetTarget(out Player target) && target != null)
                {
                    return target;
                }

                return null;
            }
            internal set
            {
                _targetRef = value != null ? new WeakReference<Player>(value) : null;
            }
        }

        private const int MaxSpoofedHoverLength = 48;

        public string GetHoverText()
        {
            Player target = TargetPlayer;
            string raw;
            if (target == null)
            {
                raw = SanitizeSpoofedHoverText(StaticSpoofText);
            }
            else if (!PropHuntState.IsDisguised(target))
            {
                return string.Empty;
            }
            else
            {
                raw = SanitizeSpoofedHoverText(PropHuntState.GetHoverText(target));
            }

            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            return raw.IndexOf("$KEY_Use", StringComparison.Ordinal) >= 0
                ? (Localization.instance != null ? Localization.instance.Localize(raw) : raw.Replace("$KEY_Use", "E"))
                : raw;
        }

        internal static string SanitizeSpoofedHoverText(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            bool needsClean = raw.Length > MaxSpoofedHoverLength;
            if (!needsClean)
            {
                for (int i = 0; i < raw.Length; i++)
                {
                    char c = raw[i];
                    if (c == '<' || c == '>' || c == '\r' || c == '\n')
                    {
                        needsClean = true;
                        break;
                    }
                }
            }

            if (!needsClean)
            {
                return raw;
            }

            char[] buffer = new char[MaxSpoofedHoverLength];
            int count = 0;
            for (int i = 0; i < raw.Length && count < MaxSpoofedHoverLength; i++)
            {
                char c = raw[i];
                if (c == '<' || c == '>' || c == '\r' || c == '\n')
                {
                    continue;
                }

                buffer[count++] = c;
            }

            return count > 0 ? new string(buffer, 0, count) : string.Empty;
        }

        public string GetHoverName()
        {
            return GetHoverText();
        }

        public float GetHoverOffset()
        {
            return 0f;
        }
    }

    /// <summary>
    /// Intercepts Player.UpdateHover() so hovering over disguised Hiders (or Spectators)
    /// never exposes the player's name, HP, or creature hover status.
    /// </summary>
    [HarmonyPatch]
    public static class HoverSpoofPatches
    {
        private static readonly ConditionalWeakTable<Player, SpoofedPropHoverable> s_spoofProxies =
            new ConditionalWeakTable<Player, SpoofedPropHoverable>();

        private static readonly List<SpoofedPropHoverable> s_trackedProxies =
            new List<SpoofedPropHoverable>();

        private static readonly Dictionary<(int, string, KeyCode, bool), string> s_promptLineCache =
            new Dictionary<(int, string, KeyCode, bool), string>(64);
        private static int s_promptCacheWhitelistGen = -1;

        internal static void ClearPromptLineCacheForTests()
        {
            s_promptLineCache.Clear();
            s_promptCacheWhitelistGen = -1;
        }

        internal static string GetOrBuildPromptLine(
            int promptPrefabHash,
            string promptDisplayName,
            PropSizeTier tier,
            float maxHp,
            KeyCode disguiseKey,
            bool possessMode)
        {
            string safeDisplayName = promptDisplayName ?? string.Empty;
            var cacheKey = (promptPrefabHash, safeDisplayName, disguiseKey, possessMode);
            if (!s_promptLineCache.TryGetValue(cacheKey, out string promptLine))
            {
                string keyName = PropHuntConfig.FormatKeyCode(disguiseKey);
                string verb = possessMode ? "Possess" : "Copy";
                promptLine =
                    $"<color=#7CFC00>[{keyName}] {verb} {safeDisplayName} ({tier} • {maxHp:0} HP)</color>";
                s_promptLineCache[cacheKey] = promptLine;
            }

            return promptLine;
        }

        // Zero-alloc steady-state cache for Hud.UpdateCrosshair_Postfix
        private static GameObject s_lastHoverObj;
        private static bool s_lastHoverInSkyArena;
        private static bool s_lastHoverPassthrough;
        private static string s_lastSkyBaseText = string.Empty;
        private static string s_lastBaseText = string.Empty;
        private static int s_lastPromptPrefabHash;
        private static string s_lastPromptDisplayName = string.Empty;
        private static KeyCode s_lastKey;
        private static bool s_lastPossessMode;
        private static string s_lastFinalText = string.Empty;

        private static SpoofedPropHoverable GetOrCreateSpoofProxy(Player target)
        {
            if (target == null)
            {
                return null;
            }

            if (s_spoofProxies.TryGetValue(target, out SpoofedPropHoverable existing) && existing != null)
            {
                return existing;
            }

            var proxyGo = new GameObject("PH_SpoofHover");
            proxyGo.transform.SetParent(target.transform, false);
            proxyGo.transform.localPosition = Vector3.zero;
            proxyGo.transform.localRotation = Quaternion.identity;

            SpoofedPropHoverable proxy = proxyGo.AddComponent<SpoofedPropHoverable>();
            proxy.TargetPlayer = target;

            s_spoofProxies.Remove(target);
            s_spoofProxies.Add(target, proxy);

            for (int i = s_trackedProxies.Count - 1; i >= 0; i--)
            {
                if (s_trackedProxies[i] == null)
                {
                    s_trackedProxies.RemoveAt(i);
                }
            }

            s_trackedProxies.Add(proxy);
            return proxy;
        }

        public static void ClearSpoofProxy(Player player)
        {
            if (player == null)
            {
                return;
            }

            if (s_spoofProxies.TryGetValue(player, out SpoofedPropHoverable proxy))
            {
                s_spoofProxies.Remove(player);
                if (proxy != null)
                {
                    s_trackedProxies.Remove(proxy);
                    proxy.TargetPlayer = null;
                    GameObject go = proxy.gameObject;
                    if (go != null)
                    {
                        go.SetActive(false);
                        go.transform.SetParent(null, false);
                        UnityEngine.Object.Destroy(go);
                    }
                }
            }
        }

        public static void ClearAllSpoofProxies()
        {
            for (int i = s_trackedProxies.Count - 1; i >= 0; i--)
            {
                SpoofedPropHoverable proxy = s_trackedProxies[i];
                if (proxy != null)
                {
                    Player target = proxy.TargetPlayer;
                    if (target != null)
                    {
                        s_spoofProxies.Remove(target);
                    }

                    proxy.TargetPlayer = null;
                    GameObject go = proxy.gameObject;
                    if (go != null)
                    {
                        go.SetActive(false);
                        go.transform.SetParent(null, false);
                        UnityEngine.Object.Destroy(go);
                    }
                }
            }

            s_trackedProxies.Clear();
            PropSampler.ClearReticlePropHighlight();
            ResetCrosshairCache();
        }

        private static void ResetCrosshairCache()
        {
            s_lastHoverObj = null;
            s_lastHoverInSkyArena = false;
            s_lastHoverPassthrough = false;
            s_lastSkyBaseText = string.Empty;
            s_lastBaseText = string.Empty;
            s_lastPromptPrefabHash = 0;
            s_lastPromptDisplayName = string.Empty;
            s_lastKey = KeyCode.None;
            s_lastPossessMode = false;
            s_lastFinalText = string.Empty;
            s_promptLineCache.Clear();
            s_promptCacheWhitelistGen = -1;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.UpdateHover), new Type[0])]
        [HarmonyPostfix]
        private static void Player_UpdateHover_Postfix(Player __instance)
        {
            if (__instance == null || __instance != Player.m_localPlayer || !PropHuntState.IsInMatch)
            {
                return;
            }

            Player hoveredPlayer = __instance.m_hoveringCreature as Player;
            if (hoveredPlayer == null && __instance.m_hovering != null)
            {
                hoveredPlayer = __instance.m_hovering.GetComponentInParent<Player>();
            }

            if (hoveredPlayer == null || hoveredPlayer == __instance)
            {
                return;
            }

            PlayerRole targetRole = PropHuntState.GetRole(hoveredPlayer);
            if (targetRole == PlayerRole.Spectator)
            {
                __instance.m_hovering = null;
                __instance.m_hoveringCreature = null;
                return;
            }

            if (targetRole == PlayerRole.Hider)
            {
                if (PropHuntState.IsDisguised(hoveredPlayer))
                {
                    if (Vector3.Distance(__instance.transform.position, hoveredPlayer.transform.position) > __instance.m_maxInteractDistance)
                    {
                        __instance.m_hovering = null;
                        __instance.m_hoveringCreature = null;
                        return;
                    }

                    string spoof = SpoofedPropHoverable.SanitizeSpoofedHoverText(PropHuntState.GetHoverText(hoveredPlayer));
                    if (string.IsNullOrEmpty(spoof))
                    {
                        __instance.m_hovering = null;
                        __instance.m_hoveringCreature = null;
                    }
                    else
                    {
                        __instance.m_hoveringCreature = null;
                        SpoofedPropHoverable proxy = GetOrCreateSpoofProxy(hoveredPlayer);
                        __instance.m_hovering = proxy != null ? proxy.gameObject : null;
                    }
                }
                else if (PropHuntState.IsRoundActive && PropHuntState.GetRole(__instance) == PlayerRole.Seeker)
                {
                    __instance.m_hoveringCreature = null;
                    __instance.m_hovering = null;
                }
            }
        }

        [HarmonyPatch(typeof(Hud), nameof(Hud.UpdateCrosshair), new[] { typeof(Player), typeof(float) })]
        [HarmonyPostfix]
        private static void Hud_UpdateCrosshair_Postfix(Hud __instance, Player player)
        {
            if (player == null || !PropHuntState.IsLocalParticipant || __instance == null || __instance.m_hoverName == null)
            {
                return;
            }

            bool inSkyArena = player.transform.position.y >= PropHuntState.SkyArenaMinAltitudeY;
            string baseText;

            if (inSkyArena)
            {
                GameObject hoverObj = player.GetHoverObject();
                if (hoverObj == null)
                {
                    s_lastHoverObj = null;
                    s_lastHoverInSkyArena = true;
                    s_lastHoverPassthrough = false;
                    s_lastSkyBaseText = string.Empty;
                    baseText = string.Empty;
                }
                else
                {
                    if (hoverObj != s_lastHoverObj || !s_lastHoverInSkyArena)
                    {
                        s_lastHoverObj = hoverObj;
                        s_lastHoverInSkyArena = true;

                        bool isDoor = hoverObj.GetComponentInParent<Door>() != null;
                        bool isWardBell = !isDoor && hoverObj.GetComponentInParent<SkyArenaManager.DvergrWardBellInteractable>() != null;
                        bool isSpoof = !isDoor && !isWardBell && hoverObj.GetComponentInParent<SpoofedPropHoverable>() != null;
                        s_lastHoverPassthrough = isDoor || isWardBell || isSpoof;

                        if (!s_lastHoverPassthrough)
                        {
                            Hoverable hoverable = hoverObj.GetComponentInParent<Hoverable>();
                            s_lastSkyBaseText = hoverable != null
                                ? PropSampler.SanitizeHoverName(hoverable.GetHoverName())
                                : string.Empty;
                        }
                    }

                    baseText = s_lastHoverPassthrough
                        ? (__instance.m_hoverName.text ?? string.Empty)
                        : s_lastSkyBaseText;
                }
            }
            else
            {
                s_lastHoverObj = null;
                s_lastHoverInSkyArena = false;
                s_lastHoverPassthrough = false;
                baseText = __instance.m_hoverName.text ?? string.Empty;
            }

            PropWhitelistEntry entry = null;
            string displayName = null;
            GameObject highlightTargetRoot = null;
            bool canSampleNow = PropSampler.CanLocalHiderSamplePropNow(player);
            bool hasPrompt = canSampleNow &&
                             PropSampler.TryGetLookedAtWhitelistedProp(player, out entry, out displayName, out highlightTargetRoot);

            if (hasPrompt && highlightTargetRoot != null)
            {
                PropSampler.UpdateReticlePropHighlight(highlightTargetRoot);
            }
            else
            {
                PropSampler.ClearReticlePropHighlight();
            }

            int promptPrefabHash = 0;
            string promptDisplayName = string.Empty;
            KeyCode disguiseKey = PropHuntConfig.DisguiseKey != null ? PropHuntConfig.DisguiseKey.Value : KeyCode.G;
            bool possessMode = PropHuntConfig.EffectivePossessPropMode;

            if (hasPrompt)
            {
                promptPrefabHash = entry != null ? entry.PrefabHash : 0;
                promptDisplayName = displayName ?? string.Empty;
            }

            bool changed = promptPrefabHash != s_lastPromptPrefabHash ||
                           disguiseKey != s_lastKey ||
                           possessMode != s_lastPossessMode ||
                           !string.Equals(baseText, s_lastBaseText, StringComparison.Ordinal) ||
                           !string.Equals(promptDisplayName, s_lastPromptDisplayName, StringComparison.Ordinal);

            if (changed)
            {
                s_lastBaseText = baseText;
                s_lastPromptPrefabHash = promptPrefabHash;
                s_lastPromptDisplayName = promptDisplayName;
                s_lastKey = disguiseKey;
                s_lastPossessMode = possessMode;

                if (hasPrompt && entry != null)
                {
                    int whitelistGen = PropWhitelist.Generation;
                    if (whitelistGen != s_promptCacheWhitelistGen)
                    {
                        s_promptLineCache.Clear();
                        s_promptCacheWhitelistGen = whitelistGen;
                    }

                    string promptLine = GetOrBuildPromptLine(
                        promptPrefabHash,
                        promptDisplayName,
                        entry.Tier,
                        PropWhitelist.GetMaxHp(entry.Tier),
                        disguiseKey,
                        possessMode);

                    s_lastFinalText = string.IsNullOrEmpty(baseText)
                        ? promptLine
                        : baseText + "\n" + promptLine;
                }
                else
                {
                    s_lastFinalText = baseText;
                }
            }

            if (!string.Equals(__instance.m_hoverName.text, s_lastFinalText, StringComparison.Ordinal))
            {
                __instance.m_hoverName.text = s_lastFinalText;
            }
        }
    }
}
