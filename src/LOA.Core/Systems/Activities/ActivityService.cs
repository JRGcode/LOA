using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.Systems.Artifacts;
using LOA.Systems.Events;

namespace LOA.Systems.Activities
{
    /// <summary>One line of an activity's success chance, for its tooltip.</summary>
    public sealed class ActivityChanceLine
    {
        public ActivityChanceLine(string text, int value)
        {
            Text = text;
            Value = value;
        }

        /// <summary>A text template, such as "{=loa_hunt_chance_bow}Bow skill", or a modifier's source name.</summary>
        public string Text { get; }

        public int Value { get; }
    }

    /// <summary>An activity's success chance and every line that makes it up.</summary>
    public sealed class ActivityChance
    {
        public ActivityChance(int total, IReadOnlyList<ActivityChanceLine> lines)
        {
            Total = total;
            Lines = lines;
        }

        /// <summary>The chance in percent, held to the activity's limits.</summary>
        public int Total { get; }

        public IReadOnlyList<ActivityChanceLine> Lines { get; }
    }

    /// <summary>
    /// Activities (the hunt first): planning, the site, the pursuit, the dilemmas and the final roll. Plain logic over
    /// <see cref="ActivityState"/>; the game is reached through <see cref="IActivityWorld"/> and <see cref="IActivityEvents"/>.
    /// A new service is made for each use, so it holds nothing of its own. Nothing here throws into the game.
    /// </summary>
    public sealed class ActivityService
    {
        public const string SystemName = "Activities";

        /// <summary>How close, in map units, the party must be to the site for the activity window to open again after an interruption.</summary>
        public const float ArriveRadius = 1.5f;

        /// <summary>How far, in map units, the party can stray from the site before the run ends.</summary>
        public const float LeaveRadius = 5f;

        /// <summary>Days a run can go on at the site, past the days it had to reach it, before it breaks up.</summary>
        public const double GraceDays = 3;

        public const int MinDilemmas = 5;
        public const int MaxDilemmas = 8;

        private const string CulturePrefix = "culture:";

        private readonly ActivityState _state;
        private readonly ContentSet? _content;
        private readonly IActivityWorld _world;
        private readonly IActivityEvents? _events;
        private readonly IGameWorld _game;
        private readonly IHeroWorld? _heroes;
        private readonly ModifierService _modifiers;
        private readonly IRandom _random;
        private readonly IGameClock _clock;
        private readonly Func<string, bool> _isOn;
        private readonly int _dilemmas;
        private readonly Action<ScriptLine>? _notify;

        public ActivityService(ActivityState state, ContentSet? content, IActivityWorld world, IActivityEvents? events, IGameWorld game,
            IHeroWorld? heroes, ModifierService modifiers, IRandom random, IGameClock clock, Func<string, bool> isOn, int dilemmas,
            Action<ScriptLine>? notify)
        {
            _state = state;
            _content = content;
            _world = world;
            _events = events;
            _game = game;
            _heroes = heroes;
            _modifiers = modifiers;
            _random = random;
            _clock = clock;
            _isOn = isOn;
            _dilemmas = Math.Max(MinDilemmas, Math.Min(MaxDilemmas, dilemmas));
            _notify = notify;
        }

        public ActivityState State => _state;

        public ActivityRun? Run => _state.Run;

        public IEnumerable<ActivityTemplate> All => _content?.Activities.Entries.Select(e => e.Value) ?? Enumerable.Empty<ActivityTemplate>();

        public ActivityTemplate? Find(string activityId) => _content?.Activities.Find(activityId);

        public PursuitTemplate? FindPursuit(string pursuitId) => _content?.Pursuits.Find(pursuitId);

        public bool IsOn(string activityId) => _isOn(activityId);

        /// <summary>The run's activity, or null when there is no run or its activity is gone.</summary>
        public ActivityTemplate? RunTemplate => Run is ActivityRun run ? Find(run.ActivityId) : null;

        public PursuitTemplate? RunPursuit => Run is ActivityRun run && run.Pursuit.Length > 0 ? FindPursuit(run.Pursuit) : null;

        /// <summary>The phase the run's dilemmas are in, or null.</summary>
        public ActivityPhase? RunPhase =>
            Run is ActivityRun run && run.Stage == ActivityStage.Dilemmas && RunTemplate is ActivityTemplate t && run.Phase < t.Phases.Count
                ? t.Phases[run.Phase]
                : null;

        /// <summary>Days until the activity can be planned again; 0 when it can.</summary>
        public double CooldownLeft(string activityId)
        {
            var template = Find(activityId);
            var last = _state.LastPlanned(activityId);
            return template == null || last == null ? 0 : Math.Max(0, last.Value + template.CooldownDays - _clock.Now);
        }

        /// <summary>True when the activity can be planned now. The reason is a line for the tooltip.</summary>
        public bool CanPlan(string activityId, out ScriptLine reason)
        {
            var template = Find(activityId);
            if (template == null || !_isOn(activityId))
            {
                reason = new ScriptLine("{=loa_activity_off}This activity is switched off", false);
                return false;
            }

            if (Run != null)
            {
                reason = new ScriptLine("{=loa_activity_busy}You already have an outing under way", false);
                return false;
            }

            var left = CooldownLeft(activityId);
            if (left > 0)
            {
                reason = new ScriptLine("{=loa_activity_cooldown}You can plan this again in {DAYS} day(s)", false,
                    ("DAYS", Math.Ceiling(left).ToString(CultureInfo.InvariantCulture)));
                return false;
            }

            if (_game.MainHeroId is not string hero)
            {
                reason = new ScriptLine("{=loa_activity_off}This activity is switched off", false);
                return false;
            }

            if (_game.GetGold(hero) < template.Cost)
            {
                reason = new ScriptLine("{=loa_activity_gold}You need {GOLD} denars", false, ("GOLD", template.Cost.ToString(CultureInfo.InvariantCulture)));
                return false;
            }

            if (!_world.CanSetOut(out var why))
            {
                reason = new ScriptLine("{=loa_activity_not_free}You are not free to set out: {REASON}", false, ("REASON", why));
                return false;
            }

            reason = new ScriptLine("{=loa_activity_ready}Plan where to hold it on the map", true);
            return true;
        }

        /// <summary>Grounds within the activity's ride, nearest first.</summary>
        public IReadOnlyList<ActivityGround> Grounds(string activityId)
        {
            var template = Find(activityId);
            if (template == null)
            {
                return Array.Empty<ActivityGround>();
            }

            try
            {
                return _world.FindGrounds(template.TravelDays, template.Venues)
                    .Where(g => g.Fits(template.Venues) && (template.Settlements.Count == 0 || template.Settlements.Contains(g.SettlementId)))
                    .OrderBy(g => g.Days).ToList();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to find grounds for " + activityId, ex);
                return Array.Empty<ActivityGround>();
            }
        }

        /// <summary>Confirms a plan: pays the cost, starts the cooldown, places the site and sends the party there.</summary>
        public bool Plan(string activityId, ActivityGround ground, out string reason)
        {
            if (!CanPlan(activityId, out var line))
            {
                reason = line.Plain();
                return false;
            }

            var template = Find(activityId)!;
            if (template.Cost > 0 && _game.MainHeroId is string hero)
            {
                _game.ChangeGold(hero, -template.Cost);
            }

            _state.MarkPlanned(activityId, _clock.Now);
            PlaceSite(activityId, ground);
            if (!(template.Arrive == ActivityArrival.Settlement ? _world.SendPartyToSettlement(ground.SettlementId) : _world.SendPartyTo(ground.Site)))
            {
                LoaLog.Warn(SystemName, $"Could not send the party to the site of {activityId}; the player can ride there");
            }

            LoaLog.Info(SystemName, $"Planned {activityId} near {ground.SettlementId} at ({ground.Site.X:0.0}, {ground.Site.Y:0.0})");
            reason = string.Empty;
            return true;
        }

        /// <summary>Places a site without paying or starting the cooldown. For loa.spawn_hunt_site.</summary>
        public ActivityRun PlaceSite(string activityId, ActivityGround ground)
        {
            var run = new ActivityRun(activityId, ground.Site, ground.SettlementId, StripCulture(ground.CultureId), ground.Terrain.ToLowerInvariant(), _clock.Now);
            _state.Run = run;
            return run;
        }

        /// <summary>Ends the run, if there is one. A message goes to the player when one is given.</summary>
        public bool End(string why, ScriptLine? message = null)
        {
            if (Run == null)
            {
                return false;
            }

            LoaLog.Info(SystemName, $"{Run.ActivityId} ended: {why}");
            _state.Run = null;
            if (message != null)
            {
                _notify?.Invoke(message);
            }

            return true;
        }

        /// <summary>Sends the party to the site of the run under way. False when there is none or it can't go.</summary>
        public bool GoToSite() => Run is ActivityRun run
            && (RunTemplate?.Arrive == ActivityArrival.Settlement ? _world.SendPartyToSettlement(run.GroundId) : _world.SendPartyTo(run.Site));

        /// <summary>True when the run under way is travelling to this settlement and begins on entering it (arrive="settlement").</summary>
        public bool AwaitsEntryTo(string settlementId) => Run is ActivityRun run && run.Stage == ActivityStage.Travelling
            && run.GroundId == settlementId && RunTemplate?.Arrive == ActivityArrival.Settlement && _isOn(run.ActivityId);

        /// <summary>
        /// The party entered the settlement of a run that begins there, and left by its gate to begin: the outing is held
        /// where it stands now, and begins. False unless <see cref="AwaitsEntryTo"/>.
        /// </summary>
        public bool ArriveAtSettlement(string settlementId)
        {
            if (!AwaitsEntryTo(settlementId))
            {
                return false;
            }

            if (_world.PlayerPosition is MapPoint here)
            {
                Run!.Site = here;
            }

            return ArriveAtSite();
        }

        /// <summary>The party reached the site (it rode into the site on the map): the outing begins. False if no run is travelling.</summary>
        public bool ArriveAtSite()
        {
            var run = Run;
            var template = RunTemplate;
            if (run == null || template == null || run.Stage != ActivityStage.Travelling || !_isOn(run.ActivityId))
            {
                return false;
            }

            Arrive(run, template);
            return true;
        }

        /// <summary>The player closed the conclusion page: the run is over. False unless it had concluded.</summary>
        public bool Finish()
        {
            var run = Run;
            return run != null && run.Stage == ActivityStage.Concluded && End("finished with " + run.Outcome);
        }

        /// <summary>The player called the outing off in the activity window.</summary>
        public bool Abandon() =>
            Run is ActivityRun run && run.Stage != ActivityStage.Concluded
            && End("abandoned by the player", new ScriptLine("{=loa_activity_abandoned}You called off the outing.", false));

        /// <summary>
        /// While the dilemmas run: hours until the next one, and roughly how many hours until the last is done, taking
        /// each gap still to come as the middle of minHours and maxHours. Null outside the dilemmas.
        /// </summary>
        public (double NextHours, double LeftHours)? TimeLeft()
        {
            var run = Run;
            var template = RunTemplate;
            if (run == null || template == null || run.Stage != ActivityStage.Dilemmas)
            {
                return null;
            }

            var done = run.PhaseCounts.Take(Math.Min(run.Phase, run.PhaseCounts.Count)).Sum() + run.PhaseDone;
            var still = Math.Max(0, run.PhaseCounts.Sum() - done);
            var next = run.AwaitingEvent.Length > 0 ? 0 : Math.Max(0, run.NextDue - _clock.Now) * 24;
            var gap = (template.MinHours + Math.Max(template.MinHours, template.MaxHours)) / 2.0;
            return (next, next + Math.Max(0, still - 1) * gap);
        }

        /// <summary>The chance the activity window shows: the final chance once rolled, the chance now before.</summary>
        public int ShownChance() => Run is ActivityRun run && run.Stage >= ActivityStage.Outcome ? run.FinalChance : Chance().Total;

        /// <summary>
        /// Lapses and, while the activity window is open, the next event: the pursuit, the dilemmas and the final roll.
        /// Hourly, and every moment the window waits.
        /// </summary>
        public void Tick()
        {
            var run = Run;
            if (run == null)
            {
                return;
            }

            var template = Find(run.ActivityId);
            if (template == null || !_isOn(run.ActivityId))
            {
                End("the activity is off or gone", new ScriptLine("{=loa_activity_ended_off}Your outing was called off.", false));
                return;
            }

            var now = _clock.Now;
            var distance = _world.PlayerPosition is MapPoint p ? p.DistanceTo(run.Site) : float.MaxValue;
            if (run.Stage == ActivityStage.Travelling)
            {
                // Arrival comes from the site on the map (ArriveAtSite), as a battle site's search does.
                if (now > run.CreatedDay + template.SiteDays)
                {
                    End("the site lapsed", new ScriptLine("{=loa_activity_lapsed}You did not reach the grounds in time, and the outing was given up.", false));
                }

                return;
            }

            if (run.Stage == ActivityStage.Concluded)
            {
                // Its rewards are given; it only waits for the conclusion page to be closed.
                if (distance > LeaveRadius && _events?.IsWindowOpen != true)
                {
                    End("concluded and left the grounds");
                }

                return;
            }

            if (run.Stage != ActivityStage.Outcome)
            {
                if (distance > LeaveRadius)
                {
                    End("the party left the grounds", new ScriptLine("{=loa_activity_left}You rode away from the grounds, and the outing ended.", false));
                    return;
                }

                if (now > run.CreatedDay + template.SiteDays + GraceDays)
                {
                    End("the run broke up", new ScriptLine("{=loa_activity_broke_up}The outing dragged on too long and broke up.", false));
                    return;
                }
            }

            // The window puts the events up; closed (a battle, a conversation), the outing waits for it to open again.
            if (_events == null || !_events.IsWindowOpen)
            {
                return;
            }

            if (run.AwaitingEvent.Length > 0)
            {
                // Dropped, or lost on a reload: put it up again.
                if (!_events.IsWaiting(run.AwaitingEvent))
                {
                    OfferAwaited(run, template);
                }

                return;
            }

            if (run.Stage == ActivityStage.ChoosingPursuit)
            {
                run.AwaitingEvent = template.StartEvent;
                OfferAwaited(run, template);
                return;
            }

            if (run.Stage != ActivityStage.Dilemmas || now < run.NextDue || _events.IsBusy)
            {
                return;
            }

            while (run.Phase < run.PhaseCounts.Count && run.Phase < template.Phases.Count)
            {
                if (OfferDilemma(run, template))
                {
                    return;
                }

                LoaLog.Warn(SystemName, $"No dilemma fits phase {template.Phases[run.Phase].Id} of {run.ActivityId}; skipping it");
                run.Phase++;
                run.PhaseDone = 0;
            }

            Roll(run, template);
        }

        /// <summary>The party reached the site: hold it, pick the pursuit on offer and put up the start event.</summary>
        public void Arrive(ActivityRun run, ActivityTemplate template)
        {
            _world.HoldParty();
            run.PursuitOptions.Clear();
            run.PursuitOptions.AddRange(PickPursuits(template, run.Culture, run.Terrain).Select(q => q.Id));
            run.Stage = ActivityStage.ChoosingPursuit;
            run.AwaitingEvent = template.StartEvent;
            LoaLog.Info(SystemName, $"Arrived at the site of {run.ActivityId}; pursuit on offer: {string.Join(", ", run.PursuitOptions)}");
            if (_events?.IsWindowOpen == true)
            {
                OfferAwaited(run, template);
            }
        }

        /// <summary>One pursuit per risk, weighted, preferring those that fit both the culture and the terrain.</summary>
        public List<PursuitTemplate> PickPursuits(ActivityTemplate template, string culture, string terrain)
        {
            var picked = new List<PursuitTemplate>();
            var all = _content?.Pursuits.Entries.Select(e => e.Value).Where(q => q.Activity == template.Id).ToList() ?? new List<PursuitTemplate>();
            bool CultureFits(PursuitTemplate q) => q.Cultures.Count == 0 || q.Cultures.Any(c => StripCulture(c) == culture);
            bool TerrainFits(PursuitTemplate q) => q.Terrains.Count == 0 || q.Terrains.Contains(terrain);
            foreach (var risk in template.Risks)
            {
                var ofRisk = all.Where(q => q.Risk == risk.Id).ToList();
                var pool = ofRisk.Where(q => CultureFits(q) && TerrainFits(q)).ToList();
                if (pool.Count == 0)
                {
                    pool = ofRisk.Where(CultureFits).ToList();
                }

                if (pool.Count == 0)
                {
                    pool = ofRisk.Where(TerrainFits).ToList();
                }

                if (pool.Count == 0)
                {
                    pool = ofRisk;
                }

                if (Weighted(pool, q => q.Weight) is PursuitTemplate pursuit)
                {
                    picked.Add(pursuit);
                }
            }

            return picked;
        }

        /// <summary>The player picked the pursuit of this risk at the start event: the dilemmas begin.</summary>
        public bool ChoosePursuit(string risk)
        {
            var run = Run;
            var template = RunTemplate;
            if (run == null || template == null || run.Stage != ActivityStage.ChoosingPursuit)
            {
                return false;
            }

            var pursuit = run.PursuitOptions.Select(FindPursuit).FirstOrDefault(q => q != null && q.Risk == risk);
            return pursuit != null && StartDilemmas(run, template, pursuit);
        }

        /// <summary>Starts the dilemmas with a given pursuit, at the site or not. For loa.start_hunt.</summary>
        public bool StartWith(PursuitTemplate pursuit)
        {
            var run = Run;
            var template = RunTemplate;
            if (run == null || template == null || pursuit.Activity != template.Id || run.Stage >= ActivityStage.Outcome)
            {
                return false;
            }

            if (!run.PursuitOptions.Contains(pursuit.Id))
            {
                run.PursuitOptions.Add(pursuit.Id);
            }

            return StartDilemmas(run, template, pursuit);
        }

        private bool StartDilemmas(ActivityRun run, ActivityTemplate template, PursuitTemplate pursuit)
        {
            if (template.Risk(pursuit.Risk) == null)
            {
                return false;
            }

            run.Pursuit = pursuit.Id;
            run.Risk = pursuit.Risk;
            run.Stage = ActivityStage.Dilemmas;
            // The start event is done with: its close must not count as the first dilemma.
            run.AwaitingEvent = string.Empty;
            run.Phase = 0;
            run.PhaseDone = 0;
            run.PhaseCounts.Clear();
            run.PhaseCounts.AddRange(template.DilemmaCounts(_dilemmas));
            run.Drawn.Clear();
            run.Progress = 0;
            run.NextDue = _clock.Now + NextGapDays(template);
            LoaLog.Info(SystemName, $"{run.ActivityId}: chose {pursuit.Id} ({pursuit.Risk}); dilemmas {string.Join("/", run.PhaseCounts)}");
            return true;
        }

        /// <summary>Moves the run's chance by the given points. False when no run is in its dilemmas.</summary>
        public bool AddProgress(int points)
        {
            var run = Run;
            if (run == null || run.Stage != ActivityStage.Dilemmas)
            {
                return false;
            }

            run.Progress += points;
            return true;
        }

        /// <summary>The run's chance now. Before a pursuit is chosen, the first risk's.</summary>
        public ActivityChance Chance()
        {
            var run = Run;
            var template = RunTemplate;
            return run == null || template == null
                ? new ActivityChance(0, Array.Empty<ActivityChanceLine>())
                : ChanceFor(template, run.Risk.Length > 0 ? run.Risk : template.Risks.FirstOrDefault()?.Id ?? string.Empty, run.Terrain, run.Progress);
        }

        /// <summary>The chance a risk has on the given terrain, with the dilemmas' progress, line by line.</summary>
        public ActivityChance ChanceFor(ActivityTemplate template, string riskId, string terrain, int progress)
        {
            var lines = new List<ActivityChanceLine>();
            var risk = template.Risk(riskId);
            if (risk != null)
            {
                lines.Add(new ActivityChanceLine(template.Texts.PursuitLabel.Length > 0 ? template.Texts.PursuitLabel : "{=loa_activity_chance_base}The pursuit", risk.Chance));
            }

            var hero = _game.MainHeroId;
            foreach (var rule in template.Chance)
            {
                if ((rule.Risks.Count > 0 && !rule.Risks.Contains(riskId)) || (rule.Terrains.Count > 0 && !rule.Terrains.Contains(terrain)))
                {
                    continue;
                }

                try
                {
                    switch (rule.Kind)
                    {
                        case ActivityChanceKind.Skill when hero != null:
                            Add(lines, rule.Label, Capped(BestSkill(hero, rule.Skills) / rule.Per, rule.Max));
                            break;
                        case ActivityChanceKind.Trait when hero != null:
                            Add(lines, rule.Label, Capped((_heroes?.GetTraitLevel(hero, rule.Trait!) ?? 0) * rule.Value, rule.Max));
                            break;
                        case ActivityChanceKind.Stat:
                            foreach (var modifier in _modifiers.Calculate(rule.Stat!).Modifiers)
                            {
                                var value = modifier.Kind == ModifierKind.Flat ? modifier.Value : modifier.Value * 100f;
                                Add(lines, modifier.SourceName, (int)Math.Round(value, MidpointRounding.AwayFromZero));
                            }

                            break;
                        case ActivityChanceKind.Attachment:
                            Add(lines, rule.Label, _world.HasAttachment(rule.Attachment!) ? rule.Value : 0);
                            break;
                        case ActivityChanceKind.Officer:
                            var officer = _world.OfficerOf(rule.Officer!);
                            Add(lines, rule.Label, officer == null ? 0 : Capped(BestSkill(officer, rule.Skills) / rule.Per, rule.Max));
                            break;
                        case ActivityChanceKind.Wounded:
                            Add(lines, rule.Label, _world.IsPlayerWounded ? rule.Value : 0);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    LoaLog.Warn(SystemName, $"Could not work out the {rule.Kind} line of {template.Id}'s chance: {ex.Message}");
                }
            }

            Add(lines, "{=loa_activity_chance_choices}Choices made on the outing", progress);
            var sum = lines.Sum(l => l.Value);
            var total = Math.Max(template.MinChance, Math.Min(template.MaxChance, sum));
            if (total != sum)
            {
                lines.Add(new ActivityChanceLine("{=loa_activity_chance_limit}Held to the limit", total - sum));
            }

            return new ActivityChance(total, lines);
        }

        /// <summary>
        /// The end of the run: picks the outcome and puts up its event. With result="roll", by how far one roll fell
        /// under or over the chance; with result="meter", by the chance itself, with no roll.
        /// </summary>
        public ActivityOutcome? Roll(ActivityRun run, ActivityTemplate template)
        {
            var chance = ChanceFor(template, run.Risk, run.Terrain, run.Progress).Total;
            var meter = template.Result == ActivityResultMode.Meter;
            var roll = meter ? 0 : _random.Next(100);
            var outcome = PickOutcome(template, run.Risk, meter ? chance : chance - roll);
            if (outcome == null)
            {
                End("no outcome fits");
                return null;
            }

            run.Stage = ActivityStage.Outcome;
            run.Outcome = outcome.Id;
            run.FinalChance = chance;
            run.FinalRoll = roll;
            run.AwaitingEvent = outcome.EventId;
            LoaLog.Info(SystemName, meter ? $"{run.ActivityId}: meter at {chance}: {outcome.Id}" : $"{run.ActivityId}: chance {chance}, rolled {roll}: {outcome.Id}");
            if (_events?.IsWindowOpen == true)
            {
                OfferAwaited(run, template);
            }

            return outcome;
        }

        /// <summary>
        /// The first outcome for the risk whose margin was reached. With result="roll" the margin is the chance less the
        /// roll, so above 0 is a success; with result="meter" it is the meter.
        /// </summary>
        public static ActivityOutcome? PickOutcome(ActivityTemplate template, string risk, int margin) =>
            template.Outcomes.FirstOrDefault(o => (o.Risks.Count == 0 || o.Risks.Contains(risk)) && (o.Margin == null || margin >= o.Margin.Value));

        /// <summary>Gives the trophy of the run's pursuit at a rarity, such as common or famed. Null with no pursuit or one with no trophy.</summary>
        public ArtifactResult? GiveTrophy(string rarity, ArtifactService artifacts, string source)
        {
            var pursuit = RunPursuit;
            return pursuit == null || pursuit.Trophy.Length == 0 ? null : artifacts.Grant(pursuit.Trophy + "_" + rarity, source);
        }

        /// <summary>The prestige and renown of the run's risk, or null with no pursuit chosen.</summary>
        public ActivityRisk? RunRisk => Run is ActivityRun run ? RunTemplate?.Risk(run.Risk) : null;

        /// <summary>The variables an activity's events can show.</summary>
        public Dictionary<string, string> Variables(ActivityRun run, ActivityTemplate template)
        {
            var variables = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["CHANCE"] = (run.Stage >= ActivityStage.Outcome ? run.FinalChance : Chance().Total).ToString(CultureInfo.InvariantCulture),
                ["ROLL"] = run.FinalRoll.ToString(CultureInfo.InvariantCulture),
            };
            foreach (var pursuit in run.PursuitOptions.Select(FindPursuit))
            {
                if (pursuit == null)
                {
                    continue;
                }

                var key = pursuit.Risk.ToUpperInvariant();
                variables["PURSUIT_" + key] = pursuit.Name;
                variables["CHANCE_" + key] = ChanceFor(template, pursuit.Risk, run.Terrain, 0).Total.ToString(CultureInfo.InvariantCulture);
            }

            if (RunPursuit is PursuitTemplate chosen)
            {
                variables["PURSUIT"] = chosen.Name;
            }

            // The outcome's level, for a meter's ending events: "{=..}Distinction".
            if (run.Outcome.Length > 0 && template.Outcomes.FirstOrDefault(o => o.Id == run.Outcome) is ActivityOutcome reached && reached.Name.Length > 0)
            {
                variables["LEVEL"] = reached.Name;
            }

            return variables;
        }

        private bool OfferDilemma(ActivityRun run, ActivityTemplate template)
        {
            var pool = _events!.Dilemmas(template.Category).Where(e => !run.Drawn.Contains(e.Id)).ToList();
            while (pool.Count > 0)
            {
                var pick = Weighted(pool, e => e.Weight)!;
                pool.Remove(pick);
                run.AwaitingEvent = pick.Id;
                if (Offer(run, template, pick.Id, force: false, out _))
                {
                    run.Drawn.Add(pick.Id);
                    return true;
                }
            }

            run.AwaitingEvent = string.Empty;
            return false;
        }

        private void OfferAwaited(ActivityRun run, ActivityTemplate template)
        {
            if (!Offer(run, template, run.AwaitingEvent, force: true, out var reason))
            {
                LoaLog.Info(SystemName, $"{run.AwaitingEvent} is not up yet: {reason}");
            }
        }

        private bool Offer(ActivityRun run, ActivityTemplate template, string eventId, bool force, out string reason)
        {
            try
            {
                var state = _state;
                return _events!.Offer(eventId, run.GroundId, force, Variables(run, template),
                    () => state.Run is ActivityRun r && r.AwaitingEvent == eventId,
                    results => Resolved(eventId, results), out reason);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to offer " + eventId, ex);
                reason = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// After an activity event is resolved, with what its option gave and took. Its effects have run, so the run
        /// may already have moved on or ended.
        /// </summary>
        internal void Resolved(string eventId, IReadOnlyList<ActivityResult>? results = null)
        {
            var run = Run;
            // The conclusion page lists what the ending brought, not what each dilemma gave and took along the way.
            if (run != null && results != null && run.Stage == ActivityStage.Outcome && run.AwaitingEvent == eventId)
            {
                run.Results.AddRange(results.Where(r => !string.IsNullOrWhiteSpace(r.Text)));
            }

            if (run == null || run.AwaitingEvent != eventId)
            {
                return;
            }

            run.AwaitingEvent = string.Empty;
            var template = RunTemplate;
            switch (run.Stage)
            {
                case ActivityStage.ChoosingPursuit:
                    // The start event closed without a pursuit: the player turned back.
                    End("no pursuit was chosen");
                    break;
                case ActivityStage.Dilemmas:
                    run.PhaseDone++;
                    if (run.Phase < run.PhaseCounts.Count && run.PhaseDone >= run.PhaseCounts[run.Phase])
                    {
                        run.Phase++;
                        run.PhaseDone = 0;
                    }

                    run.NextDue = _clock.Now + (template == null ? 0 : NextGapDays(template));
                    break;
                case ActivityStage.Outcome:
                    // Kept until the player closes the conclusion page (Finish), so it can show the rewards.
                    run.Stage = ActivityStage.Concluded;
                    LoaLog.Info(SystemName, $"{run.ActivityId} concluded with {run.Outcome}");
                    break;
            }
        }

        private double NextGapDays(ActivityTemplate template) =>
            _random.Next(template.MinHours, Math.Max(template.MinHours, template.MaxHours) + 1) / 24.0;

        private int BestSkill(string heroId, IEnumerable<string> skills)
        {
            var best = 0;
            foreach (var skill in skills)
            {
                if (_game.TryGetSkill(heroId, skill, out var value) && value > best)
                {
                    best = value;
                }
            }

            return best;
        }

        private static int Capped(int value, int max) => max <= 0 ? value : Math.Max(-max, Math.Min(max, value));

        private static void Add(List<ActivityChanceLine> lines, string text, int value)
        {
            if (value != 0)
            {
                lines.Add(new ActivityChanceLine(text, value));
            }
        }

        private T? Weighted<T>(IReadOnlyList<T> items, Func<T, int> weight)
            where T : class
        {
            if (items.Count == 0)
            {
                return null;
            }

            var total = items.Sum(i => Math.Max(0, weight(i)));
            if (total <= 0)
            {
                return items[_random.Next(items.Count)];
            }

            var roll = _random.Next(total);
            foreach (var item in items)
            {
                roll -= Math.Max(0, weight(item));
                if (roll < 0)
                {
                    return item;
                }
            }

            return items[items.Count - 1];
        }

        internal static string StripCulture(string culture) =>
            culture.StartsWith(CulturePrefix, StringComparison.Ordinal) ? culture.Substring(CulturePrefix.Length) : culture;
    }
}
