using HarmonyLib;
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
    private void CheckSplitMyBalls()
    {
        var allCards = AccessTools.FieldRefAccess<CombatState, List<CardModel>>("_allCards");
        var extraDamage = AccessTools.FieldRefAccess<TheBall, decimal>("_extraDamageFromPlays");
        CardPlay Play(CardModel card, Player actor) => new() { Card = card, Player = actor, Target = null,
            ResultPile = PileType.Draw, Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };

        var replay = new Dictionary<string, string>();
        for (int repeat = 0; repeat < 2; repeat++)
        foreach (int count in new[] { 2, 3, 4 })
        foreach (int stacks in new[] { 1, 2, 3 })
        for (int seed = 0; seed < 12; seed++)
        {
            var players = Enumerable.Range(1, count).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)).ToList();
            var run = RunState.CreateForTest(players, seed: "SPLIT" + seed);
            var combat = new CombatState(runState: run);
            foreach (var player in players) { combat.AddPlayer(player); player.ResetCombatState(); }
            var split = combat.CreateCard<SplitMyBalls>(players[0]);
            Check(split.Type == CardType.Power && split.Rarity == CardRarity.Rare, "Split type/rarity");
            Check(split.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Split must be multiplayer-only");
            Check(split.EnergyCost.GetResolved() == 2, "Split base cost");
            var makeBall = AccessTools.Method(typeof(SplitMyBalls), "CreateGrantedBall");
            var normalGift = (TheBall)makeBall.Invoke(split, new object[] { combat })!;
            Check(!normalGift.IsUpgraded && normalGift.DynamicVars["Increase"].BaseValue == 10, "Base Split must grant a normal Ball");
            split.UpgradeInternal(); split.FinalizeUpgradeInternal();
            var upgradedGift = (TheBall)makeBall.Invoke(split, new object[] { combat })!;
            Check(upgradedGift.IsUpgraded && upgradedGift.DynamicVars["Increase"].BaseValue == 15, "Upgraded Split must grant The Ball+");
            Check(split.EnergyCost.GetResolved() == 2, "Split upgraded cost must stay 2");
            var location = (CardLocation)AccessTools.Method(typeof(CardModel), "GetResultLocationForCardPlay").Invoke(split, null)!;
            Check(location.pileType == PileType.None, "Split must be consumed as a Power");
            var powers = players.Select(p => {
                var power = (SplitMyBallsPower)ModelDb.Power<SplitMyBallsPower>().ToMutable();
                power.ApplyInternal(p.Creature, stacks, silent: true);
                return power;
            }).ToList();
            var parties = players.Select(p => {
                var power = (BallPartyPower)ModelDb.Power<BallPartyPower>().ToMutable();
                power.ApplyInternal(p.Creature, 5, silent: true);
                return power;
            }).ToList();
            List<TheBall> Dispatch(CardPlay play)
            {
                int before = allCards(combat).Count;
                foreach (var power in powers) power.AfterCardPlayedLate(new ThrowingPlayerChoiceContext(), play).GetAwaiter().GetResult();
                return allCards(combat).Skip(before).Cast<TheBall>().ToList();
            }
            Check(Dispatch(Play(split, players[0])).Count == 0, "Non-Ball play created copies");
            var ball = combat.CreateCard<TheBall>(players[0]);
            ball.UpgradeInternal(); ball.FinalizeUpgradeInternal();
            // Native OnPlay has already increased this upgraded Ball by 15.
            ball.DynamicVars.Damage.BaseValue = 25;
            extraDamage(ball) = 15;
            var play = Play(ball, players[0]);
            foreach (var party in parties) party.AfterCardPlayed(new ThrowingPlayerChoiceContext(), play).GetAwaiter().GetResult();
            var copies = Dispatch(play);
            Check(copies.Count == stacks, "Expected one extra Ball per stack, not per player");
            Check(copies.Distinct().Count() == stacks && copies.All(c => !ReferenceEquals(c, ball)), "Copies must be independent objects");
            Check(copies.All(c => c.Owner != play.Player && c.Owner.Creature.IsAlive), "Copy sent to player who played Ball");
            Check(copies.All(c => c.CloneOf == ball && c.CurrentUpgradeLevel == 1), "Native clone identity or upgrade lost");
            Check(copies.All(c => c.DynamicVars.Damage.BaseValue == 25 && extraDamage(c) == 15), "Copy did not inherit post-play damage");
            foreach (var copy in copies)
                foreach (var party in parties) party.AfterCardEnteredCombat(copy).GetAwaiter().GetResult();
            Check(copies.All(c => c.DynamicVars.Damage.BaseValue == 25), "Ball Party re-applied old shared damage to clone");
            string key = $"{count}/{stacks}/{seed}";
            string owners = string.Join(",", copies.Select(c => c.Owner.NetId));
            if (repeat == 0) replay[key] = owners;
            else Check(replay[key] == owners, "Same seed gave different recipients");

            // A generated copy can be played later and split again, without
            // creating any recursive copy cascade when it merely enters a pile.
            var next = copies[0];
            next.DynamicVars.Damage.BaseValue += 15; extraDamage(next) += 15;
            var nextPlay = Play(next, next.Owner);
            foreach (var party in parties) party.AfterCardPlayed(new ThrowingPlayerChoiceContext(), nextPlay).GetAwaiter().GetResult();
            var nextCopies = Dispatch(nextPlay);
            Check(nextCopies.Count == stacks && nextCopies.All(c => c.Owner != nextPlay.Player), "Playing a copied Ball must split normally");
            Check(nextCopies.All(c => c.DynamicVars.Damage.BaseValue == next.DynamicVars.Damage.BaseValue), "Second-generation damage drift");
            nextCopies[0].DowngradeInternal();
            Check(nextCopies[0].DynamicVars.Damage.BaseValue == next.DynamicVars.Damage.BaseValue, "Copied damage lost when downgraded");

            // Original owner may already differ from the actual actor. Exclude
            // the actor, not whoever receives the original Ball.
            ball.GiveToAnotherPlayer(players[1]);
            var passedCopies = Dispatch(play);
            Check(passedCopies.All(c => c.Owner != players[0]), "Recipient filter used card.Owner rather than CardPlay.Player");
            if (count == 2) Check(passedCopies.All(c => c.Owner == ball.Owner), "Two-player copies must go to original's recipient");
            players[0].Creature.SetCurrentHpInternal(0);
            var afterDeath = Dispatch(Play(next, players[1]));
            Check(afterDeath.Count == (count == 2 ? 0 : stacks), "Leader death or no-eligible-recipient behavior incorrect");
            Check(afterDeath.All(c => c.Owner.Creature.IsAlive && c.Owner != players[1]), "Copy sent to dead player or actor");
        }
        Check(replay.Where(pair => pair.Key.StartsWith("3/3/")).SelectMany(pair => pair.Value.Split(',')).Distinct().Count() == 2,
            "Three-player random choice did not reach both eligible teammates");
        Godot.GD.Print("PASS: Split My Balls: 2-4 players, 1-3 stacks, deterministic recipients, native clones, actor exclusion, leader death, Ball Party interaction and copied-Ball replays");
    }
}
