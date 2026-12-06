using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CharacterCreator.Api;
using CharacterCreator.Creation;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;

namespace CharacterCreator.UI
{
    /// <summary>
    /// The creator's one screen, laid out after CK3's character designer: who the hero is on the left (name, clan and
    /// banner, culture, sex, age, outfit, start town, the appearance and banner editors, then any mod's panels), the
    /// hero in the middle, and what they start with on the right (culture, attributes and skills with plus and minus
    /// buttons, traits, with a "+" that slides out a blade of traits to take when a mod offers them, as CK3's designer
    /// does). Bound by GUI/Prefabs/CharacterCreatorScreen.xml. Checked against refs/1.5.7:
    /// HeroViewModel.FillFrom, BannerImageIdentifierVM, CharacterCreationCultureVM (the culture's name, description and
    /// feats), CampaignUIHelper.IsStringApplicableForHeroName and the skill icon path, Skills.All, Attributes.All,
    /// SkillObject.Attributes, HeroDeveloper.GetFocus, DefaultTraits.Personality, SelectorVM, Settlement.All,
    /// Settlement.OwnerClan and MapFaction.
    /// </summary>
    public sealed class CreatorVM : CreatorViewModel
    {
        private readonly CreatorSession _session;
        private readonly Action _openFace;
        private readonly Action _openBanner;
        private readonly Action _back;
        private readonly Action _begin;
        private readonly HashSet<string> _openPickers = new HashSet<string>();
        private readonly List<CreatorTownVM> _allTowns = new List<CreatorTownVM>();
        private Action? _pending;

        private string _nameText = string.Empty;
        private string _clanNameText = string.Empty;
        private string _cultureText = string.Empty;
        private string _sexText = string.Empty;
        private string _ageText = string.Empty;
        private string _outfitText = string.Empty;
        private string _startText = string.Empty;
        private bool _hasOutfits;
        private BannerImageIdentifierVM? _banner;
        private BannerImageIdentifierVM? _startBanner;
        private HeroViewModel? _hero;
        private MBBindingList<CreatorPanelVM> _panels = new MBBindingList<CreatorPanelVM>();
        private MBBindingList<CreatorLineVM> _cultureLines = new MBBindingList<CreatorLineVM>();
        private MBBindingList<CreatorLineVM> _lines = new MBBindingList<CreatorLineVM>();
        private MBBindingList<CreatorLineVM> _summaryLines = new MBBindingList<CreatorLineVM>();
        private MBBindingList<CreatorOptionVM> _traitOptions = new MBBindingList<CreatorOptionVM>();
        private MBBindingList<CreatorOptionVM> _pickedTraits = new MBBindingList<CreatorOptionVM>();
        private string _personalityText = string.Empty;
        private bool _hasPersonalityText;
        private bool _hasPickedTraits;
        private bool _hasTraitPicker;
        private bool _hasNoTraitOptions;
        private bool _isTraitBladeOpen;
        private MBBindingList<CreatorTownVM> _towns = new MBBindingList<CreatorTownVM>();
        private bool _canBegin = true;
        private string _blockText = string.Empty;
        private bool _hasBlock;
        private bool _isTownPickerOpen;
        private string _townSearchText = string.Empty;
        private bool _hasNoTowns;
        private bool _showLevels;

        internal CreatorVM(CreatorSession session, Action openFace, Action openBanner, Action back, Action begin)
        {
            _session = session;
            _openFace = openFace;
            _openBanner = openBanner;
            _back = back;
            _begin = begin;
            Guard("build the stats", BuildStats);
            Refresh();
        }

        [DataSourceProperty] public string TitleText => CreatorTexts.Title;
        [DataSourceProperty] public string NameLabel => CreatorTexts.NameLabel;
        [DataSourceProperty] public string ClanLabel => CreatorTexts.ClanLabel;
        [DataSourceProperty] public string CultureLabel => CreatorTexts.Culture;
        [DataSourceProperty] public string SexLabel => CreatorTexts.Sex;
        [DataSourceProperty] public string AgeLabel => CreatorTexts.Age;
        [DataSourceProperty] public string OutfitLabel => CreatorTexts.Outfit;
        [DataSourceProperty] public string StartLabel => CreatorTexts.StartLabel;
        [DataSourceProperty] public string ChooseText => CreatorTexts.Choose;
        [DataSourceProperty] public string AppearanceText => CreatorTexts.Appearance;
        [DataSourceProperty] public string BannerText => CreatorTexts.Banner;
        [DataSourceProperty] public string BackText => CreatorTexts.Back;
        [DataSourceProperty] public string BeginText => CreatorTexts.Begin;
        [DataSourceProperty] public string AttributesText => CreatorTexts.Attributes;
        [DataSourceProperty] public string FocusHeaderText => CreatorTexts.FocusHeader;
        [DataSourceProperty] public string LevelsHeaderText => CreatorTexts.LevelsHeader;
        [DataSourceProperty] public string TownTitleText => CreatorTexts.TownTitle;
        [DataSourceProperty] public string TownSearchLabel => CreatorTexts.TownSearch;
        [DataSourceProperty] public string NoTownsText => CreatorTexts.NoTowns;
        [DataSourceProperty] public string CloseText => CreatorTexts.Close;
        [DataSourceProperty] public string TraitsText => CreatorTexts.Traits;
        [DataSourceProperty] public string TraitBladeTitleText => CreatorTexts.TraitBladeTitle;
        [DataSourceProperty] public string TraitBladeHintText => CreatorTexts.TraitBladeHint;
        [DataSourceProperty] public string NoTraitOptionsText => CreatorTexts.NoTraitOptions;
        [DataSourceProperty] public HintViewModel AddTraitHint { get; } = MakeHint(CreatorTexts.AddTraitHint);
        [DataSourceProperty] public HintViewModel NameHint { get; } = MakeHint(CreatorTexts.NameHint);
        [DataSourceProperty] public HintViewModel ClanHint { get; } = MakeHint(CreatorTexts.ClanHint);
        [DataSourceProperty] public HintViewModel CultureHint { get; } = MakeHint(CreatorTexts.CultureHint);
        [DataSourceProperty] public HintViewModel AgeHint { get; } = MakeHint(CreatorTexts.AgeHint);
        [DataSourceProperty] public HintViewModel OutfitHint { get; } = MakeHint(CreatorTexts.OutfitHint);
        [DataSourceProperty] public HintViewModel StartHint { get; } = MakeHint(CreatorTexts.StartHint);
        [DataSourceProperty] public HintViewModel AppearanceHint { get; } = MakeHint(CreatorTexts.AppearanceHint);
        [DataSourceProperty] public HintViewModel BannerHint { get; } = MakeHint(CreatorTexts.BannerHint);
        [DataSourceProperty] public HintViewModel RandomNameHint { get; } = MakeHint(CreatorTexts.RandomNameHint);
        [DataSourceProperty] public HintViewModel RandomClanHint { get; } = MakeHint(CreatorTexts.RandomClanHint);
        [DataSourceProperty] public HintViewModel RandomBannerHint { get; } = MakeHint(CreatorTexts.RandomBannerHint);

        /// <summary>The name box. Two-way: typing sets the hero's name as it goes.</summary>
        [DataSourceProperty]
        public string NameText
        {
            get => _nameText;
            set
            {
                if (value != _nameText)
                {
                    Set(ref _nameText, value ?? string.Empty, nameof(NameText));
                    Guard("rename", () => _session.Rename(_nameText));
                    RefreshBlock();
                }
            }
        }

        [DataSourceProperty]
        public string ClanNameText
        {
            get => _clanNameText;
            set
            {
                if (value != _clanNameText)
                {
                    Set(ref _clanNameText, value ?? string.Empty, nameof(ClanNameText));
                    Guard("rename the clan", () => _session.RenameClan(_clanNameText));
                    RefreshBlock();
                }
            }
        }

        [DataSourceProperty] public string CultureText { get => _cultureText; set => Set(ref _cultureText, value, nameof(CultureText)); }
        [DataSourceProperty] public string SexText { get => _sexText; set => Set(ref _sexText, value, nameof(SexText)); }
        [DataSourceProperty] public string AgeText { get => _ageText; set => Set(ref _ageText, value, nameof(AgeText)); }
        [DataSourceProperty] public string OutfitText { get => _outfitText; set => Set(ref _outfitText, value, nameof(OutfitText)); }
        [DataSourceProperty] public string StartText { get => _startText; set => Set(ref _startText, value, nameof(StartText)); }
        [DataSourceProperty] public bool HasOutfits { get => _hasOutfits; set => Set(ref _hasOutfits, value, nameof(HasOutfits)); }
        [DataSourceProperty] public BannerImageIdentifierVM? Banner { get => _banner; set => Set(ref _banner, value, nameof(Banner)); }
        [DataSourceProperty] public BannerImageIdentifierVM? StartBanner { get => _startBanner; set => Set(ref _startBanner, value, nameof(StartBanner)); }
        [DataSourceProperty] public HeroViewModel? Hero { get => _hero; set => Set(ref _hero, value, nameof(Hero)); }
        [DataSourceProperty] public MBBindingList<CreatorPanelVM> Panels { get => _panels; set => Set(ref _panels, value, nameof(Panels)); }
        [DataSourceProperty] public MBBindingList<CreatorLineVM> CultureLines { get => _cultureLines; set => Set(ref _cultureLines, value, nameof(CultureLines)); }
        [DataSourceProperty] public MBBindingList<CreatorAttributeVM> Attributes { get; } = new MBBindingList<CreatorAttributeVM>();
        [DataSourceProperty] public MBBindingList<CreatorLineVM> Lines { get => _lines; set => Set(ref _lines, value, nameof(Lines)); }

        /// <summary>Each mod's summary, drawn under the traits.</summary>
        [DataSourceProperty] public MBBindingList<CreatorLineVM> SummaryLines { get => _summaryLines; set => Set(ref _summaryLines, value, nameof(SummaryLines)); }

        /// <summary>The hero's personality traits (Mercy, Valor...), or "None yet" when there are none and no trait is picked.</summary>
        [DataSourceProperty] public string PersonalityText { get => _personalityText; set => Set(ref _personalityText, value, nameof(PersonalityText)); }
        [DataSourceProperty] public bool HasPersonalityText { get => _hasPersonalityText; set => Set(ref _hasPersonalityText, value, nameof(HasPersonalityText)); }

        /// <summary>The traits taken from the blade, as icons under the Traits heading. Clicking one gives it back.</summary>
        [DataSourceProperty] public MBBindingList<CreatorOptionVM> PickedTraits { get => _pickedTraits; set => Set(ref _pickedTraits, value, nameof(PickedTraits)); }
        [DataSourceProperty] public bool HasPickedTraits { get => _hasPickedTraits; set => Set(ref _hasPickedTraits, value, nameof(HasPickedTraits)); }

        /// <summary>Every trait on offer, in the blade.</summary>
        [DataSourceProperty] public MBBindingList<CreatorOptionVM> TraitOptions { get => _traitOptions; set => Set(ref _traitOptions, value, nameof(TraitOptions)); }
        [DataSourceProperty] public bool HasNoTraitOptions { get => _hasNoTraitOptions; set => Set(ref _hasNoTraitOptions, value, nameof(HasNoTraitOptions)); }

        /// <summary>True when a mod offers traits: the "+" by the Traits heading shows.</summary>
        [DataSourceProperty] public bool HasTraitPicker { get => _hasTraitPicker; set => Set(ref _hasTraitPicker, value, nameof(HasTraitPicker)); }
        [DataSourceProperty] public bool IsTraitBladeOpen { get => _isTraitBladeOpen; set => Set(ref _isTraitBladeOpen, value, nameof(IsTraitBladeOpen)); }

        /// <summary>The town picker or the trait blade is open, so Escape closes it first.</summary>
        public bool HasOverlay => IsTownPickerOpen || IsTraitBladeOpen;
        [DataSourceProperty] public MBBindingList<CreatorTownVM> Towns { get => _towns; set => Set(ref _towns, value, nameof(Towns)); }
        [DataSourceProperty] public bool CanBegin { get => _canBegin; set => Set(ref _canBegin, value, nameof(CanBegin)); }
        [DataSourceProperty] public string BlockText { get => _blockText; set => Set(ref _blockText, value, nameof(BlockText)); }
        [DataSourceProperty] public bool HasBlock { get => _hasBlock; set => Set(ref _hasBlock, value, nameof(HasBlock)); }
        [DataSourceProperty] public bool IsTownPickerOpen { get => _isTownPickerOpen; set => Set(ref _isTownPickerOpen, value, nameof(IsTownPickerOpen)); }
        [DataSourceProperty] public bool HasNoTowns { get => _hasNoTowns; set => Set(ref _hasNoTowns, value, nameof(HasNoTowns)); }

        /// <summary>True when the age gives free skill levels or the stat panel sells them: the Levels column shows.</summary>
        [DataSourceProperty] public bool ShowLevels { get => _showLevels; set => Set(ref _showLevels, value, nameof(ShowLevels)); }

        /// <summary>The start picker's search box. Matches town, clan, kingdom or culture names.</summary>
        [DataSourceProperty]
        public string TownSearchText
        {
            get => _townSearchText;
            set
            {
                if (value != _townSearchText)
                {
                    Set(ref _townSearchText, value ?? string.Empty, nameof(TownSearchText));
                    Guard("search the towns", FilterTowns);
                }
            }
        }

        /// <summary>Reads everything from the session and the player again. Called after every change.</summary>
        public void Refresh()
        {
            Guard("refresh", () =>
            {
                // The boxes keep what was typed; only a name the session changed itself (a new culture's default) is put back.
                if (CreatorRules.CleanName(_nameText) != _session.FirstName)
                {
                    _nameText = _session.FirstName;
                    OnPropertyChangedWithValue(_nameText, nameof(NameText));
                }

                if (CreatorRules.CleanName(_clanNameText) != _session.ClanName)
                {
                    _clanNameText = _session.ClanName;
                    OnPropertyChangedWithValue(_clanNameText, nameof(ClanNameText));
                }

                CultureText = GameTexts.FindText("str_culture_rich_name", _session.Culture.StringId).ToString();
                SexText = _session.IsFemale ? CreatorTexts.Female : CreatorTexts.Male;
                AgeText = CreatorTexts.AgeValue(_session.Age.Age);
                HasOutfits = _session.OutfitCount > 1;
                OutfitText = _session.OutfitCount == 0 ? string.Empty : CreatorTexts.OutfitName(_session.OutfitId);

                var clan = Clan.PlayerClan;
                Banner = clan?.Banner == null ? null : new BannerImageIdentifierVM(clan.Banner, nineGrid: true);

                var hero = new HeroViewModel();
                hero.FillFrom(TaleWorlds.CampaignSystem.Hero.MainHero);
                Hero = hero;

                RefreshStart();
                RefreshPanels();
                RefreshCultureLines();
                RefreshStats();
                RefreshLines();
                RefreshTraits();
                RefreshSummary();
                RefreshBlock();
            });
        }

        /// <summary>Applies a dropdown's change, which can't run while the dropdown is still raising it.</summary>
        public void Tick()
        {
            var pending = _pending;
            if (pending != null)
            {
                _pending = null;
                Change(pending);
            }
        }

        /// <summary>Escape closes the town picker, else the trait blade. True when it closed one.</summary>
        public bool CloseOverlay()
        {
            if (IsTownPickerOpen)
            {
                IsTownPickerOpen = false;
                return true;
            }

            if (IsTraitBladeOpen)
            {
                IsTraitBladeOpen = false;
                return true;
            }

            return false;
        }

        public void ExecutePreviousCulture() => Change(() => _session.CycleCulture(-1));
        public void ExecuteNextCulture() => Change(() => _session.CycleCulture(1));
        public void ExecuteToggleSex() => Change(_session.ToggleSex);
        public void ExecutePreviousAge() => Change(() => _session.CycleAge(-1));
        public void ExecuteNextAge() => Change(() => _session.CycleAge(1));
        public void ExecutePreviousOutfit() => Change(() => _session.CycleOutfit(-1));
        public void ExecuteNextOutfit() => Change(() => _session.CycleOutfit(1));
        public void ExecuteAppearance() => Guard("open the face editor", _openFace);
        public void ExecuteBanner() => Guard("open the banner editor", _openBanner);
        public void ExecuteRandomName() => Change(_session.RandomName);
        public void ExecuteRandomClanName() => Change(_session.RandomClanName);
        public void ExecuteRandomBanner() => Change(_session.RandomBanner);
        public void ExecuteBack() => Guard("go back", _back);

        public void ExecuteBegin()
        {
            RefreshBlock();
            if (CanBegin)
            {
                Guard("begin", _begin);
            }
        }

        public void ExecuteOpenTownPicker()
        {
            Guard("open the town picker", () =>
            {
                if (_allTowns.Count == 0)
                {
                    BuildTowns();
                }

                FilterTowns();
                IsTownPickerOpen = true;
            });
        }

        public void ExecuteCloseTownPicker() => IsTownPickerOpen = false;

        /// <summary>The "+" by the Traits heading: opens the blade, or shuts it if open.</summary>
        public void ExecuteToggleTraitBlade() => IsTraitBladeOpen = HasTraitPicker && !IsTraitBladeOpen;

        public void ExecuteCloseTraitBlade() => IsTraitBladeOpen = false;

        private void Change(Action action)
        {
            Guard("change", action);
            Refresh();
        }

        private void RefreshStart()
        {
            var id = _session.StartSettlementId;
            var settlement = id.Length == 0 ? null : Settlement.Find(id);
            StartText = settlement == null ? CreatorTexts.StartDefault : settlement.Name.ToString();
            var banner = settlement?.OwnerClan?.Banner;
            StartBanner = banner == null ? null : new BannerImageIdentifierVM(banner, nineGrid: true);
            foreach (var town in _allTowns)
            {
                town.IsSelected = town.Id == id;
            }
        }

        private void BuildTowns()
        {
            _allTowns.Clear();
            _allTowns.Add(new CreatorTownVM(string.Empty, CreatorTexts.StartDefault, string.Empty, null,
                CreatorTexts.StartDefault.ToLowerInvariant(), _session.StartSettlementId.Length == 0, () => PickTown(string.Empty)));

            foreach (var settlement in Settlement.All.Where(s => s.IsTown).OrderBy(s => s.Name.ToString()))
            {
                var id = settlement.StringId;
                var name = settlement.Name.ToString();
                var clan = settlement.OwnerClan;
                var faction = settlement.MapFaction;
                var clanName = clan?.Name?.ToString() ?? string.Empty;
                var factionName = faction?.Name?.ToString() ?? string.Empty;
                var cultureName = settlement.Culture?.Name?.ToString() ?? string.Empty;
                var owner = string.Join(" · ", new[] { factionName, clanName == factionName ? string.Empty : clanName, cultureName }.Where(s => s.Length > 0));
                var search = string.Join(" ", name, clanName, factionName, cultureName).ToLowerInvariant();
                var banner = clan?.Banner == null ? null : new BannerImageIdentifierVM(clan.Banner, nineGrid: true);
                _allTowns.Add(new CreatorTownVM(id, name, owner, banner, search, id == _session.StartSettlementId, () => PickTown(id)));
            }
        }

        private void FilterTowns()
        {
            var words = _townSearchText.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var towns = new MBBindingList<CreatorTownVM>();
            foreach (var town in _allTowns)
            {
                if (words.All(w => town.SearchText.Contains(w)))
                {
                    towns.Add(town);
                }
            }

            Towns = towns;
            HasNoTowns = towns.Count == 0;
        }

        private void PickTown(string id)
        {
            IsTownPickerOpen = false;
            Change(() => _session.SetStartSettlement(id));
        }

        private void RefreshPanels()
        {
            var panels = new MBBindingList<CreatorPanelVM>();
            var panelIndex = 0;
            foreach (var panel in _session.Panels)
            {
                try
                {
                    var sections = new MBBindingList<CreatorSectionVM>();
                    foreach (var section in panel.GetSections())
                    {
                        var sectionId = section.Id;
                        var key = panelIndex + "/" + sectionId;
                        sections.Add(new CreatorSectionVM(
                            section,
                            optionId => Change(() => _session.Toggle(panel, sectionId, optionId)),
                            optionId => _pending = () => _session.Toggle(panel, sectionId, optionId),
                            _openPickers.Contains(key),
                            () => Change(() =>
                            {
                                if (!_openPickers.Remove(key))
                                {
                                    _openPickers.Add(key);
                                }
                            })));
                    }

                    panels.Add(new CreatorPanelVM(panel.Title, panel.HeaderText, sections));
                }
                catch (Exception ex)
                {
                    CreatorLog.Error("A panel could not be drawn", ex);
                }

                panelIndex++;
            }

            Panels = panels;
        }

        private void RefreshCultureLines()
        {
            var lines = new MBBindingList<CreatorLineVM>();
            var culture = _session.Culture;
            lines.Add(new CreatorLineVM(CultureText, isHeader: true));
            foreach (var feat in culture.GetCulturalFeats(f => f.IsPositive))
            {
                lines.Add(new CreatorLineVM(CreatorText.Good("+ ") + feat.Description, isHeader: false));
            }

            foreach (var feat in culture.GetCulturalFeats(f => !f.IsPositive))
            {
                lines.Add(new CreatorLineVM(CreatorText.Bad("- ") + feat.Description, isHeader: false));
            }

            CultureLines = lines;
        }

        /// <summary>One row per attribute and one per skill, made once; <see cref="RefreshStats"/> fills in the numbers.</summary>
        private void BuildStats()
        {
            var skills = Skills.All.ToList();
            foreach (var attribute in TaleWorlds.CampaignSystem.Extensions.Attributes.All)
            {
                var attributeId = attribute.StringId;
                var row = new CreatorAttributeVM(
                    attributeId,
                    () => Change(() => _session.AddStat(CreatorStatKind.Attribute, attributeId)),
                    () => Change(() => _session.RemoveStat(CreatorStatKind.Attribute, attributeId)))
                {
                    NameText = attribute.Name.ToString(),
                };

                foreach (var skill in skills.Where(s => s.Attributes != null && s.Attributes.Contains(attribute)))
                {
                    var skillId = skill.StringId;
                    row.Skills.Add(new CreatorSkillVM(
                        skillId,
                        add => Change(() => Stat(add, CreatorStatKind.Focus, skillId)),
                        add => Change(() => Stat(add, CreatorStatKind.Skill, skillId)))
                    {
                        NameText = skill.Name.ToString(),
                    });
                }

                Attributes.Add(row);
            }
        }

        private void Stat(bool add, CreatorStatKind kind, string id)
        {
            if (add)
            {
                _session.AddStat(kind, id);
            }
            else
            {
                _session.RemoveStat(kind, id);
            }
        }

        private void RefreshStats()
        {
            var hero = TaleWorlds.CampaignSystem.Hero.MainHero;
            var stats = _session.Stats;
            ShowLevels = stats.HasSkillLevels;
            foreach (var row in Attributes)
            {
                var attribute = CreatorSession.FindAttribute(row.Id);
                if (attribute == null || hero == null)
                {
                    continue;
                }

                row.ValueText = Planned(hero.GetAttributeValue(attribute), stats.Added(CreatorStatKind.Attribute, row.Id));
                row.CanAdd = _session.CanAddStat(CreatorStatKind.Attribute, row.Id);
                row.CanRemove = stats.CanRemove(CreatorStatKind.Attribute, row.Id);
                foreach (var skillRow in row.Skills)
                {
                    var skill = CreatorSession.FindSkill(skillRow.Id);
                    if (skill == null)
                    {
                        continue;
                    }

                    skillRow.ValueText = Planned(hero.GetSkillValue(skill), stats.AddedLevels(skillRow.Id));
                    skillRow.FocusText = Planned(hero.HeroDeveloper.GetFocus(skill), stats.Added(CreatorStatKind.Focus, skillRow.Id));
                    skillRow.CanAddFocus = _session.CanAddStat(CreatorStatKind.Focus, skillRow.Id);
                    skillRow.CanRemoveFocus = stats.CanRemove(CreatorStatKind.Focus, skillRow.Id);
                    skillRow.ShowLevels = ShowLevels;
                    skillRow.LevelsText = stats.AddedLevels(skillRow.Id) > 0 ? CreatorText.Good("+" + Number(stats.AddedLevels(skillRow.Id))) : string.Empty;
                    skillRow.CanAddLevels = skillRow.ShowLevels && _session.CanAddStat(CreatorStatKind.Skill, skillRow.Id);
                    skillRow.CanRemoveLevels = stats.CanRemove(CreatorStatKind.Skill, skillRow.Id);
                    skillRow.SetLevelStep(stats.Rates.SkillStep);
                }
            }
        }

        private void RefreshLines()
        {
            var lines = new MBBindingList<CreatorLineVM>();
            var stats = _session.Stats;

            lines.Add(new CreatorLineVM(CreatorTexts.FreePoints(stats.FreeFocus, stats.FreeAttributes, stats.FreeSteps * stats.Rates.SkillStep), isHeader: false));
            if (_session.StatPanel != null)
            {
                var rates = stats.Rates;
                lines.Add(new CreatorLineVM(CreatorTexts.StatRates(rates.FocusCost, rates.AttributeCost, rates.SkillStep, rates.SkillStepCost), isHeader: false));
                lines.Add(new CreatorLineVM(CreatorText.Gold(CreatorTexts.StatSpend(stats.Cost)), isHeader: false));
            }

            if (stats.UnusedFocus > 0 || stats.UnusedAttributes > 0)
            {
                lines.Add(new CreatorLineVM(CreatorTexts.Unused(stats.UnusedFocus, stats.UnusedAttributes), isHeader: false));
            }

            if (stats.UnusedSkillLevels > 0)
            {
                lines.Add(new CreatorLineVM(CreatorText.Bad(CreatorTexts.UnusedLevels(stats.UnusedSkillLevels)), isHeader: false));
            }

            Lines = lines;
        }

        /// <summary>The Traits block: personality traits as text, then the picked traits as icons, and the blade's list.</summary>
        private void RefreshTraits()
        {
            var hero = TaleWorlds.CampaignSystem.Hero.MainHero;
            var personality = new List<string>();
            foreach (var trait in DefaultTraits.Personality)
            {
                var level = hero?.GetTraitLevel(trait) ?? 0;
                if (level != 0)
                {
                    var text = trait.Name + " " + (level > 0 ? "+" : string.Empty) + Number(level);
                    personality.Add(level > 0 ? CreatorText.Good(text) : CreatorText.Bad(text));
                }
            }

            var options = new MBBindingList<CreatorOptionVM>();
            var picked = new MBBindingList<CreatorOptionVM>();
            if (_session.HasTraits)
            {
                foreach (var (panel, option) in _session.TraitOptions())
                {
                    var optionId = option.Id;
                    void Toggle() => Change(() => _session.ToggleTrait(panel, optionId));
                    options.Add(new CreatorOptionVM(option, Toggle));
                    if (option.IsSelected)
                    {
                        var hint = string.IsNullOrEmpty(option.Hint) ? CreatorTexts.RemoveTraitHint : option.Hint + "\n\n" + CreatorTexts.RemoveTraitHint;
                        picked.Add(new CreatorOptionVM(new CreatorOption(option.Id, option.Text, option.CostText, hint, true, true,
                            option.Label, option.Sprite, option.CharacterId, option.ImagePath), Toggle));
                    }
                }
            }

            // The "+" shows only when some panel offers a trait now (LOA offers none with its trait bonuses off).
            HasTraitPicker = options.Count > 0;
            if (!HasTraitPicker)
            {
                IsTraitBladeOpen = false;
            }

            TraitOptions = options;
            PickedTraits = picked;
            HasNoTraitOptions = options.Count == 0;
            HasPickedTraits = picked.Count > 0;
            PersonalityText = personality.Count > 0 ? string.Join("   ", personality) : picked.Count == 0 ? CreatorTexts.NoTraits : string.Empty;
            HasPersonalityText = PersonalityText.Length > 0;
        }

        private void RefreshSummary()
        {
            var lines = new MBBindingList<CreatorLineVM>();
            foreach (var panel in _session.Panels)
            {
                try
                {
                    var summary = panel.GetSummaryLines();
                    if (summary.Count > 0)
                    {
                        lines.Add(new CreatorLineVM(panel.Title, isHeader: true));
                        foreach (var line in summary)
                        {
                            lines.Add(new CreatorLineVM(line, isHeader: false));
                        }
                    }
                }
                catch (Exception ex)
                {
                    CreatorLog.Error("A panel's summary could not be drawn", ex);
                }
            }

            SummaryLines = lines;
        }

        private void RefreshBlock()
        {
            var reason = _session.BlockReason() ?? NameProblem(_session.FirstName) ?? NameProblem(_session.ClanName);
            CanBegin = reason == null;
            HasBlock = reason != null;
            BlockText = reason ?? string.Empty;
        }

        /// <summary>The game's own check on a typed name (bad words, odd characters), or null when it's fine.</summary>
        private static string? NameProblem(string name)
        {
            try
            {
                var check = CampaignUIHelper.IsStringApplicableForHeroName(name);
                return check.Item1 ? null : check.Item2;
            }
            catch (Exception ex)
            {
                CreatorLog.Error("The name check failed", ex);
                return null;
            }
        }

        /// <summary>The number now, in green with what's planned added.</summary>
        private static string Planned(int now, int added) =>
            added > 0 ? CreatorText.Good(Number(now + added)) : CreatorText.Gold(Number(now));

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                CreatorLog.Error($"The screen failed to {what}", ex);
            }
        }
    }
}
