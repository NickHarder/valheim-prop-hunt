using System;
using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;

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
            public Vector3 TauntInvestigatePos;
            public float TauntInvestigateUntil;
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
            public Transform SwordArmPivot;
            public Transform LeftLegPivot;
            public Transform RightLegPivot;
            public Renderer CloakRenderer;
            public Vector3 TargetPos;
            public float TargetYaw;
            public float SwingTimer;
            public float StridePhase;
            public bool IsSlowed;
        }

        private const float BaseSeekerSpeed = 5.8f;
        private const float InvestigateRadius = 9.0f;
        private const float InvestigateRadiusSq = InvestigateRadius * InvestigateRadius;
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

        public const float BotMeleeDamage = 35f;

        private static readonly string[] BotNames =
        {
            "Bjorn-Bot",
            "Freya-Bot",
            "Ulf-Bot",
            "Astrid-Bot"
        };

        private static readonly List<BotSeekerAgent> ServerBots = new List<BotSeekerAgent>(4);
        private static readonly List<BotTargetInfo> ScratchTargets = new List<BotTargetInfo>(16);
        private static readonly List<BotDecoyInfo> TrackedDecoys = new List<BotDecoyInfo>(16);
        private static readonly Dictionary<int, ClientBotVisual> ClientVisuals = new Dictionary<int, ClientBotVisual>();
        private static readonly List<int> ScratchRemoveBotIds = new List<int>(8);
        private static readonly System.Random BotRng = new System.Random();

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

        public static Action<List<BotTargetInfo>> OnPopulateBotTargets;
        public static Action<BotSeekerAgent, BotTargetInfo> OnBotMeleeHitHider;
        public static Action<BotSeekerAgent, BotDecoyInfo> OnBotMeleeHitDecoy;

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

        public static void ClearAll()
        {
            ClearBotsServer();
            ClearClientBots();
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

            float safeRadius = Mathf.Max(8f, arenaRadius);
            float now = Time.unscaledTime;
            float baseSpeed = BaseSeekerSpeed * Mathf.Max(0.5f, PropHuntConfig.EffectiveSeekerSpeedMultiplier);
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

                float effectiveSpeed = now < bot.SlowUntilTime
                    ? baseSpeed * BoobyTrapSlowMultiplier
                    : baseSpeed;

                bool hasHiderTarget = false;
                BotTargetInfo closestHider = default;
                float bestHiderDistSq = InvestigateRadiusSq;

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
                float bestDecoyDistSq = InvestigateRadiusSq;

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
                        bot.AttackCooldown = MeleeCooldownSec;
                        bot.SwingAnimTimer = SwingAnimDurationSec;
                        OnBotMeleeHitHider?.Invoke(bot, closestHider);
                    }
                    else if (hasDecoyTarget && closestDecoyIndex >= 0 && closestDecoyIndex < TrackedDecoys.Count &&
                             HorizontalDistSq(bot.Position, TrackedDecoys[closestDecoyIndex].Position) <= MeleeRangeSq)
                    {
                        BotDecoyInfo decoy = TrackedDecoys[closestDecoyIndex];
                        TrackedDecoys.RemoveAt(closestDecoyIndex);
                        bot.AttackCooldown = MeleeCooldownSec;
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

            var seenIds = new HashSet<int>();
            for (int i = 0; i < count; i++)
            {
                int botId = pkg.ReadInt();
                Vector3 pos = pkg.ReadVector3();
                float yaw = pkg.ReadSingle();
                bool isSwinging = pkg.ReadBool();
                bool isSlowed = pkg.GetPos() < pkg.Size() && pkg.ReadBool();

                seenIds.Add(botId);
                if (!ClientVisuals.TryGetValue(botId, out ClientBotVisual vis) || vis.Root == null)
                {
                    vis = CreateClientBotVisual(botId, pos, yaw);
                    ClientVisuals[botId] = vis;
                }

                vis.TargetPos = pos;
                vis.TargetYaw = yaw;
                vis.IsSlowed = isSlowed;
                if (isSwinging && vis.SwingTimer <= 0.05f)
                {
                    vis.SwingTimer = SwingAnimDurationSec;
                }
            }

            ScratchRemoveBotIds.Clear();
            foreach (KeyValuePair<int, ClientBotVisual> kvp in ClientVisuals)
            {
                if (!seenIds.Contains(kvp.Key))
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
        }

        public static void TickClientVisuals(float dt)
        {
            if (GUIManager.IsHeadless() || ClientVisuals.Count == 0 || dt <= 0f)
            {
                return;
            }

            float lerpFactor = Mathf.Clamp01(dt * 12f);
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
                if (horizSpeed > 0.25f)
                {
                    vis.StridePhase += dt * Mathf.Clamp(horizSpeed * 2.2f, 4f, 14f);
                }
                else
                {
                    vis.StridePhase = Mathf.Lerp(vis.StridePhase, 0f, dt * 6f);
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

            if (!SkyArenaManager.TryGetRandomDecoyPosition(out Vector3 candidatePos))
            {
                return;
            }

            if (hasSeekerPos && _practiceProximityCooldown <= 0f &&
                HorizontalDistSq(seekerPos, candidatePos) <= PracticeMimicProximityFleeRadiusSq)
            {
                proximityTrigger = true;
            }

            if (!periodicTrigger && !proximityTrigger)
            {
                return;
            }

            // Locate the loaded practice decoy ZDO near candidatePos without creating any new ZDOs
            ZDO targetZdo = null;
            ZNetView targetView = null;
            float bestDistSq = 1.5f * 1.5f;

            Dictionary<ZDO, ZNetView> instances = ZNetScene.instance.m_instances;
            if (instances != null)
            {
                foreach (KeyValuePair<ZDO, ZNetView> kvp in instances)
                {
                    ZDO zdo = kvp.Key;
                    if (zdo == null || !zdo.IsValid())
                    {
                        continue;
                    }

                    if (!PropWhitelist.IsWhitelisted(zdo.GetPrefab()))
                    {
                        continue;
                    }

                    float dSq = (zdo.GetPosition() - candidatePos).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        targetZdo = zdo;
                        targetView = kvp.Value;
                    }
                }
            }

            if (targetZdo == null)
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
            if (targetView != null)
            {
                targetView.transform.position = newPos;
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

            // Torso & red seeker cloak
            GameObject torso = CreateVisualPart(PrimitiveType.Cube, "Torso", root.transform, new Vector3(0f, 1.05f, 0f), new Vector3(0.56f, 0.72f, 0.34f), _matArmor);
            _ = torso;
            GameObject cloak = CreateVisualPart(PrimitiveType.Cube, "SeekerCloak", root.transform, new Vector3(0f, 0.98f, -0.20f), new Vector3(0.62f, 0.95f, 0.08f), _matCloakNormal);
            Renderer cloakRenderer = cloak.GetComponent<Renderer>();

            // Head, Viking helmet, visor & horns
            CreateVisualPart(PrimitiveType.Sphere, "Head", root.transform, new Vector3(0f, 1.60f, 0f), new Vector3(0.36f, 0.36f, 0.36f), _matSkin);
            CreateVisualPart(PrimitiveType.Sphere, "Helmet", root.transform, new Vector3(0f, 1.68f, 0f), new Vector3(0.42f, 0.28f, 0.42f), _matArmor);
            CreateVisualPart(PrimitiveType.Cube, "Visor", root.transform, new Vector3(0f, 1.60f, 0.16f), new Vector3(0.24f, 0.07f, 0.06f), _matVisor);

            GameObject leftHorn = CreateVisualPart(PrimitiveType.Cylinder, "LeftHorn", root.transform, new Vector3(-0.24f, 1.78f, 0f), new Vector3(0.06f, 0.16f, 0.06f), _matHorn);
            leftHorn.transform.localRotation = Quaternion.Euler(0f, 0f, 38f);
            GameObject rightHorn = CreateVisualPart(PrimitiveType.Cylinder, "RightHorn", root.transform, new Vector3(0.24f, 1.78f, 0f), new Vector3(0.06f, 0.16f, 0.06f), _matHorn);
            rightHorn.transform.localRotation = Quaternion.Euler(0f, 0f, -38f);

            // Animated Legs
            var leftLegPivot = new GameObject("LeftLegPivot");
            leftLegPivot.transform.SetParent(root.transform, false);
            leftLegPivot.transform.localPosition = new Vector3(-0.15f, 0.68f, 0f);
            CreateVisualPart(PrimitiveType.Capsule, "LeftLeg", leftLegPivot.transform, new Vector3(0f, -0.34f, 0f), new Vector3(0.18f, 0.34f, 0.18f), _matArmor);

            var rightLegPivot = new GameObject("RightLegPivot");
            rightLegPivot.transform.SetParent(root.transform, false);
            rightLegPivot.transform.localPosition = new Vector3(0.15f, 0.68f, 0f);
            CreateVisualPart(PrimitiveType.Capsule, "RightLeg", rightLegPivot.transform, new Vector3(0f, -0.34f, 0f), new Vector3(0.18f, 0.34f, 0.18f), _matArmor);

            // Left arm
            CreateVisualPart(PrimitiveType.Capsule, "LeftArm", root.transform, new Vector3(-0.36f, 1.05f, 0f), new Vector3(0.15f, 0.32f, 0.15f), _matArmor);

            // Swinging Right Sword Arm
            var swordArmPivot = new GameObject("SwordArmPivot");
            swordArmPivot.transform.SetParent(root.transform, false);
            swordArmPivot.transform.localPosition = new Vector3(0.36f, 1.32f, 0f);
            CreateVisualPart(PrimitiveType.Capsule, "RightArm", swordArmPivot.transform, new Vector3(0f, -0.26f, 0.06f), new Vector3(0.15f, 0.28f, 0.15f), _matArmor);
            CreateVisualPart(PrimitiveType.Cube, "SwordHilt", swordArmPivot.transform, new Vector3(0f, -0.46f, 0.22f), new Vector3(0.22f, 0.06f, 0.06f), _matArmor);
            CreateVisualPart(PrimitiveType.Cube, "SwordBlade", swordArmPivot.transform, new Vector3(0f, -0.46f, 0.72f), new Vector3(0.06f, 0.10f, 0.92f), _matBlade);

            return new ClientBotVisual
            {
                BotId = botId,
                Root = root,
                SwordArmPivot = swordArmPivot.transform,
                LeftLegPivot = leftLegPivot.transform,
                RightLegPivot = rightLegPivot.transform,
                CloakRenderer = cloakRenderer,
                TargetPos = pos,
                TargetYaw = yaw,
                SwingTimer = 0f,
                StridePhase = 0f,
                IsSlowed = false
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
    }
}
