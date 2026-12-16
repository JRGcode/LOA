using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Systems.Bands;
using LOA.Systems.NpcAdventurers;
using Xunit;

namespace LOA.Tests
{
    /// <summary>A map on a line: towns and parties have an x position, and distance is the gap between them.</summary>
    internal sealed class FakeNpcWorld : INpcWorld
    {
        public sealed class Party
        {
            public float X;
            public string? Town;
            public int Men;
            public string? GoingTo;
            public bool Following;
            public bool Locked;
            public readonly List<(string Troop, int Count)> Added = new List<(string, int)>();
            public readonly Dictionary<string, int> Troops = new Dictionary<string, int>(StringComparer.Ordinal);
        }

        public readonly Dictionary<string, float> Towns = new Dictionary<string, float>(StringComparer.Ordinal)
        {
            ["town_a"] = 0, ["town_b"] = 30, ["town_c"] = 90, ["town_d"] = 400,
        };

        public readonly Dictionary<string, Party> Parties = new Dictionary<string, Party>(StringComparer.Ordinal);
        public readonly Dictionary<string, string> HeroParty = new Dictionary<string, string>(StringComparer.Ordinal);
        public readonly Dictionary<string, int> HeroGold = new Dictionary<string, int>(StringComparer.Ordinal);
        public readonly HashSet<string> DeadHeroes = new HashSet<string>(StringComparer.Ordinal);
        public readonly List<string> Removed = new List<string>();
        public readonly Dictionary<string, float> Renown = new Dictionary<string, float>(StringComparer.Ordinal);
        public NpcSpawnSpec? LastSpec;
        public string? CreateFails;
        private int _next = 1;

        public int PlayerGold { get; set; } = 5000;

        // ---- Sponsored companies ----
        public readonly List<SponsorCandidate> Candidates = new List<SponsorCandidate>();
        public readonly List<string> Unlocked = new List<string>();
        public bool PartyRoom { get; set; } = true;
        public string? Picks;
        public int Asked;

        public IReadOnlyList<SponsorCandidate> SponsorCandidates() => Candidates.ToList();

        public bool ClanHasPartyRoom => PartyRoom;

        public NpcCreated? CreateSponsored(string heroId, NpcSpawnSpec spec, out string reason)
        {
            LastSpec = spec;
            if (CreateFails != null)
            {
                reason = CreateFails;
                return null;
            }

            var party = "party_s_" + heroId;
            Parties[party] = new Party { Town = "town_a", Men = spec.Troops.Count > 0 ? spec.Troops.Sum(t => t.Count) : spec.DefaultMen };
            foreach (var troop in spec.Troops)
            {
                Parties[party].Troops[troop.TroopId] = troop.Count;
            }

            HeroParty[heroId] = party;
            HeroGold[heroId] = Gold(heroId) + spec.Gold;
            Candidates.RemoveAll(c => c.HeroId == heroId);
            reason = string.Empty;
            return new NpcCreated(heroId, "player_clan", party, spec.CultureId ?? "empire");
        }

        public void Unlock(string partyId) => Unlocked.Add(partyId);

        public string PartyName(string partyId) => "Party " + partyId;

        public void AskSponsor(IReadOnlyList<SponsorCandidate> candidates, int gold, int prestige, Action<string> chosen)
        {
            Asked++;
            if (Picks != null)
            {
                chosen(Picks);
            }
        }

        public NpcCreated? Create(NpcSpawnSpec spec, out string reason)
        {
            LastSpec = spec;
            if (CreateFails != null)
            {
                reason = CreateFails;
                return null;
            }

            var n = _next++;
            var hero = "hero_" + n;
            var party = "party_" + n;
            var town = spec.NearSettlementId ?? "town_a";
            Parties[party] = new Party { X = Towns.TryGetValue(town, out var x) ? x : 0, Town = town, Men = spec.Troops.Count > 0 ? spec.Troops.Sum(t => t.Count) : spec.DefaultMen };
            foreach (var troop in spec.Troops)
            {
                Parties[party].Troops[troop.TroopId] = troop.Count;
            }
            HeroParty[hero] = party;
            HeroGold[hero] = spec.Gold;
            reason = string.Empty;
            return new NpcCreated(hero, "clan_" + n, party, spec.CultureId ?? "empire");
        }

        public bool HeroActive(string heroId) => HeroGold.ContainsKey(heroId) && !DeadHeroes.Contains(heroId);

        public string? PartyOf(string heroId) => HeroParty.TryGetValue(heroId, out var p) && Parties.ContainsKey(p) ? p : null;

        public int Men(string partyId) => Parties.TryGetValue(partyId, out var p) ? p.Men : 0;

        public int Gold(string heroId) => HeroGold.TryGetValue(heroId, out var g) ? g : 0;

        public void ChangeGold(string heroId, int amount) => HeroGold[heroId] = Gold(heroId) + amount;

        public void ChangePlayerGold(int amount) => PlayerGold += amount;

        public string? TownOf(string partyId) => Parties.TryGetValue(partyId, out var p) ? p.Town : null;

        public float Distance(string partyId, string settlementId) =>
            Parties.TryGetValue(partyId, out var p) && Towns.TryGetValue(settlementId, out var x) ? Math.Abs(p.X - x) : 99999f;

        public float DistanceToPlayer(string partyId) => 10f;

        public IReadOnlyList<string> TownsNear(string partyId, int count) =>
            Parties.TryGetValue(partyId, out var p) ? Towns.OrderBy(t => Math.Abs(t.Value - p.X)).Select(t => t.Key).Take(count).ToList() : new List<string>();

        public void GoTo(string partyId, string settlementId)
        {
            Parties[partyId].GoingTo = settlementId;
            Parties[partyId].Following = false;
        }

        /// <summary>Puts every party that was told to go somewhere in its town.</summary>
        public void ArriveAll()
        {
            foreach (var p in Parties.Values.Where(p => p.GoingTo != null))
            {
                p.Town = p.GoingTo;
                p.X = Towns[p.GoingTo!];
                p.GoingTo = null;
            }
        }

        public void FollowPlayer(string partyId)
        {
            Parties[partyId].Following = true;
            Parties[partyId].GoingTo = null;
        }

        public void Release(string partyId, string? nearTownId)
        {
            if (Parties.TryGetValue(partyId, out var p))
            {
                p.Following = false;
                p.GoingTo = null;
            }
        }

        public void Relock(string partyId)
        {
            if (Parties.TryGetValue(partyId, out var p))
            {
                p.Locked = true;
            }
        }

        public bool AddTroops(string partyId, string troopId, int count)
        {
            Parties[partyId].Troops[troopId] = TroopCount(partyId, troopId) + count;
            Parties[partyId].Men += count;
            Parties[partyId].Added.Add((troopId, count));
            return true;
        }

        public int TroopCount(string partyId, string troopId) => Parties[partyId].Troops.TryGetValue(troopId, out var count) ? count : 0;

        public void LoseMen(string partyId, float share) => Parties[partyId].Men -= (int)Math.Round(Parties[partyId].Men * share);

        public int TrimToBands(string partyId, IReadOnlyDictionary<string, int> allowed)
        {
            var party = Parties[partyId];
            var removed = 0;
            foreach (var troop in party.Troops.Keys.ToList())
            {
                var extra = party.Troops[troop] - (allowed.TryGetValue(troop, out var cap) ? cap : 0);
                if (extra > 0)
                {
                    party.Troops[troop] -= extra;
                    party.Men -= extra;
                    removed += extra;
                }
            }

            return removed;
        }

        public int TroopCost(string heroId, string troopId) => 20;

        public TroopInfo Troop(string troopId) => new TroopInfo(troopId, troopId, 2, troopId.Contains("imperial") ? "empire" : "vlandia");

        public IReadOnlyList<string> Cultures() => new[] { "empire", "vlandia" };

        public void AddRenown(string clanId, float amount) => Renown[clanId] = (Renown.TryGetValue(clanId, out var r) ? r : 0) + amount;

        public string HeroName(string heroId) => "Leader of " + heroId;

        public string CompanyName(string clanId) => "Company " + clanId;

        public string SettlementName(string settlementId) => settlementId.ToUpperInvariant();

        public Dictionary<string, NpcProfile> Profiles { get; } = new Dictionary<string, NpcProfile>();

        public void SetProfile(string heroId, NpcProfile profile) => Profiles[heroId] = profile;

        public List<string> WarRefreshed { get; } = new List<string>();

        public void RefreshWarWithPlayer(string clanId) => WarRefreshed.Add(clanId);

        public void Remove(string heroId, string clanId, string partyId)
        {
            Removed.Add(heroId);
            Parties.Remove(partyId);
            HeroParty.Remove(heroId);
        }
    }

    internal sealed class FakeNpcBoard : INpcBoard
    {
        public readonly List<NpcOffer> Posted = new List<NpcOffer>();

        public IReadOnlyList<NpcOffer> Offers() => Posted.ToList();

        public NpcOffer? Take(string offerId)
        {
            var offer = Posted.FirstOrDefault(o => o.Id == offerId);
            if (offer != null)
            {
                Posted.Remove(offer);
            }

            return offer;
        }
    }

    /// <summary>NPC adventurer companies (C25): content, the planner, the service and saving.</summary>
    public sealed class NpcAdventurerTests : IDisposable
    {
        private const string Goals =
            "<Goal id=\"a:hunter\" name=\"{=t_h}Fortune hunter\" description=\"{=t_hd}Gold.\" behaviour=\"contracts\" weight=\"3\"/>"
            + "<Goal id=\"a:wanderer\" name=\"{=t_w}Wanderer\" description=\"{=t_wd}Roads.\" behaviour=\"wander\" weight=\"1\"/>";

        private const string Bands =
            "<Band id=\"a:imperial_infantryman\" troop=\"troop:imperial_infantryman\" size=\"10\"/>"
            + "<Band id=\"a:vlandian_footman\" troop=\"troop:vlandian_footman\" size=\"8\"/>";

        private readonly XmlPack _pack = new XmlPack();
        private readonly FakeNpcWorld _world = new FakeNpcWorld();
        private readonly FakeNpcBoard _board = new FakeNpcBoard();
        private readonly FakeClock _clock = new FakeClock();
        private readonly NpcAdventurerState _state = new NpcAdventurerState();
        private readonly List<ScriptLine> _messages = new List<ScriptLine>();
        private readonly List<(string Company, string Offer)> _rivalEvents = new List<(string, string)>();

        public void Dispose() => _pack.Dispose();

        private ContentSet Load(string adventurers = "", bool clean = true)
        {
            var set = _pack.Load(("Adventurers", Goals + adventurers), ("Bands", Bands));
            if (clean)
            {
                Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            }

            return set;
        }

        private NpcAdventurerService Service(ContentSet? set = null, int seed = 1, bool enabled = true, int cap = 15) =>
            new NpcAdventurerService(_state, set ?? Load(), _world, _board, new SeededRandom(seed), _clock, enabled, cap, _messages.Add,
                (c, o) => _rivalEvents.Add((c.Id, o.Id)));

        private const string Jobs =
            "<Job id=\"a:guard\" goal=\"a:hunter\" name=\"{=t_job}Guarding {TOWN}\" days=\"3\" gold=\"400\" prestige=\"15\"/>";

        private static AdventurerJobTemplate Job(string id, int weight = 1, int danger = 0, AdventurerJobDistance distance = AdventurerJobDistance.Near) =>
            new AdventurerJobTemplate(id, "a:hunter", "{=t}" + id, weight, distance, 4, 400, 20, danger);

        private static NpcOffer Offer(string id, string town, int gold = 500, int enemy = 10, bool seen = false, int tier = 1) =>
            new NpcOffer(id, town, "a:bandits", tier, gold, 20, enemy, seen, "Bandits near " + town);

        private NpcCompany SpawnHunter(NpcAdventurerService service, int men = 20)
        {
            NpcCompany? company = null;
            for (var i = 0; i < 20 && (company == null || company.GoalId != "a:hunter"); i++)
            {
                if (company != null)
                {
                    service.End(company, "test", remove: true);
                }

                company = service.Spawn(null).Company;
            }

            Assert.Equal("a:hunter", company!.GoalId);
            _world.Parties[company.PartyId].Men = men;
            return company;
        }

        // ----- Content -----

        [Fact]
        public void GoalsAndNamedAdventurersLoad()
        {
            var set = Load("<Adventurer id=\"a:aldric\" name=\"{=t_a}Aldric\" company=\"{=t_ac}Grey Lances\" culture=\"vlandia\" goal=\"a:hunter\" gold=\"3000\">"
                + "<Band template=\"a:vlandian_footman\" count=\"2\"/></Adventurer>");
            var hunter = set.AdventurerGoals.Find("a:hunter")!;
            Assert.Equal(AdventurerBehaviour.Contracts, hunter.Behaviour);
            Assert.Equal(3, hunter.Weight);
            var aldric = set.NamedAdventurers.Find("a:aldric")!;
            Assert.Equal("vlandia", aldric.Culture);
            Assert.True(aldric.Unique);
            Assert.Equal(3000, aldric.Gold);
            Assert.Equal(2, aldric.Bands.Single().Count);
        }

        [Fact]
        public void ABadBehaviourIsAnError()
        {
            var set = _pack.Load(("Adventurers", "<Goal id=\"a:x\" name=\"{=t}X\" description=\"{=t}X\" behaviour=\"fly\"/>"));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("behaviour"));
            Assert.False(set.AdventurerGoals.Contains("a:x"));
        }

        [Fact]
        public void AnUnknownGoalOnANamedAdventurerIsReported()
        {
            var set = Load("<Adventurer id=\"a:x\" name=\"{=t}X\" goal=\"a:nope\"/>", clean: false);
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("a:nope"));
        }

        [Fact]
        public void AnUnknownBandOnANamedAdventurerIsAWarning()
        {
            var set = Load("<Adventurer id=\"a:x\" name=\"{=t}X\" goal=\"a:hunter\"><Band template=\"a:nope\"/></Adventurer>", clean: false);
            Assert.Contains(set.Issues, i => i.IsWarning && i.Message.Contains("a:nope"));
            Assert.Equal(0, set.ErrorCount);
        }

        // ----- Planner -----

        [Fact]
        public void JobsLoadAndBadOnesAreReported()
        {
            var job = Load(Jobs).AdventurerJobs.Find("a:guard")!;
            Assert.Equal("a:hunter", job.Goal);
            Assert.Equal(AdventurerJobDistance.Near, job.Distance);
            Assert.Equal(3, job.Days);
            Assert.Equal(400, job.Gold);
            Assert.Equal(15, job.Prestige);
            Assert.Equal(0, job.Danger);
            Assert.Equal(1, job.Weight);

            var bad = Load("<Job id=\"a:x\" goal=\"a:hunter\" name=\"{=t}X\" distance=\"moon\"/>", clean: false);
            Assert.False(bad.AdventurerJobs.Contains("a:x"));
            Assert.True(bad.ErrorCount > 0);

            var orphan = Load("<Job id=\"a:y\" goal=\"a:nope\" name=\"{=t}Y\"/>", clean: false);
            Assert.Contains(orphan.Issues, i => i.IsWarning && i.Message.Contains("a:nope"));
            Assert.Equal(0, orphan.ErrorCount);
        }

        [Fact]
        public void AWorkingCompanySkipsJobsTooDangerousForIt()
        {
            var jobs = new[] { Job("strong", danger: 50), Job("ok", danger: 15) };
            for (var seed = 0; seed < 20; seed++)
            {
                var decision = NpcAdventurerPlanner.Choose(AdventurerBehaviour.Contracts, 20, "town_a", jobs, new[] { "town_a", "town_b" }, new SeededRandom(seed));
                Assert.Equal(NpcDecisionKind.Job, decision.Kind);
                Assert.Equal("ok", decision.JobId);
                Assert.Contains(decision.TownId, new[] { "town_a", "town_b" });
            }
        }

        [Fact]
        public void JobsArePickedByWeight()
        {
            var jobs = new[] { Job("often", weight: 3), Job("rarely", weight: 1), Job("never", weight: 0) };
            var counts = new Dictionary<string, int>();
            var random = new SeededRandom(7);
            for (var i = 0; i < 800; i++)
            {
                var id = NpcAdventurerPlanner.ChooseJob(20, jobs, random)!.Id;
                counts[id] = (counts.TryGetValue(id, out var n) ? n : 0) + 1;
            }

            Assert.False(counts.ContainsKey("never"));
            Assert.InRange(counts["often"], 500, 700);
        }

        [Fact]
        public void FarJobsGoPastTheNearTownsAndNearJobsStayClose()
        {
            var towns = Enumerable.Range(0, 20).Select(i => "t" + i).ToList();
            var random = new SeededRandom(5);
            for (var i = 0; i < 200; i++)
            {
                var far = NpcAdventurerPlanner.JobTown(AdventurerJobDistance.Far, towns, random)!;
                var index = towns.IndexOf(far);
                Assert.InRange(index, NpcAdventurerPlanner.NearTowns, NpcAdventurerPlanner.NearTowns + NpcAdventurerPlanner.FarTowns - 1);
                Assert.InRange(towns.IndexOf(NpcAdventurerPlanner.JobTown(AdventurerJobDistance.Near, towns, random)!), 0, NpcAdventurerPlanner.NearTowns - 1);
            }

            // With only near towns, a far job still finds one.
            Assert.Equal("t0", NpcAdventurerPlanner.JobTown(AdventurerJobDistance.Far, new[] { "t0" }, random));
            Assert.Null(NpcAdventurerPlanner.JobTown(AdventurerJobDistance.Near, Array.Empty<string>(), random));
        }

        [Fact]
        public void JobPayIsRolledAQuarterEitherWay()
        {
            var random = new SeededRandom(9);
            for (var i = 0; i < 200; i++)
            {
                Assert.InRange(NpcAdventurerPlanner.JobGold(400, random), 300, 500);
            }
        }

        [Fact]
        public void WithNoJobItCanDoAWorkingCompanyTravelsToANearTown()
        {
            var decision = NpcAdventurerPlanner.Choose(AdventurerBehaviour.Contracts, 20, "town_a", new[] { Job("big", danger: 100) },
                new[] { "town_a", "town_b" }, new SeededRandom(3));
            Assert.Equal(NpcDecisionKind.Travel, decision.Kind);
            Assert.Equal("town_b", decision.TownId);
        }

        [Fact]
        public void AWandererRestsTravelsAndNowAndThenTakesAJob()
        {
            var jobs = new[] { Job("odd") };
            var kinds = new Dictionary<NpcDecisionKind, int>();
            var random = new SeededRandom(11);
            for (var i = 0; i < 400; i++)
            {
                var decision = NpcAdventurerPlanner.Choose(AdventurerBehaviour.Wander, 20, "town_a", jobs, new[] { "town_a", "town_b", "town_c" }, random);
                if (decision.Kind == NpcDecisionKind.Travel)
                {
                    Assert.NotEqual("town_a", decision.TownId);
                }

                kinds[decision.Kind] = (kinds.TryGetValue(decision.Kind, out var n) ? n : 0) + 1;
            }

            Assert.True(kinds[NpcDecisionKind.Travel] > kinds[NpcDecisionKind.Job], string.Join(", ", kinds));
            Assert.True(kinds[NpcDecisionKind.Rest] > 0 && kinds[NpcDecisionKind.Job] > 0, string.Join(", ", kinds));
        }

        [Fact]
        public void BandsAreBoughtOnlyWithSpareGoldAndUnderTheMenCap()
        {
            var bands = new[] { new NpcBandChoice("a", "t", 10, 300), new NpcBandChoice("b", "t", 10, 2000) };
            Assert.Null(NpcAdventurerPlanner.ChooseBand(20, 700, bands, new SeededRandom(1)));
            Assert.Equal("a", NpcAdventurerPlanner.ChooseBand(20, 800, bands, new SeededRandom(1))!.Value.BandId);
            Assert.Null(NpcAdventurerPlanner.ChooseBand(NpcAdventurerPlanner.MaxMen, 99999, bands, new SeededRandom(1)));
        }

        [Fact]
        public void NewCompaniesStartWithSeveralBandsOfMixedTiers()
        {
            var bands = new[]
            {
                new NpcStarterBand("t1", 1, 13), new NpcStarterBand("t2", 2, 11), new NpcStarterBand("t3", 3, 9),
                new NpcStarterBand("t4", 4, 8), new NpcStarterBand("t5", 5, 6),
            };
            var random = new SeededRandom(7);
            var tiers = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < 500; i++)
            {
                var picks = NpcAdventurerPlanner.ChooseStartingBands(bands, random);
                Assert.InRange(picks.Count, NpcAdventurerPlanner.MinStartBands, NpcAdventurerPlanner.MaxStartBands);
                foreach (var pick in picks)
                {
                    tiers[pick] = (tiers.TryGetValue(pick, out var n) ? n : 0) + 1;
                }
            }

            // Every tier comes up, and the middle tiers most.
            Assert.Equal(5, tiers.Count);
            Assert.True(tiers["t2"] > tiers["t1"] && tiers["t3"] > tiers["t5"], string.Join(", ", tiers));
        }

        [Fact]
        public void StartingBandsUseTheNearestTierOnOfferAndRespectTheMenCap()
        {
            var onlyLow = new[] { new NpcStarterBand("low", 1, 10) };
            Assert.All(NpcAdventurerPlanner.ChooseStartingBands(onlyLow, new SeededRandom(3)), id => Assert.Equal("low", id));

            var huge = new[] { new NpcStarterBand("huge", 3, NpcAdventurerPlanner.MaxMen) };
            Assert.Single(NpcAdventurerPlanner.ChooseStartingBands(huge, new SeededRandom(3)));
            Assert.Empty(NpcAdventurerPlanner.ChooseStartingBands(Array.Empty<NpcStarterBand>(), new SeededRandom(3)));
        }

        [Fact]
        public void AGeneratedCompanySpawnsWithSeveralBands()
        {
            var service = Service();
            var company = SpawnHunter(service);
            Assert.InRange(company.Bands.Count, NpcAdventurerPlanner.MinStartBands, NpcAdventurerPlanner.MaxStartBands);
            var (_, men) = Assert.Single(_world.LastSpec!.Troops);
            Assert.True(men >= NpcAdventurerPlanner.MinStartBands * 8, $"{men} men");
        }

        [Fact]
        public void ACompanyTurnsAwayMenItsBandsDoNotCover()
        {
            var service = Service();
            var company = SpawnHunter(service);
            var (troop, size) = Assert.Single(_world.LastSpec!.Troops);
            var party = _world.Parties[company.PartyId];
            party.Troops[troop] += 3;
            party.Troops["troop:looter"] = 5;

            Assert.Equal(8, service.TrimToBands(company));
            Assert.Equal(size, party.Troops[troop]);
            Assert.Equal(0, party.Troops["troop:looter"]);
            Assert.Equal(0, service.TrimToBands(company));
        }

        [Fact]
        public void ACompanyWithNoBandsKeepsItsMen()
        {
            var service = Service();
            var company = SpawnHunter(service);
            company.Bands.Clear();
            _world.Parties[company.PartyId].Troops["troop:looter"] = 5;
            Assert.Equal(0, service.TrimToBands(company));
            Assert.Equal(5, _world.Parties[company.PartyId].Troops["troop:looter"]);
        }

        [Fact]
        public void CompaniesHoldMoreBandsThanThePlayerStarts() =>
            Assert.True(NpcAdventurerPlanner.MaxBands > BandService.BaseCapacity);

        [Theory]
        [InlineData(0, 0, 200)]
        [InlineData(20, 0, 700)]
        [InlineData(20, 2, 1050)]
        public void HireCostScalesWithMenAndRivalry(int men, int rivalry, int expected) =>
            Assert.Equal(expected, NpcAdventurerPlanner.HireCost(men, rivalry));

        [Fact]
        public void SuccessChanceGrowsWithStrength()
        {
            Assert.True(NpcAdventurerPlanner.SuccessChance(10, 20) < NpcAdventurerPlanner.SuccessChance(20, 20));
            Assert.True(NpcAdventurerPlanner.SuccessChance(100, 1) <= 0.95f);
            Assert.True(NpcAdventurerPlanner.SuccessChance(1, 100) >= 0.1f);
            Assert.Equal(0.9f, NpcAdventurerPlanner.SuccessChance(5, 0));
        }

        [Fact]
        public void GoalsArePickedByWeight()
        {
            var goals = Load().AdventurerGoals.Entries.Select(e => e.Value).ToList();
            var random = new SeededRandom(5);
            var hunters = Enumerable.Range(0, 400).Count(_ => NpcAdventurerPlanner.ChooseGoal(goals, random)!.Id == "a:hunter");
            Assert.InRange(hunters, 250, 350);
        }

        // ----- Service -----

        [Fact]
        public void TheDailyTickTopsUpOneCompanyADayToTheCap()
        {
            var service = Service(cap: 2);
            service.DailyTick();
            Assert.Single(_state.Companies);
            Assert.True(_world.LastSpec!.AnyTown);
            _clock.Now++;
            service.DailyTick();
            _clock.Now++;
            service.DailyTick();
            Assert.Equal(2, _state.Companies.Count);
        }

        [Fact]
        public void TheHourlyPopulationCheckReplacesALossBelowTheMinimum()
        {
            var service = Service(cap: 2);
            service.MaintainPopulation();
            Assert.Equal(2, service.Companies.Count);
            var lost = service.Companies[0];
            service.OnPartyDestroyed(lost.PartyId);
            Assert.Single(service.Companies);

            service.MaintainPopulation();

            Assert.Equal(2, service.Companies.Count);
            Assert.DoesNotContain(service.Companies, c => c.Id == lost.Id);
            Assert.True(_world.LastSpec!.AnyTown);
        }

        [Fact]
        public void ACompanyRefillsItsPaidBandAfterReload()
        {
            var service = Service();
            var company = SpawnHunter(service);
            var id = company.Id;
            // The fixture offers one band per culture, so every starting band is the same one.
            var startingBand = company.Bands[0];
            var bandCount = company.Bands.Count;
            Assert.All(company.Bands, b => Assert.Equal(startingBand, b));
            var (troop, size) = Assert.Single(_world.LastSpec!.Troops);
            var party = _world.Parties[company.PartyId];
            party.Troops[troop] -= 2;
            party.Men -= 2;
            _world.HeroGold[company.HeroId] = 5000;
            Assert.Equal(0, _state.Load(_state.Save()));
            company = service.Find(id)!;

            Assert.Equal(startingBand, service.BuyBand(company));
            Assert.Equal(bandCount, company.Bands.Count);
            Assert.Equal(size, party.Troops[troop]);
            Assert.Equal((troop, 2), Assert.Single(party.Added));
            var price = PriceQuote.Create(20, 2, BandService.CompanyFactorFor(bandCount, size),
                new StatBreakdown(StatKeys.BandRefillCost, Array.Empty<Modifier>(), 0, 0, 0));
            Assert.Equal(5000 - price.Total, _world.Gold(company.HeroId));
        }

        [Fact]
        public void ASpawnTheGameRefusesIsReportedAndNotRecorded()
        {
            var service = Service();
            _world.CreateFails = "no town to start at";
            var result = service.Spawn(null);
            Assert.False(result.Ok);
            Assert.Contains("no town to start at", result.Reason);
            Assert.Empty(_state.Companies);
        }

        [Fact]
        public void NothingSpawnsWhenSwitchedOff()
        {
            Service(enabled: false).DailyTick();
            Assert.Empty(_state.Companies);
        }

        [Fact]
        public void NamedAdventurersComeOutFirstWithTheirBandsAndOnlyOnce()
        {
            var set = Load("<Adventurer id=\"a:aldric\" name=\"{=t_a}Aldric\" culture=\"vlandia\" goal=\"a:hunter\" gold=\"3000\" spawnNear=\"town_c\">"
                + "<Band template=\"a:vlandian_footman\" count=\"2\"/></Adventurer>");
            var service = Service(set);
            var aldric = service.Spawn(null).Company!;
            Assert.Equal("a:aldric", aldric.DefinitionId);
            Assert.Equal("vlandia", _world.LastSpec!.CultureId);
            Assert.Equal("town_c", _world.LastSpec.NearSettlementId);
            Assert.Equal(16, _world.Men(aldric.PartyId));
            Assert.Equal(3000, _world.Gold(aldric.HeroId));
            Assert.False(service.Spawn("a:aldric").Ok);

            var generated = service.Spawn(null).Company!;
            Assert.Equal(string.Empty, generated.DefinitionId);

            service.End(aldric, "test", remove: true);
            Assert.True(_state.IsRetired("a:aldric"));
            Assert.Equal(string.Empty, service.Spawn(null).Company!.DefinitionId);
        }

        [Fact]
        public void ACompanyRidesToItsGoalsJobAndStartsItOnArrival()
        {
            var service = Service(Load(Jobs));
            var company = SpawnHunter(service);
            _world.Parties[company.PartyId].Town = null;
            _clock.Now = 10;
            var decision = service.Plan(company);
            Assert.Equal(NpcDecisionKind.Job, decision.Kind);
            Assert.Equal("a:guard", decision.JobId);
            Assert.Equal(NpcPlan.Travel, company.Plan);
            Assert.Equal("a:guard", company.WorkTemplateId);
            Assert.Equal(string.Empty, company.OfferId);

            Assert.Equal(company.TargetTownId, _world.Parties[company.PartyId].GoingTo);
            _world.ArriveAll();
            service.OnSettlementEntered(company.PartyId, company.TargetTownId);

            Assert.Equal(NpcPlan.Working, company.Plan);
            Assert.InRange(company.WorkDueDay, 13, 15);
            Assert.InRange(company.WorkGold, 300, 500);
            Assert.Equal(15, company.WorkPrestige);
            Assert.Equal(0, company.WorkEnemyMen);
            Assert.Empty(_messages);
        }

        [Fact]
        public void CompaniesNeverTakeThePlayersContracts()
        {
            var service = Service(Load(Jobs));
            var company = SpawnHunter(service);
            _board.Posted.Add(Offer("o1", "town_b", gold: 9000, enemy: 0));
            for (var i = 0; i < 30; i++)
            {
                _clock.Now++;
                service.DailyTick();
                _world.ArriveAll();
                foreach (var c in _state.Companies)
                {
                    if (c.Plan == NpcPlan.Travel)
                    {
                        service.OnSettlementEntered(c.PartyId, c.TargetTownId);
                    }
                }
            }

            Assert.Single(_board.Posted);
            Assert.All(_state.Companies, c => Assert.Equal(string.Empty, c.OfferId));
            Assert.Empty(_rivalEvents);
            Assert.True(company.ContractsDone + company.ContractsFailed > 0 || company.Plan == NpcPlan.Working || company.Plan == NpcPlan.Travel);
        }

        [Fact]
        public void TheLeadersEncyclopediaEntryFollowsTheCompany()
        {
            var service = Service(Load(Jobs));
            var company = SpawnHunter(service);
            var profile = _world.Profiles[company.HeroId];
            Assert.Equal("{=t_h}Fortune hunter", profile.GoalName);
            Assert.Equal("{=t_hd}Gold.", profile.GoalDescription);
            Assert.Equal(NpcActivity.Resting, profile.Activity);

            service.Plan(company);
            service.UpdateProfile(company);
            profile = _world.Profiles[company.HeroId];
            Assert.Contains(profile.Activity, new[] { NpcActivity.ToJob, NpcActivity.Working });
            Assert.Equal("{=t_job}Guarding {TOWN}", profile.JobName);
            Assert.Equal(company.TargetTownId, profile.TownId);

            company.ContractsDone = 3;
            company.ContractsFailed = 1;
            service.UpdateProfile(company);
            Assert.Equal(3, _world.Profiles[company.HeroId].Done);
            Assert.Equal(1, _world.Profiles[company.HeroId].Failed);
        }

        [Fact]
        public void TakingAnOfferThePlayerSawIsARivalry()
        {
            var service = Service();
            var company = SpawnHunter(service);
            _board.Posted.Add(Offer("o1", "town_a", seen: true));
            Assert.True(service.TakeOffer(company, "o1", out _));
            Assert.Equal(1, company.Rivalry);
            Assert.True(company.WorkWasSeen);
            Assert.Equal("{=loa_npc_rival_took}{COMPANY} took the {CONTRACT} contract in {TOWN} before you could.", _messages.Single().Template);
            Assert.Equal("Bandits near town_a", _messages.Single().Variables["CONTRACT"]);
            Assert.Equal((company.Id, "o1"), _rivalEvents.Single());
        }

        [Fact]
        public void ASaveFromWhenCompaniesRodeForOffersPlansAgain()
        {
            var service = Service(Load(Jobs));
            var company = SpawnHunter(service);
            company.Plan = NpcPlan.Travel;
            company.TargetTownId = "town_c";
            company.OfferId = "old_offer";
            _clock.Now++;
            service.Advance(company);
            Assert.Equal(string.Empty, company.OfferId);
            Assert.NotEqual("old_offer", company.WorkTemplateId);
            Assert.True(company.Plan == NpcPlan.Travel || company.Plan == NpcPlan.Working || company.Plan == NpcPlan.Idle);
        }

        [Fact]
        public void AContractIsRolledWhenDue()
        {
            var service = Service();
            var company = SpawnHunter(service, men: 60);
            _board.Posted.Add(Offer("o1", "town_a", gold: 400, enemy: 0));
            Assert.True(service.TakeOffer(company, "o1", out _));
            var gold = _world.Gold(company.HeroId);
            _clock.Now = company.WorkDueDay - 0.5;
            service.Advance(company);
            Assert.Equal(NpcPlan.Working, company.Plan);
            _clock.Now = company.WorkDueDay;
            service.Advance(company);
            Assert.Equal(NpcPlan.Idle, company.Plan);
            Assert.Equal(1, company.ContractsDone + company.ContractsFailed);
            if (company.ContractsDone == 1)
            {
                Assert.Equal(gold + 400, _world.Gold(company.HeroId));
                Assert.Equal(20, company.Prestige);
            }
        }

        [Fact]
        public void ContractResultsFollowTheOdds()
        {
            var service = Service(seed: 9);
            var company = SpawnHunter(service, men: 20);
            var wins = 0;
            for (var i = 0; i < 300; i++)
            {
                company.WorkEnemyMen = 20;
                company.Plan = NpcPlan.Working;
                _world.Parties[company.PartyId].Men = 20;
                wins += service.Resolve(company) ? 1 : 0;
            }

            Assert.InRange(wins, 165, 255);
        }

        [Fact]
        public void AFortuneHunterBuysABandOfItsCulture()
        {
            var service = Service();
            var company = SpawnHunter(service);
            _world.HeroGold[company.HeroId] = 5000;
            var band = service.BuyBand(company);
            var expected = company.CultureId == "empire" ? "a:imperial_infantryman" : "a:vlandian_footman";
            Assert.Equal(expected, band);
            Assert.True(_world.Gold(company.HeroId) < 5000);
        }

        [Fact]
        public void ThePlayerHiresACompanyUntilTheirContractEnds()
        {
            var service = Service();
            var company = SpawnHunter(service, men: 20);
            company.Rivalry = 1;
            var cost = service.HireCost(company);
            Assert.Equal(900, cost);
            Assert.True(service.Hire(company, free: false, out var reason), reason);
            Assert.Equal(5000 - cost, _world.PlayerGold);
            Assert.Equal(NpcPlan.Following, company.Plan);
            Assert.True(_world.Parties[company.PartyId].Following);
            Assert.Same(company, service.Hired);

            var other = SpawnHunter(service);
            Assert.False(service.CanHire(other, out _));

            service.OnPlayerContractEnded();
            Assert.Equal(NpcPlan.Idle, company.Plan);
            Assert.False(_world.Parties[company.PartyId].Following);
            Assert.Null(service.Hired);
        }

        [Fact]
        public void HiringNeedsTheGoldAndAFreeCompany()
        {
            var service = Service();
            var company = SpawnHunter(service, men: 20);
            _world.PlayerGold = 100;
            Assert.False(service.Hire(company, free: false, out var reason));
            Assert.Contains("700", reason);
            Assert.True(service.Hire(company, free: true, out _));
            Assert.Equal(100, _world.PlayerGold);

            service.Dismiss(company, notify: false);
            _board.Posted.Add(Offer("o1", "town_a"));
            service.TakeOffer(company, "o1", out _);
            Assert.False(service.CanHire(company, out reason));
            Assert.Contains("contract", reason);
        }

        [Fact]
        public void AHiredCompanyLeavesAfterThirtyDays()
        {
            var service = Service();
            var company = SpawnHunter(service);
            service.Hire(company, free: true, out _);
            _clock.Now += NpcAdventurerService.HireDays;
            service.Advance(company);
            Assert.Equal(NpcPlan.Idle, company.Plan);
        }

        [Fact]
        public void ACompanyEndsWhenItsLeaderDiesOrItsPartyIsGone()
        {
            var service = Service();
            var a = service.Spawn(null).Company!;
            var b = service.Spawn(null).Company!;
            service.OnHeroKilled(a.HeroId);
            Assert.Null(_state.Find(a.Id));
            Assert.DoesNotContain(a.HeroId, _world.Removed);
            Assert.Equal(1, service.FlushRemovals());
            Assert.Contains(a.HeroId, _world.Removed);

            _world.Parties.Remove(b.PartyId);
            _world.DeadHeroes.Add(b.HeroId);
            Assert.Equal(1, service.CheckCompanies());
            Assert.Empty(_state.Companies);
        }

        [Fact]
        public void ADestroyedPartyIsNotTakenApartInsideTheGameEvent()
        {
            // The game fires MobilePartyDestroyed before it removes the party; destroying it again there crashed the game.
            var service = Service();
            var company = service.Spawn(null).Company!;
            service.OnPartyDestroyed(company.PartyId);
            Assert.Null(_state.Find(company.Id));
            Assert.Empty(_world.Removed);
            Assert.Single(_state.PendingRemovals);

            Assert.Equal(1, service.FlushRemovals());
            Assert.Contains(company.HeroId, _world.Removed);
            Assert.Empty(_state.PendingRemovals);
            Assert.Equal(0, service.FlushRemovals());
        }

        [Fact]
        public void AHeroWithANewPartyKeepsTheCompany()
        {
            var service = Service();
            var company = service.Spawn(null).Company!;
            _world.Parties["party_new"] = new FakeNpcWorld.Party { Men = 5 };
            _world.HeroParty[company.HeroId] = "party_new";
            service.CheckCompanies();
            Assert.Equal("party_new", company.PartyId);
            Assert.True(_world.Parties["party_new"].Locked);
        }

        [Fact]
        public void ANamedCompanyWhoseContentIsGoneRetires()
        {
            var set = Load("<Adventurer id=\"a:aldric\" name=\"{=t_a}Aldric\" goal=\"a:hunter\"/>");
            var company = Service(set).Spawn("a:aldric").Company!;
            Service(Load()).CheckCompanies();
            Assert.Null(_state.Find(company.Id));
            Assert.True(_state.IsRetired("a:aldric"));
        }

        [Fact]
        public void TheStateSavesAndLoads()
        {
            var service = Service();
            var company = SpawnHunter(service);
            _board.Posted.Add(Offer("o1", "town_a", seen: true));
            service.TakeOffer(company, "o1", out _);
            company.Met = true;
            _state.Retire("a:gone");
            var lines = _state.Save();

            var loaded = new NpcAdventurerState();
            Assert.Equal(0, loaded.Load(lines.Concat(new[] { "C|broken", "junk" })) - 2);
            var copy = loaded.Find(company.Id)!;
            Assert.Equal(NpcPlan.Working, copy.Plan);
            Assert.Equal(company.WorkDueDay, copy.WorkDueDay);
            Assert.Equal(1, copy.Rivalry);
            Assert.True(copy.Met);
            Assert.True(copy.WorkWasSeen);
            Assert.True(loaded.IsRetired("a:gone"));
            Assert.Equal(_state.NextId, loaded.NextId);
        }

        [Fact]
        public void HostilitySavesAndLoadsAndOldSavesLoadAtPeace()
        {
            var service = Service();
            var hostile = SpawnHunter(service);
            var friendly = SpawnHunter(service);
            Assert.True(service.SetHostileToPlayer(hostile, true, out var reason), reason);
            var lines = _state.Save();
            Assert.Contains("H|" + hostile.Id, lines);

            var loaded = new NpcAdventurerState();
            loaded.Load(lines);
            Assert.True(loaded.Find(hostile.Id)!.HostileToPlayer);
            Assert.False(loaded.Find(friendly.Id)!.HostileToPlayer);

            var old = new NpcAdventurerState();
            old.Load(lines.Where(l => !l.StartsWith("H|", StringComparison.Ordinal)));
            Assert.False(old.Find(hostile.Id)!.HostileToPlayer);
        }

        [Fact]
        public void AHostileCompanyIsAtWarCantBeHiredAndPeaceComesWithTheSwitchOff()
        {
            var service = Service();
            var company = SpawnHunter(service, men: 20);
            Assert.True(service.Hire(company, free: true, out _));
            Assert.False(service.IsHostileToPlayer(company.ClanId));

            Assert.True(service.SetHostileToPlayer(company, true, out var reason), reason);
            Assert.True(service.IsHostileToPlayer(company.ClanId));
            Assert.Null(service.Hired);
            Assert.False(_world.Parties[company.PartyId].Following);
            Assert.Equal(new[] { company.ClanId }, _world.WarRefreshed);
            Assert.False(service.CanHire(company, out reason));
            Assert.Contains("war", reason);
            Assert.False(service.SetHostileToPlayer(company, true, out _));

            Assert.False(Service(enabled: false).IsHostileToPlayer(company.ClanId));

            Assert.True(service.SetHostileToPlayer(company, false, out reason), reason);
            Assert.False(service.IsHostileToPlayer(company.ClanId));
            Assert.Equal(2, _world.WarRefreshed.Count);
            Assert.True(service.CanHire(company, out reason), reason);
        }

        // ----- Conditions and effects -----

        private ScriptContext ScriptContextFor(ScriptTestKit kit, NpcAdventurerService service)
        {
            var context = kit.Context();
            context.NpcAdventurers = service;
            return context;
        }

        [Fact]
        public void TheEnabledConditionFollowsTheSwitch()
        {
            var kit = new ScriptTestKit();
            Assert.True(kit.Check("<Condition type=\"npc_adventurers_enabled\"/>", ScriptContextFor(kit, Service())).Passed);
            Assert.False(kit.Check("<Condition type=\"npc_adventurers_enabled\"/>", ScriptContextFor(kit, Service(enabled: false))).Passed);
            Assert.False(kit.Check("<Condition type=\"npc_adventurers_enabled\"/>", kit.Context()).Passed);
        }

        [Fact]
        public void ANamedAdventurersCompanyCanBeGivenATown()
        {
            var set = Load("<Adventurer id=\"a:aldric\" name=\"{=t_a}Aldric\" company=\"{=t_ac}Aldric's Lances\" culture=\"vlandia\" goal=\"a:hunter\">"
                + "<Band template=\"a:vlandian_footman\"/></Adventurer>");
            var service = Service(set);
            var kit = new ScriptTestKit();
            var settlements = new FakeSettlementWorld();
            var context = ScriptContextFor(kit, service);
            context.Settlements = settlements;
            context.SetSettlementScope("town", "town_a");
            const string Give = "<Effect type=\"change_settlement_owner\" adventurer=\"a:aldric\"/>";
            const string Held = "<Condition type=\"settlement_owner_is\" adventurer=\"a:aldric\"/>";

            Assert.Contains("leads no company now", kit.Effect(Give)!.Apply(context).Message);
            Assert.False(kit.Check(Held, context).Passed);

            var aldric = service.Spawn("a:aldric").Company!;
            settlements.HeroClan = h => h == aldric.HeroId ? aldric.ClanId : null;
            Assert.Same(aldric, service.FindNamed("a:aldric"));
            Assert.Equal("{=t_ac}Aldric's Lances", service.NamedCompanyName("a:aldric"));

            Assert.True(kit.Effect(Give)!.Apply(context).Applied);
            Assert.Equal(aldric.ClanId, settlements.Owners["town_a"]);
            Assert.True(kit.Check(Held, context).Passed);
        }

        [Fact]
        public void IsNpcAdventurerChecksTheHeroInTheScope()
        {
            var kit = new ScriptTestKit();
            var service = Service();
            var company = service.Spawn(null).Company!;
            kit.World.Heroes.Add(company.HeroId);
            kit.World.Heroes.Add("someone_else");
            var context = ScriptContextFor(kit, service);
            context.SetScope("rival", company.HeroId);
            context.SetScope("other", "someone_else");
            Assert.True(kit.Check("<Condition type=\"is_npc_adventurer\" scope=\"rival\"/>", context).Passed);
            Assert.False(kit.Check("<Condition type=\"is_npc_adventurer\" scope=\"other\"/>", context).Passed);
            Assert.False(kit.Check("<Condition type=\"is_npc_adventurer\"/>", context).Passed);
        }

        [Fact]
        public void SpawnEffectUsesTheSettlementScope()
        {
            var kit = new ScriptTestKit();
            var service = Service();
            var context = ScriptContextFor(kit, service);
            context.SetSettlementScope("town", "town_c");
            var effect = (SpawnNpcAdventurerEffect)kit.Effect("<Effect type=\"spawn_npc_adventurer\" culture=\"vlandia\" settlement=\"town\"/>")!;
            Assert.Empty(kit.Issues);
            Assert.True(effect.Apply(context).Applied);
            Assert.Single(service.Companies);
            Assert.Equal("town_c", _world.LastSpec!.NearSettlementId);
            Assert.False(_world.LastSpec.AnyTown);
            Assert.Equal("vlandia", _world.LastSpec.CultureId);
        }

        [Fact]
        public void SpawnEffectIsSkippedWhenSwitchedOff()
        {
            var kit = new ScriptTestKit();
            var service = Service(enabled: false);
            var effect = kit.Effect("<Effect type=\"spawn_npc_adventurer\"/>")!;
            Assert.False(effect.Apply(ScriptContextFor(kit, service)).Applied);
            Assert.Empty(service.Companies);
        }

        [Fact]
        public void HireEffectHiresTheCompanyAndTheHiredConditionSeesIt()
        {
            var kit = new ScriptTestKit();
            var service = Service();
            var company = SpawnHunter(service);
            kit.World.Heroes.Add(company.HeroId);
            var context = ScriptContextFor(kit, service);
            context.SetScope("rival", company.HeroId);
            Assert.False(kit.Check("<Condition type=\"has_hired_adventurer\"/>", context).Passed);

            var gold = _world.PlayerGold;
            var effect = (HireNpcAdventurerEffect)kit.Effect("<Effect type=\"hire_npc_adventurer\" scope=\"rival\" free=\"true\"/>")!;
            Assert.True(effect.Free);
            Assert.True(effect.Apply(context).Applied);
            Assert.Equal(gold, _world.PlayerGold);
            Assert.Same(company, service.Hired);
            Assert.True(kit.Check("<Condition type=\"has_hired_adventurer\"/>", context).Passed);
        }

        [Fact]
        public void HireEffectRejectsABadFreeValue()
        {
            var kit = new ScriptTestKit();
            kit.Effect("<Effect type=\"hire_npc_adventurer\" free=\"maybe\"/>");
            Assert.Contains(kit.Issues, i => i.Message.Contains("free"));
        }

        [Fact]
        public void HostileEffectPutsANamedCompanyAtWarAndCanEndIt()
        {
            var set = Load("<Adventurer id=\"a:aldric\" name=\"{=t_a}Aldric\" company=\"{=t_ac}Aldric's Lances\" goal=\"a:hunter\"/>");
            var service = Service(set);
            var kit = new ScriptTestKit();
            var context = ScriptContextFor(kit, service);
            var war = kit.Effect("<Effect type=\"set_npc_adventurer_hostile\" adventurer=\"a:aldric\"/>")!;
            var peace = kit.Effect("<Effect type=\"set_npc_adventurer_hostile\" adventurer=\"a:aldric\" hostile=\"false\"/>")!;
            Assert.Empty(kit.Issues);

            Assert.Contains("leads no company now", war.Apply(context).Message);
            var aldric = service.Spawn("a:aldric").Company!;
            Assert.True(war.Apply(context).Applied);
            Assert.True(aldric.HostileToPlayer);
            Assert.False(war.Apply(context).Applied);
            Assert.True(peace.Apply(context).Applied);
            Assert.False(aldric.HostileToPlayer);

            var line = ((IDescribedScript)war).Describe(context)!;
            Assert.False(line.IsGood);
            Assert.Equal("@company:a:aldric", line.Variables["COMPANY"]);
            Assert.True(((IDescribedScript)peace).Describe(context)!.IsGood);
            Assert.False(war.Apply(kit.Context()).Applied);
        }

        [Fact]
        public void HostileEffectFindsTheCompanyOfTheHeroInTheScope()
        {
            var kit = new ScriptTestKit();
            var service = Service();
            var company = SpawnHunter(service);
            kit.World.Heroes.Add(company.HeroId);
            var context = ScriptContextFor(kit, service);
            context.SetScope("rival", company.HeroId);
            var effect = kit.Effect("<Effect type=\"set_npc_adventurer_hostile\" scope=\"rival\"/>")!;
            Assert.True(effect.Apply(context).Applied);
            Assert.True(company.HostileToPlayer);
            Assert.Equal("@scope:rival", ((IDescribedScript)effect).Describe(context)!.Variables["HERO"]);
            Assert.False(kit.Effect("<Effect type=\"set_npc_adventurer_hostile\" scope=\"root\"/>")!.Apply(context).Applied);
        }

        [Theory]
        [InlineData("<Effect type=\"set_npc_adventurer_hostile\"/>", "adventurer or scope")]
        [InlineData("<Effect type=\"set_npc_adventurer_hostile\" adventurer=\"a:x\" scope=\"rival\"/>", "adventurer or scope")]
        [InlineData("<Effect type=\"set_npc_adventurer_hostile\" adventurer=\"a:x\" hostile=\"maybe\"/>", "hostile")]
        public void HostileEffectReportsBadArguments(string xml, string expected)
        {
            var kit = new ScriptTestKit();
            kit.Effect(xml);
            Assert.Contains(kit.Issues, i => i.Message.Contains(expected));
        }

        [Fact]
        public void HireEffectIsSkippedForAHeroWithNoCompany()
        {
            var kit = new ScriptTestKit();
            var service = Service();
            var effect = kit.Effect("<Effect type=\"hire_npc_adventurer\"/>")!;
            Assert.False(effect.Apply(ScriptContextFor(kit, service)).Applied);
            Assert.Null(service.Hired);
        }
            // ---- Sponsored companies (batch 7 note 5) ----

        private void AddCandidate(string heroId = "comp_1", string culture = "empire") =>
            _world.Candidates.Add(new SponsorCandidate(heroId, "Name of " + heroId, true, culture));

        [Fact]
        public void SponsoringSendsTheHeroOutAsAClanCompanyWithBandsAndAPurse()
        {
            AddCandidate();
            var service = Service();

            var result = service.Sponsor("comp_1");

            Assert.True(result.Ok, result.Reason);
            var company = result.Company!;
            Assert.True(company.Sponsored);
            Assert.Equal("comp_1", company.HeroId);
            Assert.Equal("player_clan", company.ClanId);
            Assert.Equal("a:hunter", company.GoalId);
            Assert.Contains("a:imperial_infantryman", company.Bands);
            Assert.Equal(5000 - NpcAdventurerService.SponsorGold, _world.PlayerGold);
            Assert.Equal(NpcAdventurerService.SponsorGold, _world.Gold("comp_1"));
            Assert.Equal("Party party_s_comp_1", service.NameOf(company));
            Assert.False(_world.Profiles.ContainsKey("comp_1"));
        }

        [Fact]
        public void SponsoringNeedsRoomACandidateGoldAndPrestige()
        {
            var service = Service();
            Assert.False(service.CanSponsor(1000f, out var reason));
            Assert.Contains("companion", reason);

            AddCandidate();
            Assert.True(service.CanSponsor(NpcAdventurerService.SponsorPrestige, out reason), reason);
            Assert.False(service.CanSponsor(NpcAdventurerService.SponsorPrestige - 1, out reason));
            Assert.Contains("Prestige", reason);

            _world.PlayerGold = NpcAdventurerService.SponsorGold - 1;
            Assert.False(service.CanSponsor(1000f, out reason));
            Assert.False(service.Sponsor("comp_1").Ok);
            Assert.True(service.Sponsor("comp_1", charge: false).Ok);

            AddCandidate("comp_2");
            _world.PartyRoom = false;
            Assert.False(service.CanSponsor(1000f, out reason));
            Assert.Contains("another party", reason);
            Assert.False(Service(enabled: false).CanSponsor(out _));
        }

        [Fact]
        public void ASponsoredCompanyIsNeverCountedHiredTurnedHostileOrARival()
        {
            AddCandidate();
            var service = Service(cap: 6);
            var company = service.Sponsor("comp_1").Company!;

            service.MaintainPopulation();

            Assert.Equal(NpcAdventurerService.PopulationFloor, service.RovingCount);
            Assert.Equal(NpcAdventurerService.PopulationFloor + 1, service.Companies.Count);
            Assert.False(service.CanHire(company, out _));
            Assert.False(service.SetHostileToPlayer(company, true, out _));
            Assert.False(company.HostileToPlayer);
            Assert.False(service.CanConfrontPlayer(company));

            _board.Posted.Add(Offer("o1", "town_a", seen: true));
            Assert.True(service.TakeOffer(company, "o1", out var reason), reason);
            Assert.Equal(0, company.Rivalry);
            Assert.Empty(_rivalEvents);
        }

        [Fact]
        public void AnEndedSponsoredCompanyGoesBackToTheGameAndIsNeverRemoved()
        {
            AddCandidate();
            AddCandidate("comp_2");
            var service = Service();
            var first = service.Sponsor("comp_1").Company!;
            var second = service.Sponsor("comp_2", charge: false).Company!;

            Assert.True(service.End(first, "test", remove: true));
            service.OnPartyDisbandStarted(second.PartyId);
            service.FlushRemovals();

            Assert.Empty(service.Companies);
            Assert.Empty(_world.Removed);
            Assert.Equal(new[] { first.PartyId, second.PartyId }, _world.Unlocked);
        }

        [Fact]
        public void TheAskSpendsPrestigeOnlyOnceTheCompanyIsOut()
        {
            AddCandidate();
            var service = Service();
            var prestige = new LOA.Systems.Prestige.PrestigeStore { Amount = 600f };
            _world.Picks = "comp_1";
            _world.CreateFails = "no room on the map";

            Assert.True(service.AskToSponsor(prestige).Applied);
            Assert.Equal(600f, prestige.Amount);
            Assert.Empty(service.Companies);
            Assert.Equal(5000, _world.PlayerGold);

            _world.CreateFails = null;
            Assert.True(service.AskToSponsor(prestige).Applied);
            Assert.Equal(600f - NpcAdventurerService.SponsorPrestige, prestige.Amount);
            Assert.Single(service.Companies);

            prestige.Amount = 10f;
            Assert.False(service.AskToSponsor(prestige).Applied);
            Assert.Equal(2, _world.Asked);
        }

        [Fact]
        public void TheSponsoredFlagSavesAndLoadsAndOldSavesHaveNone()
        {
            AddCandidate();
            var service = Service();
            var sponsored = service.Sponsor("comp_1").Company!;
            var roving = SpawnHunter(service);
            var lines = _state.Save();

            var loaded = new NpcAdventurerState();
            Assert.Equal(0, loaded.Load(lines));
            Assert.True(loaded.Find(sponsored.Id)!.Sponsored);
            Assert.False(loaded.Find(roving.Id)!.Sponsored);

            var old = new NpcAdventurerState();
            Assert.Equal(0, old.Load(lines.Where(l => !l.StartsWith("S|", StringComparison.Ordinal))));
            Assert.False(old.Find(sponsored.Id)!.Sponsored);
        }

        [Fact]
        public void TheSponsorScriptsAreRegisteredAndCheckTheCosts()
        {
            var kit = new ScriptTestKit();
            AddCandidate();
            var service = Service();
            var context = ScriptContextFor(kit, service);
            context.Prestige = new LOA.Systems.Prestige.PrestigeStore { Amount = 100f };
            const string Can = "<Condition type=\"can_sponsor_company\"/>";

            Assert.False(kit.Check(Can, context).Passed);
            context.Prestige.Amount = 1000f;
            Assert.True(kit.Check(Can, context).Passed);

            _world.Picks = "comp_1";
            Assert.True(kit.Effect("<Effect type=\"sponsor_company\"/>")!.Apply(context).Applied);
            Assert.Single(service.Companies);
            Assert.Equal(1000f - NpcAdventurerService.SponsorPrestige, context.Prestige.Amount);
        }
}
}
