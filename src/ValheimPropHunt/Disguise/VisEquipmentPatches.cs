using HarmonyLib;

namespace ValheimPropHunt.Disguise
{
    [HarmonyPatch]
    public static class VisEquipmentPatches
    {
        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.UpdateEquipmentVisuals))]
        [HarmonyPostfix]
        private static void UpdateEquipmentVisuals_Postfix(VisEquipment __instance)
        {
            if (!DisguiseVisualController.HasActiveDisguises || __instance == null || !__instance.m_isPlayer)
            {
                return;
            }

            Player player = __instance.GetComponent<Player>() ?? __instance.GetComponentInParent<Player>();
            if (player != null && DisguiseVisualController.IsVisuallyDisguised(player))
            {
                DisguiseVisualController.ReapplyVisualSuppression(player);
            }
        }

        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.UpdateLodgroup))]
        [HarmonyPostfix]
        private static void UpdateLodgroup_Postfix(VisEquipment __instance)
        {
            if (!DisguiseVisualController.HasActiveDisguises || __instance == null || !__instance.m_isPlayer)
            {
                return;
            }

            Player player = __instance.GetComponent<Player>() ?? __instance.GetComponentInParent<Player>();
            if (player != null && DisguiseVisualController.IsVisuallyDisguised(player))
            {
                DisguiseVisualController.ReapplyVisualSuppression(player);
            }
        }

        [HarmonyPatch(typeof(Character), nameof(Character.SetVisible), new[] { typeof(bool) })]
        [HarmonyPostfix]
        private static void CharacterSetVisible_Postfix(Character __instance, bool visible)
        {
            if (!DisguiseVisualController.HasActiveDisguises)
            {
                return;
            }

            if (__instance is Player player && DisguiseVisualController.IsVisuallyDisguised(player))
            {
                DisguiseVisualController.ReapplyVisualSuppression(player);
            }
        }
    }
}
