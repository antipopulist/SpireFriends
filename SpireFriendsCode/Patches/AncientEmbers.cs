using Godot;

namespace SpireFriends.SpireFriendsCode.Patches;

// Independent of gameplay RNG. The upper stream clears the cards on either side in hand.
internal partial class AncientEmbers : Node2D
{
    private double _age;
    private readonly Vector2[] _points = new Vector2[16];
    private GradientTexture2D _halo = null!;

    public override void _Ready()
    {
        _age = GetInstanceId()%991 / 79.0;
        _halo = new GradientTexture2D {
            Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(.5f,.5f), FillTo = new Vector2(1,.5f),
            Gradient = new Gradient { Offsets = [0,.26f,.6f,1],
                Colors = [Colors.White,new Color(1,1,1,.61f),new Color(1,1,1,.15f),new Color(1,1,1,0)] }
        };
    }

    public override void _Process(double delta)
    {
        _age += delta*1.8;
        if (IsVisibleInTree()) QueueRedraw();
    }

    public override void _Draw()
    {
        for (int i=0;i<126;i++)
        {
            double t = _age*(.49+.047*(i%7))+i*.618034;
            float p = (float)(t-Math.Floor(t));
            float lane = (float)((i*.781+.377*Math.Floor(t))%1);
            float a = Mathf.SmoothStep(0,.14f,p)*(1-Mathf.SmoothStep(.47f,1,p));
            float sway = Mathf.Sin(p*5+i)*12;
            Vector2 center;
            if (i<74)
                center = new Vector2((lane-.5f)*(294+100*p)+sway,-205-p*(76+23*(i%5)));
            else
                center = new Vector2((i%2==0?1:-1)*(151+p*38+sway*.52f),202-lane*388-p*109);
            bool violet = i%3==0 || i%7==4;
            float r = (3.8f+1.55f*(i%4))*(1-.56f*p);
            float h = r*(violet?4.5f:3.2f);
            DrawTextureRect(_halo,new Rect2(center-Vector2.One*h,Vector2.One*2*h),false,
                violet ? new Color(.31f,.015f,1,.72f*a) : new Color(0,0,0,.7f*a));
            for (int j=0;j<16;j++)
            {
                float radius = j%2==0 ? r : r*.46f;
                _points[j] = center+Vector2.FromAngle(j*Mathf.Pi/8+i+p*1.6f)*radius;
            }
            DrawColoredPolygon(_points,violet ? new Color(.49f,.13f,1,a) : new Color(.005f,.001f,.013f,a));
        }
    }
}
