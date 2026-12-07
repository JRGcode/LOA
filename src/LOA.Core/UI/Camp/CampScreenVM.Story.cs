using System;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Scripting;
using LOA.Systems.Chains;
using LOA.Systems.Decisions;
using LOA.Systems.Events;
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
        private MBBindingList<CampDecisionVM> _majorDecisions = new MBBindingList<CampDecisionVM>();
        private MBBindingList<CampDecisionVM> _minorDecisions = new MBBindingList<CampDecisionVM>();
        private CampDecisionVM? _decisionDetail;
        private bool _hasDecisions;
        private MBBindingList<CampDecisionSectionVM> _cultureDecisions = new MBBindingList<CampDecisionSectionVM>();
        private bool _majorDecisionsOpen = true;
        private bool _minorDecisionsOpen = true;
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
        [DataSourceProperty] public string MajorDecisionsText => new TextObject("{=loa_camp_decisions_major}Major decisions").ToString();
        [DataSourceProperty] public string MinorDecisionsText => new TextObject("{=loa_camp_decisions_minor}Minor decisions").ToString();
        [DataSourceProperty] public bool HasMajorDecisions => MajorDecisions.Count > 0;
        [DataSourceProperty] public bool HasMinorDecisions => MinorDecisions.Count > 0;
        [DataSourceProperty] public bool MajorDecisionsOpen { get => _majorDecisionsOpen; set => Set(ref _majorDecisionsOpen, value, nameof(MajorDecisionsOpen)); }
        [DataSourceProperty] public bool MinorDecisionsOpen { get => _minorDecisionsOpen; set => Set(ref _minorDecisionsOpen, value, nameof(MinorDecisionsOpen)); }
        [DataSourceProperty] public string MajorDecisionMarker => MajorDecisionsOpen ? "−" : "+";
        [DataSourceProperty] public string MinorDecisionMarker => MinorDecisionsOpen ? "−" : "+";
        [DataSourceProperty] public bool HasDecisionDetail => DecisionDetail != null;

        [DataSourceProperty] public bool IsStoriesTab => _tab == StoriesTab;
        [DataSourceProperty] public string StoriesTabText => new TextObject("{=loa_camp_screen_tab_stories}Stories").ToString();
        [DataSourceProperty] public HintViewModel StoriesTabHint => Hint(StoriesTabText);
        [DataSourceProperty] public string StoriesTabArt => CampArt.TabStories;
        [DataSourceProperty] public string StoriesHeaderText => new TextObject("{=loa_camp_screen_stories_header}Stories").ToString();
        [DataSourceProperty] public string NoStoriesText => new TextObject("{=loa_camp_screen_stories_none}No story is under way. Events and decisions can start one.").ToString();
        [DataSourceProperty] public string StoriesOffText => new TextObject("{=loa_camp_screen_stories_off}Stories are switched off in Mod Options.").ToString();

        public void ExecuteShowDecisions() => ShowTab(DecisionsTab);

        public void ExecuteShowStories() => ShowTab(StoriesTab);

        public void ExecuteToggleMajorDecisions()
        {
            MajorDecisionsOpen = !MajorDecisionsOpen;
            OnPropertyChanged(nameof(MajorDecisionMarker));
        }

        public void ExecuteToggleMinorDecisions()
        {
            MinorDecisionsOpen = !MinorDecisionsOpen;
            OnPropertyChanged(nameof(MinorDecisionMarker));
        }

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
        [DataSourceProperty] public MBBindingList<CampDecisionVM> MajorDecisions { get => _majorDecisions; set => Set(ref _majorDecisions, value, nameof(MajorDecisions)); }
        [DataSourceProperty] public MBBindingList<CampDecisionVM> MinorDecisions { get => _minorDecisions; set => Set(ref _minorDecisions, value, nameof(MinorDecisions)); }
        [DataSourceProperty] public CampDecisionVM? DecisionDetail { get => _decisionDetail; set => Set(ref _decisionDetail, value, nameof(DecisionDetail)); }
        [DataSourceProperty] public MBBindingList<CampDecisionSectionVM> CultureDecisions { get => _cultureDecisions; set => Set(ref _cultureDecisions, value, nameof(CultureDecisions)); }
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
            var major = new MBBindingList<CampDecisionVM>();
            var minor = new MBBindingList<CampDecisionVM>();
            var sections = new MBBindingList<CampDecisionSectionVM>();
            var byCulture = new System.Collections.Generic.Dictionary<string, CampDecisionSectionVM>(StringComparer.Ordinal);
            CampDecisionVM? selected = null;
            foreach (var view in decisions.Visible())
            {
                var row = new CampDecisionVM(this, view, blocked);
                if (view.Template.CultureSection is string title)
                {
                    if (!byCulture.TryGetValue(title, out var section))
                    {
                        section = new CampDecisionSectionVM(title);
                        byCulture.Add(title, section);
                        sections.Add(section);
                    }

                    section.Rows.Add(row);
                }
                else
                {
                    (view.Template.Major ? major : minor).Add(row);
                }

                if (row.Id == DecisionDetail?.Id)
                {
                    selected = row;
                }
            }

            MajorDecisions = major;
            MinorDecisions = minor;
            CultureDecisions = sections;
            HasDecisions = major.Count > 0 || minor.Count > 0 || sections.Count > 0;
            OnPropertyChanged(nameof(HasMajorDecisions));
            OnPropertyChanged(nameof(HasMinorDecisions));
            SelectDecision(selected);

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

        internal void SelectDecision(CampDecisionVM? row)
        {
            if (ReferenceEquals(DecisionDetail, row))
            {
                return;
            }

            if (DecisionDetail != null)
            {
                DecisionDetail.IsSelected = false;
            }

            DecisionDetail = row;
            if (row != null)
            {
                row.IsSelected = true;
            }

            OnPropertyChanged(nameof(HasDecisionDetail));
        }

        /// <summary>Takes a decision from its details, then tells the player and rebuilds the screen.</summary>
        internal void TakeDecision(string id, string title)
        {
            var pendingBefore = EventsBehavior.Current?.Pending;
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

            if (EventsBehavior.Current?.Pending is PendingEvent pending && !ReferenceEquals(pending, pendingBefore))
            {
                _close();
            }
        }
    }

    public sealed class CampDecisionSectionVM : LoaViewModel
    {
        internal CampDecisionSectionVM(string title) => Title = new TextObject(title).ToString();

        [DataSourceProperty] public string Title { get; }
        [DataSourceProperty] public MBBindingList<CampDecisionVM> Rows { get; } = new MBBindingList<CampDecisionVM>();
    }

    /// <summary>One decision on the Decisions tab: what it is, what it does, why it can't be taken and its Take button.</summary>
    public sealed class CampDecisionVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private bool _isSelected;

        internal CampDecisionVM(CampScreenVM screen, DecisionView view, string? blocked)
        {
            _screen = screen;
            var template = view.Template;
            Id = template.Id;
            NameText = new TextObject(template.Title).ToString();
            DescriptionText = new TextObject(template.Text).ToString();
            Art = CampArt.Of(template);
            EffectsHeaderText = new TextObject("{=loa_camp_screen_decision_effects}What it does").ToString();
            var outcomes = view.Effects.Where(line => !line.IsCost && line.UnlockedBandId == null).ToList();
            var unitNames = view.Effects.Select(line => line.UnlockedBandId).OfType<string>()
                .Distinct(StringComparer.Ordinal)
                .Select(id => ScriptLineText.BandName(id) ?? new TextObject("{=loa_decision_unavailable_unit}Unavailable unit").ToString())
                .ToList();
            var effectsText = ScriptLineText.RenderAll(outcomes, null, coloured: false);
            if (unitNames.Count > 0)
            {
                var heading = new TextObject("{=loa_decision_recruitment_units}Unlocks the following units for recruitment:").ToString();
                var units = heading + "\n" + string.Join("\n", unitNames.Select(name => "• " + name));
                effectsText = effectsText.Length == 0 ? units : effectsText + "\n" + units;
            }

            EffectsText = effectsText;
            Costs = new MBBindingList<CampDecisionCostVM>();
            var costs = view.Effects.Where(line => line.IsCost).ToList();
            ExtraCostText = ScriptLineText.RenderAll(costs.Where(line => !line.Resource.HasValue), null, coloured: false);
            foreach (var group in costs.Where(line => line.Resource.HasValue).GroupBy(line => line.Resource!.Value))
            {
                Costs.Add(new CampDecisionCostVM(group.Key, group.Sum(line => -(long)line.ResourceDelta)));
            }

            Requirements = new MBBindingList<CampRequirementVM>();
            foreach (var requirement in view.Requirements)
            {
                Requirements.Add(new CampRequirementVM(ScriptLineText.Render(requirement.Line, null), requirement.Met, requirement.Depth));
            }

            if (view.CooldownLeft > 0)
            {
                Requirements.Add(new CampRequirementVM(ScriptLineText.Render(view.Reasons.Last(), null), false));
            }

            if (blocked != null)
            {
                Requirements.Add(new CampRequirementVM(blocked, false));
            }

            CanTake = view.Enabled && blocked == null;
            TakeText = new TextObject("{=loa_camp_screen_decision_take}Decide").ToString();
            TakeHint = Hint(blocked
                ?? (view.Enabled ? (HasEffects ? EffectsText : DescriptionText) : ScriptLineText.RenderAll(view.Reasons, null, coloured: false)));
            CooldownText = template.Once ? new TextObject("{=loa_decision_once}Once per campaign").ToString()
                : template.CooldownDays <= 0 ? string.Empty
                : new TextObject("{=loa_camp_screen_decision_cooldown}Can be taken once every {DAYS} days.")
                    .SetTextVariable("DAYS", template.CooldownDays).ToString();
        }

        internal string Id { get; }
        [DataSourceProperty] public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value, nameof(IsSelected)); }
        [DataSourceProperty] public string StatusText => CanTake ? new TextObject("{=loa_decision_available}Ready").ToString()
            : new TextObject("{=loa_decision_unavailable}Locked").ToString();
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string DescriptionText { get; }
        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string EffectsHeaderText { get; }
        [DataSourceProperty] public string EffectsText { get; }
        [DataSourceProperty] public bool HasEffects => EffectsText.Length > 0;
        [DataSourceProperty] public string CostHeaderText => new TextObject("{=loa_decision_cost_header}Cost").ToString();
        [DataSourceProperty] public string NoCostText => new TextObject("{=loa_decision_no_cost}No cost").ToString();
        [DataSourceProperty] public MBBindingList<CampDecisionCostVM> Costs { get; }
        [DataSourceProperty] public bool HasCosts => Costs.Count > 0;
        [DataSourceProperty] public string ExtraCostText { get; }
        [DataSourceProperty] public bool HasExtraCostText => ExtraCostText.Length > 0;
        [DataSourceProperty] public bool HasAnyCosts => HasCosts || HasExtraCostText;
        [DataSourceProperty] public string RequirementHeaderText => new TextObject("{=loa_decision_requirements_header}Requirements").ToString();
        [DataSourceProperty] public string NoRequirementsText => new TextObject("{=loa_decision_no_requirements}No additional requirements").ToString();
        [DataSourceProperty] public MBBindingList<CampRequirementVM> Requirements { get; }
        [DataSourceProperty] public bool HasRequirements => Requirements.Count > 0;
        [DataSourceProperty] public bool CanTake { get; }
        [DataSourceProperty] public float RowOpacity => CanTake ? 1f : 0.68f;
        [DataSourceProperty] public string TakeText { get; }
        [DataSourceProperty] public HintViewModel TakeHint { get; }
        [DataSourceProperty] public string CooldownText { get; }

        public void ExecuteSelect() => _screen.SelectDecision(this);
        public void ExecuteClose() => _screen.SelectDecision(null);
        public void ExecuteTake() => _screen.TakeDecision(Id, NameText);
    }

    public sealed class CampRequirementVM : LoaViewModel
    {
        internal CampRequirementVM(string text, bool met, int depth = 0)
        {
            Text = text;
            Met = met;
            Indent = 18 * Math.Min(depth, 12);
        }

        [DataSourceProperty] public string Text { get; }
        [DataSourceProperty] public bool Met { get; }
        [DataSourceProperty] public string Sprite => Met ? "StdAssets\\checkbox_full" : "StdAssets\\checkbox_empty";
        [DataSourceProperty] public float BoxOpacity => Met ? 1f : 0.65f;
        [DataSourceProperty] public float Indent { get; }
        [DataSourceProperty] public float TextWidth => 820 - Indent;
    }

    public sealed class CampDecisionCostVM : LoaViewModel
    {
        internal CampDecisionCostVM(ScriptResource resource, long amount)
        {
            IsPrestige = resource == ScriptResource.Prestige;
            ResourceSprite = resource == ScriptResource.Gold ? "General\\Icons\\Coin@2x" : "General\\Icons\\Food@2x";
            var resourceName = new TextObject(resource switch
            {
                ScriptResource.Gold => "{=loa_decision_cost_gold_name}Denars",
                ScriptResource.Prestige => "{=loa_decision_cost_prestige_name}Prestige",
                _ => "{=loa_decision_cost_provisions_name}Provisions",
            });
            ResourceHint = new HintViewModel(resourceName);
            AmountText = amount.ToString("N0", CultureInfo.CurrentCulture);
        }

        [DataSourceProperty] public string AmountText { get; }
        [DataSourceProperty] public bool IsPrestige { get; }
        [DataSourceProperty] public string ResourceSprite { get; }
        [DataSourceProperty] public string PrestigeArt => CampArt.PrestigeIcon;
        [DataSourceProperty] public HintViewModel ResourceHint { get; }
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
