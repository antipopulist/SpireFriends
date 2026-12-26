using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using SpireFriends.SpireFriendsCode.Enchantments;

namespace SpireFriends.SpireFriendsCode.Patches;

// Combat uses the enchantment's native cost hook. Deck/selection previews have
// no CombatState, so reflect the same discount without mutating the base cost.
[HarmonyPatch(typeof(CardEnergyCost), nameof(CardEnergyCost.GetWithModifiers))]
internal static class SoulSharedPreviewCost
{
    private static void Postfix(CardModel ____card, ref int __result)
    {
        if (____card.IsCanonical || ____card.CombatState != null || ____card.EnergyCost.CostsX || __result < 0 ||
            ____card.Enchantment is not SoulShared enchantment) return;
        if (enchantment.CardOwnerSlot < 0 ||
            ____card.Owner.RunState.Players.ElementAtOrDefault(enchantment.CardOwnerSlot) == ____card.Owner)
            __result = Math.Max(0, __result - 1);
    }
}
