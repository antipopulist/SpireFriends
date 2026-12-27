using System.Runtime.CompilerServices;
using SpireFriends.SpireFriendsCode.Cards;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace SpireFriends.SpireFriendsCode.Powers;

public sealed class BallPartyPower : CasterVisibleTeamPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // Every teammate has the buff, but only one runs the team-wide effect.
        var leader = CombatState.Players.Where(p => p.Creature.IsAlive)
            .Select(p => p.Creature.GetPower<BallPartyPower>()).FirstOrDefault(p => p != null);
        if (ReferenceEquals(leader, this) && BallFamily.IsBall(cardPlay.Card))
            BallPartyDamage.AfterPlay(CombatState, cardPlay.Card, Amount);
        return Task.CompletedTask;
    }

    public override Task AfterCardEnteredCombat(CardModel card)
    {
        if (BallFamily.IsBall(card)) BallPartyDamage.CatchUp(CombatState, card);
        return Task.CompletedTask;
    }
}

internal static class BallPartyDamage
{
    private sealed class TeamDamage { public decimal Total; }
    private sealed class Credit { public ICombatState? Combat; public decimal Total; }
    private static readonly ConditionalWeakTable<ICombatState, TeamDamage> Teams = new();
    private static readonly ConditionalWeakTable<CardModel, Credit> Credits = new();
    private static readonly AccessTools.FieldRef<CombatState, List<CardModel>> AllCards =
        AccessTools.FieldRefAccess<CombatState, List<CardModel>>("_allCards");
    private static readonly AccessTools.FieldRef<TheBall, decimal> ExtraDamage =
        AccessTools.FieldRefAccess<TheBall, decimal>("_extraDamageFromPlays");

    internal static void AfterPlay(ICombatState combat, CardModel played, int increase)
    {
        // The played Ball keeps only its own growth.
        // Only OTHER copies gain the shared increase, regardless of stack count.
        CatchUp(combat, played);
        AddDamage(played, -increase);
        Teams.GetOrCreateValue(combat).Total += increase;
        foreach (var ball in AllCards((CombatState)combat).Where(BallFamily.IsBall)) CatchUp(combat, ball);
    }

    internal static void CatchUp(ICombatState combat, CardModel ball)
    {
        if (!Teams.TryGetValue(combat, out var team)) return;
        var credit = Credits.GetOrCreateValue(ball);
        if (!ReferenceEquals(credit.Combat, combat)) { credit.Combat = combat; credit.Total = 0; }
        AddDamage(ball, team.Total - credit.Total);
        credit.Total = team.Total;
    }

    internal static void AddDamage(CardModel ball, decimal amount)
    {
        if (ball is SpitBall spit)
        {
            spit.AddPoisonScaling(amount);
            return;
        }
        if (ball is DeathBall death) { death.AddDoomScaling(amount); return; }
        if (ball is LolBall lol) { lol.AddDamageScaling(amount); return; }
        if (ball is CannonBall cannon) { cannon.AddDamageScaling(amount); return; }
        if (ball is StarBall star) { star.AddDamageScaling(amount); return; }
        ball.DynamicVars.Damage.BaseValue += amount;
        // Native downgrade restores this field, so shared damage must live here too.
        ExtraDamage((TheBall)ball) += amount;
    }

    internal static void CopyCredit(CardModel source, CardModel clone)
    {
        if (Credits.TryGetValue(source, out var credit))
            Credits.Add(clone, new Credit { Combat = credit.Combat, Total = credit.Total });
    }
}

[HarmonyPatch(typeof(AbstractModel), nameof(AbstractModel.MutableClone))]
internal static class BallPartyClonePatch
{
    private static void Postfix(AbstractModel __instance, AbstractModel __result)
    {
        if (__instance is CardModel source && __result is CardModel clone && BallFamily.IsBall(source))
            BallPartyDamage.CopyCredit(source, clone);
    }
}
