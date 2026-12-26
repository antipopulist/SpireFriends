using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Patches;
using SpireFriends.SpireFriendsCode.Relics;

public partial class Runner
{
    private void CheckChestRounds114()
    {
        var p = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
        var ally = Player.CreateForNewRun<Silent>(UnlockState.all, 2);
        var run = RunState.CreateForTest([p, ally], seed: "ROUNDS114");
        p.AddRelicInternal(ModelDb.Relic<LootOni>().ToMutable());
        var sync = new TreasureRoomRelicSynchronizer(run, p.NetId, null!, null!, new Rng(1));
        void Set(string field, object value) => AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), field).SetValue(sync, value);
        Set("_currentRelics", new List<RelicModel> { ModelDb.Relic<Girya>(), ModelDb.Relic<LastingCandy>(), ModelDb.Relic<MiniatureTent>() });
        Set("_rounds", 3); Set("_currentRound", 1);
        var votes = (List<TreasureRoomRelicSynchronizer.PlayerVote>)AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_votes").GetValue(sync)!;
        votes.Add(new()); votes.Add(new());
        LootOniRules.Start(sync, run.Players);
        sync.OnPicked(p, 0, 0);
        Check(LootOniRules.State(sync).FirstPicks.Count == 0, "Stale round changed Oni first pick");
        sync.OnPicked(p, 1, 2);
        Check(LootOniRules.State(sync).FirstPicks.Count == 0, "Future round changed Oni first pick before buffering");
        Check(((System.Collections.IList)AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_bufferedVotes").GetValue(sync)!).Count == 1, "Future Oni vote was not buffered natively");
        sync.OnPicked(p, 0, 1);
        sync.OnPicked(p, LootOniUndo.ResetSelection, 0);
        Check(LootOniRules.State(sync).FirstPicks[p.NetId] == 0, "Stale Undo cleared current-round pick");
        var packet = new NetPickRelicAction { relicIndex = LootOniUndo.ResetSelection, roundIndex = 1 };
        var writer = new PacketWriter(); packet.Serialize(writer);
        var reader = new PacketReader(); reader.Reset(writer.Buffer);
        var received = new NetPickRelicAction(); received.Deserialize(reader);
        var action = (PickRelicAction)received.ToGameAction(p);
        action.TestSynchronizer = sync;
        ((Task)AccessTools.Method(typeof(PickRelicAction), "ExecuteAction").Invoke(action, null)!).GetAwaiter().GetResult();
        Check(LootOniRules.State(sync).FirstPicks.Count == 0, "Round-aware Undo packet did not clear current pick");
        // Separate two-round chest verifies the completion flag uses round index,
        // while native OnPicked remains responsible for advancing each round.
        p = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
        ally = Player.CreateForNewRun<Silent>(UnlockState.all, 2);
        run = RunState.CreateForTest([p, ally], seed: "GOBLIN114");
        p.AddRelicInternal(ModelDb.Relic<LootGoblin>().ToMutable());
        sync = new TreasureRoomRelicSynchronizer(run, p.NetId, null!, null!, new Rng(2));
        Set("_currentRelics", new List<RelicModel> { ModelDb.Relic<Girya>(), ModelDb.Relic<LastingCandy>(), ModelDb.Relic<MiniatureTent>() });
        Set("_rounds", 2);
        votes = (List<TreasureRoomRelicSynchronizer.PlayerVote>)AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_votes").GetValue(sync)!;
        votes.Add(new()); votes.Add(new());
        var completions = new List<bool>();
        sync.RelicsAwarded += (_, finished) => completions.Add(finished);
        sync.OnPicked(p, 0, 0); sync.OnPicked(ally, 0, 0);
        Check(completions.SequenceEqual(new[] { false }) && sync.CurrentRelics != null, "First of two rounds completed the chest");
        sync.OnPicked(p, 0, 1); sync.OnPicked(ally, 0, 1);
        Check(completions.SequenceEqual(new[] { false, true }) && sync.CurrentRelics == null, "Final chest round did not finish");
        Godot.GD.Print("PASS: v0.114 chest rounds: stale/future Oni votes, round-aware Undo packets, and two-round Goblin awards.");
    }
}