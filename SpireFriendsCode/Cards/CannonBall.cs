using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using SpireFriends.SpireFriendsCode.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(IroncladCardPool))]
public sealed class CannonBall : SpireFriendsCard
{
    public CannonBall() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    internal CardModel? ChooseFuel()
    {
        var attacks = Owner.PlayerCombatState!.Hand.Cards.Where(c => c.Type == CardType.Attack && c != this).ToList();
        return attacks.Count == 0 ? null : Owner.RunState.Rng.CombatCardGeneration.NextItem(attacks);
    }

    internal static decimal FuelDamage(CardModel? fuel) =>
        fuel != null && fuel.DynamicVars.TryGetValue("Damage", out var damage) ? Math.Max(0m, damage.BaseValue) : 0m;

    internal TheBall CreateBall(ICombatState combat, decimal bonus)
    {
        var ball = combat.CreateCard<TheBall>(Owner);
        if (IsUpgraded) CardCmd.Upgrade(ball);
        BallPartyDamage.AddDamage(ball, bonus);
        return ball;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var fuel = ChooseFuel();
        var bonus = FuelDamage(fuel);
        if (fuel != null) await CardCmd.Exhaust(choiceContext, fuel);
        var ball = CreateBall(CombatState!, bonus);
        await CardPileCmd.AddGeneratedCardToCombat(ball, PileType.Play, Owner);
        await CardCmd.AutoPlay(choiceContext, ball, cardPlay.Target);
    }
}
