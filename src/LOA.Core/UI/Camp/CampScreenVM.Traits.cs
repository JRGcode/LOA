using System;
using System.Linq;
using LOA.Services;
using LOA.Systems.Camp;
using LOA.Systems.Traits;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.UI.Camp
{
    public sealed partial class CampScreenVM
    {
        private const int TraitsTab = 8;
        private MBBindingList<CampTraitVM> _leveledTraits = new MBBindingList<CampTraitVM>();
        private bool _traitProgressionOn;
        private CampTraitVM? _traitDetail;

        [DataSourceProperty] public bool IsTraitsTab => _tab == TraitsTab;
        [DataSourceProperty] public string TraitsHeaderText => new TextObject("{=loa_camp_traits_tab}Traits").ToString();
        [DataSourceProperty] public HintViewModel TraitsTabHint => Hint(TraitsHeaderText);
        [DataSourceProperty] public string TraitsTabArt => CampArt.TabTraits;
        [DataSourceProperty] public string TraitsOffText => new TextObject("{=loa_camp_traits_off}Trait XP and bonuses are paused in Mod Options. Your progress is saved.").ToString();
        [DataSourceProperty] public string NoTraitsText => new TextObject("{=loa_camp_traits_none}No leveled traits are loaded.").ToString();
        [DataSourceProperty] public bool TraitProgressionOn { get => _traitProgressionOn; set => Set(ref _traitProgressionOn, value, nameof(TraitProgressionOn)); }
        [DataSourceProperty] public bool HasLeveledTraits => LeveledTraits.Count > 0;
        [DataSourceProperty] public MBBindingList<CampTraitVM> LeveledTraits { get => _leveledTraits; set => Set(ref _leveledTraits, value, nameof(LeveledTraits)); }
        [DataSourceProperty] public CampTraitVM? TraitDetail { get => _traitDetail; set => Set(ref _traitDetail, value, nameof(TraitDetail)); }
        [DataSourceProperty] public bool HasTraitDetail => TraitDetail != null;

        public void ExecuteShowTraits() => ShowTab(TraitsTab);

        private void RefreshTraits()
        {
            var service = LoaServices.LeveledTraitsOrNull;
            var rows = new MBBindingList<CampTraitVM>();
            if (service != null)
            {
                // The traits the hero owns come first, then a '?' row for each one not yet found.
                foreach (var progress in service.Owned)
                {
                    var deed = progress.Template.MasteryDeed;
                    var mastery = deed == null ? 0 : service.DeedCount(progress.Template.Id, deed);
                    rows.Add(new CampTraitVM(this, progress, service.BonusesApply(progress.Template), mastery));
                }

                foreach (var template in service.Templates.Where(t => !service.Owns(t.Id)))
                {
                    rows.Add(new CampTraitVM(this, template.Id));
                }
            }

            TraitProgressionOn = service?.Enabled == true;
            LeveledTraits = rows;
            SelectTrait(rows.FirstOrDefault(row => row.Id == TraitDetail?.Id && !row.IsUndiscovered));
            OnPropertyChanged(nameof(HasLeveledTraits));
        }

        internal void SelectTrait(CampTraitVM? row)
        {
            if (ReferenceEquals(TraitDetail, row) || row?.IsUndiscovered == true)
            {
                return;
            }

            if (TraitDetail != null)
            {
                TraitDetail.IsSelected = false;
            }

            TraitDetail = row;
            if (row != null)
            {
                row.IsSelected = true;
            }

            OnPropertyChanged(nameof(HasTraitDetail));
        }
    }

    public sealed class CampTraitVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private bool _isSelected;

        internal CampTraitVM(CampScreenVM screen, LeveledTraitProgress progress, bool active, int mastery)
        {
            _screen = screen;
            var template = progress.Template;
            Id = template.Id;
            NameText = new TextObject(template.Name).ToString();
            DescriptionText = new TextObject(template.Text).ToString();
            Art = template.Art != null && LoaArtCache.Exists(template.Art) ? template.Art
                : template.FallbackArt != null && LoaArtCache.Exists(template.FallbackArt) ? template.FallbackArt : CampArt.DefaultDecision;
            RankText = progress.Level == 0 ? new TextObject("{=loa_camp_trait_locked}Locked").ToString()
                : new TextObject("{=loa_camp_trait_rank}Rank {RANK}").SetTextVariable("RANK", progress.Level).ToString();
            RankHint = Hint(RankText);
            Stars = new MBBindingList<CampTraitStarVM>();
            var starWidth = Math.Min(18f, 170f / template.Levels.Count);
            for (var level = 1; level <= template.Levels.Count; level++)
            {
                Stars.Add(new CampTraitStarVM(starWidth, level <= progress.Level));
            }

            var next = progress.Next;
            ProgressText = next == null ? new TextObject("{=loa_camp_trait_max}Maximum rank").ToString()
                : new TextObject("{=loa_camp_trait_xp_progress}{XP} / {TARGET} XP")
                    .SetTextVariable("XP", progress.Xp).SetTextVariable("TARGET", next.Xp).ToString();
            ProgressWidth = next == null ? 520f : (float)Math.Round(520d * progress.Xp / next.Xp);
            HasProgress = ProgressWidth > 0;
            var current = progress.Current;
            CurrentText = current == null ? new TextObject("{=loa_camp_trait_no_bonus}No active bonuses").ToString()
                : active ? CampTexts.BulletedEffects(current.Modifiers)
                : new TextObject("{=loa_camp_trait_paused}Paused: {BONUSES}").SetTextVariable("BONUSES", "\n" + CampTexts.BulletedEffects(current.Modifiers)).ToString();
            HasNextRank = next != null;
            NextText = next == null ? string.Empty : new TextObject("{=loa_camp_trait_next}Next rank: {BONUSES}")
                .SetTextVariable("BONUSES", "\n" + CampTexts.BulletedEffects(next.Modifiers)).ToString();
            if (next != null && template.MasteryHint != null && mastery < template.MasteryCount)
            {
                var requirement = new TextObject("{=loa_camp_trait_mastery}Mastery ({DONE}/{NEEDED}): {DEED}")
                    .SetTextVariable("DONE", mastery)
                    .SetTextVariable("NEEDED", template.MasteryCount)
                    .SetTextVariable("DEED", new TextObject(template.MasteryHint));
                NextText += "\n" + requirement.ToString();
            }
            HasContractProgress = next != null && (template.CriminalContracts || template.ContractTypes.Count > 0);
            ContractText = new TextObject("{=loa_camp_trait_contract_progress}{COUNT} / {TOTAL} qualifying contracts for +{XP} XP")
                .SetTextVariable("COUNT", progress.Contracts).SetTextVariable("TOTAL", template.ContractsPerAward)
                .SetTextVariable("XP", template.ContractXp).ToString();
        }

        /// <summary>A trait the hero hasn't found: a '?' row with no detail, so mysteries stay secret.</summary>
        internal CampTraitVM(CampScreenVM screen, string id)
        {
            _screen = screen;
            Id = id;
            IsUndiscovered = true;
            NameText = new TextObject("{=loa_camp_trait_undiscovered}Undiscovered").ToString();
            DescriptionText = Art = RankText = ProgressText = CurrentText = NextText = ContractText = string.Empty;
            RankHint = Hint(new TextObject("{=loa_camp_trait_undiscovered_hint}A trait you haven't found yet. Choices in dilemmas and decisions, deeds on campaign, or a pick in the LOA Character Creator can reveal it.").ToString());
            Stars = new MBBindingList<CampTraitStarVM>();
        }

        internal string Id { get; }
        [DataSourceProperty] public bool IsUndiscovered { get; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value, nameof(IsSelected)); }
        [DataSourceProperty] public MBBindingList<CampTraitStarVM> Stars { get; }
        [DataSourceProperty] public HintViewModel RankHint { get; }
        [DataSourceProperty] public string DescriptionText { get; }
        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string RankText { get; }
        [DataSourceProperty] public string ProgressText { get; }
        [DataSourceProperty] public float ProgressWidth { get; }
        [DataSourceProperty] public bool HasProgress { get; }
        [DataSourceProperty] public string CurrentText { get; }
        [DataSourceProperty] public bool HasNextRank { get; }
        [DataSourceProperty] public string NextText { get; }
        [DataSourceProperty] public bool HasContractProgress { get; }
        [DataSourceProperty] public string ContractText { get; }

        public void ExecuteSelect() => _screen.SelectTrait(this);
        public void ExecuteClose() => _screen.SelectTrait(null);
    }

    public sealed class CampTraitStarVM : LoaViewModel
    {
        internal CampTraitStarVM(float width, bool earned)
        {
            Width = width;
            Sprite = earned ? "Encyclopedia\\star_without_glow" : "Encyclopedia\\star_outline";
        }

        [DataSourceProperty] public float Width { get; }
        [DataSourceProperty] public string Sprite { get; }
    }
}
