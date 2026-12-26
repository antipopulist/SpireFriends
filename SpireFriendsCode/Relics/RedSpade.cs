using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using SpireFriends.SpireFriendsCode.RestSite;

namespace SpireFriends.SpireFriendsCode.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class RedSpade : SpireFriendsRelic
{
    private bool _freeReplicateUsed;
    public override RelicRarity Rarity => RelicRarity.Rare;
    public override bool ShowCounter => true;
    public override int DisplayAmount => FreeReplicateUsed ? 0 : 1;
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;

    [SavedProperty]
    public bool FreeReplicateUsed
    {
        get => _freeReplicateUsed;
        set { AssertMutable(); _freeReplicateUsed = value; InvokeDisplayAmountChanged(); }
    }
    internal bool HasFreeReplicate => !FreeReplicateUsed;
    internal bool LastReplicateWasFree { get; private set; }
    internal void CompleteReplicate()
    {
        LastReplicateWasFree = HasFreeReplicate;
        FreeReplicateUsed = true;
        Flash();
    }
    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != Owner || player.RunState.Players.Count < 2 || options.Any(o => o is ReplicateRestSiteOption)) return false;
        options.Add(new ReplicateRestSiteOption(player));
        return true;
    }
    public override bool ShouldDisableRemainingRestSiteOptions(Player player)
    {
        if (player != Owner || !LastReplicateWasFree) return true;
        return player.RunState.CurrentMapPointHistoryEntry?.GetEntry(player.NetId)
            .RestSiteChoices.LastOrDefault() != ReplicateRestSiteOption.Id;
    }
}
