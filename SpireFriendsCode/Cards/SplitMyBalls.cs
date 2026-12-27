using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.CardPools;
using SpireFriends.SpireFriendsCode.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(ColorlessCardPool))]
public sealed class SplitMyBalls : SpireFriendsCard
{
    public SplitMyBalls() : base(3, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = CombatState!;
        foreach (var player in combat.Players.Where(p => p.Creature.IsAlive).ToList())
            await PowerCmd.Apply<SplitMyBallsPower>(choiceContext, player.Creature, 1m, Owner.Creature, this);
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];
    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Ethereal);
}
