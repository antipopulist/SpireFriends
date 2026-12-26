using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class Tentlet : SpireFriendsRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;

    public override bool ShouldDisableRemainingRestSiteOptions(Player player)
    {
        if (player != Owner || player.RunState.Players.Count < 2)
            return true;

        // RestSiteSynchronizer records a successful choice before consulting
        // this hook. Canceled targeting never reaches it. Returning false makes
        // the game remove just Mend, preserving the normal action and preventing
        // a second Mend. Read synchronized history rather than local UI state.
        var choices = player.RunState.CurrentMapPointHistoryEntry?
            .GetEntry(player.NetId).RestSiteChoices;
        return choices?.LastOrDefault() != "MEND";
    }
}
