using SpireFriends.SpireFriendsCode.Cards;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using SpireFriends.SpireFriendsCode.Patches;

namespace SpireFriends.SpireFriendsCode.Powers;

public sealed class BallsOfSteelPower : CasterVisibleTeamPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("BonusBlock", 0m)];
    protected override object InitInternalData() => new Dictionary<CardPlay, decimal>();

    internal decimal BlockFor(CardModel ball) => BlockForValue(BallFamily.Value(ball));
    private decimal BlockForValue(decimal value) =>
        decimal.Round(Math.Max(0, value) / 5m, 0, MidpointRounding.AwayFromZero) * Amount + DynamicVars["BonusBlock"].BaseValue;

    internal void AddUpgradedStack()
    {
        AssertMutable();
        DynamicVars["BonusBlock"].BaseValue += 3;
        InvokeDisplayAmountChanged();
        BallStimulationCardText.RefreshHand(Owner?.Player);
    }

    // Cannon Ball learns the random fuel value during OnPlay, after the normal snapshot.
    internal void UpdateCannonBlock(CardPlay play)
    {
        var snapshots = GetInternalData<Dictionary<CardPlay, decimal>>();
        if (snapshots.ContainsKey(play)) snapshots[play] = BlockFor(play.Card);
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (BallFamily.IsBall(cardPlay.Card) && cardPlay.Player == Owner.Player && Owner.IsAlive && Amount > 0)
            // Snapshot before The Ball's own growth and Ball Party's shared growth.
            GetInternalData<Dictionary<CardPlay, decimal>>()[cardPlay] = BlockForValue(BallFamily.Value(cardPlay.Card) + (cardPlay.Card is StarBall star ? 2m * star.ResolveStarXValue() : 0m));
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (GetInternalData<Dictionary<CardPlay, decimal>>().Remove(cardPlay, out decimal block)
            && cardPlay.Player == Owner.Player && Owner.IsAlive && Amount > 0)
            await CreatureCmd.GainBlock(Owner, block, ValueProp.Unpowered, null);
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (ReferenceEquals(power, this)) BallStimulationCardText.RefreshHand(Owner?.Player);
        return base.AfterPowerAmountChanged(choiceContext, power, amount, applier, cardSource);
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        BallStimulationCardText.RefreshHand(oldOwner.Player);
        return Task.CompletedTask;
    }
}