using BaseLib.Utils;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.ValueProps;
using SpireFriends.SpireFriendsCode.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(IroncladCardPool))]
public sealed class CannonBall : SpireFriendsCard
{
    public CannonBall() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    private decimal _extraDamage;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5m, ValueProp.Move)];
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(5m);
    protected override void AfterDowngraded()
    {
        base.AfterDowngraded();
        DynamicVars.Damage.BaseValue += _extraDamage;
    }

    internal void AddDamageScaling(decimal amount)
    {
        AssertMutable();
        DynamicVars.Damage.BaseValue += amount;
        _extraDamage += amount;
    }

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    internal CardModel? ChooseFuel()
    {
        var attacks = Owner.PlayerCombatState!.Hand.Cards.Where(c => c.Type == CardType.Attack && c != this).ToList();
        return attacks.Count == 0 ? null : Owner.RunState.Rng.CombatCardGeneration.NextItem(attacks);
    }

    internal static decimal FuelDamage(CardModel? fuel) =>
        fuel != null && fuel.DynamicVars.TryGetValue("Damage", out var damage) ? Math.Max(0m, damage.BaseValue) : 0m;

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

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var fuel = ChooseFuel();
        if (fuel != null)
        {
            var bonus = FuelDamage(fuel);
            if (await CardCmd.Exhaust(choiceContext, fuel) is { success: true })
                AddDamageScaling(bonus);
        }
        cardPlay.Player.Creature.GetPower<BallsOfSteelPower>()?.UpdateCannonBlock(cardPlay);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .Targeting(cardPlay.Target).WithHitFx("vfx/vfx_attack_blunt").Execute(choiceContext);
    }
}
