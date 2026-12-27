using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace SpireFriends.SpireFriendsCode.Patches;

[HarmonyPatch(typeof(NPowerContainer), nameof(NPowerContainer.SetCreature))]
internal static class TeamPowerIcons
{
    private static readonly ConditionalWeakTable<Creature, WeakReference<NPowerContainer>> Containers = new();
    private static readonly AccessTools.FieldRef<NPowerContainer, List<NPower>> Nodes =
        AccessTools.FieldRefAccess<NPowerContainer, List<NPower>>("_powerNodes");
    private static readonly System.Reflection.MethodInfo Add = AccessTools.Method(typeof(NPowerContainer), "Add");

    private static void Postfix(NPowerContainer __instance, Creature creature)
    {
        Containers.Remove(creature);
        Containers.Add(creature, new WeakReference<NPowerContainer>(__instance));
    }

    internal static NPower? FindIcon(PowerModel power)
    {
        if (!Containers.TryGetValue(power.Owner, out var weak) || !weak.TryGetTarget(out var container)
            || !GodotObject.IsInstanceValid(container)) return null;
        return Nodes(container).FirstOrDefault(n => GodotObject.IsInstanceValid(n) && n.IsVisibleInTree() && n.Model == power);
    }

    internal static void EnsureIcon(PowerModel power)
    {
        // Native containers only create icons for newly applied powers. A hidden
        // recipient who later casts their own copy needs an icon for that stack.
        if (!power.IsVisible || !Containers.TryGetValue(power.Owner, out var reference)
            || !reference.TryGetTarget(out var container) || !GodotObject.IsInstanceValid(container)
            || !container.IsInsideTree() || Nodes(container).Any(n => n.Model == power)) return;
        Add.Invoke(container, [power]);
    }
}