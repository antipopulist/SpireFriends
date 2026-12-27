using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.PotionPools;
using SpireFriends.SpireFriendsCode.Patches;

namespace SpireFriends.SpireFriendsCode.Potions;

[Pool(typeof(SharedPotionPool))]
public sealed class OmnimimicPotion : SpireFriendsPotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyPlayer;
    public override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(CardKeyword.Ethereal)];

    // History keeps played and discarded cards. Preserve draw order for networked
    // selection by index, collapsing redraws of the exact same instance only.
    private static IEnumerable<CardModel> Options(Player recipient)
    {
        if (recipient.Creature.CombatState is not { } combat) yield break;
        var seen = new HashSet<CardModel>(ReferenceEqualityComparer.Instance);
        foreach (var draw in CombatManager.Instance.History.Entries.OfType<CardDrawnEntry>())
        {
            if (draw.Actor.Player is not { } ally || ally == recipient || !draw.HappenedThisTurn(combat)) continue;
            if (seen.Add(draw.Card)) yield return draw.Card;
        }
    }

    public override bool PassesCustomUsabilityCheck => base.PassesCustomUsabilityCheck && Options(Owner).Any();

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        var recipient = target!.Player!;
        var options = Options(recipient).ToArray();
        if (options.Length == 0) return;
        var selected = await CardSelectCmd.FromSimpleGrid(choiceContext, options, recipient,
            new CardSelectorPrefs(SelectionScreenPrompt, 1));
        if (selected.FirstOrDefault() is not { } source) return;
        var copy = source.CreateCloneForPlayer(recipient);
        copy.AddKeyword(CardKeyword.Ethereal);
        copy.SetToFreeThisTurn();
        MimicHighlight.Mark(copy);
        await CardPileCmd.Add(copy, PileType.Hand, clonedBy: this);
    }
}
