using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;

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
        public const string RivalEventId = "loa:rival_took_contract";

        /// <summary>The longest a hired company follows the player, in days.</summary>
        public const int HireDays = 30;

        /// <summary>A party this close to its target town (map units) has arrived, even if it didn't go in.</summary>
        public const float ArriveDistance = 2f;

        /// <summary>A failed contract costs a company about this share of its men.</summary>
        public const float FailLoss = 0.3f;

        private readonly NpcAdventurerState _state;
        private readonly ContentSet? _content;
        private readonly INpcWorld _world;
        private readonly INpcBoard? _board;
        private readonly IRandom _random;
        private readonly IGameClock _clock;
        private readonly bool _enabled;
        private readonly int _cap;
        private readonly Action<ScriptLine>? _notify;
        private readonly Action<NpcCompany, NpcOffer>? _rivalTook;

        /// <param name="board">The player's contract board, or null when contracts are off (companies then only travel).</param>
        /// <param name="rivalTook">Called when a company takes an offer the player saw, to offer the rival event.</param>
        public NpcAdventurerService(NpcAdventurerState state, ContentSet? content, INpcWorld world, INpcBoard? board, IRandom random, IGameClock clock,
            bool enabled, int cap, Action<ScriptLine>? notify = null, Action<NpcCompany, NpcOffer>? rivalTook = null)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _content = content;
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _board = board;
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

        public IReadOnlyList<NpcCompany> Companies => _state.Companies;

        /// <summary>The company the player has hired, or null.</summary>
        public NpcCompany? Hired => _state.Hired;

        /// <summary>The company by its id, its number ("3" for loa_npc_3), its hero or its party.</summary>
        public NpcCompany? Find(string idOrNumber)
        {
            if (string.IsNullOrEmpty(idOrNumber))
            {
                return null;
            }

            return _state.Find(idOrNumber) ?? _state.Find("loa_npc_" + idOrNumber) ?? _state.FindByHero(idOrNumber) ?? _state.FindByParty(idOrNumber);
        }

        public AdventurerGoalTemplate? Goal(NpcCompany company) => _content?.AdventurerGoals.Find(company.GoalId);

        /// <summary>Runs once a day: drops companies that are gone, tops up the population, then moves each company along.</summary>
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

            CheckCompanies();
            if (_state.Companies.Count < _cap)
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
                    Advance(company);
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
        public NpcSpawnResult Spawn(string? definitionId, string? cultureId = null, string? nearSettlementId = null, bool anyTown = false)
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
            else
            {
                named = _content?.NamedAdventurers.Entries.Select(e => e.Value)
                    .FirstOrDefault(n => !_state.IsRetired(n.Id) && !_state.Companies.Any(c => c.DefinitionId == n.Id));
            }

            var goal = named != null ? goals.FirstOrDefault(g => g.Id == named.Goal) : NpcAdventurerPlanner.ChooseGoal(goals, _random);
            if (goal == null)
            {
                return NpcSpawnResult.Fail(named != null ? $"{named.Id} names goal \"{named.Goal}\", which no content defines" : "no adventurer goal has weight");
            }

            var spec = new NpcSpawnSpec
            {
                CultureId = cultureId ?? named?.Culture,
                HeroName = named?.Name,
                CompanyName = named?.CompanyName,
                NearSettlementId = nearSettlementId ?? named?.SpawnNear,
                AnyTown = anyTown,
                Gold = named?.Gold ?? 800 + _random.Next(1501),
                DefaultMen = goal.Behaviour == AdventurerBehaviour.Contracts ? 12 + _random.Next(11) : 6 + _random.Next(7),
            };
            foreach (var band in named?.Bands ?? Array.Empty<AdventurerBandTemplate>())
            {
                var template = _content?.Bands.Find(band.BandId);
                if (template != null)
                {
                    spec.Troops.Add((template.TroopId, template.Size * band.Count));
                }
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
            _state.Add(company);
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
                    if (company.OfferId.Length > 0 && FindOffer(company.OfferId) == null)
                    {
                        LoaLog.Info(SystemName, $"{company.Id}: offer {company.OfferId} is gone, planning again");
                        company.ClearJob();
                        company.NextPlanDay = now + 1;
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

        /// <summary>Chooses what the company does next and gives the order. Buys a band first if a fortune hunter has spare gold.</summary>
        public NpcDecision Plan(NpcCompany company)
        {
            var now = _clock.Now;
            var behaviour = Goal(company)?.Behaviour ?? AdventurerBehaviour.Wander;
            if (behaviour == AdventurerBehaviour.Contracts)
            {
                BuyBand(company);
            }

            var men = _world.Men(company.PartyId);
            var town = _world.TownOf(company.PartyId);
            var offers = behaviour == AdventurerBehaviour.Contracts ? OfferChoices(company) : new List<NpcOfferChoice>();
            var decision = NpcAdventurerPlanner.Choose(behaviour, men, town, offers, _world.TownsNear(company.PartyId, NpcAdventurerPlanner.NearTowns + 1), _random);
            company.NextPlanDay = now + NpcAdventurerPlanner.PlanGap(_random);
            switch (decision.Kind)
            {
                case NpcDecisionKind.TakeOffer:
                    company.Plan = NpcPlan.Travel;
                    company.TargetTownId = decision.TownId!;
                    company.OfferId = decision.OfferId!;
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
                    _world.GoTo(company.PartyId, decision.TownId!);
                    break;
            }

            LoaLog.Info(SystemName, $"{company.Id} plans: {decision.Kind}{(decision.TownId == null ? string.Empty : " to " + decision.TownId)}"
                + $"{(decision.OfferId == null ? string.Empty : " for " + decision.OfferId)} ({men} men)");
            return decision;
        }

        /// <summary>
        /// The company takes the offer now, wherever it is: the offer leaves the board, and if the player saw it the
        /// rivalry grows and the rival event is offered. False, with a reason, if it can't.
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
            if (offer.SeenByPlayer)
            {
                company.Rivalry++;
                Notify(new ScriptLine("{=loa_npc_rival_took}{COMPANY} took the {CONTRACT} contract in {TOWN} before you could.", false,
                    ("COMPANY", _world.CompanyName(company.ClanId)), ("CONTRACT", offer.Name), ("TOWN", _world.SettlementName(offer.TownId))));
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
            }
            else
            {
                _world.LoseMen(company.PartyId, FailLoss);
                company.ContractsFailed++;
            }

            LoaLog.Info(SystemName, $"{company.Id} {(success ? "carried out" : "failed")} its {company.WorkTemplateId} contract ({men} men against {company.WorkEnemyMen})");
            var town = company.TargetTownId;
            company.ClearJob();
            company.NextPlanDay = _clock.Now + 1;
            _world.Release(company.PartyId, town.Length > 0 ? town : null);
            return success;
        }

        /// <summary>Buys a band with spare gold, if the company can afford one of its culture. Returns the band bought, or null.</summary>
        public string? BuyBand(NpcCompany company)
        {
            if (_content == null)
            {
                return null;
            }

            var bands = new List<NpcBandChoice>();
            foreach (var band in _content.Bands.Entries.Select(e => e.Value).Where(b => b.Recruitable))
            {
                if (!band.IsForCulture(company.CultureId, _world.TroopCulture(band.TroopId)))
                {
                    continue;
                }

                bands.Add(new NpcBandChoice(band.Id, band.TroopId, band.Size, NpcAdventurerPlanner.BandCost(_world.TroopCost(band.TroopId), band.Size)));
            }

            var choice = NpcAdventurerPlanner.ChooseBand(_world.Men(company.PartyId), _world.Gold(company.HeroId), bands, _random);
            if (choice == null)
            {
                return null;
            }

            var bought = choice.Value;
            _world.ChangeGold(company.HeroId, -bought.Cost);
            _world.AddTroops(company.PartyId, bought.TroopId, bought.Size);
            LoaLog.Info(SystemName, $"{company.Id} bought {bought.BandId} ({bought.Size} men) for {bought.Cost}");
            return bought.BandId;
        }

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

            if (company.Plan == NpcPlan.Working)
            {
                reason = "on a contract of its own";
                return false;
            }

            if (Hired != null)
            {
                reason = $"you have already hired {_world.CompanyName(Hired.ClanId)}";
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
                ("COMPANY", _world.CompanyName(company.ClanId))));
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
                Notify(new ScriptLine("{=loa_npc_dismissed}{COMPANY} goes its own way.", true, ("COMPANY", _world.CompanyName(company.ClanId))));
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
                End(company, "its party was destroyed", remove: true);
            }
        }

        /// <summary>A hero died: if they led a company, it ends.</summary>
        public void OnHeroKilled(string heroId)
        {
            var company = _state.FindByHero(heroId);
            if (company != null)
            {
                End(company, "its leader died", remove: true);
            }
        }

        /// <summary>
        /// Ends the company: forgets it and, with remove, takes what is left of it out of the game. A unique named
        /// adventurer is retired, so it doesn't come back.
        /// </summary>
        public bool End(NpcCompany company, string reason, bool remove)
        {
            if (!_state.Remove(company))
            {
                return false;
            }

            if (company.DefinitionId.Length > 0 && (_content?.NamedAdventurers.Find(company.DefinitionId)?.Unique ?? true))
            {
                _state.Retire(company.DefinitionId);
            }

            if (remove)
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
                NpcPlan.Travel => company.OfferId.Length > 0 ? $"riding to {company.TargetTownId} for {company.OfferId}" : $"riding to {company.TargetTownId}",
                NpcPlan.Working => $"on {company.WorkTemplateId} until day {company.WorkDueDay.ToString("0.#", CultureInfo.InvariantCulture)}",
                NpcPlan.Following => $"hired until day {company.HiredUntilDay.ToString("0.#", CultureInfo.InvariantCulture)}",
                _ => $"idle, plans on day {company.NextPlanDay.ToString("0.#", CultureInfo.InvariantCulture)}",
            };
            return $"{_world.CompanyName(company.ClanId)} led by {_world.HeroName(company.HeroId)}, {company.GoalId}, {_world.Men(company.PartyId)} men, "
                + $"{_world.Gold(company.HeroId)} gold, {company.Prestige} Prestige, rivalry {company.Rivalry}, {company.ContractsDone} done/{company.ContractsFailed} failed, {job}";
        }

        private bool HasArrived(NpcCompany company) =>
            company.TargetTownId.Length > 0
            && (_world.TownOf(company.PartyId) == company.TargetTownId || _world.Distance(company.PartyId, company.TargetTownId) <= ArriveDistance);

        private void Arrive(NpcCompany company)
        {
            if (company.OfferId.Length > 0)
            {
                if (TakeOffer(company, company.OfferId, out var reason))
                {
                    return;
                }

                LoaLog.Info(SystemName, $"{company.Id} reached {company.TargetTownId} but could not take {company.OfferId}: {reason}");
            }

            var town = company.TargetTownId;
            company.ClearJob();
            company.NextPlanDay = Math.Max(company.NextPlanDay, _clock.Now + 1);
            _world.Release(company.PartyId, town.Length > 0 ? town : null);
        }

        private NpcOffer? FindOffer(string offerId) => _board?.Offers().FirstOrDefault(o => o.Id == offerId);

        /// <summary>The board's offers no other company is already riding for, with this company's distance to each.</summary>
        private List<NpcOfferChoice> OfferChoices(NpcCompany company)
        {
            if (_board == null)
            {
                return new List<NpcOfferChoice>();
            }

            var claimed = new HashSet<string>(_state.Companies.Where(c => c != company && c.OfferId.Length > 0).Select(c => c.OfferId), StringComparer.Ordinal);
            return _board.Offers().Where(o => !claimed.Contains(o.Id)).Select(o => new NpcOfferChoice(o, _world.Distance(company.PartyId, o.TownId))).ToList();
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
