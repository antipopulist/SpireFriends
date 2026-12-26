using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Commands;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Relics;
using SpireFriends.SpireFriendsCode.RestSite;

public partial class Runner
{
    private sealed class KlinkSelector : ICardSelector
    {
        public bool Cancel;
        public bool UpgradeBeforeConfirm;
        public bool LiveListUpdated;
        public List<CardModel> Offered = [];
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            Offered = options.ToList();
            if (Cancel) return Task.FromResult<IEnumerable<CardModel>>([]);
            var selected = Offered.First();
            if (UpgradeBeforeConfirm)
            {
                selected.UpgradeInternal();
                selected.FinalizeUpgradeInternal();
                LiveListUpdated = options.SequenceEqual(Offered.Skip(1));
                UpgradeBeforeConfirm = false;
            }
            return Task.FromResult<IEnumerable<CardModel>>([selected]);
        }
        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives)
            => throw new NotSupportedException();
    }
    private static bool UpgradeAfterSelection;
    private static void RaceAfterForgeSelection(ref Task<CardModel?> __result)
    {
        if (!UpgradeAfterSelection) return;
        UpgradeAfterSelection = false;
        var selection = __result;
        __result = UpgradeLate(selection);
    }
    private static async Task<CardModel?> UpgradeLate(Task<CardModel?> selection)
    {
        var card = await selection;
        if (card != null) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
        return card;
    }
    private static Player? KlinkTarget;
    private static bool SelectKlinkTarget(ref Task<Player?> __result)
    { __result = Task.FromResult(KlinkTarget); return false; }

    private void CheckKlinkHammer()
    {
        var targetMethod = AccessTools.Method(typeof(ForgeRestSiteOption), "ChooseForgeTeammate");
        var patcher = new Harmony("SpireFriends.KlinkTargetTests");
        patcher.Patch(targetMethod, prefix: new HarmonyMethod(typeof(Runner), nameof(SelectKlinkTarget)));
        var selectionMethod = AccessTools.Method(typeof(ForgeRestSiteOption), "SelectForgeCard");
        patcher.Patch(selectionMethod, postfix: new HarmonyMethod(typeof(Runner), nameof(RaceAfterForgeSelection)));
        try
        {
            for (int count = 2; count <= 4; count++)
            for (int seat = 0; seat < count; seat++)
            {
                var players = Enumerable.Range(1, count).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)).ToList();
                var run = RunState.CreateForTest(players, seed: "KLINK");
                AccessTools.Property(typeof(RunManager), nameof(RunManager.CardSelectorStack)).SetValue(RunManager.Instance, new CardSelectorStack(run));
                var owner = players[seat]; var ally = players[(seat + 1) % count];
                foreach (var player in players)
                    for (int i = 0; i < 8; i++) player.Deck.AddInternal(run.CreateCard<TheBall>(player));
                var hammer = (KlinkHammer)ModelDb.Relic<KlinkHammer>().ToMutable(); owner.AddRelicInternal(hammer);
                Check(hammer.Rarity == RelicRarity.Common && hammer.FreeForgeCharges == 2 && hammer.IsAllowed(run), "Klink initial rarity/charges/MP eligibility");
                const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
                var sync = (RestSiteSynchronizer)RuntimeHelpers.GetUninitializedObject(typeof(RestSiteSynchronizer));
                AccessTools.Field(typeof(RestSiteSynchronizer), "_playerCollection").SetValue(sync, run);
                var sites = AccessTools.Field(typeof(RestSiteSynchronizer), "_restSites"); sites.SetValue(sync, Activator.CreateInstance(sites.FieldType));
                AccessTools.Field(typeof(RestSiteSynchronizer), "_logger").SetValue(sync, new MegaCrit.Sts2.Core.Logging.Logger("ForgeTest", MegaCrit.Sts2.Core.Logging.LogType.GameSync));
                var choose = typeof(RestSiteSynchronizer).GetMethod("ChooseOption", fields)!;
                bool Select(string id) => ((Task<bool>)choose.Invoke(sync,[owner, sync.GetOptionsForPlayer(owner).ToList().FindIndex(o => o.OptionId == id)])!).GetAwaiter().GetResult();
                string[] Options() => sync.GetOptionsForPlayer(owner).Select(o => o.OptionId).ToArray();
                void NewSite() { run.AppendToMapPointHistory(MapPointType.RestSite, RoomType.RestSite, null); sync.BeginRestSite(); }
                RestSiteOption.generateForTests = p => {
                    var options = new List<RestSiteOption> { new FakeCampOption(p,"HEAL"), new FakeCampOption(p,"SMITH"), new FakeCampOption(p,"LIFT") };
                    hammer.TryModifyRestSiteOptions(p,options); return options;
                };
                KlinkTarget = ally;
                var selector = new KlinkSelector();
                using var selectionScope = CardSelectorStack.SetTestSelector(selector);
                try
                {
                    NewSite(); selector.Cancel = true;
                    Check(!Select(ForgeRestSiteOption.Id) && hammer.FreeForgeCharges == 2 && Options().Length == 4, "Canceled Forge consumed charge/action");
                    Check(selector.Offered.All(c => c.Owner == ally && c.IsUpgradable), "Forge selected from wrong deck or included unupgradable cards");
                    if(count > 2) { KlinkTarget = owner; Check(!Select(ForgeRestSiteOption.Id), "Forge targeted owner"); KlinkTarget = null; Check(!Select(ForgeRestSiteOption.Id), "Canceled Forge arrow succeeded"); KlinkTarget = ally; }
                    selector.Cancel = false; selector.UpgradeBeforeConfirm = true;
                    Check(!Select(ForgeRestSiteOption.Id) && hammer.FreeForgeCharges == 2, "Stale already-upgraded selection spent a charge");
                    Check(selector.LiveListUpdated, "Forge failed to remove just the upgraded card from the open list");
                    UpgradeAfterSelection = true;
                    Check(!Select(ForgeRestSiteOption.Id) && hammer.FreeForgeCharges == 2 && Options().Length == 4,
                        "Late upgrade after selection consumed free Forge or campfire action");
                    Check(!run.CurrentMapPointHistoryEntry!.GetEntry(owner.NetId).RestSiteChoices.Contains(ForgeRestSiteOption.Id),
                        "Rejected late Forge was recorded as completed");
                    int before = ally.Deck.Cards.Count(c => c.IsUpgraded);
                    Check(Select(ForgeRestSiteOption.Id), "Free Forge failed");
                    Check(ally.Deck.Cards.Count(c => c.IsUpgraded) == before + 1 && !owner.Deck.Cards.Any(c => c.IsUpgraded), "Forge did not upgrade exactly one teammate card");
                    Check(hammer.FreeForgeCharges == 1 && Options().Length == 3 && !Options().Contains(ForgeRestSiteOption.Id), "First Forge did not preserve normal action or repeated");
                    Check(!new ForgeRestSiteOption(owner).IsEnabled, "Forge could be regenerated within same campfire");
                    Check(Select("HEAL") && Options().Length == 0, "First Forge campfire did not finish");
                    NewSite(); Check(Select("LIFT") && Options().SequenceEqual([ForgeRestSiteOption.Id]), "Lift-first removed second free Forge");
                    Check(Select(ForgeRestSiteOption.Id) && hammer.FreeForgeCharges == 0 && Options().Length == 0, "Second free Forge failed to finish campfire");
                    NewSite(); UpgradeAfterSelection = true;
                    Check(!Select(ForgeRestSiteOption.Id) && Options().Length == 4 && hammer.FreeForgeCharges == 0,
                        "Late upgraded card consumed paid Forge action");
                    Check(Select(ForgeRestSiteOption.Id) && Options().Length == 0 && hammer.FreeForgeCharges == 0,
                        "Retrying paid Forge after stale selection failed");
                    NewSite();
                    foreach (var card in ally.Deck.Cards.Where(c => c.IsUpgradable)) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
                    Check(!new ForgeRestSiteOption(owner).OnSelect().GetAwaiter().GetResult() && hammer.FreeForgeCharges == 0,
                        "Forge with no remaining eligible target cards did not cancel safely");
                    var restored = (KlinkHammer)RelicModel.FromSerializable(hammer.ToSerializable());
                    Check(restored.FreeForgeCharges == 0, "Forge charges reset on save/load");
                    var decisionSync = typeof(ForgeRestSiteOption).Assembly.GetType("SpireFriends.SpireFriendsCode.RestSite.ForgeDecisionSync")!;
                    var expect = AccessTools.Method(decisionSync, "Expect");
                    var receive = AccessTools.Method(decisionSync, "Receive");
                    foreach (bool accepted in new[] { false, true })
                    {
                        uint id = accepted ? 102u : 101u;
                        var pending = (Task<bool>)expect.Invoke(null, [owner, ally, id])!;
                        var message = new ForgeDecisionMessage { OwnerSlot = (uint)seat, ChoiceId = id, Accepted = accepted };
                        var writer = new MegaCrit.Sts2.Core.Multiplayer.Serialization.PacketWriter(); message.Serialize(writer);
                        var reader = new MegaCrit.Sts2.Core.Multiplayer.Serialization.PacketReader(); reader.Reset(writer.Buffer);
                        var decoded = new ForgeDecisionMessage(); decoded.Deserialize(reader);
                        Check(decoded.OwnerSlot == (uint)seat && decoded.ChoiceId == id && decoded.Accepted == accepted,
                            "Forge decision packet changed outcome or identity");
                        receive.Invoke(null, [decoded, owner.NetId]);
                        Check(!pending.IsCompleted, "Forge accepted a decision from someone other than the card owner");
                        receive.Invoke(null, [decoded, ally.NetId]);
                        Check(pending.GetAwaiter().GetResult() == accepted, "Forge decision lost authoritative outcome");
                        receive.Invoke(null, [decoded, ally.NetId]);
                        Check(pending.Result == accepted, "Duplicate Forge decision changed outcome");
                    }
                    var liveCard = ally.Deck.Cards.First(); var wire = ((PlayerChoiceResult)AccessTools.Method(typeof(ForgeRestSiteOption), "CreateForgeChoice").Invoke(null, [ally, liveCard])!).ToNetData();
                    Check(ReferenceEquals(AccessTools.Method(typeof(ForgeRestSiteOption), "ResolveForgeChoice").Invoke(null, [ally, PlayerChoiceResult.FromNetData(owner,run,wire)]),liveCard), "Forge choice lost teammate deck identity on the wire");
                }
                finally { RestSiteOption.generateForTests = null; }
            }
            Godot.GD.Print("PASS: Klink Hammer 2–4 players, teammate targeting, cancellation, live upgrades, free/paid campfires and saved charges.");
        }
        finally { UpgradeAfterSelection = false; patcher.Unpatch(targetMethod,HarmonyPatchType.Prefix,patcher.Id); patcher.Unpatch(selectionMethod,HarmonyPatchType.Postfix,patcher.Id); }
    }
}


