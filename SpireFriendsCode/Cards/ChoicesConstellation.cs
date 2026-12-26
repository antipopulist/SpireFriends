using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;

namespace SpireFriends.SpireFriendsCode.Cards;

// Presentation follows local viewport coordinates, never the run RNG or action queue.
internal partial class ChoicesConstellation : Node2D
{
    private const float Assemble = .51f, Release = 1.58f, Finish = 2.15f;
    private static readonly Vector2[] Star = [
        new(0,-1), new(.24f,-.24f), new(1,0), new(.24f,.24f),
        new(0,1), new(-.24f,.24f), new(-1,0), new(-.24f,-.24f)];
    private static readonly Color Gold = new(1,.73f,.19f);
    private static readonly Color White = new(1,1,.86f);
    private Control?[] _targets = [];
    private int _plays;
    private float _age;
    private AudioStreamPlayer? _choir;
    private Texture2D _halo = null!;

    internal static void Play(Creature[] team, int plays)
    {
        if (TestMode.IsOn || team.Length == 0 || NCombatRoom.Instance is not { } room ||
            room.CombatVfxContainer is not { } layer) return;
        var effect = new ChoicesConstellation { ZIndex = 50 };
        layer.AddChild(effect);
        var settings = SaveManager.Instance.SettingsSave;
        effect.Start(team.Select(c => room.GetCreatureNode(c)?.Hitbox).ToArray(), plays,
            Mathf.Clamp(settings.VolumeMaster * settings.VolumeSfx, 0f, 1f));
    }

    internal void Start(Control?[] targets, int plays, float volume)
    {
        _targets = targets;
        _plays = plays;
        Transform = GetParent<CanvasItem>().GetGlobalTransformWithCanvas().AffineInverse();
        _halo = new GradientTexture2D {
            Width=128, Height=128, Fill=GradientTexture2D.FillEnum.Radial,
            FillFrom=new Vector2(.5f,.5f), FillTo=new Vector2(1,.5f),
            Gradient=new Gradient { Offsets=[0,.25f,1], Colors=[White,new Color(1,.82f,.38f,.48f),new Color(1,.62f,.1f,0)] }
        };
        if (volume <= 0) return;
        _choir = new AudioStreamPlayer {
            Stream = GD.Load<AudioStream>("res://SpireFriends/effects/choices_choices/choir.wav"),
            VolumeDb = ModAudio.AncientVolumeDb(volume)
        };
        AddChild(_choir);
        if (!TestMode.IsOn) _choir.Play();
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age >= Finish)
        {
            Visible = false;
            if (_choir?.Playing != true) QueueFree();
            return;
        }
        QueueRedraw();
    }

    internal static float Orbit(float time) => 2 * Mathf.Tau * Mathf.SmoothStep(Assemble,Release,time);

    internal static (Vector2 Position, float Scale) Sample(float time, int i, int count, int plays, Vector2 size, Vector2 target)
    {
        float unit = Mathf.Min(size.X,size.Y);
        float fraction = (float)i/count;
        float angle = fraction*Mathf.Tau - Mathf.Pi/2 + Orbit(time);
        float fall = Mathf.SmoothStep(0,.35f,time-.15f*fraction);
        var start = new Vector2(size.X*(.12f+.76f*((i+.5f)/count)), -.11f*unit);
        var circle = size/2 + Vector2.FromAngle(angle)*unit*.18f;
        if (time < Release) return (start.Lerp(circle,fall), .55f+.45f*fall);
        int rank = i%plays;
        float fly = Mathf.SmoothStep(0,.42f,time-Release-.065f*rank);
        var arc = new Vector2((rank-(plays-1)*.5f)*.09f,-.115f)*unit;
        return (circle.Lerp(target,fly) + arc*(4*fly*(1-fly)), 1-fly*fly);
    }

    private void Halo(Vector2 center,Vector2 radii,float alpha) =>
        DrawTextureRect(_halo,new Rect2(center-radii,radii*2),false,new Color(1,1,1,alpha));

    private void Spark(Vector2 at,float radius,float opacity,bool large)
    {
        if (radius < .1f) return;
        if (large) Halo(at,Vector2.One*radius*2.5f,.8f*opacity);
        DrawSetTransform(at,0,Vector2.One*radius);
        DrawColoredPolygon(Star,new Color(Gold,opacity));
        DrawSetTransform(at,0,Vector2.One*radius*.67f);
        DrawColoredPolygon(Star,new Color(White,opacity));
        DrawSetTransform(Vector2.Zero);
    }

    public override void _Draw()
    {
        if (_targets.Length == 0) return;
        var size = GetViewportRect().Size;
        float unit = Mathf.Min(size.X,size.Y);
        float light = Mathf.SmoothStep(0,.23f,_age)*(1-Mathf.SmoothStep(Release+.12f,Finish,_age));
        DrawRect(new Rect2(Vector2.Zero,size),new Color(.036f,.014f,.10f,.43f*light));
        for(int edge=0;edge<2;edge++)
        {
            var origin = new Vector2(edge*size.X,size.Y*.46f);
            Halo(origin,new Vector2(unit*.43f,size.Y*.93f),light*.77f);
            Halo(origin,new Vector2(unit*.12f,size.Y*.78f),light*.92f);
            for(int j=0;j<42;j++)
            {
                float phase = j*2.39996f+edge*1.73f;
                float x = .02f+.245f*Mathf.Pow(Mathf.Sin(phase),2);
                float y = Mathf.PosMod(j*.38197f + .23f*edge - _age*(.08f+.04f*Mathf.Cos(phase)),1);
                float flash = Mathf.Pow(Mathf.Abs(Mathf.Sin(phase+_age*3)),5);
                Spark(new Vector2(origin.X+(1-2*edge)*unit*x,y*size.Y), unit*(.002f+.008f*flash),light*(.25f+.75f*flash),false);
            }
        }
        int count=_targets.Length*_plays;
        for(int i=0;i<count;i++)
        {
            var hitbox = _targets[i/_plays];
            var target = IsInstanceValid(hitbox) && hitbox!.IsInsideTree()
                ? hitbox.GetGlobalTransformWithCanvas() * (hitbox.Size/2) : size/2;
            var (at,scale) = Sample(_age,i,count,_plays,size,target);
            if (scale <= 0) continue;
            for (int j=1;j<=3;j++)
            {
                var prev=Sample(_age-j*.010f,i,count,_plays,size,target);
                Halo(prev.Position,Vector2.One*(unit*.023f*scale),.34f-j*.05f);
            }
            Spark(at,unit*.032f*scale,1,true);
        }
    }
}
