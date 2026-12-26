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
    private void CheckTeamTimeWarp()
    {
        Check(ModelDb.Card<TeamTimeWarp>().Id.Entry == "TEAM_TIME_WARP", "Team Time Warp console ID");
        Check(new ModelId("CARD", "SPIREFRIENDS-TIME_WARP").Entry == "SPIREFRIENDS-TEAM_TIME_WARP", "Old Time Warp save ID");
        var clockType = typeof(TeamTimeWarp).Assembly.GetType("SpireFriends.SpireFriendsCode.Cards.TeamTimeWarpClock")!;
        var frame = AccessTools.Method(clockType,"Frame").CreateDelegate<Func<float,(float Height,float Rotation,float Alpha,float Flash)>>();
        Check(frame(0).Height==0 && frame(.55f).Height>.7f && frame(1).Height==.7f, "Clock rise and settle");
        Check(frame(.1f).Flash>.95f && frame(1).Flash==0 && frame(1).Alpha==1 && frame(1.5f).Alpha==.5f && frame(2).Alpha==0, "Clock and edge fade");
        Check(Math.Abs(frame(2).Rotation-4*Math.PI)<.001,"Clock rotation");
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") is { } pack)
        {
            Check(Godot.ProjectSettings.LoadResourcePack(pack, false),"Load mod pack");
            var layer = new Godot.Control();
            AddChild(layer);
            try
            {
                var clock=(Godot.Node2D)Activator.CreateInstance(clockType)!;
                layer.AddChild(clock);
                AccessTools.Method(clockType,"Start").Invoke(clock,[.00001f]);
                clock._Process(.5);
                var icon=clock.GetChild<Godot.Sprite2D>(1);
                var audio=clock.GetChild<Godot.AudioStreamPlayer>(2);
                Check(icon.Texture.GetWidth()==128 && icon.Texture.GetHeight()==128 && clock.GetChild(0).GetChildCount()==4,"Clock or border missing");
                Check(audio.Stream is Godot.AudioStreamOggVorbis clip && !clip.Loop && Math.Abs(clip.GetLength()-1.53)<.02, "Team Time Warp OGG import");
                audio.Stop();
                audio.Stream = null;
                clock._Process(1);
                Check(icon.Modulate.A==.5f && clock.GetChild<Godot.Node2D>(0).Modulate.A==0,"Clock node animation");
                Godot.GD.Print("PASS: Team Time Warp pack, 128px clock, 4 edges, fades, non-looping 1.53s sound");
            }
            finally { layer.Free(); }
        }
        var type = typeof(TeamTimeWarp).Assembly.GetType("SpireFriends.SpireFriendsCode.Patches.TeamTimeWarpIntents")!;
        var display = AccessTools.Method(type,"Display").CreateDelegate<Func<IReadOnlyList<AbstractIntent>,ICombatState,IReadOnlyList<AbstractIntent>>>();
        foreach (int count in new[]{2,3,4})
        foreach (int copies in new[]{1,2})
        {
            var players = Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Defect>(UnlockState.all,(ulong)i)).ToList();
            var run = RunState.CreateForTest(players,seed:"TIMEWARP");
            var combat = new CombatState(runState:run);
            foreach(var p in players){combat.AddPlayer(p);p.ResetCombatState();}
            var actor=players.Last();
            var card=combat.CreateCard<TeamTimeWarp>(actor);
            Check(card.Type==CardType.Skill && card.Rarity==CardRarity.Ancient && card.EnergyCost.GetResolved()==4,"Team Time Warp stats");
            Check(!card.IsAllowedInRun(run) && !card.CanBeGeneratedInCombat && !card.CanBeGeneratedByModifiers && !card.ShouldShowInCardLibrary,"Team Time Warp availability");
            Check(card.Keywords.Contains(CardKeyword.Exhaust),"Team Time Warp exhaust");
            if(copies==2) {card.UpgradeInternal();card.FinalizeUpgradeInternal();Check(card.EnergyCost.GetResolved()==3 && card.Keywords.Contains(CardKeyword.Exhaust),"Team Time Warp+");}
            var field=AccessTools.Field(typeof(CombatManager),"_turnState");
            var previous=field.GetValue(CombatManager.Instance);
            var turn=Activator.CreateInstance(field.FieldType,new object[]{combat});
            field.FieldType.GetProperty("IsInProgress")!.SetValue(turn,true);
            field.SetValue(CombatManager.Instance,turn);
            try
            {
                var enemy=new Creature((MonsterModel)ModelDb.Monster<FuzzyWurmCrawler>().ToMutable(),CombatSide.Enemy,null);
                AccessTools.Method(typeof(CombatState),"AttachCreature").Invoke(combat,[enemy]);
                enemy.SetCurrentHpInternal(100);
                combat.AddCreature(enemy);
                var original = new AbstractIntent[]{ new DefendIntent() };
                var play=new CardPlay{Card=card,Player=actor,Target=actor.Creature,ResultPile=PileType.Exhaust,Resources=default,IsAutoPlay=false,PlayIndex=0,PlayCount=1};
                for(int i=0;i<copies;i++)
                    ((Task)AccessTools.Method(typeof(TeamTimeWarp),"OnPlay").Invoke(card,[new ThrowingPlayerChoiceContext(),play])!).GetAwaiter().GetResult();
                for(int i=copies;i>0;i--)
                {
                    Check(display(original,combat).Single() is StunIntent,"Missing Stunned display");
                    foreach(var p in players)
                    {
                        Check(p.Creature.GetPower<ExtraTurnPower>()?.Amount==i,"Missing extra turn");
                        Check(Hook.ShouldTakeExtraTurn(combat,p,out var source),"Extra turn declined");
                        Hook.AfterTakingExtraTurn(combat,p,source!).GetAwaiter().GetResult();
                    }
                    Hook.BeforeSideTurnStart(combat,CombatSide.Player,players.Select(p=>p.Creature).ToList()).GetAwaiter().GetResult();
                }
                Check(ReferenceEquals(display(original,combat),original),"Enemy intent not restored");
                Check(players.All(p=>!Hook.ShouldTakeExtraTurn(combat,p,out _)),"Extra turn repeated");
            }
            finally {field.SetValue(CombatManager.Instance,previous);}
        }
        Godot.GD.Print("PASS: Team Time Warp, 2-4 players, native extra turns, stacking and intent restoration");
    }
}
