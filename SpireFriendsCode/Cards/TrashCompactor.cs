using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(DefectCardPool))]
public sealed class TrashCompactor : SpireFriendsCard
{
    public TrashCompactor() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyAlly) { }
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<Dazed>()];

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target?.Player is not { } ally || ally == Owner || !target.IsAlive ||
            ally.PlayerCombatState is not { } state || CombatState is not { } combat) return;

        // Exhaust triggers can draw, move, or generate cards. Only process the original set.
        var junk = state.Hand.Cards.Concat(state.DrawPile.Cards).Concat(state.DiscardPile.Cards)
            .Where(c => c is not FranticEscape && c.Type is CardType.Status or CardType.Curse)
            .ToArray();
        if (junk.Length == 0) return;

        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);
        int exhausted = 0;
        foreach (var card in junk)
        {
            if (card.Pile?.Type is not (PileType.Hand or PileType.Draw or PileType.Discard) || card.Owner != ally)
                continue;
            if (await CardCmd.Exhaust(choiceContext, card) is { success: true })
                exhausted++;
        }

        if (exhausted == 0) return;
        var dazed = Enumerable.Range(0, exhausted).Select(_ => combat.CreateCard<Dazed>(Owner)).ToArray();
        await CardPileCmd.AddGeneratedCardsToCombat(dazed, PileType.Discard, Owner);
    }
}
