using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;
using SpireFriends.SpireFriendsCode.Powers;

public partial class Runner
{
    private static readonly List<(Creature Creature, decimal Amount)> SteelBlocks = new();
    private static bool CaptureSteelBlock(Creature creature, decimal amount, ref Task<decimal> __result)
    {
        SteelBlocks.Add((creature, amount));
        __result = Task.FromResult(amount);
        return false;
    }

    private void CheckBallsOfSteel()
    {
        var gain = AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.GainBlock), [typeof(Creature), typeof(decimal), typeof(MegaCrit.Sts2.Core.ValueProps.ValueProp), typeof(CardPlay), typeof(bool)]);
        var harmony = new Harmony("SpireFriends.SteelTests");
        harmony.Patch(gain, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureSteelBlock)));
        try
        {
            foreach (int count in new[] { 2, 3, 4 })
            for (int normal = 0; normal <= 2; normal++)
            for (int upgraded = 0; upgraded <= 2; upgraded++)
            {
                if (normal + upgraded == 0) continue;
                var players = Enumerable.Range(1, count).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)).ToList();
                var run = RunState.CreateForTest(players, seed: "STEEL");
                var combat = new CombatState(runState: run);
                foreach (var p in players) { combat.AddPlayer(p); p.ResetCombatState(); }
                var card = combat.CreateCard<BallsOfSteel>(players[0]);
                Check(card.Rarity == CardRarity.Uncommon && card.Type == CardType.Power && card.EnergyCost.GetResolved() == 1, "Steel stats");
                Check(card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Steel multiplayer constraint");
                var gift = AccessTools.Method(typeof(BallsOfSteel), "CreateGrantedBall");
                Check(!((TheBall)gift.Invoke(card, [combat])!).IsUpgraded, "Steel normal gift");
                card.UpgradeInternal(); card.FinalizeUpgradeInternal();
                var plus = (TheBall)gift.Invoke(card, [combat])!;
                Check(plus.IsUpgraded && plus.Owner == players[0] && card.EnergyCost.GetResolved() == 1, "Steel upgraded gift/cost");
                var powers = players.Select(p => {
                    var power = (BallsOfSteelPower)ModelDb.Power<BallsOfSteelPower>().ToMutable();
                    power.ApplyInternal(p.Creature, normal + upgraded, silent: true);
                    for (int n = 0; n < upgraded; n++) AccessTools.Method(typeof(BallsOfSteelPower), "AddUpgradedStack").Invoke(power, null);
                    Check(!power.IsVisible, "Steel recipient should not have a caster icon");
                    return power;
                }).ToList();
                foreach (var actor in players)
                foreach (decimal damage in new[] { 0m, 2m, 2.5m, 3m, 4m, 5m, 32m, 33m, 34m, 35m, 39m, 125m })
                {
                    var ball = combat.CreateCard<TheBall>(actor);
                    ball.DynamicVars.Damage.BaseValue = damage;
                    var strength = (StrengthPower)ModelDb.Power<StrengthPower>().ToMutable();
                    strength.ApplyInternal(actor.Creature, 100, silent: true);
                    var play = new CardPlay { Card = ball, Player = actor, Target = null, ResultPile = PileType.Draw,
                        Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                    SteelBlocks.Clear();
                    foreach (var power in powers) power.BeforeCardPlayed(play).GetAwaiter().GetResult();
                    ball.DynamicVars.Damage.BaseValue += 15;
                    ball.GiveToAnotherPlayer(players.First(p => p != actor));
                    foreach (var power in powers) power.AfterCardPlayed(new ThrowingPlayerChoiceContext(), play).GetAwaiter().GetResult();
                    decimal expected = decimal.Floor(damage / 5 + 0.5m) * (normal + upgraded) + 5 * upgraded;
                    Check(SteelBlocks.Count == 1 && SteelBlocks[0] == (actor.Creature, expected), "Steel amount must use pre-play own damage, route to actor, and ignore Strength");
                    foreach (var power in powers) power.AfterCardPlayed(new ThrowingPlayerChoiceContext(), play).GetAwaiter().GetResult();
                    Check(SteelBlocks.Count == 1, "Steel snapshot was not consumed");
                    strength.RemoveInternal();
                }
                var other = new CardPlay { Card = card, Player = players[0], Target = null, ResultPile = PileType.None,
                    Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                SteelBlocks.Clear();
                foreach (var power in powers) { power.BeforeCardPlayed(other).GetAwaiter().GetResult(); power.AfterCardPlayed(new ThrowingPlayerChoiceContext(), other).GetAwaiter().GetResult(); }
                Check(SteelBlocks.Count == 0, "Non-Ball triggered Steel");
                var clone = (BallsOfSteelPower)powers[0].MutableClone();
                AccessTools.Method(typeof(BallsOfSteelPower), "AddUpgradedStack").Invoke(clone, null);
                Check(powers[0].DynamicVars["BonusBlock"].BaseValue == 5 * upgraded, "Cloned Steel shared bonus state");
                foreach (var applied in powers) applied.RemoveInternal();
                foreach (var canonical in new PowerModel[] { ModelDb.Power<BallPartyPower>(), ModelDb.Power<SplitMyBallsPower>(), ModelDb.Power<BallsOfSteelPower>(), ModelDb.Power<BallStimulationPower>() })
                {
                    var host = (CasterVisibleTeamPower)canonical.ToMutable();
                    var ally = (CasterVisibleTeamPower)canonical.ToMutable();
                    host.BeforeApplied(players[0].Creature, 1, players[0].Creature, null).GetAwaiter().GetResult();
                    ally.BeforeApplied(players[1].Creature, 1, players[0].Creature, null).GetAwaiter().GetResult();
                    host.ApplyInternal(players[0].Creature, 1, silent: true);
                    ally.ApplyInternal(players[1].Creature, 1, silent: true);
                    Check(host.IsVisible && !ally.IsVisible, "Only personal caster should see team icon");
                    ally.BeforePowerAmountChanged(ally, 1, players[1].Creature, players[1].Creature, null).GetAwaiter().GetResult();
                    Check(ally.IsVisible && host.IsVisible, "Later caster must become visible without hiding first caster");
                    Check(!canonical.ToMutable().IsVisible, "Caster visibility leaked into fresh power");
                }
            }
        }
        finally { harmony.Unpatch(gain, HarmonyPatchType.Prefix, harmony.Id); }
        Godot.GD.Print("PASS: Balls of Steel: 2-4 players, nearest-rounding boundaries, mixed stacks, pre-play damage, Strength exclusion, actor routing, grants, cost and caster-only icons");
    }
}
