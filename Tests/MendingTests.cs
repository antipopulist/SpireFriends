using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Relics;

public partial class Runner
{
    // Exercise the game's real choice/removal/history/completion pipeline.
    // Only the networking constructor and interactive healing/card picker are
    // replaced; actual target selection and healing still need a live MP test.
    private void CheckMending()
    {
        new HarmonyLib.Harmony("SpireFriends.MendingTests").PatchAll(typeof(Tentlet).Assembly);
        var owner = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
        var ally = Player.CreateForNewRun<Silent>(UnlockState.all, 2);
        var run = RunState.CreateForTest([owner, ally], seed: "FREE_MEND");
        var relic = (Tentlet)ModelDb.Relic<Tentlet>().ToMutable();
        owner.AddRelicInternal(relic);
        Check(relic.IsAllowed(run), "Tentlet missing from multiplayer");
        Check(relic.ShouldDisableRemainingRestSiteOptions(owner), "Missing history granted a free action");
        var solo = Player.CreateForNewRun<Ironclad>(UnlockState.all, 3);
        Check(!relic.IsAllowed(RunState.CreateForTest([solo])), "Tentlet offered solo");
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var sync = (RestSiteSynchronizer)RuntimeHelpers.GetUninitializedObject(typeof(RestSiteSynchronizer));
        typeof(RestSiteSynchronizer).GetField("_playerCollection", fields)!.SetValue(sync, run);
        var sitesField = typeof(RestSiteSynchronizer).GetField("_restSites", fields)!;
        sitesField.SetValue(sync, Activator.CreateInstance(sitesField.FieldType));
        typeof(RestSiteSynchronizer).GetField("_logger", fields)!.SetValue(sync,
            new MegaCrit.Sts2.Core.Logging.Logger("MendTest", MegaCrit.Sts2.Core.Logging.LogType.GameSync));
        var choose = typeof(RestSiteSynchronizer).GetMethod("ChooseOption", fields)!;
        bool Select(Player p, string id) => ((Task<bool>)choose.Invoke(sync,
            [p, sync.GetOptionsForPlayer(p).ToList().FindIndex(o => o.OptionId == id)])!).GetAwaiter().GetResult();
        string[] Options(Player p) => sync.GetOptionsForPlayer(p).Select(o => o.OptionId).ToArray();
        void NewSite()
        {
            run.AppendToMapPointHistory(MapPointType.RestSite, RoomType.RestSite, null);
            sync.BeginRestSite();
        }
        RestSiteOption.generateForTests = p => [new FakeCampOption(p, "HEAL"), new FakeCampOption(p, "SMITH"), new FakeCampOption(p, "MEND")];
        try
        {
            NewSite();
            var mend = (FakeCampOption)sync.GetOptionsForPlayer(owner).Last();
            mend.Success = false;
            Check(!Select(owner, "MEND"), "Canceled Mend returned success");
            Check(Options(owner).Length == 3, "Canceled Mend consumed an option");
            Check(run.CurrentMapPointHistoryEntry!.GetEntry(owner.NetId).RestSiteChoices.Count == 0, "Canceled Mend recorded in history");
            mend.Success = true;
            Check(Select(owner, "MEND"), "Mend failed");
            Check(Options(owner).SequenceEqual(new[] { "HEAL", "SMITH" }), "Mend did not preserve normal choices or was repeatable");
            Check(Options(ally).Length == 3, "Owner Mend changed teammate options");
            Check(Select(ally, "MEND") && Options(ally).Length == 0, "Non-owner received free Mend");
            Check(Select(owner, "SMITH") && Options(owner).Length == 0, "Smith after Mend left extra actions");
            Check(sync.AfterAllRestSitesCompleted().IsCompletedSuccessfully, "Finished campfire did not complete");
            Check(run.CurrentMapPointHistoryEntry.GetEntry(owner.NetId).RestSiteChoices.SequenceEqual(new[] { "MEND", "SMITH" }), "Wrong history order");
            NewSite();
            Check(relic.ShouldDisableRemainingRestSiteOptions(owner), "Previous campfire leaked free action");
            Check(Select(owner, "MEND") && Options(owner).Length == 2, "Mend did not refresh at next campfire");
            Check(Select(owner, "HEAL") && Options(owner).Length == 0, "Rest after Mend did not finish");
            NewSite();
            Check(Select(owner, "SMITH") && Options(owner).SequenceEqual(new[] { "MEND" }), "Smith first did not leave exactly Mend");
            Check(!sync.AfterAllRestSitesCompleted().IsCompleted, "Campfire completed before remaining Mend");
            var pendingMend = (FakeCampOption)sync.GetOptionsForPlayer(owner).Single();
            pendingMend.Success = false;
            Check(!Select(owner, "MEND") && Options(owner).SequenceEqual(new[] { "MEND" }), "Canceled second-action Mend was lost");
            pendingMend.Success = true;
            Check(Select(owner, "MEND") && Options(owner).Length == 0, "Mend after Smith did not finish");
            Check(Select(ally, "SMITH") && Options(ally).Length == 0, "Non-owner retained Mend after Smith");
            Check(sync.AfterAllRestSitesCompleted().IsCompletedSuccessfully, "Smith-first campfire failed to finish");
            NewSite();
            Check(Select(owner, "HEAL") && Options(owner).SequenceEqual(new[] { "MEND" }), "Rest first did not leave exactly Mend");
            Check(Select(owner, "MEND") && Options(owner).Length == 0, "Mend after Rest did not finish");
            ally.AddRelicInternal((Tentlet)ModelDb.Relic<Tentlet>().ToMutable());
            NewSite();
            Check(Select(ally, "SMITH") && Options(ally).SequenceEqual(new[] { "MEND" }), "Client/second player Smith-first failed");
            Check(Select(owner, "MEND") && Options(owner).Length == 2, "Two owners interfered");
            Check(Select(ally, "MEND") && Select(owner, "HEAL") && sync.AfterAllRestSitesCompleted().IsCompletedSuccessfully,
                "Two owners did not finish campfire");
            owner.AddRelicInternal(ModelDb.Relic<MegaCrit.Sts2.Core.Models.Relics.MiniatureTent>().ToMutable());
            NewSite();
            Check(Select(owner, "SMITH") && Options(owner).SequenceEqual(new[] { "HEAL", "MEND" }), "Tentlet removed Miniature Tent choices");
            Check(Select(owner, "MEND") && Options(owner).SequenceEqual(new[] { "HEAL" }), "Mend consumed Miniature Tent action");
            Check(Select(owner, "HEAL") && Options(owner).Length == 0, "Miniature Tent campfire did not finish");
            var restored = MegaCrit.Sts2.Core.Models.RelicModel.FromSerializable(relic.ToSerializable());
            Check(restored is Tentlet, "Tentlet did not survive serialization");
            GD.Print("PASS: free Mend cancellation, once/site, next site, owner isolation, both owners, normal actions, completion and serialization");
        }
        finally { RestSiteOption.generateForTests = null; }
    }

    private sealed class FakeCampOption(Player owner, string id) : RestSiteOption(owner)
    {
        public bool Success { get; set; } = true;
        public override string OptionId => id;
        public override Task<bool> OnSelect() => Task.FromResult(Success);
    }
}
