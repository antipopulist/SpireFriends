using Godot;

namespace SpireFriends.SpireFriendsCode.Patches;

// Draw outside the portrait mask, in card-local coordinates. The fragment
// shader animates independently of combat, with no per-frame particle nodes.
internal partial class AncientHaze : Node2D
{
    internal TextureRect Portrait { get; init; } = null!;
    private static readonly Shader Smoke = new() { Code = """
        shader_type canvas_item;
        render_mode unshaded;
        uniform float offset;
        varying vec2 pos;
        void vertex() { pos = VERTEX; }

        float hash(vec2 p) {
            vec3 q = fract(p.xyx * vec3(.1031,.1030,.0973));
            q += dot(q,q.yzx+33.33);
            return fract((q.x+q.y)*q.z);
        }
        float fog(vec2 p) {
            vec2 cell = floor(p), f = fract(p);
            f = f*f*(3.0-2.0*f);
            return mix(mix(hash(cell),hash(cell+vec2(1,0)),f.x),
                       mix(hash(cell+vec2(0,1)),hash(cell+vec2(1,1)),f.x),f.y);
        }
        void fragment() {
            vec2 d = abs(pos)-vec2(127.,188.);
            float dist = length(max(d,vec2(0.)))+min(max(d.x,d.y),0.)-22.;
            if (dist < -18.) { discard; }
            float t = TIME*1.65+offset;
            vec2 uv = pos*vec2(.033,.017) + vec2(offset,t*1.65);
            uv.x += .34*sin(uv.y*.83+offset)+.18*sin(t*2.+uv.y*1.45);
            uv.y -= max(dist,0.)*.009;
            float n = fog(uv);
            float f = .59*n + .29*fog(uv*2.27+vec2(n*2.,t*.45)) + .12*fog(uv*5.3);
            // Longer flickering plumes above the card, tighter along the sides.
            float lift = smoothstep(166.,248.,-pos.y);
            float edge = dist - (f-.43)*(51.+lift*57.) - lift*13.;
            float haze = (1.-smoothstep(3.,45.,edge))*.93;
            float glow = 1.-smoothstep(-5.,32.,dist);
            float violet = smoothstep(.36,.76,f)*.87;
            vec3 ink = mix(vec3(.008,.003,.015),vec3(.32,.025,.92),violet);
            COLOR *= vec4(ink,max(haze,glow*.87));
        }
        """ };

    public override void _Ready()
    {
        var material = new ShaderMaterial { Shader = Smoke };
        material.SetShaderParameter("offset", (GetInstanceId()%997)/67f);
        Material = material;
        AddChild(new AncientEmbers());
        _Process(0);
    }

    public override void _Process(double delta)
    {
        Visible = Portrait.IsVisibleInTree();
        Position = Portrait.Position + Portrait.Size*Portrait.Scale*.5f;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(-238,-350,476,650),Colors.White);
    }
}

