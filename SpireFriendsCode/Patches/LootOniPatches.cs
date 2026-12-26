using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Relics;

namespace SpireFriends.SpireFriendsCode.Patches;

public static class LootOniRules
{
    public sealed class ChestState
    {
        public bool UndoPending;
        public readonly HashSet<ulong> Owners = new();
        public readonly Dictionary<ulong, int> FirstPicks = new();
    }
    private static readonly ConditionalWeakTable<TreasureRoomRelicSynchronizer, ChestState> States = new();
    public static ChestState State(TreasureRoomRelicSynchronizer sync) => States.GetOrCreateValue(sync);
    public static bool HasOni(Player p) => !SpireFriends.SpireFriendsCode.Events.RelicPotluck.IsTrading(p.RunState) && p.RunState.Players.Count > 1 && p.Relics.OfType<LootOni>().Any();
    public static void Start(TreasureRoomRelicSynchronizer sync, IEnumerable<Player> players)
    {
        States.Remove(sync);
        foreach (var p in players.Where(HasOni)) State(sync).Owners.Add(p.NetId);
    }
    public static void Notify(TreasureRoomRelicSynchronizer sync) =>
        ((Action?)AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "VotesChanged").GetValue(sync))?.Invoke();
}

[HarmonyPatch(typeof(TreasureRoomRelicSynchronizer), "BeginRelicPicking")]
internal static class LootOniBeginPatch
{
    private static void Prefix(TreasureRoomRelicSynchronizer __instance, IRunState ____runState)
    {
        if (__instance.CurrentRelics == null) LootOniRules.Start(__instance, ____runState.Players);
    }
    private static void Postfix(TreasureRoomRelicSynchronizer __instance, IRunState ____runState,
        List<RelicModel>? ____currentRelics, RelicGrabBag ____sharedGrabBag, Rng ____rng,
        List<TreasureRoomRelicSynchronizer.PlayerVote> ____votes, ulong ____localPlayerId)
    {
        if (____currentRelics == null) return;
        var state = LootOniRules.State(__instance);
        foreach (var player in ____runState.Players.Where(p => state.Owners.Contains(p.NetId)))
        {
            if (Hook.ShouldGenerateTreasure(player.RunState, player))
                ____currentRelics.Add(____sharedGrabBag.PullFromFront(RelicFactory.RollRarity(____rng), player.RunState) ?? RelicFactory.FallbackRelic);
            // The game's simulated teammates have no second input source.
            if (RunManager.Instance.IsSingleplayerOrFakeMultiplayer && player.NetId != ____localPlayerId)
            {
                var vote = ____votes[____runState.GetPlayerSlotIndex(player)];
                if (vote.index is int pick && ____currentRelics.Count > 1)
                {
                    state.FirstPicks[player.NetId] = pick;
                    vote.index = (pick + 1 + ____rng.NextInt(____currentRelics.Count - 1)) % ____currentRelics.Count;
                }
            }
        }
        if (state.Owners.Count > 0) LootOniRules.Notify(__instance);
    }
}

[HarmonyPatch(typeof(TreasureRoomRelicSynchronizer), "OnPicked")]
internal static class LootOniPickPatch
{
    private static bool Prefix(TreasureRoomRelicSynchronizer __instance, Player player, int? index, int roundIndex, int ____currentRound,
        ulong ____localPlayerId, ref TreasureRoomRelicSynchronizer.PlayerVote? ____predictedVote,
        List<TreasureRoomRelicSynchronizer.PlayerVote> ____votes, IRunState ____runState)
    {
        var state = LootOniRules.State(__instance);
        // Preserve native buffering/rejection before applying first-pick or undo state.
        if (roundIndex != ____currentRound) return true;
        if (LootOniUndo.Receive(__instance, player, index, ____votes, ____runState, ____localPlayerId, ref ____predictedVote)) return false;
        if (__instance.CurrentRelics == null || !state.Owners.Contains(player.NetId) || !index.HasValue) return true;
        if (index < 0 || index >= __instance.CurrentRelics.Count) return false;
        if (state.FirstPicks.TryGetValue(player.NetId, out int first)) return first != index.Value;
        state.FirstPicks.Add(player.NetId, index.Value);
        if (player.NetId == ____localPlayerId) ____predictedVote = null;
        // A first pick does not complete the player's vote or trigger awards.
        LootOniRules.Notify(__instance);
        return false;
    }
}

[HarmonyPatch(typeof(TreasureRoomRelicSynchronizer), "PickRelicLocally")]
internal static class LootOniLocalPickPatch
{
    private static bool Prefix(TreasureRoomRelicSynchronizer __instance, int? index, ulong ____localPlayerId,
        TreasureRoomRelicSynchronizer.PlayerVote? ____predictedVote)
    {
        var state = LootOniRules.State(__instance);
        if (!state.Owners.Contains(____localPlayerId)) return true;
        if (state.UndoPending) return false;
        if (state.FirstPicks.TryGetValue(____localPlayerId, out int first)) return index != first;
        // Wait for the first click to round-trip before accepting the next.
        return ____predictedVote == null;
    }
}

[HarmonyPatch(typeof(NTreasureRoomRelicCollection), "InitializeRelics")]
internal static class LootOniLayoutPatch
{
    private static void Prefix(List<Control> ____holderLayouts, Control ____relicContainer)
    {
        int count = RunManager.Instance.TreasureRoomRelicSynchronizer.CurrentRelics?.Count ?? 0;
        while (____holderLayouts.Count < count)
        {
            var layout = new Control { Name = "LootOniLayout" + (____holderLayouts.Count + 1), MouseFilter = Control.MouseFilterEnum.Ignore };
            ____relicContainer.AddChild(layout);
            layout.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            for (int i = 0; i <= ____holderLayouts.Count; i++)
            {
                var holder = GD.Load<PackedScene>("res://scenes/ui/treasure_relic_holder.tscn").Instantiate<NTreasureRoomRelicHolder>();
                layout.AddChild(holder);
            }
            ____holderLayouts.Add(layout);
        }
    }
    private static void Postfix(NTreasureRoomRelicCollection __instance, List<NTreasureRoomRelicHolder> ____holdersInUse)
    {
        var sync = RunManager.Instance.TreasureRoomRelicSynchronizer;
        if (LootOniRules.State(sync).Owners.Count == 0 || sync.CurrentRelics == null) return;
        int count = sync.CurrentRelics.Count;
        if (count < 2) return;
        float min = 62;
        float max = 702;
        float center = (min + max) / 2;
        float y = 222;
        ____holdersInUse.RemoveAll(h => h.Index >= count);
        for (int i = 0; i < count; i++)
        {
            var holder = ____holdersInUse[i];
            int columns = Math.Min(4, count - (i / 4) * 4);
            float spacing = Math.Max(260, (max - min) / 3);
            holder.Position = new Vector2(center + (i % 4 - (columns - 1) / 2f) * spacing,
                y + (i / 4 - ((count + 3) / 4 - 1) / 2f) * 320);
            holder.FocusNeighborLeft = ____holdersInUse[(i + count - 1) % count].GetPath();
            holder.FocusNeighborRight = ____holdersInUse[(i + 1) % count].GetPath();
        }
        AccessTools.Method(typeof(NTreasureRoomRelicCollection), "RefreshVotes").Invoke(__instance, null);
    }
}

[HarmonyPatch(typeof(NTreasureRoomRelicCollection), "RefreshVotes")]
internal static class LootOniNoticePatch
{
    private static void Postfix(NTreasureRoomRelicCollection __instance, IRunState ____runState,
        List<NTreasureRoomRelicHolder> ____holdersInUse, MegaLabel ____fightLabel)
    {
        if (____runState == null) return;
        var sync = RunManager.Instance.TreasureRoomRelicSynchronizer;
        var state = LootOniRules.State(sync);
        if (state.Owners.Count == 0) return;
        foreach (var holder in ____holdersInUse)
        {
            var label = holder.GetNodeOrNull<MegaLabel>("LootOniCopyLabel");
            var players = ____runState.Players.Where(p => state.FirstPicks.GetValueOrDefault(p.NetId, -1) == holder.Index).ToList();
            if (players.Count == 0) { if (label != null) label.Visible = false; continue; }
            if (label == null)
            {
                label = MakeLabel("LootOniCopyLabel", ____fightLabel, new Vector2(-57, 210), new Vector2(250, 65));
                holder.AddChild(label);
            }
            var notice = new LocString("relics", "SPIREFRIENDS-LOOT_ONI.copy_notice");
            notice.Add("Players", string.Join(", ", players.Select(p => "P" + (____runState.GetPlayerSlotIndex(p) + 1))));
            label.SetTextAutoSize(notice.GetFormattedText()); label.Visible = true;
        }
        ulong localId = (ulong)AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_localPlayerId").GetValue(sync)!;
        if (!state.Owners.Contains(localId)) return;
        LootOniUndo.Update(__instance, ____fightLabel, ____holdersInUse, sync, localId);
        var hint = __instance.GetNodeOrNull<MegaLabel>("LootOniPickHint");
        if (hint == null)
        {
            hint = MakeLabel("LootOniPickHint", ____fightLabel, new Vector2(0, 80), new Vector2(__instance.Size.X, 70));
            __instance.AddChild(hint);
        }
        hint.SetTextAutoSize(new LocString("relics", "SPIREFRIENDS-LOOT_ONI." +
            (state.FirstPicks.ContainsKey(localId) ? "second_pick" : "first_pick")).GetFormattedText());
    }
    private static MegaLabel MakeLabel(string name, MegaLabel template, Vector2 position, Vector2 size)
    {
        var label = new MegaLabel { Name = name, Position = position, Size = size, AutoSizeEnabled = true,
            MinFontSize = 16, MaxFontSize = 22, HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontOverride("font", template.GetThemeFont("font"));
        label.AddThemeColorOverride("font_color", new Color(0.65f, 1f, 0.65f));
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 5);
        return label;
    }
}

