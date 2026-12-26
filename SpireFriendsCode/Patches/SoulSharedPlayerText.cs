using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Enchantments;

namespace SpireFriends.SpireFriendsCode.Patches;

// Keep generic names for the relic tooltip and unbound enchantment previews.
// Bound cards resolve the saved run slot to the player's current display name.
[HarmonyPatch(typeof(EnchantmentModel), nameof(EnchantmentModel.Title), MethodType.Getter)]
internal static class SoulSharedPlayerTitle
{
    internal static LocString? NamedText(EnchantmentModel enchantment, string suffix)
    {
        if (enchantment is not SoulShared shared || shared.IsCanonical || !shared.HasCard || shared.EnchanterSlot < 0)
            return null;
        var player = shared.Card.Owner.RunState.Players.ElementAtOrDefault(shared.EnchanterSlot);
        if (player == null) return null;
        var text = new LocString("enchantments", shared.Id.Entry + suffix);
        text.Add("Player", PlatformUtil.GetPlayerName(RunManager.Instance.NetService.Platform, player.NetId));
        return text;
    }
    private static void Postfix(EnchantmentModel __instance, ref LocString __result)
    {
        __result = NamedText(__instance, ".sharedTitle") ?? __result;
    }
}

[HarmonyPatch(typeof(EnchantmentModel), nameof(EnchantmentModel.DynamicExtraCardText), MethodType.Getter)]
internal static class SoulSharedPlayerCardText
{
    private static void Postfix(EnchantmentModel __instance, ref LocString? __result)
    {
        if (__result != null) __result = SoulSharedPlayerTitle.NamedText(__instance, ".sharedCardText") ?? __result;
    }
}
