using BaseLib.Utils;
using SpireFriends.SpireFriendsCode.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.Relics;

public abstract class MimicRelic : SpireFriendsRelic
{
    internal abstract int Copies { get; }
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => MimicDraws.Tips;
    protected bool HasAlly => Owner.RunState.Players.Any(p => p != Owner && p.Creature.IsAlive);

    private MimicDraws? _draws;
    public override Task BeforeSideTurnStart(PlayerChoiceContext context, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState state)
    {
        _draws = MimicDraws.Begin(this, Owner, side, participants);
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

// Exactly one source collects each recipient's draw pool. Resolve relics in inventory
// order, then the potion, so no source can pick a card another already copied.
internal sealed class MimicDraws(Player owner)
{
    internal static IEnumerable<IHoverTip> Tips => [
        new HoverTip(new LocString("relics", "SPIREFRIENDS-MIMIC.title"),
                     new LocString("relics", "SPIREFRIENDS-MIMIC.description")),
        HoverTipFactory.FromKeyword(CardKeyword.Ethereal)];

    private readonly List<(Player Ally, CardModel Card)> _pool = [];

    private static IEnumerable<MimicRelic> Active(Player player) =>
        player.Relics.OfType<MimicRelic>().Where(r => !r.IsMelted);

    internal static MimicDraws? Begin(AbstractModel source, Player player, CombatSide side,
        IReadOnlyList<Creature> participants)
    {
        if (side != CombatSide.Player || !participants.Contains(player.Creature)) return null;
        AbstractModel? first = Active(player).FirstOrDefault();
        first ??= player.Creature.GetPower<MimicPower>();
        return first == source ? new MimicDraws(player) : null;
    }

    internal void Record(CardModel card, bool fromHandDraw)
    {
        if (fromHandDraw && card.Owner != owner && card.Owner.Creature.IsAlive &&
            !_pool.Any(d => ReferenceEquals(d.Card, card)))
            _pool.Add((card.Owner, card));
    }

    internal static Task Finish(ref MimicDraws? draws, CombatSide side)
    {
        var batch = draws;
        draws = null;
        return batch != null && side == CombatSide.Player ? batch.Resolve() : Task.CompletedTask;
    }

    private async Task Resolve()
    {
        if (!owner.Creature.IsAlive) return;
        _pool.RemoveAll(d => !d.Ally.Creature.IsAlive);
        foreach (var relic in Active(owner).ToArray())
        {
            if (_pool.Count == 0) return;
            relic.Flash();
            await Copy(relic, relic.Copies);
        }
        if (_pool.Count > 0 && owner.Creature.GetPower<MimicPower>() is { } power)
        {
            power.NotifyCopies();
            await Copy(power, power.Amount);
        }
    }

    private async Task Copy(AbstractModel source, int amount)
    {
        for (int i = 0; i < amount && _pool.Count > 0; i++)
        {
            int index = owner.RunState.Rng.CombatCardGeneration.NextInt(_pool.Count);
            var card = _pool[index].Card;
            _pool.RemoveAt(index);
            var copy = card.CreateCloneForPlayer(owner);
            copy.AddKeyword(CardKeyword.Ethereal);
            Patches.MimicHighlight.Mark(copy);
            await CardPileCmd.Add(copy, PileType.Hand, clonedBy: source);
        }
    }
}

[Pool(typeof(SharedRelicPool))]
public sealed class TwistedTwig : MimicRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    internal override int Copies => 1;
}

[Pool(typeof(SharedRelicPool))]
public sealed class BrokenBranch : MimicRelic
{
    public override RelicRarity Rarity => RelicRarity.Ancient;
    internal const int MimicAmount = 2;
    internal override int Copies => MimicAmount;
}

[Pool(typeof(SharedRelicPool))]
public sealed class CorruptedCucumber : MimicRelic
{
    public override RelicRarity Rarity => RelicRarity.Ancient;
    internal override int Copies => 5;
    public override decimal ModifyHandDraw(Player player, decimal count) =>
        player == Owner && HasAlly ? Math.Max(0m, count - 3) : count;
    public override decimal ModifyMaxEnergy(Player player, decimal amount) =>
        player == Owner && HasAlly ? amount + 1 : amount;
}
