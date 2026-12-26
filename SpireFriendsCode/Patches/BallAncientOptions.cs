using HarmonyLib;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using SpireFriends.SpireFriendsCode.Relics;

namespace SpireFriends.SpireFriendsCode.Patches;

internal static class BallAncientOption
{
    internal static EventOption Create<T>(AncientEventModel ancient, T? relic = null) where T : RelicModel
    {
        var method = AccessTools.Method(typeof(AncientEventModel), "RelicOption",
            [typeof(RelicModel), typeof(string)]);
        return (EventOption)method.Invoke(ancient, [relic ?? ModelDb.Relic<T>().ToMutable(), "INITIAL"])!;
    }
    internal static bool Allowed(AncientEventModel ancient) => ancient.Owner == null || ancient.Owner.RunState.Players.Count > 1;
}

[HarmonyPatch(typeof(Tezcatara), "get_OptionPool2")]
internal static class FamilyJewelsTezcatara
{
    private static void Postfix(Tezcatara __instance, List<EventOption> __result)
    {
        if (Configuration.ContentSettings.Enabled(typeof(FamilyJewels), __instance.Owner?.RunState) && BallAncientOption.Allowed(__instance) &&
            (__instance.Owner == null || __instance.Owner.Deck.Cards.Count(FamilyJewels.IsEligibleStrike) >= 3))
            __result.Add(BallAncientOption.Create<FamilyJewels>(__instance));
    }
}

[HarmonyPatch(typeof(Orobas), "get_OptionPool1")]
internal static class PackageEnhancementOrobas
{
    private static void Postfix(Orobas __instance, List<EventOption> __result)
    {
        if (Configuration.ContentSettings.Enabled(typeof(PackageEnhancement), __instance.Owner?.RunState)
            && Configuration.ContentSettings.HasPowers(__instance.Owner?.RunState) && BallAncientOption.Allowed(__instance))
            __result.Add(BallAncientOption.Create<PackageEnhancement>(__instance));
    }
}

[HarmonyPatch(typeof(Orobas), "get_OptionPool2")]
internal static class BrokenBranchOrobas
{
    private static void Postfix(Orobas __instance, List<EventOption> __result)
    {
        if (BallAncientOption.Allowed(__instance) && Configuration.ContentSettings.Enabled(typeof(BrokenBranch), __instance.Owner?.RunState))
            __result.Add(BallAncientOption.Create<BrokenBranch>(__instance));
    }
}

[HarmonyPatch(typeof(Tezcatara), "get_OptionPool1")]
internal static class CorruptedCucumberTezcatara
{
    private static void Postfix(Tezcatara __instance, List<EventOption> __result)
    {
        if (BallAncientOption.Allowed(__instance) && Configuration.ContentSettings.Enabled(typeof(CorruptedCucumber), __instance.Owner?.RunState))
            __result.Add(BallAncientOption.Create<CorruptedCucumber>(__instance));
    }
}

[HarmonyPatch(typeof(Orobas), "get_OptionPool3")]
internal static class SleeveAceOrobas
{
    private static void Postfix(Orobas __instance, List<EventOption> __result)
    {
        var owner = __instance.Owner;
        if (!BallAncientOption.Allowed(__instance) ||
            !Configuration.ContentSettings.Enabled(typeof(SleeveAce), owner?.RunState)) return;
        var card = SleeveAce.CardFor(owner?.Character);
        if (owner != null && card == null) return;
        var relic = (SleeveAce)ModelDb.Relic<SleeveAce>().ToMutable();
        relic.Preview = card;
        __result.Add(BallAncientOption.Create(__instance, relic));
    }
}
