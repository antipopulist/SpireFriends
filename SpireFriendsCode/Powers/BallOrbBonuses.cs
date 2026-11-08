using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace SpireFriends.SpireFriendsCode.Powers;

internal static class BallOrbBonuses
{
    private sealed class Bonus { public decimal Scaling; }
    private static readonly ConditionalWeakTable<TheBall, Bonus> Bonuses = new();
    internal static void AddScaling(TheBall ball, decimal amount)
    {
        ball.DynamicVars["Increase"].BaseValue += amount;
        Bonuses.GetOrCreateValue(ball).Scaling += amount;
    }
    internal static void Copy(CardModel source, CardModel clone)
    {
        if (source is TheBall ball && clone is TheBall copy && Bonuses.TryGetValue(ball, out var bonus))
            Bonuses.Add(copy, new Bonus { Scaling = bonus.Scaling });
    }
    internal static void Restore(TheBall ball)
    {
        if (Bonuses.TryGetValue(ball, out var bonus)) ball.DynamicVars["Increase"].BaseValue += bonus.Scaling;
    }
}

[HarmonyPatch(typeof(TheBall), "AfterDowngraded")]
internal static class BallOrbDowngradePatch
{
    private static void Postfix(TheBall __instance) => BallOrbBonuses.Restore(__instance);
}

[HarmonyPatch(typeof(AbstractModel), nameof(AbstractModel.MutableClone))]
internal static class BallOrbClonePatch
{
    private static void Postfix(AbstractModel __instance, AbstractModel __result)
    {
        if (__instance is CardModel source && __result is CardModel clone) BallOrbBonuses.Copy(source, clone);
    }
}
