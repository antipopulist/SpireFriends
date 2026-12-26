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
public sealed class SmithsMallet : SpireFriendsRelic
{
    private int _freeSmithUses;
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override bool ShowCounter => true;
    public override int DisplayAmount => Math.Max(0, 2 - FreeSmithUses);
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;


    [SavedProperty]
    public int FreeSmithUses
    {
        get => _freeSmithUses;
        set { AssertMutable(); _freeSmithUses = Math.Clamp(value, 0, 2); InvokeDisplayAmountChanged(); }
    }

    internal bool HasFreeSmith => FreeSmithUses < 2;
    internal bool LastSmithWasFree { get; private set; }

    internal void CompleteSmith()
    {
        LastSmithWasFree = HasFreeSmith;
        if (LastSmithWasFree) FreeSmithUses++;
        Flash();
    }

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != Owner || player.RunState.Players.Count < 2 || options.Any(o => o is SmithMalletRestSiteOption))
            return false;
        options.Add(new SmithMalletRestSiteOption(player));
        return true;
    }

    public override bool ShouldDisableRemainingRestSiteOptions(Player player)
    {
        if (player != Owner || !LastSmithWasFree) return true;
        return player.RunState.CurrentMapPointHistoryEntry?.GetEntry(player.NetId)
            .RestSiteChoices.LastOrDefault() != SmithMalletRestSiteOption.Id;
    }
}
