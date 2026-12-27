using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;
using SpireFriends.SpireFriendsCode.Relics;

public partial class Runner
{
    private static readonly List<(CardModel Card, PileType Pile, Player? Creator)> BallRelicGrants = new();
    private static bool CaptureBallRelicGrant(CardModel card, PileType newPileType, Player? creator, ref Task<CardPileAddResult> __result)
    {
        BallRelicGrants.Add((card, newPileType, creator));
        __result = Task.FromResult(default(CardPileAddResult)!);
        return false;
    }

    private void CheckTheBallRelic()
    {
        var harmony = new Harmony("SpireFriends.BallRelicTests");
        var add = AccessTools.Method(typeof(CardPileCmd), nameof(CardPileCmd.AddGeneratedCardToCombat));
        harmony.Patch(add, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureBallRelicGrant)));
        try
        {
            var seen = new Dictionary<Type, int>();
            var expectedCosts = new Dictionary<Type, int> { [typeof(BallParty)] = 3, [typeof(SplitMyBalls)] = 3,
                [typeof(BallStimulation)] = 3, [typeof(BallsOfSteel)] = 1 };
            foreach (int count in new[] { 2, 3, 4 })
            for (int seed = 0; seed < 32; seed++)
            {
                string? firstSequence = null;
                for (int repeat = 0; repeat < 2; repeat++)
                {
                    var players = Enumerable.Range(1, count).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)).ToList();
                    var run = RunState.CreateForTest(players, seed: "BALLRELIC" + seed);
                    var combat = new CombatState(runState: run);
                    foreach (var p in players) { combat.AddPlayer(p); p.ResetCombatState(); }
                    var relics = players.Select(p => {
                        var relic = (TheBallRelic)ModelDb.Relic<TheBallRelic>().ToMutable();
                        p.AddRelicInternal(relic);
                        Check(relic.Rarity == RelicRarity.Uncommon && relic.IsAllowed(run), "Ball relic rarity or multiplayer eligibility");
                        return relic;
                    }).ToList();
                    BallRelicGrants.Clear();
                    foreach (var player in players)
                    foreach (var relic in relics)
                        relic.BeforeHandDraw(player, new ThrowingPlayerChoiceContext(), combat).GetAwaiter().GetResult();
                    Check(BallRelicGrants.Count == count, "Must generate one card per owner, not per teammate");
                    string sequence = string.Join(",", BallRelicGrants.Select(g => g.Card.Id.Entry));
                    if (repeat == 0) firstSequence = sequence;
                    else Check(sequence == firstSequence, "Same seed must replay deterministically");
                    for (int i = 0; i < count; i++)
                    {
                        var grant = BallRelicGrants[i];
                        var card = grant.Card;
                        Check(expectedCosts.ContainsKey(card.GetType()), "Wrong Power generated");
                        Check(card.Owner == players[i] && grant.Creator == players[i] && grant.Pile == PileType.Hand, "Power must go to relic owner's hand");
                        Check(card.Type == CardType.Power && !card.IsUpgraded && combat.ContainsCard(card), "Power must be an unupgraded combat copy");
                        Check(card.EnergyCost.GetResolved() == 0, "Generated Power must be free on opening turn");
                        card.EnergyCost.EndOfTurnCleanup();
                        Check(card.EnergyCost.GetResolved() == expectedCosts[card.GetType()], "Free cost must expire at turn end");
                        seen[card.GetType()] = seen.GetValueOrDefault(card.GetType()) + 1;
                    }
                    foreach (var p in players) p.PlayerCombatState!.IncrementTurnNumber();
                    BallRelicGrants.Clear();
                    foreach (var player in players)
                    foreach (var relic in relics)
                        relic.BeforeHandDraw(player, new ThrowingPlayerChoiceContext(), combat).GetAwaiter().GetResult();
                    Check(BallRelicGrants.Count == 0, "Relic triggered after opening turn");
                    // The same relic instances must work again in the next combat.
                    foreach (var p in players) p.ResetCombatState();
                    foreach (var player in players)
                    foreach (var relic in relics)
                        relic.BeforeHandDraw(player, new ThrowingPlayerChoiceContext(), combat).GetAwaiter().GetResult();
                    Check(BallRelicGrants.Count == count, "Relic failed to trigger next combat");
                }
            }
            Check(seen.Count == 4, "All four Powers must be reachable");
            var solo = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
            Check(!ModelDb.Relic<TheBallRelic>().IsAllowed(RunState.CreateForTest([solo], seed: "BALLSOLO")), "Relic must not appear in solo games");
            Godot.GD.Print("PASS: The Ball relic: 2-4 owners, deterministic selection, all four Powers, owner hand, opening turn only, next combat, cost expiry and multiplayer eligibility");
        }
        finally { harmony.Unpatch(add, HarmonyPatchType.Prefix, harmony.Id); }
    }
}
