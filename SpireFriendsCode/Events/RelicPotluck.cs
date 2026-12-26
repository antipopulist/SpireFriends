using BaseLib.Abstracts;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using SpireFriends.SpireFriendsCode.Patches;
using SpireFriends.SpireFriendsCode.Relics;

namespace SpireFriends.SpireFriendsCode.Events;

public sealed class RelicPotluck : CustomEventModel
{
    private const string Prefix = "SPIREFRIENDS-RELIC_POTLUCK";
    private RelicModel? _contribution;
    private bool _committed, _ready, _poolOpen, _choosing, _locked;
    private NTreasureRoomRelicCollection? _collection;
    private Control? _poolUi;
    private PotluckContributionView? _contributionUi;
    internal RelicModel[] OfferedRelics { get; private set; } = [];
    internal bool Committed => _committed;
    internal bool Locked => _locked;
    internal RelicModel? Selection => _contribution;
    private List<(Player Player, Task Task)> _pickupTasks = [];
    internal IEnumerable<Player> PendingPickupPlayers => _pickupTasks.Where(p => !p.Task.IsCompleted).Select(p => p.Player).Distinct();
    protected override void AfterCloned()
    {
        base.AfterCloned();
        _pickupTasks = [];
        _contributionUi = null;
        OfferedRelics = [];
        _contribution = null;
        _collection = null;
        _poolUi = null;
        _committed = _ready = _poolOpen = _choosing = _locked = false;
    }
    public override string CustomInitialPortraitPath => "res://images/events/relic_trader.png";
    public override LocString InitialDescription => Page("INITIAL");
    private LocString Page(string name) => L10NLookup($"{Prefix}.pages.{name}.description");
    private static string Key(string name) => $"{Prefix}.pages.INITIAL.options.{name}";

    // Counters alone are not charges (e.g. Pen Nib). IsUsedUp overrides identify
    // finite-use relics even after they are exhausted. Fax has a rechargeable free use.
    internal static bool CostsHp(RelicModel relic) => relic.HasUponPickupEffect || relic is FaxMachine or KlinkHammer or SmithsMallet or RedSpade ||
        relic.GetType().GetProperty(nameof(RelicModel.IsUsedUp))!.GetMethod!.DeclaringType != typeof(RelicModel);
    internal static bool CanOffer(RelicModel relic) => !relic.IsWax && !relic.IsMelted &&
        relic.Rarity != MegaCrit.Sts2.Core.Entities.Relics.RelicRarity.Ancient;
    public override bool IsAllowed(IRunState runState) => Configuration.ContentSettings.Enabled(this, runState) && runState.CurrentActIndex is 1 or 2 && runState.Players.Count > 1 &&
        runState.Players.All(p => p.Creature.IsAlive && p.Relics.Any(r => CanOffer(r) && (!CostsHp(r) || p.Creature.CurrentHp > 14)));

    public static bool IsTrading(IRunState run) => EventSynchronizerCompat.CurrentEvents
        .OfType<RelicPotluck>().Any(e => e.Owner?.RunState == run && e._poolOpen) == true;
    internal static void TrackPickup(Player player, Task task)
    {
        if (!IsTrading(player.RunState)) return;
        foreach (var e in EventSynchronizerCompat.CurrentEvents.OfType<RelicPotluck>())
            e._pickupTasks.Add((player, task));
    }
    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
        [new EventOption(this, BeginContribution, Key("BEGIN"))];

    private Task BeginContribution()
    {
        _choosing = true;
        SetEventState(Page("FREE"), ContributionOptions());
        if (ReferenceEquals(RunManager.Instance.EventSynchronizer.GetLocalEvent(), this))
            ShowContributionUi();
        return Task.CompletedTask;
    }

    private IReadOnlyList<EventOption> ContributionOptions()
    {
        OfferedRelics = Owner!.Relics.Where(CanOffer).ToArray();
        // Native event choices carry the selected index to every peer. The custom
        // icon screen uses these same options without exposing a text list.
        return OfferedRelics.Select(relic =>
            new EventOption(this, () => Contribute(relic), Key(CostsHp(relic) ? "PAID" : "FREE"), disableOnChosen: false).WithOverridenHistoryName(relic.Title)).ToArray();
    }
    public override void OnRoomEnter()
    {
        if (!_choosing || IsFinished || _poolOpen) return;
        ShowContributionUi();
    }
    private void ShowContributionUi()
    {
        if (GodotObject.IsInstanceValid(_contributionUi)) return;
        var room = NEventRoom.Instance!;
        _contributionUi = new PotluckContributionView();
        _contributionUi.Initialize(this);
        room.AddChild(_contributionUi);
        _contributionUi.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        room.Layout!.Hide();
    }
    internal void ChooseContribution(int index)
    {
        if (!_choosing || _locked || index < 0 || index >= OfferedRelics.Length) return;
        var relic = OfferedRelics[index];
        if (!CanOffer(relic) || (CostsHp(relic) && Owner!.Creature.CurrentHp <= 14)) return;
        RunManager.Instance.EventSynchronizer.ChooseLocalOption(index);
    }
    internal static IEnumerable<RelicPotluck> ActiveContributions =>
        EventSynchronizerCompat.CurrentEvents.OfType<RelicPotluck>();
    private void CloseContributionUi()
    {
        if (GodotObject.IsInstanceValid(_contributionUi))
        {
            // Stop rendering and intercepting input immediately, rather than waiting
            // for QueueFree at the end of the frame. The next phase owns all remaining interaction.
            _contributionUi!.Hide();
            _contributionUi.ProcessMode = Godot.Node.ProcessModeEnum.Disabled;
            _contributionUi.GetParent()?.RemoveChild(_contributionUi);
            _contributionUi.QueueFree();
        }
        _contributionUi = null;
    }
    internal bool TrySelectContribution(RelicModel relic)
    {
        if (_locked || !Owner!.Relics.Contains(relic) || !CanOffer(relic)) return false;
        if (CostsHp(relic) && Owner.Creature.CurrentHp <= 14) return false;
        _committed = true;
        _contribution = relic;
        return true;
    }
    private Task Contribute(RelicModel relic)
    {
        if (!TrySelectContribution(relic)) return Task.CompletedTask;
        var events = OrderedContributions();
        // Only the host decides which last-second revisions made it into the trade.
        // Peers apply this exact snapshot, never their own timing-dependent choices.
        if (RunManager.Instance.NetService.Type == NetGameType.Client ||
            events.Any(e => !e._committed || e._locked)) return Task.CompletedTask;
        var indices = events.Select(e => Array.IndexOf(e.OfferedRelics, e._contribution)).ToArray();
        PotluckSelectionSync.SendLock(indices);
        return LockContributions(indices);
    }
    internal static RelicPotluck[] OrderedContributions()
    {
        var events = ActiveContributions.ToArray();
        return events[0].Owner!.RunState.Players.Select(p => events.Single(e => e.Owner == p)).ToArray();
    }
    internal static async Task LockContributions(int[] indices)
    {
        var events = OrderedContributions();
        if (events.Any(e => e._locked)) return;
        if (indices.Length != events.Length || events.Where((e, i) =>
            indices[i] < 0 || indices[i] >= e.OfferedRelics.Length).Any())
            throw new InvalidOperationException("Invalid Potluck selection snapshot.");
        for (int i = 0; i < events.Length; i++)
        {
            events[i]._locked = events[i]._committed = true;
            events[i]._contribution = events[i].OfferedRelics[indices[i]];
        }
        foreach (var e in events)
        {
            var relic = e._contribution!;
            if (CostsHp(relic)) await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), e.Owner!.Creature,
                14, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
            await RelicCmd.Remove(relic);
            e._contribution = ModelDb.GetById<RelicModel>(relic.Id);
            e._ready = true;
        }
        events[0].TryStartPool();
    }
    private void TryStartPool()
    {
        var events = EventSynchronizerCompat.CurrentEvents.OfType<RelicPotluck>().ToArray();
        if (events.Length != Owner!.RunState.Players.Count || events.Any(e => !e._ready || e._poolOpen)) return;
        foreach (var e in events) e._poolOpen = true;
        // Keep the contribution order tied to player slots, independent of click order.
        var models = Owner.RunState.Players.Select(p => events.Single(e => e.Owner == p)._contribution!).ToList();
        InitializePool(RunManager.Instance.TreasureRoomRelicSynchronizer, Owner.RunState, models);
        var local = (RelicPotluck)RunManager.Instance.EventSynchronizer.GetLocalEvent();
        TaskHelper.RunSafely(local.ShowPool(events));
    }
    internal static void InitializePool(TreasureRoomRelicSynchronizer sync, IRunState run, List<RelicModel> models)
    {
        // Seed native voting directly: do not generate chest loot or trigger chest relics.
        AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_currentRelics").SetValue(sync, models);
        var votes = (List<TreasureRoomRelicSynchronizer.PlayerVote>)AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_votes").GetValue(sync)!;
        votes.Clear();
        foreach (var player in run.Players) votes.Add(new TreasureRoomRelicSynchronizer.PlayerVote());
        AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_predictedVote").SetValue(sync, null);
        AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_rounds").SetValue(sync, 1);
        AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_currentRound").SetValue(sync, 0);
        ((System.Collections.IList)AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_bufferedVotes").GetValue(sync)!).Clear();
        LootOniRules.Start(sync, Array.Empty<Player>());
    }
    private async Task ShowPool(RelicPotluck[] events)
    {
        foreach (var e in events) e.CloseContributionUi();
        var room = NEventRoom.Instance!;
        // Reuse the actual chest selection widget, including hands and RPS animations.
        var source = GD.Load<PackedScene>("res://scenes/rooms/treasure_room.tscn").Instantiate<Control>();
        var owned = source.FindChildren("*", "", true, false).Where(n => n.Owner == source).Select(n => (Node: n, Unique: n.UniqueNameInOwner)).ToArray();
        _poolUi = new Control { Name = "PotluckRelicPicker", MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (var name in new[] { "RelicCollection", "EmptyLabel", "FightBackstop", "HandsContainer" })
        {
            var node = source.GetNode<Node>(name);
            source.RemoveChild(node);
            _poolUi.AddChild(node);
        }
        foreach (var entry in owned.Where(e => _poolUi.IsAncestorOf(e.Node)))
        {
            entry.Node.UniqueNameInOwner = false;
            entry.Node.Owner = _poolUi;
            entry.Node.UniqueNameInOwner = entry.Unique;
        }
        _collection = _poolUi.GetNode<NTreasureRoomRelicCollection>("RelicCollection");
        source.Free();
        room.AddChild(_poolUi);
        _poolUi.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _collection.Initialize(Owner!.RunState);
        _collection.InitializeRelics();
        room.Layout!.Hide();
        var pickupStatus = new PotluckPickupStatus();
        pickupStatus.Initialize(this);
        _poolUi.AddChild(pickupStatus);
        _collection.AnimIn();
        await _collection.RelicPickingFinished();
        // Native chest animation launches acquisition tasks; wait for choice-based
        // pickup effects (such as Package Enhancement) before allowing the event to end.
        await Task.WhenAll(_pickupTasks.Select(p => p.Task));
        _collection.AnimOut();
        _poolUi?.QueueFree();
        _collection = null;
        _poolUi = null;
        room.Layout!.Show();
        foreach (var e in events)
        {
            e.CloseContributionUi();
            e._poolOpen = false;
            e.SetEventFinished(e.Page("DONE"));
        }
    }
    private static void Reown(Node node, Node owner)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child.Owner == null) child.Owner = owner;
            Reown(child, owner);
        }
    }
    public override void OnRoomExit()
    {
        CloseContributionUi();
        if (_collection != null && GodotObject.IsInstanceValid(_collection)) _poolUi?.QueueFree();
        _collection = null;
        _poolUi = null;
        if (_poolOpen)
        {
            AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_currentRelics")
                .SetValue(RunManager.Instance.TreasureRoomRelicSynchronizer, null);
            _poolOpen = false;
        }
    }
}

[HarmonyPatch(typeof(RelicCmd), nameof(RelicCmd.Obtain), [typeof(RelicModel), typeof(Player), typeof(int)])]
internal static class PotluckPickupTracking
{
    private static void Postfix(Player player, Task<RelicModel> __result) => RelicPotluck.TrackPickup(player, __result);
}
