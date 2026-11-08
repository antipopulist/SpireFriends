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

public sealed class BallancedDietPower : SpireFriendsPower
{
    public override PowerType Type => PowerType.Buff;
    protected override bool IsVisibleInternal => false;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("BonusEnergy", 0m)];

    protected override string SmartDescriptionLocKey =>
        Id.Entry + (DynamicVars["BonusEnergy"].BaseValue > 0 ? ".smartDescriptionUpgraded" : ".smartDescription");

    internal void AddUpgradedStack()
    {
        AssertMutable();
        // Track upgraded copies separately: mixing normal and upgraded Powers
        // must grant energy only for the upgraded copies.
        DynamicVars["BonusEnergy"].BaseValue += 1;
        InvokeDisplayAmountChanged();
        BallancedDietCardText.RefreshHand(Owner?.Player);
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (ReferenceEquals(power, this)) BallancedDietCardText.RefreshHand(Owner.Player);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        BallancedDietCardText.RefreshHand(oldOwner.Player);
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // Each teammate has the buff, but only the actor's instance triggers.
        // CardPlay.Player remains correct even if The Ball changes owners.
        if (!BallFamily.IsBall(cardPlay.Card) || cardPlay.Player != Owner.Player || !Owner.IsAlive || Amount <= 0) return;
        int cards = Amount;
        decimal energy = DynamicVars["BonusEnergy"].BaseValue;
        await CardPileCmd.Draw(choiceContext, cards, cardPlay.Player);
        if (energy > 0) await PlayerCmd.GainEnergy(energy, cardPlay.Player);
    }
}
