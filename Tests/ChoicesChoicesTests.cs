using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;

public partial class Runner
{
    private void CheckChoicesChoices()
    {
        var type=typeof(ChoicesChoices).Assembly.GetType("SpireFriends.SpireFriendsCode.Cards.ChoicesConstellation")!;
        var orbit=AccessTools.Method(type,"Orbit").CreateDelegate<Func<float,float>>();
        var sample=AccessTools.Method(type,"Sample").CreateDelegate<Func<float,int,int,int,Godot.Vector2,Godot.Vector2,(Godot.Vector2 pos,float scale)>>();
        Check(orbit(0)==0 && Math.Abs(orbit(1.58f)-Math.PI*4)<.001,"Two orbits");
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
        {
            foreach (string path in new[]{"","big/"})
                Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/card_portraits/"+path+"choices_choices.png") != null,"Choices portrait");
            Check(Godot.GD.Load<Godot.Texture2D>("res://images/ui/combat/energy_star.png") != null,"Regent Star icon");
            var node=(Godot.Node2D)Activator.CreateInstance(type)!;
            var layer=new Godot.Control();
            AddChild(layer);
            layer.AddChild(node);
            try
            {
                AccessTools.Method(type,"Start").Invoke(node,[new Godot.Control[]{layer,layer},2,1f]);
                var audio=node.GetChild<Godot.AudioStreamPlayer>(0);
                Check(audio.Stream is {} clip && clip.GetLength()>1.6 && clip.GetLength()<1.75,"Angel Reveal length "+audio.Stream.GetLength());
                node._Process(2.16);
                Check(!node.Visible && node.IsQueuedForDeletion(),"Constellation cleanup");
            }
            finally { layer.Free(); }
        }
        var field=AccessTools.Field(typeof(CombatManager),"_turnState");
        var previous=field.GetValue(CombatManager.Instance);
        try
        {
            foreach (int count in new[]{2,3,4})
            foreach (bool upgraded in new[]{false,true})
            {
                var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Regent>(UnlockState.all,(ulong)i)).ToList();
                var run=RunState.CreateForTest(players,seed:"CHOICES");
                var combat=new CombatState(runState:run);
                foreach (var p in players) { combat.AddPlayer(p); p.ResetCombatState(); }
                var turn=Activator.CreateInstance(field.FieldType,new object[]{combat});
                field.FieldType.GetProperty("IsInProgress")!.SetValue(turn,true);
                field.SetValue(CombatManager.Instance,turn);
                var enemy=new Creature((MonsterModel)ModelDb.Monster<FuzzyWurmCrawler>().ToMutable(),CombatSide.Enemy,null);
                AccessTools.Method(typeof(CombatState),"AttachCreature").Invoke(combat,[enemy]);
                enemy.SetCurrentHpInternal(100);
                combat.AddCreature(enemy);
                var actor=players.Last();
                var card=combat.CreateCard<ChoicesChoices>(actor);
                actor.PlayerCombatState!.Hand.AddInternal(card);
                Check(!card.IsAllowedInRun(run) && !card.CanBeGeneratedInCombat && !card.CanBeGeneratedByModifiers && !card.ShouldShowInCardLibrary,"Choices, Choices availability");
                if (upgraded) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
                Check(card.Type==CardType.Skill && card.Rarity==CardRarity.Ancient && card.CurrentStarCost==3 && card.EnergyCost.GetResolved()==0 && card.Keywords.Contains(CardKeyword.Exhaust),"Choices, Choices stats");
                var play=new CardPlay{Card=card,Player=actor,Target=actor.Creature,ResultPile=PileType.Exhaust,Resources=default,IsAutoPlay=false,PlayIndex=0,PlayCount=1};
                ((Task)AccessTools.Method(typeof(ChoicesChoices),"OnPlay").Invoke(card,[new ThrowingPlayerChoiceContext(),play])!).GetAwaiter().GetResult();
                int plays=upgraded?3:2;
                var size=new Godot.Vector2(1920,1080);
                var positions=new HashSet<Godot.Vector2>();
                for(int i=0;i<count*plays;i++)
                {
                    var target=new Godot.Vector2(150+300*(i/plays),720);
                    Check(sample(0,i,count*plays,plays,size,target).pos.Y<0,"Stars enter from above");
                    var point=sample(1,i,count*plays,plays,size,target).pos;
                    Check(Math.Abs(point.DistanceTo(size/2)-size.Y*.18f)<.1f,"Compact orbit radius");
                    positions.Add(point);
                    var final=sample(2.14f,i,count*plays,plays,size,target);
                    Check(final.pos.DistanceTo(target)<.01f && final.scale==0,"Star destination");
                }
                Check(positions.Count==count*plays,"Distinct stars");
                foreach (var player in players)
                {
                    var next=combat.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Adrenaline>(player);
                    player.PlayerCombatState!.Hand.AddInternal(next);
                    Check(Hook.ModifyCardPlayCount(combat,next,1,player.Creature,out var modifiers)==plays,"Wrong next card play count");
                    Check(Hook.ModifyCardPlayCount(combat,next,2,player.Creature,out _)==plays+1,"Lost existing replay");
                    Hook.AfterModifyingCardPlayCount(combat,next,modifiers).GetAwaiter().GetResult();
                    Check(Hook.ModifyCardPlayCount(combat,next,1,player.Creature,out _)==1,"Buff not consumed");
                }
            }
        }
        finally { field.SetValue(CombatManager.Instance,previous); }
        Godot.GD.Print("PASS: Choices, Choices, 2-4 players, base and upgraded, native replay hooks and star paths");
    }
}
