using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Saves;

namespace SpireFriends.SpireFriendsCode.Cards;

// Each client runs this independently of the combat action queue.
internal partial class HeartAttackSound : Node2D
{
    private static readonly float[] Pitch = [.94f, 1.06f];
    private static readonly double[] Beats = [0, .76];
    // The recording's first strong transient is 60 ms in, followed by a second thump.
    private const float Impact = .06f;
    private readonly AudioStreamPlayer[] _voices = new AudioStreamPlayer[Pitch.Length];
    private int _started;
    private double _lastStart;
    private double _flashStart;
    private Creature? _source;
    private int _beat;
    private double _elapsed;
    private Texture2D _glow = null!;

    internal static void Play(Creature source)
    {
        if (TestMode.IsOn || NCombatRoom.Instance?.CombatVfxContainer is not { } layer) return;
        layer.AddChild(new HeartAttackSound { _source = source, ZIndex = 50 });
    }

    public override void _Ready()
    {
        if (GetParent() is CanvasItem parent)
            Transform = parent.GetGlobalTransformWithCanvas().AffineInverse();
        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _glow = new GradientTexture2D {
            Width=128, Height=128, Fill=GradientTexture2D.FillEnum.Radial,
            FillFrom=new Vector2(.5f,.5f), FillTo=new Vector2(1,.5f),
            Gradient=new Gradient { Offsets=[0,.22f,.55f,1], Colors=[
                Colors.White,new Color(.18f,.89f,1,.83f),new Color(.04f,.29f,1,.45f),new Color(.05f,.04f,.9f,0)] }
        };
        var stream = GD.Load<AudioStreamOggVorbis>("res://SpireFriends/effects/heart_attack/heartbeat.ogg");
        float volume = 1f;
        if (!TestMode.IsOn)
        {
            var settings = SaveManager.Instance.SettingsSave;
            volume = Mathf.Clamp(settings.VolumeMaster * settings.VolumeSfx, 0f, 1f);
        }
        // Separate voices let each beat ring out at its own pitch.
        for (int i=0; i<Pitch.Length; i++)
        {
            _voices[i] = new AudioStreamPlayer {
                Stream = stream, PitchScale = Pitch[i], VolumeDb = ModAudio.AncientVolumeDb(volume)
            };
            AddChild(_voices[i]);
        }
        _Process(0);
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        if (_started == _beat && _started < Beats.Length && _elapsed >= Beats[_started])
        {
            _lastStart = _elapsed;
            if (!TestMode.IsOn) _voices[_started].Play();
            _started++;
        }
        if (_beat < _started && _elapsed - _lastStart >= Impact / Pitch[_beat])
        {
            _flashStart = _elapsed;
            _beat++;
            if (_source != null) VfxCmd.PlayFullScreenInCombat("vfx/vfx_adrenaline", _source);
        }
        if (_beat == Beats.Length && _elapsed - _flashStart > .65 && !_voices.Any(v => v.Playing))
        {
            QueueFree();
            return;
        }
        QueueRedraw();
    }

    private void Glow(Vector2 center, Vector2 radius, float alpha) =>
        DrawTextureRect(_glow,new Rect2(center-radius,2*radius),false,new Color(1,1,1,alpha));

    public override void _Draw()
    {
        if (_beat == 0) return;
        float time=(float)(_elapsed-_flashStart)*Pitch[_beat-1];
        var size=GetViewportRect().Size;
        float unit=Mathf.Min(size.X,size.Y);
        const float second=.33f;
        float pulse=Mathf.Exp(-time*13)+.72f*Mathf.Exp(-Mathf.Abs(time-second)*22);
        float fade=1-Mathf.SmoothStep(.36f,.59f,time);
        if (fade<=0) return;

        // Broad electric bloom behind the native trace.
        Glow(size/2,new Vector2(size.X,unit*(.13f+.15f*pulse)),(.13f+.29f*pulse)*fade);
        float sweep=Mathf.Clamp(time/second,0,1);
        var head=new Vector2(size.X*sweep,size.Y*.5f);
        Glow(head,new Vector2(.22f,.115f)*unit,fade);
        DrawLine(head-Vector2.Right*size.X*.115f,head,new Color(.28f,.91f,1,.72f*fade),unit*.003f,true);
        for (int i=0;i<44;i++)
        {
            float x=(i+.5f)/44;
            float age=time-x*second;
            if(age<0 || age>.17f) continue;
            float t=age/.17f;
            float seed=i*2.39996f+_beat;
            var direction=new Vector2(.31f*Mathf.Cos(seed), (i%2==0?1:-1)*(.04f+.17f*Mathf.Abs(Mathf.Sin(seed))));
            var tip=new Vector2(x*size.X,size.Y*.5f)+direction*unit*t;
            float alpha=fade*(1-t);
            DrawLine(tip-direction*unit*.09f,tip,new Color(.32f,.88f,1,alpha),unit*.0025f,true);
            Glow(tip,Vector2.One*unit*.012f,alpha);
        }
    }
}
