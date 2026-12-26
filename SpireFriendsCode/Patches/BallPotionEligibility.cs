using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Potions;

namespace SpireFriends.SpireFriendsCode.Patches;

[HarmonyPatch(typeof(PotionFactory), nameof(PotionFactory.GetPotionOptions))]
internal static class BallPotionEligibility
{
    private static void Postfix(Player player, ref IEnumerable<PotionModel> __result)
    {
        __result = __result.Where(p => Configuration.ContentSettings.Enabled(p, player.RunState) && (p is not PowerballCocktail || Configuration.ContentSettings.HasPowers(player.RunState)));
        if (player.RunState.Players.Count < 2)
            __result = __result.Where(p => p is not SpireFriendsPotion);
    }
}

// Some events read the shared pool directly instead of using PotionFactory.
// Leave the collection view intact when there is no active run.
[HarmonyPatch(typeof(SharedPotionPool), nameof(SharedPotionPool.GetUnlockedPotions))]
internal static class BallPotionSharedPoolEligibility
{
    private static void Postfix(ref IEnumerable<PotionModel> __result)
    {
        var run = RunManager.Instance.DebugOnlyGetState();
        __result = __result.Where(p => Configuration.ContentSettings.Enabled(p, run) && (p is not PowerballCocktail || Configuration.ContentSettings.HasPowers(run)));
        if (run?.Players.Count == 1)
            __result = __result.Where(p => p is not SpireFriendsPotion);
    }
}
