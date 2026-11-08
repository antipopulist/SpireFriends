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
    private static readonly List<(Player Player, decimal Amount)> DietDraws = new();
    private static readonly List<(Player Player, decimal Amount)> DietEnergy = new();
    private static bool CaptureDietDraw(decimal count, Player player, ref Task<IEnumerable<CardModel>> __result)
    {
        DietDraws.Add((player, count));
        __result = Task.FromResult<IEnumerable<CardModel>>(Array.Empty<CardModel>());
        return false;
    }
    private static bool CaptureDietEnergy(decimal amount, Player player, ref Task __result)
    {
        DietEnergy.Add((player, amount));
        __result = Task.CompletedTask;
        return false;
    }

    private void CheckBallancedDiet()
    {
        var draw = AccessTools.Method(typeof(CardPileCmd), nameof(CardPileCmd.Draw),
            new[] { typeof(PlayerChoiceContext), typeof(decimal), typeof(Player), typeof(bool) });
        var energy = AccessTools.Method(typeof(PlayerCmd), nameof(PlayerCmd.GainEnergy));
        var harmony = new Harmony("SpireFriends.BallancedDietTests");
        harmony.Patch(draw, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureDietDraw)));
        harmony.Patch(energy, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureDietEnergy)));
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
                var card = combat.CreateCard<BallancedDiet>(players[0]);
                Check(card.Type == CardType.Power && card.Rarity == CardRarity.Rare, "Diet type/rarity");
                Check(card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Diet must be multiplayer-only");
                Check(card.EnergyCost.GetResolved() == 2, "Diet base cost");
                var makeBall = AccessTools.Method(typeof(BallancedDiet), "CreateGrantedBall");
                var normalBall = (TheBall)makeBall.Invoke(card, new object[] { combat })!;
                Check(!normalBall.IsUpgraded && normalBall.Owner == players[0], "Diet must grant a normal Ball to its user");
                card.UpgradeInternal(); card.FinalizeUpgradeInternal();
                var upgradedBall = (TheBall)makeBall.Invoke(card, new object[] { combat })!;
                Check(upgradedBall.IsUpgraded && upgradedBall.Owner == players[0], "Diet+ must grant The Ball+ to its user");
                Check(card.EnergyCost.GetResolved() == 2, "Diet+ must still cost 2");
                var location = (CardLocation)AccessTools.Method(typeof(CardModel), "GetResultLocationForCardPlay").Invoke(card, null)!;
                Check(location.pileType == PileType.None, "Diet must be consumed as a Power");
                var powers = players.Select(p => {
                    var power = (BallancedDietPower)ModelDb.Power<BallancedDietPower>().ToMutable();
                    power.ApplyInternal(p.Creature, normal + upgraded, silent: true);
                    for (int i = 0; i < upgraded; i++)
                        AccessTools.Method(typeof(BallancedDietPower), "AddUpgradedStack").Invoke(power, null);
                    return power;
                }).ToList();
                foreach (var actor in players)
                {
                    // Deliberately change ownership before invoking the hook.
                    // Rewards must follow the actor, not the Ball's current owner.
                    var ball = combat.CreateCard<TheBall>(players.First(p => p != actor));
                    var play = new CardPlay { Card = ball, Player = actor, Target = null, ResultPile = PileType.Draw,
                        Resources = default, IsAutoPlay = true, PlayIndex = 0, PlayCount = 1 };
                    DietDraws.Clear(); DietEnergy.Clear();
                    foreach (var power in powers) power.AfterCardPlayed(new ThrowingPlayerChoiceContext(), play).GetAwaiter().GetResult();
                    Check(DietDraws.Count == 1 && DietDraws[0] == (actor, (decimal)(normal + upgraded)), "Draw multiplied by players or went to wrong player");
                    Check(upgraded == 0 ? DietEnergy.Count == 0 : DietEnergy.Count == 1 && DietEnergy[0] == (actor, (decimal)upgraded), "Energy must count upgraded stacks only and go to actor");
                    // A second play (including replay effects) should trigger again.
                    foreach (var power in powers) power.AfterCardPlayed(new ThrowingPlayerChoiceContext(), play).GetAwaiter().GetResult();
                    Check(DietDraws.Count == 2, "A second Ball play must trigger another draw");
                }
                var notBall = new CardPlay { Card = card, Player = players[0], Target = null, ResultPile = PileType.None,
                    Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                DietDraws.Clear(); DietEnergy.Clear();
                foreach (var power in powers) power.AfterCardPlayed(new ThrowingPlayerChoiceContext(), notBall).GetAwaiter().GetResult();
                Check(DietDraws.Count == 0 && DietEnergy.Count == 0, "Non-Ball card triggered Diet");
                var cloned = (BallancedDietPower)powers[0].MutableClone();
                Check(cloned.DynamicVars["BonusEnergy"].BaseValue == upgraded, "Cloning lost upgraded stack count");
                AccessTools.Method(typeof(BallancedDietPower), "AddUpgradedStack").Invoke(cloned, null);
                Check(powers[0].DynamicVars["BonusEnergy"].BaseValue == upgraded, "Cloned power shares mutable energy state");
                Check(ModelDb.Power<BallancedDietPower>().ToMutable().DynamicVars["BonusEnergy"].BaseValue == 0, "Energy bonus leaked into a fresh power");
            }
        }
        finally
        {
            harmony.Unpatch(draw, HarmonyPatchType.Prefix, harmony.Id);
            harmony.Unpatch(energy, HarmonyPatchType.Prefix, harmony.Id);
        }
        Godot.GD.Print("PASS: Ballanced Diet: 2-4 players, mixed upgrades, actor-only rewards, repeat plays, granted Ball upgrades, Power consumption, cost and isolated bonus state");
    }
}
