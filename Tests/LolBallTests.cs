using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;
using SpireFriends.SpireFriendsCode.Powers;

public partial class Runner
{
    private void CheckLolBall()
    {
        var harmony = new Harmony("SpireFriends.LolBallTests");
        harmony.Patch(AccessTools.Method(typeof(AttackCommand), "Execute"), prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureStarAttack)));
        harmony.Patch(AccessTools.Method(typeof(CardPileCmd), nameof(CardPileCmd.AddGeneratedCardToCombat)), prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureBallRelicGrant)));
        harmony.Patch(AccessTools.Method(typeof(CardPileCmd), nameof(CardPileCmd.Draw), [typeof(PlayerChoiceContext), typeof(decimal), typeof(Player), typeof(bool)]), prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureStimulationDraw)));
        harmony.Patch(AccessTools.Method(typeof(PlayerCmd), nameof(PlayerCmd.GainEnergy)), prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureStimulationEnergy)));
        harmony.Patch(AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.GainBlock), [typeof(Creature), typeof(decimal), typeof(MegaCrit.Sts2.Core.ValueProps.ValueProp), typeof(CardPlay), typeof(bool)]), prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureSteelBlock)));
        try
        {
            foreach (int count in new[] { 2, 3, 4 })
            foreach (bool upgraded in new[] { false, true })
            {
                var players = Enumerable.Range(1, count).Select(i => Player.CreateForNewRun<Fool>(UnlockState.all, (ulong)i)).ToList();
                var run = RunState.CreateForTest(players, seed: "LOLBALL");
                var combat = new CombatState(runState: run);
                foreach (var p in players) { combat.AddPlayer(p); p.ResetCombatState(); }
                var ball = combat.CreateCard<LolBall>(players[0]);
                players[0].PlayerCombatState!.Hand.AddInternal(ball);
                if (upgraded) { ball.UpgradeInternal(); ball.FinalizeUpgradeInternal(); }
                Check(ball.Type == CardType.Attack && ball.Rarity == CardRarity.Uncommon && ball.EnergyCost.GetResolved() == 1, "LOL Ball stats");
                Check(ball.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly && ball.DynamicVars.Damage.BaseValue == 5, "LOL Ball damage/MP eligibility");
                T Apply<T>(Player p, int amount) where T : PowerModel
                { var power = (T)ModelDb.Power<T>().ToMutable(); power.ApplyInternal(p.Creature, amount, silent: true); return power; }
                var parties = players.Select(p => Apply<BallPartyPower>(p, 5)).ToList();
                var splits = players.Select(p => Apply<SplitMyBallsPower>(p, 2)).ToList();
                var diets = players.Select(p => Apply<BallStimulationPower>(p, 1)).ToList();
                var steels = players.Select(p => Apply<BallsOfSteelPower>(p, 1)).ToList();
                foreach (var d in diets) AccessTools.Method(typeof(BallStimulationPower), "AddUpgradedStack").Invoke(d, null);
                var native = combat.CreateCard<TheBall>(players[1]);
                decimal expectedDamage = 5, growth = upgraded ? 10 : 5;
                var ctx = new ThrowingPlayerChoiceContext();
                for (int turn = 0; turn < 3; turn++)
                {
                    var actor = ball.Owner;
                    var location = (CardLocation)AccessTools.Method(typeof(LolBall), "GetResultLocationForCardPlay").Invoke(ball, null)!;
                    Check(location.player != actor && location.player.Creature.IsAlive && location.pileType == PileType.Draw && location.position == CardPilePosition.Random, "LOL Ball passing");
                    var play = new CardPlay { Card = ball, Player = actor, Target = players.First(p => p != actor).Creature,
                        ResultPile = PileType.Draw, Resources = default, IsAutoPlay = turn == 2, PlayIndex = 0, PlayCount = 1 };
                    foreach (var s in steels) s.BeforeCardPlayed(play).GetAwaiter().GetResult();
                    BallRelicGrants.Clear();
                    int targetCounter = (int)AccessTools.Field(typeof(Rng), "_counter").GetValue(run.Rng.CombatTargets)!;
                    ((Task)AccessTools.Method(typeof(LolBall), "OnPlay").Invoke(ball, [ctx, play])!).GetAwaiter().GetResult();
                    Check(StarAttackDamage == expectedDamage, "LOL Ball attack has wrong accumulated damage");
                    Check((int)AccessTools.Field(typeof(Rng), "_counter").GetValue(run.Rng.CombatTargets)! == targetCounter,
                        "Joy rerolled the Ball's recipient");
                    Check(BallRelicGrants.Count == 1 && BallRelicGrants[0].Card is Joy && !BallRelicGrants[0].Card.IsUpgraded &&
                        BallRelicGrants[0].Card.Owner == location.player && BallRelicGrants[0].Pile == PileType.Hand,
                        "Joy must go straight to the same teammate's hand");
                    expectedDamage += growth;
                    Check(ball.DynamicVars.Damage.BaseValue == expectedDamage && ball.DynamicVars["Increase"].BaseValue == growth, "LOL Ball scaling");
                    foreach (var p in parties) p.AfterCardPlayed(ctx, play).GetAwaiter().GetResult();
                    Check(ball.DynamicVars.Damage.BaseValue == expectedDamage, "Ball Party grows played LOL Ball twice");
                    StimulationDraws.Clear(); StimulationEnergy.Clear(); SteelBlocks.Clear();
                    foreach (var d in diets) d.AfterCardPlayed(ctx, play).GetAwaiter().GetResult();
                    foreach (var s in steels) s.AfterCardPlayed(ctx, play).GetAwaiter().GetResult();
                    Check(StimulationDraws.Count == 1 && StimulationDraws[0] == (actor, 1m) && StimulationEnergy.Count == 1 && StimulationEnergy[0] == (actor, 1m), "LOL Ball Diet");
                    Check(SteelBlocks.Count == 1 && SteelBlocks[0] == (actor.Creature, decimal.Round(StarAttackDamage / 5m, 0, MidpointRounding.AwayFromZero)), "LOL Ball Steel");
                    var copies = splits.SelectMany(p => (IReadOnlyList<CardModel>)AccessTools.Method(typeof(SplitMyBallsPower), "CreateCopies").Invoke(p, [play])!).ToList();
                    Check(copies.Count == 2 && copies.All(c => c is LolBall && c.Owner != actor && c.IsUpgraded == upgraded && c.DynamicVars.Damage.BaseValue == expectedDamage), "LOL Ball Split copies");
                    Check(copies.All(c => AccessTools.Field(typeof(LolBall), "_passRecipient").GetValue(c) == null), "Split copies kept original recipient");
                    foreach (var copy in copies) foreach (var p in parties) p.AfterCardEnteredCombat(copy).GetAwaiter().GetResult();
                    Check(copies.All(c => c.DynamicVars.Damage.BaseValue == expectedDamage), "LOL Ball clone credit doubled");
                    ball.RemoveFromCurrentPile(silent: true); ball.GiveToAnotherPlayer(location.player); location.player.PlayerCombatState!.Hand.AddInternal(ball);
                }
                Check(native.DynamicVars.Damage.BaseValue == 25, "LOL Ball did not trigger Party on native Balls");
                if (upgraded) { ball.DowngradeInternal(); Check(ball.DynamicVars.Damage.BaseValue == expectedDamage && ball.DynamicVars["Increase"].BaseValue == 5, "LOL Ball downgrade loses earned damage"); }
                foreach (var p in players.Where(p => p != ball.Owner)) p.Creature.SetCurrentHpInternal(0);
                var fallback = (CardLocation)AccessTools.Method(typeof(LolBall), "GetResultLocationForCardPlay").Invoke(ball, null)!;
                Check(fallback.player == ball.Owner && fallback.pileType == PileType.Discard && AccessTools.Field(typeof(LolBall), "_passRecipient").GetValue(ball) == null, "LOL Ball no-alive-teammate fallback");
            }
        }
        finally { harmony.UnpatchAll(harmony.Id); }
        Godot.GD.Print("PASS: LOL Ball 2–4 players, stats/scaling, Joy hand recipient, single target roll, autoplay, four Powers, clones and downgrade.");
    }
}
