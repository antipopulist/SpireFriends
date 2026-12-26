using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace SpireFriends.SpireFriendsCode.Enchantments;

public sealed class SoulShared : CustomEnchantmentModel
{
    // Run player slots are stable across saves, replays and reconnects.
    [SavedProperty] public int EnchanterSlot { get; set; } = -1;
    [SavedProperty] public int CardOwnerSlot { get; set; } = -1;
    private bool _shared;
    protected override string CustomIconPath => "res://SpireFriends/images/relics/square_watermelon.png";
    public override bool HasExtraCardText => true;

    // A hook rather than a base-cost mutation keeps clones' normal cost intact.
    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (card != Card || card.EnergyCost.CostsX || originalCost < 0 || !IsOriginalOwner(card)) return false;
        modifiedCost = Math.Max(0m, originalCost - 1m);
        return modifiedCost != originalCost;
    }
    private bool IsOriginalOwner(CardModel card) => CardOwnerSlot >= 0 &&
        card.Owner.RunState.Players.ElementAtOrDefault(CardOwnerSlot) == card.Owner;

    public override Task BeforeCombatStart() { _shared = false; return Task.CompletedTask; }

    internal CardModel? CreateSharedCopy(CardModel drawn)
    {
        if (drawn != Card || _shared || !IsOriginalOwner(drawn)) return null;
        _shared = true;
        var recipient = drawn.Owner.RunState.Players.ElementAtOrDefault(EnchanterSlot);
        if (recipient == null || recipient == drawn.Owner || !recipient.Creature.IsAlive || recipient.PlayerCombatState == null)
            return null;
        var copy = drawn.CreateCloneForPlayer(recipient);
        CardCmd.ClearEnchantment(copy);
        copy.AddKeyword(CardKeyword.Ethereal);
        return copy;
    }
    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (CreateSharedCopy(card) is { } copy)
            await CardPileCmd.Add(copy, PileType.Hand, CardPilePosition.Bottom, clonedBy: this);
    }
}
