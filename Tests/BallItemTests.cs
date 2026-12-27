using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Potions;
using SpireFriends.SpireFriendsCode.Relics;

public partial class Runner
{
    private static bool BallItemPlaceholderText(ref string __result) { __result = "Test tooltip"; return false; }
    private static bool SkipBallItemEventLocVars() => false;
    private static bool SkipBallItemRelicTips(ref IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> __result)
    {
        __result = [];
        return false;
    }
    private sealed class CocktailSelector(int index) : ICardSelector
    {
        public List<CardModel> Offered = new();
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            Offered = options.ToList();
            return Task.FromResult<IEnumerable<CardModel>>(index < 0 ? [] : [Offered[index]]);
        }
        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives) => throw new NotSupportedException();
    }

    private void CheckBallItems()
    {
        var harmony = new Harmony("SpireFriends.BallItemTests");
        harmony.Patch(AccessTools.Method(typeof(LocString), "GetFormattedText", Type.EmptyTypes), prefix: new HarmonyMethod(typeof(Runner), nameof(BallItemPlaceholderText)));
        // This suite checks event choices, not tooltip rendering or localization assets.
        harmony.Patch(AccessTools.PropertyGetter(typeof(RelicModel), "HoverTipsExcludingRelic"), prefix: new HarmonyMethod(typeof(Runner), nameof(SkipBallItemRelicTips)));
        harmony.Patch(AccessTools.PropertyGetter(typeof(RelicModel), "HoverTips"), prefix: new HarmonyMethod(typeof(Runner), nameof(SkipBallItemRelicTips)));
        harmony.Patch(AccessTools.Method(typeof(EventOption), "AddLocVars"), prefix: new HarmonyMethod(typeof(Runner), nameof(SkipBallItemEventLocVars)));
        var locInstance = AccessTools.Property(typeof(LocManager), nameof(LocManager.Instance));
        var previousLoc = locInstance.GetValue(null);
        var loc = (LocManager)RuntimeHelpers.GetUninitializedObject(typeof(LocManager));
        AccessTools.Field(typeof(LocManager), "_tables").SetValue(loc, new Dictionary<string, LocTable> {
            ["cards"] = new LocTable("cards", ModelDb.AllCards.ToDictionary(c=>c.Id.Entry+".description",c=>"Test card")),
            ["ancients"] = new LocTable("ancients", new Dictionary<string,string>()),
            ["events"] = new LocTable("events", new Dictionary<string,string>()),
            ["relics"] = new LocTable("relics", new Dictionary<string,string>()) });
        locInstance.SetValue(null, loc);
        harmony.Patch(AccessTools.Method(typeof(CardCmd), "AutoPlay"), prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureBorbPlay)));
        harmony.Patch(AccessTools.Method(typeof(CardPileCmd), "AddGeneratedCardToCombat"), prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureBallRelicGrant)));
        var expected = new Dictionary<Type,int> {
            [typeof(SpireFriends.SpireFriendsCode.Cards.BallParty)] = 2,
            [typeof(SpireFriends.SpireFriendsCode.Cards.SplitMyBalls)] = 3,
            [typeof(SpireFriends.SpireFriendsCode.Cards.BallStimulation)] = 2,
            [typeof(SpireFriends.SpireFriendsCode.Cards.BallsOfSteel)] = 1 };
        try
        {
            foreach (int count in new[] { 2, 3, 4 })
            {
                var players = Enumerable.Range(1,count).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
                var run = RunState.CreateForTest(players, seed: "BALLITEMS");
            typeof(RunManager).GetProperty("CardSelectorStack")!.SetValue(RunManager.Instance, new MegaCrit.Sts2.Core.CardSelection.CardSelectorStack(run));
                var combat = new CombatState(runState: run);
                foreach(var p in players) { combat.AddPlayer(p); p.ResetCombatState(); }
                var enemy = new Creature((MonsterModel)ModelDb.Monster<FuzzyWurmCrawler>().ToMutable(), CombatSide.Enemy, null);
                AccessTools.Method(typeof(CombatState), "AttachCreature").Invoke(combat,[enemy]);
                enemy.SetCurrentHpInternal(100); combat.AddCreature(enemy);
                foreach(var owner in players)
                {
                    var jar = (BallInAJar)ModelDb.Potion<BallInAJar>().ToMutable(); jar.Owner = owner;
                    Check(jar.Rarity == PotionRarity.Common && jar.Usage == PotionUsage.CombatOnly && jar.TargetType == TargetType.AnyEnemy && jar.PassesCustomUsabilityCheck, "Jar stats/usability");
                    BorbPlayed = null; BorbTarget = null; BallRelicGrants.Clear();
                    ((Task)AccessTools.Method(typeof(BallInAJar),"OnUse").Invoke(jar,[new ThrowingPlayerChoiceContext(),enemy])!).GetAwaiter().GetResult();
                    Check(BorbPlayed is TheBall && BorbPlayed.Owner == owner && BorbTarget == enemy, "Jar did not autoplay native Ball for owner at selected enemy");
                    Check(BallRelicGrants.Count == 1 && BallRelicGrants[0].Pile == PileType.Play, "Jar added Ball to wrong pile");
                    Check(BorbPlayed!.DynamicVars.Damage.BaseValue == 10 && !BorbPlayed.IsUpgraded, "Jar grants wrong Ball");
                    owner.PlayerCombatState!.Hand.AddInternal(BorbPlayed);
                    var location = (CardLocation)AccessTools.Method(typeof(TheBall), "GetResultLocationForCardPlay").Invoke(BorbPlayed, null)!;
                    Check(location.player != owner && players.Contains(location.player) && location.pileType == PileType.Draw, "Jar Ball does not pass normally");
                    var cocktail = (PowerballCocktail)ModelDb.Potion<PowerballCocktail>().ToMutable(); cocktail.Owner = owner;
                    Check(cocktail.Rarity == PotionRarity.Uncommon && cocktail.Usage == PotionUsage.CombatOnly && cocktail.TargetType == TargetType.AnyPlayer, "Cocktail stats");
                    foreach(var recipient in players)
                    foreach(int pick in new[]{-1,0,1,2})
                    {
                        var selector = new CocktailSelector(pick);
                        using var selection = MegaCrit.Sts2.Core.CardSelection.CardSelectorStack.SetTestSelector(selector);
                        BallRelicGrants.Clear();
                        ((Task)AccessTools.Method(typeof(PowerballCocktail),"OnUse").Invoke(cocktail,[new ThrowingPlayerChoiceContext(),recipient.Creature])!).GetAwaiter().GetResult();
                        Check(selector.Offered.Count == 3 && selector.Offered.Select(c=>c.Id).Distinct().Count()==3, "Cocktail offered duplicates or wrong count");
                        Check(selector.Offered.All(c=>expected.ContainsKey(c.GetType()) && c.Owner==recipient && !c.IsUpgraded), "Cocktail pool/owner/upgrade wrong");
                        if(pick < 0) Check(BallRelicGrants.Count==0, "Skipping Cocktail granted card");
                        else
                        {
                            var grant = BallRelicGrants.Single();
                            Check(grant.Card == selector.Offered[pick] && grant.Card.Owner == recipient && grant.Pile == PileType.Hand, "Cocktail ignored chosen card/recipient");
                            Check(grant.Card.EnergyCost.GetResolved()==0, "Cocktail card not free");
                            grant.Card.EnergyCost.EndOfTurnCleanup();
                            Check(grant.Card.EnergyCost.GetResolved()==expected[grant.Card.GetType()], "Cocktail cost reduction persisted next turn");
                        }
                    }
                    using (MegaCrit.Sts2.Core.CardSelection.CardSelectorStack.SetTestSelector(new CocktailSelector(0)))
                    {
                        var martini = RelicCmd.Obtain<Martini>(owner).GetAwaiter().GetResult();
                        BallRelicGrants.Clear();
                        martini.AfterPotionUsed(cocktail, owner.Creature).GetAwaiter().GetResult();
                        Check(BallRelicGrants.Select(g => g.Card.Owner).SequenceEqual(players.Where(p => p != owner)),
                            "Shared Cocktail should grant one choice per teammate in run order");
                        BallRelicGrants.Clear();
                    }
                    var bagel = (CrustyBagel)ModelDb.Relic<CrustyBagel>().ToMutable(); owner.AddRelicInternal(bagel);
                    var strike = owner.Deck.Cards.FirstOrDefault(c => c.Rarity == CardRarity.Basic && c.Tags.Contains(CardTag.Strike)) ?? owner.RunState.CreateCard<StrikeIronclad>(owner);
                    if (strike.Pile == null) owner.Deck.AddInternal(strike);
                    int before = owner.Deck.Cards.Count;
                    bagel.AfterObtained().GetAwaiter().GetResult();
                    Check(owner.Deck.Cards.Count==before && owner.Deck.Cards.Last() is TheBall { IsUpgraded:false }, "Bagel did not transform Strike into normal Ball");
                    Check(!owner.Deck.Cards.Contains(strike), "Bagel left original Strike");
                    Check(bagel.Rarity==RelicRarity.Ancient && bagel.IsAllowedAtNeow(owner), "Bagel not eligible at multiplayer Neow");
                    Check(RelicModel.FromSerializable(bagel.ToSerializable()) is CrustyBagel && owner.Deck.Cards.Count==before, "Reload duplicated Bagel pickup");
                    foreach (var remaining in owner.Deck.Cards.Where(c => c.Rarity == CardRarity.Basic && c.Tags.Contains(CardTag.Strike)).ToArray()) remaining.RemoveFromCurrentPile();
                    var unchanged = owner.Deck.Cards.ToArray();
                    bagel.AfterObtained().GetAwaiter().GetResult();
                    Check(owner.Deck.Cards.SequenceEqual(unchanged), "Bagel added a Ball without a Strike");
                }
            }
            var seen = new HashSet<string>();
            for(int seed=0;seed<24;seed++)
            {
                string? sequence=null;
                for(int repeat=0;repeat<2;repeat++)
                {
                    var a=Player.CreateForNewRun<Ironclad>(UnlockState.all,1);var b=Player.CreateForNewRun<Silent>(UnlockState.all,2);
                    var combat=new CombatState(runState:RunState.CreateForTest([a,b],seed:"COCKTAIL"+seed));
                    combat.AddPlayer(a);a.ResetCombatState();combat.AddPlayer(b);b.ResetCombatState();
                    var potion=(PowerballCocktail)ModelDb.Potion<PowerballCocktail>().ToMutable();potion.Owner=a;
                    var cards=(List<CardModel>)AccessTools.Method(typeof(PowerballCocktail),"CreateChoices").Invoke(potion,[a])!;
                    var current=string.Join(",",cards.Select(c=>c.Id.Entry));
                    if(repeat==0)sequence=current;else Check(sequence==current,"Cocktail RNG is not deterministic");
                    foreach(var card in cards)seen.Add(card.Id.Entry);
                }
            }
            Check(seen.Count==4,"Cocktail failed to cover all four Ball Powers");
            CheckAncientBallRelics(); CheckNeowContentSettings();
            bool offeredBagel=false;
            foreach(int count in new[]{1,2,3,4})
            for(int seed=0;seed<32;seed++)
            {
                var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
                var run=RunState.CreateForTest(players,seed:"BAGEL"+seed);
            typeof(RunManager).GetProperty("CardSelectorStack")!.SetValue(RunManager.Instance, new MegaCrit.Sts2.Core.CardSelection.CardSelectorStack(run));
                var neow=(Neow)ModelDb.Event<Neow>().ToMutable();
                AccessTools.Property(typeof(EventModel),"Owner").SetValue(neow,players[0]);
                AccessTools.Property(typeof(EventModel),"Rng").SetValue(neow,new Rng((uint)seed));
                var options=(IReadOnlyList<EventOption>)AccessTools.Method(typeof(Neow),"GenerateInitialOptions").Invoke(neow,null)!;
                Check(options.Count==3,"Bagel changed Neow option count");
                bool has=options.Any(o=>o.Relic is CrustyBagel);
                if(count==1)Check(!has,"Bagel offered in solo");else offeredBagel|=has;
            }
            Check(offeredBagel,"Bagel never offered by Neow");
            foreach(var lang in Directory.GetDirectories("../SpireFriends/localization"))
            {
                var potions=System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(lang,"potions.json")))!;
                Check(potions.ContainsKey("SPIREFRIENDS-BALL_IN_A_JAR.description")&&potions.ContainsKey("SPIREFRIENDS-POWERBALL_COCKTAIL.description"),"Potion localization missing");
            }
        }
        finally { harmony.UnpatchAll(harmony.Id); locInstance.SetValue(null, previousLoc); }
        Godot.GD.Print("PASS: Ball potions and Crusty Bagel: 2-4 players, enemy target/autoplay, passing, distinct seeded Power choices, recipients, skip, temporary cost, permanent deck grant, save/load, Neow selection and solo exclusion.");
    }
}
