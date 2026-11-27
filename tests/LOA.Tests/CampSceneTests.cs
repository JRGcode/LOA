using System;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Camp;
using Xunit;

namespace LOA.Tests
{
    /// <summary>U01: the camp screen's scene layout (CampScene), with no game code.</summary>
    public class CampSceneTests : IDisposable
    {
        private readonly CampPack _pack = new CampPack();
        private readonly ScriptTestKit _kit = new ScriptTestKit();

        public void Dispose() => _pack.Dispose();

        private CampService Camp(string content)
        {
            var set = _pack.Load(content);
            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            _kit.World.Gold["main_hero"] = 50000;
            return new CampService(new CampState(), set.CampUpgrades, set.CampPurposes, _kit.World, _kit.Modifiers, _kit.Clock, 84);
        }

        private static string Plain(int count) => string.Concat(Enumerable.Range(0, count).Select(i =>
            $"<Upgrade id=\"a:b{i}\" order=\"{i}\" name=\"{{=a_b{i}}}B{i}\"><Tier gold=\"10\" days=\"1\"><Modifier stat=\"battle_gold\" value=\"0.1\"/></Tier></Upgrade>\n"));

        [Fact]
        public void ABareCampShowsOneFreeSlotAndTheSlotsTheTentOpens()
        {
            var camp = Camp(CampSlotTests.Content);
            var slots = CampScene.Slots(camp, out var hidden);

            Assert.Equal(0, hidden);
            Assert.Equal(3, CampScene.MaxSlots(camp));
            Assert.Equal(new[] { CampSlotKind.Empty, CampSlotKind.Locked, CampSlotKind.Locked }, slots.Select(s => s.Kind));
            Assert.Equal(new[] { 0, 1, 2 }, slots.Select(s => s.UnlockTier));
        }

        [Fact]
        public void BuildingsComeFirstThenFreeThenLockedSlots()
        {
            var camp = Camp(CampSlotTests.Content);
            camp.SetTier("a:tent", 1);
            camp.SetTier("a:wagons", 1);

            var slots = CampScene.Slots(camp, out _);
            Assert.Equal(new[] { CampSlotKind.Building, CampSlotKind.Empty, CampSlotKind.Locked }, slots.Select(s => s.Kind));
            Assert.Equal("a:wagons", slots[0].Upgrade!.Id);
            Assert.Equal(2, slots[2].UnlockTier);
        }

        [Fact]
        public void AFullyBuiltTentLeavesNoLockedSlots()
        {
            var camp = Camp(CampSlotTests.Content);
            camp.SetTier("a:tent", 2);
            camp.SetTier("a:wagons", 1);
            camp.SetTier("a:lodge", 1);

            var slots = CampScene.Slots(camp, out _);
            Assert.Equal(new[] { CampSlotKind.Building, CampSlotKind.Building, CampSlotKind.Empty }, slots.Select(s => s.Kind));
            Assert.Equal(3, CampScene.SlotsAtTier(camp, 2));
            Assert.Equal(2, CampScene.SlotsAtTier(camp, 1));
        }

        [Fact]
        public void TheShippedCampHasAtMostFourSlotsForMoreBuildings()
        {
            // U01: the user asked for 4 slots, fewer than the buildings, so the player has to choose.
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) });
            var camp = new CampService(new CampState(), set.CampUpgrades, set.CampPurposes, _kit.World, _kit.Modifiers, _kit.Clock, 84);
            var central = camp.Central;
            Assert.NotNull(central);

            Assert.Equal(1, CampScene.SlotsAtTier(camp, 0));
            Assert.Equal(4, CampScene.MaxSlots(camp));
            Assert.True(CampScene.MaxSlots(camp) < set.CampUpgrades.Count - 1);
            Assert.True(CampScene.MaxSlots(camp) <= CampScene.Capacity);
        }

        [Fact]
        public void SlotsArePlacedByTheirCentres()
        {
            var camp = Camp(CampSlotTests.Content);
            var first = CampScene.Slots(camp, out _)[0];
            Assert.Equal(180f - CampScene.SlotWidth / 2f, first.X);
            Assert.Equal(190f - CampScene.SlotHeight / 2f, first.Y);
            Assert.Equal(370f, CampScene.CentralX);
        }

        [Fact]
        public void UnplacedListsBuildingsNotInASlotAndNeverTheTent()
        {
            var camp = Camp(CampSlotTests.Content);
            camp.SetTier("a:wagons", 1);
            Assert.Equal(new[] { "a:lodge", "a:chest" }, CampScene.Unplaced(camp).Select(u => u.Id));
        }

        [Fact]
        public void ArtShowsTheBuildingVersionWhileUnderWay()
        {
            var camp = Camp(CampSlotTests.Content);
            var tent = camp.Central!;
            var wagons = camp.FindUpgrade("a:wagons")!;
            Assert.Equal("ModA/Art/tent", CampScene.ArtOf(tent, camp, "X/default"));
            Assert.Equal("X/default", CampScene.ArtOf(wagons, camp, "X/default"));

            Assert.True(camp.StartBuild("a:wagons").Ok);
            Assert.Equal("X/default_building", CampScene.ArtOf(wagons, camp, "X/default"));
            Assert.Equal("ModA/Art/tent", CampScene.ArtOf(tent, camp, "X/default"));
        }

        [Fact]
        public void ACampWithNoTentShowsEveryBuilding()
        {
            var camp = Camp(Plain(3));
            Assert.False(camp.UsesSlots);
            var slots = CampScene.Slots(camp, out var hidden);
            Assert.Equal(0, hidden);
            Assert.All(slots, s => Assert.Equal(CampSlotKind.Building, s.Kind));
            Assert.Equal(3, slots.Count);
        }

        [Fact]
        public void MoreBuildingsThanTheSceneHoldsAreCountedAsHidden()
        {
            var camp = Camp(Plain(CampScene.Capacity + 2));
            var slots = CampScene.Slots(camp, out var hidden);
            Assert.Equal(CampScene.Capacity, slots.Count);
            Assert.Equal(2, hidden);
        }
    }
}
