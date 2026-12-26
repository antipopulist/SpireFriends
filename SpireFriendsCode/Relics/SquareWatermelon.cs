using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.HoverTips;
using SpireFriends.SpireFriendsCode.Enchantments;
using SpireFriends.SpireFriendsCode.Selection;

namespace SpireFriends.SpireFriendsCode.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class SquareWatermelon : SpireFriendsRelic
{
    public override RelicRarity Rarity => RelicRarity.Shop;
    public override bool HasUponPickupEffect => true;
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => ModelDb.Enchantment<SoulShared>().HoverTips;
    public override async Task AfterObtained()
    {
        var card = await SoulSharedSelection.Select(Owner);
        if (card != null) SoulSharedSelection.Enchant(Owner, card);
    }
}
