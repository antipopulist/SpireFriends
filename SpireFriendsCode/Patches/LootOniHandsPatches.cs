using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.Patches;

// Presentation only: the companion never enters the native hand list, voting,
// or RPS. Native GetHand continues to return exactly one primary hand.
public static class LootOniHands
{
    private sealed class Pair
    {
        public required NHandImage Companion;
        public bool Frozen;
        public Color NormalModulate;
        public int PointedRelic = -1;
        public ulong PointingSince;
    }
    private static readonly ConditionalWeakTable<NHandImage, Pair> Pairs = new();
    private static readonly ConditionalWeakTable<NHandImage, object> Companions = new();
    private static readonly ConditionalWeakTable<TreasureRoomRelicSynchronizer, HolderList> Screens = new();
    private sealed class HolderList
    {
        public required List<NTreasureRoomRelicHolder> Holders;
    }

    public static Vector2 Offset(float rotation) => new Vector2(180, 35).Rotated(rotation);
    public static bool IsCompanion(NHandImage hand) => Companions.TryGetValue(hand, out _);
    public static NHandImage? GetCompanion(NHandImage primary) =>
        Pairs.TryGetValue(primary, out var pair) && GodotObject.IsInstanceValid(pair.Companion) ? pair.Companion : null;

    public static void RegisterScreen(TreasureRoomRelicSynchronizer sync, List<NTreasureRoomRelicHolder> holders)
    {
        Screens.Remove(sync);
        Screens.Add(sync, new HolderList { Holders = holders });
    }

    public static void Add(NHandImageCollection collection, Player? player, IRunState run)
    {
        if (player == null) return;
        var primary = collection.GetHand(player.NetId);
        if (primary == null || !LootOniRules.HasOni(player) || GetCompanion(primary) != null) return;
        var companion = NHandImage.Create(player, run.GetPlayerSlotIndex(player));
        companion.Name = "LootOniLeftHand" + player.NetId;
        companion.MouseFilter = Control.MouseFilterEnum.Ignore;
        collection.AddChild(companion);
        // Flip the artwork rather than the Control: negative Control scale
        // interferes with native mouse-down tweens and rotation handling.
        companion.GetNode<TextureRect>("TextureRect").FlipH = true;
        companion.GlobalPosition = primary.GlobalPosition + Offset(primary.Rotation);
        Companions.Add(companion, new object());
        Pairs.Add(primary, new Pair { Companion = companion, NormalModulate = companion.Modulate });
        if (primary.IsShown) companion.AnimateIn();
    }

    public static void Remove(NHandImage? primary)
    {
        if (primary == null || !Pairs.TryGetValue(primary, out var pair)) return;
        if (GodotObject.IsInstanceValid(pair.Companion)) pair.Companion.QueueFree();
        Pairs.Remove(primary);
    }

    public static void Freeze(NHandImage primary, bool frozen)
    {
        if (!Pairs.TryGetValue(primary, out var pair) || !GodotObject.IsInstanceValid(pair.Companion)) return;
        pair.Frozen = frozen;
        pair.PointedRelic = -1;
        pair.Companion.Modulate = pair.NormalModulate;
        pair.Companion.SetFrozenForRelicAwards(frozen);
    }

    public static void Follow(NHandImage primary, Vector2 desiredPosition)
    {
        if (!Pairs.TryGetValue(primary, out var pair) || !GodotObject.IsInstanceValid(pair.Companion) || pair.Frozen) return;
        var sync = RunManager.Instance.TreasureRoomRelicSynchronizer;
        var size = primary.GetViewportRect().Size;
        var down = Vector2.Down.Rotated(primary.Rotation);
        var target = size / 2 + size * down * 0.30f + Offset(primary.Rotation);
        bool firstPicked = LootOniRules.State(sync).FirstPicks.TryGetValue(primary.Player.NetId, out int first);
        if (firstPicked && Screens.TryGetValue(sync, out var screen))
        {
            var holder = screen.Holders.FirstOrDefault(h => GodotObject.IsInstanceValid(h) && h.Index == first);
            if (holder != null)
                target = holder.GlobalPosition + holder.Size / 2 + Vector2.Down.Rotated(primary.Rotation) * 90;
        }
        int pointedRelic = firstPicked ? first : -1;
        ulong now = Time.GetTicksMsec();
        if (pair.PointedRelic != pointedRelic)
        {
            pair.PointedRelic = pointedRelic;
            pair.PointingSince = now;
        }
        // Hold for 1.5 seconds, then fade over 0.4 seconds. Preserve the game's
        // remote-player tint and restore it immediately when Undo clears a pick.
        float fade = firstPicked ? Mathf.Clamp(((float)(now - pair.PointingSince) - 1500f) / 400f, 0f, 1f) : 0f;
        var tint = pair.NormalModulate;
        tint.A *= Mathf.Lerp(1f, 0.2f, fade);
        pair.Companion.Modulate = tint;
        pair.Companion.SetPointingPosition(target);
        pair.Companion.SetIsDown(false);
        if (pair.Companion.IsShown != primary.IsShown)
        {
            if (primary.IsShown) pair.Companion.AnimateIn();
            else pair.Companion.AnimateAway();
        }
        pair.Companion.Visible = primary.Visible;
    }
}

[HarmonyPatch(typeof(NHandImageCollection), "AddHand")]
internal static class LootOniAddHandPatch
{
    private static void Postfix(NHandImageCollection __instance, ulong playerId, IRunState ____runState) =>
        LootOniHands.Add(__instance, ____runState.GetPlayer(playerId), ____runState);
}

[HarmonyPatch(typeof(NHandImageCollection), "RemoveHand")]
internal static class LootOniRemoveHandPatch
{
    private static void Prefix(NHandImageCollection __instance, ulong playerId) => LootOniHands.Remove(__instance.GetHand(playerId));
}

[HarmonyPatch(typeof(NTreasureRoomRelicCollection), "InitializeRelics")]
internal static class LootOniHandTargetsPatch
{
    private static void Postfix(List<NTreasureRoomRelicHolder> ____holdersInUse) =>
        LootOniHands.RegisterScreen(RunManager.Instance.TreasureRoomRelicSynchronizer, ____holdersInUse);
}

[HarmonyPatch(typeof(NHandImage), "_Process")]
internal static class LootOniHandFollowPatch
{
    private static void Postfix(NHandImage __instance, Vector2 ____desiredPosition) => LootOniHands.Follow(__instance, ____desiredPosition);
}

[HarmonyPatch(typeof(NHandImage), "SetFrozenForRelicAwards")]
internal static class LootOniHandFreezePatch
{
    private static void Postfix(NHandImage __instance, bool frozenForRelicAwards) => LootOniHands.Freeze(__instance, frozenForRelicAwards);
}

[HarmonyPatch(typeof(NHandImage), "GetFrozenPosition")]
internal static class LootOniHandFrozenPositionPatch
{
    private static void Postfix(NHandImage __instance, ref Vector2 __result)
    {
        if (LootOniHands.IsCompanion(__instance)) __result += LootOniHands.Offset(__instance.Rotation);
    }
}

[HarmonyPatch(typeof(NHandImage), "AnimateIn")]
internal static class LootOniHandInPatch
{
    private static void Postfix(NHandImage __instance) => LootOniHands.GetCompanion(__instance)?.AnimateIn();
}

[HarmonyPatch(typeof(NHandImage), "AnimateAway")]
internal static class LootOniHandAwayPatch
{
    private static void Postfix(NHandImage __instance) => LootOniHands.GetCompanion(__instance)?.AnimateAway();
}

[HarmonyPatch(typeof(NHandImage), "SetSkipped")]
internal static class LootOniHandSkipPatch
{
    private static void Postfix(NHandImage __instance)
    {
        if (LootOniHands.GetCompanion(__instance) != null && !LootOniRules.State(RunManager.Instance.TreasureRoomRelicSynchronizer).FirstPicks.ContainsKey(__instance.Player.NetId))
            LootOniHands.GetCompanion(__instance)?.SetSkipped();
    }
}
