using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class CrustyBagel : SpireFriendsRelic
{
    public override RelicRarity Rarity => RelicRarity.Ancient;
    public override bool HasUponPickupEffect => true;
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<TheBall>()];
    public override async Task AfterObtained()
    {
        var strike = Owner.Deck.Cards.FirstOrDefault(card => card.Rarity == CardRarity.Basic && card.Tags.Contains(CardTag.Strike) && card.IsTransformable);
        if (strike != null) await CardCmd.TransformTo<TheBall>(strike);
    }
}
