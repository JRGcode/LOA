using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Spawning;
using LOA.Systems.Contracts;
using LOA.Systems.Prestige;
using Xunit;

namespace LOA.Tests
{
    /// <summary>The notes batch after C25: clear_hideout, war, transport and escort_person contracts.</summary>
    public class ContractKindTests : IDisposable
    {
        private const string Hideout = "<Contract id=\"a:hideout\" type=\"clear_hideout\" days=\"10\" title=\"{=a_t}At {TARGET}\" description=\"{=a_d}D\">"
            + "<Tier level=\"1\" gold=\"900\" prestige=\"90\" relation=\"6\" failRelation=\"-4\"/></Contract>";

        private const string War = "<Contract id=\"a:war\" type=\"war\" goal=\"win_battles\" days=\"30\" title=\"{=a_t}Against {TARGET}\" description=\"{=a_d}D\">"
            + "<Tier level=\"1\" gold=\"3000\" prestige=\"300\" relation=\"8\" failRelation=\"-5\" parties=\"2\"/></Contract>";

        private const string WarRaid = "<Contract id=\"a:raid\" type=\"war\" goal=\"raid_villages\" days=\"30\" title=\"{=a_t}Burn {TARGET}\" description=\"{=a_d}D\">"
            + "<Tier level=\"1\" gold=\"3000\" prestige=\"300\" relation=\"8\" failRelation=\"-5\" parties=\"1\"/></Contract>";

        private const string Patron = "<Contract id=\"a:patron\" type=\"war\" goal=\"score\" days=\"45\" title=\"{=a_t}For {GIVER}\" description=\"{=a_d}D\">"
            + "<Tier level=\"1\" gold=\"3000\" prestige=\"300\" relation=\"10\" failRelation=\"-8\" parties=\"6\"/></Contract>";

        private const string Transport = "<Contract id=\"a:transport\" type=\"transport\" givers=\"notable\" days=\"20\" title=\"{=a_t}To {TARGET}\" description=\"{=a_d}D\">"
            + "<Tier level=\"1\" gold=\"500\" prestige=\"30\" relation=\"5\" failRelation=\"-5\"/></Contract>";

        private const string Vip = "<Contract id=\"a:vip\" type=\"escort_person\" givers=\"notable\" days=\"20\" title=\"{=a_t}To {TARGET}\" description=\"{=a_d}D\">"
            + "<Tier level=\"1\" gold=\"600\" prestige=\"50\" relation=\"6\" failRelation=\"-6\"/></Contract>";

        private readonly ContractPack _pack = new ContractPack();
        private readonly FakePartyWorld _parties = new FakePartyWorld();
        private readonly FakeContractWorld _world = new FakeContractWorld();
        private readonly FakeContractJournal _journal = new FakeContractJournal();
        private readonly FakeClock _clock = new FakeClock();
        private readonly SpawnRegistry _registry = new SpawnRegistry();
        private readonly ContractState _state = new ContractState();
        private readonly PrestigeStore _prestige = new PrestigeStore();
        private readonly ModifierService _modifiers;
        private readonly List<ContractEnd> _ends = new List<ContractEnd>();
        private ContentSet _set = null!;
        private int _seed = 5;

        public ContractKindTests()
        {
            _modifiers = new ModifierService(_clock);
            _state.Ended += e => _ends.Add(e);

            _world.Notables["town_b"] = new List<string> { "notable_b" };
            _world.Notables["town_c"] = new List<string> { "notable_c" };
            _world.Positions["town_b"] = new MapPoint(20, 0);
            _world.Positions["town_c"] = new MapPoint(400, 0);
            _world.Lords["town_a"] = "lord_a";

            // A hideout near town_a and one far from it.
            _world.Positions["hideout_near"] = new MapPoint(30, 0);
            _world.Positions["hideout_far"] = new MapPoint(300, 0);
        }

        public void Dispose() => _pack.Dispose();

        private void Use(string body)
        {
            _set = _pack.Load(body);
            Assert.True(_set.ErrorCount == 0, string.Join(Environment.NewLine, _set.Issues));
        }

        private PartySpawner Spawner() => new PartySpawner(_registry, _set.Spawns, _parties, new SeededRandom(11), _clock);

        private ContractService Service() =>
            new ContractService(_state, _set.Contracts, _world, _journal, Spawner(), _prestige, _modifiers, new SeededRandom(_seed++), _clock, null);

        private ActiveContract Start(string id)
        {
            var result = Service().StartDirect(id, 1, "town_a");
            Assert.True(result.Ok, result.Error);
            return result.Contract!;
        }

        // Loading

        [Fact]
        public void TheNewKindsLoadWithTheirTargets()
        {
            Use(Hideout + "\n" + War + "\n" + Transport + "\n" + Vip);

            var hideout = _set.Contracts.Find("a:hideout")!;
            Assert.Equal(ContractType.Hideout, hideout.Type);
            Assert.Equal(ContractTarget.Hideout, hideout.Target);
            Assert.False(hideout.SpawnsParties);

            var war = _set.Contracts.Find("a:war")!;
            Assert.Equal(ContractType.War, war.Type);
            Assert.Equal(ContractTarget.Faction, war.Target);
            Assert.Equal(WarGoal.WinBattles, war.Goal);
            Assert.Equal(2, war.Tier(1)!.MinParties);

            Assert.Equal(ContractTarget.FactionTown, _set.Contracts.Find("a:transport")!.Target);
            Assert.Equal(ContractType.Vip, _set.Contracts.Find("a:vip")!.Type);
            Assert.Equal(ContractTarget.FactionTown, _set.Contracts.Find("a:vip")!.Target);
        }

        [Theory]
        [InlineData("type=\"war\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"1\"/>")]
        [InlineData("type=\"war\" goal=\"conquer\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"1\"/>")]
        [InlineData("type=\"transport\" goal=\"win_battles\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\"/>")]
        [InlineData("type=\"clear_hideout\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\"/>")]
        [InlineData("type=\"escort_person\" target=\"village\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\"/>")]
        public void BadNewKindsAreSkipped(string rest)
        {
            var set = _pack.Load("<Contract id=\"a:bad\" " + rest + "</Contract>");

            Assert.True(set.ErrorCount > 0);
            Assert.Null(set.Contracts.Find("a:bad"));
        }

        [Fact]
        public void WarContractsAreGivenByLords()
        {
            Use(War);

            Assert.Equal(ContractGivers.Lord, _set.Contracts.Find("a:war")!.Givers);
        }

        // Hideouts

        [Fact]
        public void AHideoutContractIsOnlyPostedWithBanditsNearby()
        {
            Use(Hideout);

            _world.Hideouts.Add("hideout_far");
            Assert.Empty(Service().Refresh("town_a"));

            _world.Hideouts.Add("hideout_near");
            var offer = Assert.Single(Service().Refresh("town_a"));
            Assert.Equal("hideout_near", offer.TargetId);
        }

        [Fact]
        public void TakingAHideoutContractRevealsItAndWinningThereSucceeds()
        {
            Use(Hideout);
            _world.Hideouts.Add("hideout_near");

            var contract = Start("a:hideout");

            Assert.Equal("hideout_near", contract.TargetId);
            Assert.Contains("hideout_near", _world.Revealed);

            Service().OnHideoutWon("hideout_far");
            Assert.Empty(_ends);

            Service().OnHideoutWon("hideout_near");
            Assert.Equal(ContractOutcome.Succeeded, Assert.Single(_ends).Outcome);
            // Won at once: an exceptional success, 900 × 1.5.
            Assert.Equal(1350, _world.Gold);
        }

        [Fact]
        public void AHideoutContractIsCancelledWhenTheBanditsLeave()
        {
            Use(Hideout);
            _world.Hideouts.Add("hideout_near");
            Start("a:hideout");

            _world.Hideouts.Clear();
            Service().DailyTick();

            Assert.Equal(ContractOutcome.Cancelled, Assert.Single(_ends).Outcome);
        }

        // War

        [Fact]
        public void AWarContractNeedsAnEnemyKingdom()
        {
            Use(War);

            Assert.False(Service().StartDirect("a:war", 1, "town_a").Ok);

            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };
            Assert.Equal("kingdom_x", Start("a:war").TargetId);
        }

        [Fact]
        public void AnIndependentCompanyGoesToWarAndMakesPeaceWhenItEnds()
        {
            Use(War);
            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };

            var contract = Start("a:war");

            Assert.Contains("kingdom_x", _world.PlayerWars);
            Assert.Equal(ContractService.WarExtra, contract.Extra);

            Assert.Equal(1, Service().OnWarDeed(WarGoal.WinBattles, "kingdom_x"));
            Assert.Empty(_ends);
            Assert.Equal(0, Service().OnWarDeed(WarGoal.RaidVillages, "kingdom_x"));
            Assert.Equal(0, Service().OnWarDeed(WarGoal.WinBattles, "kingdom_y"));
            Service().OnWarDeed(WarGoal.WinBattles, "kingdom_x");

            Assert.Equal(ContractOutcome.Succeeded, Assert.Single(_ends).Outcome);
            Assert.DoesNotContain("kingdom_x", _world.PlayerWars);
        }

        [Fact]
        public void AnotherWarContractOnTheSameKingdomKeepsTheWarGoing()
        {
            Use(War + "\n" + WarRaid);
            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };

            var first = Start("a:war");
            var second = Start("a:raid");
            Assert.Equal(ContractService.WarExtra, first.Extra);

            Service().OnWarDeed(WarGoal.WinBattles, "kingdom_x");
            Service().OnWarDeed(WarGoal.WinBattles, "kingdom_x");

            Assert.Contains("kingdom_x", _world.PlayerWars);
            Assert.Equal(ContractService.WarExtra, second.Extra);

            Service().OnWarDeed(WarGoal.RaidVillages, "kingdom_x");
            Assert.DoesNotContain("kingdom_x", _world.PlayerWars);
        }

        [Fact]
        public void APlayerInAKingdomIsOnlyOfferedItsOwnWarsAndDeclaresNothing()
        {
            Use(War);
            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };
            _world.PlayerInKingdom = true;

            Assert.False(Service().StartDirect("a:war", 1, "town_a").Ok);

            _world.PlayerWars.Add("kingdom_x");
            var contract = Start("a:war");
            Assert.Null(contract.Extra);

            Service().OnWarDeed(WarGoal.WinBattles, "kingdom_x");
            Service().OnWarDeed(WarGoal.WinBattles, "kingdom_x");
            Assert.Contains("kingdom_x", _world.PlayerWars);
        }

        [Fact]
        public void AWarContractIsCancelledWhenTheWarEnds()
        {
            Use(War);
            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };
            Start("a:war");

            _world.Enemies["town_a"].Clear();
            Service().DailyTick();

            Assert.Equal(ContractOutcome.Cancelled, Assert.Single(_ends).Outcome);
            Assert.DoesNotContain("kingdom_x", _world.PlayerWars);
        }

        // Transport and escort_person

        [Fact]
        public void LongTransportCanCrossABorderWhenThereAreNoLocalMarkets()
        {
            Use(Transport.Replace("days=\"20\"", "days=\"20\" longRoutes=\"true\""));
            _world.BlockedRoutes.Add(("town_a", "town_b"));

            var contract = Start("a:transport");

            Assert.Empty(_world.FactionTowns("town_a"));
            Assert.Equal("town_c", contract.TargetId);
            Assert.Equal(34d, contract.DueDay - contract.StartDay);
            Assert.Equal(1, Service().OnArrived("town_c"));
        }

        [Fact]
        public void TransportGoesToAnotherTownOfTheFactionAndSucceedsOnArrival()
        {
            Use(Transport);

            Assert.False(Service().StartDirect("a:transport", 1, "town_a").Ok);

            _world.Kin["town_a"] = new List<string> { "town_a", "town_c" };
            var contract = Start("a:transport");
            Assert.Equal("town_c", contract.TargetId);

            Assert.Equal(0, Service().OnArrived("town_b"));
            Assert.Equal(1, Service().OnArrived("town_c"));
            Assert.Equal(ContractOutcome.Succeeded, Assert.Single(_ends).Outcome);
        }

        [Fact]
        public void AnEscortedPersonJoinsAndLeavesWhenTheyArrive()
        {
            Use(Vip);
            _world.Kin["town_a"] = new List<string> { "town_c" };

            var contract = Start("a:vip");

            Assert.Equal("vip_1", contract.Extra);
            Assert.Equal(new[] { "vip_1" }, Service().VipIds());

            Assert.Equal(1, Service().OnArrived("town_c"));
            Assert.Equal(ContractOutcome.Succeeded, Assert.Single(_ends).Outcome);
            Assert.Contains("vip_1", _world.RemovedVips);
            Assert.Empty(Service().VipIds());
        }

        [Fact]
        public void AnEscortFailsWhenThePersonLeavesTheParty()
        {
            Use(Vip);
            _world.Kin["town_a"] = new List<string> { "town_c" };
            Start("a:vip");

            _world.Vips.Clear();
            Assert.Equal(0, Service().OnArrived("town_c"));
            Service().DailyTick();

            Assert.Equal(ContractOutcome.Failed, Assert.Single(_ends).Outcome);
            Assert.Contains("vip_1", _world.RemovedVips);
        }

        [Fact]
        public void AnEscortIsNotStartedWhenNoPersonCanBeMade()
        {
            Use(Vip);
            _world.Kin["town_a"] = new List<string> { "town_c" };
            _world.CanMakeVip = false;

            Assert.False(Service().StartDirect("a:vip", 1, "town_a").Ok);
            Assert.Empty(_state.Active);
        }

        // Clan leaders' letters (batch 2 note 12)

        [Fact]
        public void AClanLeaderWritesOnlyWhenTheyTrustThePlayer()
        {
            Use(Patron);
            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };

            Assert.Null(Service().FindPatron());

            _world.Relations["lord_a"] = ContractService.PatronRelation;
            var offer = Service().FindPatron();
            Assert.NotNull(offer);
            Assert.Equal("lord_a", offer!.GiverId);
            Assert.Equal("town_a", offer.TownId);
            Assert.Equal("kingdom_x", offer.TargetId);
            Assert.Equal(6, offer.Parties);

            _world.Relations["lord_a"] = 0;
            _prestige.Load(ContractService.PatronPrestige);
            Assert.NotNull(Service().FindPatron());

            // A company in a kingdom fights its kingdom's wars, and no one else hires it.
            _world.PlayerInKingdom = true;
            Assert.Null(Service().FindPatron());
        }

        [Fact]
        public void ScoreWorkIsNeverPostedByTheDailyRoll()
        {
            Use(Patron + "\n" + War);
            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };

            for (var i = 0; i < 5; i++)
            {
                Service().FillBoards("town_a");
            }

            Assert.NotEmpty(_state.Offers);
            Assert.DoesNotContain(_state.Offers, o => o.TemplateId == "a:patron");
        }

        [Fact]
        public void EveryDeedAddsWarScoreUntilTheContractIsDone()
        {
            Use(Patron);
            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };
            var offer = Service().FindPatron("lord_a");
            var result = Service().AcceptPatron(offer!);
            Assert.True(result.Ok, result.Error);
            var contract = result.Contract!;
            Assert.Contains("kingdom_x", _world.PlayerWars);

            Assert.Equal(1, Service().OnWarDeed(WarGoal.CaptureLords, "kingdom_x"));
            Assert.Equal(3, contract.Defeated);
            Service().OnWarDeed(WarGoal.RaidVillages, "kingdom_x");
            Assert.Equal(4, contract.Defeated);
            Assert.Equal(0, Service().OnWarDeed(WarGoal.WinBattles, "kingdom_y"));
            Assert.Empty(_ends);

            Service().OnWarDeed(WarGoal.WinBattles, "kingdom_x");
            Assert.Equal(6, contract.Defeated);
            Assert.Equal(ContractOutcome.Succeeded, Assert.Single(_ends).Outcome);
            Assert.DoesNotContain("kingdom_x", _world.PlayerWars);
        }

        [Fact]
        public void LettersWaitForTheCooldownAndItSurvivesASave()
        {
            Use(Patron);
            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };
            _prestige.Load(ContractService.PatronPrestige);

            ContractOffer? letter = null;
            for (var day = 0; day < 300 && letter == null; day++)
            {
                _clock.Now += 1;
                letter = Service().PatronDaily();
            }

            Assert.NotNull(letter);
            Assert.Equal(_clock.Now, _state.LastPatronDay);

            for (var day = 1; day < ContractService.PatronCooldownDays; day++)
            {
                _clock.Now += 1;
                for (var roll = 0; roll < 20; roll++)
                {
                    Assert.Null(Service().PatronDaily());
                }
            }

            var loaded = new ContractState();
            Assert.Equal(0, loaded.Load(_state.Save()));
            Assert.Equal(_state.LastPatronDay, loaded.LastPatronDay);
            Assert.Null(new ContractState().LastPatronDay);
        }

        // Batch 5: a clan leader's score work goes on their town's board, not in a letter pop-up.

        [Fact]
        public void AClanLeaderPostsScoreWorkOnTheirTownsBoard()
        {
            Use(Patron);
            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };
            _prestige.Load(ContractService.PatronPrestige);

            ContractOffer? posted = null;
            for (var day = 0; day < 300 && posted == null; day++)
            {
                _clock.Now += 1;
                posted = Service().PatronDaily();
            }

            Assert.NotNull(posted);
            Assert.StartsWith(ContractService.OfferIdPrefix, posted!.Id);
            Assert.Same(posted, Assert.Single(Service().Board("town_a")));
            Assert.Equal("lord_a", posted.GiverId);
            Assert.True(Service().IsPatronOffer(posted));

            var result = Service().Accept(posted.Id);
            Assert.True(result.Ok, result.Error);
            Assert.Contains("kingdom_x", _world.PlayerWars);
            Assert.Empty(_state.Offers);
        }

        [Fact]
        public void PostedScoreWorkLapsesWhenTheCompanyJoinsAKingdom()
        {
            Use(Patron);
            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };
            var offer = Service().PostPatron("lord_a");
            Assert.NotNull(offer);
            Assert.Single(Service().Board("town_a"));

            _world.PlayerInKingdom = true;
            Assert.Empty(Service().Board("town_a"));
        }

        [Fact]
        public void PostedScoreWorkLapsesLikeAnyOffer()
        {
            Use(Patron);
            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };
            Assert.NotNull(Service().PostPatron("lord_a"));

            _clock.Now += ContractService.OfferDays;
            Assert.Empty(Service().Board("town_a"));
        }

        [Fact]
        public void NoRivalTakesScoreWorkAndATownListsItOnce()
        {
            Use(Patron);
            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };
            var offer = Service().PostPatron("lord_a");

            Assert.False(Service().TakeByRival(offer!.Id));
            Assert.Null(Service().PostPatron("lord_a"));
            Assert.Single(_state.Offers);
        }

        [Fact]
        public void AFullBoardGetsNoScoreWorkUnlessTheConsoleAsks()
        {
            Use(Patron + "\n" + War);
            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };
            _prestige.Load(ContractService.PatronPrestige);
            for (var i = 0; i < ContractService.MaxOffersPerTown; i++)
            {
                _state.AddOffer(new ContractOffer("loa_offer_full" + i, "town_a", "a:war", 1, "lord_a", "kingdom_x", 2, _clock.Now));
            }

            Assert.Equal(ContractService.MaxOffersPerTown, Service().Board("town_a").Count);
            Assert.Null(Service().FindPatron());
            Assert.NotNull(Service().PostPatron("lord_a"));
        }

        // Saving

        [Fact]
        public void TheEscortedPersonAndTheWarFlagSurviveASave()
        {
            Use(Vip + "\n" + War);
            _world.Kin["town_a"] = new List<string> { "town_c" };
            _world.Enemies["town_a"] = new List<string> { "kingdom_x" };
            var vip = Start("a:vip");
            var war = Start("a:war");

            var loaded = new ContractState();
            loaded.Load(_state.Save());

            Assert.Equal("vip_1", loaded.Find(vip.Id)!.Extra);
            Assert.Equal(ContractService.WarExtra, loaded.Find(war.Id)!.Extra);
        }

        [Fact]
        public void TheShippedContractsIncludeEveryNewKind()
        {
            var xml = System.IO.File.ReadAllText(ShippedContractsPath());
            foreach (var type in new[] { "clear_hideout", "war", "transport", "escort_person" })
            {
                Assert.Contains("type=\"" + type + "\"", xml);
            }

            foreach (var goal in new[] { "capture_lords", "win_battles", "raid_villages" })
            {
                Assert.Contains("goal=\"" + goal + "\"", xml);
            }
        }

        private static string ShippedContractsPath()
        {
            var dir = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "LOA.sln")))
            {
                dir = dir.Parent;
            }

            Assert.NotNull(dir);
            return System.IO.Path.Combine(dir!.FullName, "src", "LOA.Content", "ModuleData", "LOA", "contracts", "contracts.xml");
        }
    }
}
