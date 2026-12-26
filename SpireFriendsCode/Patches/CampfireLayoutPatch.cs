using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace SpireFriends.SpireFriendsCode.Patches;

// Keep buttons as direct children: the native room uses them for selection,
// multiplayer hover indicators, targeting, animations, and controller focus.
[HarmonyPatch(typeof(NRestSiteRoom), "UpdateRestSiteOptions")]
internal static class CampfireLayoutPatch
{
    // Replace the empty layout BEFORE native button creation. Detaching a live
    // NRestSiteButton invokes _ExitTree and permanently cancels its input setup.
    private static void Prefix(NRestSiteRoom __instance, ref Control ____choicesContainer)
    {
        if (!__instance.IsInsideTree() || __instance.Options.Count <= 5 ||
            ____choicesContainer is not HBoxContainer container) return;
        var parent = container.GetParent();
        int index = container.GetIndex();
        var replacement = new Control { Name = container.Name, MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = container.Visible, Modulate = container.Modulate };
        var owner = container.Owner;
        bool unique = container.UniqueNameInOwner;
        container.UniqueNameInOwner = false;
        parent.RemoveChild(container);
        parent.AddChild(replacement);
        replacement.Owner = owner;
        replacement.UniqueNameInOwner = unique;
        parent.MoveChild(replacement, index);
        // Old options are discarded; UpdateRestSiteOptions creates fresh buttons.
        container.QueueFree();
        ____choicesContainer = replacement;
    }

    private static void Postfix(NRestSiteRoom __instance, Control ____choicesContainer,
        ref float ____originalDescriptionYPos)
    {
        if (!__instance.IsInsideTree() || ____choicesContainer is HBoxContainer) return;
        var container = ____choicesContainer;
        var buttons = container.GetChildren().OfType<NRestSiteButton>()
            .Where(b => !b.IsQueuedForDeletion()).ToArray();
        float width = __instance.Size.X;
        float top = __instance.Size.Y * 0.5f - 285f;
        int columns = Math.Min(5, Math.Max(1, (int)((width - 240f) / 280f)));
        int rows = (buttons.Length + columns - 1) / columns;
        float scale = Math.Min(1f, 350f / Math.Max(1, rows * 220f));
        float stepX = 280f * scale;
        float stepY = 220f * scale;
        container.Position = new Vector2(width * 0.5f, top);
        for (int i = 0; i < buttons.Length; i++)
        {
            int row = i / columns, col = i % columns;
            int count = Math.Min(columns, buttons.Length - row * columns);
            var button = buttons[i];
            button.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
            button.Size = new Vector2(250f, 164f);
            button.PivotOffset = Vector2.Zero;
            button.Scale = Vector2.One * scale;
            button.Position = new Vector2((col - (count - 1) * 0.5f) * stepX - 125f * scale, row * stepY);
            button.FocusNeighborLeft = buttons[row * columns + (col + count - 1) % count].GetPath();
            button.FocusNeighborRight = buttons[row * columns + (col + 1) % count].GetPath();
            int upRow = (row + rows - 1) % rows, downRow = (row + 1) % rows;
            int IndexInRow(int r) => r * columns + Math.Min(col, Math.Min(columns, buttons.Length - r * columns) - 1);
            button.FocusNeighborTop = buttons[IndexInRow(upRow)].GetPath();
            button.FocusNeighborBottom = buttons[IndexInRow(downRow)].GetPath();
        }
        ____originalDescriptionYPos = Math.Max(__instance.Size.Y * 0.5f - 27f, top + rows * stepY + 25f);
        var description = __instance.GetNode<Control>("%Description");
        description.Position = new Vector2(description.Position.X, ____originalDescriptionYPos);
    }
}