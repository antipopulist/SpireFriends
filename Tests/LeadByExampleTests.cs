using MegaCrit.Sts2.Core.Context;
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
    private void CheckLeadByExample()
    {
        Check(ModelDb.Card<LeadByExample>().Id.Entry == "LEAD_BY_EXAMPLE", "Lead by Example ID");
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
            foreach (string path in new[] { "", "big/" })
                Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/card_portraits/" + path + "lead_by_example.png") != null,
                    "Lead by Example portrait");
        var field=AccessTools.Field(typeof(CombatManager),"_turnState");
        var previous=field.GetValue(CombatManager.Instance);
        var service = AccessTools.Field(typeof(RunManager), "<NetService>k__BackingField");
        var previousService = service.GetValue(RunManager.Instance);
        service.SetValue(RunManager.Instance, new MegaCrit.Sts2.Core.Multiplayer.NetReplayGameService(1));
        var oldId = LocalContext.NetId;
        try
        {
            LocalContext.NetId = 1;
            foreach (int count in new[]{2,3,4})
            foreach (bool upgraded in new[]{false,true})
            {
                var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
                players[^1]=Player.CreateForNewRun<Regent>(UnlockState.all,(ulong)count);
                var run=RunState.CreateForTest(players,seed:"LEADBYEXAMPLE");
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
                var card=combat.CreateCard<LeadByExample>(actor);
                actor.PlayerCombatState!.Hand.AddInternal(card);
                if (upgraded) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
                Check(card.Type == CardType.Skill && card.Rarity == CardRarity.Rare &&
                    card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Lead by Example stats");
                Check(card.EnergyCost.GetResolved() == 1 && card.Keywords.Contains(CardKeyword.Exhaust)
                    && card.TargetType == TargetType.AnyAlly, "Lead by Example costs and targeting");
                var ally = players[0].Creature;
                var context = new ThrowingPlayerChoiceContext();
                CardPlay Play(CardModel model) => new() { Card = model, Player = model.Owner, Target = ally,
                    ResultPile = PileType.Exhaust, Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                void Share() => ((Task)AccessTools.Method(typeof(LeadByExample), "OnPlay").Invoke(card,
                    [context, Play(card)])!).GetAwaiter().GetResult();
                Share();
                int charges = upgraded ? 3 : 2;
                var link = ally.Powers.OfType<ImitationLearningPower>().Single();
                Check(link.PlayerTarget == actor && link.Amount == charges, "Ally copies caster");
                Check(players.Skip(1).All(p => p.Creature.GetPower<ImitationLearningPower>() == null), "Only selected ally");
                void Trigger(CardModel model)
                {
                    var play = Play(model);
                    link.BeforeCardPlayed(play).GetAwaiter().GetResult();
                    link.AfterCardPlayed(context, play).GetAwaiter().GetResult();
                }
                Trigger(card);
                Trigger(combat.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Inflame>(players[0]));
                Check(link.Amount == charges, "Ignore Skills and other players' Powers");
                for (int i = 1; i <= charges; i++)
                {
                    Trigger(combat.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Inflame>(actor));
                    Check(ally.GetPower<StrengthPower>()?.Amount == 2*i, "Recipient auto-plays Inflame");
                    Check((ally.GetPower<ImitationLearningPower>()?.Amount ?? 0) == charges-i, "Charge spent");
                }
                Share();
                Share();
                Check(ally.Powers.OfType<ImitationLearningPower>().Single().Amount == 2*charges, "Same source stacks");
            }
        }
        finally
        {
            LocalContext.NetId = oldId;
            service.SetValue(RunManager.Instance, previousService);
            field.SetValue(CombatManager.Instance, previous);
        }
    }
}
