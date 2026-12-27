using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using SpireFriends.SpireFriendsCode.Relics;

namespace SpireFriends.SpireFriendsCode.RestSite;

public sealed partial class FaxRestSiteOption : CustomRestSiteOption
{
    public const string Id = "SPIREFRIENDS_FAX";
    private readonly IReadOnlyList<CardModel> _cards;
    public override string OptionId => Id;
    public override string CustomIconPath => "res://SpireFriends/images/relics/big/fax_machine.png";
    public override IEnumerable<string> AssetPaths => base.AssetPaths.Append(CampfireSounds.Printer);
    public override Task DoLocalPostSelectVfx(System.Threading.CancellationToken ct = default) => CampfireSounds.Fax(ct);
    public override Task DoRemotePostSelectVfx() => CampfireSounds.Fax();
    public override bool IsEnabled => _cards.Count > 0 && Machine != null;
    private FaxMachine? Machine => Owner.Relics.OfType<FaxMachine>().FirstOrDefault();
    public override LocString Description => new("rest_site_ui",
        "OPTION_" + Id + (Machine is { FreeFaxUsed: false } ? ".free_description" : ".description"));

    public FaxRestSiteOption(Player owner) : base(owner)
    {
        // Retain live references so upgrades made at this campfire are visible.
        _cards = owner.RunState.Players.Where(p => p != owner)
            .OrderBy(p => p.NetId).SelectMany(p => p.Deck.Cards)
            .Where(c => c.Type != CardType.Quest)
            .ToArray();
    }

    public override async Task<bool> OnSelect()
    {
        var machine = Machine;
        if (!IsEnabled || machine == null) return false;
        var target = Owner.RunState.Players.Count == 2
            ? Owner.RunState.Players.First(p => p != Owner)
            : await ChooseTeammate();
        if (!CanFaxFrom(target)) return false;
        var cards = _cards.Where(c => c.Owner == target).ToArray();
        var prefs = new CardSelectorPrefs(new LocString("rest_site_ui", "OPTION_" + Id + ".selection_prompt"), 1)
        { Cancelable = true, RequireManualConfirmation = true };
        var selected = await SelectFaxCard(cards, prefs);
        if (selected == null || selected.Owner != target || selected.Type == CardType.Quest) return false;
        var copy = Owner.RunState.CloneCard(selected);
        copy.GiveToAnotherPlayer(Owner);
        var result = await CardPileCmd.Add(copy, PileType.Deck, clonedBy: machine);
        machine.CompleteFax();
        CardCmd.PreviewCardPileAdd(result);
        return true;
    }
}
