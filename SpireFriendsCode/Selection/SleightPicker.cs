using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Cards;

namespace SpireFriends.SpireFriendsCode.Selection;

public sealed partial class SleightPicker : Control, IOverlayScreen
{
    private readonly TaskCompletionSource<int> _result = new();
    private readonly BuffTheft _theft;
    private readonly PowerModel[] _powers;
    private readonly Player[] _allies;
    private readonly List<Button> _choices = [];
    private bool _closed;
    public NetScreenType ScreenType => NetScreenType.Rewards;
    public bool UseSharedBackstop => true;
    public Control? DefaultFocusedControl => _choices.FirstOrDefault();

    private SleightPicker(BuffTheft theft, PowerModel[] powers, Player[] allies)
    {
        _theft = theft;
        _powers = powers;
        _allies = allies;
    }

    internal static async Task<int> Choose(PlayerChoiceContext context, BuffTheft theft,
        PowerModel[] powers, Player[] allies)
    {
        if (powers.Length == 1 && allies.Length == 1) return 0;
        var player = theft.Owner;
        var run = RunManager.Instance;
        var sync = run.PlayerChoiceSynchronizer;
        uint id = sync.ReserveChoiceId(player);
        await context.SignalPlayerChoiceBegun(player, PlayerChoiceOptions.None);
        try
        {
            if (!LocalContext.IsMe(player) || run.NetService.Type == NetGameType.Replay)
                return (await sync.WaitForRemoteChoice(player, id)).AsIndexOrNull() ?? -1;

            int index = -1;
            try
            {
                var picker = new SleightPicker(theft, powers, allies);
                NOverlayStack.Instance!.Push(picker);
                index = await picker._result.Task;
            }
            finally
            {
                sync.SyncLocalChoice(player, id, PlayerChoiceResult.FromIndex(index < 0 ? null : index));
            }
            return index;
        }
        finally { await context.SignalPlayerChoiceEnded(); }
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var body = new VBoxContainer();
        center.AddChild(body);
        body.AddThemeConstantOverride("separation", 15);
        var title = new Label { Text = (_theft.ForSelf ? new LocString("potions", "SPIREFRIENDS-THE_CLAW.title")
            : new LocString("cards", "SPIREFRIENDS-SLEIGHT_OF_HAND.title")).GetFormattedText(),
            HorizontalAlignment = HorizontalAlignment.Center, Modulate = new Color("ffdb75") };
        title.AddThemeFontSizeOverride("font_size", 34);
        body.AddChild(title);
        var headers = new Control { CustomMinimumSize = new Vector2(0, 32) };
        body.AddChild(headers);
        AddColumns(headers, new LocString("cards", "SPIREFRIENDS-SLEIGHT_OF_HAND.enemy").GetFormattedText(),
            _theft.ForSelf ? new LocString("potions", "SPIREFRIENDS-THE_CLAW.user").GetFormattedText() : new LocString("cards", "SPIREFRIENDS-SLEIGHT_OF_HAND.ally").GetFormattedText(), true);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(820, Math.Min(540, _powers.Length * 95)),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        body.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(list);
        for (int i = 0; i < _powers.Length; i++)
        {
            int index = i;
            var power = _powers[i];
            bool fallback = BuffTheft.Rule(power) == BuffTheft.Gift.Thorns;
            var gift = fallback ? ModelDb.Power<ThornsPower>() : power;
            string from = power.Title.GetFormattedText();
            string to = gift.Title.GetFormattedText();
            string target = power.Target?.Player is { } player ? " (" + NameOf(player) + ")" : "";
            var (taken, granted) = _theft.PreviewTransfer(power);
            string beforeAfter = $"{from}{target}  {power.Amount} → {power.Amount - taken}";
            bool trait = !fallback && (BuffTheft.Rule(power) == BuffTheft.Gift.Cap ||
                power.StackType == MegaCrit.Sts2.Core.Entities.Powers.PowerStackType.Single);
            string reward = trait ? $"{to}  {granted}" : $"{to}  +{granted}";
            var button = MakeButton("");
            button.AccessibilityName = $"{beforeAfter}, {reward}";
            AddColumns(button, beforeAfter, reward, false);
            button.Icon = power.Icon;
            button.ExpandIcon = true;
            button.AddThemeConstantOverride("icon_max_width", 56);
            button.ToggleMode = true;
            button.Toggled += selected => button.SelfModulate = selected ? new Color("ffdb75") : Colors.White;
            button.ButtonPressed = _powers.Length == 1;
            var group = _choices.FirstOrDefault()?.ButtonGroup ?? new ButtonGroup();
            button.ButtonGroup = group;
            _choices.Add(button);
            list.AddChild(button);
            button.Pressed += () => { if (_allies.Length == 1) Finish(index); };
        }
        if (_allies.Length > 1)
        {
            var prompt = new Label { Text = new LocString("relics", "SPIREFRIENDS-SQUARE_WATERMELON.teammate_prompt").GetFormattedText(),
                HorizontalAlignment = HorizontalAlignment.Center };
            prompt.AddThemeFontSizeOverride("font_size", 24);
            body.AddChild(prompt);
            var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            body.AddChild(row);
            for (int i = 0; i < _allies.Length; i++)
            {
                int ally = i;
                var button = MakeButton(NameOf(_allies[i]));
                button.CustomMinimumSize = new Vector2(260, 72);
                button.ClipText = true;
                button.Disabled = _powers.Length > 1;
                row.AddChild(button);
                foreach (var choice in _choices) choice.Pressed += () => button.Disabled = false;
                button.Pressed += () =>
                {
                    int power = _powers.Length == 1 ? 0 : _choices.FindIndex(b => b.ButtonPressed);
                    if (power >= 0) Finish(power * _allies.Length + ally);
                };
            }
        }
    }

    private static void AddColumns(Control row, string enemy, string ally, bool header)
    {
        for (int i = 0; i < 2; i++)
        {
            var label = new Label
            {
                Text = i == 0 ? enemy : ally,
                MouseFilter = MouseFilterEnum.Ignore,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                AnchorLeft = i * .5f, AnchorRight = (i + 1) * .5f, AnchorBottom = 1,
                OffsetLeft = i == 0 ? 62 : 4, OffsetRight = -4,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Modulate = new Color(header ? "ffdb75" : i == 0 ? "ffffff" : "a6efa2")
            };
            label.AddThemeFontSizeOverride("font_size", header ? 21 : 23);
            row.AddChild(label);
        }
    }

    private static string NameOf(Player p) => PlatformUtil.GetPlayerName(RunManager.Instance.NetService.Platform, p.NetId);
    private static Button MakeButton(string text)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(0, 85), MouseDefaultCursorShape = CursorShape.Arrow };
        button.AddThemeFontSizeOverride("font_size", 23);
        button.AddThemeColorOverride("font_pressed_color", new Color("ffdb75"));
        return button;
    }

    private void Finish(int index)
    {
        if (_closed) return;
        _closed = true;
        NOverlayStack.Instance!.Remove(this);
        _result.TrySetResult(index);
    }

    public override void _ExitTree() { if (!_closed) _result.TrySetResult(-1); }
    public void AfterOverlayOpened() => Show();
    public void AfterOverlayClosed() => QueueFree();
    public void AfterOverlayShown() => Show();
    public void AfterOverlayHidden() => Hide();
}
