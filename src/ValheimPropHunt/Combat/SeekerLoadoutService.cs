using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;

namespace ValheimPropHunt.Combat
{
    /// <summary>
    /// Grants and strips zero-ZDO temporary Seeker weapon kits &amp; tactical utilities,
    /// resolves active weapon archetype stats, and blocks item drops and Valheim 1.0
    /// trinket adrenaline generation during Prop Hunt matches.
    /// </summary>
    [HarmonyPatch]
    public static class SeekerLoadoutService
    {
        public const string TempKitCustomDataKey = "ph_temp_kit";
        private const int UtilityAmmoGrantCount = 50;

        public static void ApplySeekerLoadout(Player local)
        {
            if (local == null || local != Player.m_localPlayer || PropHuntState.GetRole(local) != PlayerRole.Seeker)
            {
                return;
            }

            if (PropHuntConfig.EffectiveLoadoutMode == SeekerLoadoutMode.SurvivalGearNormalized)
            {
                StripTemporaryKitItems(local);
                ForcedPvpPatches.EnsureSeekerMeleeReady(local);
                return;
            }

            if (!CharacterSnapshotService.HasSavedInventory)
            {
                Jotunn.Logger.LogWarning(
                    "[SeekerLoadoutService] Refusing to grant temporary Seeker kit because no verified inventory snapshot is saved.");
                ForcedPvpPatches.EnsureSeekerMeleeReady(local);
                return;
            }

            Inventory inv = local.GetInventory();
            if (inv == null || ObjectDB.instance == null)
            {
                return;
            }

            local.UnequipAllItems();
            inv.RemoveAll();

            SeekerWeaponStats stats = SeekerWeaponCatalog.GetStats(PropHuntState.LocalSeekerLoadout);

            // (0,0) Primary Melee Weapon
            ItemDrop.ItemData primary = CreateAndAddTempItem(inv, stats.PrimaryPrefab, 1, 0, 0);
            if (primary != null)
            {
                local.EquipItem(primary, false);
            }

            // (1,0) Tactical Utility + (4,0) Utility Ammo (if bow)
            SeekerUtilityType util = PropHuntState.LocalSeekerUtility;
            string utilPrefab = SeekerWeaponCatalog.GetUtilityPrefab(util);
            CreateAndAddTempItem(inv, utilPrefab, 1, 1, 0);

            string ammoPrefab = SeekerWeaponCatalog.GetUtilityAmmoPrefab(util);
            if (!string.IsNullOrEmpty(ammoPrefab))
            {
                CreateAndAddTempItem(inv, ammoPrefab, UtilityAmmoGrantCount, 4, 0);
            }

            // (2,0) Light Source (Lantern, fallback Torch)
            ItemDrop.ItemData lightItem = CreateAndAddTempItem(inv, "Lantern", 1, 2, 0)
                                          ?? CreateAndAddTempItem(inv, "Torch", 1, 2, 0);
            if (lightItem != null &&
                SeekerWeaponCatalog.NeedsDarkWeatherLight(PropHuntConfig.EffectiveWeatherPreset) &&
                SeekerWeaponCatalog.IsOneHandedLoadout(stats.LoadoutClass))
            {
                local.EquipItem(lightItem, false);
            }

            local.m_visEquipment?.UpdateEquipmentVisuals();
        }

        public static bool IsTemporaryKitItem(ItemDrop.ItemData item)
        {
            return item != null &&
                   item.m_customData != null &&
                   item.m_customData.ContainsKey(TempKitCustomDataKey);
        }

        public static void StripTemporaryKitItems(Player local)
        {
            if (local == null)
            {
                return;
            }

            Inventory inv = local.GetInventory();
            if (inv == null)
            {
                return;
            }

            List<ItemDrop.ItemData> allItems = inv.GetAllItems();
            if (allItems == null || allItems.Count == 0)
            {
                return;
            }

            List<ItemDrop.ItemData> toRemove = null;
            for (int i = 0; i < allItems.Count; i++)
            {
                ItemDrop.ItemData item = allItems[i];
                if (IsTemporaryKitItem(item))
                {
                    if (toRemove == null)
                    {
                        toRemove = new List<ItemDrop.ItemData>(4);
                    }

                    toRemove.Add(item);
                }
            }

            if (toRemove == null)
            {
                return;
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                ItemDrop.ItemData item = toRemove[i];
                if (local.IsItemEquiped(item))
                {
                    local.UnequipItem(item, false);
                }

                inv.RemoveItem(item);
            }

            local.m_visEquipment?.UpdateEquipmentVisuals();
        }

        public static void SelectLoadout(Player local, SeekerLoadoutClass cls)
        {
            PropHuntState.LocalSeekerLoadout = cls;
            SeekerWeaponStats stats = SeekerWeaponCatalog.GetStats(cls);

            if (local == null || local != Player.m_localPlayer)
            {
                return;
            }

            if (PropHuntState.CurrentPhase == PropHuntPhase.PreHide &&
                PropHuntState.GetRole(local) == PlayerRole.Seeker)
            {
                ApplySeekerLoadout(local);
            }

            float scaledDmg = SeekerWeaponCatalog.ScaleDamage(stats.PrimaryDamage, PropHuntConfig.EffectiveSeekerMeleeDamage);
            float scaledWhiff = SeekerWeaponCatalog.ScaleWhiffPenalty(stats.BaseWhiffPenaltyHp, PropHuntConfig.EffectiveWrongHitPenaltyHp);
            local.Message(
                MessageHud.MessageType.TopLeft,
                $"Seeker Kit: {stats.DisplayName} ({scaledDmg:0} dmg / -{scaledWhiff:0.#} HP whiff)",
                0,
                null,
                false);
        }

        public static void SelectUtility(Player local, SeekerUtilityType util)
        {
            PropHuntState.LocalSeekerUtility = util;

            if (local == null || local != Player.m_localPlayer)
            {
                return;
            }

            if (PropHuntState.CurrentPhase == PropHuntPhase.PreHide &&
                PropHuntState.GetRole(local) == PlayerRole.Seeker)
            {
                ApplySeekerLoadout(local);
            }

            string utilName = SeekerWeaponCatalog.GetUtilityDisplayName(util);
            float cd = SeekerWeaponCatalog.GetUtilityCooldownSeconds(util);
            local.Message(
                MessageHud.MessageType.TopLeft,
                $"Seeker Utility: {utilName} ({cd:0}s CD)",
                0,
                null,
                false);
        }

        public static SeekerWeaponStats ResolveWeaponStats(Player seeker, ItemDrop.ItemData weapon, out bool isUtilityItem)
        {
            isUtilityItem = false;

            ItemDrop.ItemData activeWeapon = weapon ?? seeker?.GetCurrentWeapon();

            if (activeWeapon != null)
            {
                string prefabName = activeWeapon.m_dropPrefab != null ? activeWeapon.m_dropPrefab.name : string.Empty;
                if (SeekerWeaponCatalog.IsUtilityPrefabName(prefabName))
                {
                    isUtilityItem = true;
                    return SeekerWeaponCatalog.GetStats(PropHuntState.LocalSeekerLoadout);
                }

                if (SeekerWeaponCatalog.TryGetByPrefabName(prefabName, out SeekerWeaponStats prefabStats))
                {
                    return prefabStats;
                }

                if (activeWeapon.m_shared != null)
                {
                    Skills.SkillType skill = activeWeapon.m_shared.m_skillType;
                    if (skill == Skills.SkillType.Bows)
                    {
                        isUtilityItem = true;
                        return SeekerWeaponCatalog.GetStats(PropHuntState.LocalSeekerLoadout);
                    }

                    if (skill == Skills.SkillType.Spears &&
                        (IsTemporaryKitItem(activeWeapon) ||
                         string.Equals(activeWeapon.m_shared.m_name, "$item_spearchitin", StringComparison.OrdinalIgnoreCase)))
                    {
                        isUtilityItem = true;
                        return SeekerWeaponCatalog.GetStats(PropHuntState.LocalSeekerLoadout);
                    }

                    if (skill != Skills.SkillType.None)
                    {
                        return SeekerWeaponCatalog.GetStats(SeekerWeaponCatalog.MapVanillaSkillCodeToClass((int)skill));
                    }
                }

                if (seeker != null &&
                    seeker.m_unarmedWeapon != null &&
                    activeWeapon == seeker.m_unarmedWeapon.m_itemData)
                {
                    return SeekerWeaponCatalog.GetStats(SeekerLoadoutClass.ScoutBlade);
                }
            }

            if (PropHuntConfig.EffectiveLoadoutMode == SeekerLoadoutMode.MatchKitSelector)
            {
                return SeekerWeaponCatalog.GetStats(PropHuntState.LocalSeekerLoadout);
            }

            return SeekerWeaponCatalog.GetStats(SeekerLoadoutClass.WardenSword);
        }

        public static bool TryGetUtilityTypeForWeapon(ItemDrop.ItemData weapon, out SeekerUtilityType utilityType)
        {
            if (weapon != null)
            {
                string prefabName = weapon.m_dropPrefab != null ? weapon.m_dropPrefab.name : string.Empty;
                if (prefabName.StartsWith("SpearChitin", StringComparison.OrdinalIgnoreCase) ||
                    (weapon.m_shared != null &&
                     (weapon.m_shared.m_skillType == Skills.SkillType.Spears ||
                      string.Equals(weapon.m_shared.m_name, "$item_spearchitin", StringComparison.OrdinalIgnoreCase))))
                {
                    utilityType = SeekerUtilityType.HarpoonTether;
                    return true;
                }

                if (prefabName.StartsWith("BowHuntsman", StringComparison.OrdinalIgnoreCase) ||
                    (weapon.m_shared != null && weapon.m_shared.m_skillType == Skills.SkillType.Bows))
                {
                    utilityType = SeekerUtilityType.FrostTagBow;
                    return true;
                }
            }

            utilityType = PropHuntState.LocalSeekerUtility;
            return false;
        }

        public static float GetActiveSeekerSpeedMultiplier(Player seeker)
        {
            if (seeker == null)
            {
                return 1f;
            }

            SeekerWeaponStats stats = ResolveWeaponStats(seeker, seeker.GetCurrentWeapon(), out _);
            return stats.SpeedMultiplier;
        }

        private static ItemDrop.ItemData CreateAndAddTempItem(Inventory inv, string prefabName, int stack, int x, int y)
        {
            if (inv == null || string.IsNullOrEmpty(prefabName) || ObjectDB.instance == null)
            {
                return null;
            }

            GameObject prefab = ObjectDB.instance.GetItemPrefab(prefabName);
            if (prefab == null)
            {
                return null;
            }

            ItemDrop drop = prefab.GetComponent<ItemDrop>();
            if (drop == null || drop.m_itemData == null)
            {
                return null;
            }

            // Pure data clone — zero world GameObjects and zero ZDOs registered with ZDOMan.
            ItemDrop.ItemData clone = drop.m_itemData.Clone();
            clone.m_dropPrefab = prefab;
            clone.m_quality = 1;

            int maxStack = clone.m_shared != null && clone.m_shared.m_maxStackSize > 0
                ? clone.m_shared.m_maxStackSize
                : 1;
            clone.m_stack = Mathf.Clamp(stack, 1, maxStack);

            if (clone.m_shared != null && clone.m_shared.m_maxDurability > 0f)
            {
                clone.m_durability = clone.m_shared.m_maxDurability;
            }

            if (clone.m_customData == null)
            {
                clone.m_customData = new Dictionary<string, string>();
            }

            clone.m_customData[TempKitCustomDataKey] = "1";

            bool added = inv.AddItem(clone, new Vector2i(x, y));
            if (!added)
            {
                return null;
            }

            return inv.GetItemAt(x, y) ?? clone;
        }

        // -----------------------------------------------------------------
        // Drop & Trinket Adrenaline Guards
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.DropItem), new[] { typeof(Inventory), typeof(ItemDrop.ItemData), typeof(int) })]
        [HarmonyPrefix]
        private static bool Humanoid_DropItem_Prefix(Humanoid __instance, ref bool __result)
        {
            if (__instance is Player p && PropHuntState.IsParticipant(p))
            {
                __result = false;
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.AddAdrenaline), new[] { typeof(float) })]
        [HarmonyPrefix]
        private static bool Player_AddAdrenaline_Prefix(Player __instance)
        {
            return !PropHuntState.IsParticipant(__instance);
        }
    }
}
