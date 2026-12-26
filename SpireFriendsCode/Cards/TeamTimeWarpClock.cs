using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;

namespace SpireFriends.SpireFriendsCode.Cards;

// Presentation only. All clients play the cue locally without blocking combat.
internal partial class TeamTimeWarpClock : Node2D
{
    private const string Root = "res://SpireFriends/effects/time_warp/";
    private const float Duration = 2f;
    private float _age;
    private Sprite2D? _dial;
    private Node2D? _flash;

    internal static void Play()
    {
        if (TestMode.IsOn || NCombatRoom.Instance?.CombatVfxContainer is not { } layer) return;
        var clock = new TeamTimeWarpClock { ZIndex = 50, Name = "SpireFriendsTeamTimeWarp" };
        layer.AddChild(clock);
        var settings = SaveManager.Instance.SettingsSave;
        clock.Start(Mathf.Clamp(settings.VolumeMaster * settings.VolumeSfx, 0f, 1f));
    }

    internal void Start(float volume)
    {
        // Draw in viewport coordinates, independent of the room's camera zoom.
        Transform = GetParent<CanvasItem>().GetGlobalTransformWithCanvas().AffineInverse();
        var size = GetViewportRect().Size;
        _flash = new Node2D { Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add } };
        AddChild(_flash);
        var gold = new Color(1f,.72f,.09f,.64f);
        var gradient = new Gradient { Colors = [gold, new Color(gold,.15f), new Color(gold,0f)],
            Offsets = [0f,.42f,1f] };
        var glow = new GradientTexture2D { Gradient = gradient, Width = 256, Height = 1,
            FillFrom = Vector2.Zero, FillTo = Vector2.Right };
        for (int i=0; i<4; i++)
        {
            float length = i%2==0 ? size.Y : size.X;
            var edge = new Sprite2D { Texture = glow, Rotation = i * Mathf.Pi / 2,
                Position = size/2 - Vector2.Right.Rotated(i * Mathf.Pi / 2) * (i%2==0 ? size.X : size.Y)/2,
                Offset = new Vector2(128,0), Scale = new Vector2(size.Y*.18f/256,length),
                UseParentMaterial = true };
            _flash.AddChild(edge);
        }
        _dial = new Sprite2D { Texture = GD.Load<Texture2D>(Root+"time.png"),
            Scale = Vector2.One * (3f*size.Y/1080f), Offset = new Vector2(1,.5f) };
        AddChild(_dial);
        Animate(size);
        if (volume <= 0) return;
        var sound = new AudioStreamPlayer
        {
            Stream = GD.Load<AudioStreamOggVorbis>(Root+"STS_SFX_TimeWarp_v2.ogg"),
            VolumeDb = ModAudio.AncientVolumeDb(volume),
            PitchScale = (float)GD.RandRange(.95,1.05)
        };
        AddChild(sound);
        if (!TestMode.IsOn) sound.Play();
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age >= Duration) { QueueFree(); return; }
        if (_dial != null) Animate(GetViewportRect().Size);
    }

    internal static (float Height,float Rotation,float Alpha,float Flash) Frame(float elapsed)
    {
        float t = Mathf.Clamp(elapsed,0,1);
        float back = 1-t;
        float height = .7f * (1-back*back*(3*back-2));
        float flash = t < .1f ? Fade(t*10) : 1-t*t;
        return (height, elapsed * Mathf.Tau, Fade(Mathf.Clamp(Duration-elapsed,0,1)), flash);
    }

    private static float Fade(float t) => t*t*t*(t*(6*t-15)+10);

    private void Animate(Vector2 size)
    {
        var frame = Frame(_age);
        _dial!.Position = new Vector2(size.X*.5f, size.Y*(1-frame.Height));
        _dial.Rotation = frame.Rotation;
        _dial.Modulate = new Color(1,1,1,frame.Alpha);
        _flash!.Modulate = new Color(1,1,1,frame.Flash);
    }
}
