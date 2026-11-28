using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Artifacts;
using LOA.Systems.Bands;
using LOA.Systems.Paths;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.UI.Camp
{
    /// <summary>
    /// C14: the camp screen's Artifacts and Paths tabs. Both are the adventurer's own, not the camp's, so they work
    /// for anyone with Artifacts or Paths on, in a town too (repairs need one), and only a battle, a siege or
    /// captivity greys their buttons out (<see cref="CampScreenView.WhyPersonalBlocked"/>). Every button calls the
    /// same service call the console commands use and tells the player what happened.
    /// </summary>
    public sealed partial class CampScreenVM
    {
        private const int ArtifactsTab = 4;
        private const int PathsTab = 5;

        // The trees of a path share this width, less a 16 gap between each.
        private const float TreesWidth = 1120f;
        private const float TreeGap = 16f;
        private const float XpBarWidth = 280f;

        private readonly Func<string?> _personalBlocked;
        private string? _selectedArtifact;
        private string? _selectedPath;
        private bool _artifactsOn;
        private string _artifactsText = string.Empty;
        private MBBindingList<CampArtifactSlotVM> _personalSlots = new MBBindingList<CampArtifactSlotVM>();
        private MBBindingList<CampArtifactSlotVM> _campSlots = new MBBindingList<CampArtifactSlotVM>();
        private MBBindingList<CampArtifactVM> _ownedArtifacts = new MBBindingList<CampArtifactVM>();
        private bool _hasArtifacts;
        private CampArtifactDetailVM? _artifactDetail;
        private bool _hasArtifactDetail;
        private bool _pathsOn;
        private string _pathsText = string.Empty;
        private MBBindingList<CampPathVM> _pathList = new MBBindingList<CampPathVM>();
        private CampPathDetailVM? _pathDetail;
        private bool _hasPathDetail;

        // ---- Tabs and fixed labels ----

        [DataSourceProperty] public bool IsArtifactsTab => _tab == ArtifactsTab;
        [DataSourceProperty] public bool IsPathsTab => _tab == PathsTab;
        [DataSourceProperty] public string ArtifactsTabText => new TextObject("{=loa_camp_screen_tab_artifacts}Artifacts").ToString();
        [DataSourceProperty] public string PathsTabText => new TextObject("{=loa_camp_screen_tab_paths}Paths").ToString();
        [DataSourceProperty] public HintViewModel ArtifactsTabHint => Hint(ArtifactsTabText);
        [DataSourceProperty] public HintViewModel PathsTabHint => Hint(PathsTabText);
        [DataSourceProperty] public string ArtifactsTabArt => CampArt.TabArtifacts;
        [DataSourceProperty] public string PathsTabArt => CampArt.TabPaths;
        [DataSourceProperty] public string ArtifactsHeaderText => new TextObject("{=loa_camp_screen_artifacts_header}Artifacts").ToString();
        [DataSourceProperty] public string PersonalSlotsText => new TextObject("{=loa_camp_screen_artifacts_personal}Carried").ToString();
        [DataSourceProperty] public string CampSlotsText => new TextObject("{=loa_camp_screen_artifacts_camp}In camp").ToString();
        [DataSourceProperty] public string OwnedHeaderText => new TextObject("{=loa_camp_screen_artifacts_owned}Every artifact you own").ToString();
        [DataSourceProperty] public string NoArtifactsText => new TextObject("{=loa_camp_screen_artifacts_none}You own no artifacts yet. Rewards, contracts and the loot of bandit camps can give them.").ToString();
        [DataSourceProperty] public string PickArtifactText => new TextObject("{=loa_camp_screen_artifacts_pick}Choose an artifact to see its bonuses, its wear and its story.").ToString();
        [DataSourceProperty] public string ArtifactsOffText => new TextObject("{=loa_camp_screen_artifacts_off}Artifacts are switched off in Mod Options.").ToString();
        [DataSourceProperty] public string PathsHeaderText => new TextObject("{=loa_camp_screen_paths_header}Paths").ToString();
        [DataSourceProperty] public string PathsOffText => new TextObject("{=loa_camp_screen_paths_off}Paths are switched off in Mod Options.").ToString();

        public void ExecuteShowArtifacts() => ShowTab(ArtifactsTab);

        public void ExecuteShowPaths() => ShowTab(PathsTab);

        // ---- Artifacts tab ----

        [DataSourceProperty] public bool ArtifactsOn { get => _artifactsOn; set => Set(ref _artifactsOn, value, nameof(ArtifactsOn)); }
        [DataSourceProperty] public string ArtifactsText { get => _artifactsText; set => Set(ref _artifactsText, value, nameof(ArtifactsText)); }
        [DataSourceProperty] public MBBindingList<CampArtifactSlotVM> PersonalSlots { get => _personalSlots; set => Set(ref _personalSlots, value, nameof(PersonalSlots)); }
        [DataSourceProperty] public MBBindingList<CampArtifactSlotVM> CampSlots { get => _campSlots; set => Set(ref _campSlots, value, nameof(CampSlots)); }
        [DataSourceProperty] public MBBindingList<CampArtifactVM> OwnedArtifacts { get => _ownedArtifacts; set => Set(ref _ownedArtifacts, value, nameof(OwnedArtifacts)); }
        [DataSourceProperty] public bool HasArtifacts { get => _hasArtifacts; set => Set(ref _hasArtifacts, value, nameof(HasArtifacts)); }
        [DataSourceProperty] public CampArtifactDetailVM? ArtifactDetail { get => _artifactDetail; set => Set(ref _artifactDetail, value, nameof(ArtifactDetail)); }
        [DataSourceProperty] public bool HasArtifactDetail { get => _hasArtifactDetail; set => Set(ref _hasArtifactDetail, value, nameof(HasArtifactDetail)); }

        // ---- Paths tab ----

        [DataSourceProperty] public bool PathsOn { get => _pathsOn; set => Set(ref _pathsOn, value, nameof(PathsOn)); }
        [DataSourceProperty] public string PathsText { get => _pathsText; set => Set(ref _pathsText, value, nameof(PathsText)); }
        [DataSourceProperty] public MBBindingList<CampPathVM> PathList { get => _pathList; set => Set(ref _pathList, value, nameof(PathList)); }
        [DataSourceProperty] public CampPathDetailVM? PathDetail { get => _pathDetail; set => Set(ref _pathDetail, value, nameof(PathDetail)); }
        [DataSourceProperty] public bool HasPathDetail { get => _hasPathDetail; set => Set(ref _hasPathDetail, value, nameof(HasPathDetail)); }

        // ---- Actions ----

        /// <summary>Why artifacts and paths can't be changed now, or null.</summary>
        internal string? PersonalBlocked => _personalBlocked();

        private bool IsPersonalTab => _tab == ArtifactsTab || _tab == PathsTab;

        /// <summary>Runs an artifact or path action if the adventurer is free, then rebuilds the screen.</summary>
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

        internal void SelectPath(string id)
        {
            _selectedPath = id;
            Refresh();
        }

        /// <summary>The red line under the header: the camp's reason on the camp tabs, the adventurer's on Artifacts and Paths.</summary>
        private void UpdateBanner()
        {
            if (IsPersonalTab)
            {
                var personal = PersonalBlocked;
                IsBlocked = personal != null;
                BlockedText = personal == null ? string.Empty : new TextObject("{=loa_camp_screen_personal_blocked}Artifacts and paths can't be changed now: {REASON}").SetTextVariable("REASON", personal).ToString();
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
                text += " " + new TextObject("{=loa_camp_screen_artifacts_fame}Your famed artifacts bring {PRESTIGE} Prestige a day.")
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

        private void RefreshPaths()
        {
            var service = LoaServices.Paths;
            var blocked = PersonalBlocked;
            PathsOn = service.Enabled;
            var paths = service.Paths;
            var focus = service.Focus;
            var free = service.State.FreePoints;
            var text = focus == null
                ? new TextObject("{=loa_camp_screen_paths_no_focus}You have no focus. Choose one: that path learns half again as fast.").ToString()
                : new TextObject("{=loa_camp_screen_paths_focus}Your focus is {PATH}: it learns half again as fast.").SetTextVariable("PATH", PathTexts.NameOf(focus)).ToString();
            text += " " + new TextObject("{=loa_camp_screen_paths_levels}Each level is a point for that path's perks.").ToString();
            if (free > 0)
            {
                text += " " + new TextObject("{=loa_camp_screen_paths_free}You have {POINTS} free point(s) for any path.").SetTextVariable("POINTS", free).ToString();
            }

            PathsText = text;

            if (_selectedPath == null || service.FindPath(_selectedPath) == null)
            {
                _selectedPath = focus?.Id ?? paths.FirstOrDefault()?.Id;
            }

            var list = new MBBindingList<CampPathVM>();
            foreach (var path in paths)
            {
                list.Add(new CampPathVM(this, path, service, path.Id == _selectedPath));
            }

            PathList = list;
            var selected = _selectedPath == null ? null : service.FindPath(_selectedPath);
            PathDetail = selected == null ? null : new CampPathDetailVM(this, selected, service, blocked);
            HasPathDetail = PathDetail != null;
        }

        /// <summary>The width each of a path's trees gets, so three or four fill the panel.</summary>
        internal static float TreeWidth(int count) => count <= 1 ? TreesWidth : (TreesWidth - (TreeGap * (count - 1))) / count;

        /// <summary>The XP bar's filled width for a path.</summary>
        internal static float XpFill(PathService service, string pathId)
        {
            service.LevelProgress(pathId, out var into, out var needed);
            return needed <= 0 ? XpBarWidth : Math.Max(0f, Math.Min(XpBarWidth, XpBarWidth * into / needed));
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
                ? new TextObject("{=loa_camp_screen_artifact_fame}Its fame brings {PRESTIGE} Prestige a day while you own it, equipped or not.")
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
                PathsBehavior.TellLevelUps();
            });
        }

        public void ExecuteClose() => _screen.CloseArtifact();
    }

    /// <summary>One path in the list: art, name, level, the XP bar to the next level, and points to spend.</summary>
    public sealed class CampPathVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string _id;

        internal CampPathVM(CampScreenVM screen, PathTemplate path, PathService service, bool selected)
        {
            _screen = screen;
            _id = path.Id;
            IsSelected = selected;
            Art = CampArt.Of(path);
            NameText = PathTexts.NameOf(path);
            var level = service.LevelOf(path.Id);
            LevelText = new TextObject("{=loa_camp_screen_path_level}Level {LEVEL}").SetTextVariable("LEVEL", level).ToString();
            XpText = CampPathDetailVM.Progress(path, service);
            XpFill = CampScreenVM.XpFill(service, path.Id);
            var points = service.PointsOf(path.Id);
            HasPoints = points > 0;
            PointsText = new TextObject("{=loa_camp_screen_path_points}{POINTS} to spend").SetTextVariable("POINTS", points).ToString();
            IsFocus = service.State.FocusId == path.Id;
            FocusText = new TextObject("{=loa_camp_screen_path_focus_tag}Focus").ToString();
            ItemHint = Hint(NameText + "\n" + PathTexts.DescriptionOf(path.Description) + "\n\n" + PathTexts.Gains(path));
        }

        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string LevelText { get; }
        [DataSourceProperty] public string XpText { get; }
        [DataSourceProperty] public float XpFill { get; }
        [DataSourceProperty] public bool HasPoints { get; }
        [DataSourceProperty] public string PointsText { get; }
        [DataSourceProperty] public bool IsFocus { get; }
        [DataSourceProperty] public string FocusText { get; }
        [DataSourceProperty] public bool IsSelected { get; }
        [DataSourceProperty] public HintViewModel ItemHint { get; }

        public void ExecuteSelect() => _screen.SelectPath(_id);
    }

    /// <summary>The Paths tab's right panel: the chosen path, its focus button, and its trees of perks side by side.</summary>
    public sealed class CampPathDetailVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string _id;

        internal CampPathDetailVM(CampScreenVM screen, PathTemplate path, PathService service, string? blocked)
        {
            _screen = screen;
            _id = path.Id;
            Art = CampArt.Of(path);
            NameText = PathTexts.NameOf(path);
            var level = service.LevelOf(path.Id);
            LevelText = new TextObject("{=loa_camp_screen_path_level_of}Level {LEVEL} of {MAX}. {PROGRESS}. Grows each day with your {ATTRIBUTE}.")
                .SetTextVariable("LEVEL", level)
                .SetTextVariable("MAX", PathService.MaxLevel)
                .SetTextVariable("PROGRESS", Progress(path, service))
                .SetTextVariable("ATTRIBUTE", PathTexts.AttributeName(path.Attribute)).ToString();
            DescriptionText = PathTexts.DescriptionOf(path.Description);
            var points = service.PointsOf(path.Id);
            var free = service.State.FreePoints;
            PointsText = free > 0
                ? new TextObject("{=loa_camp_screen_path_points_free}Points to spend: {POINTS} of this path's, and {FREE} free for any path.")
                    .SetTextVariable("POINTS", points).SetTextVariable("FREE", free).ToString()
                : new TextObject("{=loa_camp_screen_path_points_own}Points to spend: {POINTS}. Learn each tree's perks in order.")
                    .SetTextVariable("POINTS", points).ToString();
            GainsText = new TextObject("{=loa_camp_screen_path_gains}How it learns").ToString();
            GainsHint = Hint(PathTexts.Gains(path));

            IsFocus = service.State.FocusId == path.Id;
            FocusLabelText = new TextObject("{=loa_camp_screen_path_is_focus}Your focus").ToString();
            ShowFocus = !IsFocus;
            var focusFailure = service.CanFocus(path.Id);
            CanFocus = ShowFocus && blocked == null && focusFailure == PathFailure.None;
            FocusButtonText = new TextObject("{=loa_camp_screen_path_focus}Make it your focus").ToString();
            FocusHint = Hint(blocked
                ?? (focusFailure != PathFailure.None && focusFailure != PathFailure.SameFocus ? PathTexts.Failure(focusFailure, service.FocusCooldownLeft).ToString() : null)
                ?? new TextObject("{=loa_camp_screen_path_focus_tip}This path learns half again as fast while it is your focus. Once you have a focus, you can change it once a year.").ToString());

            var width = CampScreenVM.TreeWidth(path.Trees.Count);
            foreach (var tree in path.Trees)
            {
                Trees.Add(new CampTreeVM(screen, tree, service, blocked, width));
            }
        }

        [DataSourceProperty] public string Art { get; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string LevelText { get; }
        [DataSourceProperty] public string DescriptionText { get; }
        [DataSourceProperty] public string PointsText { get; }
        [DataSourceProperty] public string GainsText { get; }
        [DataSourceProperty] public HintViewModel GainsHint { get; }
        [DataSourceProperty] public bool IsFocus { get; }
        [DataSourceProperty] public string FocusLabelText { get; }
        [DataSourceProperty] public bool ShowFocus { get; }
        [DataSourceProperty] public bool CanFocus { get; }
        [DataSourceProperty] public string FocusButtonText { get; }
        [DataSourceProperty] public HintViewModel FocusHint { get; }
        [DataSourceProperty] public MBBindingList<CampTreeVM> Trees { get; } = new MBBindingList<CampTreeVM>();

        public void ExecuteFocus()
        {
            var id = _id;
            _screen.ActPersonal(() =>
            {
                var service = LoaServices.Paths;
                var failure = service.SetFocus(id);
                var path = service.FindPath(id);
                CampMenu.Message(failure == PathFailure.None && path != null ? PathTexts.FocusSet(path) : PathTexts.Failure(failure, service.FocusCooldownLeft));
            });
        }

        /// <summary>"120 / 500 XP to level 4", or "Highest level" at the top.</summary>
        internal static string Progress(PathTemplate path, PathService service)
        {
            service.LevelProgress(path.Id, out var into, out var needed);
            return needed <= 0
                ? new TextObject("{=loa_camp_screen_path_max}Highest level").ToString()
                : new TextObject("{=loa_camp_screen_path_xp}{INTO} / {NEEDED} XP")
                    .SetTextVariable("INTO", ((int)Math.Floor(into)).ToString(CultureInfo.InvariantCulture))
                    .SetTextVariable("NEEDED", needed).ToString();
        }
    }

    /// <summary>One perk tree: its name, its perks in order, and the trait for finishing it.</summary>
    public sealed class CampTreeVM : LoaViewModel
    {
        internal CampTreeVM(CampScreenVM screen, PerkTreeTemplate tree, PathService service, string? blocked, float width)
        {
            Width = width;
            NameText = PathTexts.NameOf(tree);
            var description = PathTexts.DescriptionOf(tree.Description);
            TreeHint = Hint(NameText + (description.Length == 0 ? string.Empty : "\n" + description));
            var next = tree.Perks.FirstOrDefault(p => !service.HasPerk(p.Id));
            foreach (var perk in tree.Perks)
            {
                Perks.Add(new CampPerkVM(screen, tree, perk, service, blocked, perk == next, width));
            }

            var trait = tree.Trait;
            HasTrait = trait != null;
            IsTraitGained = trait != null && service.HasTrait(tree);
            IsTraitLocked = trait != null && !IsTraitGained;
            TraitNameText = trait == null ? string.Empty : new TextObject("{=loa_camp_screen_trait}Trait: {TRAIT}").SetTextVariable("TRAIT", PathTexts.NameOf(trait)).ToString();
            TraitBonusText = trait == null ? string.Empty : PathTexts.Effects(trait.Bonuses);
            var traitDescription = trait == null ? string.Empty : PathTexts.DescriptionOf(trait.Description);
            TraitHint = Hint(trait == null
                ? string.Empty
                : PathTexts.NameOf(trait) + (traitDescription.Length == 0 ? string.Empty : "\n" + traitDescription)
                    + (TraitBonusText.Length == 0 ? string.Empty : "\n" + TraitBonusText) + "\n"
                    + (IsTraitGained
                        ? new TextObject("{=loa_camp_screen_trait_gained}You have this trait.").ToString()
                        : new TextObject("{=loa_camp_screen_trait_locked}Learn every perk in the tree to gain it.").ToString()));
        }

        [DataSourceProperty] public float Width { get; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public HintViewModel TreeHint { get; }
        [DataSourceProperty] public MBBindingList<CampPerkVM> Perks { get; } = new MBBindingList<CampPerkVM>();
        [DataSourceProperty] public bool HasTrait { get; }
        [DataSourceProperty] public bool IsTraitGained { get; }
        [DataSourceProperty] public bool IsTraitLocked { get; }
        [DataSourceProperty] public string TraitNameText { get; }
        [DataSourceProperty] public string TraitBonusText { get; }
        [DataSourceProperty] public HintViewModel TraitHint { get; }
    }

    /// <summary>One perk: learned, the next to learn (with Learn), or locked behind the one before it.</summary>
    public sealed class CampPerkVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string _id;
        private readonly string _treeId;

        internal CampPerkVM(CampScreenVM screen, PerkTreeTemplate tree, PerkTemplate perk, PathService service, string? blocked, bool isNext, float width)
        {
            _screen = screen;
            _id = perk.Id;
            _treeId = tree.Id;
            Width = width;
            NameText = PathTexts.NameOf(perk);
            BonusText = PathTexts.Effects(perk.Bonuses);
            IsTaken = service.HasPerk(perk.Id);
            IsNext = !IsTaken && isNext;
            IsLocked = !IsTaken && !isNext;
            var failure = service.CanTake(perk.Id);
            CanTake = IsNext && blocked == null && failure == PathFailure.None;
            TakeText = new TextObject("{=loa_camp_screen_perk_take}Learn").ToString();
            LearnedText = new TextObject("{=loa_camp_screen_perk_learned}Learned").ToString();
            TakeHint = Hint(blocked
                ?? (failure != PathFailure.None ? PathTexts.Failure(failure).ToString() : null)
                ?? new TextObject("{=loa_camp_screen_perk_take_tip}Spends a point of this path, or a free point if it has none.").ToString());
            var description = PathTexts.DescriptionOf(perk.Description);
            var state = IsTaken
                ? new TextObject("{=loa_camp_screen_perk_taken}Learned.").ToString()
                : IsNext
                    ? new TextObject("{=loa_camp_screen_perk_next}The next perk to learn in this tree.").ToString()
                    : PathTexts.Failure(PathFailure.NeedsEarlierPerk).ToString();
            ItemHint = Hint(NameText + (description.Length == 0 ? string.Empty : "\n" + description)
                + (BonusText.Length == 0 ? string.Empty : "\n" + BonusText) + "\n" + state);
        }

        [DataSourceProperty] public float Width { get; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string BonusText { get; }
        [DataSourceProperty] public bool IsTaken { get; }
        [DataSourceProperty] public bool IsNext { get; }
        [DataSourceProperty] public bool IsLocked { get; }
        [DataSourceProperty] public bool CanTake { get; }
        [DataSourceProperty] public string TakeText { get; }
        [DataSourceProperty] public string LearnedText { get; }
        [DataSourceProperty] public HintViewModel TakeHint { get; }
        [DataSourceProperty] public HintViewModel ItemHint { get; }

        public void ExecuteTake()
        {
            var id = _id;
            var treeId = _treeId;
            _screen.ActPersonal(() =>
            {
                var service = LoaServices.Paths;
                var tree = service.FindTree(treeId);
                var hadTrait = tree != null && service.HasTrait(tree);
                var failure = service.TakePerk(id);
                var perk = service.FindPerk(id);
                if (failure != PathFailure.None || perk == null)
                {
                    CampMenu.Message(PathTexts.Failure(failure));
                    return;
                }

                CampMenu.Message(PathTexts.PerkTaken(perk));
                if (tree?.Trait != null && !hadTrait && service.HasTrait(tree))
                {
                    CampMenu.Message(PathTexts.TraitGained(tree.Trait));
                }
            });
        }
    }
}
