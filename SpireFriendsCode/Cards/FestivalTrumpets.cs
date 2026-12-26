using Godot;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;

namespace SpireFriends.SpireFriendsCode.Cards;

internal partial class FestivalTrumpets : Node2D
{
    private readonly Sprite2D[] _horns = new Sprite2D[6];
    private float _time;

    internal static void Play()
    {
        if (TestMode.IsOn || NCombatRoom.Instance?.CombatVfxContainer is not { } layer) return;
        var effect = new FestivalTrumpets { ZIndex = 50 };
        layer.AddChild(effect);
        var settings = SaveManager.Instance.SettingsSave;
        float volume = Mathf.Clamp(settings.VolumeMaster * settings.VolumeSfx, 0f, 1f);
        if (volume <= 0) return;

        // The final note lands at the horns' .43s accent.
        var fanfare = new AudioStreamPlayer {
            Stream = GD.Load<AudioStream>("res://SpireFriends/effects/grand_festival/fanfare.wav"),
            VolumeDb = ModAudio.VolumeDb(volume)
        };
        effect.AddChild(fanfare);
        fanfare.Play();
    }

    public override void _Ready()
    {
        Transform = GetParent<CanvasItem>().GetGlobalTransformWithCanvas().AffineInverse();
        var texture = GD.Load<Texture2D>("res://SpireFriends/effects/grand_festival/trumpet.png");
        var glow = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        for (int i=0; i<_horns.Length; i++)
        {
            _horns[i] = new Sprite2D { Texture = texture, Material = glow, FlipH = i%2==1 };
            AddChild(_horns[i]);
        }
        _Process(0);
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        if (_time >= 1.8f) { QueueFree(); return; }
        var size = GetViewportRect().Size;
        float width = Mathf.Min(.31f*size.X,.51f*size.Y);
        float enter = Mathf.SmoothStep(0,.41f,_time);
        float accent = Mathf.Max(0,1-Mathf.Abs(_time-.43f)*6);
        Modulate = new Color(1,1,1,1-Mathf.SmoothStep(1.02f,1.8f,_time));
        for (int i=0; i<_horns.Length; i++)
        {
            // Mirrored pairs fan out from the edges, with mouthpieces offscreen.
            int edge = i % 2;
            int row = i / 2 - 1;
            float side = edge == 0 ? 1 : -1;
            var horn = _horns[i];
            float reach = -.58f + .84f*enter + .035f*accent;
            horn.Position = new Vector2(edge*size.X + side*width*reach, size.Y*(.47f + .17f*row));
            horn.Rotation = side*(row*.24f - .11f*enter - .07f*accent);
            horn.Scale = Vector2.One*width/horn.Texture.GetWidth();
            horn.Modulate = new Color(1f, .94f, .83f, Mathf.SmoothStep(0,.26f,_time) * (.62f+.15f*accent));
        }
    }
}
