using System;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Activities;
using LOA.UI.Camp;
using LOA.UI.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.UI.Activities
{
    /// <summary>
    /// The activity window (ActivityScreenView), laid out after CK3's activity window. The foot holds the phase, a
    /// bar and the chance of success, with each line of the chance in its tooltip. Above it, while no dilemma shows,
    /// the outing's art with the player in front: a waiting page with what the party is doing, or, once the outcome
    /// is resolved, the conclusion with what the outing won and a button back to the map.
    /// Bound by GUI/Prefabs/LoaActivityScreen.xml; the dilemmas show on top in LoaActivityEvent.xml.
    /// </summary>
    public sealed class ActivityScreenVM : ViewModel
    {
        /// <summary>The chance bar's width in UI units; the fill is a share of it.</summary>
        private const float BarWidth = 560f;

        private readonly Action _finish;
        private readonly Action _abandon;
        private string _titleText = string.Empty;
        private string _artPath = EventScreenVM.DefaultArt;
        private string _statusText = string.Empty;
        private string _phaseText = string.Empty;
        private string _chanceText = string.Empty;
        private float _chanceWidth;
        private string _headlineText = string.Empty;
        private string _verdictText = string.Empty;
        private bool _isSuccess;
        private bool _isShowingEvent;
        private bool _isConcluded;
        private HintViewModel _chanceHint = new HintViewModel();
        private MBBindingList<ActivityResultVM> _results = new MBBindingList<ActivityResultVM>();
        private int _shownResults = -1;
        private string _shownOutcome = string.Empty;
        private string _chanceHintText = string.Empty;

        public ActivityScreenVM(Action finish, Action abandon)
        {
            _finish = finish;
            _abandon = abandon;
            Player = Hero.MainHero != null ? CharacterPoses.CreateStandingFigure(Hero.MainHero) : null;
            PlayerNameText = Hero.MainHero?.Name?.ToString() ?? string.Empty;
            ReturnText = new TextObject("{=loa_activity_return}Return to the map").ToString();
            AbandonText = new TextObject("{=loa_activity_abandon}Call off the outing").ToString();
            NoResultsText = new TextObject("{=loa_activity_results_none}Nothing of note was gained or lost.").ToString();
        }

        /// <summary>Brings every line up to date with the run. Cheap enough to call each frame: text is only rebuilt when it changes.</summary>
        public void Refresh(bool showingEvent)
        {
            var service = LoaServices.ActivitiesOrNull;
            var run = service?.Run;
            var template = service?.RunTemplate;
            IsShowingEvent = showingEvent;
            if (service == null || run == null || template == null)
            {
                return;
            }

            var title = new TextObject(template.Title).ToString();
            var village = Settlement.Find(run.GroundId);
            TitleText = village == null
                ? title
                : new TextObject("{=loa_activity_window_title}{ACTIVITY} near {VILLAGE}").SetTextVariable("ACTIVITY", title).SetTextVariable("VILLAGE", village.Name).ToString();
            ArtPath = !string.IsNullOrEmpty(template.Art) && LoaArtCache.Exists(template.Art!) ? template.Art! : EventScreenVM.DefaultArt;
            IsConcluded = run.Stage == ActivityStage.Concluded;
            PhaseText = PhaseLine(run, template);

            var chance = Math.Max(0, Math.Min(100, service.ShownChance()));
            ChanceWidth = (float)Math.Round(BarWidth * chance / 100d);
            ChanceText = run.Stage >= ActivityStage.Outcome
                ? new TextObject("{=loa_activity_final_chance}Chance of success: {CHANCE}% (rolled {ROLL})")
                    .SetTextVariable("CHANCE", chance.ToString(CultureInfo.CurrentCulture))
                    .SetTextVariable("ROLL", run.FinalRoll.ToString(CultureInfo.CurrentCulture)).ToString()
                : new TextObject("{=loa_activity_window_chance}Chance of success: {CHANCE}%").SetTextVariable("CHANCE", chance.ToString(CultureInfo.CurrentCulture)).ToString();
            var hint = ChanceBreakdown(service, run);
            if (hint != _chanceHintText)
            {
                _chanceHintText = hint;
                ChanceHint = new HintViewModel(new TextObject("{=!}" + hint));
            }

            StatusText = Status(service, run);
            if (IsConcluded)
            {
                RefreshConclusion(service, run, template);
            }
        }

        public void ExecuteReturn() => _finish();

        public void ExecuteAbandon()
        {
            if (IsConcluded || InformationManager.IsAnyInquiryActive())
            {
                return;
            }

            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=loa_activity_abandon_title}Call off the outing?").ToString(),
                new TextObject("{=loa_activity_abandon_text}The party packs up and rides back. What the outing cost is not refunded.").ToString(),
                true, true,
                new TextObject("{=loa_activity_abandon_yes}Call it off").ToString(),
                new TextObject("{=loa_activity_abandon_no}Carry on").ToString(),
                () => _abandon(), null));
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            Player?.OnFinalize();
            Player = null;
        }

        private static string PhaseLine(ActivityRun run, ActivityTemplate template)
        {
            if (run.Stage == ActivityStage.ChoosingQuarry)
            {
                return new TextObject("{=loa_activity_phase_quarry}Choosing the quarry").ToString();
            }

            if (run.Stage >= ActivityStage.Outcome || template.Phases.Count == 0)
            {
                return new TextObject("{=loa_activity_phase_end}The outcome").ToString();
            }

            var index = Math.Min(run.Phase, template.Phases.Count - 1);
            var phase = template.Phases[index];
            var name = phase.Name.Length > 0 ? new TextObject(phase.Name).ToString() : phase.Id;
            return new TextObject("{=loa_activity_phase_line}{PHASE} ({NUMBER} of {COUNT})")
                .SetTextVariable("PHASE", name)
                .SetTextVariable("NUMBER", (index + 1).ToString(CultureInfo.CurrentCulture))
                .SetTextVariable("COUNT", template.Phases.Count.ToString(CultureInfo.CurrentCulture)).ToString();
        }

        private static string Status(ActivityService service, ActivityRun run)
        {
            switch (run.Stage)
            {
                case ActivityStage.ChoosingQuarry:
                    return new TextObject("{=loa_activity_status_quarry}Your hunters scout the grounds for game worth the chase.").ToString();
                case ActivityStage.Dilemmas:
                    var quarry = service.RunQuarry;
                    return quarry == null
                        ? new TextObject("{=loa_activity_status_hunt}The outing goes on. Time passes while your party works the grounds.").ToString()
                        : new TextObject("{=loa_activity_status_quarry_hunt}You are after {QUARRY}. Time passes while your party works the grounds.")
                            .SetTextVariable("QUARRY", new TextObject(quarry.Name)).ToString();
                case ActivityStage.Outcome:
                    return new TextObject("{=loa_activity_status_outcome}The moment has come.").ToString();
                default:
                    return string.Empty;
            }
        }

        private static string ChanceBreakdown(ActivityService service, ActivityRun run)
        {
            var text = new StringBuilder();
            text.Append(new TextObject("{=loa_activity_chance_title}Chance of success"));
            if (run.Stage >= ActivityStage.Outcome)
            {
                text.Append("\n").Append(new TextObject("{=loa_activity_chance_final}Final chance: {CHANCE}%. Rolled {ROLL}; the roll had to be under the chance.")
                    .SetTextVariable("CHANCE", run.FinalChance.ToString(CultureInfo.CurrentCulture))
                    .SetTextVariable("ROLL", run.FinalRoll.ToString(CultureInfo.CurrentCulture)));
                return text.ToString();
            }

            var chance = service.Chance();
            foreach (var line in chance.Lines)
            {
                text.Append("\n").Append(new TextObject(line.Text)).Append(": ").Append(line.Value > 0 ? "+" : string.Empty)
                    .Append(line.Value.ToString(CultureInfo.CurrentCulture));
            }

            return text.ToString();
        }

        private void RefreshConclusion(ActivityService service, ActivityRun run, ActivityTemplate template)
        {
            if (run.Outcome != _shownOutcome)
            {
                _shownOutcome = run.Outcome;
                var outcome = template.Outcomes.FirstOrDefault(o => o.Id == run.Outcome);
                IsSuccess = outcome?.Success == true;
                HeadlineText = Headline(service, run, template, outcome);
                VerdictText = IsSuccess
                    ? new TextObject("{=loa_activity_verdict_success}Success").ToString()
                    : new TextObject("{=loa_activity_verdict_failure}Failure").ToString();
            }

            if (run.Results.Count != _shownResults)
            {
                _shownResults = run.Results.Count;
                var list = new MBBindingList<ActivityResultVM>();
                foreach (var result in run.Results)
                {
                    list.Add(new ActivityResultVM(result.Text, result.IsGood));
                }

                Results = list;
                OnPropertyChangedWithValue(HasResults, nameof(HasResults));
                OnPropertyChangedWithValue(!HasResults, nameof(HasNoResults));
            }
        }

        /// <summary>The outcome event's title, with the run's variables (the quarry, the grounds) filled in.</summary>
        private static string Headline(ActivityService service, ActivityRun run, ActivityTemplate template, ActivityOutcome? outcome)
        {
            var title = outcome == null ? null : LoaServices.Events.Find(outcome.EventId)?.Title;
            if (string.IsNullOrEmpty(title))
            {
                return new TextObject(template.Title).ToString();
            }

            var text = new TextObject(title);
            foreach (var pair in service.Variables(run, template))
            {
                text.SetTextVariable(pair.Key, new TextObject(pair.Value));
            }

            return text.ToString();
        }

        [DataSourceProperty] public HeroViewModel? Player { get; private set; }

        [DataSourceProperty] public string PlayerNameText { get; }

        [DataSourceProperty] public string ReturnText { get; }

        [DataSourceProperty] public string AbandonText { get; }


        [DataSourceProperty] public string NoResultsText { get; }

        [DataSourceProperty] public bool HasResults => _results.Count > 0;

        [DataSourceProperty] public bool HasNoResults => _results.Count == 0;

        [DataSourceProperty]
        public string TitleText { get => _titleText; set { if (value != _titleText) { _titleText = value; OnPropertyChangedWithValue(value, nameof(TitleText)); } } }

        [DataSourceProperty]
        public string ArtPath { get => _artPath; set { if (value != _artPath) { _artPath = value; OnPropertyChangedWithValue(value, nameof(ArtPath)); } } }

        [DataSourceProperty]
        public string StatusText { get => _statusText; set { if (value != _statusText) { _statusText = value; OnPropertyChangedWithValue(value, nameof(StatusText)); } } }

        [DataSourceProperty]
        public string PhaseText { get => _phaseText; set { if (value != _phaseText) { _phaseText = value; OnPropertyChangedWithValue(value, nameof(PhaseText)); } } }

        [DataSourceProperty]
        public string ChanceText { get => _chanceText; set { if (value != _chanceText) { _chanceText = value; OnPropertyChangedWithValue(value, nameof(ChanceText)); } } }

        [DataSourceProperty]
        public float ChanceWidth { get => _chanceWidth; set { if (Math.Abs(value - _chanceWidth) > 0.01f) { _chanceWidth = value; OnPropertyChangedWithValue(value, nameof(ChanceWidth)); } } }

        [DataSourceProperty]
        public HintViewModel ChanceHint { get => _chanceHint; set { if (value != _chanceHint) { _chanceHint = value; OnPropertyChangedWithValue(value, nameof(ChanceHint)); } } }

        [DataSourceProperty]
        public string HeadlineText { get => _headlineText; set { if (value != _headlineText) { _headlineText = value; OnPropertyChangedWithValue(value, nameof(HeadlineText)); } } }

        [DataSourceProperty]
        public string VerdictText { get => _verdictText; set { if (value != _verdictText) { _verdictText = value; OnPropertyChangedWithValue(value, nameof(VerdictText)); } } }

        [DataSourceProperty]
        public bool IsSuccess
        {
            get => _isSuccess;
            set
            {
                if (value != _isSuccess)
                {
                    _isSuccess = value;
                    OnPropertyChangedWithValue(value, nameof(IsSuccess));
                    OnPropertyChangedWithValue(!value, nameof(IsFailure));
                }
            }
        }

        [DataSourceProperty] public bool IsFailure => !_isSuccess;

        /// <summary>While an event shows, the art and pages give way to it; the foot stays.</summary>
        [DataSourceProperty]
        public bool IsShowingEvent
        {
            get => _isShowingEvent;
            set
            {
                if (value != _isShowingEvent)
                {
                    _isShowingEvent = value;
                    OnPropertyChangedWithValue(value, nameof(IsShowingEvent));
                    OnPropertyChangedWithValue(IsWaiting, nameof(IsWaiting));
                    OnPropertyChangedWithValue(ShowConclusion, nameof(ShowConclusion));
                    OnPropertyChangedWithValue(ShowPage, nameof(ShowPage));
                }
            }
        }

        [DataSourceProperty]
        public bool IsConcluded
        {
            get => _isConcluded;
            set
            {
                if (value != _isConcluded)
                {
                    _isConcluded = value;
                    OnPropertyChangedWithValue(value, nameof(IsConcluded));
                    OnPropertyChangedWithValue(IsWaiting, nameof(IsWaiting));
                    OnPropertyChangedWithValue(ShowConclusion, nameof(ShowConclusion));
                }
            }
        }

        /// <summary>The page under the dilemmas: the art, the player and either the waiting text or the conclusion.</summary>
        [DataSourceProperty] public bool ShowPage => !_isShowingEvent;

        [DataSourceProperty] public bool IsWaiting => !_isShowingEvent && !_isConcluded;

        [DataSourceProperty] public bool ShowConclusion => !_isShowingEvent && _isConcluded;

        [DataSourceProperty]
        public MBBindingList<ActivityResultVM> Results { get => _results; set { if (value != _results) { _results = value; OnPropertyChangedWithValue(value, nameof(Results)); } } }
    }

    /// <summary>One line of what the outing won or lost on the conclusion page.</summary>
    public sealed class ActivityResultVM : ViewModel
    {
        public ActivityResultVM(string text, bool isGood)
        {
            Text = text;
            IsGood = isGood;
        }

        [DataSourceProperty] public string Text { get; }

        [DataSourceProperty] public bool IsGood { get; }

        [DataSourceProperty] public bool IsBad => !IsGood;
    }
}
