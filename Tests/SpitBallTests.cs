using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;
using SpireFriends.SpireFriendsCode.Powers;

public partial class Runner
{
    private static readonly List<(Creature Target, decimal Amount)> SpitPoisons = new();
    private static bool CaptureSpitPoison(Creature target, decimal amount, ref Task __result)
    {
        SpitPoisons.Add((target, amount));
        __result = Task.CompletedTask;
        return false;
    }

    private void CheckSpitBall()
    {
        var harmony = new Harmony("SpireFriends.SpitBallTests");
        var poison = AccessTools.GetDeclaredMethods(typeof(PowerCmd)).Single(m => m.Name == "Apply" && !m.IsGenericMethodDefinition);
        var draw = AccessTools.Method(typeof(CardPileCmd), nameof(CardPileCmd.Draw), [typeof(PlayerChoiceContext), typeof(decimal), typeof(Player), typeof(bool)]);
        var energy = AccessTools.Method(typeof(PlayerCmd), nameof(PlayerCmd.GainEnergy));
        var block = AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.GainBlock), [typeof(Creature), typeof(decimal), typeof(MegaCrit.Sts2.Core.ValueProps.ValueProp), typeof(CardPlay), typeof(bool)]);
        harmony.Patch(poison, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureSpitPoison)));
        harmony.Patch(draw, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureStimulationDraw)));
        harmony.Patch(energy, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureStimulationEnergy)));
        harmony.Patch(block, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureSteelBlock)));
        try
        {
            var sequences = new Dictionary<string, string>();
            for (int repeat = 0; repeat < 2; repeat++)
            foreach (int count in new[] { 2, 3, 4 })
            foreach (bool upgrade in new[] { false, true })
            foreach (int stacks in new[] { 1, 2 })
            {
                var players = Enumerable.Range(1, count).Select(i => Player.CreateForNewRun<Silent>(UnlockState.all, (ulong)i)).ToList();
                var run = RunState.CreateForTest(players, seed: "SPIT");
                var combat = new CombatState(runState: run);
                foreach (var p in players) { combat.AddPlayer(p); p.ResetCombatState(); }
                var spit = combat.CreateCard<SpitBall>(players[0]);
                players[0].PlayerCombatState!.Hand.AddInternal(spit);
                if (upgrade) { spit.UpgradeInternal(); spit.FinalizeUpgradeInternal(); }
                Check(spit.Type == CardType.Attack && spit.Rarity == CardRarity.Uncommon && spit.EnergyCost.GetResolved() == 1, "Spit Ball stats");
                Check(spit.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Spit Ball multiplayer-only");
                Check(typeof(SpitBall).GetCustomAttributes(false).Any(a => a.GetType().Name.Contains("Pool")), "Spit Ball pool registration");
                Check(spit.DynamicVars.Poison.BaseValue == 5 && spit.DynamicVars["Increase"].BaseValue == (upgrade ? 10 : 5), "Spit Ball starting Poison/upgrade");
                T Apply<T>(Player p, int amount) where T : PowerModel
                {
                    var power = (T)ModelDb.Power<T>().ToMutable(); power.ApplyInternal(p.Creature, amount, silent: true); return power;
                }
                var parties = players.Select(p => Apply<BallPartyPower>(p, 5 * stacks)).ToList();
                var splits = players.Select(p => Apply<SplitMyBallsPower>(p, stacks)).ToList();
                var diets = players.Select(p => Apply<BallStimulationPower>(p, stacks)).ToList();
                var steels = players.Select(p => Apply<BallsOfSteelPower>(p, stacks)).ToList();
                foreach (var d in diets) AccessTools.Method(typeof(BallStimulationPower), "AddUpgradedStack").Invoke(d, null);
                foreach (var s in steels) AccessTools.Method(typeof(BallsOfSteelPower), "AddUpgradedStack").Invoke(s, null);
                var native = combat.CreateCard<TheBall>(players[1]);
                var ctx = new ThrowingPlayerChoiceContext();
                var recipientSequence = new List<ulong>();
                for (int turn = 0; turn < 3; turn++)
                {
                    var actor = spit.Owner;
                    var target = players.First(p => p != actor).Creature;
                    var play = new CardPlay { Card = spit, Player = actor, Target = target, ResultPile = PileType.Draw,
                        Resources = default, IsAutoPlay = true, PlayIndex = 0, PlayCount = 1 };
                    decimal before = spit.DynamicVars.Poison.BaseValue;
                    var location = (CardLocation)AccessTools.Method(typeof(SpitBall), "GetResultLocationForCardPlay").Invoke(spit, null)!;
                    Check(location.player != actor && location.player.Creature.IsAlive && location.pileType == PileType.Draw && location.position == CardPilePosition.Random, "Spit Ball passing location");
                    recipientSequence.Add(location.player.NetId);
                    foreach (var s in steels) s.BeforeCardPlayed(play).GetAwaiter().GetResult();
                    SpitPoisons.Clear(); SteelBlocks.Clear(); StimulationDraws.Clear(); StimulationEnergy.Clear();
                    ((Task)AccessTools.Method(typeof(SpitBall), "OnPlay").Invoke(spit, [ctx, play])!).GetAwaiter().GetResult();
                    Check(SpitPoisons.Count == 1 && SpitPoisons[0] == (target, before), $"Spit Ball applies pre-growth Poison to target: calls={SpitPoisons.Count}, expected={before}, actual={string.Join(",", SpitPoisons.Select(x => x.Amount))}");
                    foreach (var p in parties) p.AfterCardPlayed(ctx, play).GetAwaiter().GetResult();
                    Check(spit.DynamicVars.Poison.BaseValue == before + (upgrade ? 10 : 5), "Played Spit Ball must only get its own growth");
                    Check(native.DynamicVars.Damage.BaseValue == 10 + (turn + 1) * 5 * stacks, "Spit Ball did not grow native Balls");
                    foreach (var d in diets) d.AfterCardPlayed(ctx, play).GetAwaiter().GetResult();
                    foreach (var s in steels) s.AfterCardPlayed(ctx, play).GetAwaiter().GetResult();
                    Check(StimulationDraws.Count == 1 && StimulationDraws[0] == (actor, 1m) && StimulationEnergy.Count == 1 && StimulationEnergy[0] == (actor, (decimal)stacks), "Spit Ball Diet actor reward");
                    Check(SteelBlocks.Count == 1 && SteelBlocks[0] == (actor.Creature, decimal.Floor(before / 5 + 0.5m) * stacks + 5), "Spit Ball Steel pre-growth Poison block");
                    var copies = splits.SelectMany(p => (IReadOnlyList<CardModel>)AccessTools.Method(typeof(SplitMyBallsPower), "CreateCopies").Invoke(p, [play])!).ToList();
                    Check(copies.Count == stacks && copies.All(c => c is SpitBall && c.Owner != actor && c.IsUpgraded == upgrade && c.DynamicVars.Poison.BaseValue == spit.DynamicVars.Poison.BaseValue), "Spit Ball split identity/owner/value");
                    foreach (var copy in copies) foreach (var party in parties) party.AfterCardEnteredCombat(copy).GetAwaiter().GetResult();
                    Check(copies.All(c => c.DynamicVars.Poison.BaseValue == spit.DynamicVars.Poison.BaseValue), "Split copies received shared scaling twice");
                    spit.RemoveFromCurrentPile(silent: true);
                    spit.GiveToAnotherPlayer(location.player);
                    location.player.PlayerCombatState!.Hand.AddInternal(spit);
                }
                string key = count + "/" + upgrade + "/" + stacks;
                string sequence = string.Join(",", recipientSequence);
                if (repeat == 0) sequences[key] = sequence; else Check(sequences[key] == sequence, "Spit Ball RNG not deterministic");
                decimal grown = spit.DynamicVars.Poison.BaseValue;
                if (upgrade) { spit.DowngradeInternal(); Check(spit.DynamicVars.Poison.BaseValue == grown && spit.DynamicVars["Increase"].BaseValue == 5, "Downgrade lost Poison growth"); }
                var nativePlay = new CardPlay { Card = native, Player = native.Owner, Target = null, ResultPile = PileType.Draw,
                    Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                foreach (var p in parties) p.AfterCardPlayed(ctx, nativePlay).GetAwaiter().GetResult();
                Check(spit.DynamicVars.Poison.BaseValue == grown + 5 * stacks, "Native Ball must grow Spit Ball Poison");
                var fresh = combat.CreateCard<SpitBall>(players[0]);
                foreach (var p in parties) p.AfterCardEnteredCombat(fresh).GetAwaiter().GetResult();
                Check(fresh.DynamicVars.Poison.BaseValue == 5 + 20 * stacks, "New Spit Ball catches up shared growth");
                foreach (var p in players.Where(p => p != spit.Owner)) p.Creature.SetCurrentHpInternal(0);
                var fallback = (CardLocation)AccessTools.Method(typeof(SpitBall), "GetResultLocationForCardPlay").Invoke(spit, null)!;
                Check(fallback.pileType == PileType.Discard && fallback.player == spit.Owner, "No living teammate fallback");
            }
        }
        finally
        {
            foreach (var method in new[] { poison, draw, energy, block }) harmony.Unpatch(method, HarmonyPatchType.Prefix, harmony.Id);
        }
        Godot.GD.Print("PASS: Spit Ball: 2-4 players, 5/5(10) Poison, passing, all four powers, stacks, mixed Ball types, clones, downgrade, dead allies, and deterministic RNG");
    }
}
