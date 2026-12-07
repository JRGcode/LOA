using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Services.Content;
using LOA.Systems.Contracts;
using LOA.UI.Camp;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;

namespace LOA.UI.Contracts
{
    /// <summary>One offer on the board, with what it pays now.</summary>
    public sealed class ContractBoardEntry
    {
        public ContractBoardEntry(ContractOffer offer, ContractQuote quote)
        {
            Offer = offer;
            Quote = quote;
        }

        public ContractOffer Offer { get; }

        public ContractQuote Quote { get; }
    }

    /// <summary>
    /// The contract board window (the notes batch after C25), laid out after CK3's contract window: the offers on the
    /// left; on the right the chosen one's giver, tier stars, title, description and type line, then tabs of Potential
    /// Rewards (Exceptional Success and Success) and Potential Failures, and Take Contract.
    /// </summary>
    public sealed class ContractBoardVM : LoaViewModel
    {
        private readonly IReadOnlyList<ContractBoardEntry> _entries;
        private readonly Action<string> _take;
        private readonly Action _close;
        private ContractBoardEntry? _selected;
        private bool _isRewardsTab = true;
        private CharacterImageIdentifierVM? _giverImage;
        private string _giverNameText = string.Empty;
        private string _giverLineText = string.Empty;
        private string _titleText = string.Empty;
        private string _contractIconArt = string.Empty;
        private string _contractIconSprite = string.Empty;
        private readonly bool _canTakeAny;
        private readonly string? _blockedText;
        private string _descriptionText = string.Empty;
        private string _typeText = string.Empty;
        private string _exceptionalWhenText = string.Empty;
        private string _exceptionalText = string.Empty;
        private string _exceptionalGoldText = string.Empty;
        private string _exceptionalPrestigeText = string.Empty;
        private string _successGoldText = string.Empty;
        private string _successPrestigeText = string.Empty;
        private string _successWhenText = string.Empty;
        private string _successText = string.Empty;
        private string _failureWhenText = string.Empty;
        private string _failureText = string.Empty;
        private string _dangerText = string.Empty;
        private MBBindingList<ContractStarVM> _stars = new MBBindingList<ContractStarVM>();

        internal ContractBoardVM(string townName, IReadOnlyList<ContractBoardEntry> entries, bool canTake, string? blockedText, Action<string> take, Action close)
        {
            _entries = entries;
            _take = take;
            _close = close;
            HeaderText = new TextObject("{=loa_contract_window_title}Contract board of {TOWN}").SetTextVariable("TOWN", townName).ToString();
            _canTakeAny = canTake;
            _blockedText = blockedText;
            Offers = new MBBindingList<ContractOfferVM>();
            foreach (var entry in entries)
            {
                Offers.Add(new ContractOfferVM(this, entry));
            }

            Select(entries.FirstOrDefault()?.Offer.Id);
        }

        [DataSourceProperty] public string HeaderText { get; }
        [DataSourceProperty] public string OffersHeaderText => new TextObject("{=loa_contract_window_offers}Available contracts").ToString();
        [DataSourceProperty] public MBBindingList<ContractOfferVM> Offers { get; }
        [DataSourceProperty] public bool HasSelection => _selected != null;
        [DataSourceProperty] public string RewardsTabText => new TextObject("{=loa_contract_window_tab_rewards}Potential Rewards").ToString();
        [DataSourceProperty] public string FailuresTabText => new TextObject("{=loa_contract_window_tab_failures}Potential Failures").ToString();
        [DataSourceProperty] public string ExceptionalHeaderText => new TextObject("{=loa_contract_window_exceptional}Exceptional Success").ToString();
        [DataSourceProperty] public string SuccessHeaderText => new TextObject("{=loa_contract_window_success}Success").ToString();
        [DataSourceProperty] public string FailureHeaderText => new TextObject("{=loa_contract_window_failure}Failure").ToString();
        [DataSourceProperty] public string DangerHeaderText => new TextObject("{=loa_contract_window_danger}Dangers").ToString();
        [DataSourceProperty] public string TakeText => new TextObject("{=loa_contract_window_take}Take Contract").ToString();
        [DataSourceProperty] public bool CanTake => _canTakeAny && _selected?.Quote.NeedsBoat != true;
        [DataSourceProperty] public HintViewModel TakeHint => Hint(_blockedText ?? (_selected?.Quote.NeedsBoat == true
            ? ContractTexts.BoatRequired.ToString() : new TextObject("{=loa_contract_window_take_tip}Take this contract. It goes into your quest log.").ToString()));
        [DataSourceProperty] public string PrestigeIconArt => CampArt.PrestigeIcon;
        [DataSourceProperty] public HintViewModel PrestigeHint => Hint(new TextObject("{=loa_contract_window_prestige}Prestige").ToString());
        [DataSourceProperty] public HintViewModel GoldHint => Hint(new TextObject("{=loa_contract_window_gold}Gold").ToString());
        [DataSourceProperty] public HintViewModel CloseHint => Hint(new TextObject("{=loa_contract_window_close}Close").ToString());

        [DataSourceProperty] public bool IsRewardsTab { get => _isRewardsTab; set { Set(ref _isRewardsTab, value, nameof(IsRewardsTab)); OnPropertyChanged(nameof(IsFailuresTab)); } }
        [DataSourceProperty] public bool IsFailuresTab => !_isRewardsTab;
        [DataSourceProperty] public CharacterImageIdentifierVM? GiverImage { get => _giverImage; set { if (value != _giverImage) { _giverImage = value; OnPropertyChangedWithValue(value, nameof(GiverImage)); OnPropertyChanged(nameof(HasGiverImage)); } } }
        [DataSourceProperty] public bool HasGiverImage => _giverImage != null;
        [DataSourceProperty] public string GiverNameText { get => _giverNameText; set => Set(ref _giverNameText, value, nameof(GiverNameText)); }
        [DataSourceProperty] public string GiverLineText { get => _giverLineText; set => Set(ref _giverLineText, value, nameof(GiverLineText)); }
        [DataSourceProperty] public string TitleText { get => _titleText; set => Set(ref _titleText, value, nameof(TitleText)); }
        [DataSourceProperty] public string ContractIconArt => _contractIconArt;
        [DataSourceProperty] public string ContractIconSprite => _contractIconSprite;
        [DataSourceProperty] public bool HasContractIconArt => _contractIconArt.Length > 0;
        [DataSourceProperty] public string DescriptionText { get => _descriptionText; set => Set(ref _descriptionText, value, nameof(DescriptionText)); }
        [DataSourceProperty] public string TypeText { get => _typeText; set => Set(ref _typeText, value, nameof(TypeText)); }
        [DataSourceProperty] public string ExceptionalWhenText { get => _exceptionalWhenText; set => Set(ref _exceptionalWhenText, value, nameof(ExceptionalWhenText)); }
        [DataSourceProperty] public string ExceptionalText { get => _exceptionalText; set => Set(ref _exceptionalText, value, nameof(ExceptionalText)); }
        [DataSourceProperty] public string ExceptionalGoldText { get => _exceptionalGoldText; set => Set(ref _exceptionalGoldText, value, nameof(ExceptionalGoldText)); }
        [DataSourceProperty] public string ExceptionalPrestigeText { get => _exceptionalPrestigeText; set => Set(ref _exceptionalPrestigeText, value, nameof(ExceptionalPrestigeText)); }
        [DataSourceProperty] public string SuccessGoldText { get => _successGoldText; set => Set(ref _successGoldText, value, nameof(SuccessGoldText)); }
        [DataSourceProperty] public string SuccessPrestigeText { get => _successPrestigeText; set => Set(ref _successPrestigeText, value, nameof(SuccessPrestigeText)); }
        [DataSourceProperty] public string SuccessWhenText { get => _successWhenText; set => Set(ref _successWhenText, value, nameof(SuccessWhenText)); }
        [DataSourceProperty] public string SuccessText { get => _successText; set => Set(ref _successText, value, nameof(SuccessText)); }
        [DataSourceProperty] public string FailureWhenText { get => _failureWhenText; set => Set(ref _failureWhenText, value, nameof(FailureWhenText)); }
        [DataSourceProperty] public string FailureText { get => _failureText; set => Set(ref _failureText, value, nameof(FailureText)); }
        [DataSourceProperty] public string DangerText { get => _dangerText; set => Set(ref _dangerText, value, nameof(DangerText)); }
        [DataSourceProperty] public MBBindingList<ContractStarVM> Stars { get => _stars; set { if (value != _stars) { _stars = value; OnPropertyChangedWithValue(value, nameof(Stars)); } } }

        public void ExecuteShowRewards() => IsRewardsTab = true;

        public void ExecuteShowFailures() => IsRewardsTab = false;

        public void ExecuteClose() => _close();

        public void ExecuteTake()
        {
            if (_selected == null || !CanTake)
            {
                return;
            }

            // The view records the choice and takes it once the window has gone.
            _take(_selected.Offer.Id);
            _close();
        }

        internal void Select(string? offerId)
        {
            _selected = _entries.FirstOrDefault(e => e.Offer.Id == offerId);
            foreach (var offer in Offers)
            {
                offer.IsSelected = offer.Id == offerId;
            }

            OnPropertyChanged(nameof(HasSelection));
            OnPropertyChanged(nameof(CanTake));
            OnPropertyChanged(nameof(TakeHint));
            if (_selected == null)
            {
                return;
            }

            var entry = _selected;
            var row = Offers.First(offer => offer.Id == entry.Offer.Id);
            Set(ref _contractIconArt, row.ContractIconArt, nameof(ContractIconArt));
            Set(ref _contractIconSprite, row.ContractIconSprite, nameof(ContractIconSprite));
            OnPropertyChanged(nameof(HasContractIconArt));
            var code = CampaignPartyHeroes.CodeOf(entry.Offer.GiverId);
            GiverImage = code == null ? null : new CharacterImageIdentifierVM(code);
            GiverNameText = ContractTexts.HeroName(entry.Offer.GiverId).ToString();
            GiverLineText = ContractTexts.BoardGiverLine(entry.Offer);
            TitleText = ContractTexts.Title(entry.Quote.Template, entry.Offer).ToString();
            DescriptionText = ContractTexts.BoardDescription(entry.Offer, entry.Quote);
            TypeText = ContractTexts.BoardTypeLine(entry.Quote);
            ExceptionalWhenText = ContractTexts.BoardExceptionalWhen(entry.Quote);
            ExceptionalGoldText = ContractTexts.BoardGold(entry.Quote, exceptional: true);
            ExceptionalPrestigeText = ContractTexts.BoardPrestige(entry.Quote, exceptional: true);
            ExceptionalText = ContractTexts.BoardRewards(entry.Offer, entry.Quote, exceptional: true);
            SuccessWhenText = ContractTexts.BoardSuccessWhen(entry.Quote);
            SuccessGoldText = ContractTexts.BoardGold(entry.Quote, exceptional: false);
            SuccessPrestigeText = ContractTexts.BoardPrestige(entry.Quote, exceptional: false);
            SuccessText = ContractTexts.BoardRewards(entry.Offer, entry.Quote, exceptional: false);
            if (entry.Quote.Tier.ArtifactChance > 0f)
            {
                var artifact = ContractTexts.TierArtifact(entry.Quote).ToString();
                SuccessText += "\n" + artifact;
                ExceptionalText += "\n" + artifact;
            }
            FailureWhenText = ContractTexts.BoardFailureWhen(entry.Quote);
            FailureText = ContractTexts.BoardFailures(entry.Offer, entry.Quote);
            DangerText = ContractTexts.BoardDangers(entry.Offer, entry.Quote);
            Stars = ContractStarVM.Row(entry.Offer.Tier, 26);
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            GiverImage?.OnFinalize();
            foreach (var offer in Offers)
            {
                offer.OnFinalize();
            }
        }
    }

    /// <summary>One offer in the board's list: the giver's portrait and name, the title and the tier stars.</summary>
    public sealed class ContractOfferVM : LoaViewModel
    {
        private readonly ContractBoardVM _board;
        private bool _isSelected;

        internal ContractOfferVM(ContractBoardVM board, ContractBoardEntry entry)
        {
            _board = board;
            Id = entry.Offer.Id;
            var code = CampaignPartyHeroes.CodeOf(entry.Offer.GiverId);
            Image = code == null ? null : new CharacterImageIdentifierVM(code);
            TitleText = ContractTexts.Title(entry.Quote.Template, entry.Offer).ToString();
            GiverNameText = ContractTexts.HeroName(entry.Offer.GiverId).ToString();
            TypeText = ContractTexts.TypeName(entry.Quote.Template).ToString();
            IsCriminal = entry.Quote.AddsCrime;
            var template = entry.Quote.Template;
            ContractIconArt = LoaArtCache.Exists(template.MapArt) ? template.MapArt : string.Empty;
            ContractIconSprite = template.MapIcon;
            Stars = ContractStarVM.Row(entry.Offer.Tier, 18);
        }

        public string Id { get; }

        [DataSourceProperty] public CharacterImageIdentifierVM? Image { get; }
        [DataSourceProperty] public bool HasImage => Image != null;
        [DataSourceProperty] public string TitleText { get; }
        [DataSourceProperty] public string GiverNameText { get; }
        [DataSourceProperty] public string TypeText { get; }
        [DataSourceProperty] public bool IsCriminal { get; }
        [DataSourceProperty] public string CriminalText => ContractTexts.CriminalLabel.ToString();
        [DataSourceProperty] public string ContractIconArt { get; }
        [DataSourceProperty] public string ContractIconSprite { get; }
        [DataSourceProperty] public bool HasContractIconArt => ContractIconArt.Length > 0;
        [DataSourceProperty] public MBBindingList<ContractStarVM> Stars { get; }
        [DataSourceProperty] public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value, nameof(IsSelected)); }

        public void ExecuteSelect() => _board.Select(Id);

        public override void OnFinalize()
        {
            base.OnFinalize();
            Image?.OnFinalize();
        }
    }

    /// <summary>One tier star: lit up to the contract's tier, dim after it, out of the most a contract can have.</summary>
    public sealed class ContractStarVM : LoaViewModel
    {
        public const string StarOn = "LOA/LoaArt/ui/star_on";
        public const string StarOff = "LOA/LoaArt/ui/star_off";

        private ContractStarVM(bool on, int size)
        {
            Art = on ? StarOn : StarOff;
            Size = size;
        }

        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public int Size { get; }

        /// <summary>A row of <see cref="ContractTemplate.MaxTierLevel"/> stars, the first <paramref name="tier"/> lit.</summary>
        internal static MBBindingList<ContractStarVM> Row(int tier, int size)
        {
            var row = new MBBindingList<ContractStarVM>();
            for (var i = 1; i <= ContractTemplate.MaxTierLevel; i++)
            {
                row.Add(new ContractStarVM(i <= tier, size));
            }

            return row;
        }
    }
}
