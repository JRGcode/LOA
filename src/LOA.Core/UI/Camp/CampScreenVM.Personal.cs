using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Artifacts;
using LOA.Systems.Bands;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.UI.Camp
{
    /// <summary>
    /// C14: the camp screen's Artifacts tab. Artifacts are the adventurer's own, not the camp's, so the tab works
    /// for anyone with Artifacts on, in a town too (repairs need one), and only a battle, a siege or captivity greys
    /// its buttons out (<see cref="CampScreenView.WhyPersonalBlocked"/>). Every button calls the same service call
    /// the console commands use and tells the player what happened. (The Paths tab was removed with Paths; it can
    /// be restored from commit ec3918b.)
    /// </summary>
    public sealed partial class CampScreenVM
    {
        private const int ArtifactsTab = 4;

        private readonly Func<string?> _personalBlocked;
        private string? _selectedArtifact;
        private bool _artifactsOn;
        private string _artifactsText = string.Empty;
        private MBBindingList<CampArtifactSlotVM> _personalSlots = new MBBindingList<CampArtifactSlotVM>();
        private MBBindingList<CampArtifactSlotVM> _campSlots = new MBBindingList<CampArtifactSlotVM>();
        private MBBindingList<CampArtifactVM> _ownedArtifacts = new MBBindingList<CampArtifactVM>();
        private bool _hasArtifacts;
        private CampArtifactDetailVM? _artifactDetail;
        private bool _hasArtifactDetail;
        private bool _showRepairAll;
        private bool _canRepairAll;
        private string _repairAllText = string.Empty;
        private HintViewModel? _repairAllHint;
        private MBBindingList<CampCommissionRequestVM> _commissionRequests = new MBBindingList<CampCommissionRequestVM>();

        // ---- Tabs and fixed labels ----

        [DataSourceProperty] public bool IsArtifactsTab => _tab == ArtifactsTab;
        [DataSourceProperty] public string ArtifactsTabText => new TextObject("{=loa_camp_screen_tab_artifacts}Artifacts").ToString();
        [DataSourceProperty] public HintViewModel ArtifactsTabHint => Hint(ArtifactsTabText);
        [DataSourceProperty] public string ArtifactsTabArt => CampArt.TabArtifacts;
        [DataSourceProperty] public string ArtifactsHeaderText => new TextObject("{=loa_camp_screen_artifacts_header}Artifacts").ToString();
        [DataSourceProperty] public string PersonalSlotsText => new TextObject("{=loa_camp_screen_artifacts_personal}Carried").ToString();
        [DataSourceProperty] public string ArtifactSilhouetteArt
        {
            get
            {
                var path = LoaServices.Content?.ArtifactSilhouetteArt;
                return path != null && LoaArtCache.Exists(path) ? path : "LOA/LoaArt/artifact/equipment_silhouette";
            }
        }
        [DataSourceProperty] public string CampSlotsText => new TextObject("{=loa_camp_screen_artifacts_camp}In camp").ToString();
        [DataSourceProperty] public string OwnedHeaderText => new TextObject("{=loa_camp_screen_artifacts_owned}Every artifact you own").ToString();
        [DataSourceProperty] public string NoArtifactsText => new TextObject("{=loa_camp_screen_artifacts_none}You own no artifacts yet. Rewards, contracts and the loot of bandit camps can give them.").ToString();
        [DataSourceProperty] public string PickArtifactText => new TextObject("{=loa_camp_screen_artifacts_pick}Choose an artifact to see its bonuses, its wear and its story.").ToString();
        [DataSourceProperty] public string ArtifactsOffText => new TextObject("{=loa_camp_screen_artifacts_off}Artifacts are switched off in Mod Options.").ToString();

        public void ExecuteShowArtifacts() => ShowTab(ArtifactsTab);

        // ---- Artifacts tab ----

        [DataSourceProperty] public bool ArtifactsOn { get => _artifactsOn; set => Set(ref _artifactsOn, value, nameof(ArtifactsOn)); }
        [DataSourceProperty] public string ArtifactsText { get => _artifactsText; set => Set(ref _artifactsText, value, nameof(ArtifactsText)); }
        [DataSourceProperty] public MBBindingList<CampArtifactSlotVM> PersonalSlots { get => _personalSlots; set => Set(ref _personalSlots, value, nameof(PersonalSlots)); }
        [DataSourceProperty] public MBBindingList<CampArtifactSlotVM> CampSlots { get => _campSlots; set => Set(ref _campSlots, value, nameof(CampSlots)); }
        [DataSourceProperty] public MBBindingList<CampArtifactVM> OwnedArtifacts { get => _ownedArtifacts; set => Set(ref _ownedArtifacts, value, nameof(OwnedArtifacts)); }
        [DataSourceProperty] public bool HasArtifacts { get => _hasArtifacts; set => Set(ref _hasArtifacts, value, nameof(HasArtifacts)); }
        [DataSourceProperty] public CampArtifactDetailVM? ArtifactDetail { get => _artifactDetail; set => Set(ref _artifactDetail, value, nameof(ArtifactDetail)); }
        [DataSourceProperty] public bool HasArtifactDetail { get => _hasArtifactDetail; set => Set(ref _hasArtifactDetail, value, nameof(HasArtifactDetail)); }
        [DataSourceProperty] public MBBindingList<CampCommissionRequestVM> CommissionRequests { get => _commissionRequests; set => Set(ref _commissionRequests, value, nameof(CommissionRequests)); }
        [DataSourceProperty] public bool CommissionsOn => ArtifactCommissions.Enabled;
        [DataSourceProperty] public bool HasCommissionRequests => CommissionRequests.Count > 0;
        [DataSourceProperty] public string CommissionCountText => CommissionRequests.Count.ToString(CultureInfo.CurrentCulture);
        [DataSourceProperty] public string CommissionHeaderText => new TextObject("{=loa_commission_requests_header}Artifact commissions").ToString();
        [DataSourceProperty] public string NoCommissionRequestsText => new TextObject("{=loa_commission_requests_empty}No commission requests are waiting.").ToString();

        [DataSourceProperty] public bool ShowRepairAll { get => _showRepairAll; set => Set(ref _showRepairAll, value, nameof(ShowRepairAll)); }
        [DataSourceProperty] public bool CanRepairAll { get => _canRepairAll; set => Set(ref _canRepairAll, value, nameof(CanRepairAll)); }
        [DataSourceProperty] public string RepairAllText { get => _repairAllText; set => Set(ref _repairAllText, value, nameof(RepairAllText)); }
        [DataSourceProperty] public HintViewModel? RepairAllHint { get => _repairAllHint; set => Set(ref _repairAllHint, value, nameof(RepairAllHint)); }

        public void ExecuteRepairAll() => ActPersonal(() =>
        {
            var result = LoaServices.Artifacts.RepairAll();
            CampMenu.Message(result.Ok ? ArtifactTexts.RepairedAll(result.Count, result.Gold) : ArtifactTexts.Failure(result.Failure));
        });

        private void RefreshRepairAll(ArtifactService service, string? blocked)
        {
            ShowRepairAll = service.Damaged.Count > 0;
            var cost = service.RepairAllCost();
            var gold = LoaServices.World.MainHeroId is string hero ? LoaServices.World.GetGold(hero) : 0;
            var problem = blocked
                ?? (!(LoaServices.ArtifactWorld?.InTown() ?? false) ? ArtifactTexts.Failure(ArtifactFailure.NotInTown).ToString() : null)
                ?? (gold < cost ? ArtifactTexts.Failure(ArtifactFailure.NotEnoughGold).ToString() : null);
            CanRepairAll = ShowRepairAll && problem == null;
            RepairAllText = new TextObject("{=loa_camp_screen_artifact_repair_all}Repair All {GOLD}{GOLD_ICON}")
                .SetTextVariable("GOLD", cost).SetTextVariable("GOLD_ICON", BandTexts.GoldIcon).ToString();
            RepairAllHint = Hint(problem
                ?? new TextObject("{=loa_camp_screen_artifact_repair_all_tip}The town's smiths restore every damaged artifact you own, stored ones too, for {GOLD} gold.")
                    .SetTextVariable("GOLD", cost).ToString());
        }

        // ---- Actions ----

        /// <summary>Why artifacts can't be changed now, or null.</summary>
        internal string? PersonalBlocked => _personalBlocked() ?? CampScreenView.WhyLandedLocked();

        /// <summary>Like <see cref="PersonalBlocked"/>, but for the one thing a landed lord may still do: give up their holdings.</summary>
        internal string? PersonalBlockedForAbandon => _personalBlocked();

        private bool IsPersonalTab => _tab == ArtifactsTab || _tab == DecisionsTab || _tab == StoriesTab || _tab == IntrigueTab;

        /// <summary>Runs an artifact action if the adventurer is free, then rebuilds the screen.</summary>
        internal void ActPersonal(Action action, bool allowLanded = false)
        {
            var reason = allowLanded ? PersonalBlockedForAbandon : PersonalBlocked;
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

        internal void SelectArtifact(string id)
        {
            _selectedArtifact = id;
            Refresh();
        }

        internal void EquipArtifact(string id, string? position = null)
        {
            ActPersonal(() =>
            {
                var service = LoaServices.Artifacts;
                var result = service.Equip(id, position);
                CampMenu.Message(result.Ok ? ArtifactTexts.Equipped(result.Artifact!, result.Replaced, service) : ArtifactTexts.Failure(result.Failure));
            });
        }

        internal void CloseArtifact()
        {
            _selectedArtifact = null;
            Refresh();
        }

        /// <summary>The red line under the header: the camp's reason on the camp tabs, the adventurer's on Artifacts.</summary>
        private void UpdateBanner()
        {
            if (IsPersonalTab)
            {
                var personal = PersonalBlocked;
                IsBlocked = personal != null;
                var landed = CampScreenView.WhyLandedLocked() != null && PersonalBlockedForAbandon == null;
                BlockedText = personal == null || _tab == StoriesTab ? string.Empty
                    : landed ? new TextObject("{=loa_camp_screen_personal_landed_locked}You are sworn to a lord's duties, so decisions, secrets and artifacts are locked. Only giving up your holdings can still be decided, from the Decisions tab.").ToString()
                    : _tab == DecisionsTab ? new TextObject("{=loa_camp_screen_personal_blocked_decisions}Decisions can't be taken now: {REASON}").SetTextVariable("REASON", personal).ToString()
                    : _tab == IntrigueTab ? new TextObject("{=loa_camp_screen_personal_blocked_intrigue}Secrets can't be used now: {REASON}").SetTextVariable("REASON", personal).ToString()
                    : new TextObject("{=loa_camp_screen_personal_blocked_artifacts}Artifacts can't be changed now: {REASON}").SetTextVariable("REASON", personal).ToString();
                IsBlocked = BlockedText.Length > 0;
                return;
            }

            var blocked = Blocked;
            IsBlocked = blocked != null;
            if (blocked == CampMenu.NotAdventurer)
            {
                // A vassal (landed or not) or a ruler: the camp is kept for show, at a quarter of its bonuses.
                BlockedText = new TextObject("{=loa_camp_screen_landed}You are sworn to a lord's duties, so the camp stands as it is: its bonuses hold at a quarter and nothing can be built or changed. Give up your holdings from the Decisions tab to take to the road, and the camp works whole again.").ToString();
                return;
            }

            BlockedText = blocked == null ? string.Empty : new TextObject("{=loa_camp_screen_blocked}The camp can't be worked on now: {REASON}").SetTextVariable("REASON", blocked).ToString();
        }

        private void RefreshArtifacts()
        {
            var service = LoaServices.Artifacts;
            var blocked = PersonalBlocked;
            ArtifactsOn = service.Enabled;
            var owned = service.Owned;
            var text = new TextObject("{=loa_camp_screen_artifacts_count}{OWNED} owned, {EQUIPPED} equipped. Equipped artifacts give their bonuses and wear with use; a town's smiths repair them.")
                .SetTextVariable("OWNED", owned.Count)
                .SetTextVariable("EQUIPPED", owned.Count(a => a.Equipped)).ToString();
            var fame = service.DailyPrestige;
            if (service.Enabled && fame > 0f)
            {
                text += " " + new TextObject("{=loa_camp_screen_artifacts_fame_equipped}Your equipped famed artifacts bring {PRESTIGE} Prestige a day.")
                    .SetTextVariable("PRESTIGE", fame.ToString("0.##", CultureInfo.InvariantCulture)).ToString();
            }

            ArtifactsText = text;
            OnPropertyChanged(nameof(ArtifactSilhouetteArt));
            RefreshRepairAll(service, blocked);

            var personal = new MBBindingList<CampArtifactSlotVM>();
            foreach (var slot in ArtifactSlots.CarriedPositions)
            {
                personal.Add(new CampArtifactSlotVM(this, slot, service, _selectedArtifact, blocked == null));
            }

            PersonalSlots = personal;
            var camp = new MBBindingList<CampArtifactSlotVM>();
            foreach (var slot in ArtifactSlots.Camp)
            {
                if (slot == ArtifactSlots.Figurehead && !LOA.Adapters.WarSails.Active && service.InSlot(slot) == null)
                {
                    continue;
                }

                camp.Add(new CampArtifactSlotVM(this, slot, service, _selectedArtifact, blocked == null));
            }

            CampSlots = camp;

            // Equipped first, then by rarity, best first, then newest.
            var list = new MBBindingList<CampArtifactVM>();
            foreach (var artifact in owned.OrderByDescending(a => a.Equipped).ThenByDescending(a => a.Rarity).ThenByDescending(a => a.DayGained))
            {
                list.Add(new CampArtifactVM(this, artifact, service, artifact.Id == _selectedArtifact));
            }

            OwnedArtifacts = list;
            HasArtifacts = list.Count > 0;

            var selected = _selectedArtifact == null ? null : service.Find(_selectedArtifact);
            if (selected == null)
            {
                _selectedArtifact = null;
                ArtifactDetail = null;
            }
            else
            {
                ArtifactDetail = new CampArtifactDetailVM(this, selected, service, blocked);
            }

            HasArtifactDetail = ArtifactDetail != null;

            var requests = new MBBindingList<CampCommissionRequestVM>();
            foreach (var request in ArtifactCommissions.Requests())
            {
                if (ArtifactCommissions.Profile(request) is ArtifactCommissionTemplate profile)
                {
                    requests.Add(new CampCommissionRequestVM(this, request, profile, service));
                }
            }

            CommissionRequests = requests;
            OnPropertyChanged(nameof(HasCommissionRequests));
            OnPropertyChanged(nameof(CommissionCountText));
            OnPropertyChanged(nameof(CommissionsOn));
        }

    }

    public sealed class CampCommissionRequestVM : ViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly ArtifactCommissionRequest _request;

        internal CampCommissionRequestVM(CampScreenVM screen, ArtifactCommissionRequest request, ArtifactCommissionTemplate profile, ArtifactService service)
        {
            _screen = screen;
            _request = request;
            var type = service.FindType(profile.Type);
            Art = type?.Art is string path && LoaArtCache.Exists(path) ? path : CampArt.DefaultArtifact;
            TitleText = new TextObject("{=loa_commission_request_type}{TYPE} · {RARITY}")
                .SetTextVariable("TYPE", new TextObject(type?.Name ?? "{=loa_commission_unknown_type}artifact"))
                .SetTextVariable("RARITY", ArtifactTexts.RarityName(profile.Target)).ToString();
            var traveler = CampaignCommissionName(request);
            TravelerText = new TextObject("{=loa_commission_request_route}{TRAVELER} → {DESTINATION} · {DAYS} days")
                .SetTextVariable("TRAVELER", traveler).SetTextVariable("DESTINATION", new TextObject(profile.Destination))
                .SetTextVariable("DAYS", profile.Days).ToString();
            var expires = Math.Max(0, (int)Math.Ceiling(request.ExpiresDay - LoaServices.Clock.Now));
            ExpiryText = new TextObject("{=loa_commission_request_expires}Expires in {DAYS}d").SetTextVariable("DAYS", expires).ToString();
            FundText = new TextObject("{=loa_commission_request_fund}Fund · {GOLD} gold")
                .SetTextVariable("GOLD", ArtifactExpedition.Quote(profile, request.Skill).ToString("N0", CultureInfo.CurrentCulture)).ToString();
            var blocker = screen.PersonalBlocked is string reason ? new TextObject(reason) : ArtifactCommissions.FundBlocker(request);
            CanFund = blocker == null;
            FundHint = new HintViewModel(blocker ?? new TextObject("{=loa_commission_request_fund_hint}Pay up front and send the traveler. Their choices on the road affect what they find."));
        }

        private static string CampaignCommissionName(ArtifactCommissionRequest request)
        {
            var name = LOA.Adapters.CampaignCommissionHeroes.Name(request.HeroId);
            return request.TavernTownId == null ? name
                : new TextObject("{=loa_commission_request_tavern_traveler}{TRAVELER} of the {TOWN} tavern")
                    .SetTextVariable("TRAVELER", name)
                    .SetTextVariable("TOWN", LOA.Adapters.CampaignCommissionHeroes.TownName(request.TavernTownId)).ToString();
        }

        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string TitleText { get; }
        [DataSourceProperty] public string TravelerText { get; }
        [DataSourceProperty] public string ExpiryText { get; }
        [DataSourceProperty] public string FundText { get; }
        [DataSourceProperty] public string DeclineText => new TextObject("{=loa_commission_decline}Decline").ToString();
        [DataSourceProperty] public bool CanFund { get; }
        [DataSourceProperty] public HintViewModel FundHint { get; }

        public void ExecuteFund() => _screen.ActPersonal(() => ArtifactCommissions.Accept(_request));

        public void ExecuteDecline() => _screen.ActPersonal(() => ArtifactCommissions.Decline(_request));
    }

    /// <summary>
    /// The rarity flags a row shows its name with: one coloured text per rarity, as Gauntlet can't bind a colour.
    /// The colours match <see cref="ArtifactTexts.RarityColor"/>.
    /// </summary>
    internal readonly struct RarityFlags
    {
        public RarityFlags(ArtifactRarity rarity)
        {
            IsCommon = rarity == ArtifactRarity.Common;
            IsMasterwork = rarity == ArtifactRarity.Masterwork;
            IsFamed = rarity == ArtifactRarity.Famed;
            IsIllustrious = rarity == ArtifactRarity.Illustrious;
        }

        public bool IsCommon { get; }
        public bool IsMasterwork { get; }
        public bool IsFamed { get; }
        public bool IsIllustrious { get; }
    }

    /// <summary>One artifact slot: its name, and the artifact in it, if any. Clicking a filled one selects the artifact.</summary>
    public sealed class CampArtifactSlotVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string? _artifactId;
        private readonly string _slot;
        private readonly string? _selectedToEquip;

        internal CampArtifactSlotVM(CampScreenVM screen, string slot, ArtifactService service, string? selectedId, bool canChangeEquipment)
        {
            _screen = screen;
            _slot = slot;
            SlotText = ArtifactTexts.PositionName(slot);
            (SlotX, SlotY) = slot switch
            {
                ArtifactSlots.Helmet => (208, 32),
                ArtifactSlots.Shoulders => (106, 112),
                ArtifactSlots.Armour => (208, 122),
                ArtifactSlots.Regalia => (310, 112),
                ArtifactSlots.Weapon => (54, 201),
                ArtifactSlots.Arms => (362, 201),
                ArtifactSlots.Legs => (208, 248),
                ArtifactSlots.Trinket => (42, 342),
                ArtifactSlots.SecondTrinket => (153, 342),
                ArtifactSlots.ThirdTrinket => (265, 342),
                ArtifactSlots.FourthTrinket => (376, 342),
                _ => (0, 0),
            };
            var artifact = service.InSlot(slot);
            _artifactId = artifact?.Id;
            var selected = selectedId == null ? null : service.Find(selectedId);
            if (selected is { Equipped: false } && service.Enabled && canChangeEquipment
                && (selected.Slot == slot || selected.Slot == ArtifactSlots.Trinket && ArtifactSlots.Trinkets.Contains(slot)))
            {
                _selectedToEquip = selected.Id;
            }
            HasArtifact = artifact != null;
            IsEmpty = artifact == null;
            IsSelected = artifact != null && artifact.Id == selectedId;
            var rarity = new RarityFlags(artifact?.Rarity ?? ArtifactRarity.Common);
            IsCommon = HasArtifact && rarity.IsCommon;
            IsMasterwork = HasArtifact && rarity.IsMasterwork;
            IsFamed = HasArtifact && rarity.IsFamed;
            IsIllustrious = HasArtifact && rarity.IsIllustrious;
            if (artifact == null)
            {
                NameText = new TextObject("{=loa_camp_screen_artifact_slot_empty}Empty").ToString();
                DurabilityText = string.Empty;
                Art = CampArt.DefaultArtifact;
                RingArt = string.Empty;
                ItemHint = Hint(new TextObject("{=loa_camp_screen_artifact_slot_tip}Your {SLOT} slot is empty. Equip an artifact of this kind from the list.")
                    .SetTextVariable("SLOT", SlotText.ToLower(CultureInfo.CurrentCulture)).ToString());
            }
            else
            {
                NameText = service.NameOf(artifact);
                DurabilityText = ArtifactTexts.Durability(artifact);
                IsBroken = artifact.IsBroken;
                Art = CampArt.Of(artifact, service);
                RingArt = CampArt.RingOf(artifact, service, Art);
                ItemHint = Hint(CampArtifactVM.Summary(artifact, service));
            }

            if (CanEquipSelected)
            {
                var action = artifact == null
                    ? new TextObject("{=loa_artifact_slot_equip_selected}Equip {NAME} here.")
                    : new TextObject("{=loa_artifact_slot_swap_selected}Equip {NAME} here and store {OLD}.").SetTextVariable("OLD", service.NameOf(artifact));
                ItemHint = Hint(action.SetTextVariable("NAME", service.NameOf(selected!)).ToString());
            }
        }

        [DataSourceProperty] public float SlotX { get; }
        [DataSourceProperty] public float SlotY { get; }
        [DataSourceProperty] public bool CanEquipSelected => _selectedToEquip != null;
        [DataSourceProperty] public string SlotText { get; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string DurabilityText { get; }
        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string RingArt { get; }
        [DataSourceProperty] public bool HasRing => RingArt.Length > 0;
        [DataSourceProperty] public bool HasArtifact { get; }
        [DataSourceProperty] public bool IsEmpty { get; }
        [DataSourceProperty] public bool IsBroken { get; }
        [DataSourceProperty] public bool IsSelected { get; }
        [DataSourceProperty] public bool IsCommon { get; }
        [DataSourceProperty] public bool IsMasterwork { get; }
        [DataSourceProperty] public bool IsFamed { get; }
        [DataSourceProperty] public bool IsIllustrious { get; }
        [DataSourceProperty] public HintViewModel ItemHint { get; }

        public void ExecuteSelect()
        {
            if (_selectedToEquip != null)
            {
                _screen.EquipArtifact(_selectedToEquip, _slot);
            }
            else if (_artifactId != null)
            {
                _screen.SelectArtifact(_artifactId);
            }
        }
    }

    /// <summary>One owned artifact in the list: art, name in its rarity's colour, rarity and slot, durability.</summary>
    public sealed class CampArtifactVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string _id;

        internal CampArtifactVM(CampScreenVM screen, ArtifactInstance artifact, ArtifactService service, bool selected)
        {
            _screen = screen;
            _id = artifact.Id;
            IsSelected = selected;
            Art = CampArt.Of(artifact, service);
            RingArt = CampArt.RingOf(artifact, service, Art);
            NameText = service.NameOf(artifact);
            InfoText = Info(artifact);
            DurabilityText = ArtifactTexts.Durability(artifact);
            IsBroken = artifact.IsBroken;
            IsEquipped = artifact.Equipped;
            EquippedText = new TextObject("{=loa_camp_screen_artifact_equipped}Equipped").ToString();
            var rarity = new RarityFlags(artifact.Rarity);
            IsCommon = rarity.IsCommon;
            IsMasterwork = rarity.IsMasterwork;
            IsFamed = rarity.IsFamed;
            IsIllustrious = rarity.IsIllustrious;
            ItemHint = Hint(Summary(artifact, service));
        }

        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string RingArt { get; }
        [DataSourceProperty] public bool HasRing => RingArt.Length > 0;
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string InfoText { get; }
        [DataSourceProperty] public string DurabilityText { get; }
        [DataSourceProperty] public bool IsBroken { get; }
        [DataSourceProperty] public bool IsEquipped { get; }
        [DataSourceProperty] public string EquippedText { get; }
        [DataSourceProperty] public bool IsSelected { get; }
        [DataSourceProperty] public bool IsCommon { get; }
        [DataSourceProperty] public bool IsMasterwork { get; }
        [DataSourceProperty] public bool IsFamed { get; }
        [DataSourceProperty] public bool IsIllustrious { get; }
        [DataSourceProperty] public HintViewModel ItemHint { get; }

        public void ExecuteSelect() => _screen.SelectArtifact(_id);

        /// <summary>"Masterwork helmet".</summary>
        internal static string Info(ArtifactInstance artifact) =>
            new TextObject("{=loa_camp_screen_artifact_info}{RARITY} {SLOT}")
                .SetTextVariable("RARITY", ArtifactTexts.RarityName(artifact.Rarity))
                .SetTextVariable("SLOT", (artifact.Equipped ? ArtifactTexts.PositionName(artifact.EquippedSlot) : ArtifactTexts.SlotName(artifact.Slot))
                    .ToLower(CultureInfo.CurrentCulture)).ToString();

        /// <summary>The hover text: name, rarity and slot, bonuses and durability.</summary>
        internal static string Summary(ArtifactInstance artifact, ArtifactService service)
        {
            var bonuses = ArtifactTexts.Bonuses(ArtifactService.BonusesOf(artifact));
            return service.NameOf(artifact) + "\n" + Info(artifact)
                + (bonuses.Length == 0 ? string.Empty : "\n" + bonuses)
                + "\n" + new TextObject("{=loa_camp_screen_artifact_durability}Durability: {VALUE}").SetTextVariable("VALUE", ArtifactTexts.Durability(artifact)).ToString();
        }
    }

    /// <summary>
    /// The Artifacts tab's right panel: the chosen artifact's art, name, bonuses, wear, fame and story, with Equip
    /// or Store, and Repair when it is worn.
    /// </summary>
    public sealed class CampArtifactDetailVM : LoaViewModel
    {
        private const int HistoryLines = 8;

        private readonly CampScreenVM _screen;
        private readonly string _id;
        private readonly int _price;
        private readonly string _name;

        internal CampArtifactDetailVM(CampScreenVM screen, ArtifactInstance artifact, ArtifactService service, string? blocked)
        {
            _screen = screen;
            _id = artifact.Id;
            Art = CampArt.Of(artifact, service);
            RingArt = CampArt.RingOf(artifact, service, Art);
            NameText = service.NameOf(artifact);
            InfoText = CampArtifactVM.Info(artifact) + (artifact.Equipped
                ? new TextObject("{=loa_camp_screen_artifact_info_equipped}, equipped").ToString()
                : new TextObject("{=loa_camp_screen_artifact_info_stored}, in storage").ToString());
            var rarity = new RarityFlags(artifact.Rarity);
            IsCommon = rarity.IsCommon;
            IsMasterwork = rarity.IsMasterwork;
            IsFamed = rarity.IsFamed;
            IsIllustrious = rarity.IsIllustrious;
            DescriptionText = ArtifactTexts.Description(artifact, service);

            BonusHeaderText = new TextObject("{=loa_camp_screen_artifact_bonuses}While equipped").ToString();
            var bonuses = ArtifactTexts.Bonuses(ArtifactService.BonusesOf(artifact));
            BonusText = bonuses.Length == 0 ? new TextObject("{=loa_camp_screen_artifact_no_bonuses}No bonuses.").ToString() : bonuses;
            DurabilityText = new TextObject("{=loa_camp_screen_artifact_durability}Durability: {VALUE}").SetTextVariable("VALUE", ArtifactTexts.Durability(artifact)).ToString();
            ServiceLifeText = ArtifactTexts.ServiceLife(artifact, service);
            IsBroken = artifact.IsBroken;
            BrokenText = new TextObject("{=loa_camp_screen_artifact_broken}It is broken and gives nothing until a town's smiths repair it.").ToString();
            var fame = ArtifactRarities.Fame(artifact.Rarity);
            HasFame = fame > 0f;
            FameText = HasFame
                ? new TextObject("{=loa_camp_screen_artifact_fame_equipped}Its fame brings {PRESTIGE} Prestige a day while it is equipped and not broken.")
                    .SetTextVariable("PRESTIGE", fame.ToString("0.##", CultureInfo.InvariantCulture)).ToString()
                : string.Empty;

            var destination = service.EquipDestination(artifact);
            var replaced = service.InSlot(destination);
            var slot = ArtifactTexts.PositionName(destination).ToLower(CultureInfo.CurrentCulture);
            ShowEquip = !artifact.Equipped;
            CanEquip = ShowEquip && blocked == null && service.Enabled;
            EquipText = new TextObject("{=loa_camp_screen_artifact_equip}Equip").ToString();
            EquipHint = Hint(blocked
                ?? (!service.Enabled ? ArtifactTexts.Failure(ArtifactFailure.Disabled).ToString() : null)
                ?? (replaced != null
                    ? new TextObject("{=loa_camp_screen_artifact_equip_swap_tip}Puts it in your {SLOT} slot. {OLD} goes back to storage.")
                        .SetTextVariable("SLOT", slot).SetTextVariable("OLD", service.NameOf(replaced)).ToString()
                    : new TextObject("{=loa_camp_screen_artifact_equip_tip}Puts it in your {SLOT} slot. Its bonuses apply while it is there, and it wears with use.")
                        .SetTextVariable("SLOT", slot).ToString()));

            ShowUnequip = artifact.Equipped;
            CanUnequip = ShowUnequip && blocked == null && service.Enabled;
            UnequipText = new TextObject("{=loa_camp_screen_artifact_unequip}Store").ToString();
            UnequipHint = Hint(blocked
                ?? (!service.Enabled ? ArtifactTexts.Failure(ArtifactFailure.Disabled).ToString() : null)
                ?? new TextObject("{=loa_camp_screen_artifact_unequip_tip}Takes it out of its slot. Stored artifacts give no bonuses and don't wear.").ToString());

            var cost = service.RepairCost(artifact);
            ShowRepair = artifact.Durability < ArtifactInstance.FullDurability;
            var inTown = LoaServices.ArtifactWorld?.InTown() ?? false;
            var gold = LoaServices.World.MainHeroId is string hero ? LoaServices.World.GetGold(hero) : 0;
            var repairProblem = blocked
                ?? (!inTown ? ArtifactTexts.Failure(ArtifactFailure.NotInTown).ToString() : null)
                ?? (gold < cost ? ArtifactTexts.Failure(ArtifactFailure.NotEnoughGold).ToString() : null);
            CanRepair = ShowRepair && repairProblem == null;
            RepairText = new TextObject("{=loa_camp_screen_artifact_repair}Repair {GOLD}{GOLD_ICON}")
                .SetTextVariable("GOLD", cost).SetTextVariable("GOLD_ICON", BandTexts.GoldIcon).ToString();
            RepairHint = Hint(repairProblem
                ?? new TextObject("{=loa_camp_screen_artifact_repair_tip}The town's smiths restore it to full for {GOLD} gold.").SetTextVariable("GOLD", cost).ToString());

            // Batch 2 note 9: Prestige improves an artifact at a town's smiths.
            var improveCost = ArtifactService.ImproveCost(artifact);
            var prestige = LoaServices.Prestige.Whole;
            var fully = artifact.Improvements >= ArtifactService.MaxImprovements;
            var improveProblem = blocked
                ?? (!service.Enabled ? ArtifactTexts.Failure(ArtifactFailure.Disabled).ToString() : null)
                ?? (fully ? ArtifactTexts.Failure(ArtifactFailure.FullyImproved).ToString() : null)
                ?? (!inTown ? new TextObject("{=loa_camp_screen_artifact_improve_town}Only a town's master smiths can improve artifacts.").ToString() : null)
                ?? (prestige < improveCost ? ArtifactTexts.Failure(ArtifactFailure.NotEnoughPrestige).ToString() : null);
            CanImprove = improveProblem == null;
            ImproveText = fully
                ? new TextObject("{=loa_camp_screen_artifact_improved_full}Fully improved").ToString()
                : new TextObject("{=loa_camp_screen_artifact_improve}Improve {PRESTIGE} Prestige").SetTextVariable("PRESTIGE", improveCost).ToString();
            ImproveHint = Hint(improveProblem
                ?? new TextObject("{=loa_camp_screen_artifact_improve_tip}Master smiths raise every bonus by {STEP}% of its first size, for {PRESTIGE} Prestige. Improved {LEVEL} of {MAX} times; each costs more than the last.")
                    .SetTextVariable("STEP", (int)Math.Round(ArtifactService.ImprovementStep * 100f)).SetTextVariable("PRESTIGE", improveCost)
                    .SetTextVariable("LEVEL", artifact.Improvements).SetTextVariable("MAX", ArtifactService.MaxImprovements).ToString());

            var price = service.SellPrice(artifact);
            var sellProblem = blocked ?? (!inTown ? ArtifactTexts.Failure(ArtifactFailure.NotInTownToSell).ToString() : null);
            CanSell = sellProblem == null;
            SellText = new TextObject("{=loa_camp_screen_artifact_sell}Sell {GOLD}{GOLD_ICON}")
                .SetTextVariable("GOLD", price).SetTextVariable("GOLD_ICON", BandTexts.GoldIcon).ToString();
            SellHint = Hint(sellProblem
                ?? new TextObject("{=loa_camp_screen_artifact_sell_tip}The town's merchants pay {GOLD} gold for it. It is gone for good.").SetTextVariable("GOLD", price).ToString());
            _price = price;
            _name = NameText;

            HistoryHeaderText = new TextObject("{=loa_camp_screen_artifact_history}Its story").ToString();
            // Batch 4 note 3: only when it was found, then its own story if it has one. Older saves also hold repairs,
            // improvements and breaks; those are no longer shown.
            var lines = artifact.History.Where(h => h.Kind == ArtifactEvents.Found).Take(HistoryLines).Select(ArtifactTexts.HistoryLine).ToList();
            var story = service.StoryOf(artifact);
            if (story != null)
            {
                lines.Add(new TextObject(story).ToString());
            }

            HistoryText = string.Join("\n", lines);
        }

        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string RingArt { get; }
        [DataSourceProperty] public bool HasRing => RingArt.Length > 0;
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string InfoText { get; }
        [DataSourceProperty] public bool IsCommon { get; }
        [DataSourceProperty] public bool IsMasterwork { get; }
        [DataSourceProperty] public bool IsFamed { get; }
        [DataSourceProperty] public bool IsIllustrious { get; }
        [DataSourceProperty] public string DescriptionText { get; }
        [DataSourceProperty] public string BonusHeaderText { get; }
        [DataSourceProperty] public string BonusText { get; }
        [DataSourceProperty] public string ServiceLifeText { get; }
        [DataSourceProperty] public string DurabilityText { get; }
        [DataSourceProperty] public bool IsBroken { get; }
        [DataSourceProperty] public string BrokenText { get; }
        [DataSourceProperty] public bool HasFame { get; }
        [DataSourceProperty] public string FameText { get; }
        [DataSourceProperty] public bool ShowEquip { get; }
        [DataSourceProperty] public bool CanEquip { get; }
        [DataSourceProperty] public string EquipText { get; }
        [DataSourceProperty] public HintViewModel EquipHint { get; }
        [DataSourceProperty] public bool ShowUnequip { get; }
        [DataSourceProperty] public bool CanUnequip { get; }
        [DataSourceProperty] public string UnequipText { get; }
        [DataSourceProperty] public HintViewModel UnequipHint { get; }
        [DataSourceProperty] public bool ShowRepair { get; }
        [DataSourceProperty] public bool CanRepair { get; }
        [DataSourceProperty] public string RepairText { get; }
        [DataSourceProperty] public HintViewModel RepairHint { get; }
        [DataSourceProperty] public bool CanImprove { get; }
        [DataSourceProperty] public string ImproveText { get; }
        [DataSourceProperty] public HintViewModel ImproveHint { get; }
        [DataSourceProperty] public bool CanSell { get; }
        [DataSourceProperty] public string SellText { get; }
        [DataSourceProperty] public HintViewModel SellHint { get; }
        [DataSourceProperty] public string HistoryHeaderText { get; }
        [DataSourceProperty] public string HistoryText { get; }
        [DataSourceProperty] public HintViewModel CloseHint => Hint(new TextObject("{=loa_camp_screen_close}Close").ToString());

        public void ExecuteEquip() => _screen.EquipArtifact(_id);

        public void ExecuteUnequip()
        {
            var id = _id;
            _screen.ActPersonal(() =>
            {
                var service = LoaServices.Artifacts;
                var result = service.Unequip(id);
                CampMenu.Message(result.Ok ? ArtifactTexts.Unequipped(result.Artifact!, service) : ArtifactTexts.Failure(result.Failure));
            });
        }

        public void ExecuteRepair()
        {
            var id = _id;
            _screen.ActPersonal(() =>
            {
                var service = LoaServices.Artifacts;
                var result = service.Repair(id);
                CampMenu.Message(result.Ok ? ArtifactTexts.Repaired(result.Artifact!, result.Gold, service) : ArtifactTexts.Failure(result.Failure));
            });
        }

        public void ExecuteImprove()
        {
            var id = _id;
            _screen.ActPersonal(() =>
            {
                var service = LoaServices.Artifacts;
                var result = service.Improve(id);
                CampMenu.Message(result.Ok ? ArtifactTexts.Improved(result.Artifact!, result.Gold, service) : ArtifactTexts.Failure(result.Failure));
            });
        }

        /// <summary>Asks first: a sale can't be undone.</summary>
        public void ExecuteSell()
        {
            var id = _id;
            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=loa_camp_screen_artifact_sell_title}Sell an artifact").ToString(),
                new TextObject("{=loa_camp_screen_artifact_sell_ask}Sell {NAME} to the town's merchants for {GOLD} gold? It is gone for good.")
                    .SetTextVariable("NAME", _name).SetTextVariable("GOLD", _price).ToString(),
                isAffirmativeOptionShown: true,
                isNegativeOptionShown: true,
                affirmativeText: new TextObject("{=loa_camp_screen_artifact_sell_yes}Sell").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: () => _screen.ActPersonal(() =>
                {
                    var service = LoaServices.Artifacts;
                    var result = service.Sell(id);
                    CampMenu.Message(result.Ok ? ArtifactTexts.Sold(result.Artifact!, result.Gold, service) : ArtifactTexts.Failure(result.Failure));
                }),
                negativeAction: () => { }));
        }

        public void ExecuteClose() => _screen.CloseArtifact();
    }
}
