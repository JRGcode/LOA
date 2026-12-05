using System;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Systems.Chains;
using LOA.Systems.Decisions;
using LOA.UI.Events;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.UI.Camp
{
    /// <summary>
    /// C16, C17: the camp screen's Decisions and Stories tabs. Decisions are the adventurer's own, like artifacts, so
    /// both tabs work anywhere and only a battle, a siege or captivity greys the Take buttons out
    /// (<see cref="CampScreenView.WhyPersonalBlocked"/>). Stories is the journal of running chains: each one's
    /// title, where it stands, its objectives and how long is left. Taking a decision calls the same service call
    /// as loa.take_decision.
    /// </summary>
    public sealed partial class CampScreenVM
    {
        private const int DecisionsTab = 5;
        private const int StoriesTab = 6;

        private bool _decisionsOn;
        private string _decisionsText = string.Empty;
        private MBBindingList<CampDecisionVM> _decisions = new MBBindingList<CampDecisionVM>();
        private bool _hasDecisions;
        private bool _storiesOn;
        private string _storiesText = string.Empty;
        private MBBindingList<CampStoryVM> _stories = new MBBindingList<CampStoryVM>();
        private bool _hasStories;

        // ---- Tabs and fixed labels ----

        [DataSourceProperty] public bool IsDecisionsTab => _tab == DecisionsTab;
        [DataSourceProperty] public string DecisionsTabText => new TextObject("{=loa_camp_screen_tab_decisions}Decisions").ToString();
        [DataSourceProperty] public HintViewModel DecisionsTabHint => Hint(DecisionsTabText);
        [DataSourceProperty] public string DecisionsTabArt => CampArt.TabDecisions;
        [DataSourceProperty] public string DecisionsHeaderText => new TextObject("{=loa_camp_screen_decisions_header}Decisions").ToString();
        [DataSourceProperty] public string NoDecisionsText => new TextObject("{=loa_camp_screen_decisions_none}There is nothing to decide just now. Decisions open up as your fortunes change.").ToString();
        [DataSourceProperty] public string DecisionsOffText => new TextObject("{=loa_camp_screen_decisions_off}Decisions are switched off in Mod Options.").ToString();

        [DataSourceProperty] public bool IsStoriesTab => _tab == StoriesTab;
        [DataSourceProperty] public string StoriesTabText => new TextObject("{=loa_camp_screen_tab_stories}Stories").ToString();
        [DataSourceProperty] public HintViewModel StoriesTabHint => Hint(StoriesTabText);
        [DataSourceProperty] public string StoriesTabArt => CampArt.TabStories;
        [DataSourceProperty] public string StoriesHeaderText => new TextObject("{=loa_camp_screen_stories_header}Stories").ToString();
        [DataSourceProperty] public string NoStoriesText => new TextObject("{=loa_camp_screen_stories_none}No story is under way. Events and decisions can start one.").ToString();
        [DataSourceProperty] public string StoriesOffText => new TextObject("{=loa_camp_screen_stories_off}Stories are switched off in Mod Options.").ToString();

        public void ExecuteShowDecisions() => ShowTab(DecisionsTab);

        public void ExecuteShowStories() => ShowTab(StoriesTab);

        /// <summary>
        /// The Stories tab only shows while a story is under way. The side list collapses hidden tabs.
        /// </summary>
        [DataSourceProperty] public bool ShowStoriesTab => StoriesOn && HasStories;

        private void RaiseStoriesTabPlace()
        {
            OnPropertyChanged(nameof(ShowStoriesTab));
        }

        // ---- Lists ----

        [DataSourceProperty] public bool DecisionsOn { get => _decisionsOn; set => Set(ref _decisionsOn, value, nameof(DecisionsOn)); }
        [DataSourceProperty] public string DecisionsText { get => _decisionsText; set => Set(ref _decisionsText, value, nameof(DecisionsText)); }
        [DataSourceProperty] public MBBindingList<CampDecisionVM> Decisions { get => _decisions; set => Set(ref _decisions, value, nameof(Decisions)); }
        [DataSourceProperty] public bool HasDecisions { get => _hasDecisions; set => Set(ref _hasDecisions, value, nameof(HasDecisions)); }
        [DataSourceProperty] public bool StoriesOn { get => _storiesOn; set => Set(ref _storiesOn, value, nameof(StoriesOn)); }
        [DataSourceProperty] public string StoriesText { get => _storiesText; set => Set(ref _storiesText, value, nameof(StoriesText)); }
        [DataSourceProperty] public MBBindingList<CampStoryVM> Stories { get => _stories; set => Set(ref _stories, value, nameof(Stories)); }
        [DataSourceProperty] public bool HasStories { get => _hasStories; set => Set(ref _hasStories, value, nameof(HasStories)); }

        private void RaiseStoryTabs()
        {
            OnPropertyChanged(nameof(IsDecisionsTab));
            OnPropertyChanged(nameof(IsStoriesTab));
        }

        private void RefreshStory()
        {
            var decisions = LoaServices.Decisions;
            DecisionsOn = decisions.Enabled;
            var blocked = PersonalBlocked;
            var list = new MBBindingList<CampDecisionVM>();
            foreach (var view in decisions.Visible())
            {
                list.Add(new CampDecisionVM(this, view, blocked));
            }

            Decisions = list;
            HasDecisions = list.Count > 0;
            DecisionsText = new TextObject("{=loa_camp_screen_decisions_text}Choices only you can make. Each one can be taken again once its wait is over.").ToString();

            var chains = LoaServices.Chains;
            StoriesOn = chains.Enabled;
            var stories = new MBBindingList<CampStoryVM>();
            foreach (var entry in chains.Journal())
            {
                stories.Add(new CampStoryVM(entry));
            }

            Stories = stories;
            HasStories = stories.Count > 0;
            StoriesText = new TextObject("{=loa_camp_screen_stories_text}{RUNNING} under way, {ENDED} finished.")
                .SetTextVariable("RUNNING", stories.Count)
                .SetTextVariable("ENDED", chains.State.Ended.Count).ToString();
            if (_tab == StoriesTab && !ShowStoriesTab)
            {
                // The last story just ended while its tab was open: fall back to Decisions, which is always there.
                ShowTab(DecisionsTab);
            }
        }

        /// <summary>Takes a decision from its row, then tells the player and rebuilds the screen.</summary>
        internal void TakeDecision(string id, string title)
        {
            ActPersonal(() =>
            {
                if (LoaServices.Decisions.Take(id, false, out var message, out _))
                {
                    InformationManager.DisplayMessage(new InformationMessage(
                        new TextObject("{=loa_decision_taken}You decided: {TITLE}").SetTextVariable("TITLE", title).ToString(), Colors.Yellow));
                }
                else
                {
                    LoaLog.Info(DecisionService.SystemName, $"Could not take {id}: {message}");
                }
            });
        }
    }

    /// <summary>One decision on the Decisions tab: what it is, what it does, why it can't be taken and its Take button.</summary>
    public sealed class CampDecisionVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string _id;

        internal CampDecisionVM(CampScreenVM screen, DecisionView view, string? blocked)
        {
            _screen = screen;
            var template = view.Template;
            _id = template.Id;
            NameText = new TextObject(template.Title).ToString();
            DescriptionText = new TextObject(template.Text).ToString();
            Art = CampArt.Of(template);
            EffectsHeaderText = new TextObject("{=loa_camp_screen_decision_effects}What it does").ToString();
            EffectsText = view.Effects.Count == 0 ? ScriptLineText.NothingHappens : ScriptLineText.RenderAll(view.Effects, null);
            HasReasons = !view.Enabled;
            ReasonsText = view.Enabled ? string.Empty : ScriptLineText.RenderAll(view.Reasons, null);
            CanTake = view.Enabled && blocked == null;
            TakeText = new TextObject("{=loa_camp_screen_decision_take}Decide").ToString();
            TakeHint = Hint(blocked
                ?? (view.Enabled
                    ? (view.Effects.Count == 0 ? ScriptLineText.NothingHappens : ScriptLineText.RenderAll(view.Effects, null, coloured: false))
                    : ScriptLineText.RenderAll(view.Reasons, null, coloured: false)));
            CooldownText = template.CooldownDays <= 0 ? string.Empty
                : new TextObject("{=loa_camp_screen_decision_cooldown}Can be taken once every {DAYS} days.")
                    .SetTextVariable("DAYS", template.CooldownDays).ToString();
        }

        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string DescriptionText { get; }
        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string EffectsHeaderText { get; }
        [DataSourceProperty] public string EffectsText { get; }
        [DataSourceProperty] public bool HasReasons { get; }
        [DataSourceProperty] public string ReasonsText { get; }
        [DataSourceProperty] public bool CanTake { get; }
        [DataSourceProperty] public string TakeText { get; }
        [DataSourceProperty] public HintViewModel TakeHint { get; }
        [DataSourceProperty] public string CooldownText { get; }

        public void ExecuteTake() => _screen.TakeDecision(_id, NameText);
    }

    /// <summary>One running story on the Stories tab: its title, the stage's text, its objectives and the time left.</summary>
    public sealed class CampStoryVM : LoaViewModel
    {
        internal CampStoryVM(ChainJournalEntry entry)
        {
            var run = entry.Run;
            TitleText = ChainTexts.Render(entry.Chain.JournalTitle, run.Heroes, run.Settlements);
            var text = entry.Stage.Text ?? entry.Chain.JournalText;
            StageText = ChainTexts.Render(text, run.Heroes, run.Settlements);
            // Batch 4 note 2: an open talk_to objective adds the day's word of where its hero is, under its line.
            var lines = entry.Objectives
                .Select(o => (Line: WithDue(ChainTexts.Objective(o.Objective, run), o.DueInDays), o.Done,
                    Where: o.Done ? string.Empty : ChainTexts.Whereabouts(o.Objective, run)))
                .Where(o => o.Line.Length > 0)
                .Select(o => ScriptLineText.Colour((o.Done ? "✓ " : "• ") + o.Line, o.Done) + (o.Where.Length > 0 ? "\n    " + o.Where : string.Empty))
                .ToList();
            ObjectivesText = string.Join("\n", lines);
            HasDaysLeft = entry.DaysLeft != null;
            DaysLeftText = entry.DaysLeft == null ? string.Empty
                : new TextObject("{=loa_camp_screen_story_days}{DAYS} day(s) left").SetTextVariable("DAYS", entry.DaysLeft.Value.ToString("0", CultureInfo.InvariantCulture)).ToString();
        }

        private static string WithDue(string line, double? days) =>
            line.Length == 0 || days == null ? line
                : new TextObject("{=loa_camp_screen_story_due}{LINE} (in {DAYS} day(s))").SetTextVariable("LINE", line)
                    .SetTextVariable("DAYS", Math.Ceiling(days.Value).ToString("0", CultureInfo.InvariantCulture)).ToString();

        [DataSourceProperty] public string TitleText { get; }
        [DataSourceProperty] public string StageText { get; }
        [DataSourceProperty] public string ObjectivesText { get; }
        [DataSourceProperty] public bool HasDaysLeft { get; }
        [DataSourceProperty] public string DaysLeftText { get; }
    }
}
