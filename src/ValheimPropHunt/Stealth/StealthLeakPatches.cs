using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Stealth
{
    /// <summary>
    /// Suppresses all 6 vanilla Valheim stealth-leak vectors for disguised Hiders
    /// and active-round Hiders/Spectators:
    /// 1. EnemyHud nameplates & HP bars
    /// 2. ZNet public reference position, player list & minimap pins
    /// 3. Footsteps, landing puffs & environmental status VFX
    /// 4. BaseAI mob aggro / target acquisition
    /// 5. Character noise emission
    /// (Vector 6 — hover tooltips — is handled in HoverSpoofPatches.)
    /// </summary>
    [HarmonyPatch]
    public static class StealthLeakPatches
    {
        private const float EnemyHudPurgeIntervalSeconds = 0.25f;

        private static readonly List<Character> s_hudRemovalBuffer = new List<Character>(16);
        private static float _nextPurgeTime;

        private static bool ShouldHideEnemyHud(Character c)
        {
            if (c == null || !PropHuntState.IsInMatch)
            {
                return false;
            }

            if (c is Player player)
            {
                PlayerRole role = PropHuntState.GetRole(player);
                if (role == PlayerRole.Spectator)
                {
                    return true;
                }

                if (role == PlayerRole.Hider && PropHuntState.IsRoundActive)
                {
                    // Hide Hider nameplates/healthbars from everyone else (especially Seekers).
                    return player != Player.m_localPlayer;
                }
            }

            return false;
        }

        internal static bool ShouldSuppressWorldLeaks(Character c)
        {
            if (c == null || !PropHuntState.IsInMatch)
            {
                return false;
            }

            if (c is Player player)
            {
                PlayerRole role = PropHuntState.GetRole(player);
                if (role == PlayerRole.Spectator)
                {
                    return true;
                }

                bool isGuessWhoHider = PropHuntState.CurrentMode == MatchMode.GuessWho &&
                                       (PropHuntState.IsRoundActive || PropHuntState.TryGetGuessWhoVariant(player, out _));
                if (role == PlayerRole.Hider &&
                    (PropHuntState.IsDisguised(player) ||
                     isGuessWhoHider ||
                     PropHuntState.CurrentPhase == PropHuntPhase.PreHide))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsHiddenFromAi(Player player)
        {
            return PropHuntState.IsParticipant(player);
        }

        private static bool IsHiderOrSpectator(Player player)
        {
            if (player == null)
            {
                return false;
            }

            PlayerRole role = PropHuntState.GetRole(player);
            return role == PlayerRole.Hider || role == PlayerRole.Spectator;
        }

        private static class StealthHelpers
        {
            internal static bool IsHiderOrSpectatorInfo(in ZNet.PlayerInfo info)
            {
                ZDOID charId = info.m_characterID;
                string playerName = info.m_name;

                if (!charId.IsNone() && ZDOMan.instance != null)
                {
                    ZDO zdo = ZDOMan.instance.GetZDO(charId);
                    if (zdo != null)
                    {
                        int rawRole = zdo.GetInt(PropHuntState.HashRole, 0);
                        if (rawRole != 0)
                        {
                            return rawRole == (int)PlayerRole.Hider || rawRole == (int)PlayerRole.Spectator;
                        }
                    }
                }

                List<Player> players = Player.GetAllPlayers();
                if (players != null)
                {
                    for (int i = 0; i < players.Count; i++)
                    {
                        Player p = players[i];
                        if (p == null)
                        {
                            continue;
                        }

                        bool matchesId = !charId.IsNone() && p.GetZDOID() == charId;
                        bool matchesName = !string.IsNullOrEmpty(playerName) && p.GetPlayerName() == playerName;
                        if (matchesId || matchesName)
                        {
                            PlayerRole role = PropHuntState.GetRole(p);
                            return role == PlayerRole.Hider || role == PlayerRole.Spectator;
                        }
                    }
                }

                return false;
            }
        }

        private static void ScrubPlayerList(ZNet znet)
        {
            if (znet == null || znet.m_players == null || !PropHuntState.IsRoundActive)
            {
                return;
            }

            for (int i = 0; i < znet.m_players.Count; i++)
            {
                ZNet.PlayerInfo info = znet.m_players[i];
                if (StealthHelpers.IsHiderOrSpectatorInfo(in info))
                {
                    info.m_publicPosition = false;
                    info.m_position = Vector3.zero;
                    znet.m_players[i] = info;
                }
            }
        }

        /// <summary>
        /// Immediately removes any active EnemyHud entries belonging to Hiders or Spectators.
        /// </summary>
        public static void PurgeHiderEnemyHuds()
        {
            EnemyHud instance = EnemyHud.instance;
            if (instance == null || instance.m_huds == null || instance.m_huds.Count == 0)
            {
                return;
            }

            s_hudRemovalBuffer.Clear();
            foreach (KeyValuePair<Character, EnemyHud.HudData> kvp in instance.m_huds)
            {
                Character c = kvp.Key;
                if (c == null || ShouldHideEnemyHud(c))
                {
                    s_hudRemovalBuffer.Add(c);
                }
            }

            for (int i = 0; i < s_hudRemovalBuffer.Count; i++)
            {
                Character key = s_hudRemovalBuffer[i];
                if (instance.m_huds.TryGetValue(key, out EnemyHud.HudData hudData))
                {
                    if (hudData != null && hudData.m_gui != null)
                    {
                        UnityEngine.Object.Destroy(hudData.m_gui);
                    }

                    instance.m_huds.Remove(key);
                }
            }

            s_hudRemovalBuffer.Clear();
        }

        // -----------------------------------------------------------------
        // 1. EnemyHud Nameplates & Health Bars
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(EnemyHud), nameof(EnemyHud.TestShow), new[] { typeof(Character), typeof(bool) })]
        [HarmonyPrefix]
        private static bool EnemyHud_TestShow_Prefix(Character c, ref bool __result)
        {
            if (ShouldHideEnemyHud(c))
            {
                __result = false;
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(EnemyHud), nameof(EnemyHud.ShowHud), new[] { typeof(Character), typeof(bool) })]
        [HarmonyPrefix]
        private static bool EnemyHud_ShowHud_Prefix(Character c)
        {
            return !ShouldHideEnemyHud(c);
        }

        [HarmonyPatch(typeof(EnemyHud), nameof(EnemyHud.UpdateHuds), new[] { typeof(Player), typeof(Sadle), typeof(float) })]
        [HarmonyPrefix]
        private static void EnemyHud_UpdateHuds_Prefix()
        {
            if (!PropHuntState.IsInMatch)
            {
                _nextPurgeTime = 0f;
                return;
            }

            float now = Time.unscaledTime;
            if (now >= _nextPurgeTime)
            {
                _nextPurgeTime = now + EnemyHudPurgeIntervalSeconds;
                PurgeHiderEnemyHuds();
            }
        }

        // -----------------------------------------------------------------
        // 2. Minimap Pins & ZNet Player List
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(ZNet), nameof(ZNet.SetPublicReferencePosition), new[] { typeof(bool) })]
        [HarmonyPrefix]
        private static void ZNet_SetPublicReferencePosition_Prefix(ref bool pub)
        {
            if (PropHuntState.IsRoundActive)
            {
                pub = false;
            }
        }

        [HarmonyPatch(typeof(ZNet), nameof(ZNet.UpdatePlayerList), new Type[0])]
        [HarmonyPostfix]
        private static void ZNet_UpdatePlayerList_Postfix(ZNet __instance)
        {
            ScrubPlayerList(__instance);
        }

        [HarmonyPatch(typeof(ZNet), nameof(ZNet.RPC_PlayerList), new[] { typeof(ZRpc), typeof(ZPackage) })]
        [HarmonyPostfix]
        private static void ZNet_RPC_PlayerList_Postfix(ZNet __instance)
        {
            ScrubPlayerList(__instance);
        }

        // -----------------------------------------------------------------
        // 3. Footsteps, Landing Puffs & Environmental Status VFX
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(FootStep), nameof(FootStep.OnFoot), new[] { typeof(Transform) })]
        [HarmonyPrefix]
        private static bool FootStep_OnFoot_Prefix(FootStep __instance)
        {
            if (!PropHuntState.IsInMatch || __instance == null)
            {
                return true;
            }

            Character owner = __instance.m_character != null ? __instance.m_character : __instance.GetComponent<Character>();
            return !ShouldSuppressWorldLeaks(owner);
        }

        [HarmonyPatch(typeof(FootStep), nameof(FootStep.OnLand), new[] { typeof(Vector3) })]
        [HarmonyPrefix]
        private static bool FootStep_OnLand_Prefix(FootStep __instance)
        {
            if (!PropHuntState.IsInMatch || __instance == null)
            {
                return true;
            }

            Character owner = __instance.m_character != null ? __instance.m_character : __instance.GetComponent<Character>();
            return !ShouldSuppressWorldLeaks(owner);
        }

        [HarmonyPatch(typeof(FootStep), nameof(FootStep.RPC_Step), new[] { typeof(long), typeof(int), typeof(Vector3) })]
        [HarmonyPrefix]
        private static bool FootStep_RPC_Step_Prefix(FootStep __instance)
        {
            if (!PropHuntState.IsInMatch || __instance == null)
            {
                return true;
            }

            Character owner = __instance.m_character != null ? __instance.m_character : __instance.GetComponent<Character>();
            return !ShouldSuppressWorldLeaks(owner);
        }

        [HarmonyPatch(typeof(Character), nameof(Character.ForceJump), new[] { typeof(Vector3), typeof(bool) })]
        [HarmonyPrefix]
        private static void Character_ForceJump_Prefix(Character __instance, ref bool effects)
        {
            if (ShouldSuppressWorldLeaks(__instance))
            {
                effects = false;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.UpdateEnvStatusEffects), new[] { typeof(float) })]
        [HarmonyPrefix]
        private static bool Player_UpdateEnvStatusEffects_Prefix(Player __instance)
        {
            return !ShouldSuppressWorldLeaks(__instance);
        }

        // -----------------------------------------------------------------
        // 4. Mob Aggro / Targeting
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(BaseAI), nameof(BaseAI.IsEnemy), new[] { typeof(Character), typeof(Character) })]
        [HarmonyPrefix]
        private static bool BaseAI_IsEnemy_Prefix(Character a, Character b, ref bool __result)
        {
            if (!PropHuntState.IsInMatch)
            {
                return true;
            }

            if ((a is Player pa && IsHiddenFromAi(pa)) ||
                (b is Player pb && IsHiddenFromAi(pb)))
            {
                __result = false;
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(BaseAI), nameof(BaseAI.FindEnemy), new Type[0])]
        [HarmonyPostfix]
        private static void BaseAI_FindEnemy_Postfix(BaseAI __instance, ref Character __result)
        {
            if (!PropHuntState.IsInMatch || __result == null)
            {
                return;
            }

            if ((__result is Player p && IsHiddenFromAi(p)) ||
                (__instance != null && __instance.transform.position.y >= PropHuntState.SkyArenaMinAltitudeY))
            {
                __result = null;
            }
        }

        // -----------------------------------------------------------------
        // 5. Noise Emission
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(Character), nameof(Character.AddNoise), new[] { typeof(float) })]
        [HarmonyPrefix]
        private static bool Character_AddNoise_Prefix(Character __instance)
        {
            return !ShouldSuppressWorldLeaks(__instance);
        }

        [HarmonyPatch(typeof(Character), nameof(Character.RPC_AddNoise), new[] { typeof(long), typeof(float) })]
        [HarmonyPrefix]
        private static bool Character_RPC_AddNoise_Prefix(Character __instance)
        {
            return !ShouldSuppressWorldLeaks(__instance);
        }

        // -----------------------------------------------------------------
        // 6. Wisplight, Continuous Water/Slide VFX, Breath, Chat Bubbles, Pings & Minimap Explore
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(SE_Demister), nameof(SE_Demister.UpdateStatusEffect), new[] { typeof(float) })]
        [HarmonyPostfix]
        private static void SE_Demister_UpdateStatusEffect_Postfix(SE_Demister __instance)
        {
            if (__instance != null && __instance.m_ballInstance != null && __instance.m_character != null)
            {
                bool hide = ShouldSuppressWorldLeaks(__instance.m_character);
                if (__instance.m_ballInstance.activeSelf == hide)
                {
                    __instance.m_ballInstance.SetActive(!hide);
                }
            }
        }

        [HarmonyPatch(typeof(Character), nameof(Character.UpdateContinousEffects), new Type[0])]
        [HarmonyPrefix]
        private static bool Character_UpdateContinousEffects_Prefix(Character __instance)
        {
            if (!ShouldSuppressWorldLeaks(__instance))
            {
                return true;
            }

            if (__instance.m_waterEffects_instances != null)
            {
                foreach (GameObject fx in __instance.m_waterEffects_instances)
                {
                    if (fx != null && fx.activeSelf)
                    {
                        fx.SetActive(false);
                    }
                }
            }

            if (__instance.m_slideEffects_instances != null)
            {
                foreach (GameObject fx in __instance.m_slideEffects_instances)
                {
                    if (fx != null && fx.activeSelf)
                    {
                        fx.SetActive(false);
                    }
                }
            }

            return false;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.UpdateBreathParticles), new[] { typeof(float) })]
        [HarmonyPrefix]
        private static bool Player_UpdateBreathParticles_Prefix(Player __instance)
        {
            return !ShouldSuppressWorldLeaks(__instance);
        }

        [HarmonyPatch(typeof(Chat), nameof(Chat.OnNewChatMessage), new[] { typeof(GameObject), typeof(long), typeof(Vector3), typeof(Talker.Type), typeof(UserInfo), typeof(string) })]
        [HarmonyPrefix]
        private static void Chat_OnNewChatMessage_Prefix(
            ref GameObject go,
            [HarmonyArgument(1)] long senderID,
            ref Vector3 pos,
            [HarmonyArgument(3)] ref Talker.Type type,
            [HarmonyArgument(4)] UserInfo sender)
        {
            if (!PropHuntState.IsRoundActive)
            {
                return;
            }

            bool isHiddenParticipant = false;
            Player p = go != null ? go.GetComponent<Player>() : null;
            if (p != null)
            {
                isHiddenParticipant = IsHiderOrSpectator(p);
            }
            else
            {
                string senderName = !object.ReferenceEquals(sender, null) ? sender.Name : null;

                if (ZNet.instance != null && ZNet.instance.m_players != null)
                {
                    List<ZNet.PlayerInfo> netPlayers = ZNet.instance.m_players;
                    for (int i = 0; i < netPlayers.Count; i++)
                    {
                        ZNet.PlayerInfo info = netPlayers[i];
                        bool matchesSenderId = senderID != 0L && info.m_characterID.UserID == senderID;
                        bool matchesName = !string.IsNullOrEmpty(senderName) &&
                                           string.Equals(info.m_name, senderName, StringComparison.Ordinal);
                        if ((matchesSenderId || matchesName) && StealthHelpers.IsHiderOrSpectatorInfo(in info))
                        {
                            isHiddenParticipant = true;
                            break;
                        }
                    }
                }

                if (!isHiddenParticipant && !string.IsNullOrEmpty(senderName))
                {
                    List<Player> allPlayers = Player.GetAllPlayers();
                    if (allPlayers != null)
                    {
                        for (int i = 0; i < allPlayers.Count; i++)
                        {
                            Player candidate = allPlayers[i];
                            if (candidate != null &&
                                string.Equals(candidate.GetPlayerName(), senderName, StringComparison.Ordinal) &&
                                IsHiderOrSpectator(candidate))
                            {
                                isHiddenParticipant = true;
                                break;
                            }
                        }
                    }
                }
            }

            if (isHiddenParticipant)
            {
                go = null;
                pos = Vector3.zero;
                if (type == Talker.Type.Shout)
                {
                    type = Talker.Type.Normal;
                }
            }
        }

        [HarmonyPatch(typeof(Chat), nameof(Chat.SendPing), new[] { typeof(Vector3) })]
        [HarmonyPrefix]
        private static bool Chat_SendPing_Prefix()
        {
            return !(PropHuntState.IsRoundActive && PropHuntState.IsLocalParticipant);
        }

        [HarmonyPatch(typeof(Minimap), nameof(Minimap.UpdateExplore), new[] { typeof(float), typeof(Player) })]
        [HarmonyPrefix]
        private static bool Minimap_UpdateExplore_Prefix()
        {
            return !PropHuntState.IsLocalParticipant;
        }
    }
}
