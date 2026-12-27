using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.CardPools;
using SpireFriends.SpireFriendsCode.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(ColorlessCardPool))]
public sealed class BallsOfSteel : SpireFriendsCard
{
    public BallsOfSteel() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        foreach (var player in CombatState!.Players.Where(p => p.Creature.IsAlive).ToList())
        {
            var power = await PowerCmd.Apply<BallsOfSteelPower>(choiceContext, player.Creature, 1m, Owner.Creature, this);
            if (IsUpgraded) power?.AddUpgradedStack();
        }
    }
}
