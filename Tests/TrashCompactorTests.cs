using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;

public partial class Runner
{
    private void CheckTrashCompactor()
    {
        Check(ModelDb.Card<TrashCompactor>().Id.Entry == "TRASH_COMPACTOR", "Trash Compactor ID");
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
            foreach (string path in new[] { "", "big/" })
                Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/card_portraits/" + path + "trash_compactor.png") != null,
                    "Trash Compactor portrait");
        var field=AccessTools.Field(typeof(CombatManager),"_turnState");
        var previous=field.GetValue(CombatManager.Instance);
        try
        {
            foreach (int count in new[]{2,3,4})
            foreach (bool upgraded in new[]{false,true})
            {
                var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
                players[^1]=Player.CreateForNewRun<Defect>(UnlockState.all,(ulong)count);
                var run=RunState.CreateForTest(players,seed:"TRASHCOMPACTOR");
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
                var card=combat.CreateCard<TrashCompactor>(actor);
                actor.PlayerCombatState!.Hand.AddInternal(card);
                if (upgraded) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
                Check(card.Type == CardType.Skill && card.Rarity == CardRarity.Uncommon &&
                    card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Trash Compactor stats");
                Check(card.EnergyCost.GetResolved() == (upgraded ? 0 : 1) && card.TargetType == TargetType.AnyAlly,
                    "Trash Compactor cost and targeting");
                var ally = players[0].PlayerCombatState!;
                var self = actor.PlayerCombatState!;
                foreach (var pile in new[] { ally.Hand, ally.DrawPile, ally.DiscardPile })
                {
                    pile.AddInternal(combat.CreateCard<Dazed>(players[0]));
                    pile.AddInternal(combat.CreateCard<Injury>(players[0]));
                    pile.AddInternal(combat.CreateCard<FranticEscape>(players[0]));
                    pile.AddInternal(combat.CreateCard<Inflame>(players[0]));
                }
                ally.ExhaustPile.AddInternal(combat.CreateCard<Injury>(players[0]));
                foreach (var p in players.Skip(1))
                    p.PlayerCombatState!.Hand.AddInternal(combat.CreateCard<Injury>(p));

                void Compact(Player player)
                {
                    var play = new CardPlay { Card = card, Player = actor, Target = player.Creature,
                        ResultPile = PileType.Discard, Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                    ((Task)AccessTools.Method(typeof(TrashCompactor), "OnPlay").Invoke(card,
                        [new ThrowingPlayerChoiceContext(), play])!).GetAwaiter().GetResult();
                }
                Compact(actor);
                Check(self.DiscardPile.Cards.Count == 0, "Cannot target self");
                Compact(players[0]);
                Check(ally.ExhaustPile.Cards.Count == 7, "Six cards exhausted");
                foreach (var pile in new[] { ally.Hand, ally.DrawPile, ally.DiscardPile })
                    Check(pile.Cards.Count == 2 && pile.Cards[0] is FranticEscape && pile.Cards[1] is Inflame,
                        "Frantic Escape and ordinary cards stay in place");
                Check(players.Skip(1).All(p => p.PlayerCombatState!.Hand.Cards.Any(c => c is Injury)), "Others unaffected");
                Check(self.DiscardPile.Cards.Count == 6 && self.DiscardPile.Cards.All(c => c is Dazed && c.Owner == actor),
                    "One Dazed per exhaust in caster discard");
                Compact(players[0]);
                Check(self.DiscardPile.Cards.Count == 6, "No Dazed without eligible cards");
            }
        }
        finally { field.SetValue(CombatManager.Instance, previous); }
    }
}
