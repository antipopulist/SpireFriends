using MegaCrit.Sts2.Core.Models.Cards;
using SpireFriends.SpireFriendsCode.Powers;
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
    private void CheckGrandFestival()
    {
        Check(ModelDb.Card<GrandFestival>().Id.Entry == "GRAND_FESTIVAL","Grand Festival console ID");
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
        {
            foreach (string path in new[]{"","big/"})
                Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/card_portraits/"+path+"grand_festival.png") != null,"Grand Festival portrait");
            foreach (string path in new[]{"","big/"})
                Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/powers/"+path+"festival_power.png") != null,"Festival icon");
            var fanfare = Godot.GD.Load<Godot.AudioStreamWav>("res://SpireFriends/effects/grand_festival/fanfare.wav");
            Check(fanfare != null && fanfare.LoopMode == Godot.AudioStreamWav.LoopModeEnum.Disabled &&
                fanfare.GetLength() is > 1 and < 1.8, "Festival fanfare fits trumpet animation");
            var layer=new Godot.Control();
            AddChild(layer);
            try
            {
                var effect=(Godot.Node2D)Activator.CreateInstance(typeof(GrandFestival).Assembly.GetType("SpireFriends.SpireFriendsCode.Cards.FestivalTrumpets")!)!;
                layer.AddChild(effect);
                var left=effect.GetChild<Godot.Sprite2D>(0);
                var right=effect.GetChild<Godot.Sprite2D>(1);
                Check(left.Position.X<0 && right.FlipH && !left.FlipH,"Trumpet entrance");
                var x=right.Position.X;
                effect._Process(.43);
                Check(left.Position.X>0 && right.Position.X<x && left.Texture!=null,"Trumpets visible");
                Check(left.Material is Godot.CanvasItemMaterial { BlendMode: Godot.CanvasItemMaterial.BlendModeEnum.Add } && left.Modulate.A is >0 and <1, "Translucent additive trumpet glow");
                Check(effect.GetChildCount()==6, "Three trumpets per side");
                for (int i=0; i<6; i+=2)
                {
                    var a=effect.GetChild<Godot.Sprite2D>(i);
                    var b=effect.GetChild<Godot.Sprite2D>(i+1);
                    float halfWidth=a.Texture.GetWidth()*a.Scale.X*.5f*Godot.Mathf.Cos(a.Rotation);
                    float screen=effect.GetViewportRect().Size.X;
                    Check(a.Position.X>0 && a.Position.X<halfWidth && b.Position.X<screen &&
                        b.Position.X+halfWidth>screen && a.Position.Y==b.Position.Y && !a.FlipH && b.FlipH,
                        "Mirrored trumpet pair stays tucked in at peak");
                    if (i>0) Check(a.Position.Y>effect.GetChild<Godot.Sprite2D>(i-2).Position.Y,"Separate trumpet rows");
                }
                effect._Process(1);
                Check(effect.Modulate.A is >0 and <1,"Trumpets fading");
                effect._Process(.5);
                Check(effect.IsQueuedForDeletion(),"Trumpets cleanup");
            }
            finally {layer.Free();}
        }
        var field=AccessTools.Field(typeof(CombatManager),"_turnState");
        var previous=field.GetValue(CombatManager.Instance);
        try
        {
            foreach (int count in new[]{2,3,4})
            foreach (bool upgraded in new[]{false,true})
            {
                var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun(i==count ? ModelDb.Character<Fool>() : (CharacterModel)ModelDb.Character<Ironclad>(),UnlockState.all,(ulong)i)).ToList();
                var run=RunState.CreateForTest(players,seed:"FESTIVAL");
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
                var card=combat.CreateCard<GrandFestival>(actor);
                actor.PlayerCombatState!.Hand.AddInternal(card);
                Check(!card.IsAllowedInRun(run) && !card.CanBeGeneratedInCombat && !card.CanBeGeneratedByModifiers && !card.ShouldShowInCardLibrary,"Grand Festival availability");
                if (upgraded) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
                Check(card.Type==CardType.Skill && card.Rarity==CardRarity.Ancient && card.EnergyCost.GetResolved()==(upgraded?0:1) && card.Keywords.Contains(CardKeyword.Exhaust),"Grand Festival stats");
                var play=new CardPlay{Card=card,Player=actor,Target=actor.Creature,ResultPile=PileType.Exhaust,Resources=default,IsAutoPlay=false,PlayIndex=0,PlayCount=1};
                ((Task)AccessTools.Method(typeof(GrandFestival),"OnPlay").Invoke(card,[new ThrowingPlayerChoiceContext(),play])!).GetAwaiter().GetResult();
                foreach(var player in players)
                {
                    var state=player.PlayerCombatState!;
                    var hand=state.Hand.Cards.OfType<Joy>().Single();
                    var discard=state.DiscardPile.Cards.OfType<Joy>().Single();
                    Check(hand!=discard && hand.Owner==player && discard.Owner==player && !hand.IsUpgraded && !discard.IsUpgraded,"Joy gifts");
                    Check(player.Creature.GetPower<FestivalPower>()!=null,"Missing Festival");
                    void Draw(CardModel drawn,bool turnDraw,bool convert)
                    {
                        state.Hand.AddInternal(drawn);
                        int before=state.Hand.Cards.OfType<Joy>().Count();
                        Hook.AfterCardDrawn(combat,new ThrowingPlayerChoiceContext(),drawn,turnDraw).GetAwaiter().GetResult();
                        Check(state.Hand.Cards.Contains(drawn)!=convert && state.Hand.Cards.OfType<Joy>().Count()==before+(convert?1:0),"Festival conversion "+drawn.Id);
                    }
                    Draw(combat.CreateCard<Wound>(player),true,true);
                    Draw(combat.CreateCard<Injury>(player),false,true);
                    Draw(combat.CreateCard<AscendersBane>(player),true,true);
                    Draw(combat.CreateCard<FranticEscape>(player),false,false);
                    Draw(combat.CreateCard<Adrenaline>(player),true,false);
                }
            }
        }
        finally { field.SetValue(CombatManager.Instance,previous); }
        Godot.GD.Print("PASS: Grand Festival, 2-4 players, base and upgraded, Joy gifts, Status and Curse transforms, Frantic Escape exemption");
    }
}
