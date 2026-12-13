using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade.View;

namespace LOA.UI.Events
{
    /// <summary>
    /// The event window (C15), laid out after CK3's event window: the title, the art behind the two people the
    /// event is about (the player and the event's actor, drawn as 3D characters with their banners), the text, and
    /// the options, each with its odds and a tooltip of what it does. After a choice the same window shows the
    /// outcome and what changed. Bound by GUI/Prefabs/LoaEventScreen.xml. Checked against refs/1.5.7:
    /// HeroViewModel (FillFrom), CharacterViewModel's bindings as ClanMembers.xml uses them, HintViewModel.
    /// Batch 3: each page turn (choice to outcome, outcome to the next dialogue page) slides the window out to the
    /// left and back in from the right, with a sound (SlideTransition, Widget.PositionXOffset, UISoundsHelper). The
    /// people stand in their own characteristic pose, or as the event's and option's &lt;Pose&gt; say, and react to a
    /// check's result.
    /// </summary>
    public sealed class EventScreenVM : ViewModel
    {
        public const string DefaultArt = "LOA/LoaArt/event/default";

        private const string TurnSound = "event:/ui/panels/next";
        private const string SuccessSound = "event:/ui/notification/quest_finished";
        private const string FailureSound = "event:/ui/notification/quest_fail";

        private readonly Action _close;
        private readonly Func<EventWindowPage?>? _next;
        private PendingEvent _pending;
        private Func<string, EventOutcome?> _choose;

        private string _titleText = string.Empty;
        private string _bodyText = string.Empty;
        private string _artPath = DefaultArt;
        private string _previewArtPath = string.Empty;
        private string _previewRingPath = string.Empty;
        private string _iconPath = string.Empty;
        private bool _hasIcon;
        private HeroViewModel? _player;
        private HeroViewModel? _actor;
        private bool _hasActor;
        private bool _showFigures;
        private string _playerNameText = string.Empty;
        private string _actorNameText = string.Empty;
        private MBBindingList<EventOptionVM> _options = new MBBindingList<EventOptionVM>();
        private bool _isResult;
        private string _resultText = string.Empty;
        private string _resultLinesText = string.Empty;
        private string _continueText = string.Empty;
        private string _checkText = string.Empty;
        private bool _hasCheck;
        private float _slideOffset = SlideTransition.Distance;
        private readonly SlideTransition _slide = new SlideTransition();
        private Hero? _actorHero;
        private string _inputText = string.Empty;
        private bool _invalidInput;

        [DataSourceProperty]
        public string InputText
        {
            get => _inputText;
            set
            {
                if (_inputText == value)
                {
                    return;
                }

                _inputText = value;
                InvalidInput = false;
                OnPropertyChangedWithValue(value, nameof(InputText));
            }
        }

        [DataSourceProperty]
        public bool InvalidInput
        {
            get => _invalidInput;
            private set
            {
                if (_invalidInput != value)
                {
                    _invalidInput = value;
                    OnPropertyChangedWithValue(value, nameof(InvalidInput));
                }
            }
        }

        [DataSourceProperty]
        public string InputError => new TextObject("{=loa_event_invalid_name}Enter a name between 1 and 32 characters without angle brackets or braces.").ToString();

        [DataSourceProperty]
        public bool HasTextInput => _pending.SubmitText != null && !IsResult;

        [DataSourceProperty]
        public MBBindingList<DilemmaFigureVM> Lineup { get; } = new MBBindingList<DilemmaFigureVM>();

        [DataSourceProperty]
        public bool HasLineup => Lineup.Count > 0;


        public EventScreenVM(PendingEvent pending, IReadOnlyList<EventOptionView> options, Func<string, EventOutcome?> choose, Action close,
            Func<EventWindowPage?>? next = null)
        {
            _pending = pending;
            _choose = choose;
            _close = close;
            _next = next;
            Build(options);
        }

        public void BeginEntrance()
        {
            var now = Environment.TickCount;
            _slide.Enter(now);
            SlideOffset = _slide.Offset(now);
        }

        public PendingEvent Pending => _pending;

        private void Build(IReadOnlyList<EventOptionView> options)
        {
            foreach (var old in Options)
            {
                old.OnFinalize();
            }

            Options.Clear();
            Player?.OnFinalize();
            Actor?.OnFinalize();
            Player = null;
            Actor = null;
            _actorHero = null;
            HasActor = false;
            ActorNameText = string.Empty;
            var template = _pending.Template;
            var context = _pending.Context;
            TitleText = Render(template.Title);
            BodyText = Render(template.Text);
            ArtPath = new[] { template.Art, template.FallbackArt }.FirstOrDefault(path => path != null && LOA.UI.Camp.LoaArtCache.Exists(path)) ?? DefaultArt;
            _previewArtPath = _pending.PreviewArt?.FirstOrDefault(LOA.UI.Camp.LoaArtCache.Exists) ?? string.Empty;
            OnPropertyChanged(nameof(PreviewArtPath));
            OnPropertyChangedWithValue(HasPreviewArt, nameof(HasPreviewArt));
            _previewRingPath = HasPreviewArt && _pending.PreviewRing?.Invoke(_previewArtPath) is string ring
                && LOA.UI.Camp.LoaArtCache.Exists(ring) ? ring : string.Empty;
            OnPropertyChanged(nameof(PreviewRingPath));
            OnPropertyChangedWithValue(HasPreviewRing, nameof(HasPreviewRing));
            HasIcon = template.Icon != null && LOA.UI.Camp.LoaArtCache.Exists(template.Icon);
            IconPath = HasIcon ? template.Icon! : string.Empty;

            ContinueText = new TextObject("{=loa_event_continue}Continue").ToString();

            ClearLineup();
            foreach (var figure in _pending.Lineup ?? Array.Empty<(Hero Hero, TextObject Hint)>())
            {
                Lineup.Add(new DilemmaFigureVM(figure.Hero, figure.Hint));
            }

            OnPropertyChangedWithValue(HasLineup, nameof(HasLineup));
            InputText = string.Empty;
            InvalidInput = false;
            OnPropertyChangedWithValue(HasTextInput, nameof(HasTextInput));
            if (!HasLineup && !HasPreviewArt && Hero.MainHero != null)
            {
                Player = CharacterPoses.CreateStandingFigure(Hero.MainHero);
                PlayerNameText = Hero.MainHero.Name?.ToString() ?? string.Empty;
            }

            var actor = _pending.ActorHeroId == null ? null : CampaignContracts.FindHero(_pending.ActorHeroId);
            if (!HasPreviewArt && actor != null && actor != Hero.MainHero)
            {
                Actor = CharacterPoses.CreateStandingFigure(actor);
                ActorNameText = actor.Name?.ToString() ?? string.Empty;
                _actorHero = actor;
                HasActor = true;
            }

            // The 3D player and actor stand in front of the placeholder art, and in front of any event's art when the
            // event is about someone, as in CK3, or when it says figures="player" (batch 6). Art for those events should
            // leave room on the left for them.
            ShowFigures = !HasLineup && EventFigureRule.Show(template.Figures, HasPreviewArt, ArtPath == DefaultArt, HasActor);
            foreach (var pose in template.Poses)
            {
                ApplyPose(pose);
            }

            foreach (var view in options)
            {
                Options.Add(new EventOptionVM(view, context, Render, Choose));
            }

            // A dialogue's closing words have nothing to choose: show them with Continue.
            if (Options.Count == 0)
            {
                ResultText = BodyText;
                IsResult = true;
            }
        }

        /// <summary>
        /// Event text with its scopes filled in: {PLAYER} is the player, and each scope is its name in capitals,
        /// so scope "actor" is {ACTOR} and settlement scope "town" is {TOWN}.
        /// </summary>
        public string Render(string? template) => RenderFor(_pending, template);

        /// <summary><see cref="Render"/> for any pending event. The fallback popup (EventsBehavior) uses it too.</summary>
        internal static string RenderFor(PendingEvent pending, string? template)
        {
            if (string.IsNullOrEmpty(template))
            {
                return string.Empty;
            }

            try
            {
                var text = new TextObject(template);
                text.SetTextVariable("PET", pending.PetName);
                text.SetTextVariable("PLAYER", Hero.MainHero?.Name?.ToString() ?? string.Empty);
                foreach (var pair in pending.Context.HeroScopes)
                {
                    var hero = CampaignContracts.FindHero(pair.Value);
                    if (hero?.Name != null)
                    {
                        text.SetTextVariable(pair.Key.ToUpperInvariant(), hero.Name.ToString());
                    }
                }

                foreach (var pair in pending.Context.SettlementScopes)
                {
                    var settlement = CampaignContracts.FindSettlement(pair.Value);
                    if (settlement?.Name != null)
                    {
                        text.SetTextVariable(pair.Key.ToUpperInvariant(), settlement.Name.ToString());
                    }
                }

                foreach (var pair in pending.Context.BandPicks)
                {
                    if (LOA.Systems.Bands.BandPick.Choice(pending.Context, pair.Key) is { } choice)
                    {
                        var name = pair.Key.ToUpperInvariant();
                        text.SetTextVariable(name, ScriptLineText.BandName(pair.Value) ?? pair.Value);
                        text.SetTextVariable(name + "_MEN", choice.Template.Size);
                        text.SetTextVariable(name + "_PRICE", choice.Quote.Total);
                    }
                }

                if (pending.TextVariables != null)
                {
                    foreach (var pair in pending.TextVariables)
                    {
                        text.SetTextVariable(pair.Key, pair.Value);
                    }
                }

                return text.ToString();
            }
            catch (Exception ex)
            {
                LoaLog.Warn(EventService.SystemName, $"Could not show text of {pending.Template.Id}: {ex.Message}");
                return template!;
            }
        }

        private void Choose(string optionId)
        {
            if (IsResult || _slide.IsRunning)
            {
                return;
            }

            if (optionId == "custom" && _pending.SubmitText != null && !_pending.SubmitText(InputText))
            {
                InvalidInput = true;
                return;
            }

            var option = _pending.Template.Options.FirstOrDefault(o => o.Id == optionId);

            EventOutcome? outcome = null;
            try
            {
                outcome = _choose(optionId);
            }
            catch (Exception ex)
            {
                LoaLog.Error(EventService.SystemName, $"Choosing {optionId} in {_pending.Template.Id} failed", ex);
            }

            if (outcome == null || (outcome.Text == null && outcome.Lines.Count == 0 && !outcome.HadCheck))
            {
                Advance();
                return;
            }

            var shown = outcome;
            Turn(() => ShowOutcome(shown, option), shown.HadCheck ? (shown.Success ? SuccessSound : FailureSound) : TurnSound);
        }

        private void ShowOutcome(EventOutcome outcome, EventOptionTemplate? option)
        {
            HasCheck = outcome.HadCheck;
            CheckText = outcome.HadCheck
                ? ScriptLineText.Colour(outcome.Success
                    ? new TextObject("{=loa_event_check_passed}Success").ToString()
                    : new TextObject("{=loa_event_check_failed}Failure").ToString(), outcome.Success)
                : string.Empty;
            ResultText = Render(outcome.Text);
            ResultLinesText = ScriptLineText.RenderAll(outcome.Lines, _pending.Context);
            IsResult = true;

            // The option's poses for this result. With none for the player, the player takes a check's result well
            // or badly.
            var poses = option?.Poses.Where(p => p.AppliesTo(outcome.HadCheck, outcome.Success)).ToList() ?? new List<EventPose>();
            if (outcome.HadCheck && poses.All(p => p.Who != PoseTarget.Player))
            {
                poses.Add(new EventPose(PoseTarget.Player, null, null, outcome.Success ? "positive" : "negative", PoseWhen.Always));
            }

            foreach (var pose in poses)
            {
                ApplyPose(pose);
            }
        }

        private void ApplyPose(EventPose pose)
        {
            if (pose.Who == PoseTarget.Player)
            {
                CharacterPoses.Apply(Player, Hero.MainHero, pose);
            }
            else
            {
                CharacterPoses.Apply(Actor, _actorHero, pose);
            }
        }

        public void ExecuteContinue() => Advance();

        /// <summary>
        /// Turns the page: the window slides out, <paramref name="swap"/> changes what it shows while it is off screen,
        /// and it slides back in. Driven by <see cref="Tick"/>.
        /// </summary>
        private void Turn(Action swap, string sound)
        {
            if (!_slide.Start(swap, Environment.TickCount))
            {
                swap();
                return;
            }

            try
            {
                UISoundsHelper.PlayUISound(sound);
            }
            catch (Exception ex)
            {
                LoaLog.Warn(EventService.SystemName, $"Could not play {sound}: {ex.Message}");
            }
        }

        /// <summary>Advances the slide and closes the view once the final page is off screen.</summary>
        public void Tick()
        {
            if (!_slide.IsRunning)
            {
                return;
            }

            try
            {
                SlideOffset = _slide.Offset(Environment.TickCount);
                if (_slide.HasExited)
                {
                    _close();
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(EventService.SystemName, $"Turning the page in {_pending.Template.Id} failed", ex);
                SlideOffset = 0f;
            }
        }

        /// <summary>True while the window moves. Options and Continue wait.</summary>
        public bool IsTurning => _slide.IsRunning;

        /// <summary>Turns to the next page of a dialogue, or closes the window when there is none.</summary>
        private void Advance()
        {
            if (_slide.IsRunning)
            {
                return;
            }

            EventWindowPage? page = null;
            try
            {
                page = _next?.Invoke();
            }
            catch (Exception ex)
            {
                LoaLog.Error(EventService.SystemName, $"Turning the page after {_pending.Template.Id} failed", ex);
            }

            if (page == null)
            {
                _slide.Leave(Environment.TickCount);
                return;
            }

            var next = page;
            Turn(() => ShowPage(next), TurnSound);
        }

        private void ShowPage(EventWindowPage page)
        {
            _pending = page.Pending;
            _choose = page.Choose;
            IsResult = false;
            HasCheck = false;
            CheckText = string.Empty;
            ResultText = string.Empty;
            ResultLinesText = string.Empty;
            Build(page.Options);
        }

        private void ClearLineup()
        {
            foreach (var figure in Lineup)
            {
                figure.OnFinalize();
            }

            Lineup.Clear();
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            ClearLineup();
            Player?.OnFinalize();
            Actor?.OnFinalize();
            foreach (var option in Options)
            {
                option.OnFinalize();
            }
        }

        [DataSourceProperty]
        public string TitleText { get => _titleText; set { if (value != _titleText) { _titleText = value; OnPropertyChangedWithValue(value, nameof(TitleText)); } } }

        [DataSourceProperty]
        public string BodyText { get => _bodyText; set { if (value != _bodyText) { _bodyText = value; OnPropertyChangedWithValue(value, nameof(BodyText)); } } }

        [DataSourceProperty]
        public string ArtPath { get => _artPath; set { if (value != _artPath) { _artPath = value; OnPropertyChangedWithValue(value, nameof(ArtPath)); } } }

        [DataSourceProperty]
        public string IconPath { get => _iconPath; set { if (value != _iconPath) { _iconPath = value; OnPropertyChangedWithValue(value, nameof(IconPath)); } } }

        [DataSourceProperty]
        public bool HasIcon { get => _hasIcon; set { if (value != _hasIcon) { _hasIcon = value; OnPropertyChangedWithValue(value, nameof(HasIcon)); OnPropertyChangedWithValue(!value, nameof(HasNoIcon)); } } }

        /// <summary>The title starts at the window's edge instead of after the icon.</summary>
        [DataSourceProperty]
        public bool HasNoIcon => !_hasIcon;

        /// <summary>True when the 3D player and actor stand in front of the art: see <see cref="EventFigureRule"/>.</summary>
        [DataSourceProperty]
        public bool ShowFigures { get => _showFigures; set { if (value != _showFigures) { _showFigures = value; OnPropertyChangedWithValue(value, nameof(ShowFigures)); OnPropertyChangedWithValue(ShowActor, nameof(ShowActor)); } } }

        [DataSourceProperty]
        public bool ShowActor => _showFigures && _hasActor;

        [DataSourceProperty] public string PreviewArtPath => _previewArtPath;
        [DataSourceProperty] public bool HasPreviewArt => _previewArtPath.Length > 0;

        /// <summary>The rarity ring drawn over the preview art. A common artifact, or one with its own art, has none.</summary>
        [DataSourceProperty] public string PreviewRingPath => _previewRingPath;
        [DataSourceProperty] public bool HasPreviewRing => _previewRingPath.Length > 0;

        [DataSourceProperty]
        public HeroViewModel? Player { get => _player; set { if (value != _player) { _player = value; OnPropertyChangedWithValue(value, nameof(Player)); } } }

        [DataSourceProperty]
        public HeroViewModel? Actor { get => _actor; set { if (value != _actor) { _actor = value; OnPropertyChangedWithValue(value, nameof(Actor)); } } }

        [DataSourceProperty]
        public bool HasActor { get => _hasActor; set { if (value != _hasActor) { _hasActor = value; OnPropertyChangedWithValue(value, nameof(HasActor)); OnPropertyChangedWithValue(ShowActor, nameof(ShowActor)); } } }

        [DataSourceProperty]
        public string PlayerNameText { get => _playerNameText; set { if (value != _playerNameText) { _playerNameText = value; OnPropertyChangedWithValue(value, nameof(PlayerNameText)); } } }

        [DataSourceProperty]
        public string ActorNameText { get => _actorNameText; set { if (value != _actorNameText) { _actorNameText = value; OnPropertyChangedWithValue(value, nameof(ActorNameText)); } } }

        [DataSourceProperty]
        public MBBindingList<EventOptionVM> Options { get => _options; set { if (value != _options) { _options = value; OnPropertyChangedWithValue(value, nameof(Options)); } } }

        [DataSourceProperty]
        public bool IsResult
        {
            get => _isResult;
            set
            {
                if (value != _isResult)
                {
                    _isResult = value;
                    OnPropertyChangedWithValue(value, nameof(IsResult));
                    OnPropertyChangedWithValue(!value, nameof(IsChoosing));
                }
            }
        }

        [DataSourceProperty]
        public bool IsChoosing => !_isResult;

        [DataSourceProperty]
        public string ResultText { get => _resultText; set { if (value != _resultText) { _resultText = value; OnPropertyChangedWithValue(value, nameof(ResultText)); } } }

        [DataSourceProperty]
        public string ResultLinesText { get => _resultLinesText; set { if (value != _resultLinesText) { _resultLinesText = value; OnPropertyChangedWithValue(value, nameof(ResultLinesText)); } } }

        [DataSourceProperty]
        public string ContinueText { get => _continueText; set { if (value != _continueText) { _continueText = value; OnPropertyChangedWithValue(value, nameof(ContinueText)); } } }

        [DataSourceProperty]
        public string CheckText { get => _checkText; set { if (value != _checkText) { _checkText = value; OnPropertyChangedWithValue(value, nameof(CheckText)); } } }

        [DataSourceProperty]
        public bool HasCheck { get => _hasCheck; set { if (value != _hasCheck) { _hasCheck = value; OnPropertyChangedWithValue(value, nameof(HasCheck)); } } }

        /// <summary>How far the window has slid from its place during a page turn. Bound to its PositionXOffset.</summary>
        [DataSourceProperty]
        public float SlideOffset { get => _slideOffset; set { if (value != _slideOffset) { _slideOffset = value; OnPropertyChangedWithValue(value, nameof(SlideOffset)); } } }
    }

    /// <summary>A live character and their hover profile in a dilemma lineup.</summary>
    public sealed class DilemmaFigureVM : ViewModel
    {
        public DilemmaFigureVM(Hero hero, TextObject hint)
        {
            Figure = CharacterPoses.CreateStandingFigure(hero);
            Name = hero.Name.ToString();
            Hint = new HintViewModel(hint);
        }

        [DataSourceProperty] public HeroViewModel Figure { get; }
        [DataSourceProperty] public string Name { get; }
        [DataSourceProperty] public HintViewModel Hint { get; }

        public override void OnFinalize()
        {
            Hint.OnFinalize();
            Figure.OnFinalize();
            base.OnFinalize();
        }
    }

    /// <summary>One option in the event window.</summary>
    public sealed class EventOptionVM : ViewModel
    {
        private readonly Action<string> _choose;
        private readonly string _id;
        private readonly bool _isFavour;
        private readonly bool _isTraitOption;
        private string _optionText;
        private bool _isOptionEnabled;
        private string _oddsText;
        private bool _hasOdds;
        private HintViewModel _hint;

        public EventOptionVM(EventOptionView view, ScriptContext context, Func<string?, string> render, Action<string> choose)
        {
            _choose = choose;
            _id = view.Option.Id;
            _isFavour = view.IsFavour;
            var optionText = render(view.Option.Text);
            var leveledMarker = LeveledTraitMarker(view, context);
            _isTraitOption = !view.IsFavour && (view.TraitGate != null || leveledMarker != null);
            _optionText = !_isTraitOption ? optionText : leveledMarker != null
                ? new TextObject("{=loa_event_trait_marker}[{LEVEL}] {TEXT}")
                    .SetTextVariable("LEVEL", leveledMarker).SetTextVariable("TEXT", optionText).ToString()
                : TraitMarked(view.TraitGate!, optionText, context);
            _isOptionEnabled = view.Enabled;
            _hasOdds = view.Odds != null;
            _oddsText = view.Odds == null ? string.Empty : view.Odds.Chance + "%";
            _hint = new HintViewModel(new TextObject("{=!}" + Tooltip(view, context, render)));
        }

        /// <summary>An option open to the player through a trait (C23): "[Fearless] Charge them".</summary>
        internal static string TraitMarked(TraitGate gate, string text, ScriptContext context) =>
            ScriptLineText.Render(new ScriptLine("{=loa_event_trait_marker}[{LEVEL}] {TEXT}", true,
                ("LEVEL", TraitGate.LevelValue(gate.Trait, gate.LevelFor(context))), ("TEXT", text)), context);

        private static string? LeveledTraitMarker(EventOptionView view, ScriptContext context)
        {
            var gate = view.LeveledTraitGate;
            var service = context.LeveledTraits;
            if (gate == null || service?.Find(gate.Trait) is not LeveledTraitTemplate template)
            {
                return null;
            }

            return new TextObject("{=loa_leveled_trait_rank_name}{TRAIT} {RANK}").SetTextVariable("TRAIT", new TextObject(template.Name))
                .SetTextVariable("RANK", service.LevelOf(gate.Trait)).ToString();
        }

        /// <summary>
        /// The tooltip: the option's own words, what it says about the player's character, what it does, the odds and
        /// how they were made, and why it is greyed out.
        /// </summary>
        internal static string Tooltip(EventOptionView view, ScriptContext context, Func<string?, string> render)
        {
            var parts = new List<string>();
            if (view.IsFavour)
            {
                parts.Add(new TextObject("{=loa_event_favour}Calls in a favour: always succeeds.").ToString());
            }

            if (view.Option.Tooltip != null)
            {
                parts.Add(render(view.Option.Tooltip));
            }

            if (view.TraitGate != null && !view.IsFavour)
            {
                parts.Add(ScriptLineText.Render(new ScriptLine("{=loa_event_trait_gate}Open to you because you are {LEVEL}.", true,
                    ("LEVEL", TraitGate.LevelValue(view.TraitGate.Trait, view.TraitGate.LevelFor(context)))), context));
            }

            if (view.LeveledTraitGate != null && !view.IsFavour)
            {
                parts.Add(ScriptLineText.Render(view.LeveledTraitGate.Describe(context), context));
            }

            if (view.TraitLines.Count > 0)
            {
                parts.Add(ScriptLineText.RenderAll(view.TraitLines, context, coloured: false));
            }

            if (view.Effects.Count > 0)
            {
                parts.Add(ScriptLineText.RenderAll(view.Effects, context, coloured: false));
            }
            else if (view.Odds == null && view.Option.Tooltip == null)
            {
                parts.Add(ScriptLineText.NothingHappens);
            }

            if (view.Odds != null)
            {
                var chance = new TextObject("{=loa_event_odds}Chance of success: {CHANCE}%");
                chance.SetTextVariable("CHANCE", view.Odds.Chance);
                parts.Add(chance + "\n" + ScriptLineText.RenderAll(view.Odds.Breakdown, context, coloured: false));
                if (view.Option.OnFailure.Count > 0)
                {
                    parts.Add(new TextObject("{=loa_event_on_failure}If it fails:") + "\n"
                        + ScriptLineText.RenderAll(ScriptDescriber.Effects(view.Option.OnFailure, context), context, coloured: false));
                }
            }

            if (!view.Enabled)
            {
                parts.Add(view.Reasons.Count == 0
                    ? new TextObject("{=loa_cond_generic}Requirements are not met").ToString()
                    : ScriptLineText.RenderAll(view.Reasons, context, coloured: false));
            }

            return string.Join("\n\n", parts.Where(p => p.Length > 0));
        }

        public void ExecuteChoose()
        {
            if (_isOptionEnabled)
            {
                _choose(_id);
            }
        }

        [DataSourceProperty]
        public string OptionText { get => _optionText; set { if (value != _optionText) { _optionText = value; OnPropertyChangedWithValue(value, nameof(OptionText)); } } }

        [DataSourceProperty]
        public bool IsOptionEnabled { get => _isOptionEnabled; set { if (value != _isOptionEnabled) { _isOptionEnabled = value; OnPropertyChangedWithValue(value, nameof(IsOptionEnabled)); } } }

        [DataSourceProperty]
        public string OddsText { get => _oddsText; set { if (value != _oddsText) { _oddsText = value; OnPropertyChangedWithValue(value, nameof(OddsText)); } } }

        [DataSourceProperty]
        public bool HasOdds { get => _hasOdds; set { if (value != _hasOdds) { _hasOdds = value; OnPropertyChangedWithValue(value, nameof(HasOdds)); } } }

        /// <summary>A dialogue option that calls in a favour (C22): drawn in the favour colour.</summary>
        [DataSourceProperty]
        public bool IsFavour => _isFavour;

        /// <summary>An option open to the player through a trait (C23): marked with the trait level and drawn in gold.</summary>
        [DataSourceProperty]
        public bool IsTraitOption => _isTraitOption;

        [DataSourceProperty]
        public bool IsPlain => !_isFavour && !_isTraitOption;

        [DataSourceProperty]
        public HintViewModel Hint { get => _hint; set { if (value != _hint) { _hint = value; OnPropertyChangedWithValue(value, nameof(Hint)); } } }
    }
}
