using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;

namespace SpireFriends.SpireFriendsCode.RestSite;

// Only the selecting peer owns this list. Native ShowScreen keeps the list
// by reference, so the grid and the card detail view see the same candidates.
internal sealed class ForgeCardList : IDisposable
{
    internal List<CardModel> Cards { get; }
    private readonly List<(CardModel Card, Action Handler)> _subscriptions = [];
    private NDeckUpgradeSelectScreen? _screen;
    private bool _pending;

    internal ForgeCardList(Player target)
    {
        Cards = target.Deck.Cards.Where(ForgeRestSiteOption.IsForgeable).ToList();
        foreach (var card in Cards)
        {
            void OnUpgrade()
            {
                if (!Cards.Remove(card) || _screen == null || _pending) return;
                // Upgrade fires before finalization. Coalesce simultaneous upgrades.
                _pending = true;
                Callable.From(Refresh).CallDeferred();
            }
            card.Upgraded += OnUpgrade;
            _subscriptions.Add((card, OnUpgrade));
        }
    }

    internal void Watch(NDeckUpgradeSelectScreen screen) => _screen = screen;

    private void Refresh()
    {
        _pending = false;
        var screen = _screen;
        if (screen == null || !GodotObject.IsInstanceValid(screen) || !screen.IsInsideTree()) return;
        var selected = (HashSet<CardModel>)AccessTools.Field(typeof(NDeckUpgradeSelectScreen), "_selectedCards").GetValue(screen)!;
        if (Cards.Count == 0)
        {
            AccessTools.Method(typeof(NDeckUpgradeSelectScreen), "CloseSelection").Invoke(screen, [null]);
            return;
        }
        // Native Back clears the preview and restores focus before removing its holder.
        if (selected.Any(card => !Cards.Contains(card)))
            AccessTools.Method(typeof(NDeckUpgradeSelectScreen), "CancelSelection").Invoke(screen, [null]);
        screen.GetNode<NCardGrid>("%CardGrid").SetCards(Cards, PileType.None, [SortingOrders.Ascending], null);
    }

    public void Dispose()
    {
        _screen = null;
        foreach (var (card, handler) in _subscriptions) card.Upgraded -= handler;
    }
}

// Reject stale input between the upgrade signal and the deferred grid refresh.
[HarmonyPatch(typeof(NDeckUpgradeSelectScreen), "OnCardClicked")]
internal static class ForgeClickGuard
{
    internal static bool IsForge(CardSelectorPrefs prefs) => prefs.Cancelable &&
        prefs.Prompt.LocEntryKey == "OPTION_" + ForgeRestSiteOption.Id + ".selection_prompt";

    private static bool Prefix(CardSelectorPrefs ____prefs, IReadOnlyList<CardModel> ____cards, CardModel __0)
        => !IsForge(____prefs) || ____cards.Contains(__0);
}

[HarmonyPatch(typeof(NDeckUpgradeSelectScreen), "ConfirmSelection")]
internal static class ForgeConfirmGuard
{
    private static bool Prefix(CardSelectorPrefs ____prefs, IReadOnlyList<CardModel> ____cards,
        HashSet<CardModel> ____selectedCards) =>
        !ForgeClickGuard.IsForge(____prefs) || ____selectedCards.All(____cards.Contains);
}
