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
    private void CheckShieldWall()
    {
        Check(ModelDb.Card<ShieldWall>().Id.Entry == "SHIELD_WALL","Shield Wall console ID");
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
        {
            if (!Godot.ResourceLoader.Exists("res://images/ui/combat/block.png"))
            {
                var gamePack = Environment.GetEnvironmentVariable("SPIREFRIENDS_GAME_PACK")
                    ?? "D:/SteamLibrary/steamapps/common/Slay the Spire 2/SlayTheSpire2.pck";
                Check(Godot.ProjectSettings.LoadResourcePack(gamePack, false), "Load game pack for Block icon");
            }
            var type = typeof(ShieldWall).Assembly.GetType("SpireFriends.SpireFriendsCode.Cards.ShieldWallEffect")!;
            var effect = (Godot.Node2D)Activator.CreateInstance(type)!;
            var layer = new Godot.Control();
            AddChild(layer);
            layer.AddChild(effect);
            try
            {
                AccessTools.Method(type,"Start").Invoke(effect,[1f]);
                var audio = effect.GetChild<Godot.AudioStreamPlayer>(3);
                Check(audio.Stream is Godot.AudioStreamMP3 clip && !clip.Loop && clip.GetLength()>0,"Shield sound");
                foreach (string path in new[]{"","big/"})
                    Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/card_portraits/"+path+"shield_wall.png") != null,"Shield Wall portrait");
                var cue = AccessTools.Field(type,"_cue");
                for (int i=0;i<4;i++)
                {
                    effect._Process(.16);
                    Check((int)cue.GetValue(effect)! == i+1,"Shield Wall sound timing");
                    if (i<3) Check(effect.GetChild<Godot.Sprite2D>(i).Texture?.ResourcePath=="res://images/ui/combat/block.png" && effect.GetChild<Godot.Sprite2D>(i).Modulate.A==1,"Shield arrival");
                }
                effect._Process(1.2);
                Check(effect.Modulate.A is >0 and <1,"Shield Wall fade");
                effect._Process(.4);
                Check(!effect.Visible,"Shield Wall ended");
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
                var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
                var run=RunState.CreateForTest(players,seed:"SHIELDWALL");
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
                var card=combat.CreateCard<ShieldWall>(actor);
                actor.PlayerCombatState!.Hand.AddInternal(card);
                Check(!card.IsAllowedInRun(run) && !card.CanBeGeneratedInCombat && !card.CanBeGeneratedByModifiers && !card.ShouldShowInCardLibrary,"Shield Wall availability");
                if (upgraded) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
                Check(card.Type==CardType.Skill && card.Rarity==CardRarity.Ancient && card.EnergyCost.GetResolved()==(upgraded?2:3) && card.Keywords.Contains(CardKeyword.Exhaust),"Shield Wall stats");
                int[] amounts = Enumerable.Range(0,count).Select(i=>i*4+(upgraded?1:0)).ToArray();
                for(int i=0;i<count;i++) AccessTools.Method(typeof(Creature),"GainBlockInternal").Invoke(players[i].Creature,[(decimal)amounts[i]]);
                var play=new CardPlay{Card=card,Player=actor,Target=actor.Creature,ResultPile=PileType.Exhaust,Resources=default,IsAutoPlay=false,PlayIndex=0,PlayCount=1};
                ((Task)AccessTools.Method(typeof(ShieldWall),"OnPlay").Invoke(card,[new ThrowingPlayerChoiceContext(),play])!).GetAwaiter().GetResult();
                for(int i=0;i<count;i++)
                {
                    var creature=players[i].Creature;
                    Check(creature.Block==amounts[i],"Shield Wall changed existing Block");
                    Check(creature.GetPower<BarricadePower>() != null,"Missing Barricade");
                    for(int round=0;round<3;round++)
                        Check(!Hook.ShouldClearBlock(combat,creature,out var source) && source is BarricadePower,"Block would clear");
                }
                Check(Hook.ShouldClearBlock(combat,enemy,out _),"Shield Wall affected enemy");
            }
        }
        finally { field.SetValue(CombatManager.Instance,previous); }
        Godot.GD.Print("PASS: Shield Wall, 2-4 players, base and upgraded, native Barricade");
    }
}
