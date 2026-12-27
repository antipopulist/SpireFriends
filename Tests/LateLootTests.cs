using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Patches;
using SpireFriends.SpireFriendsCode.Relics;
using SpireFriends.SpireFriendsCode.RestSite;

public partial class Runner
{
    private sealed class LootMap : ActMap
    {
        public override MapPoint BossMapPoint { get; } = new(0, 4);
        public override MapPoint StartingMapPoint { get; } = new(0, 0);
        protected override MapPoint[,] Grid { get; } = {
            { new(0,0), new(0,1) { PointType = MapPointType.Treasure },
              new(0,2) { PointType = MapPointType.Treasure }, new(0,3) { PointType = MapPointType.Unknown } }
        };
    }

    private void CheckLateLoot()
    {
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
        {
            foreach (string id in new[] { "strawberry_goblin", "pear_oni" })
                foreach (string image in new[] { id, id + "_outline", "big/" + id })
                    Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/relics/" + image + ".png") != null,
                        "Missing late loot art " + image);
        }
        var canCopy = AccessTools.Method(typeof(ReplicateRestSiteOption), "CanCopy");
        foreach (int row in new[] { 1, 2, 3 })
        {
            var p = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
            var ally = Player.CreateForNewRun<Silent>(UnlockState.all, 2);
            var run = RunState.CreateForTest([p, ally], seed: "LATELOOT");
            run.CurrentActIndex = run.Acts.Count - 1;
            run.Map = new LootMap();
            run.AddVisitedMapCoord(new MapCoord(0, row));
            var hp = p.Creature.MaxHp;
            var goblin = RelicCmd.Obtain<LootGoblin>(p).GetAwaiter().GetResult();
            Check((goblin is StrawberryGoblin) == (row >= 2) && p.Creature.MaxHp == hp + (row >= 2 ? 7 : 0), "Strawberry timing or HP");
            var oni = RelicCmd.Obtain<LootOni>(p).GetAwaiter().GetResult();
            Check((oni is PearOni) == (row >= 2) && p.Creature.MaxHp == hp + (row >= 2 ? 17 : 0), "Pear timing or HP");
            Check(LootGoblinRules.HasGoblin(p) && LootOniRules.HasOni(p), "Lost chest bonuses");
            Check(!ModelDb.Relic<StrawberryGoblin>().IsAllowed(run) && !ModelDb.Relic<PearOni>().IsAllowed(run), "Fruit leaked into rewards");
            foreach (var relic in new RelicModel[] { goblin, oni })
                Check(RelicModel.FromSerializable(relic.ToSerializable()).Id == relic.Id, "Fruit save roundtrip");
            ally.AddRelicInternal((row == 1 ? (RelicModel)ModelDb.Relic<StrawberryGoblin>() : ModelDb.Relic<LootGoblin>()).ToMutable());
            ally.AddRelicInternal((row == 1 ? (RelicModel)ModelDb.Relic<PearOni>() : ModelDb.Relic<LootOni>()).ToMutable());
            foreach (var relic in ally.Relics.Where(r => r is LootGoblin or LootOni))
                Check(!(bool)canCopy.Invoke(null, [p, relic])!, "Red Spade allowed both forms");
            if (row == 1)
            {
                var tester = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
                RunState.CreateForTest([tester, Player.CreateForNewRun<Silent>(UnlockState.all, 2)], seed: "FRUIT");
                var start = tester.Creature.MaxHp;
                // BaseLib adds SPIREFRIENDS- and populates pools only in the actual game.
                foreach (var model in new RelicModel[] { ModelDb.Relic<StrawberryGoblin>(), ModelDb.Relic<PearOni>() })
                {
                    Check(model.Id.Entry == (model is StrawberryGoblin ? "STRAWBERRY_GOBLIN" : "PEAR_ONI"), "Console ID");
                    RelicCmd.Obtain(model.ToMutable(), tester).GetAwaiter().GetResult();
                }
                Check(tester.Creature.MaxHp == start + 17, "Console forms before final chest");
            }
            var before = p.Creature.MaxHp;
            run.AddVisitedMapCoord(new MapCoord(0,3));
            Check(ReferenceEquals(RelicCmd.Obtain<LootOni>(p).GetAwaiter().GetResult(), oni)
                && p.Creature.MaxHp == before, "Duplicate paid out twice or original changed retroactively");
        }
    }
}
