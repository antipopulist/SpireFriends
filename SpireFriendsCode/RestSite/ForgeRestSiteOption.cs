using MegaCrit.Sts2.Core.Multiplayer.Game;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Relics;

namespace SpireFriends.SpireFriendsCode.RestSite;

public sealed partial class ForgeRestSiteOption : CustomRestSiteOption
{
    public override IEnumerable<string> AssetPaths => base.AssetPaths.Append(MegaCrit.Sts2.Core.Audio.Debug.TmpSfx.GetPath(MegaCrit.Sts2.Core.Audio.Debug.TmpSfx.cardSmith));
    public override Task DoLocalPostSelectVfx(System.Threading.CancellationToken ct = default) => CampfireSounds.Smith(1, ct);
    public override Task DoRemotePostSelectVfx() => CampfireSounds.Smith(1);
    public const string Id = "SPIREFRIENDS_FORGE";
    public override string OptionId => Id;
    public override string CustomIconPath => "res://SpireFriends/images/forge.tres";
    private KlinkHammer? Hammer => Owner.Relics.OfType<KlinkHammer>().FirstOrDefault();
    private bool UsedHere => Owner.RunState.CurrentMapPointHistoryEntry?.GetEntry(Owner.NetId)
        .RestSiteChoices.Contains(Id) == true;
    public override bool IsEnabled => Hammer != null && !UsedHere && Owner.RunState.Players.Any(CanForgeFor);
    public override LocString Description => new("rest_site_ui", "OPTION_" + Id +
        (Hammer is { HasFreeForge: true } ? ".free_description" : ".description"));
    public ForgeRestSiteOption(Player owner) : base(owner) { }

    internal static bool IsForgeable(CardModel card) => card.Pile?.Type == PileType.Deck && card.IsUpgradable;
    private bool CanForgeFor(Player? player) => player != null && player != Owner && player.Deck.Cards.Any(IsForgeable);

    public override async Task<bool> OnSelect()
    {
        var hammer = Hammer;
        // Do not gate a received action on the live candidate list: another player may be upgrading it concurrently.
        if (hammer == null || UsedHere || Owner.RunState.Players.Count < 2) return false;
        var target = Owner.RunState.Players.Count == 2
            ? Owner.RunState.Players.First(p => p != Owner)
            : await ChooseForgeTeammate();
        if (target == null || target == Owner) return false;
        var prefs = new CardSelectorPrefs(new LocString("rest_site_ui", "OPTION_" + Id + ".selection_prompt"), 1)
        { Cancelable = true, RequireManualConfirmation = true };
        bool testing = RunManager.Instance.CardSelectorStack.GetSelector(Owner) != null;
        bool replay = !testing && RunManager.Instance.NetService.Type == NetGameType.Replay;
        var sync = RunManager.Instance.PlayerChoiceSynchronizer;
        // Reserve in the Forge owner's stream only; reserving a teammate's choice
        // here would race with their own Smith selection.
        uint decisionId = testing ? 0 : sync.ReserveChoiceId(Owner);
        Task<bool>? decision = !testing && !replay && LocalContext.IsMe(Owner)
            ? ForgeDecisionSync.Expect(Owner, target, decisionId) : null;
        var selected = await SelectForgeCard(target, prefs);
        bool upgradedHere = false;
        bool accepted;
        if (testing)
            accepted = TryCommitUpgrade(target, selected);
        else
        {
            if (!replay && LocalContext.IsMe(target))
            {
                // No await between the final live check and the upgrade.
                upgradedHere = TryCommitUpgrade(target, selected);
                ForgeDecisionSync.Send(Owner, decisionId, upgradedHere);
            }
            if (decision != null)
            {
                accepted = await decision;
                sync.SyncLocalChoice(Owner, decisionId, PlayerChoiceResult.FromIndex(accepted ? 1 : 0));
            }
            else
                accepted = (await sync.WaitForRemoteChoice(Owner, decisionId)).AsIndexOrNull() == 1;
            if (accepted && !upgradedHere && selected is { IsUpgradable: true }) CardCmd.Upgrade(selected);
        }
        // A rejected upgrade leaves both the free charge and the native campfire
        // action intact, with the same return value on every peer.
        if (!accepted) return false;
        hammer.CompleteForge();
        return true;
    }

    internal static bool TryCommitUpgrade(Player target, CardModel? card)
    {
        if (ValidateChoice(card, target) == null) return false;
        CardCmd.Upgrade(card!);
        return true;
    }
    private async Task<CardModel?> SelectForgeCard(Player target, CardSelectorPrefs prefs)
    {
        var sync = RunManager.Instance.PlayerChoiceSynchronizer;
        // Test selectors bypass networking, just as the native card-selection commands do.
        if (RunManager.Instance.CardSelectorStack.GetSelector(Owner) is { } selector)
        {
            using var live = new ForgeCardList(target);
            var testCards = live.Cards;
            if (testCards.Count == 0) return null;
            return ValidateChoice((await selector.GetSelectedCards(testCards, 1, 1)).FirstOrDefault(), target);
        }
        // Every peer consumes this choice, even if its local candidate list is already empty.
        uint choiceId = sync.ReserveChoiceId(Owner);
        if (!LocalContext.IsMe(Owner) || RunManager.Instance.NetService.Type == NetGameType.Replay)
            return ResolveForgeChoice(target, await sync.WaitForRemoteChoice(Owner, choiceId));
        using var picker = new ForgeCardList(target);
        var cards = picker.Cards;
        if (cards.Count == 0)
        {
            sync.SyncLocalChoice(Owner, choiceId, PlayerChoiceResult.FromIndex(null));
            return null;
        }
        // Native upgrade screen includes upgrade previews and its normal Back button.
        var screen = NDeckUpgradeSelectScreen.ShowScreen(cards, prefs, Owner.RunState);
        picker.Watch(screen);
        // Validate on the selecting peer before broadcasting: cancellation, removal,
        // or an upgrade completed while the screen was open must not spend the action.
        var result = ValidateChoice((await screen.CardsSelected()).FirstOrDefault(), target);
        sync.SyncLocalChoice(Owner, choiceId, CreateForgeChoice(target, result));
        return result;
    }

    private static CardModel? ValidateChoice(CardModel? card, Player target)
        => card != null && card.Owner == target && target.Deck.Cards.Contains(card) && IsForgeable(card) ? card : null;
    // Native DeckCard choices decode against the sender's deck, so an upgrade of a
    // teammate must send the native deck index explicitly and use our agreed target.
    internal static PlayerChoiceResult CreateForgeChoice(Player target, CardModel? card)
        => PlayerChoiceResult.FromIndex(card == null ? null : target.Deck.Cards.ToList().IndexOf(card));

    internal static CardModel? ResolveForgeChoice(Player target, PlayerChoiceResult choice)
    {
        var index = choice.AsIndexOrNull();
        return index.HasValue && index.Value >= 0 && index.Value < target.Deck.Cards.Count
            ? target.Deck.Cards[index.Value] : null;
    }
}

