using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using SpireFriends.SpireFriendsCode.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(ColorlessCardPool))]
public sealed class BallParty : SpireFriendsCard
{
    public BallParty() : base(3, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = CombatState!;
        var players = combat.Players.Where(p => p.Creature.IsAlive).ToList();
        foreach (var player in players)
            await PowerCmd.Apply<BallPartyPower>(choiceContext, player.Creature, 5m, Owner.Creature, this);
        foreach (var player in players)
            await CardPileCmd.AddGeneratedCardToCombat(combat.CreateCard<TheBall>(player), PileType.Hand, Owner);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}
