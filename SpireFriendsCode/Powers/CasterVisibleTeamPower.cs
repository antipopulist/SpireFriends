using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using SpireFriends.SpireFriendsCode.Patches;

namespace SpireFriends.SpireFriendsCode.Powers;

// Shared effects still exist on every teammate. Only personal casters get icons.
public abstract class CasterVisibleTeamPower : SpireFriendsPower
{
    private bool _personallyApplied;
    protected override bool IsVisibleInternal => _personallyApplied;

    public override Task BeforeApplied(Creature target, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (amount > 0 && target == applier) _personallyApplied = true;
        return Task.CompletedTask;
    }

    public override Task BeforePowerAmountChanged(PowerModel power, decimal amount, Creature target, Creature? applier, CardModel? cardSource)
    {
        if (ReferenceEquals(power, this) && amount > 0 && target == applier) _personallyApplied = true;
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (ReferenceEquals(power, this) && _personallyApplied) TeamPowerIcons.EnsureIcon(this);
        return Task.CompletedTask;
    }
}