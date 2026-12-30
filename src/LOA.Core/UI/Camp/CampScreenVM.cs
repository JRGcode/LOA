using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Integration;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Bands;
using LOA.Systems.Camp;
using LOA.Systems.Provisions;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.UI.Camp
{
    /// <summary>A view model base with one setter that raises the change, so the rows below stay short.</summary>
    public abstract class LoaViewModel : ViewModel
    {
        protected void Set<T>(ref T field, T value, string name)
        {
            if (!EqualityComparer<T>.Default.Equals(field, value))
            {
                field = value;
                OnPropertyChanged(name);
            }
        }

        /// <summary>A hint from text already built at run time (not a localization id).</summary>
        protected static HintViewModel Hint(string text) => new HintViewModel(new TextObject("{=!}" + text));
    }

    /// <summary>The art the screen draws, as paths for <see cref="LoaArtWidget"/>.</summary>
    internal static class CampArt
    {
        public const string DefaultBuilding = "LOA/LoaArt/camp/default";
        public const string Backdrop = "LOA/LoaArt/camp/backdrop";
        public const string SlotEmpty = "LOA/LoaArt/ui/slot_empty";
        public const string SlotLocked = "LOA/LoaArt/ui/slot_locked";
        public const string TierOn = "LOA/LoaArt/ui/tier_on";
        public const string TierOff = "LOA/LoaArt/ui/tier_off";
        public const string TierNext = "LOA/LoaArt/ui/tier_next";
        public const string LabelIcon = "LOA/LoaArt/ui/label_icon";
        public const string PrestigeIcon = "LOA/LoaArt/ui/prestige";
        public const string ProvisionsIcon = "LOA/LoaArt/ui/provisions";
        public const string Plate = "LOA/LoaArt/ui/plate";
        public const string TabCamp = "LOA/LoaArt/ui/tab_camp";
        public const string TabBands = "LOA/LoaArt/ui/tab_bands";
        public const string TabPurpose = "LOA/LoaArt/ui/tab_purpose";
        public const string DefaultPurpose = "LOA/LoaArt/purpose/default";
        public const string TabOfficers = "LOA/LoaArt/ui/tab_officers";
        public const string DefaultAttachment = "LOA/LoaArt/attachment/default";
        public const string DefaultOfficer = "LOA/LoaArt/officer/default";
        public const string TabArtifacts = "LOA/LoaArt/ui/tab_artifacts";
        public const string DefaultArtifact = LOA.Systems.Artifacts.ArtifactService.DefaultArt;
        public const string TabDecisions = "LOA/LoaArt/ui/tab_decisions";
        public const string TabStories = "LOA/LoaArt/ui/tab_stories";
        public const string TabIntrigue = "LOA/LoaArt/ui/tab_intrigue";
        public const string TabTraits = "LOA/LoaArt/ui/tab_traits";
        public const string DefaultDecision = "LOA/LoaArt/decision/default";

        /// <summary>
        /// An artifact's art: the first of <see cref="LOA.Systems.Artifacts.ArtifactService.ArtOf"/> whose file
        /// exists, else the default.
        /// </summary>
        public static string Of(LOA.Systems.Artifacts.ArtifactInstance artifact, LOA.Systems.Artifacts.ArtifactService service)
        {
            foreach (var art in service.ArtOf(artifact))
            {
                if (LoaArtCache.Exists(art))
                {
                    return art;
                }
            }

            return DefaultArtifact;
        }

        /// <summary>The rarity ring to draw over <paramref name="art"/>, or empty for none.</summary>
        public static string RingOf(LOA.Systems.Artifacts.ArtifactInstance artifact, LOA.Systems.Artifacts.ArtifactService service, string art) =>
            service.RingOf(artifact, art) is string ring && LoaArtCache.Exists(ring) ? ring : string.Empty;

        /// <summary>A decision's art, else its icon, else the default, whichever file exists first.</summary>
        public static string Of(LOA.Services.Content.DecisionTemplate decision)
        {
            foreach (var art in new[] { decision.Art, decision.Icon })
            {
                if (art != null && LoaArtCache.Exists(art))
                {
                    return art;
                }
            }

            return DefaultDecision;
        }

        /// <summary>An attachment's icon, or the default icon when it names none or its file is missing.</summary>
        public static string Of(CampAttachmentTemplate attachment) =>
            attachment.Art != null && LoaArtCache.Exists(attachment.Art) ? attachment.Art : DefaultAttachment;

        /// <summary>An officer post's icon, or the default icon when it names none or its file is missing.</summary>
        public static string Of(CampOfficerTemplate post) =>
            post.Art != null && LoaArtCache.Exists(post.Art) ? post.Art : DefaultOfficer;

        /// <summary>A purpose's icon, or the default icon when it names none or its file is missing.</summary>
        public static string Of(CampPurposeTemplate purpose) =>
            purpose.Art != null && LoaArtCache.Exists(purpose.Art) ? purpose.Art : DefaultPurpose;

        /// <summary>A building's art, or the default art when its file is missing.</summary>
        public static string Of(CampUpgradeTemplate upgrade, CampService camp)
        {
            var art = CampScene.ArtOf(upgrade, camp, DefaultBuilding)!;
            if (LoaArtCache.Exists(art))
            {
                return art;
            }

            var building = camp.State.Build?.UpgradeId == upgrade.Id && !camp.State.Build.IsAttachment;
            return building ? DefaultBuilding + "_building" : DefaultBuilding;
        }
    }

    /// <summary>
    /// U01: the camp screen, bound by LoaCampScreen.xml, laid out after CK3's holding screen. Three side tabs:
    /// Camp (a scene of the camp, with the central tent and the building slots around it; clicking one opens its
    /// detail panel), Bands (the company, refills, disbanding and recruits) and Purpose. Every button calls the
    /// same action the camp menu uses (CampMenu, CampUpgradeMenu), so the screen and the menu can't drift apart.
    /// The screen opens wherever the map shows; when the camp can't act (a battle, a town menu), the buttons are
    /// greyed out and their hints say why. After each action the whole screen is rebuilt from the services.
    /// </summary>
    public sealed partial class CampScreenVM : LoaViewModel
    {
        private const int CampTab = 0;
        private const int BandsTab = 1;
        private const int PurposeTab = 2;
        private const int OfficersTab = 3;

        private readonly Action _close;
        private readonly Func<string?> _blocked;
        private int _tab;
        private string? _selectedId;
        private int _selectedSlot = -1;
        private string? _selectedAttachment;
        private string? _selectedPost;
        private string _officersText = string.Empty;
        private MBBindingList<CampPostVM> _posts = new MBBindingList<CampPostVM>();
        private MBBindingList<CampPostVM> _closedPosts = new MBBindingList<CampPostVM>();
        private string _openPostsHeader = string.Empty;
        private string _closedPostsHeader = string.Empty;
        private bool _hasOpenPosts;
        private bool _hasClosedPosts;

        // Batch 5: the officer list's two sections fold away. Available posts start shown, unavailable ones folded.
        private bool _showOpenPosts = true;
        private bool _showClosedPosts;
        private CampPostDetailVM? _postDetail;
        private bool _hasPostDetail;

        // The level whose bonuses the detail panel shows; 0 means the level built now (level 1 when none is).
        private int _viewedTier;

        // U01: the attachment picker beside the detail panel is open for the selected building.
        private bool _pickerOpen;
        private bool _isPickerOpen;
        private string _pickerTitleText = string.Empty;
        private string _pickerSubtitleText = string.Empty;
        private MBBindingList<CampAttachmentOptionVM> _pickerOptions = new MBBindingList<CampAttachmentOptionVM>();
        private bool _hasCamp;
        private string _titleText = string.Empty;
        private string _goldText = string.Empty;
        private string _prestigeText = string.Empty;
        private string _slotsText = string.Empty;
        private HintViewModel _slotsHint = new HintViewModel();
        private string _blockedText = string.Empty;
        private bool _isBlocked;
        private string _noCampText = string.Empty;
        private CampBuildingVM? _central;
        private MBBindingList<CampSlotVM> _slots = new MBBindingList<CampSlotVM>();
        private CampDetailVM? _detail;
        private bool _hasDetail;
        private bool _canRename;
        private HintViewModel _renameHint = new HintViewModel();
        private string _yourBandsText = string.Empty;
        private HintViewModel _bandsHint = new HintViewModel();
        private bool _showProvisions;
        private string _headerProvisionsText = string.Empty;
        private string _provisionsText = string.Empty;
        private HintViewModel _provisionsHint = new HintViewModel();
        private bool _hasBands;
        private bool _canRefillAll;
        private string _refillAllText = string.Empty;
        private HintViewModel _refillAllHint = new HintViewModel();
        private MBBindingList<CampBandVM> _bands = new MBBindingList<CampBandVM>();
        private MBBindingList<CampRecruitVM> _recruits = new MBBindingList<CampRecruitVM>();
        private string _purposeText = string.Empty;
        private MBBindingList<CampPurposeVM> _purposes = new MBBindingList<CampPurposeVM>();
        private CampPurposeVM? _purposeDetail;

        /// <param name="close">Closes the screen.</param>
        /// <param name="blocked">Why the camp can't act now, or null if it can.</param>
        /// <param name="personalBlocked">Why artifacts and paths can't be changed now (C14), or null; the camp's rule if left out.</param>
        public CampScreenVM(Action close, Func<string?> blocked, Func<string?>? personalBlocked = null)
        {
            _close = close;
            _blocked = blocked;
            _personalBlocked = personalBlocked ?? blocked;
            Refresh();
        }

        // ---- Fixed labels and art ----

        [DataSourceProperty] public string CampTabText => new TextObject("{=loa_camp_screen_tab_camp}Camp").ToString();
        [DataSourceProperty] public string BandsTabText => new TextObject("{=loa_camp_screen_tab_bands}Bands").ToString();
        [DataSourceProperty] public string PurposeTabText => new TextObject("{=loa_camp_screen_tab_purpose}Purpose").ToString();
        [DataSourceProperty] public HintViewModel CampTabHint => Hint(CampTabText);
        [DataSourceProperty] public HintViewModel BandsTabHint => Hint(BandsTabText);
        [DataSourceProperty] public HintViewModel PurposeTabHint => Hint(PurposeTabText);
        [DataSourceProperty] public string OfficersTabText => new TextObject("{=loa_camp_screen_tab_officers}Officers").ToString();
        [DataSourceProperty] public HintViewModel OfficersTabHint => Hint(OfficersTabText);
        [DataSourceProperty] public string OfficersHeaderText => new TextObject("{=loa_camp_screen_officers_header}Camp officers").ToString();
        [DataSourceProperty] public string PickPostText => new TextObject("{=loa_camp_screen_officers_pick}Choose a post to see who could hold it.").ToString();
        [DataSourceProperty] public HintViewModel CloseHint => Hint(new TextObject("{=loa_camp_screen_close}Close").ToString());
        [DataSourceProperty] public string RecruitHeaderText => new TextObject("{=loa_camp_screen_recruit_header}Bands to recruit").ToString();
        [DataSourceProperty] public string NoBandsText => new TextObject("{=loa_camp_disband_none}You have no bands.").ToString();
        [DataSourceProperty] public string PurposeHeaderText => new TextObject("{=loa_camp_purpose_title}Your company's purpose").ToString();
        [DataSourceProperty] public string BackdropArt => CampArt.Backdrop;
        [DataSourceProperty] public string PlateArt => CampArt.Plate;
        [DataSourceProperty] public string CampTabArt => CampArt.TabCamp;
        [DataSourceProperty] public string BandsTabArt => CampArt.TabBands;
        [DataSourceProperty] public string PurposeTabArt => CampArt.TabPurpose;
        [DataSourceProperty] public string OfficersTabArt => CampArt.TabOfficers;

        // ---- Tabs ----

        [DataSourceProperty] public bool IsCampTab => _tab == CampTab;
        [DataSourceProperty] public bool IsBandsTab => _tab == BandsTab;
        [DataSourceProperty] public bool IsPurposeTab => _tab == PurposeTab;
        [DataSourceProperty] public bool IsOfficersTab => _tab == OfficersTab;

        /// <summary>The Camp and Purpose tabs work only while camp upgrades apply (the Camp switch on, an adventurer).</summary>
        [DataSourceProperty] public bool HasCamp { get => _hasCamp; set => Set(ref _hasCamp, value, nameof(HasCamp)); }

        [DataSourceProperty] public string NoCampText { get => _noCampText; set => Set(ref _noCampText, value, nameof(NoCampText)); }

        public void ExecuteShowCamp() => ShowTab(CampTab);

        public void ExecuteShowBands() => ShowTab(BandsTab);

        public void ExecuteShowPurpose() => ShowTab(PurposeTab);

        public void ExecuteShowOfficers() => ShowTab(OfficersTab);

        public void ExecuteClose() => _close();

        internal string? MessengerBlock(CampOfficerTemplate post, CampService camp) => _personalBlocked()
            ?? (camp.CanSendMessages(post) ? null : new TextObject("{=loa_messenger_appoint}Appoint an available messenger first.").ToString());

        internal void SendMessage(string postId)
        {
            try
            {
                var camp = LoaServices.Camp;
                var post = camp.FindOfficer(postId);
                if (post == null || MessengerBlock(post, camp) != null)
                {
                    return;
                }

                var choices = CampaignMessenger.Recipients().Select(recipient => new InquiryElement(recipient.Id,
                    recipient.Settlement.Length == 0 ? recipient.Name : new TextObject("{=loa_messenger_recipient}{NAME} · {SETTLEMENT}")
                        .SetTextVariable("NAME", recipient.Name).SetTextVariable("SETTLEMENT", recipient.Settlement).ToString(), null)).ToList();
                if (choices.Count == 0)
                {
                    CampMenu.Message(new TextObject("{=loa_messenger_no_recipients}No notables are available to contact."));
                    return;
                }

                _close();
                MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                    new TextObject("{=loa_messenger_title}Send a message").ToString(),
                    new TextObject("{=loa_messenger_pick}Choose a notable to speak with. You can search by name or settlement.").ToString(),
                    choices, isExitShown: true, minSelectableOptionCount: 1, maxSelectableOptionCount: 1,
                    affirmativeText: new TextObject("{=loa_messenger_send}Send message").ToString(),
                    negativeText: new TextObject("{=loa_messenger_cancel}Cancel").ToString(),
                    affirmativeAction: selected => StartMessengerConversation(postId, selected.FirstOrDefault()?.Identifier as string),
                    negativeAction: _ => { }, isSeachAvailable: true), pauseGameActiveState: true);
            }
            catch (Exception ex)
            {
                LoaLog.Error("Camp", "Could not open the messenger's recipient list", ex);
            }
        }

        private static void StartMessengerConversation(string postId, string? heroId)
        {
            if (heroId == null)
            {
                return;
            }

            try
            {
                var camp = LoaServices.Camp;
                var post = camp.FindOfficer(postId);
                if (post != null && camp.CanSendMessages(post) && CampaignMessenger.OpenConversation(heroId))
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error("Camp", $"Could not open a messenger conversation for {heroId}", ex);
            }

            CampMenu.Message(new TextObject("{=loa_messenger_unavailable}The messenger couldn't arrange a conversation right now."));
        }

        private void ShowTab(int tab)
        {
            if (_tab == tab)
            {
                return;
            }

            _tab = tab;
            OnPropertyChanged(nameof(IsCampTab));
            OnPropertyChanged(nameof(IsBandsTab));
            OnPropertyChanged(nameof(IsPurposeTab));
            OnPropertyChanged(nameof(IsOfficersTab));
            OnPropertyChanged(nameof(IsArtifactsTab));
            OnPropertyChanged(nameof(IsTraitsTab));
            RaiseStoryTabs();
            RaiseIntrigueTab();
            ClearSelection();
            SelectDecision(null);
            SelectTrait(null);
            SelectPurpose(null);
            _selectedArtifact = null;
            if (tab == OfficersTab || tab == ArtifactsTab || tab == DecisionsTab || tab == StoriesTab || tab == IntrigueTab || tab == TraitsTab)
            {
                Refresh();
            }
            else
            {
                UpdateBanner();
            }
        }

        // ---- Header ----

        [DataSourceProperty] public string TitleText { get => _titleText; set => Set(ref _titleText, value, nameof(TitleText)); }
        [DataSourceProperty] public string GoldText { get => _goldText; set => Set(ref _goldText, value, nameof(GoldText)); }
        [DataSourceProperty] public string PrestigeText { get => _prestigeText; set => Set(ref _prestigeText, value, nameof(PrestigeText)); }
        [DataSourceProperty] public HintViewModel PrestigeHint => Hint(new TextObject("{=loa_camp_screen_prestige_tip}Prestige").ToString() + "\n" + LOA.Systems.Prestige.PrestigeTexts.Hint());
        [DataSourceProperty] public HintViewModel GoldHint => Hint(new TextObject("{=loa_camp_screen_gold_tip}Your purse").ToString());
        [DataSourceProperty] public string PrestigeIconArt => CampArt.PrestigeIcon;
        [DataSourceProperty] public string ProvisionsIconArt => CampArt.ProvisionsIcon;
        [DataSourceProperty] public string HeaderProvisionsText { get => _headerProvisionsText; set => Set(ref _headerProvisionsText, value, nameof(HeaderProvisionsText)); }
        [DataSourceProperty] public string SlotsText { get => _slotsText; set => Set(ref _slotsText, value, nameof(SlotsText)); }
        [DataSourceProperty] public HintViewModel SlotsHint { get => _slotsHint; set => Set(ref _slotsHint, value, nameof(SlotsHint)); }
        [DataSourceProperty] public string RenameText => new TextObject("{=loa_camp_screen_rename}Rename").ToString();
        [DataSourceProperty] public bool CanRename { get => _canRename; set => Set(ref _canRename, value, nameof(CanRename)); }
        [DataSourceProperty] public HintViewModel RenameHint { get => _renameHint; set => Set(ref _renameHint, value, nameof(RenameHint)); }

        /// <summary>
        /// Asks for a new company name. The name becomes the main party's custom name, which the game saves itself
        /// (PartyBase.SetCustomName; refs/1.5.7 PartyBase.cs). The ask is vanilla's text inquiry, as the clan
        /// screen's rename uses (ClanLordItemVM.ExecuteRename).
        /// </summary>
        public void ExecuteRename()
        {
            if (!CanRename)
            {
                return;
            }

            CampMenu.Guard(() =>
            {
                var party = MobileParty.MainParty;
                if (party == null)
                {
                    return;
                }

                var current = party.Party.CustomName?.ToString() ?? string.Empty;
                InformationManager.ShowTextInquiry(new TextInquiryData(
                    new TextObject("{=loa_camp_screen_rename_title}Name your company").ToString(),
                    new TextObject("{=loa_camp_screen_rename_text}The name your company goes by on the map and in its camp.").ToString(),
                    true,
                    true,
                    GameTexts.FindText("str_done").ToString(),
                    GameTexts.FindText("str_cancel").ToString(),
                    OnRenamed,
                    null,
                    false,
                    CheckName,
                    string.Empty,
                    current));
            });
        }

        private static Tuple<bool, string> CheckName(string name)
        {
            var failure = CompanyName.Check(name);
            return Tuple.Create(failure == CompanyNameFailure.None, failure == CompanyNameFailure.None ? string.Empty : CampTexts.CompanyNameFailureText(failure));
        }

        private void OnRenamed(string name)
        {
            CampMenu.Guard(() =>
            {
                var party = MobileParty.MainParty;
                if (party == null || CompanyName.Check(name) != CompanyNameFailure.None)
                {
                    return;
                }

                var clean = CompanyName.Clean(name);
                party.Party.SetCustomName(new TextObject("{=!}" + clean));
                LoaLog.Info("Camp", $"The company is now called \"{clean}\"");
            });

            Refresh();
        }

        /// <summary>True when the camp can't act now; <see cref="BlockedText"/> says why.</summary>
        [DataSourceProperty] public bool IsBlocked { get => _isBlocked; set => Set(ref _isBlocked, value, nameof(IsBlocked)); }

        [DataSourceProperty] public string BlockedText { get => _blockedText; set => Set(ref _blockedText, value, nameof(BlockedText)); }

        // ---- Camp tab: the scene ----

        [DataSourceProperty] public CampBuildingVM? Central { get => _central; set => Set(ref _central, value, nameof(Central)); }
        [DataSourceProperty] public bool HasCentral => Central != null;
        [DataSourceProperty] public MBBindingList<CampSlotVM> Slots { get => _slots; set => Set(ref _slots, value, nameof(Slots)); }

        // ---- Camp tab: the detail panel ----

        [DataSourceProperty] public CampDetailVM? Detail { get => _detail; set => Set(ref _detail, value, nameof(Detail)); }
        [DataSourceProperty] public bool HasDetail { get => _hasDetail; set => Set(ref _hasDetail, value, nameof(HasDetail)); }

        internal void SelectBuilding(string id)
        {
            if (_selectedId != id)
            {
                _viewedTier = 0;
                _selectedAttachment = null;
                _pickerOpen = false;
            }

            _selectedId = id;
            _selectedSlot = -1;
            Refresh();
        }

        internal void ViewTier(int tier)
        {
            _viewedTier = tier;
            _selectedAttachment = null;
            Refresh();
        }

        /// <summary>Shows an attachment in the building's panel; clicking the one on show goes back to the levels.</summary>
        internal void SelectAttachment(string id)
        {
            _selectedAttachment = _selectedAttachment == id ? null : id;
            _pickerOpen = false;
            Refresh();
        }

        /// <summary>U01: an empty or locked attachment place opens the picker beside the panel; a second click shuts it.</summary>
        internal void TogglePicker()
        {
            _pickerOpen = !_pickerOpen;
            _selectedAttachment = null;
            Refresh();
        }

        /// <summary>Builds the attachment picked in the picker, then shuts it and shows that attachment in the panel.</summary>
        internal void BuildFromPicker(string id)
        {
            _pickerOpen = false;
            _selectedAttachment = id;
            Act(() => CampUpgradeMenu.BuildAttachment(id));
        }

        [DataSourceProperty] public bool IsPickerOpen { get => _isPickerOpen; set => Set(ref _isPickerOpen, value, nameof(IsPickerOpen)); }
        [DataSourceProperty] public string PickerTitleText { get => _pickerTitleText; set => Set(ref _pickerTitleText, value, nameof(PickerTitleText)); }
        [DataSourceProperty] public string PickerSubtitleText { get => _pickerSubtitleText; set => Set(ref _pickerSubtitleText, value, nameof(PickerSubtitleText)); }
        [DataSourceProperty] public MBBindingList<CampAttachmentOptionVM> PickerOptions { get => _pickerOptions; set => Set(ref _pickerOptions, value, nameof(PickerOptions)); }
        [DataSourceProperty] public HintViewModel ClosePickerHint => LoaViewModel.Hint(new TextObject("{=loa_camp_screen_close}Close").ToString());

        public void ExecuteClosePicker()
        {
            _pickerOpen = false;
            Refresh();
        }

        internal void SelectPost(string id)
        {
            _selectedPost = id;
            Refresh();
        }

        internal void ClosePost()
        {
            _selectedPost = null;
            PostDetail = null;
            HasPostDetail = false;
            Refresh();
        }

        internal void SelectSlot(int index)
        {
            _selectedId = null;
            _selectedSlot = index;
            _pickerOpen = false;
            Refresh();
        }

        internal void ClearSelection()
        {
            _selectedId = null;
            _selectedSlot = -1;
            _viewedTier = 0;
            _selectedAttachment = null;
            _pickerOpen = false;
            IsPickerOpen = false;
            Detail = null;
            HasDetail = false;
        }

        // ---- Bands tab ----

        /// <summary>"Your bands 2/3"; the hint holds where the capacity comes from and the company factor.</summary>
        [DataSourceProperty] public string YourBandsText { get => _yourBandsText; set => Set(ref _yourBandsText, value, nameof(YourBandsText)); }
        [DataSourceProperty] public HintViewModel BandsHint { get => _bandsHint; set => Set(ref _bandsHint, value, nameof(BandsHint)); }

        /// <summary>The provisions in store, with the food icon, when provisions apply to the player.</summary>
        [DataSourceProperty] public bool ShowProvisions { get => _showProvisions; set => Set(ref _showProvisions, value, nameof(ShowProvisions)); }
        [DataSourceProperty] public string ProvisionsText { get => _provisionsText; set => Set(ref _provisionsText, value, nameof(ProvisionsText)); }
        [DataSourceProperty] public HintViewModel ProvisionsHint { get => _provisionsHint; set => Set(ref _provisionsHint, value, nameof(ProvisionsHint)); }
        [DataSourceProperty] public bool HasBands { get => _hasBands; set => Set(ref _hasBands, value, nameof(HasBands)); }
        [DataSourceProperty] public bool CanRefillAll { get => _canRefillAll; set => Set(ref _canRefillAll, value, nameof(CanRefillAll)); }
        [DataSourceProperty] public string RefillAllText { get => _refillAllText; set => Set(ref _refillAllText, value, nameof(RefillAllText)); }
        [DataSourceProperty] public HintViewModel RefillAllHint { get => _refillAllHint; set => Set(ref _refillAllHint, value, nameof(RefillAllHint)); }
        [DataSourceProperty] public MBBindingList<CampBandVM> Bands { get => _bands; set => Set(ref _bands, value, nameof(Bands)); }
        [DataSourceProperty] public MBBindingList<CampRecruitVM> Recruits { get => _recruits; set => Set(ref _recruits, value, nameof(Recruits)); }

        public void ExecuteRefillAll() => Act(() => CampMenu.RefillAll(RefillPayment.Gold));

        // ---- Purpose tab ----

        [DataSourceProperty] public string PurposeText { get => _purposeText; set => Set(ref _purposeText, value, nameof(PurposeText)); }
        [DataSourceProperty] public MBBindingList<CampPurposeVM> Purposes { get => _purposes; set => Set(ref _purposes, value, nameof(Purposes)); }
        [DataSourceProperty] public CampPurposeVM? PurposeDetail { get => _purposeDetail; set => Set(ref _purposeDetail, value, nameof(PurposeDetail)); }
        [DataSourceProperty] public bool HasPurposeDetail => PurposeDetail != null;

        internal void SelectPurpose(CampPurposeVM? row)
        {
            if (ReferenceEquals(PurposeDetail, row))
            {
                return;
            }

            if (PurposeDetail != null)
            {
                PurposeDetail.IsSelected = false;
            }

            PurposeDetail = row;
            if (row != null)
            {
                row.IsSelected = true;
            }

            OnPropertyChanged(nameof(HasPurposeDetail));
        }

        // ---- Officers tab (U01) ----

        /// <summary>"3 of 5 open posts filled", and a note when officer bonuses are off.</summary>
        [DataSourceProperty] public string OfficersText { get => _officersText; set => Set(ref _officersText, value, nameof(OfficersText)); }
        /// <summary>The posts that can be filled now and whose bonus counts.</summary>
        [DataSourceProperty] public MBBindingList<CampPostVM> Posts { get => _posts; set => Set(ref _posts, value, nameof(Posts)); }

        /// <summary>Batch 5: the posts nothing opens yet, or that the company's purpose closes.</summary>
        [DataSourceProperty] public MBBindingList<CampPostVM> ClosedPosts { get => _closedPosts; set => Set(ref _closedPosts, value, nameof(ClosedPosts)); }

        /// <summary>"Available posts (5)", the first section's divider.</summary>
        [DataSourceProperty] public string OpenPostsHeader { get => _openPostsHeader; set => Set(ref _openPostsHeader, value, nameof(OpenPostsHeader)); }

        /// <summary>"Unavailable posts (12)", the second section's divider.</summary>
        [DataSourceProperty] public string ClosedPostsHeader { get => _closedPostsHeader; set => Set(ref _closedPostsHeader, value, nameof(ClosedPostsHeader)); }

        [DataSourceProperty] public bool HasOpenPosts { get => _hasOpenPosts; set => Set(ref _hasOpenPosts, value, nameof(HasOpenPosts)); }
        [DataSourceProperty] public bool HasClosedPosts { get => _hasClosedPosts; set => Set(ref _hasClosedPosts, value, nameof(HasClosedPosts)); }
        [DataSourceProperty] public bool ShowOpenPosts { get => _showOpenPosts; set => Set(ref _showOpenPosts, value, nameof(ShowOpenPosts)); }
        [DataSourceProperty] public bool ShowClosedPosts { get => _showClosedPosts; set => Set(ref _showClosedPosts, value, nameof(ShowClosedPosts)); }

        /// <summary>The fold mark on each divider: "-" while the section shows, "+" while it is folded.</summary>
        [DataSourceProperty] public string OpenPostsMark => _showOpenPosts ? "-" : "+";
        [DataSourceProperty] public string ClosedPostsMark => _showClosedPosts ? "-" : "+";

        public void ExecuteToggleOpenPosts()
        {
            ShowOpenPosts = !ShowOpenPosts;
            OnPropertyChanged(nameof(OpenPostsMark));
        }

        public void ExecuteToggleClosedPosts()
        {
            ShowClosedPosts = !ShowClosedPosts;
            OnPropertyChanged(nameof(ClosedPostsMark));
        }
        [DataSourceProperty] public CampPostDetailVM? PostDetail { get => _postDetail; set => Set(ref _postDetail, value, nameof(PostDetail)); }
        [DataSourceProperty] public bool HasPostDetail { get => _hasPostDetail; set => Set(ref _hasPostDetail, value, nameof(HasPostDetail)); }

        // ---- Actions ----

        /// <summary>Why the camp can't act now, or null.</summary>
        internal string? Blocked => _blocked();

        /// <summary>Runs an action if the camp can act, then rebuilds the screen from the services.</summary>
        internal void Act(Action action)
        {
            var reason = Blocked;
            if (reason != null)
            {
                LoaLog.Info("Camp", $"Camp screen action refused: {reason}");
            }
            else
            {
                CampMenu.Guard(action);
            }

            Refresh();
        }

        /// <summary>Rebuilds every line and list from the services. Never throws into the UI.</summary>
        public void Refresh()
        {
            CampMenu.Guard(() =>
            {
                var blocked = Blocked;
                UpdateBanner();

                // A company the player has named shows its name alone; otherwise "The camp of <party>".
                var main = MobileParty.MainParty;
                var custom = main?.Party?.CustomName?.ToString();
                var name = main?.Name?.ToString();
                TitleText = !string.IsNullOrEmpty(custom)
                    ? custom!
                    : string.IsNullOrEmpty(name)
                        ? new TextObject("{=loa_camp_screen_title_plain}Your company's camp").ToString()
                        : new TextObject("{=loa_camp_screen_title}The camp of {PARTY}").SetTextVariable("PARTY", name).ToString();
                CanRename = main != null;
                RenameHint = Hint(new TextObject("{=loa_camp_screen_rename_tip}Give your company a name. It shows on the map and over the camp.").ToString());
                var gold = LoaServices.World.MainHeroId is string hero ? LoaServices.World.GetGold(hero) : 0;
                // Icons, not names, in the top left corner (the notes batch after C25); the hints name them.
                GoldText = gold.ToString("N0", System.Globalization.CultureInfo.CurrentCulture);
                PrestigeText = LOA.Systems.Prestige.PrestigeTexts.Amount(LoaServices.Prestige, LoaServices.Modifiers);

                RefreshBands(gold, blocked);
                RefreshArtifacts();
                RefreshStory();
                RefreshTraits();
                RefreshIntrigue();
                RaiseStoriesTabPlace();
                HasCamp = CampUpgradeMenu.Applies() || CampUpgradeMenu.Fades();
                if (HasCamp)
                {
                    NoCampText = string.Empty;
                    RefreshCamp(blocked);
                    RefreshPurposes(blocked);
                    RefreshOfficers(blocked);
                }
                else
                {
                    NoCampText = new TextObject("{=loa_camp_screen_no_camp}Your company has no camp to build. Camp upgrades are for adventurers, and the Camp switch in Mod Options must be on.").ToString();
                    SlotsText = string.Empty;
                    SlotsHint = new HintViewModel();
                    Central = null;
                    OnPropertyChanged(nameof(HasCentral));
                    Slots = new MBBindingList<CampSlotVM>();
                    Purposes = new MBBindingList<CampPurposeVM>();
                    SelectPurpose(null);
                    PurposeText = string.Empty;
                    Posts = new MBBindingList<CampPostVM>();
                    ClosedPosts = new MBBindingList<CampPostVM>();
                    HasOpenPosts = false;
                    HasClosedPosts = false;
                    OfficersText = string.Empty;
                    _selectedPost = null;
                    PostDetail = null;
                    HasPostDetail = false;
                    ClearSelection();
                }
            });
        }

        private void RefreshBands(int gold, string? blocked)
        {
            var service = LoaServices.Bands;
            service.Reconcile();
            var ledger = service.Ledger;

            YourBandsText = new TextObject("{=loa_camp_screen_your_bands_count}Your bands {COUNT}/{CAPACITY}")
                .SetTextVariable("COUNT", ledger.Count)
                .SetTextVariable("CAPACITY", service.Capacity).ToString();

            // The longer lines the header used to show now sit in its hint.
            var capacity = new TextObject("{=loa_camp_capacity}Bands in your company: {COUNT} of {CAPACITY}.")
                .SetTextVariable("COUNT", ledger.Count)
                .SetTextVariable("CAPACITY", service.Capacity).ToString();
            var sources = BandTexts.CapacitySources(service.CapacityBreakdown);
            var bandsHint = sources.Length == 0
                ? capacity
                : capacity + " " + new TextObject("{=loa_camp_capacity_sources}({SOURCES})").SetTextVariable("SOURCES", sources);
            if (ledger.Count > 0)
            {
                bandsHint += "\n\n" + BandTexts.CompanyFactorLine(service.CompanyFactor, ledger.Count, ledger.TotalFullSize);
            }

            BandsHint = Hint(bandsHint);

            var provisions = Upkeep.ProvisionsApplyToPlayer();
            ShowProvisions = provisions;
            if (provisions)
            {
                var store = LoaServices.Provisions;
                ProvisionsText = new TextObject("{=loa_camp_screen_provisions}{ICON} {AMOUNT}")
                    .SetTextVariable("ICON", BandTexts.ProvisionsIcon).SetTextVariable("AMOUNT", LoaServices.ProvisionStore.Whole).ToString();
                ProvisionsHint = Hint(ProvisionTexts.CampLine(store) + "\n\n" + ProvisionTexts.UseLines(store)
                    + "\n\n" + ProvisionTexts.StewardLine(store));
                HeaderProvisionsText = ProvisionTexts.HeaderAmount(store);
            }
            else
            {
                ProvisionsText = string.Empty;
                ProvisionsHint = new HintViewModel();
                HeaderProvisionsText = string.Empty;
            }

            HasBands = ledger.Count > 0;

            var cost = service.QuoteRefillAll(RefillPayment.Gold, out var men);
            CanRefillAll = blocked == null && men > 0
                && gold >= ledger.Bands.Where(b => !b.IsFull).Select(b => service.QuoteRefill(b, RefillPayment.Gold).Total).DefaultIfEmpty(int.MaxValue).Min();
            RefillAllText = men > 0
                ? new TextObject("{=loa_camp_screen_refill_all}Refill all: {COST}{GOLD_ICON}")
                    .SetTextVariable("COST", cost).SetTextVariable("GOLD_ICON", BandTexts.GoldIcon).ToString()
                : new TextObject("{=loa_camp_screen_refill_all_none}Refill all").ToString();
            RefillAllHint = Hint(blocked ?? (men > 0
                ? new TextObject("{=loa_camp_refill}Refill your bands: {MEN} men for {COST}{GOLD_ICON}")
                    .SetTextVariable("MEN", men).SetTextVariable("COST", cost).SetTextVariable("GOLD_ICON", BandTexts.GoldIcon) + "\n"
                    + new TextObject("{=loa_camp_screen_refill_all_hint}Bands are refilled in order while your gold lasts. Hover over a band's own refill button for its price.")
                : new TextObject("{=loa_camp_refill_full}Every band is at full strength.").ToString()));

            var bands = new MBBindingList<CampBandVM>();
            foreach (var band in ledger.Bands)
            {
                bands.Add(new CampBandVM(this, band, gold, provisions, blocked));
            }

            Bands = bands;

            var recruits = new MBBindingList<CampRecruitVM>();
            foreach (var choice in LoaServices.Recruitment.Choices())
            {
                recruits.Add(new CampRecruitVM(this, choice, blocked));
            }

            Recruits = recruits;
        }

        private void RefreshCamp(string? blocked)
        {
            var camp = LoaServices.Camp;
            var central = camp.Central;
            if (camp.UsesSlots && central != null)
            {
                SlotsText = new TextObject("{=loa_camp_screen_slots}Buildings: {USED} of {SLOTS}")
                    .SetTextVariable("USED", camp.UsedSlots).SetTextVariable("SLOTS", camp.SlotCount).ToString();
                var sources = camp.SlotBreakdown.Modifiers.Select(m => $"{new TextObject(m.SourceName)} {m.Value:+0;-0;0}");
                SlotsHint = Hint(new TextObject("{=loa_camp_screen_slots_hint}Each building other than the {TENT} takes a slot. A camp starts with {BASE}; raise the {TENT} for more.")
                    .SetTextVariable("TENT", CampTexts.NameOf(central)).SetTextVariable("BASE", CampService.BaseSlots)
                    + (camp.SlotBreakdown.Modifiers.Count == 0 ? string.Empty : "\n" + string.Join("\n", sources)));
            }
            else
            {
                SlotsText = string.Empty;
                SlotsHint = new HintViewModel();
            }

            Central = central == null ? null : new CampBuildingVM(this, central, camp, isCentral: true, _selectedId == central.Id);
            OnPropertyChanged(nameof(HasCentral));

            var slots = new MBBindingList<CampSlotVM>();
            var scene = CampScene.Slots(camp, out var hidden);
            if (hidden > 0)
            {
                LoaLog.Warn("Camp", $"The camp has {hidden} more slot(s) than the scene can show ({CampScene.Capacity}); their buildings show only in the camp menu");
            }

            foreach (var slot in scene)
            {
                var selected = slot.Upgrade != null ? _selectedId == slot.Upgrade.Id : _selectedId == null && _selectedSlot == slot.Index;
                slots.Add(new CampSlotVM(this, slot, camp, central, selected));
            }

            Slots = slots;

            // The detail panel: a building, a free slot's choices, or a locked slot's reason.
            var selectedUpgrade = _selectedId == null ? null : camp.FindUpgrade(_selectedId);
            var selectedSlot = scene.FirstOrDefault(s => s.Index == _selectedSlot && s.Kind != CampSlotKind.Building);
            if (selectedUpgrade != null)
            {
                if (_selectedAttachment != null && camp.FindAttachment(_selectedAttachment)?.UpgradeId != selectedUpgrade.Id)
                {
                    _selectedAttachment = null;
                }

                Detail = CampDetailVM.ForBuilding(this, selectedUpgrade, camp, blocked, _viewedTier, _selectedAttachment, _pickerOpen);
            }
            else if (selectedSlot != null)
            {
                Detail = CampDetailVM.ForSlot(this, selectedSlot, camp, central);
            }
            else
            {
                _selectedId = null;
                _selectedSlot = -1;
                Detail = null;
            }

            HasDetail = Detail != null;
            RefreshPicker(selectedUpgrade, camp, blocked);
        }

        /// <summary>
        /// U01: the picker lists every attachment the selected building can take, with its bonus, cost and Build
        /// button. Shutting it keeps the old rows, so they stay on show while it slides away.
        /// </summary>
        private void RefreshPicker(CampUpgradeTemplate? upgrade, CampService camp, string? blocked)
        {
            if (!_pickerOpen || upgrade == null || upgrade.Attachments.Count == 0)
            {
                _pickerOpen = false;
                IsPickerOpen = false;
                return;
            }

            PickerTitleText = new TextObject("{=loa_camp_screen_pick_title}Build an attachment").ToString();
            var pickerSlots = camp.AttachmentSlots(upgrade.Id);
            PickerSubtitleText = (pickerSlots == 0
                    ? new TextObject("{=loa_camp_screen_pick_subtitle_none}{BUILDING}: build its first level to open a place")
                    : new TextObject("{=loa_camp_screen_pick_subtitle}{BUILDING}: {USED} of {SLOTS} places used")
                        .SetTextVariable("USED", camp.UsedAttachmentSlots(upgrade.Id))
                        .SetTextVariable("SLOTS", pickerSlots))
                .SetTextVariable("BUILDING", CampTexts.NameOf(upgrade)).ToString();
            var options = new MBBindingList<CampAttachmentOptionVM>();
            foreach (var attachment in upgrade.Attachments)
            {
                options.Add(new CampAttachmentOptionVM(this, attachment, camp, blocked));
            }

            PickerOptions = options;
            IsPickerOpen = true;
        }

        private void RefreshPurposes(string? blocked)
        {
            var camp = LoaServices.Camp;
            var purpose = camp.Purpose;
            var line = purpose == null
                ? new TextObject("{=loa_camp_purpose_none}Your company has no purpose yet. The first choice is free.").ToString()
                : new TextObject("{=loa_camp_purpose_line}Purpose: {PURPOSE}.").SetTextVariable("PURPOSE", CampTexts.NameOf(purpose)) + " "
                    + (camp.PurposeCooldownLeft > 0
                        ? CampTexts.PurposeFailure(CampFailure.PurposeCooldown, camp).ToString()
                        : new TextObject("{=loa_camp_screen_purpose_cost}A change costs {GOLD} denars.").SetTextVariable("GOLD", camp.PurposeCost).ToString());
            PurposeText = line;

            var purposes = new MBBindingList<CampPurposeVM>();
            foreach (var template in camp.Purposes)
            {
                purposes.Add(new CampPurposeVM(this, template, camp, blocked));
            }

            Purposes = purposes;
            SelectPurpose(purposes.FirstOrDefault(row => row.Id == PurposeDetail?.Id));
        }

        private void RefreshOfficers(string? blocked)
        {
            var camp = LoaServices.Camp;
            var posts = camp.Officers;
            var open = posts.Count(camp.IsPostOpen);
            var filled = posts.Count(p => camp.IsPostOpen(p) && camp.OfficerOf(p.Id) != null);
            var text = posts.Count == 0
                ? new TextObject("{=loa_camp_screen_officers_none}Your camp has no officer posts.").ToString()
                : open == 0
                    ? new TextObject("{=loa_camp_screen_officers_none_open}No post is open yet. Attachments and the command tent's levels open them; each post below says what opens it.").ToString()
                : new TextObject("{=loa_camp_screen_officers_count}{FILLED} of {OPEN} open posts filled. Companions and family in your party can hold a post; the bonus grows with their aptitude.")
                    .SetTextVariable("FILLED", filled).SetTextVariable("OPEN", open).ToString();
            if (!LoaServices.Settings.OfficersEnabled)
            {
                text += " " + new TextObject("{=loa_camp_screen_officers_effects_off}Officer bonuses and services are switched off in Mod Options.").ToString();
            }

            OfficersText = text;

            var list = new MBBindingList<CampPostVM>();
            var closed = new MBBindingList<CampPostVM>();
            foreach (var post in posts)
            {
                (camp.IsPostOpen(post) ? list : closed).Add(new CampPostVM(this, post, camp, post.Id == _selectedPost));
            }

            Posts = list;
            ClosedPosts = closed;
            HasOpenPosts = list.Count > 0;
            HasClosedPosts = closed.Count > 0;
            OpenPostsHeader = new TextObject("{=loa_camp_screen_posts_open}Available posts ({COUNT})").SetTextVariable("COUNT", list.Count).ToString();
            ClosedPostsHeader = new TextObject("{=loa_camp_screen_posts_closed}Unavailable posts ({COUNT})").SetTextVariable("COUNT", closed.Count).ToString();

            var selected = _selectedPost == null ? null : camp.FindOfficer(_selectedPost);
            if (selected == null)
            {
                _selectedPost = null;
                PostDetail = null;
            }
            else
            {
                PostDetail = new CampPostDetailVM(this, selected, camp, blocked);
            }

            HasPostDetail = PostDetail != null;
        }
    }

    /// <summary>A building drawn in the scene: the central tent, or one in a slot. Its art, name plate and level.</summary>
    public sealed class CampBuildingVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string _id;

        public CampBuildingVM(CampScreenVM screen, CampUpgradeTemplate upgrade, CampService camp, bool isCentral, bool selected)
        {
            _screen = screen;
            _id = upgrade.Id;
            IsSelected = selected;
            Art = CampArt.Of(upgrade, camp);
            LabelArt = CampArt.LabelIcon;
            NameText = CampTexts.NameOf(upgrade);
            var tier = camp.TierOf(upgrade.Id);
            LevelText = tier == 0
                ? new TextObject("{=loa_camp_screen_not_built}Not built").ToString()
                : new TextObject("{=loa_camp_screen_level}Level {TIER}").SetTextVariable("TIER", tier).ToString();
            var build = camp.State.Build;
            IsBuilding = build?.UpgradeId == upgrade.Id && !build.IsAttachment;
            DaysText = IsBuilding
                ? new TextObject("{=loa_camp_screen_days_left}{DAYS} day(s) left").SetTextVariable("DAYS", build!.DaysLeft).ToString()
                : string.Empty;
            IsCentral = isCentral;
            IsUnbuilt = tier == 0 && !IsBuilding;
            ItemHint = LoaViewModel.Hint(CampTexts.UpgradeHint(camp.Choice(upgrade)));
            X = isCentral ? CampScene.CentralX : 0f;
            Y = isCentral ? CampScene.CentralY : 0f;
        }

        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string LabelArt { get; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string LevelText { get; }
        [DataSourceProperty] public string DaysText { get; }
        [DataSourceProperty] public bool IsBuilding { get; }
        [DataSourceProperty] public bool IsCentral { get; }

        /// <summary>Shown faded: a camp with no central building lists every building, built or not.</summary>
        [DataSourceProperty] public bool IsUnbuilt { get; }

        [DataSourceProperty] public bool IsSelected { get; }
        [DataSourceProperty] public HintViewModel ItemHint { get; }
        [DataSourceProperty] public float X { get; }
        [DataSourceProperty] public float Y { get; }

        public void ExecuteSelect() => _screen.SelectBuilding(_id);
    }

    /// <summary>One slot of the scene: a building, a free slot, or a locked one, at its place.</summary>
    public sealed class CampSlotVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly int _index;

        public CampSlotVM(CampScreenVM screen, CampSceneSlot slot, CampService camp, CampUpgradeTemplate? central, bool selected)
        {
            _screen = screen;
            _index = slot.Index;
            X = slot.X;
            Y = slot.Y;
            IsSelected = selected;
            HasBuilding = slot.Kind == CampSlotKind.Building;
            IsEmpty = slot.Kind == CampSlotKind.Empty;
            IsLocked = slot.Kind == CampSlotKind.Locked;
            Building = slot.Upgrade == null ? null : new CampBuildingVM(screen, slot.Upgrade, camp, isCentral: false, selected);
            SlotArt = IsLocked ? CampArt.SlotLocked : CampArt.SlotEmpty;
            LabelArt = CampArt.LabelIcon;
            if (IsEmpty)
            {
                NameText = new TextObject("{=loa_camp_screen_slot_empty}Empty slot").ToString();
                DetailText = new TextObject("{=loa_camp_screen_slot_empty_hint}Click to build").ToString();
                ItemHint = LoaViewModel.Hint(new TextObject("{=loa_camp_screen_slot_empty_tip}A free building slot. Click it to choose what to build here.").ToString());
            }
            else if (IsLocked)
            {
                NameText = new TextObject("{=loa_camp_screen_slot_locked}Locked slot").ToString();
                DetailText = central == null || slot.UnlockTier == 0
                    ? string.Empty
                    : new TextObject("{=loa_camp_screen_slot_unlock}{TENT} level {TIER}").SetTextVariable("TENT", CampTexts.NameOf(central)).SetTextVariable("TIER", slot.UnlockTier).ToString();
                ItemHint = LoaViewModel.Hint(LockedReason(slot, central));
            }
            else
            {
                NameText = string.Empty;
                DetailText = string.Empty;
                ItemHint = new HintViewModel();
            }
        }

        internal static string LockedReason(CampSceneSlot slot, CampUpgradeTemplate? central) => central == null || slot.UnlockTier == 0
            ? new TextObject("{=loa_camp_screen_locked_none}This slot is not open yet.").ToString()
            : new TextObject("{=loa_camp_screen_locked_tip}Raise the {TENT} to level {TIER} to open this slot.")
                .SetTextVariable("TENT", CampTexts.NameOf(central)).SetTextVariable("TIER", slot.UnlockTier).ToString();

        [DataSourceProperty] public float X { get; }
        [DataSourceProperty] public float Y { get; }
        [DataSourceProperty] public bool IsSelected { get; }
        [DataSourceProperty] public bool HasBuilding { get; }
        [DataSourceProperty] public bool IsEmpty { get; }
        [DataSourceProperty] public bool IsLocked { get; }
        [DataSourceProperty] public CampBuildingVM? Building { get; }
        [DataSourceProperty] public string SlotArt { get; }
        [DataSourceProperty] public string LabelArt { get; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string DetailText { get; }
        [DataSourceProperty] public HintViewModel ItemHint { get; }

        public void ExecuteSelect()
        {
            if (!HasBuilding)
            {
                _screen.SelectSlot(_index);
            }
        }
    }

    /// <summary>
    /// One tier diamond in the detail panel: built, the next one, or still to come. Clicking it shows that level's
    /// bonuses in the panel; the one on show is underlined.
    /// </summary>
    public sealed class CampTierVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly int _tier;

        public CampTierVM(CampScreenVM screen, int tier, CampTier row, int built, string? effects, bool viewed)
        {
            _screen = screen;
            _tier = tier;
            IsViewed = viewed;
            NumberText = tier.ToString();
            IsOn = tier <= built;
            IsNext = tier == built + 1;
            Art = IsOn ? CampArt.TierOn : IsNext ? CampArt.TierNext : CampArt.TierOff;
            ItemHint = LoaViewModel.Hint(new TextObject("{=loa_camp_screen_tier_tip}Level {TIER}: {EFFECTS}\n{GOLD} denars, {DAYS} day(s)")
                .SetTextVariable("TIER", tier).SetTextVariable("EFFECTS", effects ?? string.Empty)
                .SetTextVariable("GOLD", row.Gold).SetTextVariable("DAYS", row.Days).ToString());
        }

        [DataSourceProperty] public string NumberText { get; }
        [DataSourceProperty] public bool IsOn { get; }
        [DataSourceProperty] public bool IsNext { get; }
        [DataSourceProperty] public bool IsViewed { get; }
        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public HintViewModel ItemHint { get; }

        public void ExecuteSelect() => _screen.ViewTier(_tier);
    }

    /// <summary>One bullet line in the detail panel.</summary>
    public sealed class CampLineVM : LoaViewModel
    {
        public CampLineVM(string text) => Text = text;

        [DataSourceProperty] public string Text { get; }
    }

    /// <summary>A building a free slot can take, listed in that slot's detail panel.</summary>
    public sealed class CampOptionVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string _id;

        public CampOptionVM(CampScreenVM screen, CampUpgradeTemplate upgrade, CampService camp)
        {
            _screen = screen;
            _id = upgrade.Id;
            Art = CampArt.Of(upgrade, camp);
            NameText = CampTexts.NameOf(upgrade);
            var first = upgrade.Tier(1);
            CostText = first == null
                ? string.Empty
                : new TextObject("{=loa_camp_screen_option_cost}{GOLD} denars, {DAYS} day(s)").SetTextVariable("GOLD", first.Gold).SetTextVariable("DAYS", first.Days).ToString();
            ItemHint = LoaViewModel.Hint(CampTexts.UpgradeHint(camp.Choice(upgrade)));
        }

        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string CostText { get; }
        [DataSourceProperty] public HintViewModel ItemHint { get; }

        public void ExecuteSelect() => _screen.SelectBuilding(_id);
    }

    /// <summary>
    /// The panel to the right of the scene, after CK3's building panel: the name, a row of tier diamonds, the level,
    /// what it gives now and at the next level, the cost and time, and the Build or Upgrade button. For a free slot
    /// it lists what can be built there; for a locked slot it says what opens it.
    /// </summary>
    public sealed class CampDetailVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string? _id;

        private CampDetailVM(CampScreenVM screen, string? id)
        {
            _screen = screen;
            _id = id;
        }

        public static CampDetailVM ForBuilding(CampScreenVM screen, CampUpgradeTemplate upgrade, CampService camp, string? blocked, int viewedTier = 0,
            string? selectedAttachment = null, bool pickerOpen = false)
        {
            var choice = camp.Choice(upgrade);
            var viewed = CampMath.ViewedTier(viewedTier, choice.Tier, upgrade.Tiers.Count);
            var detail = new CampDetailVM(screen, upgrade.Id)
            {
                IsBuildingPanel = true,
                TitleText = CampTexts.NameOf(upgrade),
                Art = CampArt.Of(upgrade, camp),
                DescriptionText = upgrade.Description == null ? string.Empty : new TextObject(upgrade.Description).ToString(),
                // The title already names the building, so this line gives only its level.
                LevelText = choice.Tier == 0
                    ? new TextObject("{=loa_camp_screen_detail_not_built}Not built").ToString()
                    : new TextObject("{=loa_camp_screen_detail_level_of}Level {TIER} of {MAX}").SetTextVariable("TIER", choice.Tier).SetTextVariable("MAX", upgrade.Tiers.Count).ToString(),
            };

            for (var tier = 1; tier <= upgrade.Tiers.Count; tier++)
            {
                var row = upgrade.Tier(tier)!;
                detail.Tiers.Add(new CampTierVM(screen, tier, row, choice.Tier, CampTexts.Effects(row.Modifiers), tier == viewed));
            }

            // One level at a time: the level built now unless the player clicked another diamond, and only what
            // that level gives.
            var shown = upgrade.Tier(viewed);
            if (shown != null)
            {
                detail.LevelHeaderText = LevelHeader(viewed, choice.Tier);
                foreach (var modifier in shown.Modifiers)
                {
                    detail.LevelLines.Add(new CampLineVM(CampTexts.Effects(new[] { modifier })));
                }

                if (upgrade.Attachments.Count > 0 && !upgrade.Central)
                {
                    detail.LevelLines.Add(new CampLineVM(new TextObject("{=loa_camp_screen_detail_att_room}Room for {COUNT} {?SINGULAR}attachment{?}attachments{\\?}").SetTextVariable("COUNT", viewed).SetTextVariable("SINGULAR", viewed == 1 ? 1 : 0).ToString()));
                }
            }

            if (choice.Next != null)
            {
                detail.HasCost = true;
                detail.GoldText = new TextObject("{=loa_camp_screen_detail_gold}{GOLD}{GOLD_ICON}").SetTextVariable("GOLD", choice.Next.Gold).SetTextVariable("GOLD_ICON", BandTexts.GoldIcon).ToString();
                detail.DaysText = new TextObject("{=loa_camp_screen_detail_days}{DAYS} {?SINGULAR}day{?}days{\\?}").SetTextVariable("DAYS", choice.Next.Days).SetTextVariable("SINGULAR", choice.Next.Days == 1 ? 1 : 0).ToString();
            }

            detail.HasLevelLines = detail.LevelLines.Count > 0;

            var build = camp.State.Build;
            detail.IsBuildingThis = build?.UpgradeId == upgrade.Id && !build.IsAttachment;
            if (detail.IsBuildingThis)
            {
                detail.ProgressText = new TextObject("{=loa_camp_screen_detail_progress}Level {TIER} under way: {DAYS} day(s) left.")
                    .SetTextVariable("TIER", build!.Tier).SetTextVariable("DAYS", build.DaysLeft).ToString();
                detail.CancelText = new TextObject("{=loa_camp_screen_detail_cancel}Stop building ({GOLD}{GOLD_ICON} back)")
                    .SetTextVariable("GOLD", build.GoldPaid).SetTextVariable("GOLD_ICON", BandTexts.GoldIcon).ToString();
                detail.CanCancel = blocked == null;
                detail.CancelHint = Hint(blocked ?? new TextObject("{=loa_camp_screen_detail_cancel_tip}Stops the work and pays back what it cost.").ToString());
            }

            detail.CanBuild = blocked == null && choice.CanBuild;
            detail.ShowBuild = choice.Next != null && !detail.IsBuildingThis;
            detail.BuildText = choice.Tier == 0
                ? new TextObject("{=loa_camp_build_confirm}Build").ToString()
                : new TextObject("{=loa_camp_screen_upgrade_to}Upgrade to level {TIER}").SetTextVariable("TIER", choice.Tier + 1).ToString();
            detail.BuildHint = Hint(blocked
                ?? (choice.CanBuild
                    ? new TextObject("{=loa_camp_screen_build_tip}Pay now; the work takes the days shown.").ToString()
                    : choice.Failure == CampFailure.MaxTier
                        ? new TextObject("{=loa_camp_screen_built}Built").ToString()
                        : CampTexts.Failure(choice.Failure).ToString()));
            detail.IsMaxed = choice.Next == null;
            detail.MaxedText = new TextObject("{=loa_camp_screen_maxed}Fully built").ToString();
            detail.AddAttachments(upgrade, camp, blocked, selectedAttachment, pickerOpen);
            return detail;
        }

        /// <summary>The heading over the level on show: "Level 2 (current)", "(built)", "(next)" or "(after level 2)".</summary>
        private static string LevelHeader(int viewed, int built)
        {
            if (built == 0 && viewed == 1)
            {
                return new TextObject("{=loa_camp_screen_detail_level_unbuilt}Level 1 (not built yet)").ToString();
            }

            var text = viewed == built
                ? new TextObject("{=loa_camp_screen_detail_level_current}Level {TIER} (current)")
                : viewed < built
                    ? new TextObject("{=loa_camp_screen_detail_built_level}Level {TIER} (built)")
                    : viewed == built + 1
                        ? new TextObject("{=loa_camp_screen_detail_level_next}Level {TIER} (next)")
                        : new TextObject("{=loa_camp_screen_detail_level_later}Level {TIER} (after level {PREVIOUS})");
            return text.SetTextVariable("TIER", viewed).SetTextVariable("PREVIOUS", viewed - 1).ToString();
        }

        /// <summary>
        /// U01: the building's attachment places, a row of tiles under the description, after CK3's holding
        /// buildings: one per level. A filled place shows its attachment; clicking it shows that attachment in place of
        /// the levels, with Take down or the work under way. An empty place shows "+" and a locked one a lock; either
        /// opens the picker beside the panel, where an attachment is chosen and built.
        /// </summary>
        private void AddAttachments(CampUpgradeTemplate upgrade, CampService camp, string? blocked, string? selectedId, bool pickerOpen)
        {
            if (upgrade.Attachments.Count == 0)
            {
                IsLevelView = true;
                return;
            }

            HasAttachments = true;
            var headerSlots = camp.AttachmentSlots(upgrade.Id);
            AttachmentsHeaderText = headerSlots == 0
                ? new TextObject("{=loa_camp_screen_att_header_none}Attachments: open at level 1").ToString()
                : new TextObject("{=loa_camp_screen_att_header}Attachments: {USED} of {SLOTS}")
                    .SetTextVariable("USED", camp.UsedAttachmentSlots(upgrade.Id))
                    .SetTextVariable("SLOTS", headerSlots).ToString();
            AttachmentsHint = Hint(new TextObject("{=loa_camp_screen_att_header_tip}A building holds as many attachments as its level. Each is built once and gives its bonus while it stands; some open an officer post, and some work only under one purpose.").ToString());
            var filled = upgrade.Attachments.Where(a => camp.IsAttachmentBuilt(a.Id) || camp.State.Build?.AttachmentId == a.Id).ToList();
            var open = camp.AttachmentSlots(upgrade.Id);
            var places = Math.Max(upgrade.Central ? 0 : upgrade.Tiers.Count, filled.Count);
            for (var place = 0; place < places; place++)
            {
                Attachments.Add(place < filled.Count
                    ? CampAttachmentVM.Filled(_screen, filled[place], camp, filled[place].Id == selectedId)
                    : place < open
                        ? CampAttachmentVM.Empty(_screen, pickerOpen)
                        : CampAttachmentVM.Locked(_screen, place + 1, pickerOpen));
            }

            var selected = selectedId == null ? null : filled.FirstOrDefault(a => a.Id == selectedId);
            IsLevelView = selected == null;
            if (selected == null)
            {
                return;
            }

            IsAttachmentView = true;
            _attachmentId = selected.Id;
            var built = camp.IsAttachmentBuilt(selected.Id);
            var build = camp.State.Build;
            var building = build != null && build.AttachmentId == selected.Id;
            AttTitleText = CampTexts.NameOf(selected);
            AttArt = CampArt.Of(selected);
            AttDescriptionText = selected.Description == null ? string.Empty : new TextObject(selected.Description).ToString();
            AttEffectsText = CampTexts.Effects(selected.Modifiers);
            AttStatusText = building
                ? new TextObject("{=loa_camp_screen_att_building}Under way: {DAYS} day(s) left.").SetTextVariable("DAYS", build!.DaysLeft).ToString()
                : built && !camp.IsAttachmentActive(selected)
                    ? CampTexts.AttachmentFailure(CampFailure.WrongPurpose, selected, camp) + " " + new TextObject("{=loa_camp_screen_att_idle}It stands, but gives nothing now.").ToString()
                    : built
                        ? new TextObject("{=loa_camp_screen_att_built}Built").ToString()
                        : new TextObject("{=loa_camp_screen_att_not_built}Not built").ToString();
            if (selected.Purpose != null)
            {
                var purpose = camp.FindPurpose(selected.Purpose);
                AttPurposeText = new TextObject("{=loa_camp_screen_att_purpose}Works only under the {PURPOSE} purpose.")
                    .SetTextVariable("PURPOSE", purpose == null ? selected.Purpose : CampTexts.NameOf(purpose)).ToString();
                HasAttPurpose = true;
            }

            var post = selected.Officer == null ? null : camp.FindOfficer(selected.Officer);
            if (post != null)
            {
                HasAttOfficer = true;
                AttOfficerText = new TextObject("{=loa_camp_screen_att_officer}Opens the {POST} post (Officers tab).").SetTextVariable("POST", CampTexts.NameOf(post)).ToString();
            }

            if (building)
            {
                IsAttBuilding = true;
                AttCancelText = new TextObject("{=loa_camp_screen_detail_cancel}Stop building ({GOLD}{GOLD_ICON} back)")
                    .SetTextVariable("GOLD", build!.GoldPaid).SetTextVariable("GOLD_ICON", BandTexts.GoldIcon).ToString();
                CanAttCancel = blocked == null;
                AttCancelHint = Hint(blocked ?? new TextObject("{=loa_camp_screen_detail_cancel_tip}Stops the work and pays back what it cost.").ToString());
            }
            else if (built)
            {
                ShowAttTakeDown = true;
                CanAttTakeDown = blocked == null;
                AttTakeDownText = new TextObject("{=loa_camp_screen_att_take_down}Take down ({GOLD}{GOLD_ICON} back)")
                    .SetTextVariable("GOLD", CampService.TakeDownRefund(selected)).SetTextVariable("GOLD_ICON", BandTexts.GoldIcon).ToString();
                AttTakeDownHint = Hint(blocked ?? new TextObject("{=loa_camp_screen_att_take_down_tip}Frees its place for another attachment and pays back half what it cost.").ToString());
            }
            else
            {
                AttHasCost = true;
                AttGoldText = new TextObject("{=loa_camp_screen_detail_gold}{GOLD}{GOLD_ICON}").SetTextVariable("GOLD", selected.Gold).SetTextVariable("GOLD_ICON", BandTexts.GoldIcon).ToString();
                AttDaysText = new TextObject("{=loa_camp_screen_detail_days}{DAYS} {?SINGULAR}day{?}days{\\?}").SetTextVariable("DAYS", selected.Days).SetTextVariable("SINGULAR", selected.Days == 1 ? 1 : 0).ToString();
                ShowAttBuild = true;
                var failure = camp.WhyNotAttachment(selected);
                CanAttBuild = blocked == null && failure == CampFailure.None;
                AttBuildHint = Hint(blocked
                    ?? (failure == CampFailure.None
                        ? new TextObject("{=loa_camp_screen_build_tip}Pay now; the work takes the days shown.").ToString()
                        : CampTexts.AttachmentFailure(failure, selected, camp).ToString()));
            }
        }

        private string? _attachmentId;

        [DataSourceProperty] public bool HasAttachments { get; private set; }
        [DataSourceProperty] public string AttachmentsHeaderText { get; private set; } = string.Empty;
        [DataSourceProperty] public HintViewModel AttachmentsHint { get; private set; } = new HintViewModel();
        [DataSourceProperty] public MBBindingList<CampAttachmentVM> Attachments { get; } = new MBBindingList<CampAttachmentVM>();

        /// <summary>The levels (Now, next, cost) are on show; false while an attachment is.</summary>
        [DataSourceProperty] public bool IsLevelView { get; private set; }
        [DataSourceProperty] public bool IsAttachmentView { get; private set; }
        [DataSourceProperty] public string AttTitleText { get; private set; } = string.Empty;
        [DataSourceProperty] public string AttArt { get; private set; } = string.Empty;
        [DataSourceProperty] public string AttStatusText { get; private set; } = string.Empty;
        [DataSourceProperty] public string AttDescriptionText { get; private set; } = string.Empty;
        [DataSourceProperty] public string AttEffectsText { get; private set; } = string.Empty;
        [DataSourceProperty] public bool HasAttPurpose { get; private set; }
        [DataSourceProperty] public string AttPurposeText { get; private set; } = string.Empty;
        [DataSourceProperty] public bool HasAttOfficer { get; private set; }
        [DataSourceProperty] public string AttOfficerText { get; private set; } = string.Empty;
        [DataSourceProperty] public bool AttHasCost { get; private set; }
        [DataSourceProperty] public string AttGoldText { get; private set; } = string.Empty;
        [DataSourceProperty] public string AttDaysText { get; private set; } = string.Empty;
        [DataSourceProperty] public bool ShowAttBuild { get; private set; }
        [DataSourceProperty] public bool CanAttBuild { get; private set; }
        [DataSourceProperty] public string AttBuildText => new TextObject("{=loa_camp_build_confirm}Build").ToString();
        [DataSourceProperty] public HintViewModel AttBuildHint { get; private set; } = new HintViewModel();
        [DataSourceProperty] public bool ShowAttTakeDown { get; private set; }
        [DataSourceProperty] public bool CanAttTakeDown { get; private set; }
        [DataSourceProperty] public string AttTakeDownText { get; private set; } = string.Empty;
        [DataSourceProperty] public HintViewModel AttTakeDownHint { get; private set; } = new HintViewModel();
        [DataSourceProperty] public bool IsAttBuilding { get; private set; }
        [DataSourceProperty] public bool CanAttCancel { get; private set; }
        [DataSourceProperty] public string AttCancelText { get; private set; } = string.Empty;
        [DataSourceProperty] public HintViewModel AttCancelHint { get; private set; } = new HintViewModel();

        public void ExecuteBuildAttachment()
        {
            if (_attachmentId != null)
            {
                var id = _attachmentId;
                _screen.Act(() => CampUpgradeMenu.BuildAttachment(id));
            }
        }

        public void ExecuteTakeDown()
        {
            if (_attachmentId != null && _screen.Blocked == null)
            {
                var id = _attachmentId;
                CampMenu.Guard(() => CampUpgradeMenu.ConfirmTakeDown(id, _screen.Refresh));
            }
        }

        public static CampDetailVM ForSlot(CampScreenVM screen, CampSceneSlot slot, CampService camp, CampUpgradeTemplate? central)
        {
            var detail = new CampDetailVM(screen, null);
            if (slot.Kind == CampSlotKind.Locked)
            {
                detail.IsLockedPanel = true;
                detail.TitleText = new TextObject("{=loa_camp_screen_slot_locked}Locked slot").ToString();
                detail.DescriptionText = CampSlotVM.LockedReason(slot, central);
                detail.Art = CampArt.SlotLocked;
                return detail;
            }

            detail.IsSlotPanel = true;
            detail.TitleText = new TextObject("{=loa_camp_screen_slot_empty}Empty slot").ToString();
            detail.DescriptionText = new TextObject("{=loa_camp_screen_slot_choose}Choose a building for this slot. Each building can be raised to its top level once it has a slot.").ToString();
            detail.Art = CampArt.SlotEmpty;
            foreach (var upgrade in CampScene.Unplaced(camp))
            {
                detail.Options.Add(new CampOptionVM(screen, upgrade, camp));
            }

            if (detail.Options.Count == 0)
            {
                detail.NoOptionsText = new TextObject("{=loa_camp_screen_slot_nothing}Every building is already in your camp.").ToString();
            }

            return detail;
        }

        [DataSourceProperty] public bool IsBuildingPanel { get; private set; }
        [DataSourceProperty] public bool IsSlotPanel { get; private set; }
        [DataSourceProperty] public bool IsLockedPanel { get; private set; }
        [DataSourceProperty] public string TitleText { get; private set; } = string.Empty;
        [DataSourceProperty] public string Art { get; private set; } = string.Empty;
        [DataSourceProperty] public string LevelText { get; private set; } = string.Empty;
        [DataSourceProperty] public string DescriptionText { get; private set; } = string.Empty;
        [DataSourceProperty] public MBBindingList<CampTierVM> Tiers { get; } = new MBBindingList<CampTierVM>();
        [DataSourceProperty] public bool HasLevelLines { get; private set; }
        [DataSourceProperty] public string LevelHeaderText { get; private set; } = string.Empty;
        [DataSourceProperty] public MBBindingList<CampLineVM> LevelLines { get; } = new MBBindingList<CampLineVM>();
        [DataSourceProperty] public bool HasCost { get; private set; }
        [DataSourceProperty] public string GoldText { get; private set; } = string.Empty;
        [DataSourceProperty] public string DaysText { get; private set; } = string.Empty;
        [DataSourceProperty] public bool ShowBuild { get; private set; }
        [DataSourceProperty] public bool CanBuild { get; private set; }
        [DataSourceProperty] public string BuildText { get; private set; } = string.Empty;
        [DataSourceProperty] public HintViewModel BuildHint { get; private set; } = new HintViewModel();
        [DataSourceProperty] public bool IsMaxed { get; private set; }
        [DataSourceProperty] public string MaxedText { get; private set; } = string.Empty;
        [DataSourceProperty] public bool IsBuildingThis { get; private set; }
        [DataSourceProperty] public string ProgressText { get; private set; } = string.Empty;
        [DataSourceProperty] public bool CanCancel { get; private set; }
        [DataSourceProperty] public string CancelText { get; private set; } = string.Empty;
        [DataSourceProperty] public HintViewModel CancelHint { get; private set; } = new HintViewModel();
        [DataSourceProperty] public MBBindingList<CampOptionVM> Options { get; } = new MBBindingList<CampOptionVM>();
        [DataSourceProperty] public string NoOptionsText { get; private set; } = string.Empty;
        [DataSourceProperty] public HintViewModel CloseHint => Hint(new TextObject("{=loa_camp_screen_close}Close").ToString());

        public void ExecuteBuild()
        {
            if (_id != null)
            {
                var id = _id;
                _screen.Act(() => CampUpgradeMenu.Build(id));
            }
        }

        public void ExecuteCancel()
        {
            if (_screen.Blocked == null)
            {
                CampMenu.Guard(() => CampUpgradeMenu.ConfirmCancel(_screen.Refresh));
            }
        }

        public void ExecuteClose() => _screen.ClearSelection();
    }

    /// <summary>
    /// One attachment place in a building's panel (U01): filled by an attachment (built, under way, or idle under the
    /// wrong purpose), empty, or locked until the building's next level.
    /// </summary>
    public sealed class CampAttachmentVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string? _id;

        private CampAttachmentVM(CampScreenVM screen, string? id, string art, bool selected, HintViewModel hint)
        {
            _screen = screen;
            _id = id;
            Art = art;
            IsSelected = selected;
            ItemHint = hint;
        }

        public static CampAttachmentVM Filled(CampScreenVM screen, CampAttachmentTemplate attachment, CampService camp, bool selected)
        {
            var built = camp.IsAttachmentBuilt(attachment.Id);
            var building = camp.State.Build?.AttachmentId == attachment.Id;
            var idle = built && !camp.IsAttachmentActive(attachment);
            var status = building
                ? new TextObject("{=loa_camp_screen_att_tip_building}Under way").ToString()
                : idle
                    ? CampTexts.AttachmentFailure(CampFailure.WrongPurpose, attachment, camp).ToString()
                    : new TextObject("{=loa_camp_screen_att_built}Built").ToString();
            var hint = LoaViewModel.Hint(CampTexts.NameOf(attachment) + "\n" + CampTexts.Effects(attachment.Modifiers) + "\n" + status);
            return new CampAttachmentVM(screen, attachment.Id, CampArt.Of(attachment), selected, hint)
            {
                IsFilled = true,
                IsBuilding = building,
                IsIdle = idle,
            };
        }

        public static CampAttachmentVM Empty(CampScreenVM screen, bool pickerOpen) =>
            new CampAttachmentVM(screen, null, string.Empty, pickerOpen,
                LoaViewModel.Hint(new TextObject("{=loa_camp_screen_att_empty_tip}An empty place. Click to choose an attachment to build here.").ToString()))
            {
                IsEmpty = true,
            };

        public static CampAttachmentVM Locked(CampScreenVM screen, int level, bool pickerOpen) =>
            new CampAttachmentVM(screen, null, CampArt.SlotLocked, false,
                LoaViewModel.Hint(new TextObject("{=loa_camp_screen_att_locked_tip}Opens at level {TIER}. Click to see the attachments this building can take.").SetTextVariable("TIER", level).ToString()))
            {
                IsLocked = true,
            };

        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public bool IsSelected { get; }

        /// <summary>An attachment stands here, or is being built.</summary>
        [DataSourceProperty] public bool IsFilled { get; private set; }

        /// <summary>Open, and nothing in it yet: drawn as "+".</summary>
        [DataSourceProperty] public bool IsEmpty { get; private set; }

        /// <summary>Opens at a later level of the building: drawn as a lock.</summary>
        [DataSourceProperty] public bool IsLocked { get; private set; }
        [DataSourceProperty] public bool IsBuilding { get; private set; }

        /// <summary>Built, but its purpose isn't the company's: it gives nothing.</summary>
        [DataSourceProperty] public bool IsIdle { get; private set; }
        [DataSourceProperty] public HintViewModel ItemHint { get; }

        public void ExecuteSelect()
        {
            if (_id != null)
            {
                _screen.SelectAttachment(_id);
            }
            else
            {
                _screen.TogglePicker();
            }
        }
    }

    /// <summary>
    /// One row in the attachment picker (U01): the attachment's icon, name, cost and time, what it gives, any purpose
    /// or officer post it ties to, and Build, or what stops it.
    /// </summary>
    public sealed class CampAttachmentOptionVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string _id;

        public CampAttachmentOptionVM(CampScreenVM screen, CampAttachmentTemplate attachment, CampService camp, string? blocked)
        {
            _screen = screen;
            _id = attachment.Id;
            Art = CampArt.Of(attachment);
            NameText = CampTexts.NameOf(attachment);
            CostText = new TextObject("{=loa_camp_screen_pick_cost}{GOLD}{GOLD_ICON}   {DAYS} day(s)")
                .SetTextVariable("GOLD", attachment.Gold).SetTextVariable("GOLD_ICON", BandTexts.GoldIcon).SetTextVariable("DAYS", attachment.Days).ToString();
            EffectsText = CampTexts.Effects(attachment.Modifiers);

            var notes = new List<string>();
            if (attachment.Purpose != null)
            {
                var purpose = camp.FindPurpose(attachment.Purpose);
                notes.Add(new TextObject("{=loa_camp_screen_att_purpose}Works only under the {PURPOSE} purpose.")
                    .SetTextVariable("PURPOSE", purpose == null ? attachment.Purpose : CampTexts.NameOf(purpose)).ToString());
            }

            var post = attachment.Officer == null ? null : camp.FindOfficer(attachment.Officer);
            if (post != null)
            {
                notes.Add(new TextObject("{=loa_camp_screen_att_officer}Opens the {POST} post (Officers tab).").SetTextVariable("POST", CampTexts.NameOf(post)).ToString());
            }

            NoteText = string.Join(" ", notes);

            var built = camp.IsAttachmentBuilt(attachment.Id);
            var building = camp.State.Build?.AttachmentId == attachment.Id;
            IsTaken = built || building;
            StatusText = building
                ? new TextObject("{=loa_camp_screen_att_tip_building}Under way").ToString()
                : built && !camp.IsAttachmentActive(attachment)
                    ? new TextObject("{=loa_camp_screen_pick_idle}Built, idle").ToString()
                    : built
                        ? new TextObject("{=loa_camp_screen_att_built}Built").ToString()
                        : string.Empty;
            ShowBuild = !IsTaken;
            var failure = camp.WhyNotAttachment(attachment);
            CanBuild = blocked == null && failure == CampFailure.None;
            BuildHint = Hint(blocked
                ?? (failure == CampFailure.None
                    ? new TextObject("{=loa_camp_screen_build_tip}Pay now; the work takes the days shown.").ToString()
                    : CampTexts.AttachmentFailure(failure, attachment, camp).ToString()));
            ItemHint = Hint(attachment.Description == null ? NameText : new TextObject(attachment.Description).ToString());
        }

        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string CostText { get; }
        [DataSourceProperty] public string EffectsText { get; }
        [DataSourceProperty] public string NoteText { get; }

        /// <summary>Built or under way already: no Build button, a gold edge and a status instead.</summary>
        [DataSourceProperty] public bool IsTaken { get; }
        [DataSourceProperty] public string StatusText { get; }
        [DataSourceProperty] public bool ShowBuild { get; }
        [DataSourceProperty] public bool CanBuild { get; }
        [DataSourceProperty] public string BuildText => new TextObject("{=loa_camp_build_confirm}Build").ToString();
        [DataSourceProperty] public HintViewModel BuildHint { get; }
        [DataSourceProperty] public HintViewModel ItemHint { get; }

        public void ExecuteBuild() => _screen.BuildFromPicker(_id);
    }

    /// <summary>One officer post in the Officers tab's list: its icon, name, holder and the bonus they give, or why it is closed.</summary>
    public sealed class CampPostVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string _id;

        public CampPostVM(CampScreenVM screen, CampOfficerTemplate post, CampService camp, bool selected)
        {
            _screen = screen;
            _id = post.Id;
            IsSelected = selected;
            Art = CampArt.Of(post);
            NameText = CampTexts.NameOf(post);
            IsOpen = camp.IsPostOpen(post);
            IsClosed = !IsOpen;
            var hero = camp.OfficerOf(post.Id);
            var code = hero == null ? null : CampaignPartyHeroes.CodeOf(hero);
            Image = code == null ? null : new CharacterImageIdentifierVM(code);
            if (hero != null)
            {
                var aptitude = camp.Aptitude(post, hero);
                HolderText = new TextObject("{=loa_camp_screen_post_holder}{HERO}, aptitude {APTITUDE} ({STEP})")
                    .SetTextVariable("HERO", camp.Heroes?.NameOf(hero) ?? hero)
                    .SetTextVariable("APTITUDE", aptitude.Total)
                    .SetTextVariable("STEP", CampTexts.StepName(aptitude.Step)).ToString();
                BonusText = IsOpen && camp.OfficersApply ? CampTexts.OfficerEffects(post, aptitude.Total) : string.Empty;
            }
            else
            {
                HolderText = new TextObject("{=loa_camp_screen_post_empty}Empty").ToString();
                BonusText = string.Empty;
            }

            ClosedText = IsOpen ? string.Empty : CampTexts.PostOpener(post, camp).ToString();
            HasBonus = BonusText.Length > 0;
            ItemHint = LoaViewModel.Hint(NameText + "\n" + CampTexts.OfficerRange(post)
                + (IsOpen ? string.Empty : "\n" + ClosedText));
        }

        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string HolderText { get; }
        [DataSourceProperty] public string BonusText { get; }
        [DataSourceProperty] public bool HasBonus { get; }
        [DataSourceProperty] public bool IsOpen { get; }
        [DataSourceProperty] public bool IsClosed { get; }
        [DataSourceProperty] public string ClosedText { get; }
        [DataSourceProperty] public bool IsSelected { get; }
        [DataSourceProperty] public CharacterImageIdentifierVM? Image { get; }
        [DataSourceProperty] public bool HasImage => Image != null;
        [DataSourceProperty] public HintViewModel ItemHint { get; }

        public void ExecuteSelect() => _screen.SelectPost(_id);
    }

    /// <summary>
    /// The Officers tab's right panel for one post: what it does, where aptitude comes from, who holds it, and every
    /// hero who could, best aptitude first, after CK3's officer picker.
    /// </summary>
    public sealed class CampPostDetailVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string _id;

        public CampPostDetailVM(CampScreenVM screen, CampOfficerTemplate post, CampService camp, string? blocked)
        {
            _screen = screen;
            _id = post.Id;
            TitleText = CampTexts.NameOf(post);
            Art = CampArt.Of(post);
            DescriptionText = post.Description == null ? string.Empty : new TextObject(post.Description).ToString();
            RangeText = post.Modifiers.Count == 0 ? string.Empty : new TextObject("{=loa_camp_screen_post_range}Bonus by aptitude, 0 to 100: {RANGE}")
                .SetTextVariable("RANGE", CampTexts.OfficerRange(post)).ToString();
            var heroes = camp.Heroes;
            var traits = string.Join(", ", post.Traits.Select(t => t.Reversed
                ? new TextObject("{=loa_aptitude_trait_against}{TRAIT} (against)").SetTextVariable("TRAIT", heroes?.TraitName(t.Trait) ?? t.Trait).ToString()
                : heroes?.TraitName(t.Trait) ?? t.Trait));
            AptitudeText = (post.SecondSkill == null
                    ? new TextObject("{=loa_camp_screen_post_skill}Aptitude comes from {SKILL}.").SetTextVariable("SKILL", heroes?.SkillName(post.Skill) ?? post.Skill)
                    : new TextObject("{=loa_camp_screen_post_skills}Aptitude comes from {SKILL}, then {SECOND}.")
                        .SetTextVariable("SKILL", heroes?.SkillName(post.Skill) ?? post.Skill)
                        .SetTextVariable("SECOND", heroes?.SkillName(post.SecondSkill) ?? post.SecondSkill)).ToString()
                + (traits.Length == 0 ? string.Empty : " " + new TextObject("{=loa_camp_screen_post_traits}Traits: {TRAITS}.").SetTextVariable("TRAITS", traits).ToString());

            var open = camp.IsPostOpen(post);
            IsClosed = !open;
            LearnsText = open && camp.OfficersApply ? CampTexts.OfficerLessons(post, camp) : string.Empty;
            ClosedText = open ? string.Empty : CampTexts.PostOpener(post, camp).ToString();

            var hero = camp.OfficerOf(post.Id);
            ShowRemove = hero != null;
            CanRemove = blocked == null && hero != null;
            RemoveText = new TextObject("{=loa_camp_screen_post_remove}Dismiss").ToString();
            RemoveHint = Hint(blocked ?? new TextObject("{=loa_camp_screen_post_remove_tip}Empties the post. The hero stays in your party.").ToString());
            ShowMessenger = post.SendsMessages;
            var messageBlocked = ShowMessenger ? screen.MessengerBlock(post, camp) : null;
            CanSendMessage = ShowMessenger && messageBlocked == null;
            MessageHint = Hint(messageBlocked ?? new TextObject("{=loa_messenger_tip}Choose a notable and open a conversation with them.").ToString());

            CandidatesHeaderText = new TextObject("{=loa_camp_screen_post_candidates}Who could serve").ToString();
            foreach (var candidate in camp.Candidates(post))
            {
                Candidates.Add(new CampCandidateVM(screen, post, candidate, camp, open, blocked));
            }

            HasCandidates = Candidates.Count > 0;
            NoCandidatesText = new TextObject("{=loa_camp_screen_post_no_candidates}No companion or family member in your party can serve. Heroes who join your party can.").ToString();
        }

        [DataSourceProperty] public string TitleText { get; }
        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string DescriptionText { get; }
        [DataSourceProperty] public string RangeText { get; }
        [DataSourceProperty] public string AptitudeText { get; }
        [DataSourceProperty] public string LearnsText { get; }
        [DataSourceProperty] public bool IsClosed { get; }
        [DataSourceProperty] public string ClosedText { get; }
        [DataSourceProperty] public bool ShowRemove { get; }
        [DataSourceProperty] public bool CanRemove { get; }
        [DataSourceProperty] public string RemoveText { get; }
        [DataSourceProperty] public HintViewModel RemoveHint { get; }
        [DataSourceProperty] public bool ShowMessenger { get; }
        [DataSourceProperty] public bool CanSendMessage { get; }
        [DataSourceProperty] public string SendMessageText => new TextObject("{=loa_messenger_send}Send message").ToString();
        [DataSourceProperty] public HintViewModel MessageHint { get; }
        [DataSourceProperty] public string CandidatesHeaderText { get; }
        [DataSourceProperty] public MBBindingList<CampCandidateVM> Candidates { get; } = new MBBindingList<CampCandidateVM>();
        [DataSourceProperty] public bool HasCandidates { get; }
        [DataSourceProperty] public string NoCandidatesText { get; }
        [DataSourceProperty] public HintViewModel CloseHint => Hint(new TextObject("{=loa_camp_screen_close}Close").ToString());

        public void ExecuteRemove()
        {
            var id = _id;
            _screen.Act(() => CampUpgradeMenu.RemoveOfficer(id));
        }

        public void ExecuteClose() => _screen.ClosePost();

        public void ExecuteSendMessage() => _screen.SendMessage(_id);
    }

    /// <summary>One hero who could hold a post: portrait, name, aptitude and its step, the bonus they would give, and Appoint.</summary>
    public sealed class CampCandidateVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string _postId;
        private readonly string _heroId;

        public CampCandidateVM(CampScreenVM screen, CampOfficerTemplate post, OfficerCandidate candidate, CampService camp, bool open, string? blocked)
        {
            _screen = screen;
            _postId = post.Id;
            _heroId = candidate.HeroId;
            var code = CampaignPartyHeroes.CodeOf(candidate.HeroId);
            Image = code == null ? null : new CharacterImageIdentifierVM(code);
            NameText = camp.Heroes?.NameOf(candidate.HeroId) ?? candidate.HeroId;
            AptitudeText = candidate.Aptitude.Total.ToString();
            StepText = CampTexts.StepName(candidate.Aptitude.Step);
            BonusText = CampTexts.OfficerEffects(post, candidate.Aptitude.Total);
            IsHolder = candidate.PostHeld == post.Id;
            var held = candidate.PostHeld == null || IsHolder ? null : camp.FindOfficer(candidate.PostHeld);
            HeldText = IsHolder
                ? new TextObject("{=loa_camp_screen_candidate_holder}Holds this post").ToString()
                : held != null
                    ? new TextObject("{=loa_camp_screen_candidate_held}Now {POST}").SetTextVariable("POST", CampTexts.NameOf(held)).ToString()
                    : string.Empty;
            ShowAssign = !IsHolder;
            var failure = camp.WhyNotAssign(post.Id, candidate.HeroId);
            CanAssign = blocked == null && open && failure == CampFailure.None;
            AssignText = new TextObject("{=loa_camp_screen_candidate_assign}Appoint").ToString();
            AssignHint = Hint(blocked
                ?? (failure != CampFailure.None
                    ? CampTexts.OfficerFailure(failure, post, camp).ToString()
                    : held != null
                        ? new TextObject("{=loa_camp_screen_candidate_move}Moves them from {POST}, which is left empty.").SetTextVariable("POST", CampTexts.NameOf(held)).ToString()
                        : new TextObject("{=loa_camp_screen_candidate_assign_tip}Puts them in the post.").ToString()));
            ItemHint = Hint(CampTexts.AptitudeBreakdown(post, candidate.HeroId, camp));
        }

        [DataSourceProperty] public CharacterImageIdentifierVM? Image { get; }
        [DataSourceProperty] public bool HasImage => Image != null;
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string AptitudeText { get; }
        [DataSourceProperty] public string StepText { get; }
        [DataSourceProperty] public string BonusText { get; }
        [DataSourceProperty] public string HeldText { get; }
        [DataSourceProperty] public bool IsHolder { get; }
        [DataSourceProperty] public bool ShowAssign { get; }
        [DataSourceProperty] public bool CanAssign { get; }
        [DataSourceProperty] public string AssignText { get; }
        [DataSourceProperty] public HintViewModel AssignHint { get; }

        /// <summary>The aptitude breakdown: each skill and trait and the points it gives.</summary>
        [DataSourceProperty] public HintViewModel ItemHint { get; }

        public void ExecuteAssign()
        {
            var post = _postId;
            var hero = _heroId;
            _screen.Act(() => CampUpgradeMenu.AssignOfficer(post, hero));
        }
    }

    /// <summary>
    /// One band in the company: grow and shrink arrows, the portrait with its size level against the unit cap, the
    /// name and strength, the bonuses that bear on it, and disband and refill on the right.
    /// </summary>
    public sealed class CampBandVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string _troopId;

        public CampBandVM(CampScreenVM screen, Band band, int gold, bool provisions, string? blocked)
        {
            _screen = screen;
            Number = band.Number;
            _troopId = band.TroopId;
            var code = CampaignTroops.CodeOf(band.TroopId);
            Image = code == null ? null : new CharacterImageIdentifierVM(code);
            NameText = BandTexts.NameOf(band);
            var troop = LoaServices.Troops.GetTroop(band.TroopId);
            TierIcon = TierIconOf(troop?.Tier ?? 0);
            StrengthText = new TextObject("{=loa_camp_screen_band_strength}{CURRENT} of {FULL} men").SetTextVariable("CURRENT", band.Current).SetTextVariable("FULL", band.FullSize).ToString();

            var service = LoaServices.Bands;
            var goldQuote = service.QuoteRefill(band, RefillPayment.Gold);
            CanRefillGold = blocked == null && !band.IsFull && gold >= goldQuote.Total;
            RefillGoldText = band.IsFull
                ? new TextObject("{=loa_camp_screen_full}Full").ToString()
                : new TextObject("{=loa_camp_screen_refill_band}Refill {COST}{GOLD_ICON}").SetTextVariable("COST", goldQuote.Total).SetTextVariable("GOLD_ICON", BandTexts.GoldIcon).ToString();
            RefillGoldHint = Hint(blocked ?? (band.IsFull ? BandTexts.Failure(BandFailure.AlreadyFull).ToString() : BandTexts.PriceSummary(goldQuote).ToString()));

            ShowProvisions = provisions && !band.IsFull;
            if (ShowProvisions)
            {
                var provisionQuote = service.QuoteRefill(band, RefillPayment.Provisions);
                CanRefillProvisions = blocked == null && LoaServices.ProvisionStore.Whole >= provisionQuote.Total;
                RefillProvisionsText = new TextObject("{=loa_camp_screen_refill_band_provisions}{COST}{ICON}").SetTextVariable("COST", provisionQuote.Total).SetTextVariable("ICON", BandTexts.ProvisionsIcon).ToString();
                RefillProvisionsHint = Hint(blocked ?? BandTexts.PriceSummary(provisionQuote, inProvisions: true).ToString());
            }
            else
            {
                RefillProvisionsText = string.Empty;
                RefillProvisionsHint = new HintViewModel();
            }

            var maxSize = service.MaxSizeOf(band);
            var unitCap = service.UnitCap;
            LevelText = new TextObject("{=loa_camp_screen_band_level}{LEVEL}/{CAP}").SetTextVariable("LEVEL", band.SizeLevel).SetTextVariable("CAP", unitCap).ToString();
            TroopTreeHint = Hint(new TextObject("{=loa_camp_band_troop_tree}Open the troop tree").ToString()
                + "\n" + BandTexts.SizeLine(band, maxSize, unitCap)
                + "\n" + BandTexts.BondLine(band));
            var canGrowInSize = service.CanGrowInSize(band);
            var growQuote = canGrowInSize ? service.QuoteGrow(band) : null;
            CanGrow = blocked == null && growQuote != null && gold >= growQuote.Total;
            GrowHint = Hint(blocked ?? BandTexts.GrowHint(band, maxSize, unitCap, service.UnitCapBreakdown, growQuote).ToString());
            var canShrink = service.CanShrink(band);
            CanShrink = blocked == null && canShrink;
            ShrinkHint = Hint(blocked ?? (canShrink
                ? new TextObject("{=loa_camp_screen_shrink_tip}Shrink the band by {STEP} men, to {NEXT}. Men above that leave the company; the growth fee is not paid back.")
                    .SetTextVariable("STEP", band.BaseSize).SetTextVariable("NEXT", band.FullSize - band.BaseSize).ToString()
                : BandTexts.Failure(BandFailure.AtBaseSize).ToString()));

            Bonuses = new MBBindingList<CampBonusVM>();
            foreach (var bonus in BandBonuses.For(LoaServices.Modifiers, troop, BandBond.NeverWalksOut(band)))
            {
                Bonuses.Add(new CampBonusVM(bonus));
            }

            NoBonusesText = new TextObject("{=loa_camp_screen_no_bonuses}No bonuses yet.").ToString();

            var promotions = LoaServices.Promotion.OptionsFor(band);
            var firstOption = promotions.OrderBy(o => o.XpNeeded).FirstOrDefault();
            ShowPromote = promotions.Count > 0;
            CanPromote = blocked == null && promotions.Any(o => o.CanPromote);
            PoolText = BandTexts.PoolLine(firstOption);
            PromoteText = new TextObject("{=loa_camp_screen_promote}Promote").ToString();
            PromoteHint = Hint(blocked ?? (promotions.Count == 0
                ? BandTexts.Failure(BandFailure.NoPromotion).ToString()
                : new TextObject("{=loa_camp_screen_promote_tip}The band's men share one pool of experience. When it holds what every man needs, the whole band can move up a rank for gold and Prestige, once it has also fought enough battles at its rank.").ToString()
                    + "\n" + BandTexts.BondLine(band)
                    + "\n" + string.Join("\n", promotions.Select(BandTexts.PromotionLine))));

            CanDisband = blocked == null;
            DisbandText = new TextObject("{=loa_camp_disband_pick}Disband").ToString();
            DisbandHint = Hint(blocked ?? new TextObject("{=loa_camp_screen_disband_tip}Send this band away. You are asked first.").ToString());
        }

        public int Number { get; }

        /// <summary>
        /// The game's troop tier icon sprite, as the recruit screen shows it (CampaignUIHelper.GetCharacterTierData,
        /// refs/1.5.7: "General\TroopTierIcons\icon_tier_" + tier, tiers 1 to 7), or empty.
        /// </summary>
        internal static string TierIconOf(int tier) => tier >= 1 && tier <= 7 ? "General\\TroopTierIcons\\icon_tier_" + tier : string.Empty;

        [DataSourceProperty] public CharacterImageIdentifierVM? Image { get; }
        [DataSourceProperty] public bool HasImage => Image != null;
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string TierIcon { get; }
        [DataSourceProperty] public bool HasTierIcon => TierIcon.Length > 0;
        [DataSourceProperty] public string StrengthText { get; }
        [DataSourceProperty] public bool CanRefillGold { get; }
        [DataSourceProperty] public string RefillGoldText { get; }
        [DataSourceProperty] public HintViewModel RefillGoldHint { get; }
        [DataSourceProperty] public bool ShowProvisions { get; }
        [DataSourceProperty] public bool CanRefillProvisions { get; }
        [DataSourceProperty] public string RefillProvisionsText { get; }
        [DataSourceProperty] public HintViewModel RefillProvisionsHint { get; }

        /// <summary>The size level against the unit cap, "1/2", on the portrait.</summary>
        [DataSourceProperty] public string LevelText { get; }
        [DataSourceProperty] public HintViewModel TroopTreeHint { get; }
        [DataSourceProperty] public bool CanGrow { get; }
        [DataSourceProperty] public HintViewModel GrowHint { get; }
        [DataSourceProperty] public bool CanShrink { get; }
        [DataSourceProperty] public HintViewModel ShrinkHint { get; }
        [DataSourceProperty] public MBBindingList<CampBonusVM> Bonuses { get; }
        [DataSourceProperty] public bool HasBonuses => Bonuses.Count > 0;
        [DataSourceProperty] public string NoBonusesText { get; }
        [DataSourceProperty] public bool ShowPromote { get; }
        [DataSourceProperty] public bool CanPromote { get; }
        [DataSourceProperty] public string PoolText { get; }
        [DataSourceProperty] public string PromoteText { get; }
        [DataSourceProperty] public HintViewModel PromoteHint { get; }
        [DataSourceProperty] public bool CanDisband { get; }
        [DataSourceProperty] public string DisbandText { get; }
        [DataSourceProperty] public HintViewModel DisbandHint { get; }

        public void ExecuteOpenTroopTree() => CampMenu.Guard(() => CampaignTroops.OpenTroopTree(_troopId));

        public void ExecuteRefillGold() => _screen.Act(() => CampMenu.RefillBand(Number, RefillPayment.Gold));

        public void ExecuteRefillProvisions() => _screen.Act(() => CampMenu.RefillBand(Number, RefillPayment.Provisions));

        public void ExecutePromote()
        {
            if (_screen.Blocked == null)
            {
                CampMenu.Guard(() => CampMenu.PromoteBand(Number, _screen.Refresh));
            }
        }

        public void ExecuteGrow() => _screen.Act(() => CampMenu.GrowBand(Number));

        public void ExecuteShrink() => _screen.Act(() => CampMenu.ShrinkBand(Number));

        public void ExecuteDisband()
        {
            if (_screen.Blocked == null)
            {
                CampMenu.Guard(() => CampMenu.ConfirmDisband(Number, _screen.Refresh));
            }
        }
    }

    /// <summary>One bonus in a band's list: its icon, value and stat, green if it helps and red if it hurts; the hint names its source.</summary>
    public sealed class CampBonusVM : LoaViewModel
    {
        public CampBonusVM(BandBonus bonus)
        {
            Text = new TextObject("{=loa_camp_screen_bonus}{ICON} {VALUE} {STAT}")
                .SetTextVariable("ICON", "<img src=\"" + bonus.Icon + "\" extend=\"4\">")
                .SetTextVariable("VALUE", bonus.ValueText)
                .SetTextVariable("STAT", CampTexts.StatName(bonus.Stat)).ToString();
            IsGood = bonus.IsGood;
            ItemHint = Hint(string.Join("\n", bonus.Sources.Select(modifier =>
                new TextObject("{=loa_camp_screen_bonus_source_value}{SOURCE} {VALUE}")
                    .SetTextVariable("SOURCE", string.IsNullOrEmpty(modifier.SourceName) ? modifier.SourceId : new TextObject(modifier.SourceName).ToString())
                    .SetTextVariable("VALUE", BandBonus.Format(modifier.Kind, modifier.Value)).ToString())));
        }

        [DataSourceProperty] public string Text { get; }
        [DataSourceProperty] public bool IsGood { get; }
        [DataSourceProperty] public HintViewModel ItemHint { get; }
    }

    /// <summary>One band on offer: portrait, name, tier, size, price and a recruit button.</summary>
    public sealed class CampRecruitVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string _templateId;

        public CampRecruitVM(CampScreenVM screen, RecruitChoice choice, string? blocked)
        {
            _screen = screen;
            _templateId = choice.Template.Id;
            var code = CampaignTroops.CodeOf(choice.Template.TroopId);
            Image = code == null ? null : new CharacterImageIdentifierVM(code);
            NameText = BandTexts.NameOf(choice.Template.Id, choice.Template.TroopId);
            DetailText = new TextObject("{=loa_camp_screen_recruit_size}x{MEN}").SetTextVariable("MEN", choice.Template.Size).ToString();
            TierIcon = CampBandVM.TierIconOf(choice.Troop.Tier);
            CanRecruit = blocked == null && choice.CanRecruit;
            RecruitText = new TextObject("{=loa_camp_screen_recruit_price}{PRICE}{GOLD_ICON}")
                .SetTextVariable("PRICE", choice.Quote.Total).SetTextVariable("GOLD_ICON", BandTexts.GoldIcon).ToString();
            RecruitHint = Hint(blocked ?? BandTexts.ChoiceHint(choice).ToString());
        }

        [DataSourceProperty] public CharacterImageIdentifierVM? Image { get; }
        [DataSourceProperty] public bool HasImage => Image != null;
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string DetailText { get; }
        [DataSourceProperty] public string TierIcon { get; }
        [DataSourceProperty] public bool HasTierIcon => TierIcon.Length > 0;
        [DataSourceProperty] public bool CanRecruit { get; }
        [DataSourceProperty] public bool IsDimmed => !CanRecruit;
        [DataSourceProperty] public string RecruitText { get; }
        [DataSourceProperty] public HintViewModel RecruitHint { get; }

        public void ExecuteRecruit() => _screen.Act(() => CampMenu.RecruitBand(_templateId));
    }

    /// <summary>
    /// One purpose card: its icon, name and description, then what it gives and the contracts it favours side by
    /// side, whether it is the company's now, and a choose button.
    /// </summary>
    public sealed class CampPurposeVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private bool _isSelected;

        public CampPurposeVM(CampScreenVM screen, CampPurposeTemplate purpose, CampService camp, string? blocked)
        {
            _screen = screen;
            Id = purpose.Id;
            IsCurrent = camp.State.PurposeId == purpose.Id;
            NameText = CampTexts.NameOf(purpose);
            Art = CampArt.Of(purpose);
            DescriptionText = purpose.Description == null ? string.Empty : new TextObject(purpose.Description).ToString();
            BonusHeaderText = new TextObject("{=loa_camp_screen_purpose_bonus}Bonus").ToString();
            BonusText = purpose.Upcoming
                ? new TextObject("{=loa_camp_purpose_upcoming}No bonus yet.").ToString()
                : string.Join("\n", purpose.Modifiers.Select(m => CampTexts.Effects(new[] { m }))
                    .Concat(purpose.OpensBands.Select(b => CampTexts.OpensBands(b).ToString())));
            FavoursHeaderText = new TextObject("{=loa_camp_screen_purpose_contract_likelihood}Contract likelihood").ToString();
            FavoursText = purpose.Contracts == null
                ? new TextObject("{=loa_camp_purpose_no_preferred_contracts}No contract preferences.").ToString()
                : new TextObject("{=loa_camp_purpose_contract_likelihood_detail}More likely: {JOBS}. These jobs get up to {WEIGHT}× the daily posting chance and {WEIGHT}× the selection weight. Other eligible contracts can still appear.")
                    .SetTextVariable("JOBS", new TextObject(purpose.Contracts))
                    .SetTextVariable("WEIGHT", LOA.Systems.Contracts.ContractService.PurposeWeightFactor).ToString();
            HasFavours = true;
            CanChoose = blocked == null && camp.WhyNotPurpose(purpose.Id) == CampFailure.None;
            CurrentText = new TextObject("{=loa_camp_screen_purpose_current}Chosen").ToString();
            ChooseText = IsCurrent
                ? CurrentText
                : new TextObject("{=loa_camp_purpose_confirm}Choose").ToString();
            var failure = camp.WhyNotPurpose(purpose.Id);
            ChooseHint = Hint(blocked
                ?? (IsCurrent
                    ? new TextObject("{=loa_camp_screen_purpose_is_current}This is your company's purpose.").ToString()
                    : failure == CampFailure.None
                        ? CampTexts.PurposeOption(camp).ToString()
                        : CampTexts.PurposeFailure(failure, camp).ToString()));
        }

        internal string Id { get; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value, nameof(IsSelected)); }
        [DataSourceProperty] public string CurrentText { get; }
        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string DescriptionText { get; }
        [DataSourceProperty] public string BonusHeaderText { get; }
        [DataSourceProperty] public string BonusText { get; }
        [DataSourceProperty] public string FavoursHeaderText { get; }
        [DataSourceProperty] public string FavoursText { get; }
        [DataSourceProperty] public bool HasFavours { get; }
        [DataSourceProperty] public bool IsCurrent { get; }
        [DataSourceProperty] public bool CanChoose { get; }
        [DataSourceProperty] public string ChooseText { get; }
        [DataSourceProperty] public HintViewModel ChooseHint { get; }

        public void ExecuteSelect() => _screen.SelectPurpose(this);
        public void ExecuteClose() => _screen.SelectPurpose(null);

        public void ExecuteChoose()
        {
            if (CanChoose && _screen.Blocked == null)
            {
                CampMenu.Guard(() => CampUpgradeMenu.ConfirmPurpose(Id, _screen.Refresh));
            }
        }
    }
}
