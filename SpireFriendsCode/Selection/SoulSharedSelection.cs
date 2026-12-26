using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Enchantments;

namespace SpireFriends.SpireFriendsCode.Selection;

internal static class SoulSharedSelection
{
    internal static bool Eligible(Player buyer, CardModel card) => card.Owner != buyer &&
        buyer.RunState.Players.Contains(card.Owner) && card.Owner.Deck.Cards.Contains(card) &&
        ModelDb.Enchantment<SoulShared>().CanEnchant(card);
    internal static bool Enchant(Player buyer, CardModel card)
    {
        // Recheck the live card after selection, preserving upgrades made meanwhile.
        if (!Eligible(buyer, card)) return false;
        var enchantment = (SoulShared)ModelDb.Enchantment<SoulShared>().ToMutable();
        enchantment.EnchanterSlot = buyer.RunState.Players.ToList().IndexOf(buyer);
        enchantment.CardOwnerSlot = buyer.RunState.Players.ToList().IndexOf(card.Owner);
        CardCmd.Enchant(enchantment, card, 1);
        return true;
    }
    internal static PlayerChoiceResult Encode(Player buyer, CardModel? card) => PlayerChoiceResult.FromIndexes(
        card == null ? new List<int>() : new List<int> { buyer.RunState.Players.ToList().IndexOf(card.Owner), card.Owner.Deck.Cards.ToList().IndexOf(card) });
    internal static CardModel? Decode(Player buyer, PlayerChoiceResult result)
    {
        var indexes = result.AsIndexes().ToArray();
        if (indexes.Length != 2 || indexes[0] < 0 || indexes[1] < 0) return null;
        var card = buyer.RunState.Players.ElementAtOrDefault(indexes[0])?.Deck.Cards.ElementAtOrDefault(indexes[1]);
        return card != null && Eligible(buyer, card) ? card : null;
    }
    internal static async Task<CardModel?> Select(Player buyer)
    {
        if (RunManager.Instance.CardSelectorStack.GetSelector(buyer) is { } selector)
            return (await selector.GetSelectedCards(buyer.RunState.Players.Where(p => p != buyer)
                .SelectMany(p => p.Deck.Cards).Where(c => Eligible(buyer,c)).ToArray(), 1, 1)).FirstOrDefault();
        var sync = RunManager.Instance.PlayerChoiceSynchronizer;
        uint id = sync.ReserveChoiceId(buyer);
        if (!LocalContext.IsMe(buyer) || RunManager.Instance.NetService.Type == NetGameType.Replay)
            return Decode(buyer, await sync.WaitForRemoteChoice(buyer, id));
        var selected = await SelectLocal(buyer);
        sync.SyncLocalChoice(buyer, id, Encode(buyer, selected));
        return selected;
    }
    private static async Task<CardModel?> SelectLocal(Player buyer)
    {
        while (true)
        {
            var allies = buyer.RunState.Players.Where(p => p != buyer).ToArray();
            if (allies.Length == 0 || !allies.Any(p => p.Deck.Cards.Any(c => Eligible(buyer,c)))) return null;
            Player target;
            if (allies.Length == 1) target = allies[0];
            else
            {
                var picker = new SoulSharedTeammatePicker(buyer, allies);
                NOverlayStack.Instance!.Push(picker);
                int slot = await picker.Selection;
                if (slot < 0) return null;
                target = allies[slot];
            }
            var cards = target.Deck.Cards.Where(c => Eligible(buyer,c)).ToArray();
            if (cards.Length == 0) continue;
            var prefs = new CardSelectorPrefs(new LocString("relics", "SPIREFRIENDS-SQUARE_WATERMELON.selection_prompt"), 1)
                { Cancelable = allies.Length > 1 };
            var screen = NDeckEnchantSelectScreen.ShowScreen(cards, ModelDb.Enchantment<SoulShared>(), 1, prefs);
            var card = (await screen.CardsSelected()).FirstOrDefault();
            if (card != null && Eligible(buyer,card)) return card;
            // Back returns to the teammate picker rather than consuming the gift.
        }
    }
}

