using System;
using System.Collections.Generic;
using System.Linq;
using CharacterCreator.Api;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace CharacterCreator.Creation
{
    /// <summary>
    /// The hero being made: culture, sex, age, outfit and names, and the other mods' panels. Every change is put on
    /// the game's player character at once, so the portrait, the face editor and the banner editor all see it.
    /// Checked against refs/1.5.7:
    /// CharacterCreationCultureStageVM.InitializePlayersFaceKeyAccordingToCultureSelection (the culture's face),
    /// CharacterCreationCultureStageView.NextStage (NameGenerator.GenerateFirstNameForPlayer),
    /// CharacterCreationContent.SetSelectedCulture (resets the title type and makes a clan name),
    /// CharacterCreationCampaignBehavior's age menu (StartingAge, Hero.SetBirthDay, FaceGen.GetBodyPropertiesWithAge,
    /// the unspent focus and attribute points) and GetPlayerEquipmentId / ApplyMainHeroEquipment (the outfit roster),
    /// CharacterCreationReviewStageView.NextStage (Hero.SetName) and CharacterCreationClanNamingStageView.NextStage
    /// (Clan.ChangeClanName). The stats: HeroDeveloper.AddAttribute, AddFocus and ChangeSkillLevel with their checks
    /// off, as CharacterCreationContent.ApplySkillAndAttributeEffects uses them, capped by CharacterDevelopmentModel's
    /// MaxAttribute and MaxFocusPerSkill. The start town: CharacterCreationManager.ApplyFinalEffects puts the party at
    /// the culture's StartingPoint, then calls each handler's OnCharacterCreationFinalize, where the party is moved to
    /// Settlement.GatePosition and the map camera reset, as ApplyFinalEffects does.
    /// </summary>
    internal sealed class CreatorSession
    {
        private readonly CharacterCreationManager _manager;
        private readonly List<CultureObject> _cultures;
        private readonly List<string> _outfits = new List<string>();
        private readonly CreatorStats _stats = new CreatorStats();
        private List<ICreatorPanel> _panels = new List<ICreatorPanel>();
        private int _cultureIndex;
        private int _ageIndex;
        private int _outfitIndex;
        private bool _finished;

        private CreatorSession(CharacterCreationManager manager, List<CultureObject> cultures)
        {
            _manager = manager;
            _cultures = cultures;
        }

        /// <summary>The creation in progress, from the handler to the end of creation. Null otherwise.</summary>
        public static CreatorSession? Current { get; private set; }

        public IReadOnlyList<ICreatorPanel> Panels => _panels;

        public CultureObject Culture => _cultures[_cultureIndex];

        public int CultureCount => _cultures.Count;

        public bool IsFemale => CharacterObject.PlayerCharacter.IsFemale;

        public CreatorAge Age => CreatorRules.Ages[_ageIndex];

        public string OutfitId => _outfits.Count == 0 ? string.Empty : _outfits[_outfitIndex];

        public int OutfitCount => _outfits.Count;

        public string FirstName { get; private set; } = string.Empty;

        public bool NameTyped { get; private set; }

        public string ClanName { get; private set; } = string.Empty;

        public bool ClanTyped { get; private set; }

        public CreatorStats Stats => _stats;

        /// <summary>The town the hero starts at, or empty for the culture's own starting point.</summary>
        public string StartSettlementId { get; private set; } = string.Empty;

        /// <summary>The first panel whose points can buy stats, or null.</summary>
        public ICreatorStatPoints? StatPanel => _panels.OfType<ICreatorStatPoints>().FirstOrDefault();

        /// <summary>The panel points the stats may use; 0 with no such panel.</summary>
        public int StatBudget
        {
            get
            {
                var panel = StatPanel;
                if (panel == null)
                {
                    return 0;
                }

                try
                {
                    return Math.Max(0, panel.StatBudget);
                }
                catch (Exception ex)
                {
                    CreatorLog.Error("A panel failed to give its stat points", ex);
                    return 0;
                }
            }
        }

        /// <summary>Sets the hero up on the first culture and makes the panels. False if there is no culture to pick.</summary>
        public static bool Begin(CharacterCreationManager manager)
        {
            var cultures = manager.CharacterCreationContent.GetCultures().ToList();
            if (cultures.Count == 0)
            {
                return false;
            }

            var session = new CreatorSession(manager, cultures);
            var start = cultures.IndexOf(Hero.MainHero.Culture);
            session._ageIndex = CreatorRules.NearestAge(manager.CharacterCreationContent.StartingAge);
            session.ChangeCulture(start < 0 ? 0 : start, notify: false);
            session._panels = CharacterCreatorApi.CreatePanels(session.Snapshot(),
                (extension, ex) => CreatorLog.Error($"{extension.Id} could not add its panel", ex));
            session.ResetStats();
            Current = session;
            return true;
        }

        public static void End() => Current = null;

        public CreatorHero Snapshot() => new CreatorHero(Culture.StringId, IsFemale, Age.Age, StartSettlementId);

        public void CycleCulture(int step) => ChangeCulture(CreatorRules.Cycle(_cultureIndex, _cultures.Count, step), notify: true);

        public void ToggleSex()
        {
            var player = CharacterObject.PlayerCharacter;
            player.UpdatePlayerCharacterBodyProperties(player.GetBodyProperties(null), player.Race, !player.IsFemale);
            AfterSexOrFace(sexChanged: true);
        }

        public void CycleAge(int step)
        {
            _ageIndex = CreatorRules.Cycle(_ageIndex, CreatorRules.Ages.Count, step);
            ApplyAge();
            _stats.SetFree(Age.Focus, Age.Attributes, Age.SkillLevels);
            PushStatSpend();
            NotifyPanels();
        }

        public void CycleOutfit(int step)
        {
            _outfitIndex = CreatorRules.Cycle(_outfitIndex, _outfits.Count, step);
            ApplyOutfit();
        }

        /// <summary>The face editor closed with Done: it may have changed the sex, and its age slider is put back.</summary>
        public void AfterFaceEditor(bool wasFemale) => AfterSexOrFace(sexChanged: wasFemale != IsFemale);

        /// <summary>The name as typed in its box. It may be empty for now; Begin waits for one.</summary>
        public void Rename(string name)
        {
            FirstName = CreatorRules.CleanName(name);
            NameTyped = true;
        }

        public void RenameClan(string name)
        {
            ClanName = CreatorRules.CleanName(name);
            ClanTyped = true;
        }

        /// <summary>
        /// The dice by the name box: a new name from the culture's list (NameGenerator.GenerateFirstNameForPlayer in
        /// refs/1.5.7), not the one shown now where the list allows. It counts as untyped, so a new culture or sex
        /// rolls again to fit.
        /// </summary>
        public void RandomName()
        {
            FirstName = Reroll(FirstName, () => CreatorRules.CleanName(NewFirstName()));
            NameTyped = false;
        }

        /// <summary>
        /// The dice by the clan box: a clan name from the culture's list (NameGenerator.GenerateClanName, which names
        /// Vlandian clans after an origin town: the chosen start town, else one of the culture's towns). Kept like a typed name.
        /// </summary>
        public void RandomClanName()
        {
            var origin = (StartSettlementId.Length == 0 ? null : Settlement.Find(StartSettlementId))
                ?? Settlement.All.FirstOrDefault(s => s.IsTown && s.Culture == Culture)
                ?? Settlement.All.FirstOrDefault(s => s.IsTown);
            if (origin == null)
            {
                return;
            }

            ClanName = Reroll(ClanName, () => CreatorRules.CleanName(NameGenerator.Current.GenerateClanName(Culture, origin)?.ToString() ?? string.Empty));
            ClanTyped = true;
        }

        /// <summary>The dice by the banner: a random clan banner (Banner.CreateRandomClanBanner in refs/1.5.7), set as the editor's Done sets one.</summary>
        public void RandomBanner() => ApplyBanner(Banner.CreateRandomClanBanner());

        /// <summary>A few tries at a name that differs from the current one; an empty roll keeps the current one.</summary>
        private static string Reroll(string current, Func<string> roll)
        {
            var name = current;
            for (var i = 0; i < 5; i++)
            {
                name = roll();
                if (name.Length > 0 && name != current)
                {
                    return name;
                }
            }

            return name.Length > 0 ? name : current;
        }

        /// <summary>Starts at this town (its string id), or at the culture's starting point when empty.</summary>
        public void SetStartSettlement(string? settlementId)
        {
            StartSettlementId = settlementId ?? string.Empty;
            NotifyPanels();
        }

        /// <summary>How many more of this stat the hero can take before the game's cap.</summary>
        public int Room(CreatorStatKind kind, string id)
        {
            var hero = Hero.MainHero;
            var model = Campaign.Current?.Models?.CharacterDevelopmentModel;
            if (hero == null || model == null)
            {
                return 0;
            }

            switch (kind)
            {
                case CreatorStatKind.Attribute:
                    var attribute = FindAttribute(id);
                    return attribute == null ? 0 : model.MaxAttribute - hero.GetAttributeValue(attribute) - _stats.Added(kind, id);
                case CreatorStatKind.Focus:
                    var focusSkill = FindSkill(id);
                    return focusSkill == null ? 0 : model.MaxFocusPerSkill - hero.HeroDeveloper.GetFocus(focusSkill) - _stats.Added(kind, id);
                default:
                    var skill = FindSkill(id);
                    return skill == null ? 0 : (CreatorRules.MaxSkill - hero.GetSkillValue(skill) - _stats.AddedLevels(id)) / _stats.Rates.SkillStep;
            }
        }

        public bool CanAddStat(CreatorStatKind kind, string id) => _stats.CanAdd(kind, id, Room(kind, id), StatBudget);

        public void AddStat(CreatorStatKind kind, string id)
        {
            if (_stats.TryAdd(kind, id, Room(kind, id), StatBudget))
            {
                PushStatSpend();
            }
        }

        public void RemoveStat(CreatorStatKind kind, string id)
        {
            if (_stats.TryRemove(kind, id))
            {
                PushStatSpend();
            }
        }

        public static CharacterAttribute? FindAttribute(string id) => Attributes.All.FirstOrDefault(a => a.StringId == id);

        public static SkillObject? FindSkill(string id) => Skills.All.FirstOrDefault(s => s.StringId == id);

        /// <summary>The banner editor closed with Done. As CharacterCreationBannerEditorView.AffirmativeAction.</summary>
        public void ApplyBanner(Banner banner)
        {
            var primary = banner.GetPrimaryColor();
            var icon = banner.GetFirstIconColor();
            var clan = Clan.PlayerClan;

            // The editor edits clan.Banner in place, but a random banner is a new object: without this the clan keeps
            // its old banner (shown on the screen) and only the colours, and so the armour tint, change.
            // Clan.Banner has a public setter in refs/1.5.7 (Clan.cs).
            if (!ReferenceEquals(clan.Banner, banner))
            {
                clan.Banner = banner;
            }

            clan.Color = primary;
            clan.Color2 = icon;
            clan.UpdateBannerColor(primary, icon);
            _manager.CharacterCreationContent.SetMainClanBanner(banner);
        }

        public void Toggle(ICreatorPanel panel, string sectionId, string optionId)
        {
            Guard(panel, "pick", () => panel.Toggle(sectionId, optionId));
            PushStatSpend();
        }

        /// <summary>The panels that offer traits, in panel order.</summary>
        public IEnumerable<ICreatorTraits> TraitPanels => _panels.OfType<ICreatorTraits>();

        public bool HasTraits => TraitPanels.Any();

        /// <summary>Every panel's trait options with the panel that gave each. A failing panel offers none.</summary>
        public List<(ICreatorTraits Panel, CreatorOption Option)> TraitOptions()
        {
            var options = new List<(ICreatorTraits, CreatorOption)>();
            foreach (var panel in TraitPanels)
            {
                try
                {
                    foreach (var option in panel.GetTraitOptions() ?? (IReadOnlyList<CreatorOption>)Array.Empty<CreatorOption>())
                    {
                        if (option != null)
                        {
                            options.Add((panel, option));
                        }
                    }
                }
                catch (Exception ex)
                {
                    CreatorLog.Error($"Panel '{SafeTitle(panel as ICreatorPanel)}' failed to list its traits", ex);
                }
            }

            return options;
        }

        public void ToggleTrait(ICreatorTraits panel, string optionId)
        {
            try
            {
                panel.ToggleTrait(optionId);
            }
            catch (Exception ex)
            {
                CreatorLog.Error($"Panel '{SafeTitle(panel as ICreatorPanel)}' failed to pick trait {optionId}", ex);
            }

            PushStatSpend();
        }

        /// <summary>Null when every panel can finish, else the first reason one can't.</summary>
        public string? BlockReason()
        {
            if (FirstName.Length == 0)
            {
                return UI.CreatorTexts.NeedName;
            }

            if (ClanName.Length == 0)
            {
                return UI.CreatorTexts.NeedClanName;
            }

            if (_stats.Cost > StatBudget)
            {
                return UI.CreatorTexts.StatsOverBudget;
            }

            foreach (var panel in _panels)
            {
                try
                {
                    if (!panel.CanFinish(out var reason))
                    {
                        return string.IsNullOrEmpty(reason) ? panel.Title : reason;
                    }
                }
                catch (Exception ex)
                {
                    CreatorLog.Error($"Panel '{panel.Title}' failed its finish check; it is let through", ex);
                }
            }

            return null;
        }

        /// <summary>Puts the names, age points and panels' picks on the hero. Runs once, just before the game starts.</summary>
        public void Finish()
        {
            if (_finished)
            {
                return;
            }

            _finished = true;
            var hero = Hero.MainHero;
            var female = IsFemale ? 1 : 0;
            var first = GameTexts.FindText("str_generic_character_firstname");
            first.SetTextVariable("CHARACTER_FIRSTNAME", new TextObject(FirstName));
            first.SetTextVariable("CHARACTER_GENDER", female);
            var full = GameTexts.FindText("str_generic_character_name");
            full.SetTextVariable("CHARACTER_NAME", new TextObject(FirstName));
            full.SetTextVariable("CHARACTER_GENDER", female);
            hero.SetName(full, first);
            _manager.CharacterCreationContent.SetMainCharacterName(FirstName);

            if (ClanTyped)
            {
                var clanName = GameTexts.FindText("str_generic_clan_name");
                clanName.SetTextVariable("CLAN_NAME", new TextObject(ClanName));
                Clan.PlayerClan.ChangeClanName(clanName, clanName);
            }

            ApplyAge();
            ApplyStats(hero);

            var result = Snapshot();
            foreach (var panel in _panels)
            {
                Guard(panel, "finish", () => panel.OnFinish(result));
            }
        }

        /// <summary>Creation is over and the game has placed the party at the culture's start: move it to the chosen town.</summary>
        public void MoveToStart()
        {
            if (StartSettlementId.Length == 0)
            {
                return;
            }

            var settlement = Settlement.Find(StartSettlementId);
            var party = MobileParty.MainParty;
            if (settlement == null || party == null)
            {
                CreatorLog.Warn($"The start town {StartSettlementId} was not found; the party stays at the culture's start");
                return;
            }

            party.Position = settlement.GatePosition;
            if (GameStateManager.Current?.ActiveState is MapState mapState)
            {
                mapState.Handler.ResetCamera(resetDistance: true, teleportToMainParty: true);
                mapState.Handler.TeleportCameraToMainParty();
            }

            CreatorLog.Info($"The party starts at {StartSettlementId}");
        }

        /// <summary>The player left for the main menu.</summary>
        public void Cancel()
        {
            foreach (var panel in _panels)
            {
                Guard(panel, "cancel", panel.OnCancel);
            }
        }

        private void ChangeCulture(int index, bool notify)
        {
            _cultureIndex = index;
            var culture = Culture;
            var player = CharacterObject.PlayerCharacter;
            if (culture.DefaultCharacterCreationBodyProperty != null)
            {
                player.UpdatePlayerCharacterBodyProperties(culture.DefaultCharacterCreationBodyProperty.BodyPropertyMax, player.Race, player.IsFemale);
            }

            Hero.MainHero.Culture = culture;
            _manager.CharacterCreationContent.SetSelectedCulture(culture, _manager);
            if (!ClanTyped)
            {
                ClanName = Clan.PlayerClan.Name?.ToString() ?? string.Empty;
            }

            if (!NameTyped)
            {
                FirstName = NewFirstName();
            }

            RefreshOutfits();
            ApplyAge();
            if (notify)
            {
                NotifyPanels();
            }
        }

        private void AfterSexOrFace(bool sexChanged)
        {
            if (sexChanged)
            {
                if (!NameTyped)
                {
                    FirstName = NewFirstName();
                }

                RefreshOutfits();
            }

            ApplyAge();
            if (sexChanged)
            {
                NotifyPanels();
            }
        }

        private string NewFirstName() =>
            NameGenerator.Current.GenerateFirstNameForPlayer(Culture, IsFemale)?.ToString() ?? string.Empty;

        /// <summary>The outfits with an equipment roster for this culture and sex, keeping the current one if it has one.</summary>
        private void RefreshOutfits()
        {
            var keep = OutfitId;
            _outfits.Clear();
            foreach (var outfit in CreatorRules.Outfits)
            {
                if (Roster(outfit) != null)
                {
                    _outfits.Add(outfit);
                }
            }

            var found = _outfits.IndexOf(keep);
            _outfitIndex = found < 0 ? 0 : found;
            ApplyOutfit();
        }

        private MBEquipmentRoster? Roster(string outfit)
        {
            if (!_manager.CharacterCreationContent.TryGetEquipmentToUse(outfit, out var equipmentId))
            {
                return null;
            }

            var id = "player_char_creation_" + Culture.StringId + "_" + equipmentId + "_" + (IsFemale ? "f" : "m");
            return MBObjectManager.Instance.GetObject<MBEquipmentRoster>(id);
        }

        private void ApplyOutfit()
        {
            if (_outfits.Count == 0)
            {
                return;
            }

            var roster = Roster(OutfitId);
            if (roster == null)
            {
                return;
            }

            _manager.CharacterCreationContent.SelectedTitleType = OutfitId;
            var player = CharacterObject.PlayerCharacter;
            player.Equipment.FillFrom(roster.DefaultEquipment);
            var civilian = roster.GetRandomCivilianEquipment();
            if (civilian != null)
            {
                player.FirstCivilianEquipment.FillFrom(civilian);
            }
        }

        private void ApplyAge()
        {
            var age = Age.Age;
            _manager.CharacterCreationContent.StartingAge = age;
            Hero.MainHero.SetBirthDay(CampaignTime.YearsFromNow(-age));
            var player = CharacterObject.PlayerCharacter;
            var body = player.GetBodyProperties(null);
            body = FaceGen.GetBodyPropertiesWithAge(ref body, age);
            player.UpdatePlayerCharacterBodyProperties(body, player.Race, player.IsFemale);
        }

        /// <summary>The stat plan's free points and rates, from the age and the stat panel.</summary>
        private void ResetStats()
        {
            var panel = StatPanel;
            CreatorStatRates? rates = null;
            if (panel != null)
            {
                try
                {
                    rates = panel.StatRates;
                }
                catch (Exception ex)
                {
                    CreatorLog.Error("A panel failed to give its stat rates", ex);
                }
            }

            _stats.SetRates(rates);
            _stats.SetFree(Age.Focus, Age.Attributes, Age.SkillLevels);
            PushStatSpend();
        }

        private void PushStatSpend()
        {
            var panel = StatPanel;
            if (panel == null)
            {
                return;
            }

            try
            {
                panel.SetStatSpend(_stats.Cost);
            }
            catch (Exception ex)
            {
                CreatorLog.Error("A panel failed to take the stats' cost", ex);
            }
        }

        /// <summary>Adds the planned stats; the age's free points left over go to the hero unspent.</summary>
        private void ApplyStats(Hero hero)
        {
            var developer = hero.HeroDeveloper;
            foreach (var pair in _stats.All(CreatorStatKind.Attribute))
            {
                var attribute = FindAttribute(pair.Key);
                if (attribute != null)
                {
                    developer.AddAttribute(attribute, pair.Value, checkUnspentPoints: false);
                }
            }

            foreach (var pair in _stats.All(CreatorStatKind.Focus))
            {
                var skill = FindSkill(pair.Key);
                if (skill != null)
                {
                    developer.AddFocus(skill, pair.Value, checkUnspentFocusPoints: false);
                }
            }

            foreach (var pair in _stats.All(CreatorStatKind.Skill))
            {
                var skill = FindSkill(pair.Key);
                if (skill != null)
                {
                    developer.ChangeSkillLevel(skill, pair.Value * _stats.Rates.SkillStep, shouldNotify: false);
                }
            }

            developer.UnspentFocusPoints += _stats.UnusedFocus;
            developer.UnspentAttributePoints += _stats.UnusedAttributes;
            developer.ResetTotalXpForPlayerCharacter();
        }

        private void NotifyPanels()
        {
            var hero = Snapshot();
            foreach (var panel in _panels)
            {
                Guard(panel, "update", () => panel.OnHeroChanged(hero));
            }
        }

        private static void Guard(ICreatorPanel panel, string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                CreatorLog.Error($"Panel '{SafeTitle(panel)}' failed to {what}", ex);
            }
        }

        private static string SafeTitle(ICreatorPanel? panel)
        {
            if (panel == null)
            {
                return "?";
            }

            try
            {
                return panel.Title;
            }
            catch
            {
                return panel.GetType().Name;
            }
        }
    }
}
