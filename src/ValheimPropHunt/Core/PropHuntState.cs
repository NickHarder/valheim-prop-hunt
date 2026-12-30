using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValheimPropHunt.Core
{
    public static class PropHuntState
    {
        public const int PropFlagFireplaceBurning = 1;
        public const int PropFlagPetrified = 2;
        public const float SkyArenaMinAltitudeY = 5450f;
        public const float ForsakenReadyThreshold = 99.5f;
        public const int DecoyTagPractice = 1;
        public const int DecoyTagHiderClone = 2;
        private const string CrossModActiveGamemodeKey = "ValheimPartyMods.ActiveGamemode";
        private const string CrossModPropHuntToken = "PropHunt";

        public static readonly int HashRole = "ph_role".GetStableHashCode();
        public static readonly int HashDisguiseHash = "ph_disguiseHash".GetStableHashCode();
        public static readonly int HashLockedYaw = "ph_lockedYaw".GetStableHashCode();
        public static readonly int HashPosLocked = "ph_posLocked".GetStableHashCode();
        public static readonly int HashAlive = "ph_alive".GetStableHashCode();
        public static readonly int HashHoverText = "ph_hoverText".GetStableHashCode();
        public static readonly int HashScaleHint = "ph_scaleHint".GetStableHashCode();
        public static readonly int HashArenaTag = "ph_arenaTag".GetStableHashCode();
        public static readonly int HashPropFlags = "ph_propFlags".GetStableHashCode();
        public static readonly int HashDecoyTag = "ph_decoy".GetStableHashCode();
        public static readonly int HashDecoyOwner = "ph_decoyOwner".GetStableHashCode();
        public static readonly int HashGuessWhoVariant = "ph_gw_variant".GetStableHashCode();

        private static readonly Dictionary<long, PlayerRole> SyncedRolesByPlayerId = new Dictionary<long, PlayerRole>();
        public static readonly Dictionary<long, byte> SyncedGuessWhoHiderVariants = new Dictionary<long, byte>();

        public static PropHuntPhase CurrentPhase { get; set; } = PropHuntPhase.Lobby;
        public static MatchMode CurrentMode { get; set; } = MatchMode.Standard;
        public static float PhaseRemainingSec { get; set; }
        public static int RoundNumber { get; set; }
        public static int HidersAlive { get; set; }
        public static int SeekersCount { get; set; }
        public static int ActiveArenaIndex { get; set; }
        public static string ActiveArenaName { get; set; } = string.Empty;
        public static Vector3 ArenaOrigin { get; set; } = Vector3.zero;
        public static Vector3 SeekerSpawnPos { get; set; } = Vector3.zero;
        public static Vector3 HiderSpawnPos { get; set; } = Vector3.zero;
        public static float ActiveArenaRadius { get; set; } = 32f;
        public static bool IsOpenWorldMatch { get; set; }
        public static int DecoysRemaining { get; set; }
        public static int DecoysTotal { get; set; }
        public static float TauntSpeedBurstUntil { get; set; }
        public static float SmokeSpeedBurstUntil { get; set; }
        public static int LocalDecoyCharges { get; set; }
        public static int LocalSmokeCharges { get; set; }
        public static float OverdriveWindowSec { get; set; } = 30f;
        public static bool AutoChainRounds { get; set; }
        public static WinningTeam LastWinningTeam { get; set; } = WinningTeam.Draw;
        public static string LastRoundSummary { get; set; } = string.Empty;
        public static SeekerLoadoutClass LocalSeekerLoadout { get; set; } = SeekerLoadoutClass.WardenSword;
        public static SeekerUtilityType LocalSeekerUtility { get; set; } = SeekerUtilityType.FrostTagBow;
        public static float LocalUtilityCooldownUntil { get; set; }
        public static int LocalDisguiseSwapsUsed { get; set; }
        public static float PropRouletteNextMorphSec { get; set; }
        public static float FreezeRescueProgress01 { get; set; }
        public static IReadOnlyList<string> ServerAvailableArenas { get; set; } = Array.Empty<string>();
        public static IReadOnlyList<string> ServerAvailableProfiles { get; set; } = Array.Empty<string>();
        public static string LobbySelectedArena { get; set; } = string.Empty;
        public static bool IsLocalSpectatingLateJoin { get; set; }
        public static bool IsStormRingActive { get; set; }
        public static Vector3 StormRingCenter { get; set; } = Vector3.zero;
        public static float StormRingRadius { get; set; }
        public static float LocalForsakenCharge { get; set; }
        public static float LocalForsakenActiveRemaining { get; set; }
        public static float LocalMeadBuffRemaining { get; set; }
        public static string LocalMeadBuffLabel { get; set; } = string.Empty;
        public static float LocalPortalCooldownRemaining { get; set; }
        public static bool LocalMeadIsLightfoot { get; set; }
        public static int LocalGuessWhoTasksCompleted { get; set; }
        public static int LocalGuessWhoTasksTotal { get; set; }
        public static float LocalGuessWhoSwapCooldownRemaining { get; set; }
        public static int LocalGuessWhoVariantId { get; set; }
        public static float LocalBeehiveDistractionRemaining { get; set; }
        public static float LocalMirageSwapCooldownRemaining { get; set; }
        public static float LocalWardBellCooldownRemaining { get; set; }
        public static bool LocalHearthDryActive { get; set; }

        public static void SetServerAvailableProfiles(string csv)
        {
            if (string.IsNullOrWhiteSpace(csv))
            {
                ServerAvailableProfiles = Array.Empty<string>();
                return;
            }

            string[] rawParts = csv.Split(',');
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<string>(Math.Min(rawParts.Length, 64));
            for (int i = 0; i < rawParts.Length && list.Count < 64; i++)
            {
                string trimmed = rawParts[i]?.Trim();
                if (!string.IsNullOrEmpty(trimmed) && seen.Add(trimmed))
                {
                    list.Add(trimmed);
                }
            }

            ServerAvailableProfiles = list.Count == 0
                ? (IReadOnlyList<string>)Array.Empty<string>()
                : list.AsReadOnly();
        }

        public static string GetServerAvailableProfilesCsv()
        {
            IReadOnlyList<string> profiles = ServerAvailableProfiles;
            if (profiles == null || profiles.Count == 0)
            {
                return string.Empty;
            }

            return string.Join(",", profiles);
        }

        public static void SetGuessWhoVariant(long playerId, byte variantId)
        {
            if (playerId == 0L)
            {
                return;
            }

            byte clamped = (byte)Mathf.Clamp(variantId, 0, 5);
            SyncedGuessWhoHiderVariants[playerId] = clamped;

            Player local = Player.m_localPlayer;
            if (local != null && local.GetPlayerID() == playerId)
            {
                LocalGuessWhoVariantId = clamped;
                ZDO zdo = GetOwnedZdo(local);
                if (zdo != null && zdo.GetInt(HashGuessWhoVariant, -1) != clamped)
                {
                    zdo.Set(HashGuessWhoVariant, (int)clamped);
                }
            }
        }

        public static void SetGuessWhoVariant(Player player, byte variantId)
        {
            if (player == null)
            {
                return;
            }

            byte clamped = (byte)Mathf.Clamp(variantId, 0, 5);
            long playerId = player.GetPlayerID();
            if (playerId != 0L)
            {
                SyncedGuessWhoHiderVariants[playerId] = clamped;
            }

            if (player == Player.m_localPlayer)
            {
                LocalGuessWhoVariantId = clamped;
            }

            ZDO zdo = GetOwnedZdo(player);
            if (zdo != null && zdo.GetInt(HashGuessWhoVariant, -1) != clamped)
            {
                zdo.Set(HashGuessWhoVariant, (int)clamped);
            }
        }

        public static void SetSyncedGuessWhoVariants(IReadOnlyDictionary<long, byte> map)
        {
            SyncedGuessWhoHiderVariants.Clear();
            if (map == null || map.Count == 0)
            {
                return;
            }

            foreach (KeyValuePair<long, byte> kv in map)
            {
                SetGuessWhoVariant(kv.Key, kv.Value);
            }
        }

        public static bool TryGetGuessWhoVariant(long playerId, out byte variantId)
        {
            if (playerId != 0L && SyncedGuessWhoHiderVariants.TryGetValue(playerId, out variantId))
            {
                return true;
            }

            variantId = 0;
            return false;
        }

        public static bool TryGetGuessWhoVariant(Player player, out byte variantId)
        {
            variantId = 0;
            if (player == null)
            {
                return false;
            }

            long playerId = player.GetPlayerID();
            if (playerId != 0L && SyncedGuessWhoHiderVariants.TryGetValue(playerId, out byte synced))
            {
                variantId = (byte)Mathf.Clamp(synced, 0, 5);
                return true;
            }

            ZDO zdo = GetValidZdo(player);
            if (zdo != null)
            {
                int raw = zdo.GetInt(HashGuessWhoVariant, -1);
                if (raw >= 0)
                {
                    variantId = (byte)Mathf.Clamp(raw, 0, 5);
                    return true;
                }
            }

            if (player == Player.m_localPlayer)
            {
                variantId = (byte)Mathf.Clamp(LocalGuessWhoVariantId, 0, 5);
                return true;
            }

            return false;
        }

        public static byte GetGuessWhoVariant(Player player)
        {
            return TryGetGuessWhoVariant(player, out byte variantId) ? variantId : (byte)0;
        }

        public static void ClearGuessWhoVariants()
        {
            SyncedGuessWhoHiderVariants.Clear();
        }

        public static void SetCrossModActiveFlag(bool active)
        {
            if (active)
            {
                AppDomain.CurrentDomain.SetData(CrossModActiveGamemodeKey, CrossModPropHuntToken);
            }
            else
            {
                string current = AppDomain.CurrentDomain.GetData(CrossModActiveGamemodeKey) as string;
                if (string.Equals(current, CrossModPropHuntToken, StringComparison.Ordinal))
                {
                    AppDomain.CurrentDomain.SetData(CrossModActiveGamemodeKey, null);
                }
            }
        }

        public static bool IsOtherPartyModActive(out string otherMod)
        {
            string current = AppDomain.CurrentDomain.GetData(CrossModActiveGamemodeKey) as string;
            if (!string.IsNullOrWhiteSpace(current) &&
                !string.Equals(current, CrossModPropHuntToken, StringComparison.Ordinal))
            {
                otherMod = current;
                return true;
            }

            otherMod = string.Empty;
            return false;
        }

        public static bool IsInMatch => CurrentPhase != PropHuntPhase.Lobby;
        public static bool IsMatchActive => IsInMatch;
        public static bool IsRoundActive => CurrentPhase == PropHuntPhase.PreHide || CurrentPhase == PropHuntPhase.ActiveHunt;
        public static bool IsActiveHunt => CurrentPhase == PropHuntPhase.ActiveHunt;
        public static bool IsHuntOverdrive => CurrentPhase == PropHuntPhase.ActiveHunt && OverdriveWindowSec > 0f && PhaseRemainingSec > 0f && PhaseRemainingSec <= OverdriveWindowSec;

        public static PlayerRole LocalRole => Player.m_localPlayer != null ? GetRole(Player.m_localPlayer) : PlayerRole.None;
        public static bool IsLocalParticipant => IsInMatch && Player.m_localPlayer != null && GetRole(Player.m_localPlayer) != PlayerRole.None;
        public static bool IsLocalDisguised => Player.m_localPlayer != null && IsDisguised(Player.m_localPlayer);
        public static bool IsLocalHider => Player.m_localPlayer != null && GetRole(Player.m_localPlayer) == PlayerRole.Hider;
        public static bool IsLocalSeeker => Player.m_localPlayer != null && GetRole(Player.m_localPlayer) == PlayerRole.Seeker;
        public static bool IsLocalSpectator => Player.m_localPlayer != null && GetRole(Player.m_localPlayer) == PlayerRole.Spectator;

        public static bool IsParticipant(Player player) => IsInMatch && player != null && GetRole(player) != PlayerRole.None;

        public static bool IsParticipant(Character character) => character is Player p && IsParticipant(p);

        public static string RoleToString(PlayerRole role)
        {
            switch (role)
            {
                case PlayerRole.Hider:
                    return "Hider";
                case PlayerRole.Seeker:
                    return "Seeker";
                case PlayerRole.Spectator:
                    return "Spectator";
                default:
                    return "Observer";
            }
        }

        public static PlayerRole GetRole(Player player)
        {
            if (player == null || !IsInMatch)
            {
                return PlayerRole.None;
            }

            ZDO zdo = GetValidZdo(player);
            long playerId = player.GetPlayerID();
            if (playerId != 0L &&
                SyncedRolesByPlayerId.TryGetValue(playerId, out PlayerRole syncedRole) &&
                syncedRole != PlayerRole.None)
            {
                if (zdo != null && zdo.GetInt(HashRole, -1) == (int)PlayerRole.Spectator)
                {
                    return PlayerRole.Spectator;
                }

                return syncedRole;
            }

            if (zdo != null)
            {
                int raw = zdo.GetInt(HashRole, -1);
                if (raw >= (int)PlayerRole.Hider && raw <= (int)PlayerRole.Spectator)
                {
                    return (PlayerRole)raw;
                }
            }

            return PlayerRole.None;
        }

        public static PlayerRole GetRole(Character character)
        {
            return character is Player player ? GetRole(player) : PlayerRole.None;
        }

        public static void SetRole(Player player, PlayerRole role)
        {
            if (player == null)
            {
                return;
            }

            long playerId = player.GetPlayerID();
            if (playerId != 0L)
            {
                SyncedRolesByPlayerId[playerId] = role;
            }

            ZDO zdo = GetOwnedZdo(player);
            if (zdo != null && zdo.GetInt(HashRole, -1) != (int)role)
            {
                zdo.Set(HashRole, (int)role);
            }
        }

        public static void SetSyncedRole(long playerId, PlayerRole role)
        {
            if (playerId == 0L)
            {
                return;
            }

            SyncedRolesByPlayerId[playerId] = role;

            Player local = Player.m_localPlayer;
            if (local != null &&
                local.GetPlayerID() == playerId &&
                !ValheimPropHunt.Combat.SpectatorDeathPatches.IsInfectedConverting(local))
            {
                ZDO zdo = GetOwnedZdo(local);
                if (zdo != null && zdo.GetInt(HashRole, -1) != (int)role)
                {
                    zdo.Set(HashRole, (int)role);
                }
            }
        }

        public static int GetDisguiseHash(Player player)
        {
            ZDO zdo = GetValidZdo(player);
            return zdo != null ? zdo.GetInt(HashDisguiseHash, 0) : 0;
        }

        public static void SetDisguiseHash(Player player, int prefabHash)
        {
            ZDO zdo = GetOwnedZdo(player);
            if (zdo != null)
            {
                zdo.Set(HashDisguiseHash, prefabHash);
            }
        }

        public static bool IsDisguised(Player player)
        {
            if (player == null || !IsRoundActive)
            {
                return false;
            }

            return GetRole(player) == PlayerRole.Hider && GetDisguiseHash(player) != 0;
        }

        public static bool IsDisguised(Character character)
        {
            return character is Player player && IsDisguised(player);
        }

        public static float GetLockedYaw(Player player)
        {
            ZDO zdo = GetValidZdo(player);
            if (zdo != null)
            {
                return zdo.GetFloat(HashLockedYaw, player != null ? player.transform.eulerAngles.y : 0f);
            }

            return player != null ? player.transform.eulerAngles.y : 0f;
        }

        public static void SetLockedYaw(Player player, float yaw)
        {
            ZDO zdo = GetOwnedZdo(player);
            if (zdo != null)
            {
                float norm = Mathf.Repeat(yaw, 360f);
                float existing = zdo.GetFloat(HashLockedYaw, -999f);
                if (existing < 0f || Mathf.Abs(Mathf.DeltaAngle(existing, norm)) >= 0.05f)
                {
                    zdo.Set(HashLockedYaw, norm);
                }
            }
        }

        public static bool IsPositionLocked(Player player)
        {
            if (player == null || !IsRoundActive)
            {
                return false;
            }

            ZDO zdo = GetValidZdo(player);
            return zdo != null && zdo.GetBool(HashPosLocked, false);
        }

        public static void SetPositionLocked(Player player, bool locked)
        {
            ZDO zdo = GetOwnedZdo(player);
            if (zdo != null)
            {
                zdo.Set(HashPosLocked, locked);
            }
        }

        public static bool IsAlive(Player player)
        {
            if (player == null)
            {
                return false;
            }

            ZDO zdo = GetValidZdo(player);
            if (zdo != null)
            {
                return zdo.GetBool(HashAlive, !player.IsDead());
            }

            return !player.IsDead();
        }

        public static void SetAlive(Player player, bool alive)
        {
            ZDO zdo = GetOwnedZdo(player);
            if (zdo != null)
            {
                zdo.Set(HashAlive, alive);
            }
        }

        public static string GetHoverText(Player player)
        {
            ZDO zdo = GetValidZdo(player);
            return zdo != null ? zdo.GetString(HashHoverText, string.Empty) : string.Empty;
        }

        public static void SetHoverText(Player player, string hoverText)
        {
            ZDO zdo = GetOwnedZdo(player);
            if (zdo != null)
            {
                zdo.Set(HashHoverText, hoverText ?? string.Empty);
            }
        }

        public static float GetScaleHint(Player player)
        {
            ZDO zdo = GetValidZdo(player);
            return zdo != null ? zdo.GetFloat(HashScaleHint, 1f) : 1f;
        }

        public static void SetScaleHint(Player player, float scaleHint)
        {
            ZDO zdo = GetOwnedZdo(player);
            if (zdo != null)
            {
                zdo.Set(HashScaleHint, Mathf.Clamp(scaleHint, 0.25f, 3f));
            }
        }

        public static int GetPropFlags(Player player)
        {
            ZDO zdo = GetValidZdo(player);
            return zdo != null ? zdo.GetInt(HashPropFlags, PropFlagFireplaceBurning) : PropFlagFireplaceBurning;
        }

        public static void SetPropFlags(Player player, int flags)
        {
            ZDO zdo = GetOwnedZdo(player);
            if (zdo != null)
            {
                zdo.Set(HashPropFlags, flags);
            }
        }

        public static bool IsPlayerPetrified(Player player)
        {
            return player != null &&
                   IsRoundActive &&
                   GetRole(player) == PlayerRole.Hider &&
                   (GetPropFlags(player) & PropFlagPetrified) != 0;
        }

        public static void SetPlayerPetrified(Player player, bool petrified)
        {
            if (player == null)
            {
                return;
            }

            int flags = GetPropFlags(player);
            int nextFlags = petrified
                ? (flags | PropFlagPetrified)
                : (flags & ~PropFlagPetrified);
            SetPropFlags(player, nextFlags);
        }

        public static void ResetWorldSession()
        {
            RoundNumber = 0;
            ActiveArenaIndex = 0;
            ArenaOrigin = Vector3.zero;
            HiderSpawnPos = Vector3.zero;
            SeekerSpawnPos = Vector3.zero;
            AutoChainRounds = false;
            ServerAvailableArenas = Array.Empty<string>();
            ServerAvailableProfiles = Array.Empty<string>();
            LobbySelectedArena = string.Empty;
            ClearGuessWhoVariants();
            ResetAllState();
        }

        public static void ResetAllState()
        {
            CurrentPhase = PropHuntPhase.Lobby;
            CurrentMode = MatchMode.Standard;
            PhaseRemainingSec = 0f;
            HidersAlive = 0;
            SeekersCount = 0;
            ActiveArenaName = string.Empty;
            SeekerSpawnPos = Vector3.zero;
            HiderSpawnPos = Vector3.zero;
            ActiveArenaRadius = 32f;
            IsOpenWorldMatch = false;
            DecoysRemaining = 0;
            DecoysTotal = 0;
            TauntSpeedBurstUntil = 0f;
            SmokeSpeedBurstUntil = 0f;
            LocalDecoyCharges = 0;
            LocalSmokeCharges = 0;
            LocalUtilityCooldownUntil = 0f;
            LocalDisguiseSwapsUsed = 0;
            PropRouletteNextMorphSec = 0f;
            FreezeRescueProgress01 = 0f;
            LastWinningTeam = WinningTeam.Draw;
            LastRoundSummary = string.Empty;
            IsLocalSpectatingLateJoin = false;
            IsStormRingActive = false;
            StormRingCenter = Vector3.zero;
            StormRingRadius = 0f;
            LocalForsakenCharge = 0f;
            LocalForsakenActiveRemaining = 0f;
            LocalMeadBuffRemaining = 0f;
            LocalMeadBuffLabel = string.Empty;
            LocalPortalCooldownRemaining = 0f;
            LocalMeadIsLightfoot = false;
            LocalGuessWhoTasksCompleted = 0;
            LocalGuessWhoTasksTotal = 0;
            LocalGuessWhoSwapCooldownRemaining = 0f;
            LocalGuessWhoVariantId = 0;
            LocalBeehiveDistractionRemaining = 0f;
            LocalMirageSwapCooldownRemaining = 0f;
            LocalWardBellCooldownRemaining = 0f;
            LocalHearthDryActive = false;
            SetCrossModActiveFlag(false);
            SyncedRolesByPlayerId.Clear();
            ClearGuessWhoVariants();

            Player local = Player.m_localPlayer;
            if (local != null)
            {
                ZDO zdo = GetOwnedZdo(local);
                if (zdo != null)
                {
                    zdo.Set(HashRole, (int)PlayerRole.None);
                    zdo.Set(HashDisguiseHash, 0);
                    zdo.Set(HashPosLocked, false);
                    zdo.Set(HashAlive, true);
                    zdo.Set(HashHoverText, string.Empty);
                    zdo.Set(HashScaleHint, 1f);
                    zdo.Set(HashPropFlags, 0);
                    zdo.Set(HashGuessWhoVariant, -1);
                }
            }
        }

        private static ZDO GetValidZdo(Player player)
        {
            if (player == null || player.m_nview == null || !player.m_nview.IsValid())
            {
                return null;
            }

            return player.m_nview.GetZDO();
        }

        private static ZDO GetOwnedZdo(Player player)
        {
            ZDO zdo = GetValidZdo(player);
            if (zdo == null)
            {
                return null;
            }

            if (!zdo.IsOwner())
            {
                return null;
            }

            return zdo;
        }
    }
}
