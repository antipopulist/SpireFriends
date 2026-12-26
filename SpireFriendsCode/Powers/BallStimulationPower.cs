using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using SpireFriends.SpireFriendsCode.Patches;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Cards;

namespace SpireFriends.SpireFriendsCode.Powers;

public sealed class BallStimulationPower : CasterVisibleTeamPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("BonusDraw", 0m)];

    protected override string SmartDescriptionLocKey =>
        Id.Entry + (DynamicVars["BonusDraw"].BaseValue > 0 ? ".smartDescriptionUpgraded" : ".smartDescription");

    internal void AddUpgradedStack()
    {
        AssertMutable();
        // Track upgraded copies separately: mixing normal and upgraded Powers
        // must draw cards only for the upgraded copies.
        DynamicVars["BonusDraw"].BaseValue += 1;
        InvokeDisplayAmountChanged();
        BallStimulationCardText.RefreshHand(Owner?.Player);
    }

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
        int cards = (int)DynamicVars["BonusDraw"].BaseValue;
        await PlayerCmd.GainEnergy(Amount, cardPlay.Player);
        if (cards > 0) await CardPileCmd.Draw(choiceContext, cards, cardPlay.Player);
    }
}
