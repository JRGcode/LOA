using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Systems.Bands;

namespace LOA.Systems.NpcAdventurers
{
    /// <summary>The result of spawning a company: the company, or why there is none.</summary>
    public readonly struct NpcSpawnResult
    {
        private NpcSpawnResult(NpcCompany? company, string reason)
        {
            Company = company;
            Reason = reason;
        }

        public NpcCompany? Company { get; }

        public string Reason { get; }

        public bool Ok => Company != null;

        public static NpcSpawnResult Done(NpcCompany company) => new NpcSpawnResult(company, string.Empty);

        public static NpcSpawnResult Fail(string reason) => new NpcSpawnResult(null, reason);
    }

    /// <summary>
    /// NPC adventurer companies (C25): keeping the population topped up, each company's daily plan, taking offers from
    /// the player's board, rolling their contracts, buying bands, and the player hiring one. A new, stateless service each
    /// time, over the saved <see cref="NpcAdventurerState"/>. Every game call goes through <see cref="INpcWorld"/> and the
    /// board through <see cref="INpcBoard"/>, so tests run it on a fake map.
    /// </summary>
    public sealed class NpcAdventurerService
    {
        public const string SystemName = "NpcAdventurers";

        /// <summary>The followup event offered when a company takes an offer the player saw.</summary>
        public const string ContractRivalEventId = "loa:contract_rival_confrontation";
        private const float ContractRivalDistance = 12f;

        public const string RivalEventId = "loa:rival_took_contract";

        /// <summary>The longest a hired company follows the player, in days.</summary>
        public const int HireDays = 30;

        /// <summary>A party this close to its target town (map units) has arrived, even if it didn't go in.</summary>
        public const float ArriveDistance = 2f;

        /// <summary>A failed contract costs a company about this share of its men.</summary>
        public const float FailLoss = 0.3f;
        public const int PopulationFloor = 4;

        /// <summary>Batch 7 note 5: sponsoring a company costs this much gold, which becomes its leader's purse.</summary>
        public const int SponsorGold = 5000;

        /// <summary>And this much Prestige, for vouching for the new company.</summary>
        public const int SponsorPrestige = 500;

        /// <summary>A sponsored company starts with this many men when it can't be given bands.</summary>
        public const int SponsorMen = 15;

        private readonly NpcAdventurerState _state;
        private readonly ContentSet? _content;
        private readonly INpcWorld _world;
        private readonly INpcBoard? _board;
        private readonly IRandom _random;
        private readonly IGameClock _clock;
        private readonly bool _enabled;
        private readonly int _cap;
        private readonly bool _bandsEnabled;
        private readonly Action<ScriptLine>? _notify;
        private readonly Action<NpcCompany, NpcOffer>? _rivalTook;

        /// <param name="board">The player's contract board, or null when contracts are off (companies then only travel).</param>
        /// <param name="rivalTook">Called when a company takes an offer the player saw, to offer the rival event.</param>
        public NpcAdventurerService(NpcAdventurerState state, ContentSet? content, INpcWorld world, INpcBoard? board, IRandom random, IGameClock clock,
            bool enabled, int cap, Action<ScriptLine>? notify = null, Action<NpcCompany, NpcOffer>? rivalTook = null, bool bandsEnabled = true)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _content = content;
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _board = board;
            _bandsEnabled = bandsEnabled;
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _enabled = enabled;
            _cap = Math.Max(0, cap);
            _notify = notify;
            _rivalTook = rivalTook;
        }

        public NpcAdventurerState State => _state;

        public bool Enabled => _enabled;

        public int Cap => _cap;

        public int MinimumCompanies => Math.Min(_cap, PopulationFloor);

        public IReadOnlyList<NpcCompany> Companies => _state.Companies;

        /// <summary>The company the player has hired, or null.</summary>
        public NpcCompany? Hired => _state.Hired;

        /// <summary>The companies roaming on their own: every one but those the player sponsored, which don't count to the cap.</summary>
        public int RovingCount => _state.Companies.Count(c => !c.Sponsored);

        /// <summary>A company's name: its clan's, or for a sponsored company (whose clan is the player's) its party's.</summary>
        public string NameOf(NpcCompany company) => company.Sponsored ? _world.PartyName(company.PartyId) : _world.CompanyName(company.ClanId);

        /// <summary>The companions and grown family who could lead a sponsored company now.</summary>
        public IReadOnlyList<SponsorCandidate> SponsorCandidates() =>
            _world.SponsorCandidates().Where(c => _state.FindByHero(c.HeroId) == null).ToList();

        /// <summary>
        /// Batch 7 note 5: true if the player can sponsor a company now (gold and Prestige aside, which the caller checks),
        /// else a reason.
        /// </summary>
        public bool CanSponsor(out string reason)
        {
            if (!_enabled)
            {
                reason = "NPC adventurers are switched off";
                return false;
            }

            if (!_world.ClanHasPartyRoom)
            {
                reason = "your clan can't field another party";
                return false;
            }

            if (SponsorCandidates().Count == 0)
            {
                reason = "no companion or grown family member rides with you";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        /// <summary>True if the player can sponsor a company now and pay for it, else a reason.</summary>
        public bool CanSponsor(float prestige, out string reason)
        {
            if (!CanSponsor(out reason))
            {
                return false;
            }

            if (_world.PlayerGold < SponsorGold)
            {
                reason = $"it costs {SponsorGold} gold";
                return false;
            }

            if (prestige < SponsorPrestige)
            {
                reason = $"it costs {SponsorPrestige} Prestige";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        /// <summary>
        /// Asks the player who leads the sponsored company, then sponsors them: the Prestige is spent once the company
        /// is out, and given back if the game could not make it.
        /// </summary>
        public EffectResult AskToSponsor(LOA.Systems.Prestige.PrestigeStore? prestige)
        {
            if (prestige == null)
            {
                return EffectResult.Skipped("Prestige is not set up in this context");
            }

            if (!CanSponsor(prestige.Amount, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            _world.AskSponsor(SponsorCandidates(), SponsorGold, SponsorPrestige, heroId =>
            {
                if (prestige.Amount < SponsorPrestige)
                {
                    Notify(new ScriptLine("{=loa_npc_sponsor_failed}The company could not ride out: {REASON}.", false, ("REASON", $"it costs {SponsorPrestige} Prestige")));
                    return;
                }

                var result = Sponsor(heroId);
                if (!result.Ok || !prestige.TrySpend(SponsorPrestige))
                {
                    Notify(new ScriptLine("{=loa_npc_sponsor_failed}The company could not ride out: {REASON}.", false, ("REASON", result.Reason)));
                    return;
                }

                Notify(new ScriptLine("{=loa_npc_sponsored}{LEADER} rides out at the head of {COMPANY}. Its renown is your clan's.", true,
                    ("LEADER", _world.HeroName(heroId)), ("COMPANY", NameOf(result.Company!))));
            });
            return EffectResult.Done("asked who leads the sponsored company");
        }

        /// <summary>
        /// Sends the hero out at the head of a new company of the player's clan, with the gold as its purse and starting
        /// bands bought as for a generated company. It works contracts like any company, its pay goes to its purse and its
        /// renown to the player's clan. Null, with a reason, if it can't.
        /// </summary>
        /// <param name="charge">False gives the purse without taking it from the player (the console).</param>
        public NpcSpawnResult Sponsor(string heroId, int gold = SponsorGold, bool charge = true)
        {
            if (!CanSponsor(out var reason))
            {
                return NpcSpawnResult.Fail(reason);
            }

            if (charge && _world.PlayerGold < gold)
            {
                return NpcSpawnResult.Fail($"it costs {gold} gold");
            }

            var candidate = SponsorCandidates().FirstOrDefault(c => c.HeroId == heroId);
            if (candidate == null)
            {
                return NpcSpawnResult.Fail($"{heroId} can't lead a company now");
            }

            var goal = _content?.AdventurerGoals.Entries.Select(e => e.Value).FirstOrDefault(g => g.Behaviour == AdventurerBehaviour.Contracts);
            if (goal == null)
            {
                return NpcSpawnResult.Fail("no adventurer goal works contracts");
            }

            var spec = new NpcSpawnSpec { CultureId = candidate.CultureId, Gold = Math.Max(0, gold), DefaultMen = SponsorMen };
            var startingBands = new List<BandTemplate>();
            if (_bandsEnabled)
            {
                var available = RecruitableBands(candidate.CultureId).ToList();
                var picks = NpcAdventurerPlanner.ChooseStartingBands(
                    available.Select(b => new NpcStarterBand(b.Template.Id, b.Troop.Tier, b.Template.Size)).ToList(), _random);
                startingBands.AddRange(picks.Select(id => available.First(b => b.Template.Id == id).Template));
            }

            foreach (var band in startingBands.GroupBy(b => b.TroopId))
            {
                spec.Troops.Add((band.Key, band.Sum(b => b.Size)));
            }

            NpcCreated? created;
            try
            {
                created = _world.CreateSponsored(heroId, spec, out reason);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to create a sponsored company", ex);
                return NpcSpawnResult.Fail("the game could not make the company: " + ex.Message);
            }

            if (created == null)
            {
                return NpcSpawnResult.Fail(reason);
            }

            var now = _clock.Now;
            var company = new NpcCompany(_state.TakeId(), string.Empty, created.HeroId, created.ClanId, created.PartyId, goal.Id, created.CultureId, now)
            {
                Sponsored = true,
                Met = true,
                NextPlanDay = now + 1,
            };
            company.Bands.AddRange(startingBands.Select(b => b.Id));
            _state.Add(company);
            if (charge)
            {
                _world.ChangePlayerGold(-Math.Max(0, gold));
            }

            LoaLog.Info(SystemName, $"{company.Id} ({Describe(company)}) was sponsored by the player");
            return NpcSpawnResult.Done(company);
        }

        /// <summary>The company by its id, its number ("3" for loa_npc_3), its hero or its party.</summary>
        public NpcCompany? Find(string idOrNumber)
        {
            if (string.IsNullOrEmpty(idOrNumber))
            {
                return null;
            }

            return _state.Find(idOrNumber) ?? _state.Find("loa_npc_" + idOrNumber) ?? _state.FindByHero(idOrNumber) ?? _state.FindByParty(idOrNumber);
        }

        /// <summary>The company a named adventurer (e.g. loa:ragna_grey_pelt) leads now, or null when they aren't out.</summary>
        public NpcCompany? FindNamed(string definitionId) =>
            string.IsNullOrEmpty(definitionId) ? null : _state.Companies.FirstOrDefault(c => c.DefinitionId == definitionId);

        /// <summary>
        /// True when the clan is a company at war with the player (<see cref="NpcCompany.HostileToPlayer"/>). False for
        /// every clan while NPC adventurers are switched off, so the switch also ends those wars. LoaDiplomacyModel asks
        /// this whenever the game checks a war with the player's faction, so it stays cheap.
        /// </summary>
        public bool IsHostileToPlayer(string clanId)
        {
            if (!_enabled)
            {
                return false;
            }

            foreach (var company in _state.Companies)
            {
                if (company.HostileToPlayer && company.ClanId == clanId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Puts the company at war with the player's faction, or ends that war. A hired company that turns hostile is let
        /// go first. False, with a reason, when NPC adventurers are off or it already stands that way.
        /// </summary>
        public bool SetHostileToPlayer(NpcCompany company, bool hostile, out string reason)
        {
            if (!_enabled)
            {
                reason = "NPC adventurers are switched off";
                return false;
            }

            if (hostile && company.Sponsored)
            {
                reason = $"{company.Id} rides for the player's clan";
                return false;
            }

            if (company.HostileToPlayer == hostile)
            {
                reason = $"{company.Id} is already {(hostile ? "at war with" : "at peace with")} the player";
                return false;
            }

            if (hostile)
            {
                Dismiss(company, notify: false);
            }

            company.HostileToPlayer = hostile;
            _world.RefreshWarWithPlayer(company.ClanId);
            LoaLog.Info(SystemName, $"{company.Id} is now {(hostile ? "at war with" : "at peace with")} the player");
            Notify(hostile
                ? new ScriptLine("{=loa_npc_hostile}{COMPANY} is now your enemy.", false, ("COMPANY", NameOf(company)))
                : new ScriptLine("{=loa_npc_hostile_ended}{COMPANY} is no longer your enemy.", true, ("COMPANY", NameOf(company))));
            reason = string.Empty;
            return true;
        }

        /// <summary>A named adventurer's company name (or their own name when it has none) as a localization string, or null.</summary>
        public string? NamedCompanyName(string definitionId)
        {
            var named = string.IsNullOrEmpty(definitionId) ? null : _content?.NamedAdventurers.Find(definitionId);
            return named == null ? null : named.CompanyName ?? named.Name;
        }

        public AdventurerGoalTemplate? Goal(NpcCompany company) => _content?.AdventurerGoals.Find(company.GoalId);

        public void MaintainPopulation()
        {
            FlushRemovals();
            if (!_enabled)
            {
                return;
            }

            while (RovingCount < MinimumCompanies)
            {
                var spawned = Spawn(null, anyTown: true);
                if (!spawned.Ok)
                {
                    LoaLog.Info(SystemName, $"Could not fill an adventurer vacancy: {spawned.Reason}");
                    break;
                }
            }
        }

        /// <summary>Runs once a day: drops companies that are gone, tops up the population, then moves each company along.</summary>
        public bool CanConfrontPlayer(NpcCompany company) => Enabled && State.FindByHero(company.HeroId) == company
            && !company.Sponsored && !company.HostileToPlayer && company.Plan != NpcPlan.Following && _world.HeroActive(company.HeroId)
            && _world.Men(company.PartyId) > 0 && _world.DistanceToPlayer(company.PartyId) <= ContractRivalDistance;

        public NpcCompany? NearbyContractRival() => Companies.Where(CanConfrontPlayer)
            .OrderBy(company => _world.DistanceToPlayer(company.PartyId)).FirstOrDefault();

        public void DailyTick()
        {
            if (!_enabled)
            {
                if (Hired != null)
                {
                    Dismiss(Hired, notify: true);
                }

                return;
            }

            FlushRemovals();
            CheckCompanies();
            if (RovingCount < _cap)
            {
                var spawned = Spawn(null, anyTown: true);
                if (!spawned.Ok)
                {
                    LoaLog.Info(SystemName, $"No company spawned today: {spawned.Reason}");
                }
            }

            foreach (var company in _state.Companies.ToList())
            {
                try
                {
                    TrimToBands(company);
                    Advance(company);
                    UpdateProfile(company);
                }
                catch (Exception ex)
                {
                    LoaLog.Error(SystemName, $"Failed to move {company.Id} along", ex);
                }
            }
        }

        /// <summary>
        /// Drops companies whose hero is gone and has no party, follows a hero who was given a new party, and retires
        /// named companies whose content is gone. Run every day and on load.
        /// </summary>
        public int CheckCompanies()
        {
            var ended = 0;
            foreach (var company in _state.Companies.ToList())
            {
                if (company.DefinitionId.Length > 0 && _content != null && !_content.NamedAdventurers.Contains(company.DefinitionId))
                {
                    End(company, "its adventurer is no longer in the content", remove: true);
                    ended++;
                    continue;
                }

                var party = _world.PartyOf(company.HeroId);
                if (party == null)
                {
                    End(company, _world.HeroActive(company.HeroId) ? "its leader has no party" : "its leader is dead or captured", remove: true);
                    ended++;
                    continue;
                }

                if (party != company.PartyId)
                {
                    LoaLog.Info(SystemName, $"{company.Id} now leads party {party} (was {company.PartyId})");
                    company.PartyId = party;
                    _world.Relock(party);
                    if (company.Plan == NpcPlan.Following)
                    {
                        _world.FollowPlayer(party);
                    }
                    else if (company.Plan == NpcPlan.Travel && company.TargetTownId.Length > 0)
                    {
                        _world.GoTo(party, company.TargetTownId);
                    }
                }
            }

            return ended;
        }

        /// <summary>Puts LOA's control back on every company's party after a load, and its standing order.</summary>
        public void RelockAll()
        {
            CheckCompanies();
            foreach (var company in _state.Companies)
            {
                _world.Relock(company.PartyId);
                if (company.HostileToPlayer)
                {
                    _world.RefreshWarWithPlayer(company.ClanId);
                }

                if (company.Plan == NpcPlan.Following)
                {
                    _world.FollowPlayer(company.PartyId);
                }
                else if (company.Plan == NpcPlan.Travel && company.TargetTownId.Length > 0)
                {
                    _world.GoTo(company.PartyId, company.TargetTownId);
                }
            }
        }

        /// <summary>
        /// Spawns a company: the named adventurer given, or with null the next named adventurer not yet out (and not
        /// retired), else a generated one. cultureId and nearSettlementId override the defaults. With no settlement, it appears
        /// near the player, or at a random town of its culture when anyTown is true (the daily spawn).
        /// </summary>
        public NpcSpawnResult Spawn(string? definitionId, string? cultureId = null, string? nearSettlementId = null,
            bool anyTown = false, bool generatedOnly = false, bool maleLeader = false)
        {
            var goals = _content?.AdventurerGoals.Entries.Select(e => e.Value).ToList() ?? new List<AdventurerGoalTemplate>();
            NamedAdventurerTemplate? named = null;
            if (!string.IsNullOrEmpty(definitionId))
            {
                named = _content?.NamedAdventurers.Find(definitionId!);
                if (named == null)
                {
                    return NpcSpawnResult.Fail($"there is no adventurer \"{definitionId}\"");
                }

                if (named.Unique && _state.Companies.Any(c => c.DefinitionId == named.Id))
                {
                    return NpcSpawnResult.Fail($"{named.Id} is unique and already out");
                }
            }
            else if (!generatedOnly)
            {
                named = _content?.NamedAdventurers.Entries.Select(e => e.Value)
                    .FirstOrDefault(n => !_state.IsRetired(n.Id) && !_state.Companies.Any(c => c.DefinitionId == n.Id));
            }

            var goal = named != null ? goals.FirstOrDefault(g => g.Id == named.Goal) : NpcAdventurerPlanner.ChooseGoal(goals, _random);
            if (goal == null)
            {
                return NpcSpawnResult.Fail(named != null ? $"{named.Id} names goal \"{named.Goal}\", which no content defines" : "no adventurer goal has weight");
            }

            var cultures = _world.Cultures();
            var culture = cultureId ?? named?.Culture;
            if (generatedOnly && (culture == null || !cultures.Contains(culture)))
            {
                return NpcSpawnResult.Fail("the town's culture cannot start an adventurer company");
            }

            if (cultures.Count > 0 && (culture == null || !cultures.Contains(culture)))
            {
                culture = cultures[_random.Next(cultures.Count)];
            }

            var spec = new NpcSpawnSpec
            {
                CultureId = culture,
                HeroName = named?.Name,
                CompanyName = named?.CompanyName,
                NearSettlementId = nearSettlementId ?? named?.SpawnNear,
                AnyTown = anyTown,
                MaleLeader = maleLeader,
                Gold = named?.Gold ?? 1500 + _random.Next(2501),
                DefaultMen = goal.Behaviour == AdventurerBehaviour.Contracts ? 22 + _random.Next(15) : 14 + _random.Next(9),
            };
            var startingBands = new List<BandTemplate>();
            foreach (var band in named?.Bands ?? Array.Empty<AdventurerBandTemplate>())
            {
                var template = _content?.Bands.Find(band.BandId);
                if (template != null)
                {
                    startingBands.AddRange(Enumerable.Repeat(template, band.Count));
                }
            }

            // A generated company starts with several bands of random tiers, so it can stand up to the bandits it meets.
            if (_bandsEnabled && startingBands.Count == 0)
            {
                var available = RecruitableBands(culture).ToList();
                var picks = NpcAdventurerPlanner.ChooseStartingBands(
                    available.Select(b => new NpcStarterBand(b.Template.Id, b.Troop.Tier, b.Template.Size)).ToList(), _random);
                startingBands.AddRange(picks.Select(id => available.First(b => b.Template.Id == id).Template));
            }

            foreach (var band in startingBands.GroupBy(b => b.TroopId))
            {
                spec.Troops.Add((band.Key, band.Sum(b => b.Size)));
            }

            NpcCreated? created;
            string reason;
            try
            {
                created = _world.Create(spec, out reason);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to create a company", ex);
                return NpcSpawnResult.Fail("the game could not make the company: " + ex.Message);
            }

            if (created == null)
            {
                return NpcSpawnResult.Fail(reason);
            }

            var now = _clock.Now;
            var company = new NpcCompany(_state.TakeId(), named?.Id ?? string.Empty, created.HeroId, created.ClanId, created.PartyId, goal.Id,
                created.CultureId, now)
            {
                // Spread the first plans out, so a batch of new companies doesn't plan on the same day.
                NextPlanDay = now + _random.Next(4),
            };
            company.Bands.AddRange(startingBands.Select(b => b.Id));
            _state.Add(company);
            UpdateProfile(company);
            LoaLog.Info(SystemName, $"{company.Id} ({Describe(company)}) appeared");
            return NpcSpawnResult.Done(company);
        }

        /// <summary>Moves one company along its plan for today.</summary>
        public void Advance(NpcCompany company)
        {
            var now = _clock.Now;
            switch (company.Plan)
            {
                case NpcPlan.Following:
                    if (now >= company.HiredUntilDay)
                    {
                        Dismiss(company, notify: true);
                    }

                    break;

                case NpcPlan.Travel:
                    if (company.OfferId.Length > 0)
                    {
                        // A save from C25, when companies rode for the player's contract board: plan again instead.
                        LoaLog.Info(SystemName, $"{company.Id}: was riding for offer {company.OfferId}; companies no longer take contracts, planning again");
                        company.ClearJob();
                        company.NextPlanDay = now;
                        Plan(company);
                    }
                    else if (HasArrived(company))
                    {
                        Arrive(company);
                    }

                    break;

                case NpcPlan.Working:
                    if (now >= company.WorkDueDay)
                    {
                        Resolve(company);
                    }

                    break;

                default:
                    if (now >= company.NextPlanDay)
                    {
                        Plan(company);
                    }

                    break;
            }
        }

        /// <summary>A company entered a settlement: if it was riding there, it has arrived.</summary>
        public void OnSettlementEntered(string partyId, string settlementId)
        {
            var company = _state.FindByParty(partyId);
            if (_enabled && company != null && company.Plan == NpcPlan.Travel && company.TargetTownId == settlementId)
            {
                Arrive(company);
            }
        }

        /// <summary>
        /// Chooses what the company does next and gives the order. Buys a band first if a working company has spare gold.
        /// Companies never take the player's contracts (the notes batch after C25): they do their goal's own jobs.
        /// </summary>
        public NpcDecision Plan(NpcCompany company)
        {
            var now = _clock.Now;
            var behaviour = Goal(company)?.Behaviour ?? AdventurerBehaviour.Wander;
            BuyBand(company);

            var men = _world.Men(company.PartyId);
            var town = _world.TownOf(company.PartyId);
            var decision = NpcAdventurerPlanner.Choose(behaviour, men, town, Jobs(company),
                _world.TownsNear(company.PartyId, NpcAdventurerPlanner.TownsToConsider), _random);
            company.NextPlanDay = now + NpcAdventurerPlanner.PlanGap(_random);
            switch (decision.Kind)
            {
                case NpcDecisionKind.Job:
                    company.Plan = NpcPlan.Travel;
                    company.TargetTownId = decision.TownId!;
                    company.OfferId = string.Empty;
                    company.WorkTemplateId = decision.JobId!;
                    if (town == decision.TownId)
                    {
                        Arrive(company);
                    }
                    else
                    {
                        _world.GoTo(company.PartyId, decision.TownId!);
                    }

                    break;

                case NpcDecisionKind.Travel:
                    company.Plan = NpcPlan.Travel;
                    company.TargetTownId = decision.TownId!;
                    company.OfferId = string.Empty;
                    company.WorkTemplateId = string.Empty;
                    _world.GoTo(company.PartyId, decision.TownId!);
                    break;
            }

            LoaLog.Info(SystemName, $"{company.Id} plans: {decision.Kind}{(decision.TownId == null ? string.Empty : " to " + decision.TownId)}"
                + $"{(decision.JobId == null ? string.Empty : " for " + decision.JobId)} ({men} men)");
            return decision;
        }

        /// <summary>
        /// The company takes the offer now, wherever it is: the offer leaves the board, and if the player saw it the
        /// rivalry grows and the rival event is offered. False, with a reason, if it can't. Since the notes batch after
        /// C25 only the loa.npc_take console command calls this, to test the rival event; planning never does.
        /// </summary>
        public bool TakeOffer(NpcCompany company, string offerId, out string reason)
        {
            if (_board == null)
            {
                reason = "contracts are off";
                return false;
            }

            if (company.Plan == NpcPlan.Following || company.Plan == NpcPlan.Working)
            {
                reason = $"{company.Id} is {(company.Plan == NpcPlan.Following ? "hired by the player" : "already on a contract")}";
                return false;
            }

            var offer = _board.Take(offerId);
            if (offer == null)
            {
                reason = $"there is no offer \"{offerId}\" on the board";
                return false;
            }

            var now = _clock.Now;
            company.ClearJob();
            company.Plan = NpcPlan.Working;
            company.TargetTownId = offer.TownId;
            company.WorkTemplateId = offer.TemplateId;
            company.WorkDueDay = now + NpcAdventurerPlanner.WorkDays(offer.Tier, _random);
            company.WorkGold = offer.Gold;
            company.WorkPrestige = offer.Prestige;
            company.WorkEnemyMen = offer.EnemyMen;
            company.WorkWasSeen = offer.SeenByPlayer;
            _world.Release(company.PartyId, offer.TownId);
            LoaLog.Info(SystemName, $"{company.Id} took {offer.Id} ({offer.TemplateId} tier {offer.Tier}) in {offer.TownId}{(offer.SeenByPlayer ? ", which the player saw" : string.Empty)}");
            if (offer.SeenByPlayer && !company.Sponsored)
            {
                company.Rivalry++;
                Notify(new ScriptLine("{=loa_npc_rival_took}{COMPANY} took the {CONTRACT} contract in {TOWN} before you could.", false,
                    ("COMPANY", NameOf(company)), ("CONTRACT", offer.Name), ("TOWN", _world.SettlementName(offer.TownId))));
                try
                {
                    _rivalTook?.Invoke(company, offer);
                }
                catch (Exception ex)
                {
                    LoaLog.Error(SystemName, $"Failed to offer the rival event for {company.Id}", ex);
                }
            }

            reason = string.Empty;
            return true;
        }

        /// <summary>Rolls the company's contract: on success it is paid and gains Prestige and renown, on failure it loses men.</summary>
        public bool Resolve(NpcCompany company)
        {
            var men = _world.Men(company.PartyId);
            var success = _random.NextFloat() < NpcAdventurerPlanner.SuccessChance(men, company.WorkEnemyMen);
            if (success)
            {
                _world.ChangeGold(company.HeroId, company.WorkGold);
                company.Prestige += company.WorkPrestige;
                _world.AddRenown(company.ClanId, company.WorkPrestige / 10f);
                company.ContractsDone++;
                if (company.Sponsored)
                {
                    Notify(new ScriptLine("{=loa_npc_sponsored_done}{COMPANY} finished a contract: {GOLD} gold for its purse, and renown for your clan.", true,
                        ("COMPANY", NameOf(company)), ("GOLD", company.WorkGold.ToString(System.Globalization.CultureInfo.InvariantCulture))));
                }
            }
            else
            {
                _world.LoseMen(company.PartyId, FailLoss);
                company.ContractsFailed++;
            }

            LoaLog.Info(SystemName, $"{company.Id} {(success ? "carried out" : "failed")} its {company.WorkTemplateId} job ({men} men against {company.WorkEnemyMen})");
            var town = company.TargetTownId;
            company.ClearJob();
            company.NextPlanDay = _clock.Now + 1;
            _world.Release(company.PartyId, town.Length > 0 ? town : null);
            return success;
        }

        /// <summary>
        /// A company grows only through its bands: once a day, any regular man its bands don't cover leaves (freed
        /// prisoners, or anything else that slipped past the recruitment closures). Off when Bands is off or the company
        /// holds no band, so older companies and band-less play keep their men. Returns how many left.
        /// </summary>
        public int TrimToBands(NpcCompany company)
        {
            if (!_bandsEnabled || _content == null || company.Bands.Count == 0)
            {
                return 0;
            }

            var allowed = company.Bands.Select(id => _content.Bands.Find(id)).OfType<BandTemplate>()
                .GroupBy(b => b.TroopId, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Sum(b => b.Size), StringComparer.Ordinal);
            if (allowed.Count == 0)
            {
                return 0;
            }

            var removed = _world.TrimToBands(company.PartyId, allowed);
            if (removed > 0)
            {
                LoaLog.Info(SystemName, $"{company.Id} turned away {removed} men its bands don't cover");
            }

            return removed;
        }

        /// <summary>Buys a band with spare gold, if the company can afford one of its culture. Returns the band bought, or null.</summary>
        public string? BuyBand(NpcCompany company)
        {
            if (!_bandsEnabled || _content == null)
            {
                return null;
            }

            var owned = company.Bands.Select(id => _content.Bands.Find(id)).OfType<BandTemplate>().ToList();
            var fullSize = owned.Sum(b => b.Size);
            var men = _world.Men(company.PartyId);
            var gold = _world.Gold(company.HeroId);
            var refillFactor = BandService.CompanyFactorFor(owned.Count, fullSize);
            foreach (var group in owned.GroupBy(b => b.TroopId))
            {
                var missing = Math.Min(group.Sum(b => b.Size) - _world.TroopCount(company.PartyId, group.Key),
                    NpcAdventurerPlanner.MaxMen - men);
                if (missing <= 0)
                {
                    continue;
                }

                var cost = BandPrice(company, group.Key, missing, refillFactor, StatKeys.BandRefillCost);
                if (cost <= gold - NpcAdventurerPlanner.GoldReserve && _world.AddTroops(company.PartyId, group.Key, missing))
                {
                    _world.ChangeGold(company.HeroId, -cost);
                    LoaLog.Info(SystemName, $"{company.Id} refilled {missing} {group.Key} for {cost}");
                    return group.First().Id;
                }
            }

            if (owned.Count >= NpcAdventurerPlanner.MaxBands)
            {
                return null;
            }

            var bands = RecruitableBands(company.CultureId).Select(b => b.Template)
                .Where(b => b.Size <= NpcAdventurerPlanner.MaxMen - men)
                .Select(b => new NpcBandChoice(b.Id, b.TroopId, b.Size,
                    BandPrice(company, b.TroopId, b.Size, BandService.CompanyFactorFor(owned.Count + 1, fullSize + b.Size), StatKeys.BandRecruitCost)))
                .ToList();
            var choice = NpcAdventurerPlanner.ChooseBand(men, gold, bands, _random);
            if (choice == null)
            {
                return null;
            }

            var bought = choice.Value;
            if (!_world.AddTroops(company.PartyId, bought.TroopId, bought.Size))
            {
                return null;
            }

            _world.ChangeGold(company.HeroId, -bought.Cost);
            company.Bands.Add(bought.BandId);
            LoaLog.Info(SystemName, $"{company.Id} bought {bought.BandId} ({bought.Size} men) for {bought.Cost}");
            return bought.BandId;
        }

        private IEnumerable<(BandTemplate Template, TroopInfo Troop)> RecruitableBands(string? culture)
        {
            if (_content == null)
            {
                yield break;
            }

            foreach (var entry in _content.Bands.Entries)
            {
                var band = entry.Value;
                if (band.Recruitable && _world.Troop(band.TroopId) is TroopInfo troop && CampRecruitment.IsOpenByCulture(band, troop, culture, CampRecruitment.NpcMinTier, CampRecruitment.NpcMaxTier))
                {
                    yield return (band, troop);
                }
            }
        }

        private int BandPrice(NpcCompany company, string troopId, int men, float factor, string stat) =>
            PriceQuote.Create(_world.TroopCost(company.HeroId, troopId), men, factor,
                new StatBreakdown(stat, Array.Empty<Modifier>(), 0, 0, 0),
                stat == StatKeys.BandRecruitCost ? PriceQuote.RecruitmentMarkup : PriceQuote.BandMarkup).Total;

        /// <summary>What the player pays to hire the company now.</summary>
        public int HireCost(NpcCompany company) => NpcAdventurerPlanner.HireCost(_world.Men(company.PartyId), company.Rivalry);

        /// <summary>True if the player can hire the company now (gold aside), else a reason.</summary>
        public bool CanHire(NpcCompany company, out string reason)
        {
            if (!_enabled)
            {
                reason = "NPC adventurers are switched off";
                return false;
            }

            if (company.Plan == NpcPlan.Following)
            {
                reason = "already hired";
                return false;
            }

            if (company.Sponsored)
            {
                reason = "it rides for your clan";
                return false;
            }

            if (company.HostileToPlayer)
            {
                reason = "it is at war with you";
                return false;
            }

            if (company.Plan == NpcPlan.Working)
            {
                reason = "on a contract of its own";
                return false;
            }

            if (Hired != null)
            {
                reason = $"you have already hired {NameOf(Hired)}";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        /// <summary>
        /// Hires the company: the player pays (unless free), and it follows them and joins their battles until their next
        /// contract ends or <see cref="HireDays"/> pass. False, with a reason, if it can't.
        /// </summary>
        public bool Hire(NpcCompany company, bool free, out string reason)
        {
            if (!CanHire(company, out reason))
            {
                return false;
            }

            var cost = free ? 0 : HireCost(company);
            if (cost > _world.PlayerGold)
            {
                reason = $"hiring costs {cost} denars and you have {_world.PlayerGold}";
                return false;
            }

            if (cost > 0)
            {
                _world.ChangePlayerGold(-cost);
                _world.ChangeGold(company.HeroId, cost);
            }

            company.ClearJob();
            company.Plan = NpcPlan.Following;
            company.HiredUntilDay = _clock.Now + HireDays;
            company.Met = true;
            _world.FollowPlayer(company.PartyId);
            LoaLog.Info(SystemName, $"The player hired {company.Id} for {cost}");
            Notify(new ScriptLine("{=loa_npc_hired}{COMPANY} rides with you until your next contract is done.", true,
                ("COMPANY", NameOf(company))));
            return true;
        }

        /// <summary>Lets a hired company go. False if it wasn't hired.</summary>
        public bool Dismiss(NpcCompany company, bool notify)
        {
            if (company.Plan != NpcPlan.Following)
            {
                return false;
            }

            company.ClearJob();
            company.NextPlanDay = _clock.Now + 1;
            _world.Release(company.PartyId, null);
            LoaLog.Info(SystemName, $"{company.Id} is no longer hired");
            if (notify)
            {
                Notify(new ScriptLine("{=loa_npc_dismissed}{COMPANY} goes its own way.", true, ("COMPANY", NameOf(company))));
            }

            return true;
        }

        /// <summary>One of the player's contracts ended: a hired company's job is done.</summary>
        public void OnPlayerContractEnded()
        {
            var hired = Hired;
            if (hired != null)
            {
                Dismiss(hired, notify: true);
            }
        }

        /// <summary>The player spoke to the company's leader.</summary>
        public void Meet(NpcCompany company) => company.Met = true;

        /// <summary>A party was destroyed: if it was a company's, and its leader has no other party, the company ends.</summary>
        public void OnPartyDestroyed(string partyId)
        {
            var company = _state.FindByParty(partyId);
            if (company != null && _world.PartyOf(company.HeroId) is var party && (party == null || party == partyId))
            {
                // Inside the game's MobilePartyDestroyed event: the party isn't removed yet, so the rest waits.
                End(company, "its party was destroyed", remove: true, defer: true);
            }
        }

        /// <summary>
        /// The game started disbanding a party (the clan screen's Disband, among others): a sponsored company's ends and its
        /// party goes back to the game, which takes it apart.
        /// </summary>
        public void OnPartyDisbandStarted(string partyId)
        {
            var company = _state.FindByParty(partyId);
            if (company != null && company.Sponsored)
            {
                End(company, "the player disbanded it", remove: false);
            }
        }

        /// <summary>A hero died: if they led a company, it ends.</summary>
        public void OnHeroKilled(string heroId)
        {
            var company = _state.FindByHero(heroId);
            if (company != null)
            {
                End(company, "its leader died", remove: true, defer: true);
            }
        }

        /// <summary>Takes apart the companies that ended inside a game event. Run every hour and before the daily plan.</summary>
        public int FlushRemovals()
        {
            var removals = _state.TakeRemovals();
            foreach (var removal in removals)
            {
                try
                {
                    _world.Remove(removal.HeroId, removal.ClanId, removal.PartyId);
                }
                catch (Exception ex)
                {
                    LoaLog.Error(SystemName, $"Failed to take {removal.CompanyId} out of the game", ex);
                }
            }

            return removals.Count;
        }

        /// <summary>
        /// Ends the company: forgets it and, with remove, takes what is left of it out of the game. A unique named
        /// adventurer is retired, so it doesn't come back.
        /// </summary>
        public bool End(NpcCompany company, string reason, bool remove, bool defer = false)
        {
            if (!_state.Remove(company))
            {
                return false;
            }

            if (company.DefinitionId.Length > 0 && (_content?.NamedAdventurers.Find(company.DefinitionId)?.Unique ?? true))
            {
                _state.Retire(company.DefinitionId);
            }

            if (company.Sponsored)
            {
                // The party and its leader belong to the player's clan: they stay, run by the game again.
                try
                {
                    _world.Unlock(company.PartyId);
                }
                catch (Exception ex)
                {
                    LoaLog.Error(SystemName, $"Failed to hand {company.Id}'s party back to the game", ex);
                }
            }
            else if (remove && defer)
            {
                _state.QueueRemoval(new NpcRemoval(company.Id, company.HeroId, company.ClanId, company.PartyId));
            }
            else if (remove)
            {
                try
                {
                    _world.Remove(company.HeroId, company.ClanId, company.PartyId);
                }
                catch (Exception ex)
                {
                    LoaLog.Error(SystemName, $"Failed to take {company.Id} out of the game", ex);
                }
            }

            LoaLog.Info(SystemName, $"{company.Id} ended: {reason}");
            return true;
        }

        /// <summary>A line for the console and the log.</summary>
        public string Describe(NpcCompany company)
        {
            var job = company.Plan switch
            {
                NpcPlan.Travel => company.WorkTemplateId.Length > 0 ? $"riding to {company.TargetTownId} for {company.WorkTemplateId}" : $"riding to {company.TargetTownId}",
                NpcPlan.Working => $"on {company.WorkTemplateId} until day {company.WorkDueDay.ToString("0.#", CultureInfo.InvariantCulture)}",
                NpcPlan.Following => $"hired until day {company.HiredUntilDay.ToString("0.#", CultureInfo.InvariantCulture)}",
                _ => $"idle, plans on day {company.NextPlanDay.ToString("0.#", CultureInfo.InvariantCulture)}",
            };
            return $"{NameOf(company)} led by {_world.HeroName(company.HeroId)}, {company.GoalId}, {_world.Men(company.PartyId)} men in {company.Bands.Count} registered bands, "
                + $"{_world.Gold(company.HeroId)} gold, {company.Prestige} Prestige, rivalry {company.Rivalry}, {company.ContractsDone} done/{company.ContractsFailed} failed, {job}";
        }

        private bool HasArrived(NpcCompany company) =>
            company.TargetTownId.Length > 0
            && (_world.TownOf(company.PartyId) == company.TargetTownId || _world.Distance(company.PartyId, company.TargetTownId) <= ArriveDistance);

        /// <summary>Writes what the company is doing into its leader's encyclopedia entry. Never throws.</summary>
        public void UpdateProfile(NpcCompany company)
        {
            if (company.Sponsored)
            {
                // The leader is the player's companion or kin: their encyclopedia page stays their own.
                return;
            }

            try
            {
                var goal = Goal(company);
                var job = company.WorkTemplateId.Length > 0 ? _content?.AdventurerJobs.Find(company.WorkTemplateId) : null;
                var activity = company.Plan switch
                {
                    NpcPlan.Following => NpcActivity.Hired,
                    NpcPlan.Working => NpcActivity.Working,
                    NpcPlan.Travel => job != null ? NpcActivity.ToJob : NpcActivity.Riding,
                    _ => NpcActivity.Resting,
                };
                _world.SetProfile(company.HeroId, new NpcProfile
                {
                    GoalName = goal?.Name ?? "{=loa_npc_goal_unknown_name}Adventurer",
                    GoalDescription = goal?.Description ?? string.Empty,
                    Activity = activity,
                    TownId = company.TargetTownId.Length > 0 ? company.TargetTownId : _world.TownOf(company.PartyId),
                    JobName = job?.Name,
                    Done = company.ContractsDone,
                    Failed = company.ContractsFailed,
                });
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not update {company.Id}'s profile: {ex.Message}");
            }
        }

        /// <summary>The jobs of the company's goal.</summary>
        private IReadOnlyList<AdventurerJobTemplate> Jobs(NpcCompany company) =>
            _content == null
                ? Array.Empty<AdventurerJobTemplate>()
                : _content.AdventurerJobs.Entries.Select(e => e.Value).Where(j => j.Goal == company.GoalId).ToList();

        private void Arrive(NpcCompany company)
        {
            var job = company.WorkTemplateId.Length > 0 ? _content?.AdventurerJobs.Find(company.WorkTemplateId) : null;
            if (job != null)
            {
                StartJob(company, job);
                return;
            }

            var town = company.TargetTownId;
            company.ClearJob();
            company.NextPlanDay = Math.Max(company.NextPlanDay, _clock.Now + 1);
            _world.Release(company.PartyId, town.Length > 0 ? town : null);
        }

        /// <summary>The company reached its job's town: it works there for the job's days, plus up to 2.</summary>
        private void StartJob(NpcCompany company, AdventurerJobTemplate job)
        {
            var town = company.TargetTownId;
            company.Plan = NpcPlan.Working;
            company.OfferId = string.Empty;
            company.WorkTemplateId = job.Id;
            company.WorkDueDay = _clock.Now + job.Days + _random.Next(3);
            company.WorkGold = NpcAdventurerPlanner.JobGold(job.Gold, _random);
            company.WorkPrestige = job.Prestige;
            company.WorkEnemyMen = job.Danger;
            company.WorkWasSeen = false;
            _world.Release(company.PartyId, town.Length > 0 ? town : null);
            LoaLog.Info(SystemName, $"{company.Id} started {job.Id} in {town} until day {company.WorkDueDay.ToString("0.#", CultureInfo.InvariantCulture)}");
        }

        private void Notify(ScriptLine line)
        {
            try
            {
                _notify?.Invoke(line);
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not show {line.Template}: {ex.Message}");
            }
        }
    }
}
