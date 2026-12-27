using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Relics;

namespace SpireFriends.SpireFriendsCode.RestSite;

public sealed partial class ReplicateRestSiteOption : CustomRestSiteOption
{
    public override IEnumerable<string> AssetPaths => base.AssetPaths.Append(MegaCrit.Sts2.Core.Audio.Debug.TmpSfx.GetPath(CampfireSounds.Replicate));
    public override Task DoLocalPostSelectVfx(System.Threading.CancellationToken ct = default) => CampfireSounds.Pulse(ct);
    public override Task DoRemotePostSelectVfx() => CampfireSounds.Pulse();
    public const string Id = "SPIREFRIENDS_REPLICATE";
    public override string OptionId => Id;
    public override string CustomIconPath => "res://SpireFriends/images/relics/big/red_spade.png";
    private RedSpade? Spade => Owner.Relics.OfType<RedSpade>().FirstOrDefault();
    private bool AlreadyUsedHere => Owner.RunState.CurrentMapPointHistoryEntry?.GetEntry(Owner.NetId)
        .RestSiteChoices.Contains(Id) == true;
    public override bool IsEnabled => Owner.RunState.Players.Count > 1 && Spade != null && !AlreadyUsedHere &&
        Owner.RunState.Players.Any(CanReplicateFrom);
    public override LocString Description => new("rest_site_ui",
        "OPTION_" + Id + (Spade is { HasFreeReplicate: true } ? ".free_description" : ".description"));
    public ReplicateRestSiteOption(Player owner) : base(owner) { }

    internal static bool CanCopy(Player recipient, RelicModel relic) => !relic.IsCanonical &&
        relic.Owner != null && relic.Owner != recipient && recipient.RunState.Players.Contains(relic.Owner) &&
        relic.Owner.Relics.Contains(relic) && relic.Rarity != RelicRarity.Ancient &&
        !recipient.Relics.Any(owned => LateLoot.SameRelic(owned, relic));
    internal static RelicModel[] EligibleRelics(Player recipient, Player teammate) =>
        teammate.Relics.Where(r => CanCopy(recipient, r)).ToArray();
    private bool CanReplicateFrom(Player? player) => player != null && player != Owner && EligibleRelics(Owner, player).Length > 0;

    private bool IsChoosingHere => LocalContext.IsMe(Owner) && RunManager.Instance.NetService.Type != NetGameType.Replay;

    public override async Task<bool> OnSelect()
    {
        // Only the acting peer decides eligibility. Other peers may still be
        // applying concurrent campfire choices and must await the same result.
        var teammate = Owner.RunState.Players.Count == 2 ? Owner.RunState.Players.First(p => p != Owner) : await ChooseTeammate();
        var selectedId = await SelectRelic(teammate);
        if (selectedId == null) return false;
        await ObtainAccepted(selectedId);
        return true;
    }

    internal async Task<bool> TryReplicate(RelicModel? source)
    {
        if (Spade == null || AlreadyUsedHere || source == null || !CanCopy(Owner, source)) return false;
        await ObtainAccepted(source.Id);
        return true;
    }

    private async Task ObtainAccepted(ModelId id)
    {
        // The acting peer validated ownership/duplicates immediately before
        // sending this accepted choice. Apply that same choice on every peer.
        var spade = Spade!;
        await RelicCmd.Obtain(ModelDb.GetById<RelicModel>(id).ToMutable(), Owner);
        spade.CompleteReplicate();
    }

    private async Task<ModelId?> SelectRelic(Player? teammate)
    {
        var sync = RunManager.Instance.PlayerChoiceSynchronizer;
        uint choiceId = sync.ReserveChoiceId(Owner);
        if (!IsChoosingHere)
        {
            var encoded = (await sync.WaitForRemoteChoice(Owner, choiceId)).AsIndexes();
            return encoded.Count == 0 ? null : ModelId.Deserialize(new string(encoded.Select(n => (char)n).ToArray()));
        }
        ModelId? selectedId = null;
        if (IsEnabled && CanReplicateFrom(teammate))
        {
            var choices = EligibleRelics(Owner, teammate!);
            var screen = new ReplicateRelicSelection(choices);
            NOverlayStack.Instance!.Push(screen);
            int selectedIndex = await screen.Selection;
            if (selectedIndex >= 0 && selectedIndex < choices.Length && Spade != null &&
                !AlreadyUsedHere && CanCopy(Owner, choices[selectedIndex]))
                selectedId = choices[selectedIndex].Id;
        }
        // Index-list payload carries the stable model identifier, never an
        // index into a potentially different peer-local eligibility list.
        sync.SyncLocalChoice(Owner, choiceId, PlayerChoiceResult.FromIndexes(
            selectedId?.ToString().Select(c => (int)c).ToList() ?? []));
        return selectedId;
    }
}
