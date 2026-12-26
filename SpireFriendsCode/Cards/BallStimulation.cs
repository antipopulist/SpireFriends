using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using SpireFriends.SpireFriendsCode.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(ColorlessCardPool))]
public sealed class BallStimulation : SpireFriendsCard
{
    public BallStimulation() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        foreach (var player in CombatState!.Players.Where(p => p.Creature.IsAlive).ToList())
        {
            var power = await PowerCmd.Apply<BallStimulationPower>(choiceContext, player.Creature, 1m, Owner.Creature, this);
            if (IsUpgraded) power?.AddUpgradedStack();
        }
        await CardPileCmd.AddGeneratedCardToCombat(CreateGrantedBall(CombatState!), PileType.Hand, Owner);
    }

    internal TheBall CreateGrantedBall(ICombatState combat)
    {
        var ball = combat.CreateCard<TheBall>(Owner);
        if (IsUpgraded) CardCmd.Upgrade(ball);
        return ball;
    }
}
