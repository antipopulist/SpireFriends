using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using SpireFriends.SpireFriendsCode.Relics;

namespace SpireFriends.SpireFriendsCode.Powers;

public sealed class MimicPower : SpireFriendsPower
{
    public override string CustomPackedIconPath => "res://SpireFriends/images/relics/broken_branch.png";
    public override string CustomBigIconPath => "res://SpireFriends/images/relics/big/broken_branch.png";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    internal void NotifyCopies() => Flash();

    private MimicDraws? _draws;
    public override Task BeforeSideTurnStart(PlayerChoiceContext context, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState state)
    {
        _draws = Owner.Player is { } player ? MimicDraws.Begin(this, player, side, participants) : null;
        return Task.CompletedTask;
    }

    public override Task AfterCardDrawnEarly(PlayerChoiceContext context, CardModel card, bool fromHandDraw)
    {
        _draws?.Record(card, fromHandDraw);
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState state)
        => MimicDraws.Finish(ref _draws, side);
}
