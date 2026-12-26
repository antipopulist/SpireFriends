using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Relics;
using SpireFriends.SpireFriendsCode.RestSite;

public partial class Runner
{
    private void CheckSmithsMallet()
    {
        for (int count = 2; count <= 4; count++)
        for (int seed = 0; seed < 8; seed++)
        {
            string? expected = null;
            for (int repeat = 0; repeat < 2; repeat++)
            {
                var players = Enumerable.Range(1, count)
                    .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)).ToArray();
                var run = RunState.CreateForTest(players, seed: "MALLET" + seed);
                var relic = (SmithsMallet)ModelDb.Relic<SmithsMallet>().ToMutable();
                players[0].AddRelicInternal(relic);
                run.AppendToMapPointHistory(MapPointType.RestSite, RoomType.RestSite, null);
                var option = new SmithMalletRestSiteOption(players[0]);
                Check(option.OnSelect().GetAwaiter().GetResult(), "Mallet upgrade action failed");
                foreach (var player in players)
                    Check(player.Deck.Cards.Count(c => c.IsUpgraded) == 1, "Mallet must upgrade exactly one card for each player");
                Check(relic.FreeSmithUses == 1 && relic.DisplayAmount == 1, "Mallet first charge count");
                Check((int)AccessTools.Field(typeof(SmithMalletRestSiteOption), "_upgradeSoundCount").GetValue(option)! == count, "Mallet sound count must match selected upgrades");
                var sequence = string.Join(";", players.Select(p => string.Join(",", p.Deck.Cards.Select(c => c.IsUpgraded ? c.Id.Entry : "-"))));
                if (repeat == 0) expected = sequence;
                else Check(sequence == expected, "Mallet selection differs between identical peers");
                var restored = (SmithsMallet)RelicModel.FromSerializable(relic.ToSerializable());
                Check(restored.FreeSmithUses == 1 && restored.DisplayAmount == 1, "Mallet charge save roundtrip");
                run.CurrentMapPointHistoryEntry!.GetEntry(players[0].NetId).RestSiteChoices.Add(SmithMalletRestSiteOption.Id);
                Check(!option.IsEnabled && !option.OnSelect().GetAwaiter().GetResult() && relic.FreeSmithUses == 1,
                    "Mallet allowed a second use at the same campfire");
            }
        }

        // One peer can temporarily see fewer eligible cards while a teammate's
        // upgrade message is in flight. Choice RNG must advance identically.
        var pendingPeer = new[] {
            Player.CreateForNewRun<Ironclad>(UnlockState.all, 1),
            Player.CreateForNewRun<Silent>(UnlockState.all, 2) };
        var completedPeer = new[] {
            Player.CreateForNewRun<Ironclad>(UnlockState.all, 1),
            Player.CreateForNewRun<Silent>(UnlockState.all, 2) };
        var pendingRun = RunState.CreateForTest(pendingPeer, seed: "MALLET_CONCURRENT");
        var completedRun = RunState.CreateForTest(completedPeer, seed: "MALLET_CONCURRENT");
        foreach (var card in completedPeer[1].Deck.Cards)
            if (card.IsUpgradable) MegaCrit.Sts2.Core.Commands.CardCmd.Upgrade(card);
        var selectCards = AccessTools.Method(typeof(SmithMalletRestSiteOption), "SelectUpgrades", Type.EmptyTypes);
        var pending = (CardModel[])selectCards.Invoke(new SmithMalletRestSiteOption(pendingPeer[0]), null)!;
        var completed = (CardModel[])selectCards.Invoke(new SmithMalletRestSiteOption(completedPeer[0]), null)!;
        Check(pending.Length == 2 && completed.Length == 1, "Concurrent eligibility test did not differ");
        Check(pendingPeer[0].PlayerRng.NonCombatGeneration.NextUnsignedLong() ==
            completedPeer[0].PlayerRng.NonCombatGeneration.NextUnsignedLong(),
            "Mallet RNG advancement depends on peer-local upgrade eligibility");
        var encode = AccessTools.Method(typeof(SmithMalletRestSiteOption), "EncodeUpgrades");
        var decode = AccessTools.Method(typeof(SmithMalletRestSiteOption), "DecodeUpgrades");
        var payload = (PlayerChoiceResult)encode.Invoke(new SmithMalletRestSiteOption(pendingPeer[0]), [pending])!;
        var received = PlayerChoiceResult.FromNetData(completedPeer[0], completedRun, payload.ToNetData());
        var decoded = (CardModel[])decode.Invoke(new SmithMalletRestSiteOption(completedPeer[0]), [received])!;
        Check(decoded.Length == 2 && decoded[0].Owner == completedPeer[0] && decoded[1].Owner == completedPeer[1],
            "Mallet wire choice resolved teammate cards against the acting player's deck");
        for (int i = 0; i < 2; i++)
            Check(pendingPeer[i].Deck.Cards.ToList().IndexOf(pending[i]) == completedPeer[i].Deck.Cards.ToList().IndexOf(decoded[i]),
                "Mallet wire choice lost the selected deck index");
        var emptyPayload = (PlayerChoiceResult)encode.Invoke(new SmithMalletRestSiteOption(completedPeer[0]), [completed])!;
        var emptyReceived = PlayerChoiceResult.FromNetData(pendingPeer[0], pendingRun, emptyPayload.ToNetData());
        var decodedPartial = (CardModel[])decode.Invoke(new SmithMalletRestSiteOption(pendingPeer[0]), [emptyReceived])!;
        Check(decodedPartial.Length == 1 && decodedPartial[0].Owner == pendingPeer[0],
            "Mallet wire choice rerolled an explicitly empty teammate selection");
        var owner = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
        var ally = Player.CreateForNewRun<Silent>(UnlockState.all, 2);
        var state = RunState.CreateForTest([owner, ally], seed: "MALLET_OPTIONS");
        var mallet = (SmithsMallet)ModelDb.Relic<SmithsMallet>().ToMutable();
        owner.AddRelicInternal(mallet);
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var sync = (RestSiteSynchronizer)RuntimeHelpers.GetUninitializedObject(typeof(RestSiteSynchronizer));
        typeof(RestSiteSynchronizer).GetField("_playerCollection", fields)!.SetValue(sync, state);
        var sites = typeof(RestSiteSynchronizer).GetField("_restSites", fields)!;
        sites.SetValue(sync, Activator.CreateInstance(sites.FieldType));
        typeof(RestSiteSynchronizer).GetField("_logger", fields)!.SetValue(sync,
            new MegaCrit.Sts2.Core.Logging.Logger("MalletTest", MegaCrit.Sts2.Core.Logging.LogType.GameSync));
        var choose = typeof(RestSiteSynchronizer).GetMethod("ChooseOption", fields)!;
        bool Select(string id) => ((Task<bool>)choose.Invoke(sync,
            [owner, sync.GetOptionsForPlayer(owner).ToList().FindIndex(o => o.OptionId == id)])!).GetAwaiter().GetResult();
        string[] Options() => sync.GetOptionsForPlayer(owner).Select(o => o.OptionId).ToArray();
        void NextSite()
        {
            state.AppendToMapPointHistory(MapPointType.RestSite, RoomType.RestSite, null);
            sync.BeginRestSite();
        }
        RestSiteOption.generateForTests = p => p == owner
            ? [new FakeCampOption(p, "HEAL"), new FakeCampOption(p, "SMITH"), new SmithMalletRestSiteOption(p)]
            : [new FakeCampOption(p, "HEAL"), new FakeCampOption(p, "SMITH")];
        try
        {
            NextSite();
            Check(Select("HEAL") && Options().SequenceEqual([SmithMalletRestSiteOption.Id]),
                "Normal action first removed free Mallet Smith");
            Check(Select(SmithMalletRestSiteOption.Id) && Options().Length == 0 && mallet.FreeSmithUses == 1,
                "Free Mallet Smith after normal action failed to finish");
            NextSite();
            Check(Select(SmithMalletRestSiteOption.Id) && Options().SequenceEqual(["HEAL", "SMITH"]) && mallet.FreeSmithUses == 2,
                "Second free Mallet Smith consumed the normal action");
            Check(Select("SMITH") && Options().Length == 0, "Normal action after free Mallet did not finish");
            NextSite();
            Check(Select(SmithMalletRestSiteOption.Id) && Options().Length == 0 && mallet.FreeSmithUses == 2,
                "Mallet remained free after its two charges");
            NextSite();
            owner.Deck.Clear(); ally.Deck.Clear();
            var empty = new SmithMalletRestSiteOption(owner);
            Check(!empty.IsEnabled && !empty.OnSelect().GetAwaiter().GetResult() && mallet.FreeSmithUses == 2,
                "Mallet consumed a charge/action with no upgradeable cards");
            Check(mallet.IsAllowed(state), "Mallet unavailable in multiplayer");
            Check(!ModelDb.Relic<SmithsMallet>().IsAllowed(RunState.CreateForTest([
                Player.CreateForNewRun<Ironclad>(UnlockState.all, 3)])), "Mallet offered in solo");
        }
        finally { RestSiteOption.generateForTests = null; }
        Godot.GD.Print("PASS: Smith's Mallet 2–4 players, deterministic per-player upgrades, charges, saves, action order and empty decks.");
    }
}
