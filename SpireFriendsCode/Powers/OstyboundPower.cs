using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;

namespace SpireFriends.SpireFriendsCode.Powers;

public sealed class OstyboundPower : SpireFriendsPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.InstancedPerApplier;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.Static(StaticHoverTip.SummonStatic)];

    public override async Task AfterSummon(PlayerChoiceContext context, Player summoner, decimal amount)
    {
        if (amount <= 0 || Applier != summoner.Creature || !summoner.Creature.IsAlive ||
            Owner.Player is not { } recipient || recipient == summoner || !Owner.IsAlive) return;

        // The game pushes each AfterSummon listener on this action's stack.
        // Allow A -> B -> C, but never send the same chain back to A or B.
        if (context.ModelStack?.OfType<OstyboundPower>().Any(link => link.Applier == Owner) == true) return;
        Flash();
        int stacks = Amount;
        for (int i = 0; i < stacks && Owner.IsAlive; i++)
            await OstyCmd.Summon(context, recipient, amount, this);
    }
}
