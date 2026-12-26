using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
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
    private void CheckLootOni()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var pool = new RelicModel[] { ModelDb.Relic<Girya>(), ModelDb.Relic<MiniatureTent>(), ModelDb.Relic<LastingCandy>(), ModelDb.Relic<FriendlyFrog>(),
            ModelDb.Relic<Tentlet>(), ModelDb.Relic<FaxMachine>(), ModelDb.Relic<TheBallRelic>(), ModelDb.Relic<LootGoblin>() };
        for (int n = 2; n <= 4; n++)
        for (int mask = 1; mask < (1 << n); mask++)
        for (int goblins = 0; goblins < (1 << n); goblins++)
        for (int sample = 0; sample < 8; sample++)
        {
            var players = Enumerable.Range(0,n).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i+1)).ToArray();
            var run = RunState.CreateForTest(players, seed: "ONI" + sample);
            for (int i=0;i<n;i++)
            {
                if ((mask & (1<<i)) != 0) players[i].AddRelicInternal(ModelDb.Relic<LootOni>().ToMutable());
                if ((goblins & (1<<i)) != 0) players[i].AddRelicInternal(ModelDb.Relic<LootGoblin>().ToMutable());
            }
            var sync = new TreasureRoomRelicSynchronizer(run,players[0].NetId,null!,null!,new Rng((ulong)sample));
            LootOniRules.Start(sync,players);
            int count = n + players.Count(LootOniRules.HasOni);
            typeof(TreasureRoomRelicSynchronizer).GetField("_currentRelics",flags)!.SetValue(sync,pool.Take(count).ToList());
            var votes = (List<TreasureRoomRelicSynchronizer.PlayerVote>)typeof(TreasureRoomRelicSynchronizer).GetField("_votes",flags)!.GetValue(sync)!;
            foreach(var p in players) votes.Add(new());
            List<RelicPickingResult>? results = null;
            sync.RelicsAwarded += (r, finished) => results=r;
            var firsts = new Dictionary<ulong,int>();
            // Everyone's first choice is free, even when every owner chooses the same item.
            for (int i=0;i<n;i++)
                if (LootOniRules.HasOni(players[i]) && sample != 7)
                {
                    int first = sample < 4 ? 0 : i;
                    firsts[players[i].NetId]=first;
                    sync.OnPicked(players[i],first, 0);
                    Check(!votes[i].voteReceived && results==null,"Oni first pick completed voting");
                    sync.OnPicked(players[i],first, 0);
                    Check(!votes[i].voteReceived,"Oni accepted the same item twice");
                }
            var finalPicks = new int?[n];
            for(int i=0;i<n;i++)
            {
                int? pick = sample == 6 || sample == 7 ? null : sample < 3 ? 1 : (i+1)%count;
                if (firsts.TryGetValue(players[i].NetId,out int first) && pick==first) pick=(first+1)%count;
                finalPicks[i]=pick;
                sync.OnPicked(players[i],pick, 0);
            }
            Check(results!=null && sync.CurrentRelics==null,"Oni chest did not complete");
            foreach(var p in players)
            {
                var awards=results!.Where(r=>r.player==p).ToArray();
                int i=Array.IndexOf(players,p);
                int expected=(firsts.ContainsKey(p.NetId)?1:0)+(finalPicks[i].HasValue?1:0);
                Check(awards.Length==expected,"Oni award count incorrect");
                Check(awards.Select(r=>r.relic).Distinct().Count()==awards.Length,"Oni received its first item again as consolation");
                if(firsts.TryGetValue(p.NetId,out int first))
                    Check(awards.Any(r=>r is LootGoblinRules.CopyResult && r.relic==pool[first]),"Oni lost free choice");
                if(LootGoblinRules.HasGoblin(p) && finalPicks[i].HasValue)
                    Check(awards.Any(r=>r.relic==pool[finalPicks[i]!.Value]),"Goblin/Oni second choice was not guaranteed");
            }
            foreach(var fight in results!.Where(r=>r.fight!=null))
                Check(fight.fight!.playersInvolved.All(p=>!LootGoblinRules.HasGoblin(p) && finalPicks[Array.IndexOf(players,p)]==Array.IndexOf(pool,fight.relic)),"Free choice entered a fight");
            Check(results!.Where(r=>r is not LootGoblinRules.CopyResult).GroupBy(r=>r.relic).All(g=>g.Count()==1),"Extra copies would animate the same holder twice");
            LootOniRules.Start(sync,players);
            Check(LootOniRules.State(sync).FirstPicks.Count==0,"Oni picks carried into next chest");
        }
        for(int ownerCount=1;ownerCount<=4;ownerCount++)
        {
            var players=Enumerable.Range(0,4).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i+1)).ToArray();
            var run=RunState.CreateForTest(players,seed:"ONIGENERATION");
            for(int i=0;i<ownerCount;i++) players[i].AddRelicInternal(ModelDb.Relic<LootOni>().ToMutable());
            var bag=new RelicGrabBag(); bag.Populate(pool,new Rng(12));
            var sync=new TreasureRoomRelicSynchronizer(run,players[0].NetId,null!,bag,new Rng(10));
            sync.BeginRelicPicking();
            Check(sync.CurrentRelics?.Count==4+ownerCount,"Oni did not add one option per owner");
            Check(LootOniRules.State(sync).Owners.Count==ownerCount,"Oni owner snapshot incorrect");
        }
        Check(ModelDb.Relic<LootOni>().Rarity==RelicRarity.Uncommon,"Oni rarity incorrect");
        var solo=Player.CreateForNewRun<Ironclad>(UnlockState.all,1);
        var soloRun=RunState.CreateForTest([solo],seed:"ONISOLO");
        Check(!ModelDb.Relic<LootOni>().IsAllowed(soloRun),"Oni allowed in solo");
        Godot.GD.Print("Loot Oni: two-to-four player votes, skips, duplicate clicks, Goblin combinations, animations and resets passed.");
    }
}
