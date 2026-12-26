using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;

namespace SpireFriends.SpireFriendsCode.RestSite;

// A scrollable picker, rather than the native fixed-width reward row: teammates
// can have dozens of relics. The option synchronizes the confirmed model ID.
public sealed partial class ReplicateRelicSelection : Control, IOverlayScreen
{
    private readonly IReadOnlyList<RelicModel> _relics;
    private readonly TaskCompletionSource<int> _completion = new();
    private readonly List<TextureButton> _buttons = [];
    private NBackButton _back = null!;
    private bool _finished;
    public Task<int> Selection => _completion.Task;
    public NetScreenType ScreenType => NetScreenType.Rewards;
    public bool UseSharedBackstop => true;
    public Control? DefaultFocusedControl => _buttons.FirstOrDefault();
    public ReplicateRelicSelection(IReadOnlyList<RelicModel> relics) => _relics = relics;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var body = new VBoxContainer();
        AddChild(body);
        body.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        body.OffsetLeft = 300; body.OffsetRight = -180; body.OffsetTop = 180; body.OffsetBottom = -180;
        body.AddThemeConstantOverride("separation", 28);
        var title = LabelFor(new LocString("rest_site_ui", "OPTION_" + ReplicateRestSiteOption.Id + ".selection_prompt").GetFormattedText(), 34);
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(title);
        var scroll = new ScrollContainer {
            ClipContents = true, FollowFocus = true, SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto
        };
        body.AddChild(scroll);
        var grid = new GridContainer { Columns = 1, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 18);
        grid.AddThemeConstantOverride("v_separation", 24);
        scroll.AddChild(grid);
        void FitColumns() => grid.Columns = Math.Clamp((int)((scroll.Size.X - 20 + 18) / 162), 1, 6);
        scroll.Resized += FitColumns;
        FitColumns();
        for (int i = 0; i < _relics.Count; i++)
        {
            int index = i;
            var relic = _relics[i];
            var cell = new VBoxContainer { CustomMinimumSize = new Vector2(144, 150), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            grid.AddChild(cell);
            var button = new TextureButton {
                TextureNormal = relic.BigIcon, IgnoreTextureSize = true,
                StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(112, 112), MouseDefaultCursorShape = CursorShape.Arrow
            };
            cell.AddChild(button);
            _buttons.Add(button);
            var label = LabelFor(relic.Title.GetFormattedText(), 20);
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.CustomMinimumSize = new Vector2(144, 52);
            label.MaxLinesVisible = 2;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            cell.AddChild(label);
            void Tip() => NHoverTipSet.CreateAndShow(button, relic.HoverTips,
                button.GlobalPosition.X < GetViewportRect().Size.X / 2 ? HoverTipAlignment.Right : HoverTipAlignment.Left);
            button.MouseEntered += Tip;
            button.MouseExited += () => NHoverTipSet.Remove(button);
            button.FocusEntered += Tip;
            button.FocusExited += () => NHoverTipSet.Remove(button);
            button.Pressed += () => Complete(index);
        }
        _back = ResourceLoader.Load<PackedScene>("res://scenes/ui/back_button.tscn").Instantiate<NBackButton>();
        AddChild(_back);
        _back.Connect("Released", Callable.From<Control>(_ => Complete(-1)));
        _back.Enable();
    }
    private void Complete(int index)
    {
        if (_finished) return;
        _finished = true;
        _back.Disable();
        foreach (var button in _buttons) { button.Disabled = true; NHoverTipSet.Remove(button); }
        NOverlayStack.Instance!.Remove(this);
        _completion.TrySetResult(index);
    }
    public override void _ExitTree()
    {
        foreach (var button in _buttons) NHoverTipSet.Remove(button);
        if (!_finished) _completion.TrySetResult(-1);
    }
    public void AfterOverlayOpened() => Show();
    public void AfterOverlayClosed() => QueueFree();
    public void AfterOverlayShown() { Show(); if (GodotObject.IsInstanceValid(_back)) _back.Enable(); }
    public void AfterOverlayHidden() { Hide(); if (GodotObject.IsInstanceValid(_back)) _back.Disable(); }
    private static Label LabelFor(string text, int size)
    {
        var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", new Color(1f, 0.88f, 0.55f));
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 3);
        return label;
    }
}
