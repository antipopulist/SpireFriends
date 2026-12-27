using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using SpireFriends.SpireFriendsCode.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;

public partial class Runner
{
    private void CheckOstybound()
    {
        Check(ModelDb.Card<Ostybound>().Id.Entry == "OSTYBOUND", "Ostybound ID");
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
            foreach (string path in new[] { "", "big/" })
            {
                Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/card_portraits/" + path + "ostybound.png") != null,
                    "Ostybound portrait");
                Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/powers/" + path + "ostybound_power.png") != null,
                    "Ostybound icon");
            }
        var field=AccessTools.Field(typeof(CombatManager),"_turnState");
        var previous=field.GetValue(CombatManager.Instance);
        try
        {
            foreach (int count in new[]{2,3,4})
            foreach (bool upgraded in new[]{false,true})
            {
                var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
                players[^1] = Player.CreateForNewRun<Necrobinder>(UnlockState.all, (ulong)count);
                var run=RunState.CreateForTest(players,seed:"OSTYBOUND");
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
                var ally = players[0];
                var ctx = new ThrowingPlayerChoiceContext();
                void Link(Player from, Player to)
                {
                    var card = combat.CreateCard<Ostybound>(from);
                    from.PlayerCombatState!.Hand.AddInternal(card);
                    if (upgraded) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
                    Check(card.Type == CardType.Power && card.Rarity == CardRarity.Uncommon &&
                        card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Ostybound stats");
                    Check(card.EnergyCost.GetResolved() == 1 && card.TargetType == TargetType.AnyAlly &&
                        card.Keywords.Contains(CardKeyword.Innate) == upgraded, "Cost, targeting or Innate");
                    var play = new CardPlay { Card = card, Player = from, Target = to.Creature,
                        ResultPile = PileType.None, Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                    ((Task)AccessTools.Method(typeof(Ostybound), "OnPlay").Invoke(card, [ctx, play])!).GetAwaiter().GetResult();
                }
                void Summon(Player p, int n) => OstyCmd.Summon(ctx, p, n, null).GetAwaiter().GetResult();
                Link(actor, actor);
                Check(actor.Creature.GetPower<OstyboundPower>() == null, "Self link allowed");
                Link(actor, ally);
                Check(ally.Creature.GetPower<OstyboundPower>()?.Applier == actor.Creature, "Link source");
                Summon(actor, 4);
                Check(actor.Osty?.CurrentHp == 4 && ally.Osty?.CurrentHp == 4, "First mirrored Summon");
                Check(players.Skip(1).SkipLast(1).All(p => !p.IsOstyAlive), "Unlinked teammate received an Osty");
                Summon(ally, 2);
                Check(actor.Osty?.CurrentHp == 4 && ally.Osty?.CurrentHp == 6, "Link should be one-way");
                Link(ally, actor);
                Summon(actor, 3);
                Check(actor.Osty?.CurrentHp == 7 && ally.Osty?.CurrentHp == 9, "Reciprocal link echoed");
                Link(actor, ally);
                Summon(actor, 1);
                Check(actor.Osty?.CurrentHp == 8 && ally.Osty?.CurrentHp == 11, "Second link should stack");
                if (count > 2)
                {
                    Link(players[1], ally);
                    Summon(players[1], 3);
                    Check(ally.Osty?.CurrentHp == 14 && actor.Osty?.CurrentHp == 11, "Independent appliers and chain");
                }
            }
        }
        finally { field.SetValue(CombatManager.Instance, previous); }
    }
}
