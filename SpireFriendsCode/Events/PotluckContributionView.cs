using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.Events;

public partial class PotluckContributionView : Control
{
    private RelicPotluck _event = null!;
    private Label _waiting = null!;
    private Label _selection = null!;
    private readonly List<(TextureButton Button, bool Paid)> _buttons = [];

    private string _status = "";
    private static string Text(string key) =>
        new LocString("events", "SPIREFRIENDS-RELIC_POTLUCK.ui." + key).GetFormattedText();

    public void Initialize(RelicPotluck model) => _event = model;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        var shade = new ColorRect { Color = new Color(0.035f, 0.055f, 0.06f, 0.98f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var body = new VBoxContainer();
        AddChild(body);
        body.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        body.OffsetLeft = 300; body.OffsetRight = -180; body.OffsetTop = 170; body.OffsetBottom = -130;
        body.AddThemeConstantOverride("separation", 16);
        body.AddChild(MakeLabel(Text("TITLE"), 42, new Color(1f, 0.84f, 0.4f)));
        body.AddChild(MakeLabel(Text("CHOOSE"), 26, Colors.White));

        var groups = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        groups.AddThemeConstantOverride("separation", 40);
        body.AddChild(groups);
        AddGroup(groups, false);
        AddGroup(groups, true);
        _selection = MakeLabel("", 24, new Color(0.65f, 0.95f, 0.65f));
        _selection.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(_selection);
        _waiting = MakeLabel("", 23, new Color(0.9f, 0.84f, 0.65f));
        _waiting.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _waiting.CustomMinimumSize = new Vector2(0, 66);
        body.AddChild(_waiting);


    }

    private void AddGroup(HBoxContainer parent, bool paid)
    {
        var panel = new PanelContainer { ClipContents = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var style = new StyleBoxFlat {
            BgColor = new Color(0.09f, 0.13f, 0.14f, 0.94f),
            BorderColor = paid ? new Color(0.65f, 0.33f, 0.3f) : new Color(0.32f, 0.48f, 0.47f),
            BorderWidthBottom = 2, BorderWidthTop = 2, BorderWidthLeft = 2, BorderWidthRight = 2,
            CornerRadiusTopLeft = 14, CornerRadiusTopRight = 14, CornerRadiusBottomLeft = 14, CornerRadiusBottomRight = 14,
            ContentMarginLeft = 18, ContentMarginRight = 18, ContentMarginTop = 14, ContentMarginBottom = 12
        };
        panel.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(panel);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        panel.AddChild(column);
        var heading = MakeLabel(Text(paid ? "PAID" : "FREE"), 28, paid ? new Color(1f, 0.6f, 0.55f) : new Color(0.7f, 0.95f, 0.8f));
        heading.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(heading);
        var subtitle = MakeLabel(Text(paid ? "PAID_HELP" : "FREE_HELP"), 19, new Color(0.8f, 0.82f, 0.82f));
        subtitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        subtitle.CustomMinimumSize = new Vector2(0, 52);
        column.AddChild(subtitle);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true, FollowFocus = true, HorizontalScrollMode = ScrollContainer.ScrollMode.Auto, VerticalScrollMode = ScrollContainer.ScrollMode.Auto };
        column.AddChild(scroll);
        var grid = new GridContainer { Columns = 1, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 18);
        scroll.AddChild(grid);
        // Adapt to the actual panel width; reserve room for its vertical scrollbar.
        // Scroll containers constrain the grid's height, keeping all rows inside the panel.
        void FitColumns() => grid.Columns = Math.Clamp((int)((scroll.Size.X - 20 + 10) / 134), 1, 4);
        scroll.Resized += FitColumns;
        FitColumns();
        int count = 0;
        for (int i = 0; i < _event.OfferedRelics.Length; i++)
        {
            var relic = _event.OfferedRelics[i];
            if (RelicPotluck.CostsHp(relic) != paid) continue;
            count++;
            int index = i;
            var cell = new VBoxContainer { CustomMinimumSize = new Vector2(124, 145), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            grid.AddChild(cell);
            var button = new TextureButton {
                TextureNormal = relic.BigIcon, IgnoreTextureSize = true,
                StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(100, 100),
                MouseDefaultCursorShape = CursorShape.Arrow,
                Disabled = paid && _event.Owner!.Creature.CurrentHp <= 14
            };
            cell.AddChild(button);
            _buttons.Add((button, paid));
            button.Modulate = button.Disabled ? new Color(0.4f, 0.4f, 0.4f) : Colors.White;
            var label = MakeLabel(relic.Title.GetFormattedText(), 18, Colors.White);
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.CustomMinimumSize = new Vector2(110, 45);
            label.MaxLinesVisible = 2;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            cell.AddChild(label);
            button.MouseEntered += () => NHoverTipSet.CreateAndShow(button, relic.HoverTips, button.GlobalPosition.X < GetViewportRect().Size.X / 2 ? HoverTipAlignment.Right : HoverTipAlignment.Left);
            button.MouseExited += () => NHoverTipSet.Remove(button);
            button.FocusEntered += () => {
                NHoverTipSet.CreateAndShow(button, relic.HoverTips, button.GlobalPosition.X < GetViewportRect().Size.X / 2 ? HoverTipAlignment.Right : HoverTipAlignment.Left);
            };
            button.FocusExited += () => NHoverTipSet.Remove(button);
            button.Draw += () => {
                if (_event.Selection?.Id == relic.Id)
                    button.DrawRect(new Rect2(Vector2.One * 3, button.Size - Vector2.One * 6),
                        new Color(1f, 0.84f, 0.3f), false, 3);
            };
            button.Pressed += () => {
                if (_event.Locked) return;


                NHoverTipSet.Remove(button);
                _event.ChooseContribution(index);
            };
        }
        if (count == 0) grid.AddChild(MakeLabel(Text("EMPTY"), 22, new Color(0.65f, 0.65f, 0.65f)));
    }

    public override void _Process(double delta)
    {
        foreach (var (button, paid) in _buttons)
        {
            button.Disabled = _event.Locked || (paid && _event.Owner!.Creature.CurrentHp <= 14);
            button.QueueRedraw();
        }
        _selection.Text = _event.Selection == null ? "" : Text("SELECTED") + " " + _event.Selection.Title.GetFormattedText();
        var pending = RelicPotluck.ActiveContributions.Where(e => !e.Committed)
            .Select(e => PlatformUtil.GetPlayerName(RunManager.Instance.NetService.Platform, e.Owner!.NetId));
        var status = Text("WAITING") + " " + string.Join(", ", pending);
        if (_status != status) { _status = status; _waiting.Text = status; }
    }

    public override void _ExitTree()
    {
        foreach (var (button, _) in _buttons) NHoverTipSet.Remove(button);
    }

    private static Label MakeLabel(string text, int size, Color color)
    {
        var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 3);
        return label;
    }

}
