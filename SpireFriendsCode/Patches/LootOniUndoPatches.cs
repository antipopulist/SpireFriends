using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.Patches;

public static class LootOniUndo
{
    // Fits the native signed 8-bit relic-index packet, outside chest indices.
    // Enqueued directly: native PickRelicLocally logs by indexing the relic list.
    public const int ResetSelection = 127;
    public static void Request(TreasureRoomRelicSynchronizer sync)
    {
        var localId = (ulong)AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_localPlayerId").GetValue(sync)!;
        var state = LootOniRules.State(sync);
        if (sync.CurrentRelics == null || !state.Owners.Contains(localId) || state.UndoPending) return;
        var players = (IPlayerCollection)AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_runState").GetValue(sync)!;
        var queue = (ActionQueueSynchronizer)AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_actionQueueSynchronizer").GetValue(sync)!;
        state.UndoPending = true;
        int round = (int)AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_currentRound").GetValue(sync)!;
        queue.RequestEnqueue(new PickRelicAction(players.GetPlayer(localId)!, ResetSelection, round));
        LootOniRules.Notify(sync);
    }

    public static bool Receive(TreasureRoomRelicSynchronizer sync, Player player, int? index,
        List<TreasureRoomRelicSynchronizer.PlayerVote> votes, IPlayerCollection players, ulong localId,
        ref TreasureRoomRelicSynchronizer.PlayerVote? predicted)
    {
        if (index != ResetSelection) return false;
        var state = LootOniRules.State(sync);
        if (sync.CurrentRelics == null || !state.Owners.Contains(player.NetId)) return true;
        state.FirstPicks.Remove(player.NetId);
        var vote = votes[players.GetPlayerSlotIndex(player)];
        vote.index = null;
        vote.voteReceived = false;
        if (player.NetId == localId) { predicted = null; state.UndoPending = false; }
        LootOniRules.Notify(sync);
        return true;
    }

    public static void PositionButton(Control panel, Control button)
    {
        // The relic panel is only 900x580 and centered inside the full-screen room.
        // Anchor to the room, then let GlobalPosition convert into panel space.
        var room = panel.GetParent<Control>();
        var corner = room.Size - button.Size - new Vector2(40, 40);
        button.GlobalPosition = room.GetGlobalTransform() * corner;
    }

    public static void Update(NTreasureRoomRelicCollection screen, MegaLabel template,
        List<NTreasureRoomRelicHolder> holders, TreasureRoomRelicSynchronizer sync, ulong localId)
    {
        var button = screen.GetNodeOrNull<Button>("LootOniUndo");
        if (button == null)
        {
            button = new Button { Name = "LootOniUndo", Text = new LocString("relics", "SPIREFRIENDS-LOOT_ONI.undo").GetFormattedText(),
                MouseFilter = Control.MouseFilterEnum.Stop, FocusMode = Control.FocusModeEnum.All };
            screen.AddChild(button);
            button.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
            button.Size = new Vector2(220, 56);
            button.ZIndex = 10;
            screen.ItemRectChanged += () => PositionButton(screen, button);
            screen.GetParent<Control>().Resized += () => PositionButton(screen, button);
            button.AddThemeFontOverride("font", template.GetThemeFont("font"));
            button.AddThemeFontSizeOverride("font_size", 24);
            button.AddThemeColorOverride("font_color", new Color(1f, .9f, .65f));
            foreach (string styleName in new[] { "normal", "hover", "pressed", "disabled", "focus" })
            {
                var style = new StyleBoxFlat { BgColor = styleName == "hover" ? new Color(.28f,.22f,.12f) : new Color(.14f,.12f,.09f),
                    BorderColor = new Color(.65f,.52f,.28f), CornerRadiusTopLeft = 10, CornerRadiusTopRight = 10,
                    CornerRadiusBottomLeft = 10, CornerRadiusBottomRight = 10 };
                style.SetBorderWidthAll(2);
                if (styleName == "focus") { style.BgColor = Colors.Transparent; style.BorderColor = Colors.White; }
                button.AddThemeStyleboxOverride(styleName, style);
            }
            button.Pressed += () => Request(sync);
        }
        var state = LootOniRules.State(sync);
        var players = (IPlayerCollection)AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "_runState").GetValue(sync)!;
        var local = players.GetPlayer(localId)!;
        PositionButton(screen, button);
        button.Visible = sync.CurrentRelics != null && (state.FirstPicks.ContainsKey(localId) || sync.GetPlayerVote(local).voteReceived);
        button.Disabled = state.UndoPending || !(state.FirstPicks.ContainsKey(localId) || sync.GetPlayerVote(local).voteReceived);
        if (holders.Count > 0)
        {
            button.FocusNeighborTop = holders[0].GetPath();
            foreach (var holder in holders) holder.FocusNeighborBottom = button.Visible ? button.GetPath() : holder.GetPath();
            if (!button.Visible && button.HasFocus()) holders[0].GrabFocus();
        }
    }
}

[HarmonyPatch(typeof(NTreasureRoomRelicCollection), "OnRelicsAwarded")]
internal static class LootOniHideUndoPatch
{
    private static void Prefix(NTreasureRoomRelicCollection __instance)
    {
        var button = __instance.GetNodeOrNull<Button>("LootOniUndo");
        if (button != null) button.Visible = false;
    }
}
