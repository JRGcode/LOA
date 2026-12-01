using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Starts;
using LOA.UI.Camp;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.UI.Starts
{
    /// <summary>
    /// The start screen on the main menu (C19): the starts on the left, Make Your Own and other open starts first and
    /// the narrative campaigns under their own header, the chosen one's story and what it gives in the middle, and
    /// Back, Reroll (random starts only) and Begin. What a start gives is one short line per item, each led by a vanilla
    /// icon (StartLines). Begin hands the start and its choice to the layer, which queues it and starts the game.
    /// Bound to GUI/Prefabs/LoaStartScreen.xml.
    /// </summary>
    public sealed class StartScreenVM : ViewModel
    {
        public const string DefaultArt = "LOA/LoaArt/event/default";

        private readonly StartService _service;
        private readonly Action<PendingStart> _begin;
        private readonly Action _back;
        private readonly Random _seeds = new Random(Environment.TickCount);

        private StartTemplate? _selected;
        private StartChoice? _choice;

        private MBBindingList<StartCardVM> _cards = new MBBindingList<StartCardVM>();
        private MBBindingList<StartCardVM> _narrativeCards = new MBBindingList<StartCardVM>();
        private string _narrativeText = string.Empty;
        private bool _hasNarrative;
        private string _titleText = string.Empty;
        private string _subtitleText = string.Empty;
        private string _nameText = string.Empty;
        private string _bodyText = string.Empty;
        private string _detailsText = string.Empty;
        private string _artPath = DefaultArt;
        private string _beginText = string.Empty;
        private string _backText = string.Empty;
        private string _rerollText = string.Empty;
        private bool _canReroll;
        private bool _canBegin;
        private bool _hasStarts;
        private string _emptyText = string.Empty;

        public StartScreenVM(StartService service, Action<PendingStart> begin, Action back)
        {
            _service = service;
            _begin = begin;
            _back = back;

            TitleText = new TextObject("{=loa_start_screen_title}Life of Adventure").ToString();
            SubtitleText = new TextObject("{=loa_start_screen_subtitle}Choose how your story begins").ToString();
            BeginText = new TextObject("{=loa_start_screen_begin}Begin").ToString();
            BackText = new TextObject("{=loa_start_screen_back}Back").ToString();
            RerollText = new TextObject("{=loa_start_screen_reroll}Reroll").ToString();
            EmptyText = new TextObject("{=loa_start_screen_empty}No starts are loaded. Check LOA.log for content errors.").ToString();

            NarrativeText = StartLines.Icon(StartLines.StorySprite, 4) + " " + new TextObject("{=loa_start_screen_narrative}Narrative campaigns").ToString();

            foreach (var template in service.All())
            {
                (StartTypes.IsNarrative(template.Type) ? NarrativeCards : Cards).Add(new StartCardVM(template, Select));
            }

            HasNarrative = NarrativeCards.Count > 0;
            HasStarts = Cards.Count > 0 || HasNarrative;
            var first = Cards.Count > 0 ? Cards[0] : NarrativeCards.FirstOrDefault();
            if (first != null)
            {
                Select(first.Template);
            }
        }

        public void ExecuteBegin()
        {
            if (_selected == null || !CanBegin)
            {
                return;
            }

            _begin(new PendingStart(_selected, _selected.IsCustom ? null : _choice));
        }

        public void ExecuteBack() => _back();

        public void ExecuteReroll()
        {
            if (_selected?.IsRandom == true)
            {
                _choice = _service.Roll(_selected, NewRandom());
                ShowDetails();
            }
        }

        private void Select(StartTemplate template)
        {
            _selected = template;
            foreach (var card in Cards.Concat(NarrativeCards))
            {
                card.IsSelected = card.Template == template;
            }

            _choice = template.IsFeatured ? _service.Featured(template)
                : template.IsRandom ? _service.Roll(template, NewRandom())
                : null;

            NameText = new TextObject(template.Name).ToString();
            BodyText = new TextObject(template.Text).ToString();
            ArtPath = template.Art != null && LoaArtCache.Exists(template.Art) ? template.Art : DefaultArt;
            CanReroll = template.IsRandom;
            CanBegin = true;
            ShowDetails();
        }

        private IRandom NewRandom() => new SeededRandom(_seeds.Next());

        private void ShowDetails()
        {
            if (_selected == null)
            {
                DetailsText = string.Empty;
                return;
            }

            DetailsText = _selected.IsCustom ? CustomDetails(_selected) : ChoiceDetails(_choice);
        }

        /// <summary>What a featured or random start gives, one short line each, led by its icon.</summary>
        private static string ChoiceDetails(StartChoice? choice)
        {
            if (choice == null)
            {
                return string.Empty;
            }

            var lines = new List<string>();
            var culture = StartTexts.CultureName(choice.CultureId);
            var who = choice.HeroName == null ? culture : Hero(choice) + (culture.Length == 0 ? string.Empty : ", " + culture);
            if (who.Length > 0)
            {
                lines.Add(StartLines.Row(StartLines.HeroSprite, who));
            }

            if (choice.Gold != null)
            {
                lines.Add(StartLines.Row(StartLines.GoldSprite, StartLines.Gold(choice.Gold.Value.ToString(CultureInfo.InvariantCulture))));
            }

            if (choice.Skills.Count > 0)
            {
                lines.Add(StartLines.Skills(choice.Skills));
            }

            if (choice.Traits.Any(t => t.Value != 0))
            {
                lines.Add(StartLines.Traits(choice.Traits));
            }

            if (choice.Bands.Count > 0)
            {
                lines.Add(StartLines.Row(StartLines.BandSprite, string.Join(", ", choice.Bands.Select(Band))));
            }

            if (choice.Artifacts.Count > 0)
            {
                lines.Add(StartLines.Artifacts(choice.Artifacts));
            }

            if (choice.Purpose != null)
            {
                lines.Add(StartLines.Row(StartLines.PurposeSprite, StartTexts.PurposeName(choice.Purpose)));
            }

            return string.Join("\n", lines);
        }

        /// <summary>A custom start: LOA's creation screen, then points to spend on the company.</summary>
        private static string CustomDetails(StartTemplate template)
        {
            var lines = new List<string>
            {
                StartLines.Row(StartLines.HeroSprite, new TextObject("{=loa_start_screen_custom_hero}Design your hero").ToString()),
                StartLines.Row(StartLines.PointsSprite, new TextObject("{=loa_start_screen_custom_points}{POINTS} points for purpose, bands and artifacts")
                    .SetTextVariable("POINTS", StartLines.Gold(template.DefaultPoints.ToString(CultureInfo.InvariantCulture))).ToString()),
            };

            if (template.Gold != null)
            {
                lines.Add(StartLines.Row(StartLines.GoldSprite, StartLines.Gold(template.Gold.Value.ToString(CultureInfo.InvariantCulture))));
            }

            return string.Join("\n", lines);
        }

        private static string Hero(StartChoice choice)
        {
            var name = StartLines.Gold(new TextObject(choice.HeroName).ToString());
            return choice.Age == null
                ? name
                : new TextObject("{=loa_start_screen_hero_age}{NAME}, {AGE}").SetTextVariable("NAME", name).SetTextVariable("AGE", choice.Age.Value).ToString();
        }

        private static string Band(StartBand band) =>
            band.Count > 1
                ? new TextObject("{=loa_start_screen_band_count}{COUNT}x {BAND}").SetTextVariable("BAND", StartTexts.BandName(band.TemplateId)).SetTextVariable("COUNT", band.Count).ToString()
                : StartTexts.BandName(band.TemplateId);

        public override void OnFinalize()
        {
            base.OnFinalize();
            Cards.Clear();
            NarrativeCards.Clear();
        }

        [DataSourceProperty]
        public MBBindingList<StartCardVM> Cards { get => _cards; set { if (value != _cards) { _cards = value; OnPropertyChangedWithValue(value, nameof(Cards)); } } }

        [DataSourceProperty]
        public MBBindingList<StartCardVM> NarrativeCards { get => _narrativeCards; set { if (value != _narrativeCards) { _narrativeCards = value; OnPropertyChangedWithValue(value, nameof(NarrativeCards)); } } }

        [DataSourceProperty]
        public string NarrativeText { get => _narrativeText; set { if (value != _narrativeText) { _narrativeText = value; OnPropertyChangedWithValue(value, nameof(NarrativeText)); } } }

        [DataSourceProperty]
        public bool HasNarrative { get => _hasNarrative; set { if (value != _hasNarrative) { _hasNarrative = value; OnPropertyChangedWithValue(value, nameof(HasNarrative)); } } }

        [DataSourceProperty]
        public string TitleText { get => _titleText; set { if (value != _titleText) { _titleText = value; OnPropertyChangedWithValue(value, nameof(TitleText)); } } }

        [DataSourceProperty]
        public string SubtitleText { get => _subtitleText; set { if (value != _subtitleText) { _subtitleText = value; OnPropertyChangedWithValue(value, nameof(SubtitleText)); } } }

        [DataSourceProperty]
        public string NameText { get => _nameText; set { if (value != _nameText) { _nameText = value; OnPropertyChangedWithValue(value, nameof(NameText)); } } }

        [DataSourceProperty]
        public string BodyText { get => _bodyText; set { if (value != _bodyText) { _bodyText = value; OnPropertyChangedWithValue(value, nameof(BodyText)); } } }

        [DataSourceProperty]
        public string DetailsText { get => _detailsText; set { if (value != _detailsText) { _detailsText = value; OnPropertyChangedWithValue(value, nameof(DetailsText)); } } }

        [DataSourceProperty]
        public string ArtPath { get => _artPath; set { if (value != _artPath) { _artPath = value; OnPropertyChangedWithValue(value, nameof(ArtPath)); } } }

        [DataSourceProperty]
        public string BeginText { get => _beginText; set { if (value != _beginText) { _beginText = value; OnPropertyChangedWithValue(value, nameof(BeginText)); } } }

        [DataSourceProperty]
        public string BackText { get => _backText; set { if (value != _backText) { _backText = value; OnPropertyChangedWithValue(value, nameof(BackText)); } } }

        [DataSourceProperty]
        public string RerollText { get => _rerollText; set { if (value != _rerollText) { _rerollText = value; OnPropertyChangedWithValue(value, nameof(RerollText)); } } }

        [DataSourceProperty]
        public bool CanReroll { get => _canReroll; set { if (value != _canReroll) { _canReroll = value; OnPropertyChangedWithValue(value, nameof(CanReroll)); } } }

        [DataSourceProperty]
        public bool CanBegin { get => _canBegin; set { if (value != _canBegin) { _canBegin = value; OnPropertyChangedWithValue(value, nameof(CanBegin)); } } }

        [DataSourceProperty]
        public bool HasStarts { get => _hasStarts; set { if (value != _hasStarts) { _hasStarts = value; OnPropertyChangedWithValue(value, nameof(HasStarts)); OnPropertyChangedWithValue(!value, nameof(HasNoStarts)); } } }

        [DataSourceProperty]
        public bool HasNoStarts => !_hasStarts;

        [DataSourceProperty]
        public string EmptyText { get => _emptyText; set { if (value != _emptyText) { _emptyText = value; OnPropertyChangedWithValue(value, nameof(EmptyText)); } } }
    }

    /// <summary>One start in the list.</summary>
    public sealed class StartCardVM : ViewModel
    {
        private readonly Action<StartTemplate> _select;
        private string _nameText;
        private bool _isSelected;

        public StartCardVM(StartTemplate template, Action<StartTemplate> select)
        {
            Template = template;
            _select = select;
            _nameText = new TextObject(template.Name).ToString();
        }

        public StartTemplate Template { get; }

        public void ExecuteSelect() => _select(Template);

        [DataSourceProperty]
        public string NameText { get => _nameText; set { if (value != _nameText) { _nameText = value; OnPropertyChangedWithValue(value, nameof(NameText)); } } }

        [DataSourceProperty]
        public bool IsSelected { get => _isSelected; set { if (value != _isSelected) { _isSelected = value; OnPropertyChangedWithValue(value, nameof(IsSelected)); } } }
    }
}
