using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Events;
using SpireFriends.SpireFriendsCode.Relics;

namespace SpireFriends.SpireFriendsCode.Patches;

// Enter Neow's normal positive pool before its native eligibility filtering
// and seeded selection. Keep the usual three offers and event acquisition.
[HarmonyPatch(typeof(Neow), "get_PositiveOptions")]
internal static class CrustyBagelNeow
{
    private static void Postfix(Neow __instance, ref IEnumerable<EventOption> __result)
    {
        var make = AccessTools.Method(typeof(AncientEventModel), "RelicOption",
            [typeof(RelicModel), typeof(string), typeof(string)]);
        var option = (EventOption)make.Invoke(__instance,
            [ModelDb.Relic<CrustyBagel>().ToMutable(), "INITIAL", "NEOW.pages.DONE.POSITIVE.description"])!;
        __result = __result.Append(option);
    }
}
