using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Combat
{
    /// <summary>
    /// Protects survival worlds and player assets during active Prop Hunt matches:
    /// - Suppresses vanilla raids (<see cref="RandEventSystem"/>) on the server while a match is active.
    /// - Grants damage immunity to tamed survival pets (<see cref="Character.IsTamed()"/>) during active matches.
    /// - Protects untagged vanilla survival vehicles (<see cref="Vagon"/>, <see cref="Ship"/>) and <see cref="TombStone"/>
    ///   objects from damage, collision destruction, deconstruction, and accidental match looting.
    /// - Makes arena structures, props, and surrounding natural world foliage/builds indestructible within
    ///   activeArenaRadius + 15m (or any sky altitude) by blocking all 6 Valheim 1.0 world damage RPCs,
    ///   Pickable harvesting by participants, deconstruction, and hammer placement.
    /// </summary>
    [HarmonyPatch]
    public static class ArenaDamagePatches
    {
        private const float WorldProtectionBufferMeters = 15f;
        private static readonly int HashSeFreezing = "Freezing".GetStableHashCode();
        private static readonly int HashSeCold = "Cold".GetStableHashCode();

        /// <summary>
        /// Quietly clears Freezing and Cold status effects on a player during active Prop Hunt matches.
        /// </summary>
        public static void ClearFreezeAndColdQuietly(Player player)
        {
            if (player == null)
            {
                return;
            }

            SEMan seman = player.GetSEMan();
            if (seman == null)
            {
                return;
            }

            if (seman.HaveStatusEffect(HashSeFreezing))
            {
                seman.RemoveStatusEffect(HashSeFreezing, true);
            }

            if (seman.HaveStatusEffect(HashSeCold))
            {
                seman.RemoveStatusEffect(HashSeCold, true);
            }
        }

        private static bool ShouldBlockFreezeOrColdStatusEffect(SEMan seman, int nameHash)
        {
            if (!PropHuntState.IsMatchActive)
            {
                return false;
            }

            if (nameHash != HashSeFreezing && nameHash != HashSeCold)
            {
                return false;
            }

            if (seman != null && seman.m_character is Player player)
            {
                return PropHuntState.IsParticipant(player) || player == Player.m_localPlayer;
            }

            return false;
        }

        /// <summary>
        /// Clears any active vanilla random raid on match start (leaving forced boss events untouched)
        /// and resets the random event timer so vanilla raids never disrupt Open-World / Grounded matches.
        /// </summary>
        public static void SuppressActiveVanillaRaidServer()
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return;
            }

            RandEventSystem res = RandEventSystem.instance;
            if (res == null)
            {
                return;
            }

            if (res.m_randomEvent != null)
            {
                res.ResetRandomEvent();
            }

            if (res.m_activeEvent != null && res.m_forcedEvent == null)
            {
                res.SetActiveEvent(null, true);
            }

            res.m_eventTimer = 0f;
        }

        private static bool HasArenaOrDecoyTag(Component target)
        {
            if (target == null)
            {
                return false;
            }

            ZNetView nview = target.GetComponent<ZNetView>() ?? target.GetComponentInParent<ZNetView>();
            if (nview == null || !nview.IsValid())
            {
                return false;
            }

            ZDO zdo = nview.GetZDO();
            if (zdo == null)
            {
                return false;
            }

            return zdo.GetInt(PropHuntState.HashArenaTag, 0) != 0 ||
                   zdo.GetInt(PropHuntState.HashDecoyTag, 0) != 0;
        }

        private static bool IsProtectedTamedPet(Character character)
        {
            return PropHuntState.IsMatchActive &&
                   character != null &&
                   !(character is Player) &&
                   character.IsTamed();
        }

        private static bool IsProtectedSurvivalVehicleOrTombStone(Component target)
        {
            if (!PropHuntState.IsMatchActive || target == null)
            {
                return false;
            }

            if (HasArenaOrDecoyTag(target))
            {
                return false;
            }

            return target.GetComponentInParent<Vagon>() != null ||
                   target.GetComponentInParent<TombStone>() != null ||
                   target.GetComponentInParent<Ship>() != null;
        }

        private static bool ShouldBlockWorldDamage(Component target)
        {
            if (target == null)
            {
                return false;
            }

            if (SkyArenaManager.IsBuildingArena && HasArenaOrDecoyTag(target))
            {
                return true;
            }

            if (!PropHuntState.IsMatchActive)
            {
                return false;
            }

            if (IsProtectedSurvivalVehicleOrTombStone(target))
            {
                return true;
            }

            Vector3 pos = target.transform.position;
            if (pos.y >= PropHuntState.SkyArenaMinAltitudeY)
            {
                return true;
            }

            return SkyArenaManager.IsWithinActiveArena(pos, WorldProtectionBufferMeters);
        }

        // -----------------------------------------------------------------
        // Vanilla Raid Suppression (RandEventSystem)
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(RandEventSystem), nameof(RandEventSystem.UpdateRandomEvent), new[] { typeof(float) })]
        [HarmonyPrefix]
        private static bool RandEventSystem_UpdateRandomEvent_Prefix()
        {
            if (PropHuntState.IsMatchActive && ZNet.instance != null && ZNet.instance.IsServer())
            {
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(RandEventSystem), nameof(RandEventSystem.SetActiveEvent), new[] { typeof(RandomEvent), typeof(bool) })]
        [HarmonyPrefix]
        private static bool RandEventSystem_SetActiveEvent_Prefix(RandEventSystem __instance, RandomEvent ev, bool end)
        {
            if (!PropHuntState.IsMatchActive || ev == null)
            {
                return true;
            }

            if (__instance != null && __instance.m_activeEvent != null)
            {
                __instance.m_activeEvent.OnDeactivate(end);
                __instance.m_activeEvent = null;
            }

            return false;
        }

        // -----------------------------------------------------------------
        // Tamed Survival Pet & Survival Vehicle / TombStone Immunity
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(Character), nameof(Character.Damage), new[] { typeof(HitData) })]
        [HarmonyPrefix]
        private static bool Character_Damage_TamedPetProtection_Prefix(Character __instance)
        {
            return !IsProtectedTamedPet(__instance);
        }

        [HarmonyPatch(typeof(Character), nameof(Character.RPC_Damage), new[] { typeof(long), typeof(HitData) })]
        [HarmonyPrefix]
        private static bool Character_RPC_Damage_TamedPetProtection_Prefix(Character __instance)
        {
            return !IsProtectedTamedPet(__instance);
        }

        [HarmonyPatch(typeof(ImpactEffect), nameof(ImpactEffect.OnCollisionEnter), new[] { typeof(Collision) })]
        [HarmonyPrefix]
        private static bool ImpactEffect_OnCollisionEnter_Prefix(ImpactEffect __instance)
        {
            return !IsProtectedSurvivalVehicleOrTombStone(__instance);
        }

        [HarmonyPatch(typeof(TombStone), nameof(TombStone.Interact), new[] { typeof(Humanoid), typeof(bool), typeof(bool) })]
        [HarmonyPrefix]
#pragma warning disable Harmony003
        private static bool TombStone_Interact_Prefix(TombStone __instance, [HarmonyArgument(0)] Humanoid character, ref bool __result)
#pragma warning restore Harmony003
        {
            if (PropHuntState.IsMatchActive &&
                character is Player player &&
                PropHuntState.IsParticipant(player) &&
                !HasArenaOrDecoyTag(__instance))
            {
                __result = false;
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(Vagon), nameof(Vagon.Interact), new[] { typeof(Humanoid), typeof(bool), typeof(bool) })]
        [HarmonyPrefix]
#pragma warning disable Harmony003
        private static bool Vagon_Interact_Prefix(Vagon __instance, [HarmonyArgument(0)] Humanoid character, ref bool __result)
#pragma warning restore Harmony003
        {
            if (PropHuntState.IsMatchActive &&
                character is Player player &&
                PropHuntState.IsParticipant(player) &&
                !HasArenaOrDecoyTag(__instance))
            {
                __result = false;
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.RPC_Damage), new[] { typeof(long), typeof(HitData) })]
        [HarmonyPrefix]
        private static bool WearNTear_RPC_Damage_Prefix(WearNTear __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(Destructible), nameof(Destructible.RPC_Damage), new[] { typeof(long), typeof(HitData) })]
        [HarmonyPrefix]
        private static bool Destructible_RPC_Damage_Prefix(Destructible __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(TreeBase), nameof(TreeBase.RPC_Damage), new[] { typeof(long), typeof(HitData) })]
        [HarmonyPrefix]
        private static bool TreeBase_RPC_Damage_Prefix(TreeBase __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(TreeLog), nameof(TreeLog.RPC_Damage), new[] { typeof(long), typeof(HitData) })]
        [HarmonyPrefix]
        private static bool TreeLog_RPC_Damage_Prefix(TreeLog __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(MineRock5), nameof(MineRock5.RPC_Damage), new[] { typeof(long), typeof(HitData), typeof(int) })]
        [HarmonyPrefix]
        private static bool MineRock5_RPC_Damage_Prefix(MineRock5 __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(MineRock), nameof(MineRock.RPC_Hit), new[] { typeof(long), typeof(HitData), typeof(int) })]
        [HarmonyPrefix]
        private static bool MineRock_RPC_Hit_Prefix(MineRock __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Remove), new[] { typeof(bool) })]
        [HarmonyPrefix]
        private static bool WearNTear_Remove_Prefix(WearNTear __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.RPC_Remove), new[] { typeof(long), typeof(bool) })]
        [HarmonyPrefix]
        private static bool WearNTear_RPC_Remove_Prefix(WearNTear __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(Pickable), nameof(Pickable.Interact), new[] { typeof(Humanoid), typeof(bool), typeof(bool) })]
        [HarmonyPrefix]
#pragma warning disable Harmony003
        private static bool Pickable_Interact_Prefix(Pickable __instance, [HarmonyArgument(0)] Humanoid character, ref bool __result)
#pragma warning restore Harmony003
        {
            if (PropHuntState.IsInMatch &&
                character is Player player &&
                PropHuntState.IsParticipant(player) &&
                (__instance == null || ShouldBlockWorldDamage(__instance)))
            {
                __result = false;
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.UpdatePlacement), new[] { typeof(bool), typeof(float) })]
        [HarmonyPrefix]
        private static bool Player_UpdatePlacement_Prefix(Player __instance)
        {
            if (__instance != null && PropHuntState.IsParticipant(__instance))
            {
                if (__instance.m_placementGhost != null)
                {
                    UnityEngine.Object.Destroy(__instance.m_placementGhost);
                    __instance.m_placementGhost = null;
                }

                return false;
            }

            return true;
        }

        // -----------------------------------------------------------------
        // Freeze & Cold Immunity During Active Prop Hunt Matches
        // -----------------------------------------------------------------

        [HarmonyPatch(
            typeof(SEMan),
            nameof(SEMan.AddStatusEffect),
            new[] { typeof(int), typeof(bool), typeof(int), typeof(float), typeof(short) })]
        [HarmonyPrefix]
        private static bool SEMan_AddStatusEffect_Hash_Prefix(
            SEMan __instance,
            int nameHash,
            ref StatusEffect __result)
        {
            if (ShouldBlockFreezeOrColdStatusEffect(__instance, nameHash))
            {
                __result = null;
                return false;
            }

            return true;
        }

        [HarmonyPatch(
            typeof(SEMan),
            nameof(SEMan.AddStatusEffect),
            new[] { typeof(StatusEffect), typeof(bool), typeof(int), typeof(float), typeof(short) })]
        [HarmonyPrefix]
        private static bool SEMan_AddStatusEffect_Object_Prefix(
            SEMan __instance,
            StatusEffect statusEffect,
            ref StatusEffect __result)
        {
            if (statusEffect != null && ShouldBlockFreezeOrColdStatusEffect(__instance, statusEffect.NameHash()))
            {
                __result = null;
                return false;
            }

            return true;
        }
        // -----------------------------------------------------------------
        // Suppress Vanilla "New item" / Unlock / Biome Popups During Matches
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(Player), nameof(Player.AddKnownItem), new[] { typeof(ItemDrop.ItemData) })]
        [HarmonyPrefix]
        private static bool Player_AddKnownItem_Prefix(Player __instance)
        {
            if (PropHuntState.IsMatchActive &&
                __instance != null &&
                (PropHuntState.IsParticipant(__instance) || __instance == Player.m_localPlayer))
            {
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(MessageHud), nameof(MessageHud.QueueUnlockMsg), new[] { typeof(Sprite), typeof(string), typeof(string) })]
        [HarmonyPrefix]
        private static bool MessageHud_QueueUnlockMsg_Prefix()
        {
            return !PropHuntState.IsMatchActive;
        }

        [HarmonyPatch(typeof(MessageHud), nameof(MessageHud.ShowBiomeFoundMsg), new[] { typeof(string), typeof(bool) })]
        [HarmonyPrefix]
        private static bool MessageHud_ShowBiomeFoundMsg_Prefix()
        {
            return !PropHuntState.IsMatchActive;
        }
    }
}
