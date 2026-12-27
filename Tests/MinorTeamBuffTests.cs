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
    private void CheckMinorTeamBuff()
    {
        Check(ModelDb.Card<MinorTeamBuff>().Id.Entry == "MINOR_TEAM_BUFF", "Minor Team Buff ID");
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
            foreach (string path in new[] { "", "big/" })
                Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/card_portraits/" + path + "minor_team_buff.png") != null,
                    "Minor Team Buff portrait");
        var field=AccessTools.Field(typeof(CombatManager),"_turnState");
        var previous=field.GetValue(CombatManager.Instance);
        try
        {
            foreach (int count in new[]{2,3,4})
            foreach (bool upgraded in new[]{false,true})
            {
                var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
                var run=RunState.CreateForTest(players,seed:"MINORTEAMBUFF");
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
                var card=combat.CreateCard<MinorTeamBuff>(actor);
                actor.PlayerCombatState!.Hand.AddInternal(card);
                if (upgraded) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
                Check(card.Type == CardType.Power && card.Rarity == CardRarity.Uncommon &&
                    card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Minor Team Buff stats");
                Check(card.EnergyCost.GetResolved() == 1 && card.Keywords.Contains(CardKeyword.Innate) == upgraded,
                    "Only upgrade should be Innate");
                if (count == 4) players[0].Creature.SetCurrentHpInternal(0);
                var play = new CardPlay { Card = card, Player = actor, Target = actor.Creature,
                    ResultPile = PileType.None, Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                ((Task)AccessTools.Method(typeof(MinorTeamBuff), "OnPlay").Invoke(card,
                    [new ThrowingPlayerChoiceContext(), play])!).GetAwaiter().GetResult();
                foreach (var c in players.Select(p => p.Creature).Append(enemy))
                {
                    int expected = c == enemy || !c.IsAlive ? 0 : 1;
                    Check((c.GetPower<StrengthPower>()?.Amount ?? 0) == expected, "Team Strength");
                    Check((c.GetPower<DexterityPower>()?.Amount ?? 0) == expected, "Team Dexterity");
                    Check((c.GetPower<FocusPower>()?.Amount ?? 0) == expected, "Team Focus");
                }
            }
        }
        finally { field.SetValue(CombatManager.Instance, previous); }
    }
}
