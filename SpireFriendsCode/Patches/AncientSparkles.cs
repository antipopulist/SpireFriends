using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using SpireFriends.SpireFriendsCode.Cards;

namespace SpireFriends.SpireFriendsCode.Patches;

[HarmonyPatch(typeof(NCard), "UpdatePortrait")]
internal static class AncientSparklePatch
{
    private static void Postfix(NCard __instance, TextureRect ____ancientPortrait)
    {
        if (____ancientPortrait != null)
            Sync(____ancientPortrait, __instance.Visibility == ModelVisibility.Visible ? __instance.Model : null);
    }

    internal static bool IsSleeveCard(CardModel? model) =>
        model is TeamTimeWarp or ShieldWall or HeartAttack or ChoicesChoices or DemesneExpansion or GrandFestival;

    internal static void Sync(TextureRect portrait, CardModel? model)
    {
        const string name = "SpireFriendsAncientSparkles";
        var layer = portrait.GetChildCount() == 0 ? null : portrait.GetNodeOrNull<AncientSparkles>(name);
        if (!IsSleeveCard(model))
        {
            if (layer != null)
            {
                if (layer.Haze is { } haze)
                {
                    haze.GetParent().RemoveChild(haze);
                    haze.QueueFree();
                }
                portrait.RemoveChild(layer);
                layer.QueueFree();
            }
            return;
        }
        if (layer == null)
        {
            layer = new AncientSparkles { Name = name };
            portrait.AddChild(layer);
            if (portrait.GetParent() is CanvasGroup mask && mask.GetParent() is Control body)
            {
                layer.Haze = new AncientHaze { Portrait = portrait };
                body.AddChild(layer.Haze);
                // Keep the glow, frame, and portrait above the smoke.
                body.MoveChild(layer.Haze, 0);
            }
        }
    }
}

// The native refresh sets both colors first, including on recycled card nodes.
[HarmonyPatch(typeof(NCard), "UpdateTitleLabel")]
internal static class AncientTitlePatch
{
    private static void Postfix(NCard __instance, MegaCrit.Sts2.addons.mega_text.MegaLabel ____titleLabel)
    {
        if (__instance.Visibility == ModelVisibility.Visible)
            Apply(____titleLabel, __instance.Model);
    }

    internal static void Apply(Label label, CardModel? card)
    {
        if (card is not { CurrentUpgradeLevel: > 0 } || !AncientSparklePatch.IsSleeveCard(card)) return;
        label.AddThemeColorOverride("font_color", new Color("ff4141"));
        label.AddThemeColorOverride("font_outline_color", new Color("30050b"));
    }
}

// Local portrait coordinates inherit every card tween. Animation never consumes run RNG.
internal partial class AncientSparkles : Node2D
{
    internal AncientHaze? Haze { get; set; }
    private readonly Vector2[] _star = new Vector2[8];
    private double _time;
    private Texture2D _halo = null!;

    public override void _Ready()
    {
        _time = GetInstanceId() % 997 / 91.0;
        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _halo = new GradientTexture2D {
            Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(.5f,.5f), FillTo = new Vector2(1,.5f),
            Gradient = new Gradient { Offsets = [0,.32f,1],
                Colors = [Colors.White, new Color(1,1,1,.36f), new Color(1,1,1,0)] }
        };
    }

    public override void _Process(double delta)
    {
        _time += delta;
        if (IsVisibleInTree()) QueueRedraw();
    }

    public override void _Draw()
    {
        var size = GetParent<TextureRect>().Size;
        if (size.X <= 0 || size.Y <= 0) return;
        for (int i = 0; i < 22; i++)
        {
            double t = _time * (.52 + .08*(i%5)) + i*.618034;
            float phase = (float)(t - Math.Floor(t));
            float pulse = Mathf.Sin(Mathf.Pi*phase);
            float shine = pulse*pulse*pulse;
            if (shine < .025f) continue;
            // Change lanes between twinkles, while keeping the lower text panel clear.
            float lane = (float)((i*.382 + Math.Floor(t)*.237) % 1);
            float x = .09f + .82f*lane + .016f*Mathf.Sin(phase*4+i);
            float y = .245f + .41f*((i*7)%22)/21f - phase*.102f;
            var center = new Vector2(x*size.X,y*size.Y);
            float r = size.X * (i%3==0 ? .032f : .012f) * (.35f+.65f*shine);
            Color tint = i%4==0 ? new Color(.59f,.89f,1) : new Color(1,.79f,.38f);
            DrawTextureRect(_halo, new Rect2(center-Vector2.One*2*r,Vector2.One*4*r),false,new Color(tint,.65f*shine));
            if (i%3!=0)
            {
                DrawCircle(center,r*.36f,new Color(1,.97f,.8f,shine),true,-1,true);
                continue;
            }
            float angle = .45f*(phase-.5f);
            var u = Vector2.Right.Rotated(angle)*r*.78f;
            var v = Vector2.Down.Rotated(angle)*r*1.24f;
            _star[0]=center+u; _star[1]=center+(u+v)*.17f;
            _star[2]=center+v; _star[3]=center+(v-u)*.17f;
            _star[4]=center-u; _star[5]=center-(u+v)*.17f;
            _star[6]=center-v; _star[7]=center+(u-v)*.17f;
            DrawColoredPolygon(_star,new Color(1,.98f,.88f,shine));
        }
    }
}
