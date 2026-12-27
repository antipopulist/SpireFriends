using System.Reflection;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;
using SpireFriends.SpireFriendsCode.Relics;
using SpireFriends.SpireFriendsCode.RestSite;

public partial class Runner
{
    private void CheckCampfireSounds()
    {
        var sounds = typeof(FaxRestSiteOption).Assembly.GetType("SpireFriends.SpireFriendsCode.RestSite.CampfireSounds")!;
        object Value(string name) => sounds.GetField(name, BindingFlags.Static | BindingFlags.NonPublic)!.GetRawConstantValue()!;
        Check((float)Value("HammerPitch") > 1 && (float)Value("MalletPitch") < 1, "Campfire pitch directions");
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") == null) return;
        var fax = Godot.GD.Load<Godot.AudioStreamWav>((string)Value("Printer"));
        Check(fax != null && fax.GetLength() is >= 1 and <= 2 && fax.LoopMode == Godot.AudioStreamWav.LoopModeEnum.Disabled,
            "Packaged Fax Machine should print once for 1-2 seconds");
    }

    private sealed class FaxSelector : ICardSelector
    {
        public bool Cancel;
        public Action? BeforeConfirm;
        public ulong Target;
        public List<CardModel> Offered = new();
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            Offered = options.ToList();
            if (!Cancel) { var action = BeforeConfirm; BeforeConfirm = null; action?.Invoke(); }
            return Task.FromResult<IEnumerable<CardModel>>(Cancel ? [] : [Offered.First(c => c.Owner.NetId == Target && c is SpitBall)]);
        }
        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives)
            => throw new NotSupportedException();
    }

    private static Player? FaxTarget;
    private static int FaxTargetCalls;
    private static bool SelectFaxTarget(ref Task<Player?> __result)
    {
        FaxTargetCalls++;
        __result = Task.FromResult(FaxTarget);
        return false;
    }
    private void CheckFax()
    {
        var poolOwner=Player.CreateForNewRun<Ironclad>(UnlockState.all,1);
        var poolAlly=Player.CreateForNewRun<Silent>(UnlockState.all,2);
        var poolRun=RunState.CreateForTest([poolOwner,poolAlly],seed:"FAXPOOL");
        var sharedPool=ModelDb.RelicPool<MegaCrit.Sts2.Core.Models.RelicPools.SharedRelicPool>().GetUnlockedRelics(poolOwner.UnlockState).ToArray();
        Check(sharedPool.Count(r=>r is FaxMachine)==1,"Fax is absent from or duplicated in the unlocked shared relic pool");
        int firstRareHits=0;
        for(ulong seed=0;seed<1000;seed++)
        {
            var bag=new RelicGrabBag();
            bag.Populate(poolOwner,new MegaCrit.Sts2.Core.Random.Rng(seed));
            Check(bag.Contains(ModelDb.Relic<FaxMachine>()),"Fax absent from populated reward grab bag");
            if(bag.PullFromFront(RelicRarity.Rare,poolRun) is FaxMachine) firstRareHits++;
        }
        Check(firstRareHits>0,"Fax never generated through native rare reward pulls");
        Godot.GD.Print($"PASS: Fax naturally appeared as the first Rare reward in {firstRareHits}/1000 seeded native grab bags; shared pool registration confirmed.");
        var patch = typeof(FaxMachine).Assembly.GetType("SpireFriends.SpireFriendsCode.Patches.FaxBackButton")!;
        var gate = patch.GetMethod("IsFax", BindingFlags.Static | BindingFlags.NonPublic)!;
        var cancel = patch.GetMethod("CompleteCancellation", BindingFlags.Static | BindingFlags.NonPublic)!;
        var prompt = new MegaCrit.Sts2.Core.Localization.LocString("rest_site_ui", "OPTION_SPIREFRIENDS_FAX.selection_prompt");
        var prefs = new MegaCrit.Sts2.Core.CardSelection.CardSelectorPrefs(prompt, 1) { Cancelable = true };
        Check((bool)gate.Invoke(null, [prefs])!, "Fax back button not recognized");
        prefs = new MegaCrit.Sts2.Core.CardSelection.CardSelectorPrefs(prompt, 1);
        Check(!(bool)gate.Invoke(null, [prefs])!, "Uncancelable grid got Back");
        prefs = new MegaCrit.Sts2.Core.CardSelection.CardSelectorPrefs(new MegaCrit.Sts2.Core.Localization.LocString("card_selection", "TO_REMOVE"), 1) { Cancelable = true };
        Check(!(bool)gate.Invoke(null, [prefs])!, "Fax Back leaked to another card picker");
        var completion = new TaskCompletionSource<IEnumerable<CardModel>>();
        Check((bool)cancel.Invoke(null, [completion])! && !completion.Task.Result.Any(), "Back did not resolve an empty selection");
        Check(!(bool)cancel.Invoke(null, [completion])!, "Repeated Back completed twice");
        var confirmed = new TaskCompletionSource<IEnumerable<CardModel>>();
        confirmed.SetResult([ModelDb.Card<SpitBall>()]);
        Check(!(bool)cancel.Invoke(null, [confirmed])! && confirmed.Task.Result.Single() is SpitBall, "Back replaced a confirmed choice");
        var targetMethod = HarmonyLib.AccessTools.Method(typeof(FaxRestSiteOption), "ChooseTeammate");
        var targetHarmony = new HarmonyLib.Harmony("SpireFriends.FaxTargetTests");
        targetHarmony.Patch(targetMethod, prefix: new HarmonyLib.HarmonyMethod(typeof(Runner), nameof(SelectFaxTarget)));
        try
        {
        foreach (int count in new[] { 2, 3, 4 })
        for (int seat = 0; seat < count; seat++)
        {
            var players = Enumerable.Range(1, count).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)).ToList();
            var run = RunState.CreateForTest(players, seed: "FAX");
            typeof(RunManager).GetProperty("CardSelectorStack")!.SetValue(RunManager.Instance, new MegaCrit.Sts2.Core.CardSelection.CardSelectorStack(run));
            var owner = players[seat];
            var ally = players[(seat + 1) % count];
            foreach (var player in players)
            {
                var card = run.CreateCard<SpitBall>(player);
                card.UpgradeInternal(); card.FinalizeUpgradeInternal();
                player.Deck.AddInternal(card);
            }
            var relic = (FaxMachine)ModelDb.Relic<FaxMachine>().ToMutable();
            owner.AddRelicInternal(relic);
            Check(relic.IsAllowed(run) && relic.Rarity == RelicRarity.Rare && relic.DisplayAmount == 1, "Fax rarity/eligibility/charge");
            Check(!relic.TryModifyRestSiteOptions(ally, new List<RestSiteOption>()), "Fax offered to non-owner");
            var original = ally.Deck.Cards.OfType<SpitBall>().Single();
            original.DowngradeInternal();
            int sourceCount = ally.Deck.Cards.Count;
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var sync = (RestSiteSynchronizer)RuntimeHelpers.GetUninitializedObject(typeof(RestSiteSynchronizer));
            typeof(RestSiteSynchronizer).GetField("_playerCollection", fields)!.SetValue(sync, run);
            var sites = typeof(RestSiteSynchronizer).GetField("_restSites", fields)!;
            sites.SetValue(sync, Activator.CreateInstance(sites.FieldType));
            typeof(RestSiteSynchronizer).GetField("_logger", fields)!.SetValue(sync,
                new MegaCrit.Sts2.Core.Logging.Logger("FaxTest", MegaCrit.Sts2.Core.Logging.LogType.GameSync));
            var choose = typeof(RestSiteSynchronizer).GetMethod("ChooseOption", fields)!;
            bool Select(string id) => ((Task<bool>)choose.Invoke(sync, [owner, sync.GetOptionsForPlayer(owner).ToList().FindIndex(o => o.OptionId == id)])!).GetAwaiter().GetResult();
            string[] Options() => sync.GetOptionsForPlayer(owner).Select(o => o.OptionId).ToArray();
            void NewSite()
            {
                run.AppendToMapPointHistory(MapPointType.RestSite, RoomType.RestSite, null);
                sync.BeginRestSite();
            }
            RestSiteOption.generateForTests = p =>
            {
                var options = new List<RestSiteOption> { new FakeCampOption(p, "HEAL"), new FakeCampOption(p, "SMITH"), new FakeCampOption(p, "MEND"), new FakeCampOption(p, "LIFT") };
                relic.TryModifyRestSiteOptions(p, options);
                return options;
            };
            FaxTarget = ally; FaxTargetCalls = 0;
            var selector = new FaxSelector { Target = ally.NetId };
            using var selectionScope = MegaCrit.Sts2.Core.CardSelection.CardSelectorStack.SetTestSelector(selector);
            try
            {
                NewSite();
                int deckCount = owner.Deck.Cards.Count;
                if (count > 2)
                {
                    FaxTarget = null;
                    Check(!Select(FaxRestSiteOption.Id) && !relic.FreeFaxUsed && Options().Length == 5 && owner.Deck.Cards.Count == deckCount, "Canceling teammate arrow consumed Fax");
                    FaxTarget = owner;
                    Check(!Select(FaxRestSiteOption.Id) && !relic.FreeFaxUsed, "Fax accepted self as target");
                    selector.Cancel = true;
                    foreach (var teammate in players.Where(p => p != owner))
                    {
                        FaxTarget = teammate;
                        Check(!Select(FaxRestSiteOption.Id) && selector.Offered.All(c => c.Owner == teammate) && selector.Offered.Count == teammate.Deck.Cards.Count, "Teammate picker showed another deck");
                    }
                    FaxTarget = ally;
                }
                selector.Cancel = true;
                Check(!Select(FaxRestSiteOption.Id), "Canceled Fax succeeded");
                Check(!relic.FreeFaxUsed && owner.Deck.Cards.Count == deckCount && Options().Length == 5, "Cancel consumed charge/action or copied card");
                Check(selector.Offered.Count == ally.Deck.Cards.Count(c => c.Type != CardType.Quest) && selector.Offered.All(c => c.Owner == ally), "Fax did not restrict selection to the chosen teammate");
                selector.Cancel = false;
                Check(selector.Offered.Contains(original) && !original.IsUpgraded, "Picker does not hold live teammate cards");
                selector.BeforeConfirm = () => { original.UpgradeInternal(); original.FinalizeUpgradeInternal(); };
                Check(Select(FaxRestSiteOption.Id), "Free Fax failed");
                var copy = owner.Deck.Cards.Last();
                Check(copy is SpitBall && copy.IsUpgraded && copy.Owner == owner && copy != original, "Copy identity, ownership or upgrade wrong");
                Check(copy.DynamicVars["Increase"].BaseValue == 10, "Upgrade completed before confirmation was not copied");
                var freeze = typeof(FaxRestSiteOption).GetMethod("FreezeCard", BindingFlags.Static | BindingFlags.NonPublic)!;
                var frozen = (CardModel)freeze.Invoke(null, [original])!;
                var wire = MegaCrit.Sts2.Core.GameActions.PlayerChoiceResult.FromMutableCard(frozen).ToNetData();
                original.DowngradeInternal();
                Check(copy.IsUpgraded && frozen.IsUpgraded && copy.DynamicVars["Increase"].BaseValue == 10, "Later source change altered copy");
                var remote = MegaCrit.Sts2.Core.GameActions.PlayerChoiceResult.FromNetData(owner, run, wire).AsMutableCard()!;
                Check(remote.IsUpgraded && remote.DynamicVars["Increase"].BaseValue == 10, "Remote peer copied its later live state instead of confirmation snapshot");
                var beforeUpgrade = (CardModel)freeze.Invoke(null, [original])!;
                original.UpgradeInternal(); original.FinalizeUpgradeInternal();
                Check(!beforeUpgrade.IsUpgraded && beforeUpgrade.DynamicVars["Increase"].BaseValue == 5, "Upgrade after confirmation changed existing copy");
                Check(owner.Deck.Cards.Count == deckCount + 1 && ally.Deck.Cards.Count == sourceCount && ally.Deck.Cards.Contains(original), "Fax moved teammate card");
                Check(relic.FreeFaxUsed && relic.DisplayAmount == 0 && Options().Length == 4 && !Options().Contains(FaxRestSiteOption.Id), "Free Fax consumed normal action or can repeat");
                Check(Select("SMITH") && Options().Length == 0, "Free Fax followed by Smith did not finish");
                var restored = (FaxMachine)RelicModel.FromSerializable(relic.ToSerializable());
                Check(restored.FreeFaxUsed && restored.DisplayAmount == 0, "Free Fax charge reset on save/load");
                Check(!((FaxMachine)RelicModel.FromSerializable(ModelDb.Relic<FaxMachine>().ToMutable().ToSerializable())).FreeFaxUsed, "Unused charge lost on save/load");
                NewSite();
                Check(Select(FaxRestSiteOption.Id) && Options().Length == 0, "Paid Fax did not spend campfire action");
                NewSite();
                Check(Select("LIFT") && Options().Length == 0, "Spent free charge preserved Fax after Lift");
                foreach (var normal in new[] { "HEAL", "SMITH", "LIFT" })
                {
                    relic.FreeFaxUsed = false;
                    NewSite();
                    Check(Select(normal) && Options().SequenceEqual(new[] { FaxRestSiteOption.Id }), "Normal action did not retain free Fax: " + normal);
                    selector.Cancel = true;
                    Check(!Select(FaxRestSiteOption.Id) && !relic.FreeFaxUsed && Options().Length == 1, "Cancel after normal action consumed free Fax");
                    selector.Cancel = false;
                    Check(Select(FaxRestSiteOption.Id) && Options().Length == 0, "Free Fax after normal action did not finish");
                }
                owner.AddRelicInternal(ModelDb.Relic<Tentlet>().ToMutable());
                relic.FreeFaxUsed = false;
                NewSite();
                Check(Select("SMITH") && Options().SequenceEqual(new[] { "MEND", FaxRestSiteOption.Id }), "Tentlet and free Fax did not coexist");
                Check(Select(FaxRestSiteOption.Id) && Options().SequenceEqual(new[] { "MEND" }), "Free Fax consumed free Mend");
                Check(Select("MEND") && Options().Length == 0, "Mend did not finish Fax/Tentlet campfire");
                NewSite();
                Check(Select(FaxRestSiteOption.Id) && Options().SequenceEqual(new[] { "MEND" }), "Paid Fax consumed Tentlet Mend");
                owner.AddRelicInternal(ModelDb.Relic<MiniatureTent>().ToMutable());
                NewSite();
                Check(Select("SMITH") && Options().Contains(FaxRestSiteOption.Id), "Miniature Tent lost paid Fax");
                Check(Select(FaxRestSiteOption.Id) && Options().Length == 3, "Paid Fax bypassed Miniature Tent");
                Check(!sync.GetOptionsForPlayer(ally).Any(o => o is FaxRestSiteOption), "Fax changed teammate options");
                Check(count == 2 ? FaxTargetCalls == 0 : FaxTargetCalls > 0, "Two-player auto-target / multiplayer arrow routing failed");
            }
            finally { RestSiteOption.generateForTests = null; }
        }
        } finally { targetHarmony.Unpatch(targetMethod, HarmonyLib.HarmonyPatchType.Prefix, targetHarmony.Id); }
        var solo = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
        Check(!ModelDb.Relic<FaxMachine>().IsAllowed(RunState.CreateForTest([solo])), "Fax offered in solo");
        solo = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
        var emptyAlly = Player.CreateForNewRun<Silent>(UnlockState.all, 2);
        RunState.CreateForTest([solo, emptyAlly]);
        solo.AddRelicInternal(ModelDb.Relic<FaxMachine>().ToMutable());
        foreach (var card in emptyAlly.Deck.Cards.ToList()) card.RemoveFromCurrentPile(silent: true);
        var emptyOption = new FaxRestSiteOption(solo);
        Check(!emptyOption.IsEnabled && !emptyOption.OnSelect().GetAwaiter().GetResult(), "Empty teammate deck allowed Fax");
        foreach (var lang in Directory.GetDirectories("../SpireFriends/localization"))
        {
            var json = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(lang, "rest_site_ui.json")))!;
            Check(new[] { "name", "description", "free_description", "selection_prompt" }.All(key => json.TryGetValue("OPTION_SPIREFRIENDS_FAX." + key, out var text) && !string.IsNullOrWhiteSpace(text)), "Missing Fax campfire localization");
        }
        Godot.GD.Print("PASS: Fax Machine: 2-4 players/all seats, real deck copies and upgrades, confirmation-time upgrade snapshots and serialized peer agreement, cancellation, free/paid actions, save/load, Tentlet, Miniature Tent, empty decks, 16 languages");
    }
}
