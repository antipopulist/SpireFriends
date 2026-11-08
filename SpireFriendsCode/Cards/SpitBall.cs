using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(SilentCardPool))]
public sealed class SpitBall : SpireFriendsCard
{
    private decimal _extraPoison;
    public SpitBall() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<PoisonPower>(5m), new DynamicVar("Increase", 5m)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<PoisonPower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<PoisonPower>(choiceContext, cardPlay.Target, DynamicVars.Poison.BaseValue, Owner.Creature, this);
        AddPoisonScaling(DynamicVars["Increase"].BaseValue);
    }

    internal void AddPoisonScaling(decimal amount)
    {
        AssertMutable();
        DynamicVars.Poison.BaseValue += amount;
        _extraPoison += amount;
    }

    protected override CardLocation GetResultLocationForCardPlay()
    {
        var result = base.GetResultLocationForCardPlay();
        if (CombatState == null) return result;
        var recipients = CombatState.GetTeammatesOf(Owner.Creature)
            .Where(c => c.IsAlive && c.IsPlayer && c.Player != Owner).ToList();
        if (recipients.Count == 0) return result;
        result.player = Owner.RunState.Rng.CombatTargets.NextItem(recipients)!.Player!;
        if (result.pileType == PileType.Discard)
        {
            result.pileType = PileType.Draw;
            result.position = CardPilePosition.Random;
        }
        return result;
    }

    protected override void OnUpgrade() => DynamicVars["Increase"].UpgradeValueBy(5m);
    protected override void AfterDowngraded()
    {
        base.AfterDowngraded();
        DynamicVars.Poison.BaseValue += _extraPoison;
    }
}