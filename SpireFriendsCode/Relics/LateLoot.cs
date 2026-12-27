using BaseLib.Utils;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace SpireFriends.SpireFriendsCode.Relics;

// Subclassing keeps the original chest rules and typed RelicCmd.Obtain<T> intact.
// These are saved models, never separate rolls in the shared relic pool.
[Pool(typeof(EventRelicPool))]
public sealed class StrawberryGoblin : LootGoblin
{
    public override bool HasUponPickupEffect => true;
    protected override bool IsAllowedInternal(IRunState runState) => false;
    public override Task AfterObtained() => LateLoot.Reward(this, ModelDb.Relic<LootGoblin>(), 7);
}

[Pool(typeof(EventRelicPool))]
public sealed class PearOni : LootOni
{
    public override bool HasUponPickupEffect => true;
    protected override bool IsAllowedInternal(IRunState runState) => false;
    public override Task AfterObtained() => LateLoot.Reward(this, ModelDb.Relic<LootOni>(), 10);
}

[HarmonyPatch(typeof(RelicCmd), nameof(RelicCmd.Obtain), [typeof(RelicModel), typeof(Player), typeof(int)])]
internal static class LateLoot
{
    internal static bool SameRelic(RelicModel a, RelicModel b) =>
        a.Id == b.Id || (a is LootGoblin && b is LootGoblin) || (a is LootOni && b is LootOni);

    private static bool AtFinalChest(IRunState run)
    {
        if (run.CurrentActIndex != run.Acts.Count - 1 || run.CurrentMapCoord is not { } here || run.Map == null)
            return false;

        // Only marked treasure counts. A later ? room can still benefit from both relics.
        int? last = run.Map.GetAllMapPoints().Where(p => p.PointType == MapPointType.Treasure)
            .Max(p => (int?)p.coord.row);
        return last.HasValue && here.row >= last.Value;
    }

    // Substitute before history, inventory and pickup hooks run, so only one relic is obtained.
    private static bool Prefix(ref RelicModel relic, Player player, ref Task<RelicModel> __result)
    {
        if (relic is not (LootGoblin or LootOni)) return true;
        var incoming = relic;
        if (player.Relics.FirstOrDefault(r => SameRelic(r, incoming)) is { } owned)
        {
            __result = Task.FromResult(owned);
            return false;
        }
        if (relic is StrawberryGoblin or PearOni || !AtFinalChest(player.RunState)) return true;
        RelicModel replacement = relic is LootGoblin
            ? ModelDb.Relic<StrawberryGoblin>().ToMutable()
            : ModelDb.Relic<PearOni>().ToMutable();
        replacement.IsWax = relic.IsWax;
        relic = replacement;
        return true;
    }

    internal static Task Reward(RelicModel fruit, RelicModel original, int amount)
    {
        var owner = fruit.Owner;
        owner.RelicGrabBag.Remove(original);
        owner.RunState.SharedRelicGrabBag.Remove(original);
        if (!TestMode.IsOn && LocalContext.IsMe(owner)) Flip(original, fruit);
        return CreatureCmd.GainMaxHp(owner.Creature, amount);
    }

    private static void Flip(RelicModel original, RelicModel fruit)
    {
        if (NGame.Instance?.CurrentRunNode?.GlobalUi is not { } ui) return;
        var icon = new TextureRect {
            Texture = original.BigIcon,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Size = new Vector2(224, 224), PivotOffset = new Vector2(112, 112),
            Scale = Vector2.One * .35f, ZIndex = 100
        };
        var result = fruit.BigIcon;
        ui.AddChild(icon);
        icon.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center, Control.LayoutPresetMode.KeepSize);
        var tween = icon.CreateTween();
        tween.TweenProperty(icon, "scale", Vector2.One, .22).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenInterval(.35);
        tween.TweenProperty(icon, "scale", new Vector2(.01f, 1.12f), .15);
        tween.TweenCallback(Callable.From(() => { icon.Texture = result; icon.Modulate = new Color(2, 2, 2); }));
        tween.TweenProperty(icon, "scale", Vector2.One, .25).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(icon, "modulate", Colors.White, .25);
        tween.TweenInterval(.65);
        tween.TweenProperty(icon, "modulate:a", 0f, .3);
        tween.TweenCallback(Callable.From(icon.QueueFree));
    }
}
