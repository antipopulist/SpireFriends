using BaseLib.Utils;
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
    protected abstract int Copies { get; }
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [
        new HoverTip(new LocString("relics", "SPIREFRIENDS-MIMIC.title"),
                     new LocString("relics", "SPIREFRIENDS-MIMIC.description")),
        HoverTipFactory.FromKeyword(CardKeyword.Ethereal)];
    private List<(Player Ally, CardModel Card)>? _draws;
    private IEnumerable<MimicRelic> Active => Owner.Relics.OfType<MimicRelic>().Where(r => !r.IsMelted);
    protected bool HasAlly => Owner.RunState.Players.Any(p => p != Owner && p.Creature.IsAlive);

    // Record once per recipient, even with several Mimic relics. Draw order is
    // shared by peers, and reference identity distinguishes two identical cards.
    public override Task BeforeSideTurnStart(PlayerChoiceContext context, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState state)
    {
        _draws = side == CombatSide.Player && participants.Contains(Owner.Creature) &&
            Active.FirstOrDefault() == this ? [] : null;
        return Task.CompletedTask;
    }

    public override Task AfterCardDrawnEarly(PlayerChoiceContext context, CardModel card, bool fromHandDraw)
    {
        if (_draws != null && fromHandDraw && card.Owner != Owner && card.Owner.Creature.IsAlive &&
            !_draws.Any(d => ReferenceEquals(d.Card, card)))
            _draws.Add((card.Owner, card));
        return Task.CompletedTask;
    }

    // Resolve after all seats have had their draw phase, including seats after ours.
    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState state)
    {
        var pool = _draws;
        _draws = null;
        if (pool == null || side != CombatSide.Player || !Owner.Creature.IsAlive) return;
        pool.RemoveAll(d => !d.Ally.Creature.IsAlive);
        foreach (var relic in Active.ToArray())
        {
            if (pool.Count == 0) break;
            relic.Flash();
            for (int i = 0; i < relic.Copies && pool.Count > 0; i++)
            {
                int index = Owner.RunState.Rng.CombatCardGeneration.NextInt(pool.Count);
                var source = pool[index].Card;
                pool.RemoveAt(index);
                var copy = source.CreateCloneForPlayer(Owner);
                copy.AddKeyword(CardKeyword.Ethereal);
                Patches.MimicHighlight.Mark(copy);
                await CardPileCmd.Add(copy, PileType.Hand, clonedBy: relic);
            }
        }
    }
}

[Pool(typeof(SharedRelicPool))]
public sealed class TwistedTwig : MimicRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    protected override int Copies => 1;
}

[Pool(typeof(SharedRelicPool))]
public sealed class BrokenBranch : MimicRelic
{
    public override RelicRarity Rarity => RelicRarity.Ancient;
    protected override int Copies => 2;
}

[Pool(typeof(SharedRelicPool))]
public sealed class CorruptedCucumber : MimicRelic
{
    public override RelicRarity Rarity => RelicRarity.Ancient;
    protected override int Copies => 5;
    public override decimal ModifyHandDraw(Player player, decimal count) =>
        player == Owner && HasAlly ? Math.Max(0m, count - 3) : count;
    public override decimal ModifyMaxEnergy(Player player, decimal amount) =>
        player == Owner && HasAlly ? amount + 1 : amount;
}
