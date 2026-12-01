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

        // ---- Tabs and fixed labels ----

        [DataSourceProperty] public bool IsArtifactsTab => _tab == ArtifactsTab;
        [DataSourceProperty] public string ArtifactsTabText => new TextObject("{=loa_camp_screen_tab_artifacts}Artifacts").ToString();
        [DataSourceProperty] public HintViewModel ArtifactsTabHint => Hint(ArtifactsTabText);
        [DataSourceProperty] public string ArtifactsTabArt => CampArt.TabArtifacts;
        [DataSourceProperty] public string ArtifactsHeaderText => new TextObject("{=loa_camp_screen_artifacts_header}Artifacts").ToString();
        [DataSourceProperty] public string PersonalSlotsText => new TextObject("{=loa_camp_screen_artifacts_personal}Carried").ToString();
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

        // ---- Actions ----

        /// <summary>Why artifacts can't be changed now, or null.</summary>
        internal string? PersonalBlocked => _personalBlocked();

        private bool IsPersonalTab => _tab == ArtifactsTab || _tab == DecisionsTab || _tab == StoriesTab || _tab == IntrigueTab;

        /// <summary>Runs an artifact action if the adventurer is free, then rebuilds the screen.</summary>
        internal void ActPersonal(Action action)
        {
            var reason = PersonalBlocked;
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
                BlockedText = personal == null || _tab == StoriesTab ? string.Empty
                    : _tab == DecisionsTab ? new TextObject("{=loa_camp_screen_personal_blocked_decisions}Decisions can't be taken now: {REASON}").SetTextVariable("REASON", personal).ToString()
                    : _tab == IntrigueTab ? new TextObject("{=loa_camp_screen_personal_blocked_intrigue}Secrets can't be used now: {REASON}").SetTextVariable("REASON", personal).ToString()
                    : new TextObject("{=loa_camp_screen_personal_blocked_artifacts}Artifacts can't be changed now: {REASON}").SetTextVariable("REASON", personal).ToString();
                IsBlocked = BlockedText.Length > 0;
                return;
            }

            var blocked = Blocked;
            IsBlocked = blocked != null;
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

            var personal = new MBBindingList<CampArtifactSlotVM>();
            foreach (var slot in ArtifactSlots.Personal)
            {
                personal.Add(new CampArtifactSlotVM(this, slot, service, _selectedArtifact));
            }

            PersonalSlots = personal;
            var camp = new MBBindingList<CampArtifactSlotVM>();
            foreach (var slot in ArtifactSlots.Camp)
            {
                camp.Add(new CampArtifactSlotVM(this, slot, service, _selectedArtifact));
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
        }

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

        internal CampArtifactSlotVM(CampScreenVM screen, string slot, ArtifactService service, string? selectedId)
        {
            _screen = screen;
            SlotText = ArtifactTexts.SlotName(slot);
            var artifact = service.InSlot(slot);
            _artifactId = artifact?.Id;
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
                ItemHint = Hint(new TextObject("{=loa_camp_screen_artifact_slot_tip}Your {SLOT} slot is empty. Equip an artifact of this kind from the list.")
                    .SetTextVariable("SLOT", SlotText.ToLower(CultureInfo.CurrentCulture)).ToString());
            }
            else
            {
                NameText = service.NameOf(artifact);
                DurabilityText = ArtifactTexts.Durability(artifact);
                IsBroken = artifact.IsBroken;
                Art = CampArt.Of(artifact, service);
                ItemHint = Hint(CampArtifactVM.Summary(artifact, service));
            }
        }

        [DataSourceProperty] public string SlotText { get; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string DurabilityText { get; }
        [DataSourceProperty] public string Art { get; }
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
            if (_artifactId != null)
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
                .SetTextVariable("SLOT", ArtifactTexts.SlotName(artifact.Slot).ToLower(CultureInfo.CurrentCulture)).ToString();

        /// <summary>The hover text: name, rarity and slot, bonuses and durability.</summary>
        internal static string Summary(ArtifactInstance artifact, ArtifactService service)
        {
            var bonuses = ArtifactTexts.Bonuses(artifact.Bonuses);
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

        internal CampArtifactDetailVM(CampScreenVM screen, ArtifactInstance artifact, ArtifactService service, string? blocked)
        {
            _screen = screen;
            _id = artifact.Id;
            Art = CampArt.Of(artifact, service);
            NameText = service.NameOf(artifact);
            InfoText = CampArtifactVM.Info(artifact) + (artifact.Equipped
                ? new TextObject("{=loa_camp_screen_artifact_info_equipped}, equipped").ToString()
                : new TextObject("{=loa_camp_screen_artifact_info_stored}, in storage").ToString());
            var rarity = new RarityFlags(artifact.Rarity);
            IsCommon = rarity.IsCommon;
            IsMasterwork = rarity.IsMasterwork;
            IsFamed = rarity.IsFamed;
            IsIllustrious = rarity.IsIllustrious;
            var description = service.DescriptionOf(artifact);
            DescriptionText = description == null ? string.Empty : new TextObject(description).ToString();

            BonusHeaderText = new TextObject("{=loa_camp_screen_artifact_bonuses}While equipped").ToString();
            var bonuses = ArtifactTexts.Bonuses(artifact.Bonuses);
            BonusText = bonuses.Length == 0 ? new TextObject("{=loa_camp_screen_artifact_no_bonuses}No bonuses.").ToString() : bonuses;
            DurabilityText = new TextObject("{=loa_camp_screen_artifact_durability}Durability: {VALUE}").SetTextVariable("VALUE", ArtifactTexts.Durability(artifact)).ToString();
            IsBroken = artifact.IsBroken;
            BrokenText = new TextObject("{=loa_camp_screen_artifact_broken}It is broken and gives nothing until a town's smiths repair it.").ToString();
            var fame = ArtifactRarities.Fame(artifact.Rarity);
            HasFame = fame > 0f;
            FameText = HasFame
                ? new TextObject("{=loa_camp_screen_artifact_fame_equipped}Its fame brings {PRESTIGE} Prestige a day while it is equipped and not broken.")
                    .SetTextVariable("PRESTIGE", fame.ToString("0.##", CultureInfo.InvariantCulture)).ToString()
                : string.Empty;

            var replaced = service.InSlot(artifact.Slot);
            var slot = ArtifactTexts.SlotName(artifact.Slot).ToLower(CultureInfo.CurrentCulture);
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

            HistoryHeaderText = new TextObject("{=loa_camp_screen_artifact_history}Its story").ToString();
            var lines = artifact.History.Skip(Math.Max(0, artifact.History.Count - HistoryLines)).Select(ArtifactTexts.HistoryLine);
            HistoryText = string.Join("\n", lines);
        }

        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string InfoText { get; }
        [DataSourceProperty] public bool IsCommon { get; }
        [DataSourceProperty] public bool IsMasterwork { get; }
        [DataSourceProperty] public bool IsFamed { get; }
        [DataSourceProperty] public bool IsIllustrious { get; }
        [DataSourceProperty] public string DescriptionText { get; }
        [DataSourceProperty] public string BonusHeaderText { get; }
        [DataSourceProperty] public string BonusText { get; }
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
        [DataSourceProperty] public string HistoryHeaderText { get; }
        [DataSourceProperty] public string HistoryText { get; }
        [DataSourceProperty] public HintViewModel CloseHint => Hint(new TextObject("{=loa_camp_screen_close}Close").ToString());

        public void ExecuteEquip()
        {
            var id = _id;
            _screen.ActPersonal(() =>
            {
                var service = LoaServices.Artifacts;
                var result = service.Equip(id);
                CampMenu.Message(result.Ok ? ArtifactTexts.Equipped(result.Artifact!, result.Replaced, service) : ArtifactTexts.Failure(result.Failure));
            });
        }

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

        public void ExecuteClose() => _screen.CloseArtifact();
    }
}
