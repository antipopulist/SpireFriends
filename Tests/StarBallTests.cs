using MegaCrit.Sts2.Core.Models.Powers;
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
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;
using SpireFriends.SpireFriendsCode.Powers;

public partial class Runner
{
    private static decimal StarAttackDamage;
    private static bool CaptureStarAttack(AttackCommand __instance, ref Task<AttackCommand> __result)
    {
        StarAttackDamage = (decimal)AccessTools.Field(typeof(AttackCommand), "_damagePerHit").GetValue(__instance)!;
        __result = Task.FromResult(__instance);
        return false;
    }
    private void CheckStarBall()
    {
        var harmony = new Harmony("SpireFriends.StarBallTests");
        var attack = AccessTools.Method(typeof(AttackCommand), "Execute");
        var draw = AccessTools.Method(typeof(CardPileCmd), nameof(CardPileCmd.Draw), [typeof(PlayerChoiceContext), typeof(decimal), typeof(Player), typeof(bool)]);
        var energy = AccessTools.Method(typeof(PlayerCmd), nameof(PlayerCmd.GainEnergy));
        var block = AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.GainBlock), [typeof(Creature), typeof(decimal), typeof(MegaCrit.Sts2.Core.ValueProps.ValueProp), typeof(CardPlay), typeof(bool)]);
        harmony.Patch(attack, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureStarAttack)));
        harmony.Patch(draw, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureStimulationDraw)));
        harmony.Patch(energy, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureStimulationEnergy)));
        harmony.Patch(block, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureSteelBlock)));
        var turnState = AccessTools.Field(typeof(CombatManager), "_turnState");
        var previous = turnState.GetValue(CombatManager.Instance);
        try
        {
            foreach (int count in new[] { 2, 3, 4 })
            foreach (bool upgraded in new[] { false, true })
            foreach (int stars in new[] { 0, 1, 3, 10 })
            {
                var players = Enumerable.Range(1, count).Select(i => Player.CreateForNewRun<Regent>(UnlockState.all, (ulong)i)).ToList();
                var run = RunState.CreateForTest(players, seed: "STAR");
                var combat = new CombatState(runState: run);
                foreach (var p in players) { combat.AddPlayer(p); p.ResetCombatState(); }
                turnState.SetValue(CombatManager.Instance, Activator.CreateInstance(turnState.FieldType, new object[] { combat }));
                var ball = combat.CreateCard<StarBall>(players[0]);
                players[0].PlayerCombatState!.Hand.AddInternal(ball);
                if (upgraded) { ball.UpgradeInternal(); ball.FinalizeUpgradeInternal(); }
                Check(ball.Type == CardType.Attack && ball.Rarity == CardRarity.Uncommon && ball.EnergyCost.GetResolved() == 1 && ball.HasStarCostX, "Star Ball stats");
                Check(ball.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly && ball.DynamicVars.Damage.BaseValue == 5, "Star Ball starting damage / MP");
                T Apply<T>(Player p, int amount) where T : PowerModel
                { var power = (T)ModelDb.Power<T>().ToMutable(); power.ApplyInternal(p.Creature, amount, silent: true); return power; }
                var parties = players.Select(p => Apply<BallPartyPower>(p, 5)).ToList();
                var splits = players.Select(p => Apply<SplitMyBallsPower>(p, 2)).ToList();
                var diets = players.Select(p => Apply<BallStimulationPower>(p, 1)).ToList();
                var steels = players.Select(p => Apply<BallsOfSteelPower>(p, 1)).ToList();
                foreach (var d in diets) AccessTools.Method(typeof(BallStimulationPower), "AddUpgradedStack").Invoke(d, null);
                var native = combat.CreateCard<TheBall>(players[1]);
                decimal expectedDamage = 5, expectedGrowth = upgraded ? 10 : 5;
                var ctx = new ThrowingPlayerChoiceContext();
                foreach (int spent in new[] { stars, 0, 2 })
                {
                    var actor = ball.Owner;
                    ball.LastStarsSpent = spent;
                    Check(ball.ResolveStarXValue() == spent, "X-Star resolution");
                    var play = new CardPlay { Card = ball, Player = actor, Target = players.First(p => p != actor).Creature,
                        ResultPile = PileType.Draw, Resources = new ResourceInfo { EnergySpent = 1, EnergyValue = 1, StarsSpent = spent, StarValue = spent }, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                    foreach (var s in steels) s.BeforeCardPlayed(play).GetAwaiter().GetResult();
                    expectedDamage += 2 * spent; expectedGrowth += spent;
                    ((Task)AccessTools.Method(typeof(StarBall), "OnPlay").Invoke(ball, [ctx, play])!).GetAwaiter().GetResult();
                    Check(StarAttackDamage == expectedDamage, "Stars must boost current hit");
                    expectedDamage += expectedGrowth;
                    Check(ball.DynamicVars.Damage.BaseValue == expectedDamage && ball.DynamicVars["Increase"].BaseValue == expectedGrowth, "Accumulated Star damage/scaling");
                    foreach (var p in parties) p.AfterCardPlayed(ctx, play).GetAwaiter().GetResult();
                    Check(ball.DynamicVars.Damage.BaseValue == expectedDamage, "Ball Party must not grow played Star Ball");
                    StimulationDraws.Clear(); StimulationEnergy.Clear(); SteelBlocks.Clear();
                    foreach (var d in diets) d.AfterCardPlayed(ctx, play).GetAwaiter().GetResult();
                    foreach (var s in steels) s.AfterCardPlayed(ctx, play).GetAwaiter().GetResult();
                    Check(StimulationDraws.Count == 1 && StimulationDraws[0] == (actor, 1m) && StimulationEnergy.Count == 1 && StimulationEnergy[0] == (actor, 1m), "Star Ball Diet rewards");
                    Check(SteelBlocks.Count == 1 && SteelBlocks[0] == (actor.Creature, decimal.Round(StarAttackDamage / 5m, 0, MidpointRounding.AwayFromZero)), "Star Ball Steel uses current hit including Stars");
                    var copies = splits.SelectMany(p => (IReadOnlyList<CardModel>)AccessTools.Method(typeof(SplitMyBallsPower), "CreateCopies").Invoke(p, [play])!).ToList();
                    Check(copies.Count == 2 && copies.All(c => c is StarBall && c.Owner != actor && c.IsUpgraded == upgraded && c.DynamicVars.Damage.BaseValue == expectedDamage && c.DynamicVars["Increase"].BaseValue == expectedGrowth), "Split preserves Star identity, damage and growth");
                    foreach(var copy in copies) foreach(var p in parties) p.AfterCardEnteredCombat(copy).GetAwaiter().GetResult();
                    Check(copies.All(c => c.DynamicVars.Damage.BaseValue == expectedDamage), "Star clone credit doubled");
                    var location = (CardLocation)AccessTools.Method(typeof(StarBall), "GetResultLocationForCardPlay").Invoke(ball, null)!;
                    Check(location.player != actor && location.pileType == PileType.Draw && location.position == CardPilePosition.Random, "Star passing");
                    ball.RemoveFromCurrentPile(silent: true); ball.GiveToAnotherPlayer(location.player); location.player.PlayerCombatState!.Hand.AddInternal(ball);
                    var pending = actor.Creature.GetPower<StarNextTurnPower>();
                    Check((pending?.Amount ?? 0) == spent / 2, "Wrong Star Ball refund");
                    Check(players.Where(p => p != actor).All(p => p.Creature.GetPower<StarNextTurnPower>() == null), "Refund went to teammate");
                    if (pending != null)
                    {
                        var before = actor.PlayerCombatState!.Stars;
                        pending.AfterEnergyReset(actor).GetAwaiter().GetResult();
                        Check(actor.PlayerCombatState.Stars == before + spent / 2 && actor.Creature.GetPower<StarNextTurnPower>() == null, "Refund did not pay out exactly once");
                    }
                }
                Check(native.DynamicVars.Damage.BaseValue == 25, "Star Ball must grow native Balls");
                if (upgraded) { ball.DowngradeInternal(); Check(ball.DynamicVars.Damage.BaseValue == expectedDamage && ball.DynamicVars["Increase"].BaseValue == expectedGrowth - 5, "Star downgrade preserves earned growth"); }
                var fresh = combat.CreateCard<StarBall>(players[0]);
                foreach(var p in parties) p.AfterCardEnteredCombat(fresh).GetAwaiter().GetResult();
                Check(fresh.DynamicVars.Damage.BaseValue == 20 && fresh.DynamicVars["Increase"].BaseValue == 5, "New Star Ball catch-up");
                players[0].PlayerCombatState!.Hand.AddInternal(fresh);
                fresh.LastStarsSpent = 6;
                foreach (int index in new[] { 0, 1 })
                {
                    var play = new CardPlay { Card = fresh, Player = players[0], Target = players[1].Creature,
                        ResultPile = PileType.Draw, Resources = new ResourceInfo { EnergySpent = 1, EnergyValue = 1, StarsSpent = 4, StarValue = 6 },
                        IsAutoPlay = false, PlayIndex = index, PlayCount = 2 };
                    ((Task)AccessTools.Method(typeof(StarBall), "OnPlay").Invoke(fresh, [ctx, play])!).GetAwaiter().GetResult();
                    Check(players[0].Creature.GetPower<StarNextTurnPower>()?.Amount == 2, "Replay or bonus X inflated refund");
                }
                foreach(var p in players.Where(p => p != ball.Owner)) p.Creature.SetCurrentHpInternal(0);
                var fallback = (CardLocation)AccessTools.Method(typeof(StarBall), "GetResultLocationForCardPlay").Invoke(ball, null)!;
                Check(fallback.player == ball.Owner && fallback.pileType == PileType.Discard, "Star dead teammate fallback");
            }
        }
        finally { turnState.SetValue(CombatManager.Instance, previous); harmony.UnpatchAll(harmony.Id); }
        Godot.GD.Print("PASS: Star Ball 2–4 players, 0/1/3/10 Stars, repeat scaling, upgrades, all four Powers, clones, and passing.");
    }
}
