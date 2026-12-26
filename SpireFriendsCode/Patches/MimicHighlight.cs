using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;

namespace SpireFriends.SpireFriendsCode.Patches;

[HarmonyPatch]
internal static class MimicHighlight
{
    // Card nodes are pooled. Track the actual copy without keeping it alive.
    private static readonly ConditionalWeakTable<CardModel, object> Copies = new();
    internal static void Mark(CardModel card) => Copies.Add(card, new object());

    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(NHandCardHolder), "UpdateCard");
        yield return AccessTools.Method(typeof(NHandCardHolder), "Flash");
    }

    internal static Color Resolve(CardModel card, Color current) =>
        current == NCardHighlight.playableColor && Copies.TryGetValue(card, out _) ? Colors.White : current;

    private static void Postfix(NHandCardHolder __instance)
    {
        if (__instance.CardNode is not { Model: { } card, CardHighlight: { } glow }) return;
        var current = glow.Modulate;
        var color = Resolve(card, current);
        if (color != current) glow.Modulate = color;
    }
}
