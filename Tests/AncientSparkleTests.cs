using Godot;
using MegaCrit.Sts2.Core.Models.Characters;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using SpireFriends.SpireFriendsCode.Cards;

public partial class Runner
{
    private void CheckAncientSparkles()
    {
        var patch = typeof(ShieldWall).Assembly.GetType("SpireFriends.SpireFriendsCode.Patches.AncientSparklePatch")!;
        var sync = AccessTools.Method(patch, "Sync");
        var title = AccessTools.Method(typeof(ShieldWall).Assembly.GetType("SpireFriends.SpireFriendsCode.Patches.AncientTitlePatch")!, "Apply");
        var label = new Label();
        var player = MegaCrit.Sts2.Core.Entities.Players.Player.CreateForNewRun<Ironclad>(MegaCrit.Sts2.Core.Unlocks.UnlockState.all,1);
        var run = MegaCrit.Sts2.Core.Runs.RunState.CreateForTest([player],seed:"TITLE");
        var strike = run.CreateCard<StrikeIronclad>(player);
        strike.UpgradeInternal(); strike.FinalizeUpgradeInternal();
        label.AddThemeColorOverride("font_color",Colors.Green);
        title.Invoke(null,[label,strike]);
        Check(label.GetThemeColor("font_color")==Colors.Green,"Ordinary upgraded title changed");
        var portrait = new TextureRect { Size = new Vector2(606,852) };
        var body = new Control();
        var mask = new CanvasGroup();
        AddChild(body);
        body.AddChild(mask);
        mask.AddChild(portrait);
        portrait.Scale = Vector2.One*.5f;
        try
        {
            foreach (var card in new CardModel[] { ModelDb.Card<ShieldWall>(), ModelDb.Card<HeartAttack>(),
                ModelDb.Card<TeamTimeWarp>(), ModelDb.Card<ChoicesChoices>(), ModelDb.Card<DemesneExpansion>(), ModelDb.Card<GrandFestival>() })
            {
                var upgraded = run.CreateCard(card,player);
                label.AddThemeColorOverride("font_color",Colors.White);
                title.Invoke(null,[label,upgraded]);
                Check(label.GetThemeColor("font_color")==Colors.White,"Base Ancient title changed");
                upgraded.UpgradeInternal(); upgraded.FinalizeUpgradeInternal();
                title.Invoke(null,[label,upgraded]);
                Check(label.GetThemeColor("font_color")==new Color("ff4141"),"Upgraded Ancient title not red");
                sync.Invoke(null,[portrait,card]);
                var effect = portrait.GetChild<Node2D>(0);
                effect._Process(.3);
                var haze = body.GetChild<Node2D>(0);
                Check(body.GetChild(1)==mask && haze.Visible && haze.Material is ShaderMaterial { Shader: not null }, "Haze should blend behind the mask");
                Check(haze.GetChildCount()==1 && haze.GetChild(0).GetType().Name=="AncientEmbers", "Missing rising embers");
                portrait.Hide();
                haze._Process(.2);
                Check(!haze.Visible, "Hidden portrait leaked haze");
                portrait.Show();
                haze._Process(.2);
                sync.Invoke(null,[portrait,card]);
                Check(body.GetChildCount()==2 && body.GetChild(0)==haze && haze.Visible, "Haze duplicated on refresh");
                Check(portrait.GetChildCount()==1 && portrait.GetChild(0)==effect, "Sparkles duplicated on refresh");
                Check(effect.Material is CanvasItemMaterial { BlendMode: CanvasItemMaterial.BlendModeEnum.Add }, "Missing additive glints");
                sync.Invoke(null,[portrait,ModelDb.Card<TheBall>()]);
                Check(body.GetChildCount()==1 && haze.IsQueuedForDeletion(), "Haze leaked to reused card");
                Check(portrait.GetChildCount()==0 && effect.IsQueuedForDeletion(), "Sparkles leaked to reused card");
                sync.Invoke(null,[portrait,card]);
                sync.Invoke(null,[portrait,null]);
                Check(portrait.GetChildCount()==0, "Sparkles retained on hidden card");
            }
        }
        finally { label.Free(); body.Free(); }
    }
}

