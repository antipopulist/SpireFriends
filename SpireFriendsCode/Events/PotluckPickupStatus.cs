using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.Events;

// Lives with the chest UI, below its heading. It never intercepts input and
// remains behind card selection overlays while pickup effects are resolving.
public partial class PotluckPickupStatus : Label
{
    private RelicPotluck _event = null!;
    private string _prefix = "";
    public void Initialize(RelicPotluck model) => _event = model;
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        HorizontalAlignment = HorizontalAlignment.Center;
        AutowrapMode = TextServer.AutowrapMode.WordSmart;
        SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        OffsetLeft = 300;
        OffsetRight = -180;
        OffsetTop = 350;
        OffsetBottom = 440;
        AddThemeFontSizeOverride("font_size", 24);
        AddThemeColorOverride("font_color", new Color(0.9f, 0.84f, 0.65f));
        AddThemeColorOverride("font_outline_color", Colors.Black);
        AddThemeConstantOverride("outline_size", 3);
        _prefix = new LocString("events", "SPIREFRIENDS-RELIC_POTLUCK.ui.PICKUP_WAITING").GetFormattedText();
        Hide();
    }
    public override void _Process(double delta)
    {
        var players = _event.PendingPickupPlayers.ToArray();
        Visible = players.Length > 0;
        if (!Visible) return;
        Text = _prefix + " " + string.Join(", ", players.Select(p =>
            PlatformUtil.GetPlayerName(RunManager.Instance.NetService.Platform, p.NetId)));
    }
}
