using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.Selection;

public sealed partial class SoulSharedTeammatePicker : Control, IOverlayScreen
{
    private readonly Player _buyer;
    private readonly IReadOnlyList<Player> _allies;
    private readonly TaskCompletionSource<int> _completion = new();
    private readonly List<Button> _buttons = [];
    private bool _finished;
    public Task<int> Selection => _completion.Task;
    public NetScreenType ScreenType => NetScreenType.Rewards;
    public bool UseSharedBackstop => true;
    public Control? DefaultFocusedControl => _buttons.FirstOrDefault(b => !b.Disabled);
    public SoulSharedTeammatePicker(Player buyer, IReadOnlyList<Player> allies) { _buyer = buyer; _allies = allies; }
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var body = new VBoxContainer { CustomMinimumSize = new Vector2(650, 0) };
        body.AddThemeConstantOverride("separation", 24);
        center.AddChild(body);
        var title = new Label { Text = new LocString("relics", "SPIREFRIENDS-SQUARE_WATERMELON.teammate_prompt").GetFormattedText(),
            HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        title.AddThemeFontSizeOverride("font_size", 32);
        body.AddChild(title);
        for (int i = 0; i < _allies.Count; i++)
        {
            int index = i;
            var ally = _allies[i];
            var button = new Button { Text = PlatformUtil.GetPlayerName(RunManager.Instance.NetService.Platform, ally.NetId),
                CustomMinimumSize = new Vector2(650, 90), MouseDefaultCursorShape = CursorShape.Arrow,
                Disabled = !ally.Deck.Cards.Any(c => SoulSharedSelection.Eligible(_buyer,c)) };
            button.AddThemeFontSizeOverride("font_size", 28);
            button.Pressed += () => Complete(index);
            _buttons.Add(button); body.AddChild(button);
        }
    }
    private void Complete(int index)
    {
        if (_finished) return;
        _finished = true;
        foreach (var button in _buttons) button.Disabled = true;
        NOverlayStack.Instance!.Remove(this);
        _completion.TrySetResult(index);
    }
    public override void _ExitTree() { if (!_finished) _completion.TrySetResult(-1); }
    public void AfterOverlayOpened() => Show();
    public void AfterOverlayClosed() => QueueFree();
    public void AfterOverlayShown() => Show();
    public void AfterOverlayHidden() => Hide();
}
