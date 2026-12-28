using System;
using System.Collections.Generic;
#if !UNIT_TESTS
using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Audio;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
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

        private static readonly HashSet<ZDOID> s_hitDecoys = new HashSet<ZDOID>();
        private static int s_nextSwingId;
        private static int s_activeLocalSwingId;

        internal static bool IsApplyingWhiffPenalty { get; private set; }

        public static void Reset()
        {
            s_activeLocalSwingId = 0;
            s_hitDecoys.Clear();
            Tracker.Clear();
        }

        private static void ApplyWhiffSelfDamage(Player seeker, float penaltyHp)
        {
            if (seeker == null || penaltyHp <= 0f)
            {
                return;
            }

            IsApplyingWhiffPenalty = true;
            try
            {
                DamageText.instance?.ShowText(HitData.DamageModifier.Normal, seeker.GetCenterPoint(), penaltyHp, true);
                seeker.Message(
                    MessageHud.MessageType.TopLeft,
                    $"Wrong Prop! (-{penaltyHp:0} HP)",
                    0,
                    null,
                    false);

                float next = seeker.GetHealth() - penaltyHp;
                if (next <= 0f)
                {
                    seeker.SetHealth(0f);
                    seeker.OnDeath();
                }
                else
                {
                    seeker.SetHealth(next);
                }
            }
            finally
            {
                IsApplyingWhiffPenalty = false;
            }
        }

        private static void BeginLocalSeekerSwing(Attack attack, out int swingState)
        {
            swingState = 0;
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

            s_nextSwingId++;
            if (s_nextSwingId <= 0)
            {
                s_nextSwingId = 1;
            }

            s_activeLocalSwingId = s_nextSwingId;
            swingState = s_activeLocalSwingId;
            Tracker.BeginSwing(swingState);
        }

        private static Exception EndLocalSeekerSwing(int swingState, Exception exception)
        {
            if (swingState == 0)
            {
                return exception;
            }

            if (s_activeLocalSwingId == swingState)
            {
                s_activeLocalSwingId = 0;
            }

            float penalty = Tracker.ResolveSwingPenalty(
                swingState,
                PropHuntConfig.EffectiveWrongHitPenaltyHp,
                PropHuntConfig.EffectivePenalizeAirSwings);

            if (exception == null && penalty > 0f && PropHuntState.IsActiveHunt)
            {
                Player local = Player.m_localPlayer;
                if (local != null && PropHuntState.GetRole(local) == PlayerRole.Seeker && PropHuntState.IsAlive(local))
                {
                    ApplyWhiffSelfDamage(local, penalty);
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
            if (zdo != null &&
                zdo.GetInt(PropHuntState.HashDecoyTag, 0) == 1 &&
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

            RecordPropContactIfActiveSwing(hit);
            return true;
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.DoMeleeAttack), new Type[0])]
        [HarmonyPrefix]
        private static void Attack_DoMeleeAttack_Prefix(Attack __instance, out int __state)
        {
            BeginLocalSeekerSwing(__instance, out __state);
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.DoMeleeAttack), new Type[0])]
        [HarmonyFinalizer]
        private static Exception Attack_DoMeleeAttack_Finalizer(int __state, Exception __exception)
        {
            return EndLocalSeekerSwing(__state, __exception);
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.DoAreaAttack), new Type[0])]
        [HarmonyPrefix]
        private static void Attack_DoAreaAttack_Prefix(Attack __instance, out int __state)
        {
            BeginLocalSeekerSwing(__instance, out __state);
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.DoAreaAttack), new Type[0])]
        [HarmonyFinalizer]
        private static Exception Attack_DoAreaAttack_Finalizer(int __state, Exception __exception)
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
                PropHuntState.IsAlive(victim))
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
