using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using SpireFriends.SpireFriendsCode.RestSite;

namespace SpireFriends.SpireFriendsCode.Patches;

// The simple grid ignores CardSelectorPrefs.Cancelable. Add the same native
// back-button scene used by deck selection, scoped only to the Fax prompt.
[HarmonyPatch(typeof(NSimpleCardSelectScreen), nameof(NSimpleCardSelectScreen._Ready))]
internal static class FaxBackButton
{
    private static readonly ConditionalWeakTable<NSimpleCardSelectScreen, NBackButton> Buttons = new();
    internal static bool IsFax(CardSelectorPrefs prefs) => prefs.Cancelable &&
        prefs.Prompt.LocTable == "rest_site_ui" &&
        prefs.Prompt.LocEntryKey == "OPTION_" + FaxRestSiteOption.Id + ".selection_prompt";

    private static void Postfix(NSimpleCardSelectScreen __instance, CardSelectorPrefs ____prefs)
    {
        if (!IsFax(____prefs) || Buttons.TryGetValue(__instance, out _)) return;
        var button = ResourceLoader.Load<PackedScene>("res://scenes/ui/back_button.tscn").Instantiate<NBackButton>();
        button.Name = "FaxBack";
        __instance.AddChild(button);
        Buttons.Add(__instance, button);
        button.Connect("Released", Callable.From<Control>(_ => Cancel(__instance)));
        button.Enable();
    }

    internal static bool CompleteCancellation(TaskCompletionSource<IEnumerable<CardModel>> completion) =>
        completion.TrySetResult(System.Array.Empty<CardModel>());

    private static void Cancel(NSimpleCardSelectScreen screen)
    {
        var completion = (TaskCompletionSource<IEnumerable<CardModel>>)AccessTools.Field(typeof(NCardGridSelectionScreen), "_completionSource").GetValue(screen)!;
        if (!CompleteCancellation(completion)) return;
        if (Buttons.TryGetValue(screen, out var button)) button.Disable();
        NOverlayStack.Instance!.Remove(screen);
    }

    internal static void SetEnabled(NSimpleCardSelectScreen screen, bool enabled)
    {
        if (!Buttons.TryGetValue(screen, out var button)) return;
        if (enabled) button.Enable(); else button.Disable();
    }
}

[HarmonyPatch(typeof(NCardGridSelectionScreen), nameof(NCardGridSelectionScreen.AfterOverlayShown))]
internal static class FaxBackShown
{
    private static void Postfix(NCardGridSelectionScreen __instance)
    {
        if (__instance is NSimpleCardSelectScreen screen) FaxBackButton.SetEnabled(screen, true);
    }
}

[HarmonyPatch(typeof(NCardGridSelectionScreen), nameof(NCardGridSelectionScreen.AfterOverlayHidden))]
internal static class FaxBackHidden
{
    private static void Postfix(NCardGridSelectionScreen __instance)
    {
        if (__instance is NSimpleCardSelectScreen screen) FaxBackButton.SetEnabled(screen, false);
    }
}
