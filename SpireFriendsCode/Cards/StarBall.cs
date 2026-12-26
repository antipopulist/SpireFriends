using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Models.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(RegentCardPool))]
public sealed class StarBall : SpireFriendsCard
{
    private decimal _extraDamage;
    private decimal _extraIncrease;
    public StarBall() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override bool HasStarCostX => true;
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(5m, ValueProp.Move), new DynamicVar("Increase", 5m)];

    internal void AddDamageScaling(decimal amount)
    {
        AssertMutable();
        DynamicVars.Damage.BaseValue += amount;
        _extraDamage += amount;
    }

    internal void SpendStars(int stars)
    {
        AssertMutable();
        stars = Math.Max(0, stars);
        AddDamageScaling(2m * stars);
        DynamicVars["Increase"].BaseValue += stars;
        _extraIncrease += stars;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        SpendStars(ResolveStarXValue());
        // Replays share a payment. X bonuses affect damage but were never spent.
        int refund = cardPlay.Resources.StarsSpent / 2;
        if (cardPlay.IsFirstInSeries && refund > 0)
            await PowerCmd.Apply<StarNextTurnPower>(choiceContext, cardPlay.Player.Creature, refund, cardPlay.Player.Creature, this);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .Targeting(cardPlay.Target).WithHitFx("vfx/vfx_starry_impact").Execute(choiceContext);
        AddDamageScaling(DynamicVars["Increase"].BaseValue);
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
        DynamicVars.Damage.BaseValue += _extraDamage;
        DynamicVars["Increase"].BaseValue += _extraIncrease;
    }
}
