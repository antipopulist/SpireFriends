using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Cards;
using SpireFriends.SpireFriendsCode.Relics;

namespace SpireFriends.SpireFriendsCode.Configuration;

[HarmonyPatch(typeof(CardModel), nameof(CardModel.IsAllowedInRun))]
internal static class CardContentEligibility
{
    private static void Postfix(CardModel __instance, IRunState runState, ref bool __result)
    {
        if (__instance is TeamTimeWarp or ShieldWall or HeartAttack or ChoicesChoices or DemesneExpansion or GrandFestival) { __result = false; return; }
        if (__instance is SpireFriendsCard) __result &= ContentSettings.Enabled(__instance, runState);
    }
}
[HarmonyPatch(typeof(RelicModel), nameof(RelicModel.IsAllowed))]
internal static class RelicContentEligibility
{
    private static void Postfix(RelicModel __instance, IRunState runState, ref bool __result)
    {
        if (__instance is not SpireFriendsRelic || (!__instance.IsCanonical && __instance.Owner != null)) return;
        __result &= ContentSettings.Enabled(__instance, runState);
        if (__instance is TheBallRelic or PackageEnhancement) __result &= ContentSettings.HasPowers(runState);
    }
}
