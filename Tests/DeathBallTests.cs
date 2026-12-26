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
    private static readonly List<(Creature Target, decimal Amount)> DeathDooms = new();
    private static bool CaptureDeathDoom(Creature target, decimal amount, ref Task __result)
    {
        DeathDooms.Add((target, amount));
        __result = Task.CompletedTask;
        return false;
    }

    private void CheckDeathBall()
    {
        var harmony = new Harmony("SpireFriends.DeathBallTests");
        var poison = AccessTools.GetDeclaredMethods(typeof(PowerCmd)).Single(m => m.Name == "Apply" && !m.IsGenericMethodDefinition);
        var draw = AccessTools.Method(typeof(CardPileCmd), nameof(CardPileCmd.Draw), [typeof(PlayerChoiceContext), typeof(decimal), typeof(Player), typeof(bool)]);
        var energy = AccessTools.Method(typeof(PlayerCmd), nameof(PlayerCmd.GainEnergy));
        var block = AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.GainBlock), [typeof(Creature), typeof(decimal), typeof(MegaCrit.Sts2.Core.ValueProps.ValueProp), typeof(CardPlay), typeof(bool)]);
        harmony.Patch(poison, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureDeathDoom)));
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
                var players = Enumerable.Range(1, count).Select(i => Player.CreateForNewRun<Necrobinder>(UnlockState.all, (ulong)i)).ToList();
                var run = RunState.CreateForTest(players, seed: "DEATH");
                var combat = new CombatState(runState: run);
                foreach (var p in players) { combat.AddPlayer(p); p.ResetCombatState(); }
                var spit = combat.CreateCard<DeathBall>(players[0]);
                players[0].PlayerCombatState!.Hand.AddInternal(spit);
                if (upgrade) { spit.UpgradeInternal(); spit.FinalizeUpgradeInternal(); }
                Check(spit.Type == CardType.Attack && spit.Rarity == CardRarity.Uncommon && spit.EnergyCost.GetResolved() == 1, "Death Ball stats");
                Check(spit.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Death Ball multiplayer-only");
                Check(typeof(DeathBall).GetCustomAttributes(false).Any(a => a.GetType().Name.Contains("Pool")), "Death Ball pool registration");
                Check(spit.DynamicVars.Doom.BaseValue == 15 && spit.DynamicVars["Increase"].BaseValue == (upgrade ? 20 : 15), "Death Ball starting Doom/upgrade");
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
                    decimal before = spit.DynamicVars.Doom.BaseValue;
                    var location = (CardLocation)AccessTools.Method(typeof(DeathBall), "GetResultLocationForCardPlay").Invoke(spit, null)!;
                    Check(location.player != actor && location.player.Creature.IsAlive && location.pileType == PileType.Draw && location.position == CardPilePosition.Random, "Death Ball passing location");
                    recipientSequence.Add(location.player.NetId);
                    foreach (var s in steels) s.BeforeCardPlayed(play).GetAwaiter().GetResult();
                    DeathDooms.Clear(); SteelBlocks.Clear(); StimulationDraws.Clear(); StimulationEnergy.Clear();
                    ((Task)AccessTools.Method(typeof(DeathBall), "OnPlay").Invoke(spit, [ctx, play])!).GetAwaiter().GetResult();
                    Check(DeathDooms.Count == 1 && DeathDooms[0] == (target, before), $"Death Ball applies pre-growth Doom to target: calls={DeathDooms.Count}, expected={before}, actual={string.Join(",", DeathDooms.Select(x => x.Amount))}");
                    foreach (var p in parties) p.AfterCardPlayed(ctx, play).GetAwaiter().GetResult();
                    Check(spit.DynamicVars.Doom.BaseValue == before + (upgrade ? 20 : 15), "Played Death Ball must only get its own growth");
                    Check(native.DynamicVars.Damage.BaseValue == 10 + (turn + 1) * 5 * stacks, "Death Ball did not grow native Balls");
                    foreach (var d in diets) d.AfterCardPlayed(ctx, play).GetAwaiter().GetResult();
                    foreach (var s in steels) s.AfterCardPlayed(ctx, play).GetAwaiter().GetResult();
                    Check(StimulationDraws.Count == 1 && StimulationDraws[0] == (actor, 1m) && StimulationEnergy.Count == 1 && StimulationEnergy[0] == (actor, (decimal)stacks), "Death Ball Diet actor reward");
                    Check(SteelBlocks.Count == 1 && SteelBlocks[0] == (actor.Creature, decimal.Floor(before / 5 + 0.5m) * stacks + 5), "Death Ball Steel pre-growth Doom block");
                    var copies = splits.SelectMany(p => (IReadOnlyList<CardModel>)AccessTools.Method(typeof(SplitMyBallsPower), "CreateCopies").Invoke(p, [play])!).ToList();
                    Check(copies.Count == stacks && copies.All(c => c is DeathBall && c.Owner != actor && c.IsUpgraded == upgrade && c.DynamicVars.Doom.BaseValue == spit.DynamicVars.Doom.BaseValue), "Death Ball split identity/owner/value");
                    foreach (var copy in copies) foreach (var party in parties) party.AfterCardEnteredCombat(copy).GetAwaiter().GetResult();
                    Check(copies.All(c => c.DynamicVars.Doom.BaseValue == spit.DynamicVars.Doom.BaseValue), "Split copies received shared scaling twice");
                    spit.RemoveFromCurrentPile(silent: true);
                    spit.GiveToAnotherPlayer(location.player);
                    location.player.PlayerCombatState!.Hand.AddInternal(spit);
                }
                string key = count + "/" + upgrade + "/" + stacks;
                string sequence = string.Join(",", recipientSequence);
                if (repeat == 0) sequences[key] = sequence; else Check(sequences[key] == sequence, "Death Ball RNG not deterministic");
                decimal grown = spit.DynamicVars.Doom.BaseValue;
                if (upgrade) { spit.DowngradeInternal(); Check(spit.DynamicVars.Doom.BaseValue == grown && spit.DynamicVars["Increase"].BaseValue == 15, "Downgrade lost Doom growth"); }
                var nativePlay = new CardPlay { Card = native, Player = native.Owner, Target = null, ResultPile = PileType.Draw,
                    Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                foreach (var p in parties) p.AfterCardPlayed(ctx, nativePlay).GetAwaiter().GetResult();
                Check(spit.DynamicVars.Doom.BaseValue == grown + 5 * stacks, "Native Ball must grow Death Ball Doom");
                var fresh = combat.CreateCard<DeathBall>(players[0]);
                foreach (var p in parties) p.AfterCardEnteredCombat(fresh).GetAwaiter().GetResult();
                Check(fresh.DynamicVars.Doom.BaseValue == 15 + 20 * stacks, "New Death Ball catches up shared growth");
                foreach (var p in players.Where(p => p != spit.Owner)) p.Creature.SetCurrentHpInternal(0);
                var fallback = (CardLocation)AccessTools.Method(typeof(DeathBall), "GetResultLocationForCardPlay").Invoke(spit, null)!;
                Check(fallback.pileType == PileType.Discard && fallback.player == spit.Owner, "No living teammate fallback");
            }
        }
        finally
        {
            foreach (var method in new[] { poison, draw, energy, block }) harmony.Unpatch(method, HarmonyPatchType.Prefix, harmony.Id);
        }
        Godot.GD.Print("PASS: Death Ball: 2-4 players, 15/15(20) Doom, passing, all four powers, stacks, mixed Ball types, clones, downgrade, dead allies, and deterministic RNG");
    }
}
