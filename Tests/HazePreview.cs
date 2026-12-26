using Godot;
using HarmonyLib;
using SpireFriends.SpireFriendsCode.Cards;

public partial class HazePreview : Node
{
    public override async void _Ready()
    {
        var texture = ImageTexture.CreateFromImage(Image.LoadFromFile(ProjectSettings.GlobalizePath("res://../SpireFriends/images/card_portraits/big/grand_festival.png")));
        var type = typeof(GrandFestival).Assembly.GetType("SpireFriends.SpireFriendsCode.Patches.AncientHaze")!;
        for (int i=0;i<2;i++)
        {
            AddChild(new ColorRect { Color=new Color(i==0 ? "495968" : "171528"), Position = new Vector2(430*i,0), Size=new Vector2(430,550) });
            var body = new Control {Position = new Vector2(215+430*i,325), Scale = Vector2.One*.80f};
            AddChild(body);
            var mask = new CanvasGroup();
            body.AddChild(mask);
            var portrait = new TextureRect {Position=new Vector2(-153,-215), Size=new Vector2(598,842), Scale=Vector2.One*.5f, Texture=texture, ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize};
            mask.AddChild(portrait);
            var haze=(Node2D)Activator.CreateInstance(type)!;
            AccessTools.Property(type,"Portrait").SetValue(haze,portrait);
            body.AddChild(haze); body.MoveChild(haze,0);
        }
        for(int i=0;i<8;i++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"sf-haze.png");
        GD.Print(path, GetViewport().GetTexture().GetImage().SavePng(path));
        GetTree().Quit();
    }
}

