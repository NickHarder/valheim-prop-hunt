using System;
using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Disguise;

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
            public Vector3 TauntInvestigatePos;
            public float TauntInvestigateUntil;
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
            public Vector3 TargetWaypoint;
            public bool HasSettled;
            public bool IsFleeing;
            public float TauntCooldown;
            public float SmokeFleeCooldown;
            public float SlowUntilTime;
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
            public float StridePhase;
            public float StunWobblePhase;
            public bool IsSlowed;
            public bool IsStunned;
        }

        private sealed class ClientHiderBotVisual
        {
            public int BotId;
            public int PropPrefabHash;
            public GameObject Root;
            public Transform PropHolder;
            public Vector3 TargetPos;
            public float TargetYaw;
            public float HopPhase;
        }

        private const float BaseSeekerSpeed = 5.8f;
        private const float InvestigateRadius = 9.0f;
        private const float MeleeRange = 2.6f;
        private const float MeleeRangeSq = MeleeRange * MeleeRange;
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
        private static readonly List<BotDecoyInfo> TrackedDecoys = new List<BotDecoyInfo>(16);
        private static readonly Dictionary<int, ClientBotVisual> ClientVisuals = new Dictionary<int, ClientBotVisual>();
        private static readonly Dictionary<int, ClientHiderBotVisual> ClientHiderVisuals = new Dictionary<int, ClientHiderBotVisual>();
        private static readonly HashSet<int> ScratchSeenBotIds = new HashSet<int>();
        private static readonly List<int> ScratchRemoveBotIds = new List<int>(8);
        private static readonly System.Random BotRng = new System.Random();

        private static PropTierFilter _activeHiderTierFilter = PropTierFilter.All;
        private static Vector3 _lastHiderArenaCenter;
        private static float _lastHiderArenaRadius = 24f;

        private static Material _matCloakNormal;
        private static Material _matCloakSlowed;
        private static Material _matArmor;
        private static Material _matSkin;
        private static Material _matBlade;
        private static Material _matHorn;
        private static Material _matVisor;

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

        public static bool HasAliveHiderBots => AliveHiderBotCount > 0;

        public static Action<List<BotTargetInfo>> OnPopulateBotTargets;
        public static Action<BotSeekerAgent, BotTargetInfo> OnBotMeleeHitHider;
        public static Action<BotSeekerAgent, BotDecoyInfo> OnBotMeleeHitDecoy;
        public static Action<Vector3, int, float> OnHiderBotTaunt;
        public static Action<Vector3> OnHiderBotSmokePuff;
        public static Action<int, float, bool> OnClientUtilityHitHiderBot;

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
                    TauntInvestigateUntil = 0f
                };

                ServerBots.Add(agent);
            }
        }

        public static void ClearBotsServer()
        {
            ServerBots.Clear();
            TrackedDecoys.Clear();
            IsSoloBotMatch = false;
            _practiceFleeTimer = 0f;
            _practiceProximityCooldown = 0f;
        }

        public static void ClearHiderBotsServer()
        {
            ServerHiderBots.Clear();
            _activeHiderTierFilter = PropTierFilter.All;
            _lastHiderArenaCenter = Vector3.zero;
            _lastHiderArenaRadius = 24f;
        }

        public static void ClearAll()
        {
            ClearBotsServer();
            ClearHiderBotsServer();
            ClearClientBots();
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
                    SmokeFleeCooldown = 0f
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

            for (int i = 0; i < ServerHiderBots.Count; i++)
            {
                BotHiderAgent bot = ServerHiderBots[i];
                if (!bot.Alive)
                {
                    continue;
                }

                bot.SmokeFleeCooldown = Mathf.Max(0f, bot.SmokeFleeCooldown - dt);

                if (isPreHide)
                {
                    if (!bot.HasSettled)
                    {
                        AdvanceHiderBotTowardWaypoint(bot, arenaCenter, safeRadius, scurrySpeed, dt);
                    }

                    continue;
                }

                if (!isActiveHunt)
                {
                    continue;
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

                if (bot.IsFleeing || !bot.HasSettled)
                {
                    float speed = bot.IsFleeing ? fleeSpeed : scurrySpeed;
                    if (now < bot.SlowUntilTime)
                    {
                        speed *= 0.55f;
                    }

                    AdvanceHiderBotTowardWaypoint(bot, arenaCenter, safeRadius, speed, dt);
                }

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
            bot.Health -= damage;

            if (bot.Health <= 0f)
            {
                bot.Health = 0f;
                bot.Alive = false;
                eliminated = true;
                OnHiderBotSmokePuff?.Invoke(bot.Position);
                return true;
            }

            if (bot.SmokeFleeCooldown <= 0f)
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
            if (ServerBots.Count == 0)
            {
                return;
            }

            float until = Time.unscaledTime + TauntInvestigateDurationSec;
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

                    pos = zdo.GetPosition();
                    return true;
                }

                pos = info.Position;
                return true;
            }

            return false;
        }

        public static void TickBotsServer(float dt, Vector3 arenaCenter, float arenaRadius)
        {
            if (ServerBots.Count == 0 || dt <= 0f)
            {
                return;
            }

            ScratchTargets.Clear();
            OnPopulateBotTargets?.Invoke(ScratchTargets);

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
            float visionRange = balance != null ? balance.BotSeekerVisionRange : InvestigateRadius;
            float visionRangeSq = visionRange * visionRange;
            float swingCooldownSec = balance != null ? balance.BotSeekerSwingCooldownSec : MeleeCooldownSec;

            float safeRadius = Mathf.Max(8f, arenaRadius);
            float now = Time.unscaledTime;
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

                bool hasHiderTarget = false;
                BotTargetInfo closestHider = default;
                float bestHiderDistSq = visionRangeSq;

                for (int t = 0; t < ScratchTargets.Count; t++)
                {
                    float dSq = HorizontalDistSq(bot.Position, ScratchTargets[t].Position);
                    if (dSq <= bestHiderDistSq)
                    {
                        bestHiderDistSq = dSq;
                        closestHider = ScratchTargets[t];
                        hasHiderTarget = true;
                    }
                }

                bool hasDecoyTarget = false;
                int closestDecoyIndex = -1;
                float bestDecoyDistSq = visionRangeSq;

                for (int d = 0; d < TrackedDecoys.Count; d++)
                {
                    float dSq = HorizontalDistSq(bot.Position, TrackedDecoys[d].Position);
                    if (dSq <= bestDecoyDistSq)
                    {
                        bestDecoyDistSq = dSq;
                        closestDecoyIndex = d;
                        hasDecoyTarget = true;
                    }
                }

                Vector3 moveGoal;
                if (hasHiderTarget && (!hasDecoyTarget || bestHiderDistSq <= bestDecoyDistSq))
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
                    if (bot.WaypointTimer <= 0f || HorizontalDistSq(bot.Position, bot.TargetWaypoint) <= 1.6f)
                    {
                        bot.TargetWaypoint = PickRandomWaypoint(arenaCenter, safeRadius);
                        bot.WaypointTimer = WaypointRefreshSec + (float)BotRng.NextDouble() * 2.5f;
                    }

                    moveGoal = bot.TargetWaypoint;
                }

                // Steer & advance horizontally
                Vector3 delta = moveGoal - bot.Position;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist > 0.15f)
                {
                    Vector3 dir = delta / dist;
                    float desiredYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                    bot.Yaw = Mathf.MoveTowardsAngle(bot.Yaw, desiredYaw, 320f * dt);

                    float step = Mathf.Min(dist, effectiveSpeed * dt);
                    Vector3 nextPos = bot.Position + dir * step;

                    // Keep within sky arena perimeter
                    Vector3 fromCenter = nextPos - arenaCenter;
                    fromCenter.y = 0f;
                    float maxDist = safeRadius * 0.88f;
                    if (fromCenter.sqrMagnitude > maxDist * maxDist)
                    {
                        fromCenter = fromCenter.normalized * maxDist;
                        nextPos = new Vector3(arenaCenter.x + fromCenter.x, nextPos.y, arenaCenter.z + fromCenter.z);
                    }

                    bot.Position = SnapToArenaFloor(nextPos, arenaCenter.y);
                }

                // Execute periodic melee swing against nearby Hider or Decoy
                if (bot.AttackCooldown <= 0f)
                {
                    if (hasHiderTarget && HorizontalDistSq(bot.Position, closestHider.Position) <= MeleeRangeSq &&
                        Mathf.Abs(bot.Position.y - closestHider.Position.y) <= 2.8f)
                    {
                        bot.AttackCooldown = swingCooldownSec;
                        bot.SwingAnimTimer = SwingAnimDurationSec;
                        OnBotMeleeHitHider?.Invoke(bot, closestHider);
                    }
                    else if (hasDecoyTarget && closestDecoyIndex >= 0 && closestDecoyIndex < TrackedDecoys.Count &&
                             HorizontalDistSq(bot.Position, TrackedDecoys[closestDecoyIndex].Position) <= MeleeRangeSq)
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
                Vector3 nextHiderPos = Vector3.Lerp(prevHiderPos, hvis.TargetPos, lerpFactor);
                hvis.Root.transform.position = nextHiderPos;
                float currentHiderYaw = hvis.Root.transform.eulerAngles.y;
                float nextHiderYaw = Mathf.LerpAngle(currentHiderYaw, hvis.TargetYaw, lerpFactor);
                hvis.Root.transform.rotation = Quaternion.Euler(0f, nextHiderYaw, 0f);

                if (hvis.PropHolder != null)
                {
                    float hiderHorizSpeed = new Vector3(nextHiderPos.x - prevHiderPos.x, 0f, nextHiderPos.z - prevHiderPos.z).magnitude / Mathf.Max(0.001f, dt);
                    if (hiderHorizSpeed > 0.30f)
                    {
                        hvis.HopPhase += dt * Mathf.Clamp(hiderHorizSpeed * 2.6f, 6f, 16f);
                        float hopY = Mathf.Abs(Mathf.Sin(hvis.HopPhase)) * 0.08f;
                        float tiltZ = Mathf.Sin(hvis.HopPhase) * 6.5f;
                        hvis.PropHolder.localPosition = new Vector3(0f, hopY, 0f);
                        hvis.PropHolder.localRotation = Quaternion.Euler(0f, 0f, tiltZ);
                    }
                    else
                    {
                        hvis.HopPhase = 0f;
                        hvis.PropHolder.localPosition = Vector3.zero;
                        hvis.PropHolder.localRotation = Quaternion.identity;
                    }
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

                pkg.Write(bot.BotId);
                pkg.Write(bot.PropPrefabHash);
                pkg.Write(bot.Position);
                pkg.Write(bot.Yaw);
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

                ScratchSeenBotIds.Add(botId);
                if (!ClientHiderVisuals.TryGetValue(botId, out ClientHiderBotVisual vis) ||
                    vis == null ||
                    vis.Root == null ||
                    vis.PropPrefabHash != propPrefabHash)
                {
                    if (vis != null && vis.Root != null)
                    {
                        UnityEngine.Object.Destroy(vis.Root);
                    }

                    vis = CreateClientHiderBotVisual(botId, propPrefabHash, pos, yaw);
                    ClientHiderVisuals[botId] = vis;
                }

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

        private static Vector3 PickRandomWaypoint(Vector3 arenaCenter, float arenaRadius)
        {
            float angle = (float)(BotRng.NextDouble() * Math.PI * 2.0);
            float dist = (float)(Math.Sqrt(BotRng.NextDouble()) * arenaRadius * 0.72);
            Vector3 candidate = new Vector3(
                arenaCenter.x + Mathf.Cos(angle) * dist,
                arenaCenter.y,
                arenaCenter.z + Mathf.Sin(angle) * dist);
            return SnapToArenaFloor(candidate, arenaCenter.y);
        }

        private static Vector3 SnapToArenaFloor(Vector3 pos, float fallbackY)
        {
            int floorMask = ~((1 << 9) | (1 << 26));
            if (Physics.Raycast(pos + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 6.0f, floorMask))
            {
                if (hit.point.y >= fallbackY - 2.5f)
                {
                    return new Vector3(pos.x, hit.point.y, pos.z);
                }
            }

            return new Vector3(pos.x, Mathf.Max(fallbackY, pos.y), pos.z);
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
            _matCloakNormal = CreateMaterial(shader, new Color(0.76f, 0.14f, 0.14f, 1f));
            _matCloakSlowed = CreateMaterial(shader, new Color(0.28f, 0.62f, 0.88f, 1f));
            _matArmor = CreateMaterial(shader, new Color(0.32f, 0.34f, 0.38f, 1f));
            _matSkin = CreateMaterial(shader, new Color(0.84f, 0.68f, 0.54f, 1f));
            _matBlade = CreateMaterial(shader, new Color(0.82f, 0.86f, 0.90f, 1f));
            _matHorn = CreateMaterial(shader, new Color(0.92f, 0.88f, 0.76f, 1f));
            _matVisor = CreateMaterial(shader, new Color(1.0f, 0.82f, 0.25f, 1f));
        }

        public static void DestroyMaterials()
        {
            DestroyMaterial(ref _matCloakNormal);
            DestroyMaterial(ref _matCloakSlowed);
            DestroyMaterial(ref _matArmor);
            DestroyMaterial(ref _matSkin);
            DestroyMaterial(ref _matBlade);
            DestroyMaterial(ref _matHorn);
            DestroyMaterial(ref _matVisor);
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
            EnsureMaterials();

            var root = new GameObject($"PH_BotSeeker_{botId}");
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            var bodyPivot = new GameObject("BodyPivot");
            bodyPivot.transform.SetParent(root.transform, false);
            bodyPivot.transform.localPosition = Vector3.zero;
            bodyPivot.transform.localRotation = Quaternion.identity;

            // Torso & red seeker cloak
            GameObject torso = CreateVisualPart(PrimitiveType.Cube, "Torso", bodyPivot.transform, new Vector3(0f, 1.05f, 0f), new Vector3(0.56f, 0.72f, 0.34f), _matArmor);
            _ = torso;
            GameObject cloak = CreateVisualPart(PrimitiveType.Cube, "SeekerCloak", bodyPivot.transform, new Vector3(0f, 0.98f, -0.20f), new Vector3(0.62f, 0.95f, 0.08f), _matCloakNormal);
            Renderer cloakRenderer = cloak.GetComponent<Renderer>();

            // Head, Viking helmet, visor & horns
            CreateVisualPart(PrimitiveType.Sphere, "Head", bodyPivot.transform, new Vector3(0f, 1.60f, 0f), new Vector3(0.36f, 0.36f, 0.36f), _matSkin);
            CreateVisualPart(PrimitiveType.Sphere, "Helmet", bodyPivot.transform, new Vector3(0f, 1.68f, 0f), new Vector3(0.42f, 0.28f, 0.42f), _matArmor);
            CreateVisualPart(PrimitiveType.Cube, "Visor", bodyPivot.transform, new Vector3(0f, 1.60f, 0.16f), new Vector3(0.24f, 0.07f, 0.06f), _matVisor);

            GameObject leftHorn = CreateVisualPart(PrimitiveType.Cylinder, "LeftHorn", bodyPivot.transform, new Vector3(-0.24f, 1.78f, 0f), new Vector3(0.06f, 0.16f, 0.06f), _matHorn);
            leftHorn.transform.localRotation = Quaternion.Euler(0f, 0f, 38f);
            GameObject rightHorn = CreateVisualPart(PrimitiveType.Cylinder, "RightHorn", bodyPivot.transform, new Vector3(0.24f, 1.78f, 0f), new Vector3(0.06f, 0.16f, 0.06f), _matHorn);
            rightHorn.transform.localRotation = Quaternion.Euler(0f, 0f, -38f);

            // Animated Legs
            var leftLegPivot = new GameObject("LeftLegPivot");
            leftLegPivot.transform.SetParent(bodyPivot.transform, false);
            leftLegPivot.transform.localPosition = new Vector3(-0.15f, 0.68f, 0f);
            CreateVisualPart(PrimitiveType.Capsule, "LeftLeg", leftLegPivot.transform, new Vector3(0f, -0.34f, 0f), new Vector3(0.18f, 0.34f, 0.18f), _matArmor);

            var rightLegPivot = new GameObject("RightLegPivot");
            rightLegPivot.transform.SetParent(bodyPivot.transform, false);
            rightLegPivot.transform.localPosition = new Vector3(0.15f, 0.68f, 0f);
            CreateVisualPart(PrimitiveType.Capsule, "RightLeg", rightLegPivot.transform, new Vector3(0f, -0.34f, 0f), new Vector3(0.18f, 0.34f, 0.18f), _matArmor);

            // Animated Left Arm (counter-swing pivot)
            var leftArmPivot = new GameObject("LeftArmPivot");
            leftArmPivot.transform.SetParent(bodyPivot.transform, false);
            leftArmPivot.transform.localPosition = new Vector3(-0.36f, 1.32f, 0f);
            CreateVisualPart(PrimitiveType.Capsule, "LeftArm", leftArmPivot.transform, new Vector3(0f, -0.27f, 0f), new Vector3(0.15f, 0.32f, 0.15f), _matArmor);

            // Swinging Right Sword Arm
            var swordArmPivot = new GameObject("SwordArmPivot");
            swordArmPivot.transform.SetParent(bodyPivot.transform, false);
            swordArmPivot.transform.localPosition = new Vector3(0.36f, 1.32f, 0f);
            CreateVisualPart(PrimitiveType.Capsule, "RightArm", swordArmPivot.transform, new Vector3(0f, -0.26f, 0.06f), new Vector3(0.15f, 0.28f, 0.15f), _matArmor);
            CreateVisualPart(PrimitiveType.Cube, "SwordHilt", swordArmPivot.transform, new Vector3(0f, -0.46f, 0.22f), new Vector3(0.22f, 0.06f, 0.06f), _matArmor);
            CreateVisualPart(PrimitiveType.Cube, "SwordBlade", swordArmPivot.transform, new Vector3(0f, -0.46f, 0.72f), new Vector3(0.06f, 0.10f, 0.92f), _matBlade);

            return new ClientBotVisual
            {
                BotId = botId,
                Root = root,
                BodyPivot = bodyPivot.transform,
                LeftArmPivot = leftArmPivot.transform,
                SwordArmPivot = swordArmPivot.transform,
                LeftLegPivot = leftLegPivot.transform,
                RightLegPivot = rightLegPivot.transform,
                CloakRenderer = cloakRenderer,
                TargetPos = pos,
                TargetYaw = yaw,
                SwingTimer = 0f,
                StridePhase = 0f,
                StunWobblePhase = 0f,
                IsSlowed = false,
                IsStunned = false
            };
        }

        private static GameObject CreateVisualPart(
            PrimitiveType primitive,
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material material)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                UnityEngine.Object.Destroy(col);
            }

            Renderer rend = go.GetComponent<Renderer>();
            if (rend != null && material != null)
            {
                rend.sharedMaterial = material;
            }

            return go;
        }

        private static ClientHiderBotVisual CreateClientHiderBotVisual(int botId, int propPrefabHash, Vector3 pos, float yaw)
        {
            var root = new GameObject($"PH_BotHider_{botId}");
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
                EnsureMaterials();
                CreateVisualPart(PrimitiveType.Cube, "FallbackPropCrate", holder.transform, new Vector3(0f, 0.45f, 0f), new Vector3(0.8f, 0.9f, 0.8f), _matArmor);
            }

            holder.SetActive(true);

            return new ClientHiderBotVisual
            {
                BotId = botId,
                PropPrefabHash = propPrefabHash,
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
                return;
            }

            Vector3 dir = delta / dist;
            float desiredYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            bot.Yaw = Mathf.MoveTowardsAngle(bot.Yaw, desiredYaw, 360f * dt);

            float step = Mathf.Min(dist, speed * dt);
            Vector3 nextPos = bot.Position + dir * step;

            Vector3 fromCenter = nextPos - arenaCenter;
            fromCenter.y = 0f;
            float maxDist = safeRadius * 0.88f;
            if (fromCenter.sqrMagnitude > maxDist * maxDist)
            {
                fromCenter = fromCenter.normalized * maxDist;
                nextPos = new Vector3(arenaCenter.x + fromCenter.x, nextPos.y, arenaCenter.z + fromCenter.z);
            }

            bot.Position = SnapToArenaFloor(nextPos, arenaCenter.y);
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

            Vector3 bestCandidate = arenaCenter;
            float bestScore = float.MinValue;

            for (int attempt = 0; attempt < 8; attempt++)
            {
                float angle = (float)(BotRng.NextDouble() * Math.PI * 2.0);
                float radiusFactor = minFactor + (float)BotRng.NextDouble() * (maxFactor - minFactor);
                float dist = effectiveMaxRadius * radiusFactor;
                Vector3 candidate = new Vector3(
                    arenaCenter.x + Mathf.Cos(angle) * dist,
                    arenaCenter.y,
                    arenaCenter.z + Mathf.Sin(angle) * dist);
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

        private static void PickCuratedPropForTierFilter(
            PropTierFilter tierFilter,
            int excludePrefabHash,
            out int prefabHash,
            out string displayName,
            out PropSizeTier tier)
        {
            var preferred = new List<(int hash, string name, PropSizeTier tier)>(32);
            var fallback = new List<(int hash, string name, PropSizeTier tier)>(32);

            IReadOnlyCollection<PropWhitelistEntry> whitelistEntries = PropWhitelist.Entries;
            if (whitelistEntries != null && whitelistEntries.Count > 0)
            {
                foreach (PropWhitelistEntry entry in whitelistEntries)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.PrefabName))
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
