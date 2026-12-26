using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;

namespace SpireFriends.SpireFriendsCode.Powers;

public sealed class ChoicesChoicesPower : SpireFriendsPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://images/ui/combat/energy_star.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    // Count extra plays, preserving the original play and any other replay effects.
    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount) =>
        card.Owner.Creature == Owner ? playCount + Amount : playCount;

    public override Task AfterModifyingCardPlayCount(CardModel card) => PowerCmd.Remove(this);
}
