using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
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
    // Capture calls at the native command boundary. These tests check routing
    // and amounts without needing a live combat scene to animate draws.
    private static readonly List<(Player Player, decimal Amount)> StimulationDraws = new();
    private static readonly List<(Player Player, decimal Amount)> StimulationEnergy = new();
    private static bool CaptureStimulationDraw(decimal count, Player player, ref Task<IEnumerable<CardModel>> __result)
    {
        StimulationDraws.Add((player, count));
        __result = Task.FromResult<IEnumerable<CardModel>>(Array.Empty<CardModel>());
        return false;
    }
    private static bool CaptureStimulationEnergy(decimal amount, Player player, ref Task __result)
    {
        StimulationEnergy.Add((player, amount));
        __result = Task.CompletedTask;
        return false;
    }

    private void CheckBallStimulation()
    {
        Check(new ModelId("CARD", "SPIREFRIENDS-BALLANCED_DIET").Entry == "SPIREFRIENDS-" + ModelDb.Card<BallStimulation>().Id.Entry,
            "Legacy Ballanced Diet card ID did not resolve to Ball Stimulation");
        Check(new ModelId("POWER", "SPIREFRIENDS-BALLANCED_DIET_POWER").Entry == "SPIREFRIENDS-" + ModelDb.Power<BallStimulationPower>().Id.Entry,
            "Legacy Ballanced Diet power ID did not resolve to Ball Stimulation");
        var draw = AccessTools.Method(typeof(CardPileCmd), nameof(CardPileCmd.Draw),
            new[] { typeof(PlayerChoiceContext), typeof(decimal), typeof(Player), typeof(bool) });
        var energy = AccessTools.Method(typeof(PlayerCmd), nameof(PlayerCmd.GainEnergy));
        var harmony = new Harmony("SpireFriends.BallStimulationTests");
        harmony.Patch(draw, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureStimulationDraw)));
        harmony.Patch(energy, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureStimulationEnergy)));
        try
        {
            foreach (int count in new[] { 2, 3, 4 })
            for (int normal = 0; normal <= 2; normal++)
            for (int upgraded = 0; upgraded <= 2; upgraded++)
            {
                if (normal + upgraded == 0) continue;
                var players = Enumerable.Range(1, count).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)).ToList();
                var run = RunState.CreateForTest(players, seed: "DIET");
                var combat = new CombatState(runState: run);
                foreach (var player in players) { combat.AddPlayer(player); player.ResetCombatState(); }
                var card = combat.CreateCard<BallStimulation>(players[0]);
                Check(card.Type == CardType.Power && card.Rarity == CardRarity.Rare, "Diet type/rarity");
                Check(card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Diet must be multiplayer-only");
                Check(card.EnergyCost.GetResolved() == 2, "Diet base cost");
                var makeBall = AccessTools.Method(typeof(BallStimulation), "CreateGrantedBall");
                var normalBall = (TheBall)makeBall.Invoke(card, new object[] { combat })!;
                Check(!normalBall.IsUpgraded && normalBall.Owner == players[0], "Diet must grant a normal Ball to its user");
                card.UpgradeInternal(); card.FinalizeUpgradeInternal();
                var upgradedBall = (TheBall)makeBall.Invoke(card, new object[] { combat })!;
                Check(upgradedBall.IsUpgraded && upgradedBall.Owner == players[0], "Diet+ must grant The Ball+ to its user");
                Check(card.EnergyCost.GetResolved() == 2, "Diet+ must still cost 2");
                var location = (CardLocation)AccessTools.Method(typeof(CardModel), "GetResultLocationForCardPlay").Invoke(card, null)!;
                Check(location.pileType == PileType.None, "Diet must be consumed as a Power");
                var powers = players.Select(p => {
                    var power = (BallStimulationPower)ModelDb.Power<BallStimulationPower>().ToMutable();
                    power.ApplyInternal(p.Creature, normal + upgraded, silent: true);
                    for (int i = 0; i < upgraded; i++)
                        AccessTools.Method(typeof(BallStimulationPower), "AddUpgradedStack").Invoke(power, null);
                    return power;
                }).ToList();
                foreach (var actor in players)
                {
                    // Deliberately change ownership before invoking the hook.
                    // Rewards must follow the actor, not the Ball's current owner.
                    var ball = combat.CreateCard<TheBall>(players.First(p => p != actor));
                    var play = new CardPlay { Card = ball, Player = actor, Target = null, ResultPile = PileType.Draw,
                        Resources = default, IsAutoPlay = true, PlayIndex = 0, PlayCount = 1 };
                    StimulationDraws.Clear(); StimulationEnergy.Clear();
                    foreach (var power in powers) power.AfterCardPlayed(new ThrowingPlayerChoiceContext(), play).GetAwaiter().GetResult();
                    Check(StimulationEnergy.Count == 1 && StimulationEnergy[0] == (actor, (decimal)(normal + upgraded)), "Energy must count every stack and go to actor");
                    Check(upgraded == 0 ? StimulationDraws.Count == 0 : StimulationDraws.Count == 1 && StimulationDraws[0] == (actor, (decimal)upgraded), "Draw must count upgraded stacks only and go to actor");
                    // A second play (including replay effects) should trigger again.
                    foreach (var power in powers) power.AfterCardPlayed(new ThrowingPlayerChoiceContext(), play).GetAwaiter().GetResult();
                    Check(StimulationEnergy.Count == 2 && StimulationDraws.Count == (upgraded > 0 ? 2 : 0), "Second Ball trigger");
                }
                var notBall = new CardPlay { Card = card, Player = players[0], Target = null, ResultPile = PileType.None,
                    Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                StimulationDraws.Clear(); StimulationEnergy.Clear();
                foreach (var power in powers) power.AfterCardPlayed(new ThrowingPlayerChoiceContext(), notBall).GetAwaiter().GetResult();
                Check(StimulationDraws.Count == 0 && StimulationEnergy.Count == 0, "Non-Ball card triggered Diet");
                var cloned = (BallStimulationPower)powers[0].MutableClone();
                Check(cloned.DynamicVars["BonusDraw"].BaseValue == upgraded, "Cloning lost upgraded stack count");
                AccessTools.Method(typeof(BallStimulationPower), "AddUpgradedStack").Invoke(cloned, null);
                Check(powers[0].DynamicVars["BonusDraw"].BaseValue == upgraded, "Cloned power shares mutable draw state");
                Check(ModelDb.Power<BallStimulationPower>().ToMutable().DynamicVars["BonusDraw"].BaseValue == 0, "Draw bonus leaked into a fresh power");
            }
        }
        finally
        {
            harmony.Unpatch(draw, HarmonyPatchType.Prefix, harmony.Id);
            harmony.Unpatch(energy, HarmonyPatchType.Prefix, harmony.Id);
        }
        Godot.GD.Print("PASS: Ball Stimulation: 2-4 players, mixed upgrades, actor-only rewards, repeat plays, granted Ball upgrades, Power consumption, cost and isolated bonus state");
    }
}
