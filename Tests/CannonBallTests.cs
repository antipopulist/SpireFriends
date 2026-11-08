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
                Check(cannon.Type == CardType.Skill && cannon.Rarity == CardRarity.Uncommon && cannon.EnergyCost.GetResolved() == 1, "Cannon stats");
                Check(cannon.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Cannon MP restriction");
                Check(cannon.Keywords.Contains(CardKeyword.Exhaust), "Cannon Ball and Cannon Ball+ must Exhaust");
                var cannonLocation = (CardLocation)AccessTools.Method(typeof(CardModel), "GetResultLocationForCardPlay").Invoke(cannon, null)!;
                Check(cannonLocation.pileType == PileType.Exhaust, "Cannon Ball must go to Exhaust pile");
                var choose = AccessTools.Method(typeof(CannonBall), "ChooseFuel");
                var damage = AccessTools.Method(typeof(CannonBall), "FuelDamage");
                var create = AccessTools.Method(typeof(CannonBall), "CreateBall");
                Check(choose.Invoke(cannon, null) == null && (decimal)damage.Invoke(null, new object?[] { null })! == 0, "No-Attack fallback");
                var ordinary = (TheBall)create.Invoke(cannon, new object[] { combat, 0m })!;
                Check(ordinary.DynamicVars.Damage.BaseValue == 10 && ordinary.IsUpgraded == upgraded, "No-fuel Ball/upgrade");
                var fuel = combat.CreateCard<TheBall>(players[0]);
                fuel.DynamicVars.Damage.BaseValue = 17;
                players[0].PlayerCombatState!.Hand.AddInternal(fuel);
                Check(ReferenceEquals(choose.Invoke(cannon, null), fuel), "Fuel excludes Skills");
                Check((decimal)damage.Invoke(null, new object[] { fuel })! == 17, "Fuel base damage");
                var ball = (TheBall)create.Invoke(cannon, new object[] { combat, 17m })!;
                players[0].PlayerCombatState!.Hand.AddInternal(ball);
                Check(ball.DynamicVars.Damage.BaseValue == 27 && ball.DynamicVars["Increase"].BaseValue == (upgraded ? 15 : 10), "Cannon bonus and upgraded growth");
                var locationMethod = AccessTools.Method(typeof(TheBall), "GetResultLocationForCardPlay");

                var location = (CardLocation)locationMethod.Invoke(ball, null)!;
                Check(location.player != players[0] && location.pileType == PileType.Draw && location.position == CardPilePosition.Random, "Launch must shuffle into teammate draw pile");

                location = (CardLocation)locationMethod.Invoke(ball, null)!;
                Check(location.pileType == PileType.Draw, "Subsequent plays restore normal passing");
                var clone = ball.CreateCloneForPlayer(players[1]);
                Check(clone.DynamicVars.Damage.BaseValue == 27 && clone.IsUpgraded == upgraded, "Copy preserves Cannon bonus");
                if (upgraded) { ball.DowngradeInternal(); Check(ball.DynamicVars.Damage.BaseValue == 27, "Downgrade loses Cannon bonus"); }
                var fuel2 = combat.CreateCard<TheBall>(players[0]);
                players[0].PlayerCombatState!.Hand.AddInternal(fuel2);
                var selected = new HashSet<CardModel>();
                for (int i = 0; i < 40; i++) selected.Add((CardModel)choose.Invoke(cannon, null)!);
                Check(selected.Contains(fuel) && selected.Contains(fuel2) && !selected.Contains(cannon), "Random fuel selection");
            }
            GD.Print("PASS: Cannon Ball stats, fuel, fallback, Ball+, bonus persistence, and 2–4-player draw-pile passing.");
        }

    }
}
