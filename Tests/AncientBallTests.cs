using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Relics;
using SpireFriends.SpireFriendsCode.Cards;

public partial class Runner
{
    private sealed class PackageSelector : ICardSelector
    {
        public List<CardModel> Selected = [];
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            Selected = options.Reverse().Take(maxSelect).ToList();
            return Task.FromResult<IEnumerable<CardModel>>(Selected);
        }
        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives) => throw new NotSupportedException();
    }

    private static bool SkipArchaicToothTooltipInHeadlessFixture() => false;

    private void CheckAncientBallRelics()
    {
        // v0.115 builds card hover text while assembling Orobas options. This
        // fixture has no native localization resources; only omit that display work.
        var tooltipHarmony = new Harmony("SpireFriends.AncientTooltipFixture");
        var tooltipMethod = AccessTools.Method(typeof(MegaCrit.Sts2.Core.Models.Relics.ArchaicTooth), "UpdateHoverTips");
        tooltipHarmony.Patch(tooltipMethod, prefix: new HarmonyMethod(typeof(Runner), nameof(SkipArchaicToothTooltipInHeadlessFixture)));
        try {
        var characters = new CharacterModel[] { ModelDb.Character<Ironclad>(), ModelDb.Character<Silent>(), ModelDb.Character<Defect>(), ModelDb.Character<Necrobinder>(), ModelDb.Character<Regent>(), ModelDb.Character<Fool>() };
        var aces = new Type[] { typeof(ShieldWall), typeof(HeartAttack), typeof(TeamTimeWarp), typeof(DemesneExpansion), typeof(ChoicesChoices), typeof(GrandFestival) };
        var events = ModelDb.CardPool<MegaCrit.Sts2.Core.Models.CardPools.EventCardPool>();
        for (int i=0; i<characters.Length; i++)
        {
            var player = Player.CreateForNewRun(characters[i], UnlockState.all, 1);
            var ally = Player.CreateForNewRun<Ironclad>(UnlockState.all, 2);
            IRunState tomeRun = RunState.CreateForTest([player,ally],seed:"DUSTY");
            var pool = characters[i].CardPool;
            var ace = ModelDb.GetById<CardModel>(ModelDb.GetId(aces[i]));
            Check(ace.Pool == pool && ace.VisualCardPool == pool, "Sleeve Ace lost character identity");
            Check(events.AllCards.Contains(ace) && ModelDb.AllCards.Contains(ace), "Sleeve Ace missing from event pool or console");
            Check(!pool.GetUnlockedCards(player.UnlockState,tomeRun.CardMultiplayerConstraint).Contains(ace), "Sleeve Ace in Dusty Tome pool");
            var tome = (MegaCrit.Sts2.Core.Models.Relics.DustyTome)ModelDb.Relic<MegaCrit.Sts2.Core.Models.Relics.DustyTome>().ToMutable();
            for(int roll=0;roll<32;roll++)
            {
                tome.SetupForPlayer(player);
                Check(tome.AncientCard != null && tome.AncientCard != ace.Id, "Invalid Dusty Tome offer");
            }
        }
        var expected = new Type[] { typeof(CannonBall), typeof(SpitBall), typeof(Borb), typeof(DeathBall), typeof(StarBall), typeof(LolBall) };
        foreach(int count in new[]{2,3,4})
        for(int index=0;index<characters.Length;index++)
        {
            var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun(characters[index],UnlockState.all,(ulong)i)).ToList();
            var run=RunState.CreateForTest(players,seed:"FAMILY"+index);
            typeof(RunManager).GetProperty("CardSelectorStack")!.SetValue(RunManager.Instance, new MegaCrit.Sts2.Core.CardSelection.CardSelectorStack(run));
            foreach(var owner in players)
            {
                var before=owner.Deck.Cards.ToArray();
                var strikes=before.Where(c=>c.Rarity==CardRarity.Basic && c.Tags.Contains(CardTag.Strike) && c.IsTransformable).ToArray();
                var other=before.Except(strikes).ToArray();
                var relic=(FamilyJewels)ModelDb.Relic<FamilyJewels>().ToMutable(); owner.AddRelicInternal(relic);
                relic.AfterObtained().GetAwaiter().GetResult();
                Check(strikes.Length>0 && owner.Deck.Cards.Count==before.Length,"Family deck size changed");
                Check(strikes.All(c=>!owner.Deck.Cards.Contains(c)) && other.All(c=>owner.Deck.Cards.Contains(c)),"Family replaced wrong cards");
                var added=owner.Deck.Cards.Except(before).ToArray();
                Check(added.Length==strikes.Length && added.All(c=>c.GetType()==expected[index] && !c.IsUpgraded && c.Owner==owner),"Family character mapping/owner/upgrade wrong");
                var stable=owner.Deck.Cards.ToArray(); relic.AfterObtained().GetAwaiter().GetResult();
                Check(owner.Deck.Cards.SequenceEqual(stable),"Family no-Strike pickup added cards");
                Check(RelicModel.FromSerializable(relic.ToSerializable()) is FamilyJewels,"Family serialization");
                var ace = (SleeveAce)ModelDb.Relic<SleeveAce>().ToMutable();
                owner.AddRelicInternal(ace);
                ace.AfterObtained().GetAwaiter().GetResult();
                var gift = owner.Deck.Cards.Except(stable).Single();
                Check(owner.Deck.Cards.Count==stable.Length+1 && gift.Owner==owner && !gift.IsUpgraded &&
                    gift.GetType()==aces[index] && !gift.IsAllowedInRun(run), "Ace character reward and eligibility");
            }
        }
        Check(AccessTools.Method(typeof(FamilyJewels),"BallFor").Invoke(null,[null]) is TheBall,"Family fallback not native Ball");
        var powerTypes=new[]{typeof(BallParty),typeof(SplitMyBalls),typeof(BallStimulation),typeof(BallsOfSteel)};
        var seen=new HashSet<Type>();
        for(int seed=0;seed<24;seed++)
        {
            string? baseline=null;
            for(int repeat=0;repeat<2;repeat++)
            {
                var owner=Player.CreateForNewRun<Ironclad>(UnlockState.all,1);
                var ally=Player.CreateForNewRun<Silent>(UnlockState.all,2);
                var run=RunState.CreateForTest([owner,ally],seed:"PACKAGE"+seed);
            typeof(RunManager).GetProperty("CardSelectorStack")!.SetValue(RunManager.Instance, new MegaCrit.Sts2.Core.CardSelection.CardSelectorStack(run));
                var before=owner.Deck.Cards.ToArray(); var allyBefore=ally.Deck.Cards.ToArray();
                var selector=new PackageSelector();
                using var selection=MegaCrit.Sts2.Core.CardSelection.CardSelectorStack.SetTestSelector(selector);
                var relic=(PackageEnhancement)ModelDb.Relic<PackageEnhancement>().ToMutable();owner.AddRelicInternal(relic);
                relic.AfterObtained().GetAwaiter().GetResult();
                var added=owner.Deck.Cards.Except(before).ToArray();
                Check(selector.Selected.Count==2 && added.Length==2 && owner.Deck.Cards.Count==before.Length,"Package did not replace exactly two cards");
                Check(selector.Selected.All(c=>!owner.Deck.Cards.Contains(c)) && before.Except(selector.Selected).All(c=>owner.Deck.Cards.Contains(c)),"Package ignored selection");
                Check(added.All(c=>powerTypes.Contains(c.GetType()) && !c.IsUpgraded && c.Owner==owner),"Package wrong pool/upgrade/owner");
                Check(ally.Deck.Cards.SequenceEqual(allyBefore),"Package changed teammate deck");
                var sequence=string.Join(",",added.Select(c=>c.Id.Entry));
                if(repeat==0)baseline=sequence;else Check(sequence==baseline,"Package nondeterministic RNG");
                foreach(var c in added)seen.Add(c.GetType());
                Check(RelicModel.FromSerializable(relic.ToSerializable()) is PackageEnhancement,"Package serialization");
                foreach(var c in owner.Deck.Cards.Skip(1).ToArray()) c.RemoveFromCurrentPile();
                relic.AfterObtained().GetAwaiter().GetResult();
                Check(owner.Deck.Cards.Count==1 && owner.Deck.Cards.All(c=>!c.IsUpgraded && powerTypes.Contains(c.GetType())),"Package short-deck behavior");
            }
        }
        Check(seen.Count==4,"Package never generated all four Powers");
        foreach(int count in new[]{1,2,3,4})
        {
            var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
            var run=RunState.CreateForTest(players,seed:"ANCIENTPOOLS");
            typeof(RunManager).GetProperty("CardSelectorStack")!.SetValue(RunManager.Instance, new MegaCrit.Sts2.Core.CardSelection.CardSelectorStack(run));
            foreach(var model in new AncientEventModel[]{ModelDb.Event<Tezcatara>(),ModelDb.Event<Orobas>()})
            {
                var ancient=(AncientEventModel)model.ToMutable();
                AccessTools.Property(typeof(EventModel),"Owner").SetValue(ancient,players[0]);
                bool tez=ancient is Tezcatara;
                var pools=new List<EventOption[]>();
                for(int slot=1;slot<=3;slot++)
                {
                    object rawPool = AccessTools.Property(ancient.GetType(),"OptionPool"+slot).GetValue(ancient)!;
                    Check(rawPool is List<EventOption>, $"{ancient.GetType().Name} pool {slot} needs a mutable list, got {rawPool.GetType().Name} with {count} players");
                    var options=((List<EventOption>)rawPool).ToArray();
                    pools.Add(options);
                    Check(options.Count(o=>o.Relic is SleeveAce)==(count>1 && !tez && slot==3 ?1:0),"Ace wrong pool");
                    Check(options.Count(o=>o.Relic is BrokenBranch)==(count>1 && !tez && slot==2 ?1:0),"Broken Branch wrong pool");
                    Check(options.Count(o=>o.Relic is CorruptedCucumber)==(count>1 && tez && slot==1 ?1:0),"Cucumber wrong pool");
                    int custom=options.Count(o=>o.Relic is FamilyJewels or PackageEnhancement);
                    Check(custom==((count>1 && slot==(tez?2:1))?1:0),"Ancient wrong pool or solo leak");
                }
                Check(ancient.AllPossibleOptions.Count(o=>o.Relic is FamilyJewels or PackageEnhancement)==(count>1?1:0),"Ancient compendium option missing/duplicated");
            }
        }
        var disabled = (SpireFriends.SpireFriendsCode.Configuration.SpireFriendsContentSettings)
            ModelDb.Modifier<SpireFriends.SpireFriendsCode.Configuration.SpireFriendsContentSettings>().ToMutable();
        disabled.DisabledContent = "|SleeveAce|";
        var disabledRun = RunState.CreateForTest([Player.CreateForNewRun<Ironclad>(UnlockState.all,1),
            Player.CreateForNewRun<Fool>(UnlockState.all,2)], modifiers:[disabled], seed:"NOACE");
        var noAce = (Orobas)ModelDb.Event<Orobas>().ToMutable();
        AccessTools.Property(typeof(EventModel),"Owner").SetValue(noAce,disabledRun.Players[0]);
        var pool3 = (List<EventOption>)AccessTools.Property(typeof(Orobas),"OptionPool3").GetValue(noAce)!;
        Check(!pool3.Any(o=>o.Relic is SleeveAce),"Disabled Sleeve Ace offered");
        // Exercise the native Add and random selection, not just pool enumeration.
        foreach (int count in new[]{1,2,3,4})
        foreach (var character in characters)
        {
            var party = Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun(
                i == 1 ? character : characters[(i+2)%characters.Length], UnlockState.all, (ulong)i)).ToList();
            var run = RunState.CreateForTest(party,seed:"OROBAS");
            typeof(RunManager).GetProperty("CardSelectorStack")!.SetValue(RunManager.Instance, new MegaCrit.Sts2.Core.CardSelection.CardSelectorStack(run));
            var generate = AccessTools.Method(typeof(Orobas),"GenerateInitialOptions");
            bool seenAce = false;
            for (ulong seed=0; seed<32; seed++)
            {
                var ancient = (Orobas)ModelDb.Event<Orobas>().ToMutable();
                AccessTools.Property(typeof(EventModel),"Owner").SetValue(ancient,party[0]);
                AccessTools.Property(typeof(EventModel),"Rng").SetValue(ancient,new MegaCrit.Sts2.Core.Random.Rng(seed));
                var offers = (List<EventOption>)generate.Invoke(ancient,null)!;
                seenAce |= offers.Any(o=>o.Relic is SleeveAce);
                Check(offers.Count==3 && offers.All(o=>o.Relic!=null), $"Orobas missing relic for {character.Id}, {count} players, seed {seed}");
            }
            Check(seenAce==(count>1), $"Ace availability for {character.Id}");
        }
        // Pool 1 may independently roll the same relic for every seat, but
        // Cucumber must never be duplicated or forced across different rolls.
        {
            var party = new[]{characters[3],characters[1],characters[0],characters[5]}
                .Select((c,i)=>Player.CreateForNewRun(c,UnlockState.all,(ulong)(i+1))).ToList();
            var run = RunState.CreateForTest(party,seed:"TEZPOOL");
            typeof(RunManager).GetProperty("CardSelectorStack")!.SetValue(RunManager.Instance, new MegaCrit.Sts2.Core.CardSelection.CardSelectorStack(run));
            var generate = AccessTools.Method(typeof(Tezcatara),"GenerateInitialOptions");
            foreach(var player in party)
            {
                int hits = 0;
                for(ulong seed=0;seed<32;seed++)
                {
                    var ancient = (Tezcatara)ModelDb.Event<Tezcatara>().ToMutable();
                    AccessTools.Property(typeof(EventModel),"Owner").SetValue(ancient,player);
                    AccessTools.Property(typeof(EventModel),"Rng").SetValue(ancient,new Rng(seed));
                    var offers = (List<EventOption>)generate.Invoke(ancient,null)!;
                    Check(offers.Count==3 && offers.Count(o=>o.Relic is CorruptedCucumber)<=1,"Duplicate or missing Tezcatara offer");
                    if (offers[0].Relic is CorruptedCucumber) hits++;
                }
                Check(hits is >0 and <32,"Cucumber should be possible but not guaranteed");
            }
        }
        // Mirror the native Goopy minimum: only count cards this relic can transform.
        foreach(int count in new[]{1,2,3,4})
        for(int strikeCount=0;strikeCount<=5;strikeCount++)
        {
            var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
            var run=RunState.CreateForTest(players,seed:"FAMILYTHRESHOLD");
            typeof(RunManager).GetProperty("CardSelectorStack")!.SetValue(RunManager.Instance, new MegaCrit.Sts2.Core.CardSelection.CardSelectorStack(run));
            var owner=players[0];
            foreach(var card in owner.Deck.Cards.Where(c=>c.Tags.Contains(CardTag.Strike)).ToArray())card.RemoveFromCurrentPile();
            for(int i=0;i<strikeCount;i++)owner.Deck.AddInternal(run.CreateCard<StrikeIronclad>(owner));
            // A non-Basic Strike must not let a two-Strike deck meet the threshold.
            owner.Deck.AddInternal(run.CreateCard<PommelStrike>(owner));
            var ancient=(Tezcatara)ModelDb.Event<Tezcatara>().ToMutable();
            AccessTools.Property(typeof(EventModel),"Owner").SetValue(ancient,owner);
            var options=(IEnumerable<EventOption>)AccessTools.Property(typeof(Tezcatara),"OptionPool2").GetValue(ancient)!;
            Check(options.Any(o=>o.Relic is FamilyJewels)==(count>1 && strikeCount>=3),"Family minimum Strike threshold incorrect");
        }
        Godot.GD.Print("PASS: Ancient Ball relics: six character mappings, fallback, 2-4 players, native transforms, selected cards, unupgraded seeded Powers, short decks, saves, exact Ancient pools and solo exclusion.");
        } finally { tooltipHarmony.Unpatch(tooltipMethod, HarmonyPatchType.Prefix, tooltipHarmony.Id); }
    }
}
