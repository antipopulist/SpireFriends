using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.TreasureRelicPicking;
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
    private void CheckLootOniUndo()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        foreach (var roomSize in new[] {new Vector2(1920,1080),new Vector2(1280,720),new Vector2(2560,1440)})
        {
            var room = new Control { Size=roomSize };
            AddChild(room);
            var panel = new Control { Size=new Vector2(900,580), Position=(roomSize-new Vector2(900,580))/2 };
            room.AddChild(panel);
            var button = new Button { Size=new Vector2(220,56) };
            panel.AddChild(button);
            LootOniUndo.PositionButton(panel,button);
            Check(button.GlobalPosition.IsEqualApprox(roomSize-new Vector2(260,96)),"Undo is not at the room's bottom-right edge");
            var banner=new Rect2(panel.GlobalPosition+new Vector2(130,-20),new Vector2(650,100));
            Check(!button.GetGlobalRect().Intersects(banner),"Undo overlaps the chest banner");
            room.Free();
        }
        var packet = new NetPickRelicAction { relicIndex = LootOniUndo.ResetSelection };
        var writer = new PacketWriter(); packet.Serialize(writer);
        var reader = new PacketReader(); reader.Reset(writer.Buffer);
        var received = new NetPickRelicAction(); received.Deserialize(reader);
        Check(received.relicIndex == LootOniUndo.ResetSelection, "Undo did not survive native packet serialization");
        for(int n=2;n<=4;n++)
        for(int owner=0;owner<n;owner++)
        for(int local=0;local<n;local++)
        for(int phase=0;phase<3;phase++)
        {
            var players=Enumerable.Range(0,n).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i+1)).ToArray();
            var run=RunState.CreateForTest(players,seed:"ONIUNDO");
            players[owner].AddRelicInternal(ModelDb.Relic<LootOni>().ToMutable());
            var sync=new TreasureRoomRelicSynchronizer(run,players[local].NetId,null!,null!,new Rng(2));
            var relics=new List<RelicModel>{ModelDb.Relic<Girya>(),ModelDb.Relic<LastingCandy>(),ModelDb.Relic<MiniatureTent>(),ModelDb.Relic<FriendlyFrog>(),ModelDb.Relic<Tentlet>()};
            typeof(TreasureRoomRelicSynchronizer).GetField("_currentRelics",flags)!.SetValue(sync,relics.ToList());
            var votes=(List<TreasureRoomRelicSynchronizer.PlayerVote>)typeof(TreasureRoomRelicSynchronizer).GetField("_votes",flags)!.GetValue(sync)!;
            foreach(var p in players) votes.Add(new());
            LootOniRules.Start(sync,players);
            List<RelicPickingResult>? awards=null;
            sync.RelicsAwarded+=(r, finished)=>awards=r;
            sync.OnPicked(players[owner],0, 0);
            if(phase==1) sync.OnPicked(players[owner],1, 0);
            if(phase==2) sync.OnPicked(players[owner],null, 0);
            if(owner==local)
            {
                LootOniRules.State(sync).UndoPending=true;
                typeof(TreasureRoomRelicSynchronizer).GetField("_predictedVote",flags)!.SetValue(sync,new TreasureRoomRelicSynchronizer.PlayerVote{index=1,voteReceived=true});
            }
            // Exercise the native received action, not just the reset helper.
            var action=(PickRelicAction)received.ToGameAction(players[owner]);
            action.TestSynchronizer=sync;
            ((Task)typeof(PickRelicAction).GetMethod("ExecuteAction",flags)!.Invoke(action,null)!).GetAwaiter().GetResult();
            Check(!LootOniRules.State(sync).FirstPicks.ContainsKey(players[owner].NetId),"Undo retained free choice");
            Check(!votes[owner].voteReceived && votes[owner].index==null,"Undo retained second vote/skip");
            Check(awards==null && sync.CurrentRelics!=null,"Undo ended chest voting");
            if(owner==local)
            {
                Check(!LootOniRules.State(sync).UndoPending,"Undo input remained locked");
                Check(!sync.GetPlayerVote(players[owner]).voteReceived,"Undo retained local predicted vote");
            }
            // Duplicate/late reset before a new click is harmless.
            sync.OnPicked(players[owner],LootOniUndo.ResetSelection, 0);
            sync.OnPicked(players[owner],2, 0);
            sync.OnPicked(players[owner],1, 0);
            int outsider=(owner+1)%n;
            sync.OnPicked(players[outsider],LootOniUndo.ResetSelection, 0);
            Check(!votes[outsider].voteReceived,"Non-owner reset was accepted as a vote");
            for(int i=0;i<n;i++) if(i!=owner) sync.OnPicked(players[i],null, 0);
            Check(awards!=null && awards.Count(r=>r.player==players[owner])==2,"Repicking after Undo lost awards");
            Check(!awards!.Any(r=>r.player==players[owner] && r.relic==relics[0]),"Undone relic was awarded");
            sync.OnPicked(players[owner],LootOniUndo.ResetSelection, 0);
            Check(sync.CurrentRelics==null,"Late Undo reopened an awarded chest");
        }
        GD.Print("PASS: Loot Oni Undo native packet/action, all 2-4 player seats, both picks, skip, predictions, repicking and late resets.");
    }
}
