using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.TreasureRelicPicking;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Relics;
using SpireFriends.SpireFriendsCode.Patches;

public partial class Runner
{
    private void CheckLootGoblin()
    {
        // CheckMending has already installed the real mod Harmony patches.
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var pool = new RelicModel[] { ModelDb.Relic<Girya>(), ModelDb.Relic<MiniatureTent>(), ModelDb.Relic<LastingCandy>(), ModelDb.Relic<FriendlyFrog>() };
        List<RelicPickingResult> ResolveNative(Player[] players, int?[] picks, ulong seed)
        {
            var sync = new TreasureRoomRelicSynchronizer(players[0].RunState, players[0].NetId, null!, null!, new Rng(seed));
            typeof(TreasureRoomRelicSynchronizer).GetField("_currentRelics", flags)!.SetValue(sync, pool.Take(players.Length).ToList());
            var votes = (List<TreasureRoomRelicSynchronizer.PlayerVote>)typeof(TreasureRoomRelicSynchronizer).GetField("_votes", flags)!.GetValue(sync)!;
            foreach (var _ in players) votes.Add(new());
            List<RelicPickingResult>? result = null;
            sync.RelicsAwarded += (r, finished) => result = r;
            for (int i = 0; i < players.Length; i++) sync.OnPicked(players[i], picks[i], 0);
            Check(sync.CurrentRelics == null, "Voting session did not close");
            return result ?? throw new Exception("No awards event");
        }
        Player[] Setup(int count, int mask, string seed)
        {
            var players = Enumerable.Range(0, count).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i+1)).ToArray();
            _ = RunState.CreateForTest(players, seed: seed);
            for (int i=0;i<count;i++) if ((mask & (1<<i)) != 0) players[i].AddRelicInternal(ModelDb.Relic<LootGoblin>().ToMutable());
            return players;
        }
        string Describe(List<RelicPickingResult> results) => string.Join("|", results.Select(r =>
            $"{r.type}:{r.relic.Id}:{r.player?.NetId}:" + (r.fight == null ? "" : string.Join("/", r.fight.rounds.Select(round => string.Join(",", round.moves))))));
        var random = new System.Random(1729);
        for (int n = 2; n <= 4; n++)
        for (int mask = 0; mask < (1<<n); mask++)
        for (int sample = 0; sample < 24; sample++)
        {
            int?[] picks = Enumerable.Range(0,n).Select(i => sample == 0 ? (int?)0 : sample == 1 ? i : sample == 2 ? null : (int?)random.Next(-1,n)).Select(x => x < 0 ? null : x).ToArray();
            var players = Setup(n, mask, "GOBLIN" + sample);
            var results = ResolveNative(players, picks, (ulong)sample);
            Check(results.Where(r => r.player != null).GroupBy(r => r.player).All(g => g.Count() == 1), "Player received two rewards");
            for (int i=0;i<n;i++)
            {
                if (!picks[i].HasValue) { Check(!results.Any(r => r.player == players[i]), "Skipping player received a relic"); continue; }
                if (LootGoblinRules.HasGoblin(players[i]))
                    Check(results.Any(r => r.player == players[i] && r.relic == pool[picks[i]!.Value]), "Goblin did not receive chosen relic");
            }
            foreach (var fight in results.Where(r => r.fight != null))
                Check(fight.fight!.playersInvolved.All(p => !LootGoblinRules.HasGoblin(p)), "Goblin entered RPS");
            for (int relicIndex=0;relicIndex<n;relicIndex++)
            {
                var ordinary = players.Where((p,i) => picks[i] == relicIndex && !LootGoblinRules.HasGoblin(p)).ToList();
                if (ordinary.Count == 1) Check(results.Any(r => r.player == ordinary[0] && r.relic == pool[relicIndex]), "Single ordinary voter lost relic to goblin");
                if (ordinary.Count > 1) Check(results.Any(r => r.relic == pool[relicIndex] && r.fight != null && r.fight.playersInvolved.SequenceEqual(ordinary)), "Wrong RPS participants");
            }
            var visual = new List<RelicPickingResult>();
            var enumerator = LootGoblinRules.VisualEnumerator(results);
            while(enumerator.MoveNext()) visual.Add(enumerator.Current);
            Check(visual.GroupBy(r => r.relic).All(g => g.Count() == 1), "Two hands would grab same holder");
            Check(results.Where(r=>r.player!=null).Select(r=>r.relic.ToMutable()).Distinct().Count() == results.Count(r=>r.player!=null), "Awards do not produce independent relic instances");
            var replay = ResolveNative(Setup(n, mask, "GOBLIN"+sample), picks, (ulong)sample);
            Check(Describe(results) == Describe(replay), "Same votes/seed produced different results");
            if (mask == 0)
            {
                var votes=picks.Select(x=>new TreasureRoomRelicSynchronizer.PlayerVote{index=x,voteReceived=true}).ToList();
                Check(Describe(results)==Describe(LootGoblinRules.Resolve(players,pool.Take(n).ToArray(),votes,new Rng((ulong)sample))), "Resolver differs from native baseline");
            }
        }
        // Exercise actual chest reward method and PlayerCmd; same seed means same
        // initial roll. Also ensure non-chest gold does not get doubled.
        var vanilla=Setup(2,0,"GOLD");
        var goblin=Setup(2,1,"GOLD");
        var method=typeof(OneOffSynchronizer).GetMethod("DoTreasureRoomRewards",flags)!;
        int Chest(Player p) => ((Task<int>)method.Invoke(RuntimeHelpers.GetUninitializedObject(typeof(OneOffSynchronizer)),[p])!).GetAwaiter().GetResult();
        int before=vanilla[0].Gold;
        int baseGold=Chest(vanilla[0]);
        int goblinBefore=goblin[0].Gold;
        int doubled=Chest(goblin[0]);
        Check(doubled==baseGold*2 && goblin[0].Gold-goblinBefore==(vanilla[0].Gold-before)*2,"Chest gold not doubled exactly");
        before=goblin[0].Gold;
        PlayerCmd.GainGold(10,goblin[0]).GetAwaiter().GetResult();
        Check(goblin[0].Gold-before==10,"Non-chest gold doubled");
        var solo=Setup(1,1,"SOLO");
        Check(!ModelDb.Relic<LootGoblin>().IsAllowed(solo[0].RunState) && !LootGoblinRules.HasGoblin(solo[0]),"Goblin active solo");
        Check(RelicModel.FromSerializable(goblin[0].GetRelic<LootGoblin>().ToSerializable()) is LootGoblin,"Goblin save roundtrip failed");
        GD.Print("PASS: Loot Goblin 2-4 player votes, all owner combinations, skips, copies, RPS, consolation, deterministic replay, native baseline, chest/non-chest gold and saves");
    }
}
