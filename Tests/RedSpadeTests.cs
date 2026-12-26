using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Relics;
using SpireFriends.SpireFriendsCode.RestSite;

public partial class Runner
{
    private void CheckRedSpade()
    {
        var owner = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
        var ally = Player.CreateForNewRun<Silent>(UnlockState.all, 2);
        var run = RunState.CreateForTest([owner, ally], seed: "RED_SPADE");
        run.AppendToMapPointHistory(MapPointType.RestSite, RoomType.RestSite, null);
        var spade = (RedSpade)ModelDb.Relic<RedSpade>().ToMutable();
        owner.AddRelicInternal(spade);
        var source = (FaxMachine)ModelDb.Relic<FaxMachine>().ToMutable();
        source.FreeFaxUsed = true;
        ally.AddRelicInternal(source);
        var option = new ReplicateRestSiteOption(owner);
        var copyCheck = AccessTools.Method(typeof(ReplicateRestSiteOption), "CanCopy");
        bool CanCopy(RelicModel relic) => (bool)copyCheck.Invoke(null, [owner, relic])!;
        var commit = AccessTools.Method(typeof(ReplicateRestSiteOption), "TryReplicate");
        bool Commit(RelicModel? relic) => ((Task<bool>)commit.Invoke(option, [relic])!).GetAwaiter().GetResult();
        Check(spade.Rarity == RelicRarity.Rare && spade.IsAllowed(run), "Red Spade rarity or multiplayer eligibility");
        Check(option.IsEnabled && CanCopy(source), "Red Spade cannot select eligible teammate relic");
        Check(!CanCopy(spade) && !CanCopy(ModelDb.Relic<FaxMachine>()), "Red Spade accepted own/canonical relic");
        Check(!Commit(null) && !spade.FreeReplicateUsed, "Cancel consumed free Replicate");
        var ancient = ModelDb.Relic<FamilyJewels>().ToMutable();
        ally.AddRelicInternal(ancient);
        Check(!CanCopy(ancient) && !Commit(ancient), "Red Spade accepted an Ancient relic");
        Check(Commit(source), "Red Spade fresh copy failed");
        var acquired = owner.Relics.OfType<FaxMachine>().Single();
        Check(!ReferenceEquals(acquired, source) && acquired.Owner == owner && source.Owner == ally && ally.Relics.Contains(source),
            "Replicate moved source instead of copying it");
        Check(!acquired.FreeFaxUsed && source.FreeFaxUsed, "Replicate did not reset copied charges or modified source charges");
        Check(spade.FreeReplicateUsed && spade.DisplayAmount == 0, "Replicate charge not consumed");
        Check(!CanCopy(source) && !Commit(source), "Replicate accepted duplicate ModelId after selection");
        var restored = (RedSpade)RelicModel.FromSerializable(spade.ToSerializable());
        Check(restored.FreeReplicateUsed && restored.DisplayAmount == 0, "Red Spade save roundtrip lost charge use");
        run.CurrentMapPointHistoryEntry!.GetEntry(owner.NetId).RestSiteChoices.Add(ReplicateRestSiteOption.Id);
        Check(!spade.ShouldDisableRemainingRestSiteOptions(owner), "First free Replicate consumed normal action");
        var second = ModelDb.Relic<PenNib>().ToMutable();
        ally.AddRelicInternal(second);
        Check(!option.IsEnabled && !Commit(second), "Replicate allowed second use at same campfire");
        run.AppendToMapPointHistory(MapPointType.RestSite, RoomType.RestSite, null);
        Check(option.IsEnabled && Commit(second), "Paid Replicate failed at next campfire");
        run.CurrentMapPointHistoryEntry!.GetEntry(owner.NetId).RestSiteChoices.Add(ReplicateRestSiteOption.Id);
        Check(spade.ShouldDisableRemainingRestSiteOptions(owner), "Later Replicate incorrectly remained free");
        Check(!ModelDb.Relic<RedSpade>().IsAllowed(RunState.CreateForTest([
            Player.CreateForNewRun<Ironclad>(UnlockState.all, 3)])), "Red Spade offered in solo");
        // Spending the normal action must preserve every unused free action,
        // even when the player owns several charged campfire relics together.
        var hammer = (KlinkHammer)ModelDb.Relic<KlinkHammer>().ToMutable();
        var mallet = (SmithsMallet)ModelDb.Relic<SmithsMallet>().ToMutable();
        owner.AddRelicInternal(hammer); owner.AddRelicInternal(mallet);
        spade.FreeReplicateUsed = false;
        run.AppendToMapPointHistory(MapPointType.RestSite, RoomType.RestSite, null);
        run.CurrentMapPointHistoryEntry!.GetEntry(owner.NetId).RestSiteChoices.Add("HEAL");
        var remaining = new List<MegaCrit.Sts2.Core.Entities.RestSite.RestSiteOption> {
            new ForgeRestSiteOption(owner), new SmithMalletRestSiteOption(owner), new ReplicateRestSiteOption(owner) };
        var cleanup = AccessTools.Method(typeof(Tentlet).Assembly.GetType("SpireFriends.SpireFriendsCode.Patches.TentletRestSitePatch")!, "ClearOrKeepMend");
        cleanup.Invoke(null, [remaining]);
        Check(remaining.Count == 3, "Combined free campfire actions were lost after resting");
        run.CurrentMapPointHistoryEntry.GetEntry(owner.NetId).RestSiteChoices.Add(ReplicateRestSiteOption.Id);
        cleanup.Invoke(null, [remaining]);
        Check(remaining.Count == 2 && remaining.All(o => o is not ReplicateRestSiteOption), "Used free action was preserved twice");
        Godot.GD.Print("PASS: Red Spade eligibility, fresh copy/charges, source preservation, cancel, duplicate checks, saved charge and per-site limit.");
    }
}
