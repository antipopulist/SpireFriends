using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.CardPools;
using SpireFriends.SpireFriendsCode.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(NecrobinderCardPool))]
public sealed class Ostybound : SpireFriendsCard
{
    public Ostybound() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.AnyAlly) { }
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.Static(StaticHoverTip.SummonStatic)];

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target?.Player == null || target.Player == Owner || !target.IsAlive) return;
        await PowerCmd.Apply<OstyboundPower>(choiceContext, target, 1m, Owner.Creature, this);
    }
}
