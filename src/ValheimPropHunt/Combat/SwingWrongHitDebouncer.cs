using System;
using System.Collections.Generic;
#if !UNIT_TESTS
using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Audio;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;
#endif

namespace ValheimPropHunt.Combat
{
    /// <summary>
    /// Pure C# swing-ID debouncer ensuring a Seeker's whiff penalty applies at most once
    /// per swing ID, is waived whenever the cleave hits at least one real Hider,
    /// and ignores pure air swings unless penalizeAirSwings is enabled.
    /// </summary>
    public sealed class SwingDebounceTracker
    {
        private sealed class SwingRecord
        {
            public bool HitValidHider;
            public bool HitWrongProp;
        }

        private const int MaxTrackedSwings = 256;
        private readonly Dictionary<int, SwingRecord> _activeSwings = new Dictionary<int, SwingRecord>();
        private readonly LinkedList<int> _insertionOrder = new LinkedList<int>();
        private readonly Dictionary<int, LinkedListNode<int>> _orderNodes = new Dictionary<int, LinkedListNode<int>>();

        public int ActiveSwingCount => _activeSwings.Count;

        public void BeginSwing(int swingId)
        {
            if (_activeSwings.ContainsKey(swingId))
            {
                _activeSwings[swingId] = new SwingRecord();
                if (_orderNodes.TryGetValue(swingId, out LinkedListNode<int> existingNode))
                {
                    _insertionOrder.Remove(existingNode);
                    _insertionOrder.AddLast(existingNode);
                }
                return;
            }

            while (_activeSwings.Count >= MaxTrackedSwings && _insertionOrder.First != null)
            {
                int oldestId = _insertionOrder.First.Value;
                _insertionOrder.RemoveFirst();
                _orderNodes.Remove(oldestId);
                _activeSwings.Remove(oldestId);
            }

            _activeSwings[swingId] = new SwingRecord();
            LinkedListNode<int> node = _insertionOrder.AddLast(swingId);
            _orderNodes[swingId] = node;
        }

        public void RecordValidHiderHit(int swingId)
        {
            if (_activeSwings.TryGetValue(swingId, out SwingRecord record))
            {
                record.HitValidHider = true;
            }
        }

        public void RecordWrongPropHit(int swingId)
        {
            if (_activeSwings.TryGetValue(swingId, out SwingRecord record))
            {
                record.HitWrongProp = true;
            }
        }

        public bool HasValidHiderHit(int swingId)
        {
            return _activeSwings.TryGetValue(swingId, out SwingRecord record) && record.HitValidHider;
        }

        public float ResolveSwingPenalty(int swingId, float penaltyHp, bool penalizeAirSwings = false)
        {
            if (!_activeSwings.TryGetValue(swingId, out SwingRecord record))
            {
                return 0f;
            }

            _activeSwings.Remove(swingId);
            if (_orderNodes.TryGetValue(swingId, out LinkedListNode<int> node))
            {
                _insertionOrder.Remove(node);
                _orderNodes.Remove(swingId);
            }

            if (record.HitValidHider)
            {
                return 0f;
            }

            if (record.HitWrongProp || penalizeAirSwings)
            {
                return !float.IsNaN(penaltyHp) && !float.IsInfinity(penaltyHp) && penaltyHp > 0f ? penaltyHp : 0f;
            }

            return 0f;
        }

        public void Clear()
        {
            _activeSwings.Clear();
            _insertionOrder.Clear();
            _orderNodes.Clear();
        }
    }

#if !UNIT_TESTS
    /// <summary>
    /// Hooks Valheim melee/area swings and hit callbacks to apply debounced wrong-hit
    /// penalties to Seekers during ActiveHunt.
    /// </summary>
    [HarmonyPatch]
    public static class SwingWrongHitDebouncer
    {
        public static readonly SwingDebounceTracker Tracker = new SwingDebounceTracker();

        public static event Action<ZDOID, Vector3> OnDecoyPropHit;
        public static event Action<ZDOID, Vector3> OnHiderCloneDecoyHit;
        public static event Action<float> OnLocalWhiffPenaltyApplied;

        private static readonly int HashVfxSawDust = "vfx_SawDust".GetStableHashCode();
        private static readonly HashSet<ZDOID> s_hitDecoys = new HashSet<ZDOID>();
        private static int s_nextSwingId;
        private static int s_activeLocalSwingId;

        internal readonly struct SwingState
        {
            public readonly int SwingId;
            public readonly float ScaledWhiffPenaltyHp;
            public readonly float SwingDamage;
            public readonly float AttackRange;
            public readonly bool IsAreaAttack;

            public SwingState(
                int swingId,
                float scaledWhiffPenaltyHp,
                float swingDamage,
                float attackRange,
                bool isAreaAttack)
            {
                SwingId = swingId;
                ScaledWhiffPenaltyHp = scaledWhiffPenaltyHp;
                SwingDamage = swingDamage;
                AttackRange = attackRange;
                IsAreaAttack = isAreaAttack;
            }
        }

        internal static bool IsApplyingWhiffPenalty { get; private set; }

        internal static void RecordValidHiderHitForActiveSwing()
        {
            if (s_activeLocalSwingId != 0)
            {
                Tracker.RecordValidHiderHit(s_activeLocalSwingId);
            }
        }

        public static void Reset()
        {
            s_activeLocalSwingId = 0;
            s_hitDecoys.Clear();
            Tracker.Clear();
        }

        private static void ApplyWhiffSelfDamage(Player seeker, float penaltyHp, string customLabel = null)
        {
            if (seeker == null || penaltyHp <= 0f)
            {
                return;
            }

            float effectivePenalty = penaltyHp * ForcedPvpPatches.GetWhiffPenaltyMultiplier();
            if (effectivePenalty <= 0f)
            {
                return;
            }

            IsApplyingWhiffPenalty = true;
            try
            {
                DamageText.instance?.ShowText(HitData.DamageModifier.Normal, seeker.GetCenterPoint(), effectivePenalty, true);
                string message = string.IsNullOrEmpty(customLabel)
                    ? $"Wrong Prop! (-{effectivePenalty:0.#} HP)"
                    : $"{customLabel} (-{effectivePenalty:0.#} HP)";
                seeker.Message(
                    MessageHud.MessageType.TopLeft,
                    message,
                    0,
                    null,
                    false);

                float next = seeker.GetHealth() - effectivePenalty;
                if (next <= 0f)
                {
                    seeker.SetHealth(0f);
                    seeker.OnDeath();
                }
                else
                {
                    seeker.SetHealth(next);
                }

                OnLocalWhiffPenaltyApplied?.Invoke(effectivePenalty);
            }
            finally
            {
                IsApplyingWhiffPenalty = false;
            }
        }

        private static void BeginLocalSeekerSwing(Attack attack, bool isAreaAttack, out SwingState swingState)
        {
            swingState = default;
            if (attack == null || !PropHuntState.IsActiveHunt || s_activeLocalSwingId != 0)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null || attack.m_character != local)
            {
                return;
            }

            if (PropHuntState.GetRole(local) != PlayerRole.Seeker)
            {
                return;
            }

            ItemDrop.ItemData weapon = attack.m_weapon ?? local.GetCurrentWeapon();
            SeekerWeaponStats stats = SeekerLoadoutService.ResolveWeaponStats(local, weapon, out bool isUtility);
            if (isUtility ||
                ForcedPvpPatches.LastAttackWasUtility ||
                attack.m_attackType == Attack.AttackType.Projectile ||
                attack.m_attackType == Attack.AttackType.TriggerProjectile)
            {
                return;
            }

            bool isSecondary = local.m_currentAttackIsSecondary || ForcedPvpPatches.LastAttackWasSecondary;
            float baseClassWhiff = isSecondary ? stats.SecondaryWhiffPenaltyHp : stats.BaseWhiffPenaltyHp;
            float scaledWhiff = SeekerWeaponCatalog.ScaleWhiffPenalty(baseClassWhiff, PropHuntConfig.EffectiveWrongHitPenaltyHp);
            float classDamage = isSecondary ? stats.SecondaryDamage : stats.PrimaryDamage;
            float scaledDamage = SeekerWeaponCatalog.ScaleDamage(classDamage, PropHuntConfig.EffectiveSeekerMeleeDamage);
            float effectiveRange = Mathf.Max(
                attack.m_attackRange,
                stats.MinMeleeRange > 0f ? stats.MinMeleeRange : 2.25f);

            s_nextSwingId++;
            if (s_nextSwingId <= 0)
            {
                s_nextSwingId = 1;
            }

            s_activeLocalSwingId = s_nextSwingId;
            swingState = new SwingState(s_activeLocalSwingId, scaledWhiff, scaledDamage, effectiveRange, isAreaAttack);
            Tracker.BeginSwing(s_activeLocalSwingId);
        }

        private static Exception EndLocalSeekerSwing(SwingState swingState, Exception exception)
        {
            SwingState state = swingState;
            if (state.SwingId == 0)
            {
                return exception;
            }

            if (s_activeLocalSwingId == state.SwingId)
            {
                s_activeLocalSwingId = 0;
            }

            bool hitInnocentGuessWhoNpc = false;

            if (exception == null &&
                PropHuntState.IsActiveHunt &&
                !Tracker.HasValidHiderHit(state.SwingId))
            {
                Player local = Player.m_localPlayer;
                if (local != null &&
                    PropHuntState.GetRole(local) == PlayerRole.Seeker &&
                    PropHuntState.IsAlive(local))
                {
                    Vector3 hitCenter;
                    float hitRadius;
                    if (state.IsAreaAttack)
                    {
                        hitCenter = local.transform.position + Vector3.up * 0.5f;
                        hitRadius = Mathf.Max(2.4f, state.AttackRange);
                    }
                    else
                    {
                        Vector3 lookDir = local.GetLookDir();
                        if (lookDir.sqrMagnitude < 1e-4f)
                        {
                            lookDir = local.transform.forward;
                        }

                        lookDir.Normalize();
                        float reach = Mathf.Max(2.25f, state.AttackRange);
                        hitCenter = local.GetCenterPoint() + lookDir * (reach * 0.6f);
                        hitRadius = Mathf.Max(1.35f, reach * 0.55f);
                    }

                    if (ForcedPvpPatches.TryDamageAiHiderBotAt != null &&
                        ForcedPvpPatches.TryDamageAiHiderBotAt.Invoke(hitCenter, state.SwingDamage, hitRadius))
                    {
                        Tracker.RecordValidHiderHit(state.SwingId);
                        SpawnGuardedSawDustVfx(hitCenter);
                        TauntAudioManager.PlaySpatialTauntAt(hitCenter, 5, 1.25f);
                    }
                    else if (PropHuntState.CurrentMode == MatchMode.GuessWho &&
                             GuessWhoNpcController.TryFindClientNpcHitAt(hitCenter, hitRadius, out byte hitNpcId))
                    {
                        hitInnocentGuessWhoNpc = true;
                        Tracker.RecordWrongPropHit(state.SwingId);
                        SpawnGuardedSawDustVfx(hitCenter);
                        TauntAudioManager.PlaySpatialTauntAt(hitCenter, 4, 1.15f);
                        GuessWhoNpcController.NotifyLocalHitGuessWhoNpc(hitNpcId);
                    }
                }
            }

            float basePenaltyHp = state.ScaledWhiffPenaltyHp;
            if (hitInnocentGuessWhoNpc)
            {
                PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
                float innocentMult = balance != null ? balance.GuessWhoInnocentWhiffMultiplier : 1.5f;
                basePenaltyHp *= Mathf.Max(1f, innocentMult);
            }

            float penalty = Tracker.ResolveSwingPenalty(
                state.SwingId,
                basePenaltyHp,
                PropHuntConfig.EffectivePenalizeAirSwings);

            if (exception == null && penalty > 0f && PropHuntState.IsActiveHunt)
            {
                Player local = Player.m_localPlayer;
                if (local != null && PropHuntState.GetRole(local) == PlayerRole.Seeker && PropHuntState.IsAlive(local))
                {
                    ApplyWhiffSelfDamage(local, penalty, hitInnocentGuessWhoNpc ? "INNOCENT VILLAGER!" : null);
                }
            }

            return exception;
        }

        private static void RecordPropContactIfActiveSwing(HitData hit)
        {
            if (s_activeLocalSwingId == 0 || hit == null)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local != null && hit.GetAttacker() == local)
            {
                Tracker.RecordWrongPropHit(s_activeLocalSwingId);
            }
        }

        private static bool HandlePropDamageHook(Component target, HitData hit)
        {
            if (!PropHuntState.IsActiveHunt)
            {
                return true;
            }

            ZNetView nv = target != null ? target.GetComponentInParent<ZNetView>() : null;
            ZDO zdo = nv != null && nv.IsValid() ? nv.GetZDO() : null;
            int decoyTag = zdo != null ? zdo.GetInt(PropHuntState.HashDecoyTag, 0) : 0;

            if (zdo != null &&
                decoyTag == PropHuntState.DecoyTagPractice &&
                hit != null &&
                Player.m_localPlayer != null &&
                hit.GetAttacker() == Player.m_localPlayer)
            {
                if (s_activeLocalSwingId != 0)
                {
                    Tracker.RecordValidHiderHit(s_activeLocalSwingId);
                }

                if (s_hitDecoys.Add(zdo.m_uid))
                {
                    float heal = PropHuntConfig.EffectiveSeekerKillHealHp;
                    if (heal > 0f)
                    {
                        Player.m_localPlayer.SetHealth(Mathf.Min(
                            Player.m_localPlayer.GetMaxHealth(),
                            Player.m_localPlayer.GetHealth() + heal));
                    }

                    TauntAudioManager.PlaySpatialTauntAt(target.transform.position, 4, 1.05f);

                    Player.m_localPlayer.Message(
                        MessageHud.MessageType.TopLeft,
                        $"SMASHED DECOY! ({Mathf.Max(0, PropHuntState.DecoysRemaining - 1)} remaining, +{PropHuntConfig.EffectiveSeekerKillHealHp:0} HP)",
                        0,
                        null,
                        false);

                    OnDecoyPropHit?.Invoke(zdo.m_uid, target.transform.position);
                }

                return false;
            }

            if (zdo != null &&
                decoyTag == PropHuntState.DecoyTagHiderClone &&
                hit != null &&
                Player.m_localPlayer != null &&
                hit.GetAttacker() == Player.m_localPlayer)
            {
                if (s_activeLocalSwingId != 0)
                {
                    Tracker.RecordWrongPropHit(s_activeLocalSwingId);
                }

                if (s_hitDecoys.Add(zdo.m_uid))
                {
                    Vector3 hitPos = target.transform.position;
                    Player.m_localPlayer.Message(
                        MessageHud.MessageType.TopLeft,
                        "BAITED BY DECOY!",
                        0,
                        null,
                        false);

                    TauntAudioManager.PlaySpatialTauntAt(hitPos, 4, 1.15f);
                    SpawnGuardedSawDustVfx(hitPos);
                    OnHiderCloneDecoyHit?.Invoke(zdo.m_uid, hitPos);
                }

                return false;
            }

            RecordPropContactIfActiveSwing(hit);
            return true;
        }

        private static void SpawnGuardedSawDustVfx(Vector3 worldPos)
        {
            if (ZNetScene.instance == null)
            {
                return;
            }

            GameObject vfxPrefab = ZNetScene.instance.GetPrefab(HashVfxSawDust);
            if (vfxPrefab == null)
            {
                return;
            }

            GameObject instance = null;
            ZNetView.m_forceDisableInit = true;
            try
            {
                instance = UnityEngine.Object.Instantiate(vfxPrefab, worldPos, Quaternion.identity);
            }
            finally
            {
                ZNetView.m_forceDisableInit = false;
            }

            if (instance != null)
            {
                UnityEngine.Object.Destroy(instance, 3.5f);
            }
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.DoMeleeAttack), new Type[0])]
        [HarmonyPrefix]
        private static void Attack_DoMeleeAttack_Prefix(Attack __instance, out SwingState __state)
        {
            BeginLocalSeekerSwing(__instance, false, out __state);
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.DoMeleeAttack), new Type[0])]
        [HarmonyFinalizer]
        private static Exception Attack_DoMeleeAttack_Finalizer(SwingState __state, Exception __exception)
        {
            return EndLocalSeekerSwing(__state, __exception);
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.DoAreaAttack), new Type[0])]
        [HarmonyPrefix]
        private static void Attack_DoAreaAttack_Prefix(Attack __instance, out SwingState __state)
        {
            BeginLocalSeekerSwing(__instance, true, out __state);
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.DoAreaAttack), new Type[0])]
        [HarmonyFinalizer]
        private static Exception Attack_DoAreaAttack_Finalizer(SwingState __state, Exception __exception)
        {
            return EndLocalSeekerSwing(__state, __exception);
        }

        [HarmonyPatch(typeof(Character), nameof(Character.Damage), new[] { typeof(HitData) })]
        [HarmonyPrefix]
        private static void Character_Damage_SwingTracker_Prefix(Character __instance, HitData hit)
        {
            if (s_activeLocalSwingId == 0 || IsApplyingWhiffPenalty || __instance == null || hit == null)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null || hit.GetAttacker() != local)
            {
                return;
            }

            if (__instance is Player victim &&
                PropHuntState.GetRole(victim) == PlayerRole.Hider &&
                (PropHuntState.IsAlive(victim) || PropHuntState.IsPlayerPetrified(victim)))
            {
                Tracker.RecordValidHiderHit(s_activeLocalSwingId);
            }
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Damage), new[] { typeof(HitData) })]
        [HarmonyPrefix]
        private static bool WearNTear_Damage_Prefix(WearNTear __instance, HitData hit) => HandlePropDamageHook(__instance, hit);

        [HarmonyPatch(typeof(Destructible), nameof(Destructible.Damage), new[] { typeof(HitData) })]
        [HarmonyPrefix]
        private static bool Destructible_Damage_Prefix(Destructible __instance, HitData hit) => HandlePropDamageHook(__instance, hit);

        [HarmonyPatch(typeof(TreeBase), nameof(TreeBase.Damage), new[] { typeof(HitData) })]
        [HarmonyPrefix]
        private static bool TreeBase_Damage_Prefix(TreeBase __instance, HitData hit) => HandlePropDamageHook(__instance, hit);

        [HarmonyPatch(typeof(TreeLog), nameof(TreeLog.Damage), new[] { typeof(HitData) })]
        [HarmonyPrefix]
        private static bool TreeLog_Damage_Prefix(TreeLog __instance, HitData hit) => HandlePropDamageHook(__instance, hit);

        [HarmonyPatch(typeof(MineRock), nameof(MineRock.Damage), new[] { typeof(HitData) })]
        [HarmonyPrefix]
        private static bool MineRock_Damage_Prefix(MineRock __instance, HitData hit) => HandlePropDamageHook(__instance, hit);

        [HarmonyPatch(typeof(MineRock5), nameof(MineRock5.Damage), new[] { typeof(HitData) })]
        [HarmonyPrefix]
        private static bool MineRock5_Damage_Prefix(MineRock5 __instance, HitData hit) => HandlePropDamageHook(__instance, hit);

        [HarmonyPatch(typeof(HitArea), nameof(HitArea.Damage), new[] { typeof(HitData) })]
        [HarmonyPrefix]
        private static bool HitArea_Damage_Prefix(HitArea __instance, HitData hit) => HandlePropDamageHook(__instance, hit);
    }
#endif
}
