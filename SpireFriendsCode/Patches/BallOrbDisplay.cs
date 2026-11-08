using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Orbs;
using SpireFriends.SpireFriendsCode.Orbs;

namespace SpireFriends.SpireFriendsCode.Patches;

[HarmonyPatch(typeof(OrbModel), "get_HoverTips")]
internal static class BallOrbHoverTip
{
    private static bool Prefix(OrbModel __instance, ref IEnumerable<IHoverTip> __result)
    {
        if (__instance is not BallOrb orb) return true;
        var text = new LocString("orbs", "SPIREFRIENDS-BALL_ORB.smartDescription");
        text.Add("Charge", orb.Charge); text.Add("Damage", 2m * orb.Charge); text.Add("Scaling", orb.Charge);
        text.Add("Growth", orb.Growth);
        __result = [new HoverTip(orb, text)];
        return false;
    }
}

[HarmonyPatch(typeof(NOrb), nameof(NOrb.UpdateVisuals))]
internal static class BallOrbDisplay
{
    private sealed record Layout(int Separation, int TopOutline, int BottomOutline);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<NOrb, Layout> Layouts = new();

    private static void Postfix(NOrb __instance)
    {
        if (!__instance.IsNodeReady()) return;
        var container = __instance.GetNode<VBoxContainer>("%LabelContainer");
        var top = __instance.GetNode<Label>("%PassiveAmount");
        var bottom = __instance.GetNode<Label>("%EvokeAmount");
        if (__instance.Model is not BallOrb orb)
        {
            // Orb slots are reused: restore the layout when this slot changes type.
            if (Layouts.TryGetValue(__instance, out var original))
            {
                container.AddThemeConstantOverride("separation", original.Separation);
                top.AddThemeConstantOverride("outline_size", original.TopOutline);
                bottom.AddThemeConstantOverride("outline_size", original.BottomOutline);
                Layouts.Remove(__instance);
            }
            return;
        }
        Layouts.GetValue(__instance, _ => new Layout(container.GetThemeConstant("separation"),
            top.GetThemeConstant("outline_size"), bottom.GetThemeConstant("outline_size")));
        // Native labels overlap by 12 px and have 12 px outlines. Give both
        // numbers their own row and reduce the outlines so their edges stay apart.
        container.AddThemeConstantOverride("separation", 6);
        top.AddThemeConstantOverride("outline_size", 4);
        bottom.AddThemeConstantOverride("outline_size", 4);
        top.Visible = bottom.Visible = true;
        top.Text = $"{orb.Charge:0}";
        bottom.Text = $"{orb.Growth:0}";
    }
}