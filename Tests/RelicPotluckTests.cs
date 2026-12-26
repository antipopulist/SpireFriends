using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.TreasureRelicPicking;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Events;
using SpireFriends.SpireFriendsCode.Relics;

public partial class Runner
{
    private void CheckRelicPotluck()
    {
        // Exercise the actual v0.115 event getter without starting a UI/network session.
        var manager = RunManager.Instance;
        var syncProperty = AccessTools.Property(typeof(RunManager), "EventSynchronizer");
        var originalSync = syncProperty.GetValue(manager);
        try
        {
            syncProperty.SetValue(manager, null);
            var regressionPlayer = Player.CreateForNewRun<Ironclad>(UnlockState.all, 77);
            var regressionRun = RunState.CreateForTest([regressionPlayer]);
            Check(!RelicPotluck.IsTrading(regressionRun), "No-event chest incorrectly treated as Potluck");
            AccessTools.Method(typeof(RelicPotluck), "TrackPickup").Invoke(null, [regressionPlayer, Task.CompletedTask]);
            var sync = (EventSynchronizer)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(EventSynchronizer));
            var statesField = AccessTools.Field(typeof(EventSynchronizer), "_playerEvents");
            var states = (System.Collections.IList)Activator.CreateInstance(statesField.FieldType)!;
            statesField.SetValue(sync, states);
            syncProperty.SetValue(manager, sync);
            Check(!RelicPotluck.IsTrading(regressionRun), "Empty event list treated as Potluck");
            AccessTools.Method(typeof(RelicPotluck), "TrackPickup").Invoke(null, [regressionPlayer, Task.CompletedTask]);
            var active = (RelicPotluck)ModelDb.Event<RelicPotluck>().ToMutable();
            AccessTools.Property(typeof(EventModel), "Owner").SetValue(active, regressionPlayer);
            AccessTools.Field(typeof(RelicPotluck), "_poolOpen").SetValue(active, true);
            var stateType = statesField.FieldType.GenericTypeArguments[0];
            var state = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(stateType);
            AccessTools.Field(stateType, "eventModel").SetValue(state, active);
            states.Add(state);
            Check(RelicPotluck.IsTrading(regressionRun), "Live Potluck not found through new Events API");
            var pendingPickup = new TaskCompletionSource();
            AccessTools.Method(typeof(RelicPotluck), "TrackPickup").Invoke(null, [regressionPlayer, pendingPickup.Task]);
            var pendingPlayers = (IEnumerable<Player>)AccessTools.Property(typeof(RelicPotluck), "PendingPickupPlayers").GetValue(active)!;
            Check(pendingPlayers.SequenceEqual([regressionPlayer]), "Pickup tracking failed on new Events API");
        }
        finally { syncProperty.SetValue(manager, originalSync); }
        bool Cost(RelicModel r) => (bool)AccessTools.Method(typeof(RelicPotluck),"CostsHp").Invoke(null,[r])!;
        Check(Cost(ModelDb.Relic<Strawberry>()), "Pickup relic must cost HP");
        Check(Cost(ModelDb.Relic<WingedBoots>()), "Charged relic must cost HP");
        Check(Cost(ModelDb.Relic<FaxMachine>()), "Fax free charge must cost HP");
        Check(Cost(ModelDb.Relic<KlinkHammer>()) && Cost(ModelDb.Relic<SmithsMallet>()) && Cost(ModelDb.Relic<RedSpade>()), "New charged campfire relics must cost HP");
        Check(!Cost(ModelDb.Relic<PenNib>()), "Ordinary counter is not a charge");
        bool Offer(RelicModel r) => (bool)AccessTools.Method(typeof(RelicPotluck),"CanOffer").Invoke(null,[r])!;
        foreach (var relic in ModelDb.AllRelics.Where(r => r.Rarity == MegaCrit.Sts2.Core.Entities.Relics.RelicRarity.Ancient))
            Check(!Offer(relic), "Ancient relic offered: " + relic.Id);
        Check(!Offer(ModelDb.Relic<FamilyJewels>()) && !Offer(ModelDb.Relic<PackageEnhancement>()), "Mod Ancient relics offered");
        Check(Offer(ModelDb.Relic<BurningBlood>()) && Offer(ModelDb.Relic<RingOfTheSnake>()), "Character starter relics excluded");
        var wax = ModelDb.Relic<PenNib>().ToMutable();
        wax.IsWax = true;
        Check(!Offer(wax), "Wax relic offered");
        wax.IsMelted = true;
        Check(!Offer(wax), "Melted wax relic offered");
        var first=(RelicPotluck)ModelDb.Event<RelicPotluck>().ToMutable();
        var second=(RelicPotluck)ModelDb.Event<RelicPotluck>().ToMutable();
        var field=AccessTools.Field(typeof(RelicPotluck),"_pickupTasks");
        Check(!ReferenceEquals(field.GetValue(first),field.GetValue(second)),"Pickup tasks shared by event clones");
        // A stale contribution overlay used to obscure chest voting and the exit.
        var overlay = new PotluckContributionView();
        var parent = new Godot.Control();
        parent.AddChild(overlay);
        AccessTools.Field(typeof(RelicPotluck), "_contributionUi").SetValue(first, overlay);
        first.OnRoomExit();
        Check(!overlay.Visible && overlay.GetParent() == null && overlay.IsQueuedForDeletion(),
            "Contribution overlay still covers the next phase");
        Check(overlay.ProcessMode == Godot.Node.ProcessModeEnum.Disabled,
            "Contribution overlay still processes input");
        first.OnRoomExit(); // Cleanup must also be safe after a completed trade.
        parent.Free();
        var chooser = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
        RunState.CreateForTest([chooser], seed: "POTLUCKREVISION");
        var pickups = (List<(Player Player, Task Task)>)field.GetValue(first)!;
        var pickup1 = new TaskCompletionSource();
        var pickup2 = new TaskCompletionSource();
        pickups.Add((chooser, pickup1.Task)); pickups.Add((chooser, pickup2.Task));
        Player[] Pending() => ((IEnumerable<Player>)AccessTools.Property(typeof(RelicPotluck), "PendingPickupPlayers").GetValue(first)!).ToArray();
        Check(Pending().SequenceEqual([chooser]), "Pickup notification omitted or duplicated a waiting player");
        pickup1.SetResult();
        Check(Pending().SequenceEqual([chooser]), "Pickup notification disappeared before all player effects finished");
        pickup2.SetResult();
        Check(Pending().Length == 0, "Pickup notification remained after player effects finished");
        var free = ModelDb.Relic<PenNib>().ToMutable();
        var paid = ModelDb.Relic<Strawberry>().ToMutable();
        chooser.AddRelicInternal(free);
        chooser.AddRelicInternal(paid);
        AccessTools.Property(typeof(EventModel), "Owner").SetValue(first, chooser);
        bool Select(RelicModel r) => (bool)AccessTools.Method(typeof(RelicPotluck), "TrySelectContribution").Invoke(first, [r])!;
        var hp = chooser.Creature.CurrentHp;
        Check(Select(free) && Select(paid) && Select(free), "Contribution cannot be revised");
        Check(chooser.Relics.Contains(free) && chooser.Relics.Contains(paid) && chooser.Creature.CurrentHp == hp,
            "Revising choices removed a relic or charged HP before lock");
        Check(ReferenceEquals(AccessTools.Property(typeof(RelicPotluck), "Selection").GetValue(first), free),
            "Selected relic does not reflect latest choice");
        AccessTools.Field(typeof(RelicPotluck), "_locked").SetValue(first, true);
        Check(!Select(paid), "Locked snapshot accepts late revisions");
        var pool=new RelicModel[]{ModelDb.Relic<Strawberry>(),ModelDb.Relic<PenNib>(),ModelDb.Relic<WingedBoots>(),ModelDb.Relic<FaxMachine>()};
        for(int n=2;n<=4;n++)
        for(int seed=0;seed<20;seed++)
        {
            var players=Enumerable.Range(0,n).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i+1)).ToArray();
            var run=RunState.CreateForTest(players,seed:"POTLUCK"+seed);
            var sync=new TreasureRoomRelicSynchronizer(run,players[0].NetId,null!,null!,new Rng((ulong)seed));
            AccessTools.Method(typeof(RelicPotluck),"InitializePool").Invoke(null,[sync,run,pool.Take(n).ToList()]);
            List<RelicPickingResult>? awards=null;
            sync.RelicsAwarded+=(results,finished)=>{Check(finished,"Potluck requires only one round");awards=results;};
            for(int i=0;i<n;i++) sync.OnPicked(players[i],seed%2==0?0:i, 0);
            Check(awards!=null&&sync.CurrentRelics==null,"Potluck did not finish");
            foreach(var player in players) Check(awards!.Count(a=>a.player==player)==1,"Player did not receive exactly one relic");
            Check(awards!.Where(a=>a.player!=null).Select(a=>a.relic).Distinct().Count()==n,"Potluck duplicated a contribution");
        }
        Godot.GD.Print("Relic Potluck classification, independent state, and 2–4-player native contest checks passed.");
    }
}
