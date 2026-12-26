using System.Reflection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;
using SpireFriends.SpireFriendsCode.Powers;

public partial class Runner
{
    private void CheckBallParty()
    {
        var nativeDamage = typeof(TheBall).GetField("_extraDamageFromPlays", BindingFlags.Instance | BindingFlags.NonPublic)!;
        foreach (int count in new[] { 2, 3, 4 })
        {
            var players = Enumerable.Range(1, count).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)).ToList();
            var run = RunState.CreateForTest(players, seed: "BALLPARTY");
            var combat = new CombatState(runState: run);
            foreach (var player in players) combat.AddPlayer(player);
            var card = combat.CreateCard<BallParty>(players[0]);
            Check(card.Type == CardType.Power && card.Rarity == CardRarity.Rare, "Ball Party type/rarity");
            Check(card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Ball Party must be multiplayer-only");
            Check(card.EnergyCost.GetResolved() == 2, "Ball Party base cost");
            card.UpgradeInternal(); card.FinalizeUpgradeInternal();
            Check(card.EnergyCost.GetResolved() == 1, "Ball Party upgraded cost");
            var result = (CardLocation)typeof(CardModel).GetMethod("GetResultLocationForCardPlay", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(card, null)!;
            Check(result.pileType == PileType.None, "Ball Party must leave combat after being played");

            var powers = players.Select(player => {
                var power = (BallPartyPower)ModelDb.Power<BallPartyPower>().ToMutable();
                power.ApplyInternal(player.Creature, 5, silent: true);
                return power;
            }).ToList();
            var balls = players.Select(player => combat.CreateCard<TheBall>(player)).ToList();
            void PlayBall(TheBall ball)
            {
                // Reproduce the native OnPlay increase, then dispatch every team's
                // power hook, as the game's Hook.AfterCardPlayed does.
                decimal increase = ball.DynamicVars["Increase"].BaseValue;
                ball.DynamicVars.Damage.BaseValue += increase;
                nativeDamage.SetValue(ball, (decimal)nativeDamage.GetValue(ball)! + increase);
                var play = new CardPlay { Card = ball, Player = ball.Owner, Target = null,
                    ResultPile = PileType.Draw, Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                foreach (var power in powers) power.AfterCardPlayed(new ThrowingPlayerChoiceContext(), play).GetAwaiter().GetResult();
            }
            PlayBall(balls[0]);
            Check(balls[0].DynamicVars.Damage.BaseValue == 20, "Played Ball must keep its native +10");
            Check(balls.Skip(1).All(b => b.DynamicVars.Damage.BaseValue == 15), "Other Balls must gain exactly +5, independent of player count");
            PlayBall(balls[1]);
            Check(balls[0].DynamicVars.Damage.BaseValue == 25 && balls[1].DynamicVars.Damage.BaseValue == 25, "Alternating players must share +5");
            var generated = combat.CreateCard<TheBall>(players[0]);
            foreach (var power in powers) power.AfterCardEnteredCombat(generated).GetAwaiter().GetResult();
            Check(generated.DynamicVars.Damage.BaseValue == 20, "Later Balls must inherit shared damage exactly once");
            var clone = (TheBall)combat.CloneCard(balls[0]);
            foreach (var power in powers) power.AfterCardEnteredCombat(clone).GetAwaiter().GetResult();
            Check(clone.DynamicVars.Damage.BaseValue == 25, "Cloning must not double accumulated shared damage");
            foreach (var power in powers) power.SetAmount(10, silent: true);
            PlayBall(balls[0]);
            Check(balls[0].DynamicVars.Damage.BaseValue == 35, "Two stacks must not change played Ball scaling");
            Check(balls[1].DynamicVars.Damage.BaseValue == 35 && clone.DynamicVars.Damage.BaseValue == 35, "Two stacks must grant other Balls +10");
            balls[0].UpgradeInternal(); balls[0].FinalizeUpgradeInternal();
            PlayBall(balls[0]);
            Check(balls[0].DynamicVars.Damage.BaseValue == 50, "Upgraded Ball keeps native +15");
            balls[0].DowngradeInternal();
            Check(balls[0].DynamicVars.Damage.BaseValue == 50, "Downgrade must preserve accumulated native and shared damage");
            // Leader death must not disable the remaining team's buff.
            players[0].Creature.SetCurrentHpInternal(0);
            var before = balls[1].DynamicVars.Damage.BaseValue;
            PlayBall(balls[1]);
            Check(balls[1].DynamicVars.Damage.BaseValue == before + 10, "Team effect must continue after first player's death");
            var freshPlayer = Player.CreateForNewRun<Ironclad>(UnlockState.all, 99);
            var fresh = new CombatState(runState: RunState.CreateForTest([freshPlayer], seed: "NEXTCOMBAT"));
            fresh.AddPlayer(freshPlayer);
            Check(fresh.CreateCard<TheBall>(freshPlayer).DynamicVars.Damage.BaseValue == 10, "Shared damage leaked into another combat");
        }
        Godot.GD.Print("PASS: Ball Party: 2/3/4 players, Power consumption, cost, sharing, stacking, clones, upgrades, deaths and combat isolation");
    }
}
