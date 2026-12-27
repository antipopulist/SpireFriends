using SpireFriends.SpireFriendsCode.Configuration;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Events;
using SpireFriends.SpireFriendsCode.Cards;

public partial class Runner
{
    private void CheckBloodyBallMall()
    {
        var harmony = new Harmony("SpireFriends.MallTests"); harmony.Patch(AccessTools.Method(typeof(MegaCrit.Sts2.Core.Events.EventOption), "AddLocVars"), prefix: new HarmonyMethod(typeof(Runner), nameof(SkipBallItemEventLocVars)));
        var instance = AccessTools.Property(typeof(LocManager), nameof(LocManager.Instance));
        var previous = instance.GetValue(null);
        var loc = (LocManager)RuntimeHelpers.GetUninitializedObject(typeof(LocManager));
        var data=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText("../SpireFriends/localization/eng/events.json"))!;
        // Use the shipped keys only: aliases previously hid the missing mod prefix.
        var cards=new Dictionary<string,string>();
        foreach(var card in ModelDb.AllCards) cards[card.Id.Entry+".title"]=card.Id.Entry;
        AccessTools.Field(typeof(LocManager),"_tables").SetValue(loc,new Dictionary<string,LocTable>{["events"]=new("events",data),["cards"]=new("cards",cards)});
        var formatter=AccessTools.Field(typeof(LocManager), "_smartFormatter"); var oldFormatter=formatter.GetValue(null); instance.SetValue(null,loc); AccessTools.Property(typeof(LocManager),nameof(LocManager.CultureInfo)).SetValue(loc,System.Globalization.CultureInfo.GetCultureInfo("en")); AccessTools.Method(typeof(LocManager),"LoadLocFormatters").Invoke(loc,null);
        CardModel? Field(BloodyBallMall e,string name)=>(CardModel?)AccessTools.Field(typeof(BloodyBallMall),name).GetValue(e);
        try {
            var characters=new CharacterModel[]{ModelDb.Character<Ironclad>(),ModelDb.Character<Silent>(),ModelDb.Character<Defect>(),ModelDb.Character<Necrobinder>(),ModelDb.Character<Regent>(),ModelDb.Character<Fool>()};
            var rewards=new Type[]{typeof(CannonBall),typeof(SpitBall),typeof(Borb),typeof(DeathBall),typeof(StarBall),typeof(LolBall)};
            for(int character=0;character<=characters.Length;character++)
            foreach(int count in new[]{2,3})
            foreach(int choice in new[]{0,1,3})
            {
                var owner=Player.CreateForNewRun(characters[character%characters.Length],UnlockState.all,1);
                var ally=Player.CreateForNewRun<Silent>(UnlockState.all,2);
                var players=new List<Player>{owner,ally}; if(count==3) players.Add(Player.CreateForNewRun<Defect>(UnlockState.all,3));
                var settings=(SpireFriendsContentSettings)ModelDb.GetById<ModifierModel>(ModelDb.GetId<SpireFriendsContentSettings>()).ToMutable();
                settings.DisabledContent="|CannonBall|BallParty|SplitMyBalls|BallsOfSteel|BallStimulation|";
                var run=RunState.CreateForTest(players,seed:"MALL"+character,modifiers:character==characters.Length?[settings]:[]);
                var evt=(BloodyBallMall)ModelDb.Event<BloodyBallMall>().ToMutable();
                run.CurrentActIndex = 0;
                Check(!evt.IsAllowed(run), "Mall in Act 1");
                run.CurrentActIndex = 1;
                Check(evt.IsAllowed(run), "Mall missing in Act 2");
                run.CurrentActIndex = 2;
                Check(evt.IsAllowed(run)&&evt.Acts.Length==0&&!evt.IsShared,"Mall availability/shared choice");
                evt.BeginEvent(owner,null,false).GetAwaiter().GetResult();
                Check(evt.CurrentOptions.Count==4,"Mall option count"); Check(!evt.InitialDescription.GetFormattedText().Contains("SPIREFRIENDS-"),"Missing initial description"); Check(evt.CurrentOptions.All(o=>o.TextKey.StartsWith("SPIREFRIENDS-BLOODY_BALL_MALL.")),"Missing mod prefix in option key"); foreach(var option in evt.CurrentOptions) Check(!option.Description.GetFormattedText().Contains("{"),"Unresolved offer text");
                var before=owner.Deck.Cards.ToArray();var other=ally.Deck.Cards.ToArray();int hp=owner.Creature.CurrentHp;
                Check(evt.CurrentOptions[1].Description.GetFormattedText().Contains("14 HP"),"Wrong displayed upgrade price");
                var price=Field(evt,choice==0?"_ballPrice":"_upgradePrice");
                evt.CurrentOptions[choice].Chosen().GetAwaiter().GetResult();
                Check(evt.IsFinished,"Trade/rejection did not finish event");
                Check(ally.Deck.Cards.SequenceEqual(other),"Mall changed teammate deck");
                Check(owner.Deck.Cards.Count==before.Length,"Mall changed deck count");
                if(choice==3) Check(owner.Deck.Cards.SequenceEqual(before)&&owner.Creature.CurrentHp==hp,"Reject had cost");
                else {
                    var added=owner.Deck.Cards.Except(before).Single();
                    Check(!owner.Deck.Cards.Contains(price!)&&before.Where(c=>c!=price).All(owner.Deck.Cards.Contains),"Wrong card removed");
                    Check(added.GetType()==(choice==1 || character==characters.Length ? typeof(MegaCrit.Sts2.Core.Models.Cards.TheBall) : rewards[character]) && added.IsUpgraded==(choice==1),"Wrong card reward");
                    Check(owner.Creature.CurrentHp==hp-(choice==1?14:0),"Wrong trade HP cost");
                }
            }
            string? baseline=null;
            for(int repeat=0;repeat<2;repeat++) {
                var owner=Player.CreateForNewRun<Ironclad>(UnlockState.all,1);
                var ally=Player.CreateForNewRun<Silent>(UnlockState.all,2);
                var run=RunState.CreateForTest([owner,ally],seed:"REROLLMALL");
                run.CurrentActIndex = 1;
                var evt=(BloodyBallMall)ModelDb.Event<BloodyBallMall>().ToMutable();evt.BeginEvent(owner,null,false).GetAwaiter().GetResult();
                var before=owner.Deck.Cards.ToArray();var sequence=new List<string>();
                for(int reroll=0;reroll<6;reroll++) {
                    var old=Field(evt,"_ballPrice");var oldPrice=Field(evt,"_upgradePrice");int hp=owner.Creature.CurrentHp;
                    evt.CurrentOptions[2].Chosen().GetAwaiter().GetResult();
                    Check(owner.Creature.CurrentHp==hp-3-reroll,"Reroll escalation");
                    Check(!evt.IsFinished&&evt.CurrentOptions.Count==4,"Reroll finished event");
                    Check(owner.Deck.Cards.SequenceEqual(before),"Reroll changed deck");
                    Check(Field(evt,"_ballPrice")!=old && Field(evt,"_upgradePrice")!=oldPrice,"Reroll repeated previous offer");
                    Check(evt.CurrentOptions[1].Description.GetFormattedText().Contains("THE_BALL+") &&
                        evt.CurrentOptions[1].Description.GetFormattedText().Contains("14 HP"),"Wrong rerolled upgrade preview");
                    Check(evt.CurrentOptions[0].Description.GetFormattedText().Contains("CANNON_BALL"),"Wrong rerolled class preview");
                    sequence.Add(Array.IndexOf(before,Field(evt,"_ballPrice"))+":"+Array.IndexOf(before,Field(evt,"_upgradePrice")));
                }
                if(repeat==0)baseline=string.Join(",",sequence);else Check(baseline==string.Join(",",sequence),"Nondeterministic rerolls");
            }
                        var shared=typeof(BaseLib.Abstracts.CustomEventModel).Assembly.GetType("BaseLib.Patches.Content.CustomContentDictionary")!;
            var sharedEvents=(System.Collections.IEnumerable)AccessTools.Field(shared,"SharedCustomEvents").GetValue(null)!;
            Check(sharedEvents.Cast<EventModel>().Any(e=>e is BloodyBallMall),"Mall absent from BaseLib shared event registration");
            foreach(var dir in Directory.GetDirectories("../SpireFriends/localization")) {
                var translated=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(dir,"events.json")))!;
                foreach(var pair in data.Where(p=>p.Key.StartsWith("SPIREFRIENDS-"))) {
                    Check(translated.ContainsKey(pair.Key)&&!string.IsNullOrWhiteSpace(translated[pair.Key]),"Missing event translation");
                    var pattern=@"\{[^}]+\}";
                    Check(System.Text.RegularExpressions.Regex.Matches(pair.Value,pattern).Select(m=>m.Value).Order().SequenceEqual(System.Text.RegularExpressions.Regex.Matches(translated[pair.Key],pattern).Select(m=>m.Value).Order()),"Translation variable mismatch");
                }
            }
            var solo=Player.CreateForNewRun<Ironclad>(UnlockState.all,1);
            var soloRun=RunState.CreateForTest([solo],seed:"SOLOMALL");
            soloRun.CurrentActIndex=1;
            Check(!ModelDb.Event<BloodyBallMall>().IsAllowed(soloRun),"Solo event leak");
            var empty=Player.CreateForNewRun<Ironclad>(UnlockState.all,1);var mate=Player.CreateForNewRun<Silent>(UnlockState.all,2);
            var emptyRun=RunState.CreateForTest([empty,mate],seed:"EMPTYMALL");emptyRun.CurrentActIndex=2;foreach(var c in empty.Deck.Cards.ToArray())c.RemoveFromCurrentPile();
            var emptyEvent=(BloodyBallMall)ModelDb.Event<BloodyBallMall>().ToMutable();emptyEvent.BeginEvent(empty,null,false).GetAwaiter().GetResult();
            Check(emptyEvent.CurrentOptions.Take(3).All(o=>o.IsLocked)&&!emptyEvent.CurrentOptions[3].IsLocked,"Empty deck options");
            Godot.GD.Print("PASS: Bloody Ball Mall trades, six characters, disabled variant fallback, HP costs, reroll determinism, reject, solo/empty-deck guards.");
        } finally {instance.SetValue(null,previous); formatter.SetValue(null,oldFormatter); harmony.UnpatchAll(harmony.Id);}
    }
}





