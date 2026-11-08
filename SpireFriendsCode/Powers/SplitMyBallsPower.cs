using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace SpireFriends.SpireFriendsCode.Powers;

public sealed class SplitMyBallsPower : CasterVisibleTeamPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayedLate(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // Late runs after native growth and Ball Party's shared scaling. Cloning
        // now preserves the played Ball's current damage without another +5.
        foreach (var copy in CreateCopies(cardPlay))
            await CardPileCmd.Add(copy, PileType.Draw, CardPilePosition.Random, clonedBy: this);
    }

    internal IReadOnlyList<CardModel> CreateCopies(CardPlay cardPlay)
    {
        var ball = cardPlay.Card;
        if (!BallFamily.IsBall(ball) || Amount <= 0) return Array.Empty<CardModel>();
        // All teammates have the buff; only one executes its shared effect.
        var leader = CombatState.Players.Where(p => p.Creature.IsAlive)
            .Select(p => p.Creature.GetPower<SplitMyBallsPower>()).FirstOrDefault(p => p != null);
        if (!ReferenceEquals(leader, this)) return Array.Empty<CardModel>();

        // Card.Owner can change as the original is passed. CardPlay.Player is
        // the player who actually played it and must never receive a new copy.
        var recipients = CombatState.Players
            .Where(p => p != cardPlay.Player && p.Creature.IsAlive).ToList();
        if (recipients.Count == 0) return Array.Empty<CardModel>();

        var copies = new List<CardModel>(Amount);
        for (int i = 0; i < Amount; i++)
        {
            var recipient = CombatState.RunState.Rng.CombatTargets.NextItem(recipients);
            // A real native clone retains upgrades, damage, enchantments, and
            // Ball Party's credit. Creating a card does not trigger another play.
            copies.Add(ball.CreateCloneForPlayer(recipient!));
        }
        return copies;
    }
}
