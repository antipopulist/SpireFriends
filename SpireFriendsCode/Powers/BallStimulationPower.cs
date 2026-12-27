using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using SpireFriends.SpireFriendsCode.Patches;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace SpireFriends.SpireFriendsCode.Powers;

public sealed class BallStimulationPower : CasterVisibleTeamPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (ReferenceEquals(power, this)) BallStimulationCardText.RefreshHand(Owner.Player);
        return base.AfterPowerAmountChanged(choiceContext, power, amount, applier, cardSource);
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        BallStimulationCardText.RefreshHand(oldOwner.Player);
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // Each teammate has the buff, but only the actor's instance triggers.
        // CardPlay.Player remains correct even if The Ball changes owners.
        if (!BallFamily.IsBall(cardPlay.Card) || cardPlay.Player != Owner.Player || !Owner.IsAlive || Amount <= 0) return;
        await PlayerCmd.GainEnergy(Amount, cardPlay.Player);
    }
}
