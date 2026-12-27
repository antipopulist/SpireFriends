using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Monsters;
using SpireFriends.SpireFriendsCode.Powers;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;

public partial class Runner
{
    private void CheckCannonBall()
    {
        var field = AccessTools.Field(typeof(CombatManager), "_turnState");
        var previous = field.GetValue(CombatManager.Instance);
        try
        {
            foreach (int count in new[] { 2, 3, 4 })
            foreach (bool upgraded in new[] { false, true })
            {
                var players = Enumerable.Range(1, count).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)).ToList();
                var run = RunState.CreateForTest(players, seed: "CANNON");
                var combat = new CombatState(runState: run);
                foreach (var p in players) { combat.AddPlayer(p); p.ResetCombatState(); }
                var cannon = combat.CreateCard<CannonBall>(players[0]);
                players[0].PlayerCombatState!.Hand.AddInternal(cannon);
                if (upgraded) { cannon.UpgradeInternal(); cannon.FinalizeUpgradeInternal(); }
                Check(cannon.Type == CardType.Attack && cannon.Rarity == CardRarity.Uncommon && cannon.EnergyCost.GetResolved() == 1, "Cannon stats");
                Check(cannon.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Cannon MP restriction");
                decimal initial = upgraded ? 10 : 5;
                Check(!cannon.Keywords.Contains(CardKeyword.Exhaust) && cannon.DynamicVars.Damage.BaseValue == initial, "Cannon base and upgrade");
                var turn = Activator.CreateInstance(field.FieldType, new object[]{combat});
                field.FieldType.GetProperty("IsInProgress")!.SetValue(turn, true);
                field.SetValue(CombatManager.Instance, turn);
                var enemy = new Creature((MonsterModel)ModelDb.Monster<FuzzyWurmCrawler>().ToMutable(), CombatSide.Enemy, null);
                AccessTools.Method(typeof(CombatState),"AttachCreature").Invoke(combat,[enemy]);
                enemy.SetMaxHpInternal(200);
                enemy.SetCurrentHpInternal(200);
                combat.AddCreature(enemy);
                var actor = players[0];
                var ctx = new ThrowingPlayerChoiceContext();
                void Play(CardModel card)
                {
                    var play = new CardPlay { Card = card, Player = actor, Target = enemy, ResultPile = PileType.Draw,
                        Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                    ((Task)AccessTools.Method(card.GetType(), "OnPlay").Invoke(card,[ctx,play])!).GetAwaiter().GetResult();
                }
                var location = (CardLocation)AccessTools.Method(typeof(CannonBall), "GetResultLocationForCardPlay").Invoke(cannon,null)!;
                Check(location.player != actor && location.pileType == PileType.Draw && location.position == CardPilePosition.Random, "Pass Cannon itself");
                Play(cannon);
                Check(enemy.CurrentHp == 200-initial && cannon.DynamicVars.Damage.BaseValue == initial, "No free scaling without fuel");
                var fuel = combat.CreateCard<TheBall>(actor);
                fuel.DynamicVars.Damage.BaseValue = 17;
                actor.PlayerCombatState!.Hand.AddInternal(fuel);
                Play(cannon);
                Check(fuel.Pile?.Type == PileType.Exhaust && !cannon.Keywords.Contains(CardKeyword.Exhaust), "Exhaust fuel only");
                Check(enemy.CurrentHp == 200-2*initial-17 && cannon.DynamicVars.Damage.BaseValue == initial+17, "Fuel affects this hit");
                var clone = cannon.CreateCloneForPlayer(players[1]);
                Check(clone is CannonBall && clone.DynamicVars.Damage.BaseValue == initial+17 && clone.IsUpgraded == upgraded, "Cannon clone keeps fuel");
                if (upgraded) { cannon.DowngradeInternal(); Check(cannon.DynamicVars.Damage.BaseValue == 22, "Downgrade preserves fuel"); }
                var hand = actor.PlayerCombatState.Hand;
                var a = combat.CreateCard<TheBall>(actor);
                var b = combat.CreateCard<TheBall>(actor);
                hand.AddInternal(a); hand.AddInternal(b);
                var choose = AccessTools.Method(typeof(CannonBall), "ChooseFuel");
                var selected = new HashSet<CardModel>();
                for (int i = 0; i < 40; i++) selected.Add((CardModel)choose.Invoke(cannon, null)!);
                Check(selected.SetEquals([a,b]), "Cannon cannot consume itself");
                var stimulation = combat.CreateCard<BallStimulation>(actor);
                var steel = combat.CreateCard<BallsOfSteel>(actor);
                if (upgraded) { stimulation.UpgradeInternal(); stimulation.FinalizeUpgradeInternal(); steel.UpgradeInternal(); steel.FinalizeUpgradeInternal(); }
                hand.AddInternal(stimulation);
                hand.AddInternal(steel);
                var countBefore = hand.Cards.Count;
                Play(stimulation); Play(steel);
                Check(hand.Cards.Count == countBefore, "Steel and Stimulation grant no cards");
                Check(players.All(p => p.Creature.HasPower<BallStimulationPower>() && p.Creature.GetPower<BallsOfSteelPower>()?.DynamicVars["BonusBlock"].BaseValue == (upgraded ? 3 : 0)), "Team effects");
                var party = (BallPartyPower)ModelDb.Power<BallPartyPower>().ToMutable();
                party.ApplyInternal(actor.Creature,5,silent:true);
                var trigger = new CardPlay { Card = a, Player = actor, Target = enemy, ResultPile = PileType.Draw,
                    Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                party.AfterCardPlayed(ctx, trigger).GetAwaiter().GetResult();
                Check(cannon.DynamicVars.Damage.BaseValue == 27, "Other Balls buff Cannon");
                a.DynamicVars.Damage.BaseValue = b.DynamicVars.Damage.BaseValue = 13;
                var second = new CardPlay { Card = cannon, Player = actor, Target = enemy, ResultPile = PileType.Draw,
                    Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                var guard = actor.Creature.GetPower<BallsOfSteelPower>()!;
                guard.BeforeCardPlayed(second).GetAwaiter().GetResult();
                ((Task)AccessTools.Method(typeof(CannonBall), "OnPlay").Invoke(cannon,[ctx,second])!).GetAwaiter().GetResult();
                guard.AfterCardPlayed(ctx,second).GetAwaiter().GetResult();
                Check(actor.Creature.Block == (upgraded ? 11 : 8), "Steel includes Cannon fuel in this hit");
                party.AfterCardPlayed(ctx, second).GetAwaiter().GetResult();
                Check(cannon.DynamicVars.Damage.BaseValue == 40, "Cannon keeps fuel but does not buff itself");
                var split = (SplitMyBallsPower)ModelDb.Power<SplitMyBallsPower>().ToMutable();
                split.ApplyInternal(actor.Creature,1,silent:true);
                var copies = (IReadOnlyList<CardModel>)AccessTools.Method(typeof(SplitMyBallsPower),"CreateCopies").Invoke(split,[second])!;
                Check(copies.Count == 1 && copies[0] is CannonBall && copies[0].Owner != actor &&
                    copies[0].DynamicVars.Damage.BaseValue == 40, "Split passes the loaded Cannon");
            }
            GD.Print("PASS: Cannon Ball fuel, damage, passing, clone, downgrade and team Powers.");
        }
        finally { field.SetValue(CombatManager.Instance, previous); }
    }
}
