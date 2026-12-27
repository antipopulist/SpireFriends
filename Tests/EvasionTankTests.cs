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
    private void CheckEvasionTank()
    {
        Check(ModelDb.Card<EvasionTank>().Id.Entry == "EVASION_TANK", "Evasion Tank ID");
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
            foreach (string path in new[] { "", "big/" })
                Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/card_portraits/" + path + "evasion_tank.png") != null,
                    "Evasion Tank portrait");
        var field=AccessTools.Field(typeof(CombatManager),"_turnState");
        var previous=field.GetValue(CombatManager.Instance);
        // Guarded resolves the protecting player's name through the platform service.
        var service = AccessTools.Field(typeof(RunManager), "<NetService>k__BackingField");
        var previousService = service.GetValue(RunManager.Instance);
        service.SetValue(RunManager.Instance, new MegaCrit.Sts2.Core.Multiplayer.NetReplayGameService(1));
        try
        {
            foreach (int count in new[]{2,3,4})
            foreach (bool upgraded in new[]{false,true})
            {
                var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
                players[^1] = Player.CreateForNewRun<Silent>(UnlockState.all, (ulong)count);
                var run=RunState.CreateForTest(players,seed:"EVASIONTANK");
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
                var card=combat.CreateCard<EvasionTank>(actor);
                actor.PlayerCombatState!.Hand.AddInternal(card);
                if (upgraded) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
                Check(card.Type == CardType.Power && card.Rarity == CardRarity.Rare &&
                    card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Evasion Tank stats");
                Check(card.EnergyCost.GetResolved() == 2 && card.TargetType == TargetType.Self, "Evasion Tank cost or target");
                if (count == 4) players[0].Creature.SetCurrentHpInternal(0);
                var play = new CardPlay { Card = card, Player = actor, Target = actor.Creature,
                    ResultPile = PileType.None, Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                ((Task)AccessTools.Method(typeof(EvasionTank), "OnPlay").Invoke(card,
                    [new ThrowingPlayerChoiceContext(), play])!).GetAwaiter().GetResult();
                foreach (var c in players.Select(p => p.Creature).Append(enemy))
                {
                    bool self = c == actor.Creature;
                    Check((c.GetPower<TankPower>() != null) == self, "Only the Silent should tank");
                    Check((c.GetPower<GuardedPower>() != null) == (!self && c != enemy && c.IsAlive), "Guarded recipients");
                    Check((c.GetPower<DexterityPower>()?.Amount ?? 0) == (self ? (upgraded ? 3 : 2) : 0), "Evasion Tank Dexterity");
                }
            }
        }
        finally
        {
            service.SetValue(RunManager.Instance, previousService);
            field.SetValue(CombatManager.Instance, previous);
        }
    }
}
