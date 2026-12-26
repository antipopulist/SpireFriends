using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class LootGoblin : SpireFriendsRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;
}
