using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;

public partial class Runner
{
    private void CheckGreaterReflect()
    {
        Check(ModelDb.Card<GreaterReflect>().Id.Entry == "GREATER_REFLECT", "Greater Reflect ID");
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
            foreach (string path in new[] { "", "big/" })
                Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/card_portraits/" + path + "greater_reflect.png") != null,
                    "Greater Reflect portrait");
        var field=AccessTools.Field(typeof(CombatManager),"_turnState");
        var previous=field.GetValue(CombatManager.Instance);
        try
        {
            foreach (int count in new[]{2,3,4})
            foreach (bool upgraded in new[]{false,true})
            {
                var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
                players[^1]=Player.CreateForNewRun<Regent>(UnlockState.all,(ulong)count);
                var run=RunState.CreateForTest(players,seed:"GREATERREFLECT");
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
                var card=combat.CreateCard<GreaterReflect>(actor);
                actor.PlayerCombatState!.Hand.AddInternal(card);
                if (upgraded) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
                Check(card.Type == CardType.Skill && card.Rarity == CardRarity.Uncommon &&
                    card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Greater Reflect stats");
                Check(card.EnergyCost.GetResolved() == 2 && card.CurrentStarCost == 4 && card.GainsBlock,
                    "Greater Reflect costs and Block flag");
                if (count == 4) players[0].Creature.SetCurrentHpInternal(0);
                var play = new CardPlay { Card = card, Player = actor, Target = actor.Creature,
                    ResultPile = PileType.Discard, Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                ((Task)AccessTools.Method(typeof(GreaterReflect), "OnPlay").Invoke(card,
                    [new ThrowingPlayerChoiceContext(), play])!).GetAwaiter().GetResult();
                foreach (var c in players.Select(p => p.Creature).Append(enemy))
                {
                    int expected = c == enemy || !c.IsAlive ? 0 : 1;
                    Check(c.Block == expected * (upgraded ? 20 : 15), "Greater Reflect Block");
                    Check((c.GetPower<ReflectPower>()?.Amount ?? 0) == expected, "Reflect targets");
                }
                var team = players.Select(p => p.Creature).Where(c => c.IsAlive).ToArray();
                foreach (var c in team)
                {
                    var reflect = c.GetPower<ReflectPower>()!;
                    reflect.AfterSideTurnStart(CombatSide.Enemy, [enemy], combat).GetAwaiter().GetResult();
                    Check(c.GetPower<ReflectPower>() != null, "Reflect lasts through enemy turn");
                    reflect.AfterSideTurnStart(CombatSide.Player, team, combat).GetAwaiter().GetResult();
                    Check(c.GetPower<ReflectPower>() == null, "Reflect expires next turn");
                }
            }
        }
        finally { field.SetValue(CombatManager.Instance, previous); }
    }
}
