using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.CardPools;
using SpireFriends.SpireFriendsCode.Orbs;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(DefectCardPool))]
public sealed class Borb : SpireFriendsCard
{
    public Borb() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromOrb<BallOrb>()];
    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => OrbCmd.Channel<BallOrb>(choiceContext, Owner);
    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Exhaust);
}
