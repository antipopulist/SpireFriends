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
public sealed class KlinkHammer : SpireFriendsRelic
{
    private int _freeForgeCharges = 2;
    public override RelicRarity Rarity => RelicRarity.Common;
    public override bool ShowCounter => true;
    public override int DisplayAmount => FreeForgeCharges;
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;

    [SavedProperty]
    public int FreeForgeCharges
    {
        get => _freeForgeCharges;
        set { AssertMutable(); _freeForgeCharges = Math.Clamp(value, 0, 2); InvokeDisplayAmountChanged(); }
    }
    internal bool HasFreeForge => FreeForgeCharges > 0;
    internal bool LastForgeWasFree { get; private set; }
    internal void CompleteForge()
    {
        LastForgeWasFree = HasFreeForge;
        if (LastForgeWasFree) FreeForgeCharges--;
        Flash();
    }
    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != Owner || player.RunState.Players.Count < 2 || options.Any(o => o is ForgeRestSiteOption)) return false;
        options.Add(new ForgeRestSiteOption(player));
        return true;
    }
    public override bool ShouldDisableRemainingRestSiteOptions(Player player)
    {
        if (player != Owner || !LastForgeWasFree) return true;
        return player.RunState.CurrentMapPointHistoryEntry?.GetEntry(player.NetId)
            .RestSiteChoices.LastOrDefault() != ForgeRestSiteOption.Id;
    }
}
