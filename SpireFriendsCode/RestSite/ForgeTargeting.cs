using MegaCrit.Sts2.Core.Multiplayer.Game;
using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.RestSite;

public sealed partial class ForgeRestSiteOption
{
    // Mirrors Mend's synchronized player choice, targeting both campfire
    // characters and the multiplayer portraits, with native controller support.
    private async Task<Player?> ChooseForgeTeammate()
    {
        var synchronizer = RunManager.Instance.PlayerChoiceSynchronizer;
        uint choiceId = synchronizer.ReserveChoiceId(Owner);
        if (!LocalContext.IsMe(Owner) || RunManager.Instance.NetService.Type == NetGameType.Replay)
        {
            var id = (await synchronizer.WaitForRemoteChoice(Owner, choiceId)).AsPlayerId();
            return id.HasValue ? Owner.RunState.GetPlayer(id.Value) : null;
        }

        // Only the selecting peer decides whether there are any valid arrow targets.
        if (!Owner.RunState.Players.Any(CanForgeFor))
        {
            synchronizer.SyncLocalChoice(Owner, choiceId, PlayerChoiceResult.FromPlayerId(null));
            return null;
        }
        var room = NRestSiteRoom.Instance!;
        var manager = NTargetManager.Instance!;
        bool controller = NControllerManager.Instance!.IsUsingDirectionalNavigation;
        var characters = room.Characters.Where(c => CanForgeFor(c.Player)).ToList();
        room.AnimateDescriptionDown();
        try
        {
            var button = room.GetButtonForOption(this)!;
            manager.StartTargeting(TargetType.AnyPlayer, button.GlobalPosition + button.Size / 2f,
                controller ? TargetMode.Controller : TargetMode.ClickMouseToTarget,
                () => NOverlayStack.Instance!.ScreenCount > 0 || NCapstoneContainer.Instance!.InUse,
                node => CanForgeFor(NodeToForgePlayer(node)));
            if (controller)
            {
                for (int i = 0; i < characters.Count; i++)
                {
                    var hitbox = characters[i].Hitbox;
                    hitbox.SetFocusMode(Control.FocusModeEnum.All);
                    hitbox.FocusNeighborTop = hitbox.FocusNeighborBottom = hitbox.GetPath();
                    hitbox.FocusNeighborLeft = characters[(i + characters.Count - 1) % characters.Count].Hitbox.GetPath();
                    hitbox.FocusNeighborRight = characters[(i + 1) % characters.Count].Hitbox.GetPath();
                }
                characters.FirstOrDefault()?.Hitbox.TryGrabFocus();
            }
            var target = NodeToForgePlayer(await manager.SelectionFinished());
            if (!CanForgeFor(target)) target = null;
            synchronizer.SyncLocalChoice(Owner, choiceId, PlayerChoiceResult.FromPlayerId(target?.NetId));
            return target;
        }
        finally
        {
            if (controller)
                foreach (var character in characters) character.Hitbox.SetFocusMode(Control.FocusModeEnum.None);
            room.AnimateDescriptionUp();
            room.GetButtonForOption(this)?.RefreshTextState();
        }
    }

private static Player? NodeToForgePlayer(Node? node) => node switch
    {
        NRestSiteCharacter character => character.Player,
        NMultiplayerPlayerState portrait => portrait.Player,
        _ => null
    };
}
