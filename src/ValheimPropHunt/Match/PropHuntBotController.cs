using System;
using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.Rendering;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Disguise;
using ValheimPropHunt.Stealth;

namespace ValheimPropHunt.Match
{
    /// <summary>
    /// Zero-ZDO-leak AI Seeker Bot controller (server-authoritative AI + lightweight
    /// non-networked client visual proxies) and PracticeSeeker Arcade Target Hunt helpers.
    /// </summary>
    public static class PropHuntBotController
    {
        public sealed class BotSeekerAgent
        {
            public int BotId;
            public string DisplayName = string.Empty;
            public Vector3 Position;
            public float Yaw;
            public Vector3 TargetWaypoint;
            public float WaypointTimer;
            public float AttackCooldown;
            public float SwingAnimTimer;
            public float SlowUntilTime;
            public float StunUntilTime;
            public float MeadBoostUntilTime;
            public float MeadCooldownUntilTime;
            public float PortalWarpCooldownUntilTime;
            public Vector3 TauntInvestigatePos;
            public float TauntInvestigateUntil;
            public Vector3 InspectPropPos;
            public float InspectPropUntil;
            public float NextInspectPropTime;
            public Vector3 StuckAnchorPos;
            public float StuckWindowTimer;
            public float UnwedgeUntilTime;
            public float UnwedgeYawDeg;
            public int UnwedgeAttemptCount;
        }

        public sealed class BotHiderAgent
        {
            public int BotId;
            public string DisplayName = string.Empty;
            public int PropPrefabHash;
            public string PropDisplayName = string.Empty;
            public PropSizeTier PropTier;
            public Vector3 Position;
            public float Yaw;
            public float Health;
            public float MaxHealth;
            public bool Alive;
            public bool IsPetrified;
            public float FreezeThawProgress;
            public bool IsGuessWhoVillager;
            public byte GuessWhoVariantId;
            public Vector3 TargetWaypoint;
            public bool HasSettled;
            public bool IsFleeing;
            public float TauntCooldown;
            public float SmokeFleeCooldown;
            public float SlowUntilTime;
            public float AnkleBiterCooldown;
            public float PortalWarpCooldown;
            public float GuessWhoWanderTimer;
            public float GuessWhoSwapCooldown;
            public float CurrentHorizSpeed;
            public Vector3 StuckAnchorPos;
            public float StuckWindowTimer;
            public float UnwedgeUntilTime;
            public float UnwedgeYawDeg;
            public int UnwedgeAttemptCount;
        }

        public struct BotTargetInfo
        {
            public long PlayerId;
            public long PeerUid;
            public Vector3 Position;
        }

        public struct BotDecoyInfo
        {
            public ZDOID ZdoId;
            public long OwnerPlayerId;
            public Vector3 Position;
        }

        private sealed class ClientBotVisual
        {
            public int BotId;
            public VikingVisualCloneFactory.ClonedVikingVisual VikingVisual;
            public GameObject Root;
            public Transform BodyPivot;
            public Transform LeftArmPivot;
            public Transform SwordArmPivot;
            public Transform LeftLegPivot;
            public Transform RightLegPivot;
            public Renderer CloakRenderer;
            public Vector3 TargetPos;
            public float TargetYaw;
            public float SwingTimer;
            public bool WasSwinging;
            public float StridePhase;
            public float StunWobblePhase;
            public bool IsSlowed;
            public bool IsStunned;
        }

        private sealed class HiderWitnessRecord
        {
            public Vector3 LastPos;
            public float LastMovedTime;
            public int LastDisguiseHash;
            public float LastMorphTime;
            public bool Initialized;
        }

        private sealed class ClientHiderBotVisual
        {
            public int BotId;
            public int PropPrefabHash;
            public bool IsGuessWhoVillager;
            public byte GuessWhoVariantId;
            public bool IsPetrified;
            public VikingVisualCloneFactory.ClonedVikingVisual VikingVisual;
            public GameObject Root;
            public Transform PropHolder;
            public Vector3 TargetPos;
            public float TargetYaw;
            public float HopPhase;
            public float TauntBounceTimer;
            public float TauntSpinDirection = 1f;
        }

        private const int BotLosWallLayerMask = (1 << 0) | (1 << 10) | (1 << 11) | (1 << 15) | (1 << 20);
        private const int BotObstacleWhiskerMask = (1 << 0) | (1 << 10) | (1 << 15);
        private const int FloorRayMask = ~((1 << 9) | (1 << 26));
        private const float GuessWhoInnocentHitStunSec = 2.5f;
        private const float BotAnkleBiterRangeSq = 3.8f * 3.8f;
        private const float BotAnkleBiterCooldownSec = 14.0f;
        private const float BotPortalSenseRangeSq = 5.0f * 5.0f;
        private const float BotMeadSenseRangeSq = 5.0f * 5.0f;
        private const float BotPortalCooldownSec = 12.0f;
        private const float BotMeadCooldownSec = 25.0f;
        private const float BotMeadBoostDurationSec = 8.0f;

        private const float BaseSeekerSpeed = 5.8f;
        private const float InvestigateRadius = 9.0f;
        private const float ClosePropInspectionRangeSq = GroundedBotNavMath.ClosePropInspectionRangeMeters * GroundedBotNavMath.ClosePropInspectionRangeMeters;
        private const float WitnessedTauntMemorySec = GroundedBotNavMath.WitnessedTauntMemorySeconds;
        private const float WitnessedTauntRadiusSq = GroundedBotNavMath.WitnessedTauntRadiusMeters * GroundedBotNavMath.WitnessedTauntRadiusMeters;
        private const float BotTauntBounceDuration = 0.65f;
        private const float GreatHallHiderHalfX = GroundedBotNavMath.GreatHallHiderHalfX;
        private const float GreatHallHiderHalfZ = GroundedBotNavMath.GreatHallHiderHalfZ;
        private const float MeleeRange = 2.6f;
        private const float MeleeCooldownSec = 2.2f;
        private const float SwingAnimDurationSec = 0.45f;
        private const float TauntInvestigateDurationSec = 8.5f;
        private const float WaypointRefreshSec = 5.5f;
        private const float BoobyTrapSlowDurationSec = 1.5f;
        private const float BoobyTrapSlowMultiplier = 0.55f;
        private const float PracticeMimicPeriodicFleeSec = 12.0f;
        private const float PracticeMimicProximityFleeRadiusSq = 6.0f * 6.0f;
        private const float PracticeMimicProximityCooldownSec = 4.5f;
        private const float HiderBotScurrySpeed = 5.2f;
        private const float HiderBotFleeSpeed = 6.6f;
        private const float HiderBotDangerRadius = 4.2f;
        private const float HiderBotDangerRadiusSq = HiderBotDangerRadius * HiderBotDangerRadius;
        private const float HiderBotSmokeFleeCooldownSec = 10.0f;
        private const float HiderBotTauntMinSec = 18.0f;
        private const float HiderBotTauntMaxSec = 32.0f;
        private const float AnkleBiterBotRangeSq = 3.4f * 3.4f;

        public const float BotMeleeDamage = 35f;
        public static float EffectiveBotMeleeDamage => Mathf.Max(1f, PropHuntConfig.EffectiveSeekerMeleeDamage);

        private static readonly string[] BotNames =
        {
            "Bjorn-Bot",
            "Freya-Bot",
            "Ulf-Bot",
            "Astrid-Bot"
        };

        private static readonly string[] HiderBotNames =
        {
            "Sven-Prop",
            "Hilda-Prop",
            "Leif-Prop",
            "Ingrid-Prop",
            "Tor-Prop",
            "Sigrid-Prop"
        };

        private static readonly List<BotSeekerAgent> ServerBots = new List<BotSeekerAgent>(4);
        private static readonly List<BotHiderAgent> ServerHiderBots = new List<BotHiderAgent>(6);
        private static readonly List<BotTargetInfo> ScratchTargets = new List<BotTargetInfo>(16);
        private static readonly List<(long Id, Vector3 Pos, float Speed)> ScratchGuessWhoCandidates =
            new List<(long Id, Vector3 Pos, float Speed)>(24);
        private static readonly Dictionary<long, Vector3> LastObservedHiderPositions = new Dictionary<long, Vector3>(16);
        private static readonly Dictionary<long, HiderWitnessRecord> HiderWitnessByPlayerId = new Dictionary<long, HiderWitnessRecord>(16);
        private static readonly List<(Vector3 Pos, float Time)> RecentTauntNoises = new List<(Vector3, float)>(16);
        private static readonly List<Vector3> ScratchFrozenHumanPositions = new List<Vector3>(8);
        private static readonly List<BotDecoyInfo> TrackedDecoys = new List<BotDecoyInfo>(16);
        private static readonly List<Vector3> ActiveBotFermenterPositions = new List<Vector3>(4);
        private static bool _activeBotGadgetsEnabled;
        private static Vector3 _activeBotPortalA;
        private static Vector3 _activeBotPortalB;
        private static int _nextBotSeekerId = 10;
        private static int _nextBotHiderId = 10;
        private static readonly Dictionary<int, ClientBotVisual> ClientVisuals = new Dictionary<int, ClientBotVisual>();
        private static readonly Dictionary<int, ClientHiderBotVisual> ClientHiderVisuals = new Dictionary<int, ClientHiderBotVisual>();
        private static readonly HashSet<int> ScratchSeenBotIds = new HashSet<int>();
        private static readonly List<int> ScratchRemoveBotIds = new List<int>(8);
        private static readonly System.Random BotRng = new System.Random();

        private static PropTierFilter _activeHiderTierFilter = PropTierFilter.All;
        private static Vector3 _lastHiderArenaCenter;
        private static float _lastHiderArenaRadius = 24f;

        private static readonly int HashPrefabArmorStand = "armor_stand".GetStableHashCode();
        private static readonly int HashPrefabGuardStone = "guard_stone".GetStableHashCode();
        private static readonly int HashPrefabWoodChest = "piece_chest_wood".GetStableHashCode();
        private static readonly int HashPrefabBarrelChest = "piece_chest_barrel".GetStableHashCode();

        private static Material _matCloakNormal;
        private static Material _matCloakSlowed;
        private static Material _matAuraParticle;

        private static float _practiceFleeTimer;
        private static float _practiceProximityCooldown;

        public static int ActiveBotCount => ServerBots.Count;
        public static bool HasActiveBots => ServerBots.Count > 0;
        public static bool IsSoloBotMatch { get; private set; }
        public static IReadOnlyList<BotHiderAgent> ServerHiderAgents => ServerHiderBots;

        public static int AliveHiderBotCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < ServerHiderBots.Count; i++)
                {
                    if (ServerHiderBots[i].Alive)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public static int UnfrozenAliveHiderBotCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < ServerHiderBots.Count; i++)
                {
                    if (ServerHiderBots[i].Alive && !ServerHiderBots[i].IsPetrified)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public static bool HasAliveHiderBots => AliveHiderBotCount > 0;

        public static Action<List<BotTargetInfo>> OnPopulateBotTargets;
        public static Action<List<Vector3>> OnPopulateFrozenHumanHiderPositions;
        public static Action<BotSeekerAgent, BotTargetInfo> OnBotMeleeHitHider;
        public static Action<BotSeekerAgent, int, float> OnBotMeleeHitHiderBot;
        public static Action<BotSeekerAgent, byte, Vector3> OnBotMeleeHitGuessWhoNpc;
        public static Action<BotSeekerAgent, BotDecoyInfo> OnBotMeleeHitDecoy;
        public static Action<Vector3, int, float> OnHiderBotTaunt;
        public static Action<Vector3> OnHiderBotSmokePuff;
        public static Action<BotHiderAgent, Vector3> OnHiderBotAnkleBiterTackle;
        public static Action<Vector3, Vector3> OnBotPortalWarp;
        public static Action<BotHiderAgent> OnHiderBotThawed;
        public static Action<int, float, bool> OnClientUtilityHitHiderBot;

        public static void SetActiveArenaGadgetsServer(
            bool active,
            Vector3 portalA,
            Vector3 portalB,
            IReadOnlyList<Vector3> fermenters)
        {
            _activeBotGadgetsEnabled = active;
            _activeBotPortalA = active ? portalA : Vector3.zero;
            _activeBotPortalB = active ? portalB : Vector3.zero;
            ActiveBotFermenterPositions.Clear();
            if (active && fermenters != null)
            {
                for (int i = 0; i < fermenters.Count; i++)
                {
                    ActiveBotFermenterPositions.Add(fermenters[i]);
                }
            }
        }

        public static void SpawnBotsServer(
            int count,
            Vector3 seekerSpawn,
            Vector3 arenaCenter,
            float arenaRadius,
            bool soloAutoSpawn)
        {
            ClearBotsServer();

            int clampedCount = Mathf.Clamp(count, 0, 4);
            IsSoloBotMatch = soloAutoSpawn && clampedCount > 0;
            if (clampedCount <= 0)
            {
                return;
            }

            float safeRadius = Mathf.Max(8f, arenaRadius);
            for (int i = 0; i < clampedCount; i++)
            {
                float angle = (i * 90f + 25f) * Mathf.Deg2Rad;
                Vector3 spawnPos = seekerSpawn + new Vector3(Mathf.Cos(angle) * 0.9f, 0f, Mathf.Sin(angle) * 0.9f);
                spawnPos = SnapToArenaFloor(spawnPos, arenaCenter.y);

                Vector3 toCenter = arenaCenter - spawnPos;
                toCenter.y = 0f;
                float initialYaw = toCenter.sqrMagnitude > 0.01f
                    ? Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg
                    : 0f;

                var agent = new BotSeekerAgent
                {
                    BotId = i + 1,
                    DisplayName = BotNames[i % BotNames.Length],
                    Position = spawnPos,
                    Yaw = initialYaw,
                    TargetWaypoint = PickRandomWaypoint(arenaCenter, safeRadius),
                    WaypointTimer = WaypointRefreshSec,
                    AttackCooldown = 0.8f + i * 0.25f,
                    SwingAnimTimer = 0f,
                    SlowUntilTime = 0f,
                    StunUntilTime = 0f,
                    TauntInvestigatePos = Vector3.zero,
                    TauntInvestigateUntil = 0f,
                    StuckAnchorPos = spawnPos
                };

                ServerBots.Add(agent);
            }
        }

        public static void ClearBotsServer()
        {
            ServerBots.Clear();
            TrackedDecoys.Clear();
            LastObservedHiderPositions.Clear();
            HiderWitnessByPlayerId.Clear();
            RecentTauntNoises.Clear();
            IsSoloBotMatch = false;
            _practiceFleeTimer = 0f;
            _practiceProximityCooldown = 0f;
            _nextBotSeekerId = 10;
        }

        public static void ClearHiderBotsServer()
        {
            ServerHiderBots.Clear();
            _activeHiderTierFilter = PropTierFilter.All;
            _lastHiderArenaCenter = Vector3.zero;
            _lastHiderArenaRadius = 24f;
            _nextBotHiderId = 10;
        }

        public static void SpawnGuessWhoHiderBotsServer(
            int count,
            Vector3 arenaCenter,
            float arenaRadius)
        {
            ClearHiderBotsServer();

            int clampedCount = Mathf.Clamp(count, 0, 6);
            if (clampedCount <= 0)
            {
                return;
            }

            float safeRadius = Mathf.Max(8f, arenaRadius);
            _activeHiderTierFilter = PropTierFilter.All;
            _lastHiderArenaCenter = arenaCenter;
            _lastHiderArenaRadius = safeRadius;

            float maxHp = GetHiderBotMaxHpForTier(PropSizeTier.Medium);

            for (int i = 0; i < clampedCount; i++)
            {
                float spawnAngle = (i * (360f / clampedCount) + 27f) * Mathf.Deg2Rad;
                float spawnDist = Mathf.Min(safeRadius * 0.45f, 3.2f + (i % 3) * 1.4f);
                Vector3 spawnPos = new Vector3(
                    arenaCenter.x + Mathf.Cos(spawnAngle) * spawnDist,
                    arenaCenter.y,
                    arenaCenter.z + Mathf.Sin(spawnAngle) * spawnDist);
                spawnPos = SnapToArenaFloor(spawnPos, arenaCenter.y);

                Vector3 wanderSpot = PickRandomWaypoint(arenaCenter, safeRadius);
                Vector3 toSpot = wanderSpot - spawnPos;
                toSpot.y = 0f;
                float initialYaw = toSpot.sqrMagnitude > 0.01f
                    ? Mathf.Atan2(toSpot.x, toSpot.z) * Mathf.Rad2Deg
                    : (float)(BotRng.NextDouble() * 360.0);

                ServerHiderBots.Add(new BotHiderAgent
                {
                    BotId = i + 1,
                    DisplayName = HiderBotNames[i % HiderBotNames.Length],
                    PropPrefabHash = 0,
                    PropDisplayName = "Villager Impostor",
                    PropTier = PropSizeTier.Medium,
                    Position = spawnPos,
                    Yaw = initialYaw,
                    Health = maxHp,
                    MaxHealth = maxHp,
                    Alive = true,
                    IsPetrified = false,
                    IsGuessWhoVillager = true,
                    GuessWhoVariantId = (byte)((i + BotRng.Next(0, GuessWhoSimulation.VariantCount)) % GuessWhoSimulation.VariantCount),
                    TargetWaypoint = wanderSpot,
                    HasSettled = false,
                    IsFleeing = false,
                    TauntCooldown = NextHiderBotTauntDelay(),
                    SmokeFleeCooldown = 0f,
                    AnkleBiterCooldown = 0f,
                    PortalWarpCooldown = 0f,
                    GuessWhoWanderTimer = 1.5f + (float)BotRng.NextDouble() * 2.5f,
                    GuessWhoSwapCooldown = 4.0f,
                    StuckAnchorPos = spawnPos
                });
            }
        }

        public static bool TryFindNearestSeekerBotServer(
            Vector3 worldPos,
            float maxRangeMeters,
            out int botId,
            out string botName)
        {
            botId = 0;
            botName = string.Empty;
            if (ServerBots.Count == 0 || maxRangeMeters <= 0f)
            {
                return false;
            }

            float maxSq = maxRangeMeters * maxRangeMeters;
            float bestSq = float.MaxValue;
            BotSeekerAgent best = null;

            for (int i = 0; i < ServerBots.Count; i++)
            {
                BotSeekerAgent bot = ServerBots[i];
                if (bot == null)
                {
                    continue;
                }

                float dSq = HorizontalDistSq(bot.Position, worldPos);
                if (dSq <= maxSq && dSq < bestSq)
                {
                    bestSq = dSq;
                    best = bot;
                }
            }

            if (best == null)
            {
                return false;
            }

            botId = best.BotId;
            botName = best.DisplayName;
            return true;
        }

        public static bool ConvertSeekerBotToHiderBotServer(
            int seekerBotId,
            Vector3 spawnPos,
            Vector3 arenaCenter,
            float arenaRadius,
            PropTierFilter tierFilter)
        {
            int idx = -1;
            for (int i = 0; i < ServerBots.Count; i++)
            {
                if (ServerBots[i].BotId == seekerBotId)
                {
                    idx = i;
                    break;
                }
            }

            if (idx >= 0)
            {
                ServerBots.RemoveAt(idx);
            }

            float safeRadius = Mathf.Max(8f, arenaRadius);
            _activeHiderTierFilter = tierFilter;
            _lastHiderArenaCenter = arenaCenter;
            _lastHiderArenaRadius = safeRadius;

            PickCuratedPropForTierFilter(tierFilter, 0, out int propHash, out string propDisplayName, out PropSizeTier propTier);
            float maxHp = GetHiderBotMaxHpForTier(propTier);
            Vector3 startPos = SnapToArenaFloor(spawnPos.sqrMagnitude > 1f ? spawnPos : arenaCenter, arenaCenter.y);
            Vector3 hideSpot = PickTuckedOuterWaypoint(arenaCenter, safeRadius, startPos, null);

            int newId = ++_nextBotHiderId;
            ServerHiderBots.Add(new BotHiderAgent
            {
                BotId = newId,
                DisplayName = HiderBotNames[newId % HiderBotNames.Length],
                PropPrefabHash = propHash,
                PropDisplayName = propDisplayName,
                PropTier = propTier,
                Position = startPos,
                Yaw = (float)(BotRng.NextDouble() * 360.0),
                Health = maxHp,
                MaxHealth = maxHp,
                Alive = true,
                IsPetrified = false,
                IsGuessWhoVillager = false,
                TargetWaypoint = hideSpot,
                HasSettled = false,
                IsFleeing = true,
                TauntCooldown = NextHiderBotTauntDelay(),
                SmokeFleeCooldown = 2.0f,
                StuckAnchorPos = startPos
            });

            return true;
        }

        public static void SpawnReplacementSeekerBotServer(
            Vector3 seekerSpawn,
            Vector3 arenaCenter,
            float arenaRadius)
        {
            float safeRadius = Mathf.Max(8f, arenaRadius);
            Vector3 startPos = SnapToArenaFloor(seekerSpawn.sqrMagnitude > 1f ? seekerSpawn : arenaCenter, arenaCenter.y);
            int newId = ++_nextBotSeekerId;

            ServerBots.Add(new BotSeekerAgent
            {
                BotId = newId,
                DisplayName = BotNames[newId % BotNames.Length],
                Position = startPos,
                Yaw = 0f,
                TargetWaypoint = PickRandomWaypoint(arenaCenter, safeRadius),
                WaypointTimer = WaypointRefreshSec,
                AttackCooldown = 1.2f,
                SwingAnimTimer = 0f,
                SlowUntilTime = 0f,
                StunUntilTime = 0f,
                TauntInvestigatePos = Vector3.zero,
                TauntInvestigateUntil = 0f,
                StuckAnchorPos = startPos
            });
        }

        public static bool TryThawHiderBotServer(int botId)
        {
            for (int i = 0; i < ServerHiderBots.Count; i++)
            {
                BotHiderAgent bot = ServerHiderBots[i];
                if (bot.BotId == botId && bot.Alive && bot.IsPetrified)
                {
                    bot.IsPetrified = false;
                    bot.FreezeThawProgress = 0f;
                    bot.Health = Mathf.Max(bot.Health, bot.MaxHealth * 0.5f);
                    bot.IsFleeing = true;
                    bot.HasSettled = false;
                    bot.TargetWaypoint = PickTuckedOuterWaypoint(_lastHiderArenaCenter, _lastHiderArenaRadius, bot.Position, null);
                    OnHiderBotThawed?.Invoke(bot);
                    return true;
                }
            }

            return false;
        }

        public static void ClearAll()
        {
            ClearBotsServer();
            ClearHiderBotsServer();
            ClearClientBots();
            SetActiveArenaGadgetsServer(false, Vector3.zero, Vector3.zero, null);
        }

        public static int TriggerRouletteMorphForHiderBotsServer()
        {
            int morphed = 0;
            for (int i = 0; i < ServerHiderBots.Count; i++)
            {
                BotHiderAgent bot = ServerHiderBots[i];
                if (bot == null || !bot.Alive || bot.IsPetrified || bot.IsGuessWhoVillager)
                {
                    continue;
                }

                float oldMaxHp = Mathf.Max(1f, bot.MaxHealth);
                float hpRatio = Mathf.Clamp01(bot.Health / oldMaxHp);
                PickCuratedPropForTierFilter(
                    _activeHiderTierFilter,
                    bot.PropPrefabHash,
                    out int newHash,
                    out string newDisplayName,
                    out PropSizeTier newTier);
                float newMaxHp = GetHiderBotMaxHpForTier(newTier);
                bot.PropPrefabHash = newHash;
                bot.PropDisplayName = newDisplayName;
                bot.PropTier = newTier;
                bot.MaxHealth = newMaxHp;
                bot.Health = Mathf.Clamp(hpRatio * newMaxHp, 1f, newMaxHp);
                OnHiderBotSmokePuff?.Invoke(bot.Position);
                morphed++;
            }

            return morphed;
        }

        public static void SpawnHiderBotsServer(
            int count,
            Vector3 arenaCenter,
            float arenaRadius,
            PropTierFilter tierFilter)
        {
            ClearHiderBotsServer();

            int clampedCount = Mathf.Clamp(count, 0, 6);
            if (clampedCount <= 0)
            {
                return;
            }

            float safeRadius = Mathf.Max(8f, arenaRadius);
            _activeHiderTierFilter = tierFilter;
            _lastHiderArenaCenter = arenaCenter;
            _lastHiderArenaRadius = safeRadius;

            for (int i = 0; i < clampedCount; i++)
            {
                PickCuratedPropForTierFilter(tierFilter, 0, out int propHash, out string propDisplayName, out PropSizeTier propTier);
                float maxHp = GetHiderBotMaxHpForTier(propTier);

                float spawnAngle = (i * (360f / clampedCount) + 15f) * Mathf.Deg2Rad;
                float spawnDist = Mathf.Min(safeRadius * 0.22f, 2.2f + (i % 3) * 1.1f);
                Vector3 spawnPos = new Vector3(
                    arenaCenter.x + Mathf.Cos(spawnAngle) * spawnDist,
                    arenaCenter.y,
                    arenaCenter.z + Mathf.Sin(spawnAngle) * spawnDist);
                spawnPos = SnapToArenaFloor(spawnPos, arenaCenter.y);

                Vector3 hideSpot = PickTuckedOuterWaypoint(arenaCenter, safeRadius, spawnPos, null);
                Vector3 toSpot = hideSpot - spawnPos;
                toSpot.y = 0f;
                float initialYaw = toSpot.sqrMagnitude > 0.01f
                    ? Mathf.Atan2(toSpot.x, toSpot.z) * Mathf.Rad2Deg
                    : (float)(BotRng.NextDouble() * 360.0);

                ServerHiderBots.Add(new BotHiderAgent
                {
                    BotId = i + 1,
                    DisplayName = HiderBotNames[i % HiderBotNames.Length],
                    PropPrefabHash = propHash,
                    PropDisplayName = propDisplayName,
                    PropTier = propTier,
                    Position = spawnPos,
                    Yaw = initialYaw,
                    Health = maxHp,
                    MaxHealth = maxHp,
                    Alive = true,
                    TargetWaypoint = hideSpot,
                    HasSettled = false,
                    IsFleeing = false,
                    TauntCooldown = NextHiderBotTauntDelay(),
                    SmokeFleeCooldown = 0f,
                    StuckAnchorPos = spawnPos
                });
            }
        }

        public static void TickHiderBotsServer(
            float dt,
            Vector3 arenaCenter,
            float arenaRadius,
            List<Vector3> seekerPositions)
        {
            if (ServerHiderBots.Count == 0 || dt <= 0f)
            {
                return;
            }

            float safeRadius = Mathf.Max(8f, arenaRadius);
            _lastHiderArenaCenter = arenaCenter;
            _lastHiderArenaRadius = safeRadius;

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            float scurrySpeed = balance != null ? balance.BotHiderScurrySpeed : HiderBotScurrySpeed;
            float fleeSpeed = balance != null ? balance.BotHiderFleeSpeed : HiderBotFleeSpeed;
            float now = Time.unscaledTime;

            bool isPreHide = PropHuntState.CurrentPhase == PropHuntPhase.PreHide;
            bool isActiveHunt = PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt;
            bool isFreezeTag = PropHuntState.CurrentMode == MatchMode.FreezeTag;
            bool isAnkleBiterActive = isActiveHunt &&
                                      (PropHuntState.CurrentMode == MatchMode.HunterRevenge ||
                                       (PropHuntConfig.EffectiveAnkleBiterEnabled && PropHuntState.IsHuntOverdrive));
            float thawRadius = balance != null ? balance.FreezeTagThawRadiusMeters : 3.0f;
            float thawRadiusSq = thawRadius * thawRadius;
            float thawDuration = Mathf.Max(0.5f, balance != null ? balance.FreezeTagThawDurationSec : 2.0f);

            ScratchFrozenHumanPositions.Clear();
            if (isFreezeTag && isActiveHunt)
            {
                OnPopulateFrozenHumanHiderPositions?.Invoke(ScratchFrozenHumanPositions);
            }

            for (int i = 0; i < ServerHiderBots.Count; i++)
            {
                BotHiderAgent bot = ServerHiderBots[i];
                if (!bot.Alive)
                {
                    continue;
                }

                bot.SmokeFleeCooldown = Mathf.Max(0f, bot.SmokeFleeCooldown - dt);
                bot.AnkleBiterCooldown = Mathf.Max(0f, bot.AnkleBiterCooldown - dt);
                bot.PortalWarpCooldown = Mathf.Max(0f, bot.PortalWarpCooldown - dt);
                bot.GuessWhoSwapCooldown = Mathf.Max(0f, bot.GuessWhoSwapCooldown - dt);

                if (bot.IsPetrified)
                {
                    bot.CurrentHorizSpeed = 0f;
                    continue;
                }

                Vector3 prevPos = bot.Position;

                // Guess Who Villager Impostor AI: blend smoothly with crowd stroll & pauses
                // NEVER detonate smoke or change clothes right in front of Seekers at 4.2m!
                if (bot.IsGuessWhoVillager)
                {
                    bool dangerClose = false;
                    float nearestSeekerSq = float.MaxValue;
                    Vector3 nearestSeeker = Vector3.zero;
                    if (isActiveHunt && seekerPositions != null)
                    {
                        for (int s = 0; s < seekerPositions.Count; s++)
                        {
                            if (Mathf.Abs(bot.Position.y - seekerPositions[s].y) > 3.0f)
                            {
                                continue;
                            }

                            float dSq = HorizontalDistSq(bot.Position, seekerPositions[s]);
                            if (dSq < nearestSeekerSq)
                            {
                                nearestSeekerSq = dSq;
                                nearestSeeker = seekerPositions[s];
                            }
                        }

                        dangerClose = nearestSeekerSq <= HiderBotDangerRadiusSq;
                    }

                    if (dangerClose)
                    {
                        // Calmly stroll or jog-burst deeper into the crowd like a normal villager without smoke or costume change
                        if (bot.HasSettled || HorizontalDistSq(bot.TargetWaypoint, nearestSeeker) < 5.0f * 5.0f)
                        {
                            bot.TargetWaypoint = PickTuckedOuterWaypoint(arenaCenter, safeRadius, nearestSeeker, seekerPositions);
                            bot.HasSettled = false;
                            bot.IsFleeing = BotRng.NextDouble() < 0.35;
                        }
                    }
                    else if (bot.GuessWhoSwapCooldown <= 0f && nearestSeekerSq > 12.0f * 12.0f && BotRng.NextDouble() < 0.04 * dt)
                    {
                        // Discreet out-of-sight outfit swap only when no Seeker is nearby (zero smoke puff)
                        bot.GuessWhoSwapCooldown = 18.0f;
                        bot.GuessWhoVariantId = (byte)((bot.GuessWhoVariantId + 1 + BotRng.Next(0, GuessWhoSimulation.VariantCount - 1)) % GuessWhoSimulation.VariantCount);
                    }
                    else if (bot.HasSettled)
                    {
                        bot.GuessWhoWanderTimer -= dt;
                        if (bot.GuessWhoWanderTimer <= 0f)
                        {
                            bot.GuessWhoWanderTimer = 2.0f + (float)BotRng.NextDouble() * 3.5f;
                            bot.TargetWaypoint = PickRandomWaypoint(arenaCenter, safeRadius);
                            bot.HasSettled = false;
                            bot.IsFleeing = false;
                        }
                    }

                    if (!bot.HasSettled)
                    {
                        float gwSpeed = bot.IsFleeing
                            ? GuessWhoSimulation.JogBurstSpeed
                            : GuessWhoSimulation.NormalStrollSpeed;
                        if (now < bot.SlowUntilTime)
                        {
                            gwSpeed *= 0.55f;
                        }

                        AdvanceHiderBotTowardWaypoint(bot, arenaCenter, safeRadius, gwSpeed, dt);
                    }

                    bot.CurrentHorizSpeed = Mathf.Sqrt(HorizontalDistSq(prevPos, bot.Position)) / Mathf.Max(0.001f, dt);
                    continue;
                }

                if (isPreHide)
                {
                    if (!bot.HasSettled)
                    {
                        AdvanceHiderBotTowardWaypoint(bot, arenaCenter, safeRadius, scurrySpeed, dt);
                    }

                    bot.CurrentHorizSpeed = Mathf.Sqrt(HorizontalDistSq(prevPos, bot.Position)) / Mathf.Max(0.001f, dt);
                    continue;
                }

                if (!isActiveHunt)
                {
                    bot.CurrentHorizSpeed = 0f;
                    continue;
                }

                // FreezeTag rescue priority: move within FreezeTagThawRadiusMeters (3.0m) of petrified teammates
                if (isFreezeTag)
                {
                    bool seekerTooClose = false;
                    if (seekerPositions != null)
                    {
                        for (int s = 0; s < seekerPositions.Count; s++)
                        {
                            if (HorizontalDistSq(bot.Position, seekerPositions[s]) <= 6.5f * 6.5f)
                            {
                                seekerTooClose = true;
                                break;
                            }
                        }
                    }

                    if (!seekerTooClose)
                    {
                        bool hasRescueTarget = false;
                        Vector3 rescuePos = Vector3.zero;
                        BotHiderAgent frozenBotMate = null;
                        float bestRescueSq = float.MaxValue;

                        for (int f = 0; f < ScratchFrozenHumanPositions.Count; f++)
                        {
                            float dSq = HorizontalDistSq(bot.Position, ScratchFrozenHumanPositions[f]);
                            if (dSq < bestRescueSq)
                            {
                                bestRescueSq = dSq;
                                rescuePos = ScratchFrozenHumanPositions[f];
                                frozenBotMate = null;
                                hasRescueTarget = true;
                            }
                        }

                        for (int otherIdx = 0; otherIdx < ServerHiderBots.Count; otherIdx++)
                        {
                            BotHiderAgent mate = ServerHiderBots[otherIdx];
                            if (mate == bot || !mate.Alive || !mate.IsPetrified)
                            {
                                continue;
                            }

                            float dSq = HorizontalDistSq(bot.Position, mate.Position);
                            if (dSq < bestRescueSq)
                            {
                                bestRescueSq = dSq;
                                rescuePos = mate.Position;
                                frozenBotMate = mate;
                                hasRescueTarget = true;
                            }
                        }

                        if (hasRescueTarget)
                        {
                            if (bestRescueSq <= thawRadiusSq)
                            {
                                bot.HasSettled = true;
                                bot.IsFleeing = false;
                                if (frozenBotMate != null)
                                {
                                    frozenBotMate.FreezeThawProgress += dt;
                                    if (frozenBotMate.FreezeThawProgress >= thawDuration)
                                    {
                                        TryThawHiderBotServer(frozenBotMate.BotId);
                                    }
                                }
                            }
                            else
                            {
                                bot.TargetWaypoint = rescuePos;
                                bot.HasSettled = false;
                                bot.IsFleeing = false;
                            }
                        }
                    }
                }

                // Odin's Storm Ring survival: even if settled or on smoke cooldown, immediately unsettle and run inward.
                if (PropHuntState.IsStormRingActive && PropHuntState.StormRingRadius > 1f)
                {
                    float safeStormDist = Mathf.Max(1.0f, PropHuntState.StormRingRadius - 2.5f);
                    if (HorizontalDistSq(bot.Position, PropHuntState.StormRingCenter) > safeStormDist * safeStormDist)
                    {
                        bot.HasSettled = false;
                        bot.IsFleeing = true;
                        float innerTargetRadius = Mathf.Max(0.8f, safeStormDist * 0.6f);
                        if (HorizontalDistSq(bot.TargetWaypoint, PropHuntState.StormRingCenter) > innerTargetRadius * innerTargetRadius)
                        {
                            Vector3 toCenter = PropHuntState.StormRingCenter - bot.Position;
                            toCenter.y = 0f;
                            Vector3 inwardGoal = toCenter.sqrMagnitude > 0.01f
                                ? PropHuntState.StormRingCenter - toCenter.normalized * Mathf.Min(innerTargetRadius * 0.5f, toCenter.magnitude * 0.25f)
                                : PropHuntState.StormRingCenter;
                            bot.TargetWaypoint = SnapToArenaFloor(inwardGoal, arenaCenter.y);
                        }
                    }
                }

                // HunterRevenge / Overdrive: Small-prop AI Hider Bots perform Ankle-Biter Tackle lunges (14s CD)
                if (isAnkleBiterActive &&
                    bot.PropTier == PropSizeTier.Small &&
                    bot.AnkleBiterCooldown <= 0f &&
                    seekerPositions != null &&
                    seekerPositions.Count > 0)
                {
                    for (int s = 0; s < seekerPositions.Count; s++)
                    {
                        if (Mathf.Abs(bot.Position.y - seekerPositions[s].y) <= 2.5f &&
                            HorizontalDistSq(bot.Position, seekerPositions[s]) <= BotAnkleBiterRangeSq)
                        {
                            bot.AnkleBiterCooldown = BotAnkleBiterCooldownSec;
                            OnHiderBotAnkleBiterTackle?.Invoke(bot, seekerPositions[s]);
                            TriggerHiderBotSmokeFlee(bot, arenaCenter, safeRadius, seekerPositions);
                            break;
                        }
                    }
                }

                // If a Seeker gets within 4.2m, pop a Smoke Puff, flee to a distant waypoint, and swap prop
                if (bot.SmokeFleeCooldown <= 0f && seekerPositions != null && seekerPositions.Count > 0)
                {
                    bool dangerClose = false;
                    for (int s = 0; s < seekerPositions.Count; s++)
                    {
                        if (HorizontalDistSq(bot.Position, seekerPositions[s]) <= HiderBotDangerRadiusSq &&
                            Mathf.Abs(bot.Position.y - seekerPositions[s].y) <= 3.0f)
                        {
                            dangerClose = true;
                            break;
                        }
                    }

                    if (dangerClose)
                    {
                        TriggerHiderBotSmokeFlee(bot, arenaCenter, safeRadius, seekerPositions);
                    }
                }

                // Bifrost Portal escape for fleeing AI Hider Bots (<= 5.0m)
                if (bot.IsFleeing &&
                    _activeBotGadgetsEnabled &&
                    bot.PortalWarpCooldown <= 0f &&
                    _activeBotPortalA.sqrMagnitude > 1f &&
                    _activeBotPortalB.sqrMagnitude > 1f)
                {
                    bool nearA = HorizontalDistSq(bot.Position, _activeBotPortalA) <= BotPortalSenseRangeSq;
                    bool nearB = !nearA && HorizontalDistSq(bot.Position, _activeBotPortalB) <= BotPortalSenseRangeSq;
                    if (nearA || nearB)
                    {
                        Vector3 entryPortal = nearA ? _activeBotPortalA : _activeBotPortalB;
                        Vector3 exitPortal = nearA ? _activeBotPortalB : _activeBotPortalA;
                        Vector3 dirToCenter = arenaCenter - exitPortal;
                        dirToCenter.y = 0f;
                        Vector3 offsetDir = dirToCenter.sqrMagnitude > 0.01f ? dirToCenter.normalized : Vector3.forward;
                        bot.Position = SnapToArenaFloor(exitPortal + offsetDir * 2.2f, arenaCenter.y);
                        bot.PortalWarpCooldown = BotPortalCooldownSec;
                        bot.TargetWaypoint = PickTuckedOuterWaypoint(arenaCenter, safeRadius, bot.Position, seekerPositions);
                        OnBotPortalWarp?.Invoke(entryPortal, exitPortal);
                    }
                }

                if (bot.IsFleeing || !bot.HasSettled)
                {
                    float speed = bot.IsFleeing ? fleeSpeed : scurrySpeed;
                    if (now < bot.SlowUntilTime)
                    {
                        speed *= 0.55f;
                    }

                    AdvanceHiderBotTowardWaypoint(bot, arenaCenter, safeRadius, speed, dt);
                }

                bot.CurrentHorizSpeed = Mathf.Sqrt(HorizontalDistSq(prevPos, bot.Position)) / Mathf.Max(0.001f, dt);

                // Periodic 3D spatial taunts (18..32s)
                bot.TauntCooldown -= dt;
                if (bot.TauntCooldown <= 0f)
                {
                    bot.TauntCooldown = NextHiderBotTauntDelay();
                    int tauntIdx = BotRng.Next(0, 6);
                    float pitch = 0.90f + (float)BotRng.NextDouble() * 0.24f;
                    OnHiderBotTaunt?.Invoke(bot.Position, tauntIdx, pitch);
                }
            }
        }

        public static bool TryGetServerHiderBot(int botId, out BotHiderAgent agent)
        {
            for (int i = 0; i < ServerHiderBots.Count; i++)
            {
                if (ServerHiderBots[i].BotId == botId && ServerHiderBots[i].Alive)
                {
                    agent = ServerHiderBots[i];
                    return true;
                }
            }

            agent = null;
            return false;
        }

        public static bool TryDamageHiderBotServer(
            int botId,
            float damage,
            long attackerPeerId,
            out bool eliminated,
            out string propName,
            out Vector3 botPos)
        {
            _ = attackerPeerId;
            eliminated = false;
            propName = string.Empty;
            botPos = Vector3.zero;

            if (damage <= 0f || !TryGetServerHiderBot(botId, out BotHiderAgent bot))
            {
                return false;
            }

            propName = !string.IsNullOrEmpty(bot.PropDisplayName) ? bot.PropDisplayName : bot.DisplayName;
            botPos = bot.Position;
            if (bot.IsPetrified)
            {
                return false;
            }

            bot.Health -= damage;

            if (bot.Health <= 0f)
            {
                if (PropHuntState.CurrentMode == MatchMode.FreezeTag && PropHuntState.IsActiveHunt)
                {
                    bot.IsPetrified = true;
                    bot.FreezeThawProgress = 0f;
                    bot.Health = Mathf.Max(1f, bot.MaxHealth * 0.25f);
                    bot.IsFleeing = false;
                    bot.HasSettled = true;
                    eliminated = false;
                    OnHiderBotSmokePuff?.Invoke(bot.Position);
                    return true;
                }

                bot.Health = 0f;
                bot.Alive = false;
                eliminated = true;
                OnHiderBotSmokePuff?.Invoke(bot.Position);
                return true;
            }

            if (bot.SmokeFleeCooldown <= 0f && !bot.IsGuessWhoVillager)
            {
                TriggerHiderBotSmokeFlee(bot, _lastHiderArenaCenter, _lastHiderArenaRadius, null);
            }

            return true;
        }

        public static bool TryHitAiHiderBotFromUtility(Vector3 hitPos, float radius, float damage, bool applyFreezeSlow)
        {
            if (radius <= 0f || damage <= 0f || !PropHuntState.IsActiveHunt)
            {
                return false;
            }

            if (ZNet.instance != null && ZNet.instance.IsServer() && ServerHiderBots.Count > 0)
            {
                float radiusSq = radius * radius;
                float maxVertDiff = Mathf.Max(radius, 2.5f);
                BotHiderAgent best = null;
                float bestDistSq = float.MaxValue;

                for (int i = 0; i < ServerHiderBots.Count; i++)
                {
                    BotHiderAgent candidate = ServerHiderBots[i];
                    if (candidate == null || !candidate.Alive)
                    {
                        continue;
                    }

                    if (Mathf.Abs(hitPos.y - candidate.Position.y) > maxVertDiff)
                    {
                        continue;
                    }

                    float dSq = HorizontalDistSq(hitPos, candidate.Position);
                    if (dSq <= radiusSq && dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        best = candidate;
                    }
                }

                if (best != null)
                {
                    if (applyFreezeSlow)
                    {
                        ApplyFreezeSlowToHiderBotServer(best.BotId, 2.5f);
                    }

                    if (OnClientUtilityHitHiderBot != null)
                    {
                        OnClientUtilityHitHiderBot.Invoke(best.BotId, damage, applyFreezeSlow);
                    }
                    else
                    {
                        TryDamageHiderBotServer(best.BotId, damage, 0L, out _, out _, out _);
                    }

                    return true;
                }

                return false;
            }

            if (TryFindClientHiderBotNear(hitPos, radius, out int botId, out _))
            {
                OnClientUtilityHitHiderBot?.Invoke(botId, damage, applyFreezeSlow);
                return true;
            }

            return false;
        }

        public static void ApplyFreezeSlowToHiderBotServer(int botId, float durationSec)
        {
            if (durationSec <= 0f || !TryGetServerHiderBot(botId, out BotHiderAgent bot))
            {
                return;
            }

            bot.SlowUntilTime = Mathf.Max(bot.SlowUntilTime, Time.unscaledTime + durationSec);
        }

        public static void AppendClientBotSpectatePositions(List<(Vector3 Pos, string Label)> dest)
        {
            if (dest == null)
            {
                return;
            }

            if (ZNet.instance != null && ZNet.instance.IsServer() && (ServerBots.Count > 0 || ServerHiderBots.Count > 0))
            {
                for (int i = 0; i < ServerBots.Count; i++)
                {
                    BotSeekerAgent bot = ServerBots[i];
                    if (bot != null)
                    {
                        dest.Add((bot.Position, $"{bot.DisplayName} (AI Seeker)"));
                    }
                }

                for (int i = 0; i < ServerHiderBots.Count; i++)
                {
                    BotHiderAgent hiderBot = ServerHiderBots[i];
                    if (hiderBot != null && hiderBot.Alive)
                    {
                        dest.Add((hiderBot.Position, $"{hiderBot.DisplayName} (AI Hider)"));
                    }
                }

                return;
            }

            foreach (ClientBotVisual vis in ClientVisuals.Values)
            {
                if (vis != null && vis.Root != null)
                {
                    string name = BotNames[Mathf.Max(0, vis.BotId - 1) % BotNames.Length];
                    dest.Add((vis.Root.transform.position, $"{name} (AI Seeker)"));
                }
            }

            foreach (ClientHiderBotVisual hvis in ClientHiderVisuals.Values)
            {
                if (hvis != null && hvis.Root != null)
                {
                    string name = HiderBotNames[Mathf.Max(0, hvis.BotId - 1) % HiderBotNames.Length];
                    dest.Add((hvis.Root.transform.position, $"{name} (AI Hider)"));
                }
            }
        }

        public static List<Vector3> GetAliveHiderBotPositions()
        {
            var result = new List<Vector3>(6);
            if (ZNet.instance != null && ZNet.instance.IsServer() && ServerHiderBots.Count > 0)
            {
                for (int i = 0; i < ServerHiderBots.Count; i++)
                {
                    if (ServerHiderBots[i].Alive)
                    {
                        result.Add(ServerHiderBots[i].Position);
                    }
                }

                return result;
            }

            foreach (ClientHiderBotVisual vis in ClientHiderVisuals.Values)
            {
                if (vis != null && vis.Root != null)
                {
                    result.Add(vis.Root.transform.position);
                }
            }

            return result;
        }

        public static int ApplyAnkleBiterTripToSeekerBots(Vector3 origin, Vector3 forward, float stunSeconds)
        {
            if (ServerBots.Count == 0)
            {
                return 0;
            }

            float safeStun = Mathf.Max(0.4f, stunSeconds);
            float until = Time.unscaledTime + safeStun;
            Vector3 flatForward = forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude > 0.001f)
            {
                flatForward.Normalize();
            }

            int trippedCount = 0;
            for (int i = 0; i < ServerBots.Count; i++)
            {
                BotSeekerAgent bot = ServerBots[i];
                if (Mathf.Abs(bot.Position.y - origin.y) > 2.5f)
                {
                    continue;
                }

                float distSq = HorizontalDistSq(bot.Position, origin);
                if (distSq > AnkleBiterBotRangeSq)
                {
                    continue;
                }

                Vector3 toBot = bot.Position - origin;
                toBot.y = 0f;
                if (distSq > 1.8f * 1.8f && flatForward.sqrMagnitude > 0.001f && toBot.sqrMagnitude > 0.001f)
                {
                    if (Vector3.Dot(flatForward, toBot.normalized) < -0.25f)
                    {
                        continue;
                    }
                }

                bot.StunUntilTime = Mathf.Max(bot.StunUntilTime, until);
                bot.SlowUntilTime = Mathf.Max(bot.SlowUntilTime, until);
                bot.AttackCooldown = Mathf.Max(bot.AttackCooldown, safeStun);

                Vector3 pushDir = toBot.sqrMagnitude > 0.001f
                    ? toBot.normalized
                    : (flatForward.sqrMagnitude > 0.001f ? flatForward : Vector3.forward);
                Vector3 pushed = bot.Position + pushDir * 1.15f;
                bot.Position = SnapToArenaFloor(pushed, bot.Position.y);
                trippedCount++;
            }

            return trippedCount;
        }

        public static void RegisterDecoyForBots(ZDOID zdoId, Vector3 pos, long ownerPlayerId)
        {
            TrackedDecoys.Add(new BotDecoyInfo
            {
                ZdoId = zdoId,
                OwnerPlayerId = ownerPlayerId,
                Position = pos
            });
        }

        public static void UnregisterDecoyForBots(ZDOID zdoId)
        {
            if (zdoId.IsNone())
            {
                return;
            }

            for (int i = TrackedDecoys.Count - 1; i >= 0; i--)
            {
                if (TrackedDecoys[i].ZdoId == zdoId)
                {
                    TrackedDecoys.RemoveAt(i);
                }
            }
        }

        public static void ApplyBoobyTrapSlowToBot(BotSeekerAgent bot, float durationSec = BoobyTrapSlowDurationSec)
        {
            if (bot == null)
            {
                return;
            }

            bot.SlowUntilTime = Mathf.Max(bot.SlowUntilTime, Time.unscaledTime + Mathf.Max(0.2f, durationSec));
        }

        public static void NotifyBotOfTaunt(Vector3 pos)
        {
            float now = Time.unscaledTime;
            RecentTauntNoises.Add((pos, now));
            if (RecentTauntNoises.Count > 16)
            {
                RecentTauntNoises.RemoveAt(0);
            }

            if (ServerBots.Count == 0)
            {
                return;
            }

            float until = now + TauntInvestigateDurationSec;
            for (int i = 0; i < ServerBots.Count; i++)
            {
                BotSeekerAgent bot = ServerBots[i];
                float spreadAngle = (i * 95f) * Mathf.Deg2Rad;
                Vector3 offset = ServerBots.Count > 1
                    ? new Vector3(Mathf.Cos(spreadAngle) * 1.1f, 0f, Mathf.Sin(spreadAngle) * 1.1f)
                    : Vector3.zero;
                bot.TauntInvestigatePos = pos + offset;
                bot.TauntInvestigateUntil = until;
            }
        }

        public static void AppendBotPositions(List<Vector3> targetList)
        {
            if (targetList == null || ServerBots.Count == 0)
            {
                return;
            }

            for (int i = 0; i < ServerBots.Count; i++)
            {
                targetList.Add(ServerBots[i].Position);
            }
        }

        public static void AppendClientSeekerBotPositions(List<Vector3> targetList)
        {
            if (targetList == null)
            {
                return;
            }

            if (ZNet.instance != null && ZNet.instance.IsServer() && ServerBots.Count > 0)
            {
                for (int i = 0; i < ServerBots.Count; i++)
                {
                    targetList.Add(ServerBots[i].Position);
                }

                return;
            }

            foreach (ClientBotVisual vis in ClientVisuals.Values)
            {
                if (vis != null && vis.Root != null)
                {
                    targetList.Add(vis.Root.transform.position);
                }
            }
        }

        public static bool TryGetLatestDecoyPositionForOwner(long ownerPlayerId, out Vector3 pos)
        {
            return TryGetLatestDecoyInfoForOwner(ownerPlayerId, out _, out pos);
        }

        public static bool TryGetLatestDecoyInfoForOwner(long ownerPlayerId, out ZDOID zdoId, out Vector3 pos)
        {
            zdoId = ZDOID.None;
            pos = Vector3.zero;
            if (ownerPlayerId == 0L || TrackedDecoys.Count == 0)
            {
                return false;
            }

            for (int i = TrackedDecoys.Count - 1; i >= 0; i--)
            {
                BotDecoyInfo info = TrackedDecoys[i];
                if (info.OwnerPlayerId != ownerPlayerId)
                {
                    continue;
                }

                if (!info.ZdoId.IsNone() && ZDOMan.instance != null)
                {
                    ZDO zdo = ZDOMan.instance.GetZDO(info.ZdoId);
                    if (zdo == null || !zdo.IsValid())
                    {
                        TrackedDecoys.RemoveAt(i);
                        continue;
                    }

                    zdoId = info.ZdoId;
                    pos = zdo.GetPosition();
                    return true;
                }

                zdoId = info.ZdoId;
                pos = info.Position;
                return true;
            }

            return false;
        }

        public static void UpdateTrackedDecoyPosition(ZDOID zdoId, Vector3 newPos)
        {
            if (zdoId.IsNone())
            {
                return;
            }

            for (int i = 0; i < TrackedDecoys.Count; i++)
            {
                if (TrackedDecoys[i].ZdoId == zdoId)
                {
                    BotDecoyInfo updated = TrackedDecoys[i];
                    updated.Position = newPos;
                    TrackedDecoys[i] = updated;
                }
            }
        }

        private static bool HasClearLineOfSight(Vector3 fromPos, Vector3 toPos)
        {
            Vector3 eyeFrom = fromPos + Vector3.up * 1.35f;
            Vector3 eyeTo = toPos + Vector3.up * 0.55f;
            if ((eyeTo - eyeFrom).sqrMagnitude <= 1.2f * 1.2f)
            {
                return true;
            }

            return !Physics.Linecast(eyeFrom, eyeTo, BotLosWallLayerMask, QueryTriggerInteraction.Ignore);
        }

        private static float ResolveEffectiveBotVisionRange(PropHuntBalanceData balance)
        {
            if (PropHuntState.CurrentMode == MatchMode.WispHunt || PropHuntConfig.EffectiveWisplightActive)
            {
                return balance != null ? balance.WispHuntBotVisionRange : 5.5f;
            }

            ArenaWeatherPreset weather = PropHuntConfig.EffectiveWeatherPreset;
            if (weather == ArenaWeatherPreset.MistyFog || weather == ArenaWeatherPreset.Blizzard)
            {
                return balance != null ? balance.FogBotVisionRange : 6.5f;
            }

            return balance != null ? balance.BotSeekerVisionRange : InvestigateRadius;
        }

        public static void TickBotsServer(float dt, Vector3 arenaCenter, float arenaRadius)
        {
            if (ServerBots.Count == 0 || dt <= 0f)
            {
                return;
            }

            ScratchTargets.Clear();
            OnPopulateBotTargets?.Invoke(ScratchTargets);

            // Include alive unfrozen AI Hider Bots as valid hunt targets for AI Seekers
            for (int h = 0; h < ServerHiderBots.Count; h++)
            {
                BotHiderAgent hbot = ServerHiderBots[h];
                if (hbot == null || !hbot.Alive || hbot.IsPetrified)
                {
                    continue;
                }

                ScratchTargets.Add(new BotTargetInfo
                {
                    PlayerId = -hbot.BotId,
                    PeerUid = 0L,
                    Position = hbot.Position
                });
            }

            bool isGuessWho = PropHuntState.CurrentMode == MatchMode.GuessWho && GuessWhoNpcController.IsServerRoundActive;
            if (isGuessWho)
            {
                ScratchGuessWhoCandidates.Clear();
                float invDt = 1f / Mathf.Max(0.01f, dt);
                for (int t = 0; t < ScratchTargets.Count; t++)
                {
                    BotTargetInfo info = ScratchTargets[t];
                    float speed = 0f;
                    if (info.PlayerId < 0)
                    {
                        int hbotId = (int)(-info.PlayerId);
                        if (TryGetServerHiderBot(hbotId, out BotHiderAgent hb))
                        {
                            speed = hb.CurrentHorizSpeed;
                        }
                    }
                    else if (LastObservedHiderPositions.TryGetValue(info.PlayerId, out Vector3 prevHiderPos))
                    {
                        speed = Mathf.Sqrt(HorizontalDistSq(prevHiderPos, info.Position)) * invDt;
                    }

                    LastObservedHiderPositions[info.PlayerId] = info.Position;
                    ScratchGuessWhoCandidates.Add((info.PlayerId, info.Position, speed));
                }
            }

            // Prune destroyed decoy ZDOs if ZDOMan is available
            if (ZDOMan.instance != null && TrackedDecoys.Count > 0)
            {
                for (int i = TrackedDecoys.Count - 1; i >= 0; i--)
                {
                    if (!TrackedDecoys[i].ZdoId.IsNone())
                    {
                        ZDO zdo = ZDOMan.instance.GetZDO(TrackedDecoys[i].ZdoId);
                        if (zdo == null || !zdo.IsValid())
                        {
                            TrackedDecoys.RemoveAt(i);
                        }
                    }
                }
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            float configuredSeekerSpeed = balance != null ? balance.BotSeekerSpeed : BaseSeekerSpeed;
            float visionRange = ResolveEffectiveBotVisionRange(balance);
            float visionRangeSq = visionRange * visionRange;
            float swingCooldownSec = balance != null ? balance.BotSeekerSwingCooldownSec : MeleeCooldownSec;

            float safeRadius = Mathf.Max(8f, arenaRadius);
            float now = Time.unscaledTime;

            // Prune expired taunt witness records
            for (int r = RecentTauntNoises.Count - 1; r >= 0; r--)
            {
                if (now - RecentTauntNoises[r].Time > WitnessedTauntMemorySec)
                {
                    RecentTauntNoises.RemoveAt(r);
                }
            }

            // Update non-GuessWho Hider movement & morph witness records so AI Hunters do NOT X-ray motionless [F]-locked props at 9m
            if (!isGuessWho)
            {
                UpdateHiderWitnessRecordsServer(now);
            }

            float baseSpeed = configuredSeekerSpeed * Mathf.Max(0.5f, PropHuntConfig.EffectiveSeekerSpeedMultiplier);
            if (PropHuntState.IsHuntOverdrive)
            {
                baseSpeed *= Mathf.Max(1f, PropHuntConfig.EffectiveOverdriveSeekerSpeedBonus);
            }

            for (int i = 0; i < ServerBots.Count; i++)
            {
                BotSeekerAgent bot = ServerBots[i];
                bot.AttackCooldown = Mathf.Max(0f, bot.AttackCooldown - dt);
                bot.SwingAnimTimer = Mathf.Max(0f, bot.SwingAnimTimer - dt);
                bot.WaypointTimer -= dt;

                if (now < bot.StunUntilTime)
                {
                    continue;
                }

                float effectiveSpeed = now < bot.SlowUntilTime
                    ? baseSpeed * BoobyTrapSlowMultiplier
                    : baseSpeed;
                if (now < bot.MeadBoostUntilTime)
                {
                    effectiveSpeed *= balance != null ? balance.RatatoskSpeedMultiplier : 1.18f;
                }

                // Fermenter Mead tap when passing nearby (<= 5.0m)
                if (_activeBotGadgetsEnabled &&
                    now >= bot.MeadCooldownUntilTime &&
                    ActiveBotFermenterPositions.Count > 0)
                {
                    for (int f = 0; f < ActiveBotFermenterPositions.Count; f++)
                    {
                        if (HorizontalDistSq(bot.Position, ActiveBotFermenterPositions[f]) <= BotMeadSenseRangeSq)
                        {
                            bot.MeadBoostUntilTime = now + (balance != null ? balance.MeadBuffDurationSec : BotMeadBoostDurationSec);
                            bot.MeadCooldownUntilTime = now + (balance != null ? balance.MeadCooldownSec : BotMeadCooldownSec);
                            break;
                        }
                    }
                }

                bool hasHiderTarget = false;
                bool isGuessWhoNpcTarget = false;
                byte guessWhoTargetNpcId = 0;
                Vector3 guessWhoTargetPos = Vector3.zero;
                BotTargetInfo closestHider = default;
                float bestHiderDistSq = visionRangeSq;

                if (isGuessWho)
                {
                    // Non-omniscient Guess Who suspicion evaluator across both crowd NPCs and Hiders
                    if (GuessWhoNpcController.TryPickAiSeekerGuessWhoTargetServer(
                            bot.Position,
                            visionRange,
                            ScratchGuessWhoCandidates,
                            out bool isNpc,
                            out byte pickedNpcId,
                            out long pickedHiderId,
                            out Vector3 pickedPos) &&
                        HasClearLineOfSight(bot.Position, pickedPos))
                    {
                        if (isNpc)
                        {
                            isGuessWhoNpcTarget = true;
                            guessWhoTargetNpcId = pickedNpcId;
                            guessWhoTargetPos = pickedPos;
                        }
                        else if (pickedHiderId != 0L)
                        {
                            for (int t = 0; t < ScratchTargets.Count; t++)
                            {
                                if (ScratchTargets[t].PlayerId == pickedHiderId)
                                {
                                    closestHider = ScratchTargets[t];
                                    bestHiderDistSq = HorizontalDistSq(bot.Position, closestHider.Position);
                                    hasHiderTarget = true;
                                    break;
                                }
                            }
                        }
                    }
                }
                else
                {
                    for (int t = 0; t < ScratchTargets.Count; t++)
                    {
                        BotTargetInfo cand = ScratchTargets[t];
                        float dSq = HorizontalDistSq(bot.Position, cand.Position);
                        if (dSq > bestHiderDistSq || !HasClearLineOfSight(bot.Position, cand.Position))
                        {
                            continue;
                        }

                        // No 9m X-ray auto-detection of motionless [F]-locked disguised props:
                        // require witnessed movement/morph/taunt noise, undisguised form, OR close 2.1m same-floor physical inspection.
                        if (!CanSeekerBotDetectPropHider(bot.Position, cand, dSq, now))
                        {
                            continue;
                        }

                        bestHiderDistSq = dSq;
                        closestHider = cand;
                        hasHiderTarget = true;
                    }
                }

                bool hasDecoyTarget = false;
                int closestDecoyIndex = -1;
                float bestDecoyDistSq = visionRangeSq;

                if (!isGuessWho)
                {
                    for (int d = 0; d < TrackedDecoys.Count; d++)
                    {
                        float dSq = HorizontalDistSq(bot.Position, TrackedDecoys[d].Position);
                        if (dSq <= bestDecoyDistSq && HasClearLineOfSight(bot.Position, TrackedDecoys[d].Position))
                        {
                            bestDecoyDistSq = dSq;
                            closestDecoyIndex = d;
                            hasDecoyTarget = true;
                        }
                    }
                }

                Vector3 moveGoal;
                if (isGuessWhoNpcTarget)
                {
                    moveGoal = guessWhoTargetPos;
                }
                else if (hasHiderTarget && (!hasDecoyTarget || bestHiderDistSq <= bestDecoyDistSq))
                {
                    moveGoal = closestHider.Position;
                }
                else if (hasDecoyTarget)
                {
                    moveGoal = TrackedDecoys[closestDecoyIndex].Position;
                }
                else if (now < bot.TauntInvestigateUntil)
                {
                    moveGoal = bot.TauntInvestigatePos;
                    if (HorizontalDistSq(bot.Position, moveGoal) <= 2.25f)
                    {
                        bot.TauntInvestigateUntil = 0f;
                        bot.TargetWaypoint = PickRandomWaypoint(arenaCenter, safeRadius);
                        bot.WaypointTimer = WaypointRefreshSec;
                        moveGoal = bot.TargetWaypoint;
                    }
                }
                else
                {
                    // Periodic curious inspection of real arena props so Hunters inspect props naturally instead of X-raying
                    if (!isGuessWho && now < bot.InspectPropUntil)
                    {
                        moveGoal = bot.InspectPropPos;
                        if (Mathf.Abs(bot.Position.y - moveGoal.y) <= GroundedBotNavMath.SameFloorVerticalToleranceMeters &&
                            HorizontalDistSq(bot.Position, moveGoal) <= ClosePropInspectionRangeSq)
                        {
                            // Pause briefly beside the real prop to inspect it
                            moveGoal = bot.Position;
                        }
                    }
                    else
                    {
                        if (!isGuessWho && now >= bot.NextInspectPropTime)
                        {
                            bot.NextInspectPropTime = now + 6.0f + (float)BotRng.NextDouble() * 5.0f;
                            if (TryPickNearbyRealArenaPropForInspection(bot.Position, arenaCenter, safeRadius, out Vector3 inspectPos))
                            {
                                bot.InspectPropPos = inspectPos;
                                bot.InspectPropUntil = now + 3.8f;
                                moveGoal = inspectPos;
                            }
                            else
                            {
                                moveGoal = bot.TargetWaypoint;
                            }
                        }
                        else
                        {
                            if (bot.WaypointTimer <= 0f ||
                                (HorizontalDistSq(bot.Position, bot.TargetWaypoint) <= 1.6f &&
                                 Mathf.Abs(bot.Position.y - bot.TargetWaypoint.y) <= GroundedBotNavMath.SameFloorVerticalToleranceMeters))
                            {
                                bot.TargetWaypoint = PickRandomWaypoint(arenaCenter, safeRadius);
                                bot.WaypointTimer = WaypointRefreshSec + (float)BotRng.NextDouble() * 2.5f;
                            }

                            moveGoal = bot.TargetWaypoint;
                        }
                    }
                }

                // Multi-story staircase & ground-floor corridor routing in VikingGreatHall
                if (IsActiveArenaVikingGreatHall())
                {
                    Vector3 localBot = bot.Position - arenaCenter;
                    Vector3 localGoal = moveGoal - arenaCenter;
                    if (GroundedBotNavMath.ResolveGreatHallMezzanineNavGoal(
                            localBot.x,
                            localBot.y,
                            localBot.z,
                            localGoal.x,
                            localGoal.y,
                            localGoal.z,
                            out float navLx,
                            out float navLy,
                            out float navLz))
                    {
                        localGoal = new Vector3(navLx, navLy, navLz);
                        moveGoal = new Vector3(arenaCenter.x + navLx, arenaCenter.y + navLy, arenaCenter.z + navLz);
                    }

                    if (localBot.y <= 0.65f &&
                        localGoal.y < GroundedBotNavMath.GreatHallGroundCeilingThresholdY &&
                        GroundedBotNavMath.ResolveGreatHallGroundCorridorGoal(
                            localBot.x,
                            localBot.z,
                            localGoal.x,
                            localGoal.z,
                            out float corrLx,
                            out float corrLz))
                    {
                        moveGoal = new Vector3(arenaCenter.x + corrLx, moveGoal.y, arenaCenter.z + corrLz);
                    }
                }

                // Steer & advance horizontally (Bot AI 3.0 grounded nav on grounded/open-world venues)
                Vector3 delta = moveGoal - bot.Position;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist > 0.15f)
                {
                    Vector3 dir = delta / dist;
                    float step = Mathf.Min(dist, effectiveSpeed * dt);
                    bool triggeredUnwedge = AdvanceGroundedOrSkyAgent(
                        bot.BotId,
                        ref bot.Position,
                        ref bot.Yaw,
                        ref bot.StuckAnchorPos,
                        ref bot.StuckWindowTimer,
                        ref bot.UnwedgeUntilTime,
                        ref bot.UnwedgeYawDeg,
                        ref bot.UnwedgeAttemptCount,
                        dir,
                        step,
                        arenaCenter,
                        safeRadius,
                        320f,
                        dt,
                        now);

                    if (triggeredUnwedge)
                    {
                        bot.InspectPropUntil = 0f;
                        if (bot.UnwedgeAttemptCount % 2 == 0)
                        {
                            bot.TauntInvestigateUntil = 0f;
                            bot.TargetWaypoint = PickRandomWaypoint(arenaCenter, safeRadius);
                            bot.WaypointTimer = WaypointRefreshSec;
                        }
                    }
                }
                else
                {
                    bot.StuckAnchorPos = bot.Position;
                    bot.StuckWindowTimer = 0f;
                }

                // Execute periodic melee swing against nearby Guess Who NPC, Hider, AI Hider Bot, or Decoy
                // Enforce both horizontal range and vertical elevation tolerance (never swing through floors/ceilings).
                if (bot.AttackCooldown <= 0f)
                {
                    if (isGuessWhoNpcTarget &&
                        GroundedBotNavMath.CanHunterMeleeTargetAtElevation(
                            HorizontalDistSq(bot.Position, guessWhoTargetPos),
                            Mathf.Abs(bot.Position.y - guessWhoTargetPos.y),
                            MeleeRange))
                    {
                        // AI Seeker swung at an innocent NPC -> 2.5s stun wobble + crowd scatter!
                        bot.AttackCooldown = swingCooldownSec;
                        bot.SwingAnimTimer = SwingAnimDurationSec;
                        bot.StunUntilTime = Mathf.Max(bot.StunUntilTime, now + GuessWhoInnocentHitStunSec);
                        GuessWhoNpcController.MarkNpcClearedForAiSeekerServer(guessWhoTargetNpcId, Time.realtimeSinceStartup, 10.0f);
                        GuessWhoNpcController.TriggerScatterServer(guessWhoTargetPos, Time.realtimeSinceStartup);
                        OnBotMeleeHitGuessWhoNpc?.Invoke(bot, guessWhoTargetNpcId, guessWhoTargetPos);
                    }
                    else if (hasHiderTarget &&
                             GroundedBotNavMath.CanHunterMeleeTargetAtElevation(
                                 HorizontalDistSq(bot.Position, closestHider.Position),
                                 Mathf.Abs(bot.Position.y - closestHider.Position.y),
                                 MeleeRange))
                    {
                        bot.AttackCooldown = swingCooldownSec;
                        bot.SwingAnimTimer = SwingAnimDurationSec;
                        if (closestHider.PlayerId < 0)
                        {
                            int hbotId = (int)(-closestHider.PlayerId);
                            OnBotMeleeHitHiderBot?.Invoke(bot, hbotId, EffectiveBotMeleeDamage);
                        }
                        else
                        {
                            OnBotMeleeHitHider?.Invoke(bot, closestHider);
                        }
                    }
                    else if (hasDecoyTarget &&
                             closestDecoyIndex >= 0 &&
                             closestDecoyIndex < TrackedDecoys.Count &&
                             GroundedBotNavMath.CanHunterMeleeTargetAtElevation(
                                 HorizontalDistSq(bot.Position, TrackedDecoys[closestDecoyIndex].Position),
                                 Mathf.Abs(bot.Position.y - TrackedDecoys[closestDecoyIndex].Position.y),
                                 MeleeRange))
                    {
                        BotDecoyInfo decoy = TrackedDecoys[closestDecoyIndex];
                        TrackedDecoys.RemoveAt(closestDecoyIndex);
                        bot.AttackCooldown = swingCooldownSec;
                        bot.SwingAnimTimer = SwingAnimDurationSec;
                        OnBotMeleeHitDecoy?.Invoke(bot, decoy);
                    }
                }
            }
        }

        public static void WriteBotSyncPackage(ZPackage pkg)
        {
            if (pkg == null)
            {
                return;
            }

            float now = Time.unscaledTime;
            pkg.Write(ServerBots.Count);
            for (int i = 0; i < ServerBots.Count; i++)
            {
                BotSeekerAgent bot = ServerBots[i];
                pkg.Write(bot.BotId);
                pkg.Write(bot.Position);
                pkg.Write(bot.Yaw);
                pkg.Write(bot.SwingAnimTimer > 0f);
                pkg.Write(now < bot.SlowUntilTime);
                pkg.Write(now < bot.StunUntilTime);
            }
        }

        public static void ApplyClientBotSync(ZPackage pkg)
        {
            if (pkg == null || pkg.Size() == 0 || GUIManager.IsHeadless())
            {
                return;
            }

            int count = pkg.ReadInt();
            if (count <= 0)
            {
                ClearClientBots();
                return;
            }

            ScratchSeenBotIds.Clear();
            for (int i = 0; i < count; i++)
            {
                int botId = pkg.ReadInt();
                Vector3 pos = pkg.ReadVector3();
                float yaw = pkg.ReadSingle();
                bool isSwinging = pkg.ReadBool();
                bool isSlowed = pkg.GetPos() < pkg.Size() && pkg.ReadBool();
                bool isStunned = pkg.GetPos() < pkg.Size() && pkg.ReadBool();

                ScratchSeenBotIds.Add(botId);
                if (!ClientVisuals.TryGetValue(botId, out ClientBotVisual vis) || vis.Root == null)
                {
                    vis = CreateClientBotVisual(botId, pos, yaw);
                    ClientVisuals[botId] = vis;
                }

                vis.TargetPos = pos;
                vis.TargetYaw = yaw;
                vis.IsSlowed = isSlowed;
                vis.IsStunned = isStunned;
                if (isSwinging && vis.SwingTimer <= 0.05f)
                {
                    vis.SwingTimer = SwingAnimDurationSec;
                }
            }

            ScratchRemoveBotIds.Clear();
            foreach (KeyValuePair<int, ClientBotVisual> kvp in ClientVisuals)
            {
                if (!ScratchSeenBotIds.Contains(kvp.Key))
                {
                    ScratchRemoveBotIds.Add(kvp.Key);
                }
            }

            for (int i = 0; i < ScratchRemoveBotIds.Count; i++)
            {
                int removeId = ScratchRemoveBotIds[i];
                if (ClientVisuals.TryGetValue(removeId, out ClientBotVisual vis) && vis.Root != null)
                {
                    UnityEngine.Object.Destroy(vis.Root);
                }

                ClientVisuals.Remove(removeId);
            }

            ScratchRemoveBotIds.Clear();
            ScratchSeenBotIds.Clear();
        }

        public static void TriggerClientHiderBotTauntBounceNear(Vector3 worldPos, int tauntVariant = 0)
        {
            if (GUIManager.IsHeadless() || ClientHiderVisuals.Count == 0)
            {
                return;
            }

            ClientHiderBotVisual best = null;
            float bestDistSq = 2.6f * 2.6f;
            foreach (ClientHiderBotVisual hvis in ClientHiderVisuals.Values)
            {
                if (hvis == null || hvis.Root == null || hvis.IsGuessWhoVillager || hvis.IsPetrified || hvis.PropHolder == null)
                {
                    continue;
                }

                float dSq = HorizontalDistSq(hvis.Root.transform.position, worldPos);
                if (dSq <= bestDistSq && Mathf.Abs(hvis.Root.transform.position.y - worldPos.y) <= 3.0f)
                {
                    bestDistSq = dSq;
                    best = hvis;
                }
            }

            if (best != null)
            {
                best.TauntBounceTimer = BotTauntBounceDuration;
                best.TauntSpinDirection = (tauntVariant & 1) == 0 ? 1f : -1f;
            }
        }

        private static void UpdateHiderWitnessRecordsServer(float now)
        {
            for (int t = 0; t < ScratchTargets.Count; t++)
            {
                BotTargetInfo info = ScratchTargets[t];
                if (!HiderWitnessByPlayerId.TryGetValue(info.PlayerId, out HiderWitnessRecord rec))
                {
                    rec = new HiderWitnessRecord
                    {
                        LastPos = info.Position,
                        LastMovedTime = float.NegativeInfinity,
                        LastDisguiseHash = ResolveTargetDisguiseHashServer(info.PlayerId),
                        LastMorphTime = float.NegativeInfinity,
                        Initialized = true
                    };
                    HiderWitnessByPlayerId[info.PlayerId] = rec;
                    continue;
                }

                float movedSq = HorizontalDistSq(rec.LastPos, info.Position);
                if (movedSq > 0.12f * 0.12f || Mathf.Abs(rec.LastPos.y - info.Position.y) > 0.25f)
                {
                    rec.LastMovedTime = now;
                    rec.LastPos = info.Position;
                }

                int curHash = ResolveTargetDisguiseHashServer(info.PlayerId);
                if (curHash != rec.LastDisguiseHash)
                {
                    rec.LastDisguiseHash = curHash;
                    rec.LastMorphTime = now;
                }
            }
        }

        private static int ResolveTargetDisguiseHashServer(long playerId)
        {
            if (playerId < 0L)
            {
                int hbotId = (int)(-playerId);
                return TryGetServerHiderBot(hbotId, out BotHiderAgent hb) ? hb.PropPrefabHash : 0;
            }

            List<Player> players = Player.GetAllPlayers();
            if (players != null)
            {
                for (int i = 0; i < players.Count; i++)
                {
                    Player p = players[i];
                    if (p != null && p.GetPlayerID() == playerId)
                    {
                        return PropHuntState.GetDisguiseHash(p);
                    }
                }
            }

            return 0;
        }

        private static bool CanSeekerBotDetectPropHider(Vector3 botPos, BotTargetInfo cand, float distSq, float now)
        {
            int disguiseHash = ResolveTargetDisguiseHashServer(cand.PlayerId);
            float secondsSinceMove = float.PositiveInfinity;
            float secondsSinceMorph = float.PositiveInfinity;

            if (HiderWitnessByPlayerId.TryGetValue(cand.PlayerId, out HiderWitnessRecord rec) && rec.Initialized)
            {
                secondsSinceMove = now - rec.LastMovedTime;
                secondsSinceMorph = now - rec.LastMorphTime;
            }

            bool hasRecentTaunt = false;
            for (int r = 0; r < RecentTauntNoises.Count; r++)
            {
                if ((now - RecentTauntNoises[r].Time) <= WitnessedTauntMemorySec &&
                    Mathf.Abs(cand.Position.y - RecentTauntNoises[r].Pos.y) <= GroundedBotNavMath.TauntVerticalToleranceMeters &&
                    HorizontalDistSq(cand.Position, RecentTauntNoises[r].Pos) <= WitnessedTauntRadiusSq)
                {
                    hasRecentTaunt = true;
                    break;
                }
            }

            return GroundedBotNavMath.CanHunterDetectPropHiderNonXray(
                horizontalDistSq: distSq,
                verticalDeltaAbs: Mathf.Abs(botPos.y - cand.Position.y),
                hasClearLineOfSight: true,
                isDisguised: disguiseHash != 0,
                secondsSinceLastMove: secondsSinceMove,
                secondsSinceLastMorph: secondsSinceMorph,
                hasRecentNearbySameFloorTaunt: hasRecentTaunt);
        }

        private static bool TryPickNearbyRealArenaPropForInspection(
            Vector3 botPos,
            Vector3 arenaCenter,
            float safeRadius,
            out Vector3 inspectPos)
        {
            inspectPos = Vector3.zero;
            if (ZDOMan.instance == null || ZDOMan.instance.m_objectsByID == null)
            {
                return false;
            }

            float maxDistSq = Mathf.Min(safeRadius, 14f) * Mathf.Min(safeRadius, 14f);
            float minDistSq = 2.5f * 2.5f;
            int seen = 0;
            bool found = false;

            foreach (ZDO zdo in ZDOMan.instance.m_objectsByID.Values)
            {
                if (zdo == null || !zdo.IsValid() || zdo.GetInt(PropHuntState.HashArenaTag, 0) == 0)
                {
                    continue;
                }

                int prefabHash = zdo.GetPrefab();
                if (!PropWhitelist.IsWhitelisted(prefabHash))
                {
                    continue;
                }

                Vector3 p = zdo.GetPosition();
                if (Mathf.Abs(p.y - botPos.y) > GroundedBotNavMath.SameFloorVerticalToleranceMeters)
                {
                    continue;
                }

                float dSq = HorizontalDistSq(botPos, p);
                if (dSq < minDistSq || dSq > maxDistSq)
                {
                    continue;
                }

                seen++;
                if (BotRng.Next(0, seen) == 0)
                {
                    inspectPos = SnapToArenaFloor(p, arenaCenter.y);
                    found = true;
                }
            }

            return found;
        }

        public static void TickClientVisuals(float dt)
        {
            if (GUIManager.IsHeadless() || (ClientVisuals.Count == 0 && ClientHiderVisuals.Count == 0) || dt <= 0f)
            {
                return;
            }

            float lerpFactor = Mathf.Clamp01(dt * 12f);
            foreach (ClientHiderBotVisual hvis in ClientHiderVisuals.Values)
            {
                if (hvis == null || hvis.Root == null)
                {
                    continue;
                }

                Vector3 prevHiderPos = hvis.Root.transform.position;
                float prevHiderYaw = hvis.Root.transform.eulerAngles.y;
                Vector3 nextHiderPos = Vector3.Lerp(prevHiderPos, hvis.TargetPos, lerpFactor);
                hvis.Root.transform.position = nextHiderPos;
                float nextHiderYaw = Mathf.LerpAngle(prevHiderYaw, hvis.TargetYaw, lerpFactor);
                hvis.Root.transform.rotation = Quaternion.Euler(0f, nextHiderYaw, 0f);

                float hiderHorizSpeed = new Vector3(nextHiderPos.x - prevHiderPos.x, 0f, nextHiderPos.z - prevHiderPos.z).magnitude / Mathf.Max(0.001f, dt);

                if (hvis.IsGuessWhoVillager && hvis.VikingVisual != null && hvis.VikingVisual.Root != null)
                {
                    float hiderTurnSpeed = Mathf.DeltaAngle(prevHiderYaw, nextHiderYaw) * Mathf.Deg2Rad / Mathf.Max(0.001f, dt);
                    VikingVisualCloneFactory.UpdateLocomotion(
                        hvis.VikingVisual,
                        hvis.IsPetrified ? 0f : hiderHorizSpeed,
                        hvis.IsPetrified ? 0f : hiderTurnSpeed,
                        isGrounded: true,
                        isAttacking: false);
                }
                else if (hvis.PropHolder != null)
                {
                    if (hvis.TauntBounceTimer > 0f)
                    {
                        hvis.TauntBounceTimer = Mathf.Max(0f, hvis.TauntBounceTimer - dt);
                    }

                    bool hasTauntBounce = !hvis.IsPetrified && hvis.TauntBounceTimer > 0f;
                    float hopY = 0f;
                    Quaternion targetRot = Quaternion.identity;
                    Vector3 targetScale = Vector3.one;

                    if (!hvis.IsPetrified && hiderHorizSpeed > 0.30f)
                    {
                        hvis.HopPhase += dt * Mathf.Clamp(hiderHorizSpeed * 2.6f, 6f, 16f);
                        hopY = Mathf.Abs(Mathf.Sin(hvis.HopPhase)) * 0.08f;
                        float tiltZ = Mathf.Sin(hvis.HopPhase) * 6.5f;
                        targetRot = Quaternion.Euler(0f, 0f, tiltZ);
                    }
                    else
                    {
                        hvis.HopPhase = 0f;
                    }

                    if (hasTauntBounce)
                    {
                        // 0.65s 3-stage jump-pirouette squash-and-stretch taunt animation matching human Hiders
                        float t = Mathf.Clamp01(1f - (hvis.TauntBounceTimer / BotTauntBounceDuration));
                        float spinDir = hvis.TauntSpinDirection >= 0f ? 1f : -1f;
                        Vector3 crouchScale = new Vector3(1.18f, 0.76f, 1.18f);
                        Vector3 stretchScale = new Vector3(0.86f, 1.26f, 0.86f);
                        Vector3 landScale = new Vector3(1.15f, 0.82f, 1.15f);

                        if (t < 0.15f)
                        {
                            float u = t / 0.15f;
                            float ease = u * u * (3f - 2f * u);
                            targetScale = Vector3.Lerp(Vector3.one, crouchScale, ease);
                        }
                        else if (t < 0.75f)
                        {
                            float u = (t - 0.15f) / 0.60f;
                            float arc = Mathf.Sin(u * Mathf.PI);
                            hopY += arc * 0.42f;
                            float spinU = u * u * (3f - 2f * u);
                            targetRot = targetRot * Quaternion.Euler(0f, spinU * 360f * spinDir, arc * 8f * spinDir);
                            if (u < 0.5f)
                            {
                                float s = u / 0.5f;
                                targetScale = Vector3.Lerp(crouchScale, stretchScale, s * s * (3f - 2f * s));
                            }
                            else
                            {
                                float s = (u - 0.5f) / 0.5f;
                                targetScale = Vector3.Lerp(stretchScale, landScale, s * s * (3f - 2f * s));
                            }
                        }
                        else
                        {
                            float u = (t - 0.75f) / 0.25f;
                            float elastic = 1f - Mathf.Exp(-6.5f * u) * Mathf.Cos(u * Mathf.PI * 1.5f);
                            targetScale = Vector3.LerpUnclamped(landScale, Vector3.one, elastic);
                        }
                    }

                    hvis.PropHolder.localPosition = new Vector3(0f, hopY, 0f);
                    hvis.PropHolder.localRotation = targetRot;
                    hvis.PropHolder.localScale = targetScale;
                }
            }

            foreach (ClientBotVisual vis in ClientVisuals.Values)
            {
                if (vis.Root == null)
                {
                    continue;
                }

                Vector3 prevPos = vis.Root.transform.position;
                Vector3 nextPos = Vector3.Lerp(prevPos, vis.TargetPos, lerpFactor);
                vis.Root.transform.position = nextPos;

                float currentYaw = vis.Root.transform.eulerAngles.y;
                float nextYaw = Mathf.LerpAngle(currentYaw, vis.TargetYaw, lerpFactor);
                vis.Root.transform.rotation = Quaternion.Euler(0f, nextYaw, 0f);

                float horizSpeed = (new Vector3(nextPos.x - prevPos.x, 0f, nextPos.z - prevPos.z).magnitude) / Mathf.Max(0.001f, dt);

                if (vis.VikingVisual != null && vis.VikingVisual.IsRealPlayerMesh)
                {
                    float turnSpeed = Mathf.DeltaAngle(currentYaw, nextYaw) * Mathf.Deg2Rad / Mathf.Max(0.001f, dt);
                    bool triggerSwing = vis.SwingTimer > 0f && !vis.WasSwinging;
                    vis.WasSwinging = vis.SwingTimer > 0f;
                    if (vis.SwingTimer > 0f)
                    {
                        vis.SwingTimer = Mathf.Max(0f, vis.SwingTimer - dt);
                    }

                    if (vis.IsStunned)
                    {
                        vis.StunWobblePhase += dt * 11f;
                        vis.Root.transform.rotation = Quaternion.Euler(
                            14f,
                            nextYaw,
                            Mathf.Sin(vis.StunWobblePhase) * 8f);
                    }
                    else
                    {
                        vis.StunWobblePhase = 0f;
                    }

                    VikingVisualCloneFactory.UpdateLocomotion(
                        vis.VikingVisual,
                        vis.IsStunned ? 0f : horizSpeed,
                        vis.IsStunned ? 0f : turnSpeed,
                        isGrounded: true,
                        isAttacking: triggerSwing);
                    continue;
                }
                if (vis.IsStunned)
                {
                    vis.StunWobblePhase += dt * 11f;
                    float wobbleZ = Mathf.Sin(vis.StunWobblePhase) * 8f;
                    if (vis.BodyPivot != null)
                    {
                        vis.BodyPivot.localPosition = Vector3.zero;
                        vis.BodyPivot.localRotation = Quaternion.Euler(22f, 0f, wobbleZ);
                    }

                    if (vis.LeftLegPivot != null)
                    {
                        vis.LeftLegPivot.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                    }

                    if (vis.RightLegPivot != null)
                    {
                        vis.RightLegPivot.localRotation = Quaternion.Euler(10f, 0f, 0f);
                    }

                    if (vis.LeftArmPivot != null)
                    {
                        vis.LeftArmPivot.localRotation = Quaternion.Euler(-35f + wobbleZ * 1.5f, 0f, 0f);
                    }

                    if (vis.SwordArmPivot != null)
                    {
                        vis.SwordArmPivot.localRotation = Quaternion.Euler(-35f - wobbleZ * 1.5f, 0f, 0f);
                    }
                }
                else
                {
                    vis.StunWobblePhase = 0f;
                    if (horizSpeed > 0.25f)
                    {
                        vis.StridePhase += dt * Mathf.Clamp(horizSpeed * 2.2f, 4f, 14f);
                    }
                    else
                    {
                        vis.StridePhase = Mathf.Lerp(vis.StridePhase, 0f, dt * 6f);
                    }

                    float bobY = horizSpeed > 0.25f ? Mathf.Abs(Mathf.Sin(vis.StridePhase)) * 0.06f : 0f;
                    if (vis.BodyPivot != null)
                    {
                        vis.BodyPivot.localPosition = new Vector3(0f, bobY, 0f);
                        vis.BodyPivot.localRotation = Quaternion.identity;
                    }

                    float legAngle = horizSpeed > 0.25f ? Mathf.Sin(vis.StridePhase) * 32f : 0f;
                    if (vis.LeftLegPivot != null)
                    {
                        vis.LeftLegPivot.localRotation = Quaternion.Euler(legAngle, 0f, 0f);
                    }

                    if (vis.RightLegPivot != null)
                    {
                        vis.RightLegPivot.localRotation = Quaternion.Euler(-legAngle, 0f, 0f);
                    }

                    if (vis.LeftArmPivot != null)
                    {
                        float leftArmAngle = horizSpeed > 0.25f ? -Mathf.Sin(vis.StridePhase) * 28f : 0f;
                        vis.LeftArmPivot.localRotation = Quaternion.Euler(leftArmAngle, 0f, 0f);
                    }

                    if (vis.SwordArmPivot != null)
                    {
                        if (vis.SwingTimer > 0f)
                        {
                            vis.SwingTimer = Mathf.Max(0f, vis.SwingTimer - dt);
                            float t = 1f - (vis.SwingTimer / SwingAnimDurationSec);
                            float swingPitch = Mathf.Sin(t * Mathf.PI) * 105f - 20f;
                            vis.SwordArmPivot.localRotation = Quaternion.Euler(swingPitch, 0f, 0f);
                        }
                        else
                        {
                            float idleAngle = -12f + Mathf.Sin(vis.StridePhase) * 10f;
                            vis.SwordArmPivot.localRotation = Quaternion.Euler(idleAngle, 0f, 0f);
                        }
                    }
                }

                if (vis.CloakRenderer != null)
                {
                    Material targetMat = vis.IsSlowed ? _matCloakSlowed : _matCloakNormal;
                    if (targetMat != null && vis.CloakRenderer.sharedMaterial != targetMat)
                    {
                        vis.CloakRenderer.sharedMaterial = targetMat;
                    }
                }
            }
        }

        public static void WriteHiderBotSyncPackage(ZPackage pkg)
        {
            if (pkg == null)
            {
                return;
            }

            int aliveCount = AliveHiderBotCount;
            pkg.Write(aliveCount);
            if (aliveCount <= 0)
            {
                return;
            }

            for (int i = 0; i < ServerHiderBots.Count; i++)
            {
                BotHiderAgent bot = ServerHiderBots[i];
                if (!bot.Alive)
                {
                    continue;
                }

                byte flags = (byte)((bot.IsGuessWhoVillager ? 1 : 0) |
                                    (bot.IsPetrified ? 2 : 0) |
                                    ((bot.GuessWhoVariantId & 0x0F) << 4));

                pkg.Write(bot.BotId);
                pkg.Write(bot.PropPrefabHash);
                pkg.Write(bot.Position);
                pkg.Write(bot.Yaw);
                pkg.Write(flags);
            }
        }

        public static void ApplyClientHiderBotSync(ZPackage pkg)
        {
            if (pkg == null || pkg.Size() == 0 || GUIManager.IsHeadless())
            {
                return;
            }

            int count = pkg.ReadInt();
            if (count <= 0)
            {
                ClearClientHiderBots();
                return;
            }

            ScratchSeenBotIds.Clear();
            for (int i = 0; i < count; i++)
            {
                int botId = pkg.ReadInt();
                int propPrefabHash = pkg.ReadInt();
                Vector3 pos = pkg.ReadVector3();
                float yaw = pkg.ReadSingle();
                byte flags = pkg.GetPos() < pkg.Size() ? pkg.ReadByte() : (byte)0;
                bool isGuessWhoVillager = (flags & 1) != 0;
                bool isPetrified = (flags & 2) != 0;
                byte variantId = (byte)(((flags >> 4) & 0x0F) % GuessWhoSimulation.VariantCount);

                ScratchSeenBotIds.Add(botId);
                if (!ClientHiderVisuals.TryGetValue(botId, out ClientHiderBotVisual vis) ||
                    vis == null ||
                    vis.Root == null ||
                    vis.IsGuessWhoVillager != isGuessWhoVillager ||
                    (!isGuessWhoVillager && vis.PropPrefabHash != propPrefabHash))
                {
                    if (vis != null && vis.Root != null)
                    {
                        UnityEngine.Object.Destroy(vis.Root);
                    }

                    vis = CreateClientHiderBotVisual(botId, propPrefabHash, isGuessWhoVillager, variantId, pos, yaw);
                    ClientHiderVisuals[botId] = vis;
                }
                else if (isGuessWhoVillager && vis.GuessWhoVariantId != variantId)
                {
                    vis.GuessWhoVariantId = variantId;
                    if (vis.VikingVisual != null)
                    {
                        VikingVisualCloneFactory.ApplyVillagerVariant(vis.VikingVisual, variantId);
                        GuessWhoNpcController.ApplyGuessWhoNpcCapeOverride(vis.VikingVisual, variantId);
                    }
                }

                vis.IsPetrified = isPetrified;
                vis.TargetPos = pos;
                vis.TargetYaw = yaw;
            }

            ScratchRemoveBotIds.Clear();
            foreach (KeyValuePair<int, ClientHiderBotVisual> kvp in ClientHiderVisuals)
            {
                if (!ScratchSeenBotIds.Contains(kvp.Key))
                {
                    ScratchRemoveBotIds.Add(kvp.Key);
                }
            }

            for (int i = 0; i < ScratchRemoveBotIds.Count; i++)
            {
                int removeId = ScratchRemoveBotIds[i];
                if (ClientHiderVisuals.TryGetValue(removeId, out ClientHiderBotVisual vis) && vis != null && vis.Root != null)
                {
                    UnityEngine.Object.Destroy(vis.Root);
                }

                ClientHiderVisuals.Remove(removeId);
            }

            ScratchRemoveBotIds.Clear();
            ScratchSeenBotIds.Clear();
        }

        public static bool TryFindClientHiderBotNear(Vector3 hitPos, float radius, out int botId, out Vector3 botPos)
        {
            botId = 0;
            botPos = Vector3.zero;
            if (ClientHiderVisuals.Count == 0 || radius <= 0f)
            {
                return false;
            }

            float radiusSq = radius * radius;
            float maxVertDiff = Mathf.Max(radius, 2.2f);
            float bestDistSq = float.MaxValue;
            bool found = false;

            foreach (ClientHiderBotVisual vis in ClientHiderVisuals.Values)
            {
                if (vis == null || vis.Root == null)
                {
                    continue;
                }

                Vector3 pos = vis.Root.transform.position;
                if (Mathf.Abs(hitPos.y - pos.y) > maxVertDiff)
                {
                    continue;
                }

                float dSq = HorizontalDistSq(hitPos, pos);
                if (dSq <= radiusSq && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    botId = vis.BotId;
                    botPos = pos;
                    found = true;
                }
            }

            return found;
        }

        public static void ClearClientHiderBots()
        {
            foreach (ClientHiderBotVisual vis in ClientHiderVisuals.Values)
            {
                if (vis != null && vis.Root != null)
                {
                    UnityEngine.Object.Destroy(vis.Root);
                }
            }

            ClientHiderVisuals.Clear();
        }

        public static void ClearClientBots()
        {
            foreach (ClientBotVisual vis in ClientVisuals.Values)
            {
                if (vis != null && vis.Root != null)
                {
                    UnityEngine.Object.Destroy(vis.Root);
                }
            }

            ClientVisuals.Clear();
            ClearClientHiderBots();
        }

        // -----------------------------------------------------------------
        // PracticeSeeker Arcade Target Hunt Helpers
        // -----------------------------------------------------------------

        public static void ResetPracticeArcadeTimers()
        {
            _practiceFleeTimer = 0f;
            _practiceProximityCooldown = 0f;
        }

        public static void TickPracticeFleeingMimicServer(
            float dt,
            Vector3 arenaCenter,
            float arenaRadius,
            Vector3 seekerPos,
            bool hasSeekerPos,
            Action<Vector3, Vector3> onMimicRelocated)
        {
            if (dt <= 0f || ZNetScene.instance == null || ZDOMan.instance == null)
            {
                return;
            }

            _practiceFleeTimer += dt;
            if (_practiceProximityCooldown > 0f)
            {
                _practiceProximityCooldown = Mathf.Max(0f, _practiceProximityCooldown - dt);
            }

            bool periodicTrigger = _practiceFleeTimer >= PracticeMimicPeriodicFleeSec;
            bool proximityTrigger = false;
            ZDO targetZdo = null;
            GameObject targetInstance = null;

            int maxSlots = Math.Max(6, PropHuntState.DecoysTotal);
            int validFoundCount = 0;
            ZDOID periodicZdoId = ZDOID.None;
            GameObject periodicInst = null;

            for (int i = 0; i < maxSlots; i++)
            {
                if (!SkyArenaManager.TryGetPracticeDecoyInstance(i, out ZDOID candidateZdoId, out GameObject candidateInst) ||
                    candidateZdoId.IsNone() ||
                    candidateInst == null)
                {
                    continue;
                }

                validFoundCount++;
                if (hasSeekerPos &&
                    _practiceProximityCooldown <= 0f &&
                    !proximityTrigger &&
                    HorizontalDistSq(seekerPos, candidateInst.transform.position) <= PracticeMimicProximityFleeRadiusSq)
                {
                    proximityTrigger = true;
                    targetZdo = ZDOMan.instance.GetZDO(candidateZdoId);
                    targetInstance = candidateInst;
                    break;
                }

                if (periodicTrigger && BotRng.Next(0, validFoundCount) == 0)
                {
                    periodicZdoId = candidateZdoId;
                    periodicInst = candidateInst;
                }
            }

            if (!proximityTrigger)
            {
                if (!periodicTrigger || periodicZdoId.IsNone() || periodicInst == null)
                {
                    return;
                }

                targetZdo = ZDOMan.instance.GetZDO(periodicZdoId);
                targetInstance = periodicInst;
            }

            if (targetZdo == null || !targetZdo.IsValid())
            {
                return;
            }

            Vector3 oldPos = targetZdo.GetPosition();
            float safeRadius = Mathf.Max(8f, arenaRadius);
            Vector3 newPos = PickRandomWaypoint(arenaCenter, safeRadius);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if ((!hasSeekerPos || HorizontalDistSq(newPos, seekerPos) >= 8f * 8f) &&
                    HorizontalDistSq(newPos, oldPos) >= 5f * 5f)
                {
                    break;
                }

                newPos = PickRandomWaypoint(arenaCenter, safeRadius);
            }

            newPos = SnapToArenaFloor(newPos, arenaCenter.y);
            targetZdo.SetOwner(ZDOMan.GetSessionID());
            targetZdo.SetPosition(newPos);
            if (targetInstance != null)
            {
                targetInstance.transform.position = newPos;
            }

            _practiceFleeTimer = 0f;
            if (proximityTrigger)
            {
                _practiceProximityCooldown = PracticeMimicProximityCooldownSec;
            }

            onMimicRelocated?.Invoke(oldPos, newPos);
        }

        public static string ComputePracticeGrade(
            int decoysFound,
            int decoysTotal,
            int whiffs,
            float elapsedSec,
            float totalHuntSec)
        {
            int safeFound = Math.Max(0, decoysFound);
            int safeTotal = Math.Max(1, decoysTotal);
            int safeWhiffs = Math.Max(0, whiffs);
            float safeElapsed = Math.Max(0f, elapsedSec);
            float safeDuration = Math.Max(1f, totalHuntSec);

            int totalSwings = safeFound + safeWhiffs;
            float accuracy = totalSwings > 0 ? (float)safeFound / totalSwings : 0f;
            float completion = (float)safeFound / safeTotal;

            if (safeFound >= safeTotal)
            {
                if (accuracy >= 0.80f && safeElapsed <= safeDuration * 0.45f)
                {
                    return "S";
                }

                if (accuracy >= 0.65f && safeElapsed <= safeDuration * 0.70f)
                {
                    return "A";
                }

                if (accuracy >= 0.45f)
                {
                    return "B";
                }

                return "C";
            }

            return completion >= 0.75f && accuracy >= 0.50f ? "B" : "C";
        }

        public static string FormatPracticeArcadeSummary(
            int decoysFound,
            int decoysTotal,
            int whiffs,
            float elapsedSec,
            float totalHuntSec)
        {
            int safeFound = Math.Max(0, decoysFound);
            int safeTotal = Math.Max(0, decoysTotal);
            int safeWhiffs = Math.Max(0, whiffs);
            int totalSwings = safeFound + safeWhiffs;
            int accPct = totalSwings > 0
                ? (int)Math.Round((safeFound * 100.0) / totalSwings, MidpointRounding.AwayFromZero)
                : 0;
            string grade = ComputePracticeGrade(safeFound, safeTotal, safeWhiffs, elapsedSec, totalHuntSec);
            string whiffLabel = safeWhiffs == 1 ? "whiff" : "whiffs";
            return $"Arcade Grade [{grade}] | Targets: {safeFound}/{safeTotal} | Accuracy: {accPct}% ({safeWhiffs} {whiffLabel}) | Time: {Math.Max(0f, elapsedSec):0.0}s";
        }

        // -----------------------------------------------------------------
        // Internal Geometry & Visual Helpers
        // -----------------------------------------------------------------

        private static bool IsActiveArenaVikingGreatHall()
        {
            string activeName = PropHuntState.ActiveArenaName;
            if (string.IsNullOrWhiteSpace(activeName))
            {
                return false;
            }

            string normalized = activeName.Trim().Replace(" ", string.Empty).Replace("_", string.Empty).Replace("-", string.Empty);
            return string.Equals(normalized, "VikingGreatHall", StringComparison.OrdinalIgnoreCase);
        }

        private static readonly Vector3[] GreatHallMezzanineAndStairWaypointsLocal =
        {
            // Real VikingGreatHall.blueprint 3-step staircases (West-North, West-South, East-North)
            // and 2nd-story North/South mezzanine gallery sweep points (Y=3.0m, Z=+/-8.8m)
            new Vector3(-10.0f, 0.2f,  1.2f),
            new Vector3(-10.0f, 3.1f,  8.6f),
            new Vector3( -6.0f, 3.1f,  8.8f),
            new Vector3(  0.0f, 3.1f,  8.8f),
            new Vector3(  6.0f, 3.1f,  8.8f),
            new Vector3( 10.0f, 3.1f,  8.6f),
            new Vector3( 10.0f, 0.2f,  1.2f),
            new Vector3(-10.0f, 0.2f, -1.2f),
            new Vector3(-10.0f, 3.1f, -8.6f),
            new Vector3( -6.0f, 3.1f, -8.8f),
            new Vector3(  0.0f, 3.1f, -8.8f),
            new Vector3(  6.0f, 3.1f, -8.8f)
        };

        private static Vector3 PickRandomWaypoint(Vector3 arenaCenter, float arenaRadius)
        {
            bool isGrounded = arenaCenter.y < PropHuntState.SkyArenaMinAltitudeY;
            bool isGreatHall = IsActiveArenaVikingGreatHall();
            Vector3 fallback = SnapToArenaFloor(arenaCenter, arenaCenter.y);

            // Include 2nd-story mezzanine & stair waypoints inside indoor multi-story halls
            if (isGreatHall && BotRng.NextDouble() < 0.24)
            {
                Vector3 localWp = GreatHallMezzanineAndStairWaypointsLocal[BotRng.Next(0, GreatHallMezzanineAndStairWaypointsLocal.Length)];
                return SnapToArenaFloor(arenaCenter + localWp, arenaCenter.y);
            }

            for (int attempt = 0; attempt < 10; attempt++)
            {
                Vector3 candidate;
                if (isGreatHall)
                {
                    float lx = (float)((BotRng.NextDouble() * 2.0 - 1.0) * GreatHallHiderHalfX);
                    float lz = (float)((BotRng.NextDouble() * 2.0 - 1.0) * GreatHallHiderHalfZ);
                    if (GuessWhoNpcController.IsGreatHallBlockedFootprint(lx, lz))
                    {
                        GuessWhoNpcController.PushOutOfGreatHallBlockedFootprint(lx, lz, out lx, out lz);
                    }

                    candidate = new Vector3(arenaCenter.x + lx, arenaCenter.y, arenaCenter.z + lz);
                }
                else
                {
                    float angle = (float)(BotRng.NextDouble() * Math.PI * 2.0);
                    float dist = (float)(Math.Sqrt(BotRng.NextDouble()) * arenaRadius * 0.72);
                    candidate = new Vector3(
                        arenaCenter.x + Mathf.Cos(angle) * dist,
                        arenaCenter.y,
                        arenaCenter.z + Mathf.Sin(angle) * dist);
                }

                Vector3 snapped = SnapToArenaFloor(candidate, arenaCenter.y);
                if (!isGrounded || snapped.y >= GroundedArenaLocator.BotWaterAvoidanceY)
                {
                    return snapped;
                }
            }

            return fallback;
        }

        private static Vector3 SnapToArenaFloor(Vector3 pos, float fallbackY)
        {
            float stepProbeOffset = GroundedBotNavMath.MaxStepUpMeters + 0.15f;
            if (fallbackY < PropHuntState.SkyArenaMinAltitudeY)
            {
                bool hasGround = GroundedArenaLocator.TrySampleGroundHeight(pos, out float groundY);
                float refY = hasGround ? groundY : fallbackY;
                float currentRefY = pos.y > -500f && Mathf.Abs(pos.y - refY) <= 6.5f ? pos.y : refY;
                // Roof/ceiling-safe raycast: probes +1.55m above currentRefY so bots climb stairs cleanly
                // without ever teleporting upward through an overhead 3.0m mezzanine or roof.
                float rayStartY = currentRefY + stepProbeOffset;
                bool hasStructureHit = Physics.Raycast(
                    new Vector3(pos.x, rayStartY, pos.z),
                    Vector3.down,
                    out RaycastHit groundHit,
                    6.5f,
                    FloorRayMask,
                    QueryTriggerInteraction.Ignore);
                float structureY = hasStructureHit ? groundHit.point.y : 0f;

                float snappedY = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                    currentRefY,
                    hasGround,
                    groundY,
                    hasStructureHit,
                    structureY,
                    fallbackY,
                    dt: 1.0f,
                    maxStepRate: 0f);

                float clampedY = Mathf.Max(snappedY, GroundedBotNavMath.SwimSurfaceClampY);
                return new Vector3(pos.x, clampedY, pos.z);
            }

            float skyRefY = Mathf.Max(fallbackY, pos.y);
            if (Physics.Raycast(
                    new Vector3(pos.x, skyRefY + stepProbeOffset, pos.z),
                    Vector3.down,
                    out RaycastHit hit,
                    6.5f,
                    FloorRayMask,
                    QueryTriggerInteraction.Ignore))
            {
                if (hit.point.y >= fallbackY - 2.5f && hit.point.y <= skyRefY + GroundedBotNavMath.MaxStepUpMeters)
                {
                    return new Vector3(pos.x, hit.point.y, pos.z);
                }
            }

            return new Vector3(pos.x, skyRefY, pos.z);
        }

        private static bool AdvanceGroundedOrSkyAgent(
            int agentId,
            ref Vector3 position,
            ref float yaw,
            ref Vector3 stuckAnchorPos,
            ref float stuckWindowTimer,
            ref float unwedgeUntilTime,
            ref float unwedgeYawDeg,
            ref int unwedgeAttemptCount,
            Vector3 desiredDir,
            float stepDist,
            Vector3 arenaCenter,
            float safeRadius,
            float turnRateDegPerSec,
            float dt,
            float now)
        {
            bool isGrounded = arenaCenter.y < PropHuntState.SkyArenaMinAltitudeY;
            bool isGreatHall = IsActiveArenaVikingGreatHall();
            bool triggeredUnwedge = false;
            float moveX = desiredDir.x;
            float moveZ = desiredDir.z;

            if (stuckAnchorPos.sqrMagnitude < 0.0001f)
            {
                stuckAnchorPos = position;
            }

            // 1. Stuck-unwedge rotation in BOTH grounded & sky/blueprint arenas (1.1s window, < 0.35m displacement)
            stuckWindowTimer += dt;
            if (GroundedBotNavMath.ComputeUnwedgeHeading(
                    yaw,
                    stuckAnchorPos.x,
                    stuckAnchorPos.z,
                    position.x,
                    position.z,
                    stuckWindowTimer,
                    isAttemptingMove: true,
                    attemptSeed: agentId * 17 + unwedgeAttemptCount,
                    out float newUnwedgeYaw,
                    out bool resetWindow))
            {
                triggeredUnwedge = true;
                unwedgeAttemptCount++;
                unwedgeYawDeg = newUnwedgeYaw;
                unwedgeUntilTime = now + GroundedBotNavMath.UnwedgeDurationSeconds;
            }

            if (resetWindow)
            {
                stuckAnchorPos = position;
                stuckWindowTimer = 0f;
            }

            if (now < unwedgeUntilTime)
            {
                GroundedBotNavMath.YawToHorizontalDir(unwedgeYawDeg, out moveX, out moveZ);
            }

            // 2. 3-Ray whisker obstacle avoidance in BOTH grounded & sky/blueprint arenas (forward 1.5m, +/-35 deg)
            EvaluateHorizontalWhiskers(
                position,
                moveX,
                moveZ,
                agentId,
                out moveX,
                out moveZ);

            if (isGrounded)
            {
                // 3. Coastal/pond water recovery (< 29.8f -> clamp swim Y 29.6f + steer uphill toward dry arena center)
                if (GroundedBotNavMath.ComputeWaterRecoverySteer(
                        position.x,
                        position.y,
                        position.z,
                        arenaCenter.x,
                        arenaCenter.z,
                        moveX,
                        moveZ,
                        out float waterClampedY,
                        out moveX,
                        out moveZ))
                {
                    position.y = waterClampedY;
                }
            }

            float desiredYaw = Mathf.Atan2(moveX, moveZ) * Mathf.Rad2Deg;
            yaw = Mathf.MoveTowardsAngle(yaw, desiredYaw, turnRateDegPerSec * dt);

            Vector3 nextPos = new Vector3(
                position.x + moveX * stepDist,
                position.y,
                position.z + moveZ * stepDist);

            if (isGreatHall)
            {
                GroundedBotNavMath.ClampInsideGreatHallInterior(
                    nextPos.x - arenaCenter.x,
                    nextPos.z - arenaCenter.z,
                    out float lx,
                    out float lz);
                nextPos = new Vector3(arenaCenter.x + lx, nextPos.y, arenaCenter.z + lz);
            }
            else
            {
                Vector3 fromCenter = nextPos - arenaCenter;
                fromCenter.y = 0f;
                float maxDist = safeRadius * 0.88f;
                if (fromCenter.sqrMagnitude > maxDist * maxDist)
                {
                    fromCenter = fromCenter.normalized * maxDist;
                    nextPos = new Vector3(arenaCenter.x + fromCenter.x, nextPos.y, arenaCenter.z + fromCenter.z);
                }
            }

            if (isGrounded)
            {
                // 4. Dual-layer ground & stair snapping (structure floorboards/porch steps <= 1.4m + terrain)
                float snappedY = SampleGroundedVerticalSnap(position.y, nextPos, arenaCenter.y, dt);
                if (snappedY < GroundedBotNavMath.WaterSubmergeThresholdY)
                {
                    snappedY = GroundedBotNavMath.SwimSurfaceClampY;
                }

                position = new Vector3(nextPos.x, snappedY, nextPos.z);
            }
            else
            {
                // Smooth stair/mezzanine vertical snap in Sky Arenas (never teleports upward through 3.0m ceilings)
                float rayStartY = position.y + GroundedBotNavMath.MaxStepUpMeters + 0.15f;
                bool hasSkyFloor = Physics.Raycast(
                    new Vector3(nextPos.x, rayStartY, nextPos.z),
                    Vector3.down,
                    out RaycastHit skyHit,
                    6.5f,
                    FloorRayMask,
                    QueryTriggerInteraction.Ignore);
                float skyHitY = hasSkyFloor && skyHit.point.y >= arenaCenter.y - 2.5f ? skyHit.point.y : 0f;
                bool validSkyFloor = hasSkyFloor && skyHit.point.y >= arenaCenter.y - 2.5f;
                float snappedSkyY = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                    position.y,
                    hasTerrainHeight: false,
                    terrainY: 0f,
                    hasStructureHit: validSkyFloor,
                    structureHitY: skyHitY,
                    fallbackY: arenaCenter.y,
                    dt: dt);
                position = new Vector3(nextPos.x, snappedSkyY, nextPos.z);
            }

            return triggeredUnwedge;
        }

        private static void EvaluateHorizontalWhiskers(
            Vector3 currentPos,
            float desiredDirX,
            float desiredDirZ,
            int agentId,
            out float steerX,
            out float steerZ)
        {
            GroundedBotNavMath.NormalizeHorizontal(desiredDirX, desiredDirZ, out float fwdX, out float fwdZ);
            GroundedBotNavMath.RotateHorizontal(fwdX, fwdZ, -GroundedBotNavMath.WhiskerAngleDegrees, out float leftX, out float leftZ);
            GroundedBotNavMath.RotateHorizontal(fwdX, fwdZ, GroundedBotNavMath.WhiskerAngleDegrees, out float rightX, out float rightZ);

            Vector3 rayOrigin = currentPos + Vector3.up * 0.85f;
            float range = GroundedBotNavMath.WhiskerForwardRangeMeters;

            bool fwdBlocked = Physics.Raycast(
                rayOrigin,
                new Vector3(fwdX, 0f, fwdZ),
                out RaycastHit fwdHit,
                range,
                BotObstacleWhiskerMask,
                QueryTriggerInteraction.Ignore);
            float fwdClear = fwdBlocked ? fwdHit.distance : range;

            bool leftBlocked = Physics.Raycast(
                rayOrigin,
                new Vector3(leftX, 0f, leftZ),
                out RaycastHit leftHit,
                range,
                BotObstacleWhiskerMask,
                QueryTriggerInteraction.Ignore);
            float leftClear = leftBlocked ? leftHit.distance : range;

            bool rightBlocked = Physics.Raycast(
                rayOrigin,
                new Vector3(rightX, 0f, rightZ),
                out RaycastHit rightHit,
                range,
                BotObstacleWhiskerMask,
                QueryTriggerInteraction.Ignore);
            float rightClear = rightBlocked ? rightHit.distance : range;

            int preferTurnSign = (agentId % 2 == 0) ? 1 : -1;
            GroundedBotNavMath.ComputeWhiskerSteerDirection(
                fwdX,
                fwdZ,
                fwdBlocked,
                fwdClear,
                leftBlocked,
                leftClear,
                rightBlocked,
                rightClear,
                preferTurnSign,
                out steerX,
                out steerZ);
        }

        private static float SampleGroundedVerticalSnap(
            float currentY,
            Vector3 probePos,
            float fallbackY,
            float dt)
        {
            bool hasGround = GroundedArenaLocator.TrySampleGroundHeight(probePos, out float groundY);
            float rayStartY = currentY + GroundedBotNavMath.MaxStepUpMeters + 0.15f;
            bool hasStructureHit = Physics.Raycast(
                new Vector3(probePos.x, rayStartY, probePos.z),
                Vector3.down,
                out RaycastHit hit,
                6.0f,
                FloorRayMask,
                QueryTriggerInteraction.Ignore);
            float structureY = hasStructureHit ? hit.point.y : 0f;

            return GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                currentY,
                hasGround,
                groundY,
                hasStructureHit,
                structureY,
                fallbackY,
                dt);
        }

        private static float HorizontalDistSq(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        private static void EnsureMaterials()
        {
            if (_matCloakNormal != null)
            {
                return;
            }

            Shader shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            Shader fxShader = Shader.Find("Sprites/Default") ?? shader;
            _matCloakNormal = CreateMaterial(shader, new Color(0.76f, 0.14f, 0.14f, 1f));
            _matCloakSlowed = CreateMaterial(shader, new Color(0.28f, 0.62f, 0.88f, 1f));
            _matAuraParticle = CreateMaterial(fxShader, Color.white);
        }

        public static void DestroyMaterials()
        {
            DestroyMaterial(ref _matCloakNormal);
            DestroyMaterial(ref _matCloakSlowed);
            DestroyMaterial(ref _matAuraParticle);
        }

        private static void DestroyMaterial(ref Material mat)
        {
            if (mat != null)
            {
                UnityEngine.Object.Destroy(mat);
                mat = null;
            }
        }

        private static Material CreateMaterial(Shader shader, Color color)
        {
            var mat = shader != null ? new Material(shader) : new Material(Shader.Find("Hidden/Internal-Colored"));
            mat.color = color;
            return mat;
        }

        private static ClientBotVisual CreateClientBotVisual(int botId, Vector3 pos, float yaw)
        {
            VikingVisualCloneFactory.ClonedVikingVisual vikingClone =
                VikingVisualCloneFactory.CreateSeekerClone(Mathf.Max(0, botId - 1), null);
            if (vikingClone != null && vikingClone.IsRealPlayerMesh && vikingClone.Root != null)
            {
                vikingClone.Root.name = $"PH_BotSeeker_{botId}";
                vikingClone.Root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                return new ClientBotVisual
                {
                    BotId = botId,
                    VikingVisual = vikingClone,
                    Root = vikingClone.Root,
                    TargetPos = pos,
                    TargetYaw = yaw,
                    SwingTimer = 0f,
                    WasSwinging = false,
                    StridePhase = 0f,
                    StunWobblePhase = 0f,
                    IsSlowed = false,
                    IsStunned = false
                };
            }

            if (vikingClone != null && vikingClone.Root != null)
            {
                UnityEngine.Object.Destroy(vikingClone.Root);
            }

            EnsureMaterials();

            var root = new GameObject($"PH_BotSeeker_{botId}");
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            var bodyPivot = new GameObject("BodyPivot");
            bodyPivot.transform.SetParent(root.transform, false);
            bodyPivot.transform.localPosition = Vector3.zero;
            bodyPivot.transform.localRotation = Quaternion.identity;

            // Keep articulated pivot hierarchy intact for fallback locomotion/swing animation.
            var leftLegPivot = new GameObject("LeftLegPivot");
            leftLegPivot.transform.SetParent(bodyPivot.transform, false);
            leftLegPivot.transform.localPosition = new Vector3(-0.15f, 0.68f, 0f);

            var rightLegPivot = new GameObject("RightLegPivot");
            rightLegPivot.transform.SetParent(bodyPivot.transform, false);
            rightLegPivot.transform.localPosition = new Vector3(0.15f, 0.68f, 0f);

            var leftArmPivot = new GameObject("LeftArmPivot");
            leftArmPivot.transform.SetParent(bodyPivot.transform, false);
            leftArmPivot.transform.localPosition = new Vector3(-0.36f, 1.32f, 0f);

            var swordArmPivot = new GameObject("SwordArmPivot");
            swordArmPivot.transform.SetParent(bodyPivot.transform, false);
            swordArmPivot.transform.localPosition = new Vector3(0.36f, 1.32f, 0f);

            GameObject visualClone =
                PropCloneFactory.CreateVisualPropClone(HashPrefabArmorStand, bodyPivot.transform) ??
                PropCloneFactory.CreateVisualPropClone(HashPrefabGuardStone, bodyPivot.transform);
            if (visualClone != null)
            {
                visualClone.name = "FallbackSeekerVisual";
                visualClone.transform.localPosition = Vector3.zero;
                visualClone.transform.localRotation = Quaternion.identity;
            }

            CreateFallbackMarkerAura(
                "FallbackSeekerAura",
                bodyPivot.transform,
                new Vector3(0f, 1.25f, 0f),
                new Color(0.90f, 0.16f, 0.16f, 1f),
                2.8f,
                1.2f);

            return new ClientBotVisual
            {
                BotId = botId,
                Root = root,
                BodyPivot = bodyPivot.transform,
                LeftArmPivot = leftArmPivot.transform,
                SwordArmPivot = swordArmPivot.transform,
                LeftLegPivot = leftLegPivot.transform,
                RightLegPivot = rightLegPivot.transform,
                CloakRenderer = null,
                TargetPos = pos,
                TargetYaw = yaw,
                SwingTimer = 0f,
                StridePhase = 0f,
                StunWobblePhase = 0f,
                IsSlowed = false,
                IsStunned = false
            };
        }

        private static void CreateFallbackMarkerAura(
            string name,
            Transform parent,
            Vector3 localPos,
            Color color,
            float lightRange,
            float lightIntensity)
        {
            var marker = new GameObject(name);
            marker.transform.SetParent(parent, false);
            marker.transform.localPosition = localPos;
            marker.transform.localRotation = Quaternion.identity;

            Light pointLight = marker.AddComponent<Light>();
            pointLight.type = LightType.Point;
            pointLight.color = color;
            pointLight.range = lightRange;
            pointLight.intensity = lightIntensity;
            pointLight.shadows = LightShadows.None;

            ParticleSystem ps = marker.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.38f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.16f);
            main.startColor = color;
            main.gravityModifier = -0.10f;
            main.maxParticles = 12;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 8f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            ParticleSystemRenderer psRenderer = marker.GetComponent<ParticleSystemRenderer>();
            if (psRenderer != null)
            {
                psRenderer.shadowCastingMode = ShadowCastingMode.Off;
                psRenderer.receiveShadows = false;
                if (_matAuraParticle != null)
                {
                    psRenderer.sharedMaterial = _matAuraParticle;
                }
            }

            ps.Play();
        }

        private static ClientHiderBotVisual CreateClientHiderBotVisual(
            int botId,
            int propPrefabHash,
            bool isGuessWhoVillager,
            byte variantId,
            Vector3 pos,
            float yaw)
        {
            if (isGuessWhoVillager)
            {
                VikingVisualCloneFactory.ClonedVikingVisual villagerVisual =
                    VikingVisualCloneFactory.CreateVillagerClone(variantId, null);
                if (villagerVisual != null && villagerVisual.Root != null)
                {
                    GuessWhoNpcController.ApplyGuessWhoNpcCapeOverride(villagerVisual, variantId);
                    villagerVisual.Root.name = $"PH_BotHiderVillager_{botId}";
                    villagerVisual.Root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                    return new ClientHiderBotVisual
                    {
                        BotId = botId,
                        PropPrefabHash = 0,
                        IsGuessWhoVillager = true,
                        GuessWhoVariantId = variantId,
                        VikingVisual = villagerVisual,
                        Root = villagerVisual.Root,
                        PropHolder = null,
                        TargetPos = pos,
                        TargetYaw = yaw,
                        HopPhase = 0f
                    };
                }
            }

            int pieceLayer = LayerMask.NameToLayer("piece");
            if (pieceLayer < 0)
            {
                pieceLayer = 10;
            }

            var root = new GameObject($"PH_BotHider_{botId}");
            root.layer = pieceLayer;
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            GameObject holder = new GameObject("PropVisualHolder");
            holder.SetActive(false);
            holder.transform.SetParent(root.transform, false);

            GameObject clone = PropCloneFactory.CreateVisualPropClone(propPrefabHash, holder.transform);

            if (clone != null)
            {
                clone.transform.localPosition = Vector3.zero;
                clone.transform.localRotation = Quaternion.identity;
                Collider[] cols = clone.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++)
                {
                    if (cols[i] != null)
                    {
                        UnityEngine.Object.Destroy(cols[i]);
                    }
                }
            }
            else
            {
                GameObject fallbackClone =
                    PropCloneFactory.CreateVisualPropClone(HashPrefabWoodChest, holder.transform) ??
                    PropCloneFactory.CreateVisualPropClone(HashPrefabBarrelChest, holder.transform);
                if (fallbackClone != null)
                {
                    fallbackClone.name = "FallbackPropVisual";
                    fallbackClone.transform.localPosition = Vector3.zero;
                    fallbackClone.transform.localRotation = Quaternion.identity;
                }
                else
                {
                    EnsureMaterials();
                    CreateFallbackMarkerAura(
                        "FallbackPropMarker",
                        holder.transform,
                        new Vector3(0f, 0.65f, 0f),
                        new Color(0.92f, 0.72f, 0.28f, 1f),
                        2.0f,
                        0.9f);
                }
            }

            holder.SetActive(true);

            // Attach fitted non-trigger BoxCollider + SpoofedPropHoverable so Seekers hovering over AI Hider Bots
            // see the exact same localized prop hover name as real world props & human Hiders.
            AttachBotPropHoverCollider(root, holder, propPrefabHash, pieceLayer);

            return new ClientHiderBotVisual
            {
                BotId = botId,
                PropPrefabHash = propPrefabHash,
                IsGuessWhoVillager = false,
                GuessWhoVariantId = 0,
                VikingVisual = null,
                Root = root,
                PropHolder = holder.transform,
                TargetPos = pos,
                TargetYaw = yaw,
                HopPhase = 0f
            };
        }

        private static void AdvanceHiderBotTowardWaypoint(
            BotHiderAgent bot,
            Vector3 arenaCenter,
            float safeRadius,
            float speed,
            float dt)
        {
            Vector3 delta = bot.TargetWaypoint - bot.Position;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist <= 0.55f)
            {
                bot.HasSettled = true;
                bot.IsFleeing = false;
                bot.Yaw = Mathf.Repeat(Mathf.Round(bot.Yaw / 90f) * 90f, 360f);
                bot.StuckAnchorPos = bot.Position;
                bot.StuckWindowTimer = 0f;
                return;
            }

            Vector3 moveGoal = bot.TargetWaypoint;
            bool reroutedCorridor = false;
            if (IsActiveArenaVikingGreatHall())
            {
                Vector3 localBot = bot.Position - arenaCenter;
                Vector3 localGoal = moveGoal - arenaCenter;
                if (localBot.y <= 0.65f &&
                    localGoal.y < GroundedBotNavMath.GreatHallGroundCeilingThresholdY &&
                    GroundedBotNavMath.ResolveGreatHallGroundCorridorGoal(
                        localBot.x,
                        localBot.z,
                        localGoal.x,
                        localGoal.z,
                        out float corrLx,
                        out float corrLz))
                {
                    moveGoal = new Vector3(arenaCenter.x + corrLx, moveGoal.y, arenaCenter.z + corrLz);
                    reroutedCorridor = true;
                }
            }

            Vector3 moveDelta = moveGoal - bot.Position;
            moveDelta.y = 0f;
            float moveDist = moveDelta.magnitude;
            Vector3 dir = moveDist > 1e-4f ? (moveDelta / moveDist) : (delta / dist);
            float step = Mathf.Min(reroutedCorridor ? Mathf.Max(moveDist, 0.25f) : dist, speed * dt);
            bool triggeredUnwedge = AdvanceGroundedOrSkyAgent(
                bot.BotId + 100,
                ref bot.Position,
                ref bot.Yaw,
                ref bot.StuckAnchorPos,
                ref bot.StuckWindowTimer,
                ref bot.UnwedgeUntilTime,
                ref bot.UnwedgeYawDeg,
                ref bot.UnwedgeAttemptCount,
                dir,
                step,
                arenaCenter,
                safeRadius,
                360f,
                dt,
                Time.unscaledTime);

            if (triggeredUnwedge && bot.UnwedgeAttemptCount % 2 == 0)
            {
                bot.TargetWaypoint = bot.IsGuessWhoVillager
                    ? PickRandomWaypoint(arenaCenter, safeRadius)
                    : PickTuckedOuterWaypoint(arenaCenter, safeRadius, bot.Position, null);
            }
        }

        private static void TriggerHiderBotSmokeFlee(
            BotHiderAgent bot,
            Vector3 arenaCenter,
            float safeRadius,
            List<Vector3> seekerPositions)
        {
            if (bot == null || !bot.Alive)
            {
                return;
            }

            OnHiderBotSmokePuff?.Invoke(bot.Position);
            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            bot.SmokeFleeCooldown = balance != null ? balance.BotHiderSmokeFleeCooldownSec : HiderBotSmokeFleeCooldownSec;

            // Swap into a new fitting prop while keeping current HP ratio
            float oldMaxHp = Mathf.Max(1f, bot.MaxHealth);
            float hpRatio = Mathf.Clamp01(bot.Health / oldMaxHp);
            PickCuratedPropForTierFilter(_activeHiderTierFilter, bot.PropPrefabHash, out int newHash, out string newDisplayName, out PropSizeTier newTier);
            float newMaxHp = GetHiderBotMaxHpForTier(newTier);
            bot.PropPrefabHash = newHash;
            bot.PropDisplayName = newDisplayName;
            bot.PropTier = newTier;
            bot.MaxHealth = newMaxHp;
            bot.Health = Mathf.Clamp(hpRatio * newMaxHp, 1f, newMaxHp);

            bot.TargetWaypoint = PickTuckedOuterWaypoint(arenaCenter, safeRadius, bot.Position, seekerPositions);
            bot.IsFleeing = true;
            bot.HasSettled = false;
        }

        private static Vector3 PickTuckedOuterWaypoint(
            Vector3 arenaCenter,
            float safeRadius,
            Vector3 avoidOrigin,
            List<Vector3> seekerPositions)
        {
            float effectiveMaxRadius = safeRadius;
            float minFactor = 0.45f;
            float maxFactor = 0.85f;
            if (PropHuntState.IsStormRingActive && PropHuntState.StormRingRadius > 1f)
            {
                effectiveMaxRadius = Mathf.Min(safeRadius, Mathf.Max(2f, PropHuntState.StormRingRadius * 0.82f));
                minFactor = 0.20f;
                maxFactor = 0.85f;
            }

            Vector3 bestCandidate = SnapToArenaFloor(arenaCenter, arenaCenter.y);
            float bestScore = float.MinValue;
            bool isGrounded = arenaCenter.y < PropHuntState.SkyArenaMinAltitudeY;
            bool isGreatHall = IsActiveArenaVikingGreatHall();

            for (int attempt = 0; attempt < 14; attempt++)
            {
                Vector3 candidate;
                if (isGreatHall)
                {
                    // Tuck neatly inside VikingGreatHall rectangular bounds (+/-13.5m x +/-9.2m) near walls & alcoves
                    bool alongSideWall = (attempt & 1) == 0;
                    float lx = alongSideWall
                        ? (float)((BotRng.NextDouble() * 2.0 - 1.0) * GreatHallHiderHalfX)
                        : ((BotRng.Next(0, 2) == 0 ? -1f : 1f) * (9.5f + (float)BotRng.NextDouble() * (GreatHallHiderHalfX - 9.5f)));
                    float lz = alongSideWall
                        ? ((BotRng.Next(0, 2) == 0 ? -1f : 1f) * (5.2f + (float)BotRng.NextDouble() * (GreatHallHiderHalfZ - 5.2f)))
                        : (float)((BotRng.NextDouble() * 2.0 - 1.0) * GreatHallHiderHalfZ);

                    if (GuessWhoNpcController.IsGreatHallBlockedFootprint(lx, lz))
                    {
                        GuessWhoNpcController.PushOutOfGreatHallBlockedFootprint(lx, lz, out lx, out lz);
                    }

                    lx = Mathf.Clamp(lx, -GreatHallHiderHalfX, GreatHallHiderHalfX);
                    lz = Mathf.Clamp(lz, -GreatHallHiderHalfZ, GreatHallHiderHalfZ);
                    candidate = new Vector3(arenaCenter.x + lx, arenaCenter.y, arenaCenter.z + lz);
                }
                else
                {
                    float angle = (float)(BotRng.NextDouble() * Math.PI * 2.0);
                    float radiusFactor = minFactor + (float)BotRng.NextDouble() * (maxFactor - minFactor);
                    float dist = effectiveMaxRadius * radiusFactor;
                    candidate = new Vector3(
                        arenaCenter.x + Mathf.Cos(angle) * dist,
                        arenaCenter.y,
                        arenaCenter.z + Mathf.Sin(angle) * dist);
                }

                if (isGrounded &&
                    GroundedArenaLocator.TrySampleGroundHeight(candidate, out float rawGroundY) &&
                    rawGroundY < GroundedArenaLocator.BotWaterAvoidanceY)
                {
                    continue;
                }

                candidate = SnapToArenaFloor(candidate, arenaCenter.y);

                float score = HorizontalDistSq(candidate, avoidOrigin);
                if (seekerPositions != null && seekerPositions.Count > 0)
                {
                    float nearestSeekerSq = float.MaxValue;
                    for (int s = 0; s < seekerPositions.Count; s++)
                    {
                        float dSq = HorizontalDistSq(candidate, seekerPositions[s]);
                        if (dSq < nearestSeekerSq)
                        {
                            nearestSeekerSq = dSq;
                        }
                    }

                    score = nearestSeekerSq * 2.0f + score * 0.5f;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestCandidate = candidate;
                }
            }

            return bestCandidate;
        }

        private static void AttachBotPropHoverCollider(
            GameObject root,
            GameObject holder,
            int propPrefabHash,
            int pieceLayer)
        {
            if (root == null)
            {
                return;
            }

            Bounds localBounds = new Bounds(new Vector3(0f, 0.45f, 0f), new Vector3(0.65f, 0.90f, 0.65f));
            bool hasRendererBounds = false;
            if (holder != null)
            {
                Renderer[] renderers = holder.GetComponentsInChildren<Renderer>(false);
                Matrix4x4 worldToRoot = root.transform.worldToLocalMatrix;
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer r = renderers[i];
                    if (r == null || !r.enabled || r is ParticleSystemRenderer)
                    {
                        continue;
                    }

                    Bounds wb = r.bounds;
                    if (wb.size.sqrMagnitude <= 1e-5f)
                    {
                        continue;
                    }

                    Vector3 localCenter = worldToRoot.MultiplyPoint3x4(wb.center);
                    Bounds lb = new Bounds(localCenter, wb.size);
                    if (!hasRendererBounds)
                    {
                        localBounds = lb;
                        hasRendererBounds = true;
                    }
                    else
                    {
                        localBounds.Encapsulate(lb);
                    }
                }
            }

            BoxCollider hoverCol = root.AddComponent<BoxCollider>();
            hoverCol.isTrigger = false;
            hoverCol.center = localBounds.center;
            hoverCol.size = new Vector3(
                Mathf.Clamp(localBounds.size.x, 0.45f, 2.6f),
                Mathf.Clamp(localBounds.size.y, 0.45f, 2.6f),
                Mathf.Clamp(localBounds.size.z, 0.45f, 2.6f));
            root.layer = pieceLayer;

            SpoofedPropHoverable hoverable = root.AddComponent<SpoofedPropHoverable>();
            hoverable.StaticSpoofText = PropSampler.ResolveLocalizedPropNameForHash(propPrefabHash);
        }

        private static void PickCuratedPropForTierFilter(
            PropTierFilter tierFilter,
            int excludePrefabHash,
            out int prefabHash,
            out string displayName,
            out PropSizeTier tier)
        {
            var preferred = new List<(int hash, string name, PropSizeTier tier)>(32);
            var fallback = new List<(int hash, string name, PropSizeTier tier)>(32);

            bool wildernessOnly = PropHuntState.IsInMatch &&
                                  GroundedArenaLocator.IsWildernessOpenWorldArenaName(PropHuntState.ActiveArenaName);
            bool indoorHall = PropHuntState.IsInMatch &&
                              GroundedArenaLocator.IsIndoorHallArenaName(PropHuntState.ActiveArenaName);

            IReadOnlyCollection<PropWhitelistEntry> whitelistEntries = PropWhitelist.Entries;
            if (whitelistEntries != null && whitelistEntries.Count > 0)
            {
                foreach (PropWhitelistEntry entry in whitelistEntries)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.PrefabName))
                    {
                        continue;
                    }

                    if (wildernessOnly && !GroundedArenaLocator.IsWildernessNaturalPropName(entry.PrefabName))
                    {
                        continue;
                    }

                    if (indoorHall && GroundedArenaLocator.IsOutdoorNaturePropName(entry.PrefabName))
                    {
                        continue;
                    }

                    int hash = entry.PrefabHash != 0 ? entry.PrefabHash : entry.PrefabName.GetStableHashCode();
                    bool tierOk = MatchesTierFilter(entry.Tier, tierFilter);
                    bool prefabLoaded = ZNetScene.instance == null || ZNetScene.instance.GetPrefab(hash) != null;

                    if (tierOk && prefabLoaded)
                    {
                        preferred.Add((hash, entry.PrefabName, entry.Tier));
                    }
                    else if (prefabLoaded)
                    {
                        fallback.Add((hash, entry.PrefabName, entry.Tier));
                    }
                }
            }

            if (preferred.Count == 0 && fallback.Count == 0 && PropCatalog.DefaultProps != null)
            {
                foreach (var spec in PropCatalog.DefaultProps)
                {
                    if (string.IsNullOrEmpty(spec.PrefabName))
                    {
                        continue;
                    }

                    if (wildernessOnly && !GroundedArenaLocator.IsWildernessNaturalPropName(spec.PrefabName))
                    {
                        continue;
                    }

                    if (indoorHall && GroundedArenaLocator.IsOutdoorNaturePropName(spec.PrefabName))
                    {
                        continue;
                    }

                    int hash = spec.PrefabName.GetStableHashCode();
                    bool tierOk = MatchesTierFilter(spec.Tier, tierFilter);
                    bool prefabLoaded = ZNetScene.instance == null || ZNetScene.instance.GetPrefab(hash) != null;
                    string label = spec.PrefabName;

                    if (tierOk && prefabLoaded)
                    {
                        preferred.Add((hash, label, spec.Tier));
                    }
                    else if (prefabLoaded)
                    {
                        fallback.Add((hash, label, spec.Tier));
                    }
                }
            }

            List<(int hash, string name, PropSizeTier tier)> pool = preferred.Count > 0 ? preferred : fallback;
            if (pool.Count == 0)
            {
                if (wildernessOnly)
                {
                    prefabHash = "Rock_3".GetStableHashCode();
                    displayName = "Rock_3";
                    tier = PropSizeTier.Small;
                    return;
                }

                prefabHash = "piece_chest_wood".GetStableHashCode();
                displayName = "Wood Chest";
                tier = PropSizeTier.Medium;
                return;
            }

            int pickedIdx = BotRng.Next(0, pool.Count);
            if (pool.Count > 1 && excludePrefabHash != 0 && pool[pickedIdx].hash == excludePrefabHash)
            {
                pickedIdx = (pickedIdx + 1) % pool.Count;
            }

            prefabHash = pool[pickedIdx].hash;
            displayName = pool[pickedIdx].name;
            tier = pool[pickedIdx].tier;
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
                default:
                    return true;
            }
        }

        private static float GetHiderBotMaxHpForTier(PropSizeTier tier)
        {
            switch (tier)
            {
                case PropSizeTier.Small:
                    return Mathf.Max(1f, PropHuntConfig.EffectiveSmallPropHp);
                case PropSizeTier.Large:
                    return Mathf.Max(1f, PropHuntConfig.EffectiveLargePropHp);
                default:
                    return Mathf.Max(1f, PropHuntConfig.EffectiveMediumPropHp);
            }
        }

        private static float NextHiderBotTauntDelay()
        {
            return HiderBotTauntMinSec + (float)BotRng.NextDouble() * (HiderBotTauntMaxSec - HiderBotTauntMinSec);
        }
    }
}
