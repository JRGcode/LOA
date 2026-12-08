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
        private MBBindingList<ActivityMarkVM> _marks = new MBBindingList<ActivityMarkVM>();
        private string? _marksFor;
        private int _shownResults = -1;
        private string _shownOutcome = string.Empty;
        private string _chanceHintText = string.Empty;
        private string _timeText = string.Empty;
        private ActivitySpeed _speed = ActivitySpeed.Play;

        public ActivityScreenVM(Action finish, Action abandon)
        {
            _finish = finish;
            _abandon = abandon;
            Player = Hero.MainHero != null ? CharacterPoses.CreateStandingFigure(Hero.MainHero) : null;
            PlayerNameText = Hero.MainHero?.Name?.ToString() ?? string.Empty;
            ReturnText = new TextObject("{=loa_activity_return}Return to the map").ToString();
            AbandonText = new TextObject("{=loa_activity_abandon}Call off the outing").ToString();
            PauseText = new TextObject("{=loa_activity_time_pause}Pause").ToString();
            PlayText = new TextObject("{=loa_activity_time_play}Play").ToString();
            FastText = new TextObject("{=loa_activity_time_fast}Fast forward").ToString();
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
            var settlement = Settlement.Find(run.GroundId);
            TitleText = settlement == null
                ? title
                : new TextObject(settlement.IsTown || settlement.IsCastle ? "{=loa_activity_window_title_in}{ACTIVITY} in {SETTLEMENT}" : "{=loa_activity_window_title}{ACTIVITY} near {SETTLEMENT}").SetTextVariable("ACTIVITY", title).SetTextVariable("SETTLEMENT", settlement.Name).ToString();
            ArtPath = !string.IsNullOrEmpty(template.Art) && LoaArtCache.Exists(template.Art!) ? template.Art! : EventScreenVM.DefaultArt;
            IsConcluded = run.Stage == ActivityStage.Concluded;
            PhaseText = PhaseLine(run, template);

            RefreshMarks(template);
            var chance = Math.Max(0, Math.Min(100, service.ShownChance()));
            foreach (var mark in _marks)
            {
                mark.IsReached = chance >= mark.Margin;
            }

            TimeText = TimeLine(service.TimeLeft());
            ChanceWidth = (float)Math.Round(BarWidth * chance / 100d);
            ChanceText = ChanceLine(run, template, chance);
            var hint = ChanceBreakdown(service, run, template);
            if (hint != _chanceHintText)
            {
                _chanceHintText = hint;
                ChanceHint = new HintViewModel(new TextObject("{=!}" + hint));
            }

            StatusText = Status(service, run, template);
            if (IsConcluded)
            {
                RefreshConclusion(service, run, template);
            }
        }

        public void ExecuteReturn() => _finish();

        /// <summary>How fast time runs while the window waits for the next dilemma. Read by ActivityScreenView each frame.</summary>
        public ActivitySpeed Speed
        {
            get => _speed;
            private set
            {
                if (value != _speed)
                {
                    _speed = value;
                    OnPropertyChangedWithValue(IsPaused, nameof(IsPaused));
                    OnPropertyChangedWithValue(IsPlaying, nameof(IsPlaying));
                    OnPropertyChangedWithValue(IsFast, nameof(IsFast));
                }
            }
        }

        public void ExecutePause() => Speed = ActivitySpeed.Paused;

        public void ExecutePlay() => Speed = ActivitySpeed.Play;

        public void ExecuteFast() => Speed = ActivitySpeed.Fast;

        /// <summary>Space: pause, or play again at the last speed.</summary>
        public void TogglePause() => Speed = _speed == ActivitySpeed.Paused ? ActivitySpeed.Play : ActivitySpeed.Paused;

        /// <summary>"Next dilemma in 7 hours, about 3 days left", while the dilemmas run.</summary>
        private static string TimeLine((double NextHours, double LeftHours)? left)
        {
            if (left == null)
            {
                return string.Empty;
            }

            var next = (int)Math.Ceiling(left.Value.NextHours);
            var nextText = next <= 0
                ? new TextObject("{=loa_activity_time_now}A dilemma is coming")
                : new TextObject("{=loa_activity_time_next}Next dilemma in {HOURS} {?PLURAL}hours{?}hour{\\?}")
                    .SetTextVariable("HOURS", next.ToString(CultureInfo.CurrentCulture)).SetTextVariable("PLURAL", next == 1 ? 0 : 1);
            var hours = left.Value.LeftHours;
            var leftText = hours < 24
                ? new TextObject("{=loa_activity_time_left_hours}about {HOURS} {?PLURAL}hours{?}hour{\\?} left")
                    .SetTextVariable("HOURS", Math.Max(1, (int)Math.Ceiling(hours)).ToString(CultureInfo.CurrentCulture))
                    .SetTextVariable("PLURAL", Math.Ceiling(hours) <= 1 ? 0 : 1)
                : new TextObject("{=loa_activity_time_left_days}about {DAYS} {?PLURAL}days{?}day{\\?} left")
                    .SetTextVariable("DAYS", Math.Round(hours / 24).ToString(CultureInfo.CurrentCulture))
                    .SetTextVariable("PLURAL", Math.Round(hours / 24) <= 1 ? 0 : 1);
            return new TextObject("{=loa_activity_time_line}{NEXT}, {LEFT}").SetTextVariable("NEXT", nextText).SetTextVariable("LEFT", leftText).ToString();
        }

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

        /// <summary>The bar's label: the activity's chanceLabel, or "Chance of success" for a roll and "Progress" for a meter.</summary>
        private static TextObject ChanceLabel(ActivityTemplate template) =>
            template.Texts.ChanceLabel.Length > 0 ? new TextObject(template.Texts.ChanceLabel)
            : template.Result == ActivityResultMode.Meter ? new TextObject("{=loa_activity_meter_label}Progress")
            : new TextObject("{=loa_activity_chance_label}Chance of success");

        /// <summary>The outcome's level name, when it has one.</summary>
        private static string? LevelOf(ActivityRun run, ActivityTemplate template) =>
            template.Outcomes.FirstOrDefault(o => o.Id == run.Outcome) is ActivityOutcome outcome && outcome.Name.Length > 0
                ? new TextObject(outcome.Name).ToString()
                : null;

        private static string ChanceLine(ActivityRun run, ActivityTemplate template, int chance)
        {
            var label = ChanceLabel(template);
            var value = chance.ToString(CultureInfo.CurrentCulture);
            if (template.Result == ActivityResultMode.Meter)
            {
                var level = run.Stage >= ActivityStage.Outcome ? LevelOf(run, template) : null;
                return level == null
                    ? new TextObject("{=loa_activity_window_meter}{LABEL}: {VALUE} of 100").SetTextVariable("LABEL", label).SetTextVariable("VALUE", value).ToString()
                    : new TextObject("{=loa_activity_final_meter}{LABEL}: {VALUE} of 100 ({LEVEL})").SetTextVariable("LABEL", label)
                        .SetTextVariable("VALUE", value).SetTextVariable("LEVEL", level).ToString();
            }

            return run.Stage >= ActivityStage.Outcome
                ? new TextObject("{=loa_activity_final_chance}{LABEL}: {CHANCE}% (rolled {ROLL})").SetTextVariable("LABEL", label)
                    .SetTextVariable("CHANCE", value)
                    .SetTextVariable("ROLL", run.FinalRoll.ToString(CultureInfo.CurrentCulture)).ToString()
                : new TextObject("{=loa_activity_window_chance}{LABEL}: {CHANCE}%").SetTextVariable("LABEL", label).SetTextVariable("CHANCE", value).ToString();
        }

        private static string PhaseLine(ActivityRun run, ActivityTemplate template)
        {
            if (run.Stage == ActivityStage.ChoosingPursuit)
            {
                return template.Texts.ChoosingName.Length > 0
                    ? new TextObject(template.Texts.ChoosingName).ToString()
                    : new TextObject("{=loa_activity_phase_choosing}Choosing what to pursue").ToString();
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

        private static string Status(ActivityService service, ActivityRun run, ActivityTemplate template)
        {
            switch (run.Stage)
            {
                case ActivityStage.ChoosingPursuit:
                    return template.Texts.ChoosingText.Length > 0
                        ? new TextObject(template.Texts.ChoosingText).ToString()
                        : new TextObject("{=loa_activity_status_choosing}Your party looks over what the grounds have to offer.").ToString();
                case ActivityStage.Dilemmas:
                    var pursuit = service.RunPursuit;
                    if (pursuit == null)
                    {
                        return new TextObject("{=loa_activity_status_hunt}The outing goes on. Time passes while your party works the grounds.").ToString();
                    }

                    var line = template.Texts.PursuingText.Length > 0
                        ? new TextObject(template.Texts.PursuingText)
                        : new TextObject("{=loa_activity_status_pursuing}You are after {PURSUIT}. Time passes while your party works the grounds.");
                    return line.SetTextVariable("PURSUIT", new TextObject(pursuit.Name)).ToString();
                case ActivityStage.Outcome:
                    return new TextObject("{=loa_activity_status_outcome}The moment has come.").ToString();
                default:
                    return string.Empty;
            }
        }

        private static string ChanceBreakdown(ActivityService service, ActivityRun run, ActivityTemplate template)
        {
            var text = new StringBuilder();
            text.Append(ChanceLabel(template));
            if (run.Stage >= ActivityStage.Outcome)
            {
                text.Append("\n").Append(template.Result == ActivityResultMode.Meter
                    ? new TextObject("{=loa_activity_meter_final}It ended at {CHANCE} of 100; the outcome goes by where it ended.")
                        .SetTextVariable("CHANCE", run.FinalChance.ToString(CultureInfo.CurrentCulture))
                    : new TextObject("{=loa_activity_chance_final}Final chance: {CHANCE}%. Rolled {ROLL}; the roll had to be under the chance.")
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

        /// <summary>A tick on the bar at each meter outcome's margin, so the player sees the tiers. Laid out left to right, each margin is the gap after the last.</summary>
        private void RefreshMarks(ActivityTemplate template)
        {
            if (template.Id == _marksFor)
            {
                return;
            }

            _marksFor = template.Id;
            var marks = new MBBindingList<ActivityMarkVM>();
            if (template.Result == ActivityResultMode.Meter)
            {
                // A numbered diamond on each divide, as CK3 marks its tiers: centred on the margin, each gap after the last.
                var end = 0f;
                var number = 0;
                foreach (var margin in template.Outcomes.Where(o => o.Margin > 0 && o.Margin < 100).Select(o => o.Margin!.Value).Distinct().OrderBy(m => m))
                {
                    var at = (float)Math.Round(BarWidth * margin / 100d) - ActivityMarkVM.Width / 2f;
                    marks.Add(new ActivityMarkVM(at - end, margin, ++number));
                    end = at + ActivityMarkVM.Width;
                }
            }

            Marks = marks;
        }

        private void RefreshConclusion(ActivityService service, ActivityRun run, ActivityTemplate template)
        {
            if (run.Outcome != _shownOutcome)
            {
                _shownOutcome = run.Outcome;
                var outcome = template.Outcomes.FirstOrDefault(o => o.Id == run.Outcome);
                IsSuccess = outcome?.Success == true;
                HeadlineText = Headline(service, run, template, outcome);
                VerdictText = outcome != null && outcome.Name.Length > 0 ? new TextObject(outcome.Name).ToString()
                    : IsSuccess
                    ? new TextObject("{=loa_activity_verdict_success}Success").ToString()
                    : new TextObject("{=loa_activity_verdict_failure}Failure").ToString();
                if (string.Equals(HeadlineText, VerdictText, StringComparison.OrdinalIgnoreCase))
                {
                    // An ending titled after its tier ("Merit") would say it twice.
                    HeadlineText = string.Empty;
                }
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

        /// <summary>The outcome event's title, with the run's variables (the pursuit, the grounds) filled in.</summary>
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

        [DataSourceProperty] public string PauseText { get; }

        [DataSourceProperty] public string PlayText { get; }

        [DataSourceProperty] public string FastText { get; }

        [DataSourceProperty] public bool IsPaused => _speed == ActivitySpeed.Paused;

        [DataSourceProperty] public bool IsPlaying => _speed == ActivitySpeed.Play;

        [DataSourceProperty] public bool IsFast => _speed == ActivitySpeed.Fast;

        [DataSourceProperty]
        public string TimeText { get => _timeText; set { if (value != _timeText) { _timeText = value; OnPropertyChangedWithValue(value, nameof(TimeText)); } } }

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
        public MBBindingList<ActivityMarkVM> Marks { get => _marks; set { if (value != _marks) { _marks = value; OnPropertyChangedWithValue(value, nameof(Marks)); } } }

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

    /// <summary>How fast time runs in the activity window while it waits for the next dilemma.</summary>
    public enum ActivitySpeed
    {
        Paused,
        Play,
        Fast,
    }

    /// <summary>One tier on the meter bar: a numbered diamond on the divide, lit once the meter reaches it.</summary>
    public sealed class ActivityMarkVM : ViewModel
    {
        public const float Width = 30f;
        public const string OffArt = "LOA/LoaArt/ui/tier_mark_off";
        public const string OnArt = "LOA/LoaArt/ui/tier_mark_on";

        private bool _isReached;

        public ActivityMarkVM(float gap, int margin, int number)
        {
            Gap = gap;
            Margin = margin;
            NumberText = number.ToString(CultureInfo.CurrentCulture);
        }

        /// <summary>From the last mark's right edge, or the bar's left edge; negative when diamonds overlap.</summary>
        [DataSourceProperty] public float Gap { get; }

        public int Margin { get; }

        [DataSourceProperty] public string NumberText { get; }

        [DataSourceProperty] public string OffArtPath => OffArt;

        [DataSourceProperty] public string OnArtPath => OnArt;

        [DataSourceProperty]
        public bool IsReached
        {
            get => _isReached;
            set
            {
                if (value != _isReached)
                {
                    _isReached = value;
                    OnPropertyChangedWithValue(value, nameof(IsReached));
                    OnPropertyChangedWithValue(!value, nameof(IsNotReached));
                }
            }
        }

        [DataSourceProperty] public bool IsNotReached => !_isReached;
    }
}
