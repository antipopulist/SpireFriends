using MegaCrit.Sts2.Core.Multiplayer.Game;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using SpireFriends.SpireFriendsCode.Relics;

namespace SpireFriends.SpireFriendsCode.RestSite;

public sealed class SmithMalletRestSiteOption : CustomRestSiteOption
{
    public override IEnumerable<string> AssetPaths => base.AssetPaths.Append(MegaCrit.Sts2.Core.Audio.Debug.TmpSfx.GetPath(MegaCrit.Sts2.Core.Audio.Debug.TmpSfx.cardSmith));
    public override Task DoLocalPostSelectVfx(System.Threading.CancellationToken ct = default) => CampfireSounds.Smith(_upgradeSoundCount, ct);
    public override Task DoRemotePostSelectVfx() => CampfireSounds.Smith(_upgradeSoundCount);
    public const string Id = "SPIREFRIENDS_SMITH";
    public override string OptionId => Id;
    public override string CustomIconPath => "res://SpireFriends/images/relics/big/smiths_mallet.png";
    private SmithsMallet? Mallet => Owner.Relics.OfType<SmithsMallet>().FirstOrDefault();
    private bool AlreadyUsedHere => Owner.RunState.CurrentMapPointHistoryEntry?.GetEntry(Owner.NetId)
        .RestSiteChoices.Contains(Id) == true;
    public override bool IsEnabled => Owner.RunState.Players.Count > 1 && Mallet != null && !AlreadyUsedHere &&
        Owner.RunState.Players.Any(p => p.Deck.Cards.Any(c => c.IsUpgradable));
    public override LocString Description => new("rest_site_ui",
        "OPTION_" + Id + (Mallet is { HasFreeSmith: true } ? ".free_description" : ".description"));

    public SmithMalletRestSiteOption(Player owner) : base(owner) { }

    private int _upgradeSoundCount;
    private double[] RollUpgradeChoices() => Owner.RunState.Players
        .Select(_ => Owner.PlayerRng.NonCombatGeneration.NextDouble()).ToArray();

    internal CardModel[] SelectUpgrades() => SelectUpgrades(RollUpgradeChoices());

    private CardModel[] SelectUpgrades(double[] rolls)
    {
        var result = new List<CardModel>();
        var players = Owner.RunState.Players.OrderBy(p => p.NetId).ToArray();
        for (int i = 0; i < players.Length; i++)
        {
            var candidates = players[i].Deck.Cards.Where(c => c.IsUpgradable).ToArray();
            if (candidates.Length != 0)
                result.Add(candidates[(int)(rolls[i] * candidates.Length)]);
        }
        return result.ToArray();
    }

    private PlayerChoiceResult EncodeUpgrades(CardModel[] cards)
    {
        // Native DeckCard choices resolve every index against the acting player,
        // so carry one deck index per player in stable NetId order instead.
        return PlayerChoiceResult.FromIndexes(Owner.RunState.Players.OrderBy(p => p.NetId)
            .Select(p => {
                var card = cards.FirstOrDefault(c => c.Owner == p);
                return card == null ? -1 : p.Deck.Cards.ToList().IndexOf(card);
            }).ToList());
    }

    private CardModel[] DecodeUpgrades(PlayerChoiceResult choice)
    {
        var players = Owner.RunState.Players.OrderBy(p => p.NetId).ToArray();
        var indexes = choice.AsIndexes();
        if (indexes.Count != players.Length)
            throw new InvalidOperationException("Smith player choice count does not match the run.");
        return indexes.Select((index, i) => index < 0 ? null : players[i].Deck.Cards[index])
            .OfType<CardModel>().ToArray();
    }

    private async Task<CardModel[]> SynchronizeUpgrades()
    {
        // Other players' rest-site actions can finish in different orders on peers.
        // Consume a fixed number of identically shaped RNG calls everywhere, even
        // if a peer sees no candidates, then synchronize the actor's actual cards.
        var rolls = RollUpgradeChoices();
        if (TestMode.IsOn) return SelectUpgrades(rolls);
        var sync = RunManager.Instance.PlayerChoiceSynchronizer;
        uint choiceId = sync.ReserveChoiceId(Owner);
        if (!LocalContext.IsMe(Owner) || RunManager.Instance.NetService.Type == NetGameType.Replay)
            return DecodeUpgrades(await sync.WaitForRemoteChoice(Owner, choiceId));
        var cards = SelectUpgrades(rolls);
        sync.SyncLocalChoice(Owner, choiceId, EncodeUpgrades(cards));
        return cards;
    }

    public override async Task<bool> OnSelect()
    {
        var mallet = Mallet;
        // Do not gate the remote action on its current upgradeable-card count:
        // a teammate may have finished upgrading before the same message arrives.
        if (mallet == null || AlreadyUsedHere || Owner.RunState.Players.Count < 2) return false;
        var cards = await SynchronizeUpgrades();
        if (cards.Length == 0) return false;
        _upgradeSoundCount = cards.Length;
        foreach (var card in cards)
        {
            // Concurrent upgrades to an already-maxed card are harmless. The
            // authoritative nonempty selection still determines charge/history.
            if (card.IsUpgradable) CardCmd.Upgrade(card);
        }
        mallet.CompleteSmith();
        await Hook.AfterRestSiteSmith(Owner.RunState, Owner);
        return true;
    }
}