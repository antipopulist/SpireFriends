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
public sealed class FaxMachine : SpireFriendsRelic
{
    private bool _freeFaxUsed;
    public override RelicRarity Rarity => RelicRarity.Rare;
    public override bool ShowCounter => true;
    public override int DisplayAmount => FreeFaxUsed ? 0 : 1;
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;

    [SavedProperty]
    public bool FreeFaxUsed
    {
        get => _freeFaxUsed;
        set { AssertMutable(); _freeFaxUsed = value; InvokeDisplayAmountChanged(); }
    }

    // Only consulted immediately after a successful, synchronized Fax choice.
    internal bool LastFaxWasFree { get; private set; }

    internal void CompleteFax()
    {
        LastFaxWasFree = !FreeFaxUsed;
        FreeFaxUsed = true;
        Flash();
    }

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != Owner || !IsAllowed(player.RunState) || options.Any(o => o is FaxRestSiteOption))
            return false;
        options.Add(new FaxRestSiteOption(player));
        return true;
    }

    public override bool ShouldDisableRemainingRestSiteOptions(Player player)
    {
        if (player != Owner || !LastFaxWasFree) return true;
        return player.RunState.CurrentMapPointHistoryEntry?.GetEntry(player.NetId)
            .RestSiteChoices.LastOrDefault() != FaxRestSiteOption.Id;
    }
}
