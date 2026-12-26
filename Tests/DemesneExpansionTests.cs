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
    private void CheckDemesneExpansion()
    {
        Check(ModelDb.Card<DemesneExpansion>().Id.Entry == "DEMESNE_EXPANSION","Demesne Expansion console ID");
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
        {
            foreach (string path in new[]{"","big/"})
                Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/card_portraits/"+path+"demesne_expansion.png") != null,"Demesne Expansion portrait");
            var clip=Godot.GD.Load<Godot.AudioStreamMP3>("res://SpireFriends/effects/demesne_expansion/ghostly.mp3");
            Check(clip!=null && !clip.Loop && Math.Abs(clip.GetLength()-5.112)<.05,"Ghostly MP3 import");
        }
        var field=AccessTools.Field(typeof(CombatManager),"_turnState");
        var previous=field.GetValue(CombatManager.Instance);
        try
        {
            foreach (int count in new[]{2,3,4})
            foreach (bool upgraded in new[]{false,true})
            {
                var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun(i==count ? ModelDb.Character<Necrobinder>() : (CharacterModel)ModelDb.Character<Ironclad>(),UnlockState.all,(ulong)i)).ToList();
                var run=RunState.CreateForTest(players,seed:"DEMESNE");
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
                var card=combat.CreateCard<DemesneExpansion>(actor);
                actor.PlayerCombatState!.Hand.AddInternal(card);
                Check(!card.IsAllowedInRun(run) && !card.CanBeGeneratedInCombat && !card.CanBeGeneratedByModifiers && !card.ShouldShowInCardLibrary,"Demesne Expansion availability");
                if (upgraded) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
                Check(card.Type==CardType.Skill && card.Rarity==CardRarity.Ancient && card.EnergyCost.GetResolved()==1 && card.Keywords.Contains(CardKeyword.Exhaust),"Demesne Expansion stats");
                var play=new CardPlay{Card=card,Player=actor,Target=actor.Creature,ResultPile=PileType.Exhaust,Resources=default,IsAutoPlay=false,PlayIndex=0,PlayCount=1};
                ((Task)AccessTools.Method(typeof(DemesneExpansion),"OnPlay").Invoke(card,[new ThrowingPlayerChoiceContext(),play])!).GetAwaiter().GetResult();
                foreach(var player in players)
                {
                    var state=player.PlayerCombatState!;
                    var hand=state.Hand.Cards.OfType<MegaCrit.Sts2.Core.Models.Cards.Demesne>().Single();
                    Check(hand.Owner==player && hand.IsUpgraded==upgraded,"Demesne owner and upgrade");
                    Check(hand.Enchantment is MegaCrit.Sts2.Core.Models.Enchantments.Sown { Amount: 1 },"Generated Demesne missing Sown");
                    Check(card.Enchantment==null && !state.DiscardPile.Cards.Any(),"Unexpected enchantment or discard copy");
                }
            }
        }
        finally { field.SetValue(CombatManager.Instance,previous); }
        Godot.GD.Print("PASS: Demesne Expansion, 2-4 players, base and upgraded, Sown Demesne in each hand");
    }
}
