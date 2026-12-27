using Godot;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Logging;
using SpireFriends.SpireFriendsCode.Relics;

public partial class Runner : Node
{
    private int _checks;
    private void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        _checks++;
    }
    public override void _Ready()
    {
        try
        {
            TestMode.IsOn = true;
            MegaCrit.Sts2.Core.Logging.Logger.GlobalLogLevel = LogLevel.Error;
            foreach (var type in Enum.GetValues<LogType>()) MegaCrit.Sts2.Core.Logging.Logger.logLevelTypeMap[type] = LogLevel.Error;
            typeof(MegaCrit.Sts2.Core.Modding.ModManager).GetProperty("State")!.SetValue(null,
                Enum.Parse(typeof(MegaCrit.Sts2.Core.Modding.ModManager).GetProperty("State")!.PropertyType, "Initialized"));
            ModelDb.Init(); ModelDb.Inject(typeof(TwistedTwig)); ModelDb.Inject(typeof(BrokenBranch)); ModelDb.Inject(typeof(CorruptedCucumber));  ModelDb.Inject(typeof(SquareWatermelon)); ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Enchantments.SoulShared)); ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Configuration.SpireFriendsContentSettings)); ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Events.RelicPotluck)); ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Events.BloodyBallMall));
            ModelDb.Inject(typeof(FamilyJewels)); ModelDb.Inject(typeof(PackageEnhancement)); ModelDb.Inject(typeof(CrustyBagel));
            ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Potions.PowerballCocktail));
            ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Potions.BallInAJar));
            ModelDb.Inject(typeof(FaxMachine)); ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Cards.Borb)); ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Orbs.BallOrb)); ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Cards.DeathBall)); ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Cards.StarBall)); ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Cards.CannonBall));
            ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Cards.SpitBall));
            ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Cards.TeamMedic));
            ModelDb.Inject(typeof(TheBallRelic));
            ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Cards.BallsOfSteel));
            ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Powers.BallsOfSteelPower));
            ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Cards.BallStimulation));
            ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Powers.BallStimulationPower));
            ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Cards.SplitMyBalls));
            ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Powers.SplitMyBallsPower));
            ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Cards.BallParty));
            ModelDb.Inject(typeof(SpireFriends.SpireFriendsCode.Powers.BallPartyPower));
            ModelDb.Inject(typeof(FriendlyFrog));
            ModelDb.Inject(typeof(Tentlet)); ModelDb.Inject(typeof(LootGoblin)); ModelDb.Inject(typeof(LootOni));
            typeof(ModelDb).GetField("_allAbstractModelSubtypes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                .SetValue(null, ModelDb.AllAbstractModelSubtypes.Append(typeof(TwistedTwig)).Append(typeof(BrokenBranch)).Append(typeof(CorruptedCucumber)).Append(typeof(SquareWatermelon)).Append(typeof(SpireFriends.SpireFriendsCode.Enchantments.SoulShared)).Append(typeof(FamilyJewels)).Append(typeof(PackageEnhancement)).Append(typeof(CrustyBagel)).Append(typeof(SpireFriends.SpireFriendsCode.Potions.PowerballCocktail)).Append(typeof(SpireFriends.SpireFriendsCode.Potions.BallInAJar)).Append(typeof(FaxMachine)).Append(typeof(SpireFriends.SpireFriendsCode.Cards.Borb)).Append(typeof(SpireFriends.SpireFriendsCode.Orbs.BallOrb)).Append(typeof(SpireFriends.SpireFriendsCode.Cards.DeathBall)).Append(typeof(SpireFriends.SpireFriendsCode.Cards.StarBall)).Append(typeof(SpireFriends.SpireFriendsCode.Cards.CannonBall)).Append(typeof(SpireFriends.SpireFriendsCode.Cards.SpitBall)).Append(typeof(SpireFriends.SpireFriendsCode.Cards.TeamMedic)).Append(typeof(TheBallRelic)).Append(typeof(SpireFriends.SpireFriendsCode.Cards.BallsOfSteel)).Append(typeof(SpireFriends.SpireFriendsCode.Powers.BallsOfSteelPower)).Append(typeof(FriendlyFrog)).Append(typeof(Tentlet)).Append(typeof(LootGoblin)).Append(typeof(LootOni)).Append(typeof(SpireFriends.SpireFriendsCode.Cards.BallParty)).Append(typeof(SpireFriends.SpireFriendsCode.Powers.BallPartyPower)).Append(typeof(SpireFriends.SpireFriendsCode.Cards.SplitMyBalls)).Append(typeof(SpireFriends.SpireFriendsCode.Powers.SplitMyBallsPower)).Append(typeof(SpireFriends.SpireFriendsCode.Cards.BallStimulation)).Append(typeof(SpireFriends.SpireFriendsCode.Powers.BallStimulationPower)).ToArray());
            MegaCrit.Sts2.Core.Modding.AssemblyInfo.Init();
            MegaCrit.Sts2.Core.Modding.AssemblyInfo.MockTypes = new() { [typeof(TwistedTwig)] = (null, true), [typeof(BrokenBranch)] = (null, true), [typeof(CorruptedCucumber)] = (null, true), [typeof(SquareWatermelon)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Enchantments.SoulShared)] = (null, true), [typeof(FamilyJewels)] = (null, true), [typeof(PackageEnhancement)] = (null, true), [typeof(CrustyBagel)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Potions.PowerballCocktail)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Potions.BallInAJar)] = (null, true), [typeof(FaxMachine)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Cards.Borb)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Orbs.BallOrb)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Cards.DeathBall)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Cards.StarBall)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Cards.CannonBall)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Cards.SpitBall)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Cards.TeamMedic)] = (null, true), [typeof(TheBallRelic)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Cards.BallsOfSteel)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Powers.BallsOfSteelPower)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Cards.BallParty)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Powers.BallPartyPower)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Cards.SplitMyBalls)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Powers.SplitMyBallsPower)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Cards.BallStimulation)] = (null, true), [typeof(SpireFriends.SpireFriendsCode.Powers.BallStimulationPower)] = (null, true), [typeof(FriendlyFrog)] = (null, true), [typeof(Tentlet)] = (null, true), [typeof(LootOni)] = (null, true), [typeof(LootGoblin)] = (null, true) };
            MegaCrit.Sts2.Core.Modding.AssemblyInfo.MockTypes[typeof(SpireFriends.SpireFriendsCode.Events.BloodyBallMall)] = (null, true); MegaCrit.Sts2.Core.Modding.AssemblyInfo.MockTypes[typeof(SpireFriends.SpireFriendsCode.Configuration.SpireFriendsContentSettings)] = (null, true); MegaCrit.Sts2.Core.Modding.AssemblyInfo.MockTypes[typeof(SpireFriends.SpireFriendsCode.Events.RelicPotluck)] = (null, true); var newBatchTypes = new[] { typeof(SpireFriends.SpireFriendsCode.Potions.TheClaw), typeof(SpireFriends.SpireFriendsCode.Cards.SleightOfHand), typeof(SpireFriends.SpireFriendsCode.Cards.TrashCompactor), typeof(SpireFriends.SpireFriendsCode.Cards.LeadByExample), typeof(SpireFriends.SpireFriendsCode.Cards.GreaterReflect), typeof(SpireFriends.SpireFriendsCode.Cards.Ostybound), typeof(SpireFriends.SpireFriendsCode.Powers.OstyboundPower), typeof(SpireFriends.SpireFriendsCode.Cards.EvasionTank), typeof(SpireFriends.SpireFriendsCode.Cards.MinorTeamBuff), typeof(SpireFriends.SpireFriendsCode.Potions.OmnimimicPotion), typeof(SpireFriends.SpireFriendsCode.Potions.MimicPotion), typeof(SpireFriends.SpireFriendsCode.Powers.MimicPower), typeof(Martini), typeof(StrawberryGoblin), typeof(PearOni), typeof(SleeveAce), typeof(SpireFriends.SpireFriendsCode.Cards.TeamTimeWarp), typeof(SpireFriends.SpireFriendsCode.Cards.ShieldWall), typeof(SpireFriends.SpireFriendsCode.Cards.HeartAttack), typeof(SpireFriends.SpireFriendsCode.Cards.ChoicesChoices), typeof(SpireFriends.SpireFriendsCode.Cards.DemesneExpansion), typeof(SpireFriends.SpireFriendsCode.Cards.GrandFestival), typeof(SpireFriends.SpireFriendsCode.Powers.FestivalPower), typeof(SpireFriends.SpireFriendsCode.Powers.ChoicesChoicesPower), typeof(KlinkHammer), typeof(SmithsMallet), typeof(RedSpade), typeof(SpireFriends.SpireFriendsCode.Cards.LolBall) };
            foreach (var type in newBatchTypes) { ModelDb.Inject(type); MegaCrit.Sts2.Core.Modding.AssemblyInfo.MockTypes[type] = (null, true); }
            typeof(ModelDb).GetField("_allAbstractModelSubtypes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                .SetValue(null, ModelDb.AllAbstractModelSubtypes.Concat(newBatchTypes).Distinct().ToArray());
            MegaCrit.Sts2.Core.Multiplayer.Serialization.ModelIdSerializationCache.Init();
            // This isolated harness does not initialize BaseLib's runtime ID-prefix patch.
            Check(ModelDb.Relic<FriendlyFrog>().Id.Entry == "FRIENDLY_FROG", $"Unexpected Friendly Frog model ID: {ModelDb.Relic<FriendlyFrog>().Id.Entry}");
            GD.Print("Model database initialized.");
            int colorlessBonuses = 0;
            var deterministicResults = new Dictionary<string, string>();
            foreach (var character in new CharacterModel[] { ModelDb.Character<Ironclad>(), ModelDb.Character<Silent>(), ModelDb.Character<Defect>(), ModelDb.Character<Necrobinder>(), ModelDb.Character<Regent>() })
            {
                foreach (var room in new[] { RoomType.Monster, RoomType.Elite, RoomType.Boss })
                for (int order = 0; order < 2; order++)
                for (int repeat = 0; repeat < 2; repeat++)
                for (int seed = 0; seed < 10; seed++)
                {
                    var player = Player.CreateForNewRun(character, UnlockState.all, 1);
                    var ally = Player.CreateForNewRun<Ironclad>(UnlockState.all, 2);
                    var run = RunState.CreateForTest([player, ally], seed: "PARTY" + seed);
                    var relic = (FriendlyFrog)ModelDb.Relic<FriendlyFrog>().ToMutable();
                    var candy = (LastingCandy)ModelDb.Relic<LastingCandy>().ToMutable();
                    if (order == 0) { player.AddRelicInternal(relic); player.AddRelicInternal(candy); }
                    else { player.AddRelicInternal(candy); player.AddRelicInternal(relic); }
                    relic.CombatRewardsSeen = 1;
                    candy.CombatRewardsSeen = 1;
                    var options = CardCreationOptions.ForRoom(player, room)
                        .WithFlags(CardCreationFlags.IsCardReward | CardCreationFlags.IsFromCombat);
                    var rewards = CardFactory.CreateForReward(player, 3, options).ToList();
                    Check(rewards.Count == 5, "Expected five choices with both relics: " + rewards.Count);
                    Check(rewards.Select(r => r.Card.Id).Distinct().Count() == 5, "Duplicate card in combined reward");
                    Check(rewards.Last().Card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Bonus was not multiplayer-only");
                    Check(rewards.Last().Card.Pool == character.CardPool || rewards.Last().Card.Pool is ColorlessCardPool, "Bonus from wrong pool");
                    Check(options.CardPools.Count == 1 && options.CardPools.Single() == character.CardPool, "Normal pools changed");
                    Check(rewards.Take(3).All(r => r.Card.Pool == character.CardPool), "Colorless leaked into ordinary slots");
                    if (rewards.Last().Card.Pool is ColorlessCardPool) colorlessBonuses++;
                    if (room == RoomType.Boss) Check(rewards.All(r => r.Card.Rarity == CardRarity.Rare), "Non-rare boss reward");
                    string key = $"{character.GetType().Name}/{room}/{order}/{seed}";
                    string result = string.Join(",", rewards.Select(r => r.Card.Id + ":" + r.Card.CurrentUpgradeLevel));
                    if (repeat == 0) deterministicResults[key] = result;
                    else Check(deterministicResults[key] == result, "Same seed produced different rewards");
                    Check(!relic.TryModifyCardRewardOptionsLate(player, rewards, options), "Bonus applied twice");
                    relic.CombatRewardsSeen = 2;
                    candy.CombatRewardsSeen = 2;
                    var rerolled = CardFactory.CreateForReward(player, 3, options).ToList();
                    Check(rerolled.Any(r => r.ModifyingRelics.Contains(relic)), "Bonus lost on reroll after counter advanced");
                    var nextOptions = CardCreationOptions.ForRoom(player, RoomType.Monster).WithFlags(CardCreationFlags.IsCardReward | CardCreationFlags.IsFromCombat);
                    var nextRewards = CardFactory.CreateForReward(player, 3, nextOptions).ToList();
                    Check(nextRewards.All(r => !r.ModifyingRelics.Contains(relic)), "Bonus on non-triggering combat");
                    var restored = (FriendlyFrog)RelicModel.FromSerializable(relic.ToSerializable());
                    Check(restored.CombatRewardsSeen == 2, "Counter did not survive save serialization");

                    // Non-triggering rewards must also keep their eligibility on reroll.
                    relic.CombatRewardsSeen = 3;
                    Check(!relic.TryModifyCardRewardOptionsLate(player, nextRewards, nextOptions), "Inactive reward became active on reroll");
                    var emptyOptions = CardCreationOptions.ForRoom(player, room)
                        .WithFlags(CardCreationFlags.IsCardReward | CardCreationFlags.IsFromCombat).WithFilter(_ => false);
                    Check(!relic.TryModifyCardRewardOptionsLate(player, new(), emptyOptions), "Empty pool should not add a card");
                    var eventOptions = CardCreationOptions.ForNonCombatWithDefaultOdds([character.CardPool]).WithFlags(CardCreationFlags.IsCardReward);
                    Check(!relic.TryModifyCardRewardOptionsLate(player, new(), eventOptions), "Bonus applied outside combat");
                    Check(!relic.TryModifyCardRewardOptionsLate(ally, new(), options), "Relic modified teammate reward");

                    // Exercise the actual saved counter hook, without showing any screens.
                    var set = new RewardsSet(player);
                    relic.BeforeCombatRewardOffered(set, null!).GetAwaiter().GetResult();
                    Check(relic.CombatRewardsSeen == 3, "Counter advanced with no card reward");
                    set.Rewards.Add(new CardReward(nextOptions, 3, player));
                    set.Rewards.Add(new CardReward(nextOptions, 3, player));
                    relic.BeforeCombatRewardOffered(set, null!).GetAwaiter().GetResult();
                    Check(relic.CombatRewardsSeen == 4, "Multiple reward packs advanced counter more than once");
                }
                GD.Print("PASS: " + character.GetType().Name);
            }
            Check(colorlessBonuses > 0, "No colorless multiplayer cards were generated");
            var solo = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
            var soloRun = RunState.CreateForTest([solo], seed: "SOLO");
            Check(!ModelDb.Relic<FriendlyFrog>().IsAllowed(soloRun), "Relic offered in singleplayer");
            GD.Print($"Colorless multiplayer bonuses: {colorlessBonuses}");
            CheckGroupedRarity();
            CheckMending(); CheckLootGoblin(); CheckLootOni(); CheckLootOniUndo(); CheckChestRounds114(); CheckBallParty(); CheckSplitMyBalls(); CheckBallStimulation(); CheckBallStimulationText(); CheckBallsOfSteel(); CheckTheBallRelic(); CheckMimic(); CheckTeamMedic(); CheckSpitBall(); CheckCannonBall(); CheckStarBall(); CheckDeathBall(); CheckBorb(); CheckFax(); CheckBallItems(); CheckSleeveAceText(); CheckAncientSparkles(); CheckBloodyBallMall(); CheckRelicPotluck(); CheckContentConfiguration(); CheckKlinkHammer(); CheckSmithsMallet(); CheckLolBall(); CheckRedSpade(); CheckSquareWatermelon(); CheckTeamTimeWarp(); CheckShieldWall(); CheckHeartAttack(); CheckChoicesChoices(); CheckDemesneExpansion(); CheckGrandFestival(); CheckLateLoot(); CheckCampfireSounds(); CheckMartini(); CheckMinorTeamBuff(); CheckEvasionTank(); CheckOstybound(); CheckGreaterReflect(); CheckLeadByExample(); CheckTrashCompactor(); CheckSleightOfHand();
            if (System.Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
                foreach (var image in new[] { "potions/the_claw", "potions/big/the_claw", "potions/the_claw_outline", "potions/omnimimic_potion", "potions/omnimimic_potion_outline", "potions/big/omnimimic_potion", "potions/mimic_potion", "potions/mimic_potion_outline", "potions/big/mimic_potion", "relics/broken_branch", "relics/big/broken_branch" })
                    Check(GD.Load<Texture2D>("res://SpireFriends/images/" + image + ".png") != null, image);
            GD.Print($"PASS: {_checks} checks");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PrintErr(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private void CheckGroupedRarity()
    {
        var character = ModelDb.Character<Ironclad>();
        var candidate = character.CardPool.AllCards.First(c =>
            c.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly && c.Rarity == CardRarity.Uncommon);
        var rarityField = typeof(CardModel).GetField("<Rarity>k__BackingField",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

        // Change one eligible card's rarity in the isolated test process to
        // simulate the lone-Common mod case. Its probability must not jump.
        string[] Sample()
        {
            var results = new List<string>();
            for (int seed = 0; seed < 1000; seed++)
            {
                var p = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
                var ally = Player.CreateForNewRun<Silent>(UnlockState.all, 2);
                _ = RunState.CreateForTest([p, ally], seed: "GROUPED" + seed);
                var relic = (FriendlyFrog)ModelDb.Relic<FriendlyFrog>().ToMutable();
                p.AddRelicInternal(relic);
                relic.CombatRewardsSeen = 1;
                var options = CardCreationOptions.ForRoom(p, RoomType.Monster)
                    .WithFlags(CardCreationFlags.IsCardReward | CardCreationFlags.IsFromCombat);
                var cards = new List<CardCreationResult>();
                Check(relic.TryModifyCardRewardOptionsLate(p, cards, options), "Grouped bonus missing");
                results.Add(cards.Single().Card.Id.ToString());
            }
            return results.ToArray();
        }

        var vanilla = Sample();
        try
        {
            rarityField.SetValue(candidate, CardRarity.Common);
            var withCommon = Sample();
            Check(vanilla.SequenceEqual(withCommon), "Changing an Uncommon to Common changed its selection probability");
            int commonCount = withCommon.Count(id => id == candidate.Id.ToString());
            Check(commonCount > 30 && commonCount < 150, "A lone Common dominated the bonus pool");
            GD.Print($"PASS: no-Common and lone-Common pools produced identical 1,000-seed results; lone Common selected {commonCount}/1000 times.");
        }
        finally
        {
            rarityField.SetValue(candidate, CardRarity.Uncommon);
        }
    }
}


