using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;

namespace SpireFriends.SpireFriendsCode.Cards;

internal partial class ShieldWallEffect : Node2D
{
    private const string Root = "res://SpireFriends/effects/shield_wall/";
    private const float Beat = .16f, Impact = .11f, Lock = Impact + 3 * Beat;
    private readonly Sprite2D[] _shields = new Sprite2D[3];
    private AudioStreamPlayer? _sound;
    private float _age;
    private int _cue;

    internal static void Play()
    {
        if (TestMode.IsOn || NCombatRoom.Instance?.CombatVfxContainer is not { } layer) return;
        var effect = new ShieldWallEffect { ZIndex = 50, Name = "SpireFriendsShieldWall" };
        layer.AddChild(effect);
        var settings = SaveManager.Instance.SettingsSave;
        effect.Start(Mathf.Clamp(settings.VolumeMaster * settings.VolumeSfx, 0f, 1f));
    }

    internal void Start(float volume)
    {
        Transform = GetParent<CanvasItem>().GetGlobalTransformWithCanvas().AffineInverse();
        var texture = GD.Load<Texture2D>("res://images/ui/combat/block.png");
        for (int i = 0; i < 3; i++)
        {
            _shields[i] = new Sprite2D { Texture = texture };
            AddChild(_shields[i]);
        }
        if (volume > 0)
        {
            _sound = new AudioStreamPlayer {
                Stream = GD.Load<AudioStreamMP3>(Root + "shield.mp3"),
                VolumeDb = ModAudio.AncientVolumeDb(volume)
            };
            AddChild(_sound);
        }
        Animate();
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_shields[0] == null) return;
        while (_cue < 4 && _age >= Impact + _cue * Beat)
        {
            if (!TestMode.IsOn)
            {
                if (_cue < 3) SfxCmd.Play("event:/sfx/block_hit", ModAudio.AncientBoost);
                else _sound?.Play();
            }
            _cue++;
        }
        if (_age >= 2.15f)
        {
            Visible = false;
            if (_sound?.Playing != true) QueueFree();
            return;
        }
        Animate();
    }

    private void Animate()
    {
        var size = GetViewportRect().Size;
        float unit = Mathf.Min(size.Y, size.X * .85f);
        float snap = Mathf.SmoothStep(Lock-.10f, Lock, _age);
        float pulse = Mathf.Max(0, 1-Mathf.Abs(_age-Lock)*5);
        Modulate = new Color(1,1,1,1-Mathf.SmoothStep(1.43f,2.15f,_age));
        for (int i = 0; i < 3; i++)
        {
            var sprite = _shields[i];
            float side = i == 0 ? -1 : i == 1 ? 1 : 0;
            float t = _age - i * Beat;
            float travel = 1-Mathf.SmoothStep(0, Impact, t);
            float hit = Mathf.Max(0, 1-Mathf.Abs(t-Impact)*11);
            sprite.Position = size/2 + unit * new Vector2(side*(.186f-.05f*snap+travel*.34f),
                i == 2 ? -.03f - .28f*travel : .018f);
            sprite.Rotation = side*(.16f + travel*.38f - snap*.08f);
            sprite.Scale = Vector2.One * (unit/sprite.Texture.GetHeight()) * (i == 2 ? .285f : .235f) * (1+.12f*hit+.075f*pulse);
            float shine = 1+.65f*hit+.55f*pulse;
            sprite.Modulate = new Color(shine,shine,shine,1-travel);
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        var size = GetViewportRect().Size;
        float h = size.Y/20, w = h*2.25f;
        float progress = Mathf.SmoothStep(0,Lock,_age);
        float pulse = Mathf.Max(0,1-Mathf.Abs(_age-Lock)*4);
        // Staggered masonry. The inner courses fade into the combat scene.
        for (int row=0; row<20; row++)
        for (int col=0; col<=Mathf.CeilToInt(size.X/w); col++)
        {
            float x = (col - .5f*(row%2))*w;
            float depth = Mathf.Min(Mathf.Min(row,19-row), Mathf.Min(x,size.X-x-w)/h);
            float noise = ((row*47 + col*73 + row*col*13)%101)/101f;
            float a = (1-Mathf.SmoothStep(0,3.3f*progress+.3f,depth+.62f*noise))*Mathf.SmoothStep(0,.15f,_age);
            if (a <= 0) continue;
            var rect = new Rect2(x,row*h,w,h);
            DrawRect(rect, new Color(.045f,.008f,.014f,.92f*a));
            var face = rect.Grow(-h*.055f);
            DrawRect(face,new Color(.27f+.44f*noise+.28f*pulse,.018f,.045f,.93f*a));
            DrawRect(new Rect2(face.Position,w-h*.11f,h*.08f),new Color(1,.16f+.34f*pulse,.065f,a*.84f));
            DrawRect(new Rect2(face.Position.X,face.End.Y-.15f*h,face.Size.X,.15f*h),new Color(.08f,0,.01f,a*.75f));
        }
    }
}
