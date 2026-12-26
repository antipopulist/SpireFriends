using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Patches;

namespace SpireFriends.SpireFriendsCode.RestSite;

public sealed partial class FaxRestSiteOption
{
    // Use the same serialized state on the choosing peer and every remote peer.
    // This is a value snapshot, never a reference to a teammate's live card.
    internal static CardModel? FreezeCard(CardModel? source)
    {
        if (source == null || source.Pile?.Type != PileType.Deck) return null;
        var frozen = CardModel.FromSerializable(source.ToSerializable());
        frozen.GiveToAnotherPlayer(source.Owner);
        return frozen;
    }

    private async Task<CardModel?> SelectFaxCard(IReadOnlyList<CardModel> cards, CardSelectorPrefs prefs)
    {
        if (RunManager.Instance.CardSelectorStack.GetSelector(Owner) is { } selector)
            return FreezeCard((await selector.GetSelectedCards(cards, 1, 1)).FirstOrDefault());

        var sync = RunManager.Instance.PlayerChoiceSynchronizer;
        uint choiceId = sync.ReserveChoiceId(Owner);
        if (!LocalContext.IsMe(Owner))
            return (await sync.WaitForRemoteChoice(Owner, choiceId)).AsMutableCard();

        var screen = NSimpleCardSelectScreen.Create(cards, prefs);
        NOverlayStack.Instance!.Push(screen);
        // FaxConfirmSnapshot freezes the card synchronously inside the confirm
        // handler, before this async continuation or any later upgrade can run.
        var frozen = (await screen.CardsSelected()).FirstOrDefault();
        sync.SyncLocalChoice(Owner, choiceId, PlayerChoiceResult.FromMutableCard(frozen));
        return frozen;
    }
}

[HarmonyPatch(typeof(NSimpleCardSelectScreen), "CompleteSelection")]
internal static class FaxConfirmSnapshot
{
    private static bool Prefix(NSimpleCardSelectScreen __instance, CardSelectorPrefs ____prefs,
        HashSet<CardModel> ____selectedCards)
    {
        if (!FaxBackButton.IsFax(____prefs)) return true;
        var copy = FaxRestSiteOption.FreezeCard(____selectedCards.FirstOrDefault());
        var completion = (TaskCompletionSource<IEnumerable<CardModel>>)AccessTools.Field(typeof(NCardGridSelectionScreen), "_completionSource").GetValue(__instance)!;
        if (completion.TrySetResult(copy == null ? [] : [copy]))
        {
            FaxBackButton.SetEnabled(__instance, false);
            NOverlayStack.Instance!.Remove(__instance);
        }
        return false;
    }
}

[HarmonyPatch(typeof(NSimpleCardSelectScreen), nameof(NSimpleCardSelectScreen._Ready))]
internal static class FaxLiveCardDisplay
{
    private static void Postfix(NSimpleCardSelectScreen __instance, CardSelectorPrefs ____prefs)
    {
        if (!FaxBackButton.IsFax(____prefs)) return;
        var cards = (IReadOnlyList<CardModel>)AccessTools.Field(typeof(NCardGridSelectionScreen), "_cards").GetValue(__instance)!;
        var grid = __instance.GetNode<NCardGrid>("%CardGrid");
        void Refresh()
        {
            // UpgradeInternal fires before finalization; defer rendering until
            // the upgrade command has finished updating all card values.
            Callable.From(() =>
            {
                if (!GodotObject.IsInstanceValid(__instance) || !__instance.IsInsideTree()) return;
                foreach (var holder in grid.CurrentlyDisplayedCardHolders)
                    holder.CardNode?.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
            }).CallDeferred();
        }
        foreach (var card in cards) card.Upgraded += Refresh;
        __instance.TreeExiting += () =>
        {
            foreach (var card in cards) card.Upgraded -= Refresh;
        };
    }
}
