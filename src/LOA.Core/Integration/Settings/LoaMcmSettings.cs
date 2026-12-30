using LOA.Services;
using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base.Global;
using TaleWorlds.Localization;

namespace LOA.Integration.Settings
{
    /// <summary>
    /// LOA's page in Mod Options (MCM). MCM finds this class itself. Every system adds its on/off switch here.
    /// Checked against MCM 5.12.3: AttributeGlobalSettings&lt;T&gt;, SettingPropertyBool (v2), SettingPropertyGroup.
    /// </summary>
    public sealed class LoaMcmSettings : AttributeGlobalSettings<LoaMcmSettings>, ILoaSettings
    {
        public override string Id => "LOA_v1";

        /// <summary>
        /// The page's name in the Mod Options list. Localized here, because MCM shows the settings' DisplayName as it
        /// is and the raw "{=...}" id would show in the title.
        /// </summary>
        public override string DisplayName => new TextObject("{=loa_settings_title}Life of Adventure").ToString();

        public override string FolderName => "LOA";

        public override string FormatType => "json2";

        [SettingPropertyBool("{=loa_settings_lockdown}Recruitment lockdown", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_lockdown_hint}Adventurers can't recruit volunteers or prisoners, so gold and rewards are the only ways to grow an army. AI lords recruit as normal. Off restores vanilla recruitment.")]
        [SettingPropertyGroup("{=loa_settings_group_recruitment}Recruitment", GroupOrder = 0)]
        public bool RecruitmentLockdown { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_lockdown_prisoners}Also close prisoner recruitment", Order = 1, RequireRestart = false,
            HintText = "{=loa_settings_lockdown_prisoners_hint}With the lockdown on, adventurers' prisoners never become recruitable. Off closes volunteers only.")]
        [SettingPropertyGroup("{=loa_settings_group_recruitment}Recruitment", GroupOrder = 0)]
        public bool LockdownIncludesPrisoners { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_content_packs}Load content packs from other modules", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_content_packs_hint}Load LOA events, scripts and other content from other modules. Off loads only LOA's own content. Takes effect at the next campaign start or loa.reload.")]
        [SettingPropertyGroup("{=loa_settings_group_content}Content packs", GroupOrder = 1)]
        public bool LoadContentPacks { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_calradia_content}Calradia content", Order = 1, RequireRestart = false,
            HintText = "{=loa_settings_calradia_content_hint}Events, bands, starts and other content written for Calradia's towns, cultures and troops. Switch it off for a total conversion with its own world; LOA's systems and its setting-free content stay. An overhaul's content pack can also switch it off. Takes effect at the next campaign start or loa.reload.")]
        [SettingPropertyGroup("{=loa_settings_group_content}Content packs", GroupOrder = 1)]
        public bool CalradiaContent { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_bands_camp}Bands and camp recruitment", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_bands_camp_hint}Troops come in bands, recruited and refilled from your camp (press X on the map), in place of tavern mercenaries for adventurers. Off closes the camp and brings tavern mercenaries back; troops already in the party stay.")]
        [SettingPropertyGroup("{=loa_settings_group_bands}Bands", GroupOrder = 2)]
        public bool BandsEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_camp_screen}Camp screen", Order = 1, RequireRestart = false,
            HintText = "{=loa_settings_camp_screen_hint}X opens the camp screen: the camp's buildings, your bands and the company purpose in one window. Off, X opens the camp menu instead, whose lists do the same things.")]
        [SettingPropertyGroup("{=loa_settings_group_bands}Bands", GroupOrder = 2)]
        public bool CampScreenEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_officers}Camp officers", Order = 2, RequireRestart = false,
            HintText = "{=loa_settings_officers_hint}Companions and family in your party can hold camp posts, such as Paymaster or Physician, and give a bonus that grows with their aptitude, learning its skills each day. Off stops the bonuses and the learning; who holds each post is kept.")]
        [SettingPropertyGroup("{=loa_settings_group_bands}Bands", GroupOrder = 2)]
        public bool OfficersEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_camp_map_button}Camp button on the map bar", Order = 3, RequireRestart = false,
            HintText = "{=loa_settings_camp_map_button_hint}Adds a Camp button to the map's bottom bar, just before its last button, with a red mark when artifact commissions are waiting. It opens what X opens. Off, the button is not added the next time the map opens; X still works.")]
        [SettingPropertyGroup("{=loa_settings_group_bands}Bands", GroupOrder = 2)]
        public bool CampMapButtonEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_provisions}Provisions replace food", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_provisions_hint}Your company lives on provisions, bought in towns and used up on the march: more on hard ground, less on roads. At zero your men starve and die. Off brings vanilla food back; your stockpile is kept for when you switch it on again.")]
        [SettingPropertyGroup("{=loa_settings_group_upkeep}Upkeep", GroupOrder = 3)]
        public bool ProvisionsEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_wages_off}No troop wages for adventurers", Order = 1, RequireRestart = false,
            HintText = "{=loa_settings_wages_off_hint}Your party pays no daily wages. Men are paid in provisions, loot and glory instead. Off restores vanilla wages.")]
        [SettingPropertyGroup("{=loa_settings_group_upkeep}Upkeep", GroupOrder = 3)]
        public bool AdventurerWagesOff { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_camp}Camp upgrades and purpose", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_camp_hint}Build upgrades at your camp with gold and days, and choose what your company is for. Each gives standing bonuses. Off removes those bonuses and hides them from the camp; what you built is kept for when you switch it on again.")]
        [SettingPropertyGroup("{=loa_settings_group_camp}Camp", GroupOrder = 4)]
        public bool CampEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_spawner}Spawned quest parties", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_spawner_hint}Contracts and events put their own parties on the map: raiders, smugglers, bounty riders. Off removes every such party within the hour and spawns no more; what they belonged to may fail.")]
        [SettingPropertyGroup("{=loa_settings_group_spawner}Quest parties", GroupOrder = 5)]
        public bool SpawnerEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_contracts}Contracts", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_contracts_hint}Town notables post work on a contract board: clear the road, and more to come. Contracts pay gold, Prestige and the giver's favour. Off cancels every contract with no penalty and hides the board; Prestige you earned is kept. Contracts need Spawned quest parties on.")]
        [SettingPropertyGroup("{=loa_settings_group_contracts}Contracts", GroupOrder = 6)]
        public bool ContractsEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_contract_icons}Contract icons on the map", Order = 1, RequireRestart = false,
            HintText = "{=loa_settings_contract_icons_hint}Shows a large icon above every town that has contract work on offer, picked by the kind of work. Hover over it to read the offer. Off hides the icons; the boards still work.")]
        [SettingPropertyGroup("{=loa_settings_group_contracts}Contracts", GroupOrder = 6)]
        public bool ContractMapIcons { get; set; } = true;

        /// <summary>
        /// Not on the Mod Options page since batch 5, and always on. LOA's own contracts name no reward table, so the
        /// pick pop-up only comes for a content pack's contract that names one.
        /// </summary>
        public bool RewardPicksEnabled => true;

        [SettingPropertyBool("{=loa_settings_contract_colours}Contract party colours", Order = 3, RequireRestart = false,
            HintText = "{=loa_settings_contract_colours_hint}Parties spawned for contracts get their own name colour on the map: gold for caravans and other friendly parties, violet for raiders, outlaws and other enemies. Off keeps the game's usual colours.")]
        [SettingPropertyGroup("{=loa_settings_group_contracts}Contracts", GroupOrder = 6)]
        public bool ContractPartyColours { get; set; } = true;

        [SettingPropertyInteger("{=loa_settings_contract_visit_days}Days away before new work", 0, 60, "0", Order = 4, RequireRestart = false,
            HintText = "{=loa_settings_contract_visit_days_hint}Entering a town you haven't visited for this many days posts one to three new contracts in it and the towns around it. 0 posts new work on every visit.")]
        [SettingPropertyGroup("{=loa_settings_group_contracts}Contracts", GroupOrder = 6)]
        public int ContractVisitDays { get; set; } = 15;

        [SettingPropertyBool("{=loa_settings_artifacts}Artifacts", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_artifacts_hint}Rare helms, banners, relics and other artifacts, won from rewards and foes, that fill nine slots and give their bonuses while equipped. They wear down and are repaired in towns. Famed ones add Prestige each day. Off takes their bonuses and Prestige away within the hour; artifacts you hold are kept.")]
        [SettingPropertyGroup("{=loa_settings_group_artifacts}Artifacts", GroupOrder = 7)]
        public bool ArtifactsEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_artifact_commissions}Artifact commissions", Order = 2, RequireRestart = false,
            HintText = "{=loa_settings_artifact_commissions_hint}Companions and family can propose expeditions to find artifacts. Turning this off pauses funded expeditions.")]
        [SettingPropertyGroup("{=loa_settings_group_artifacts}Artifacts", GroupOrder = 7)]
        public bool ArtifactCommissionsEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_trait_bonuses}Trait bonuses", Order = 1, RequireRestart = false,
            HintText = "{=loa_settings_trait_bonuses_hint}Applies personality and leveled trait bonuses. Turning this off pauses leveled trait XP and removes the bonuses by the next day. Your progress is saved.")]
        [SettingPropertyGroup("{=loa_settings_group_artifacts}Artifacts", GroupOrder = 7)]
        public bool TraitBonusesEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_events}Random events", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_events_hint}Story events that come up on the road, in towns and after battles, with choices, skill checks and outcomes. Off stops new random events; events that belong to a story under way still come.")]
        [SettingPropertyGroup("{=loa_settings_group_events}Events and stories", GroupOrder = 8)]
        public bool EventsEnabled { get; set; } = true;

        [SettingPropertyFloatingInteger("{=loa_settings_event_frequency}Event frequency", 0f, 3f, "0.0", Order = 1, RequireRestart = false,
            HintText = "{=loa_settings_event_frequency_hint}How often random events try to come up. 1 is normal, 0.5 half as often, 2 twice as often. There are always at least two days between random events.")]
        [SettingPropertyGroup("{=loa_settings_group_events}Events and stories", GroupOrder = 8)]
        public float EventFrequency { get; set; } = 1f;

        [SettingPropertyBool("{=loa_settings_vanilla_incidents}Game incidents in LOA's window", Order = 5, RequireRestart = false,
            HintText = "{=loa_settings_vanilla_incidents_hint}The game's own popups when you leave a town or village, finish a battle, make camp or sail show in LOA's event window, with LOA's art and effect lists, instead of the game's. The text, options and results are still the game's. Off keeps the game's popups.")]
        [SettingPropertyGroup("{=loa_settings_group_events}Events and stories", GroupOrder = 8)]
        public bool VanillaIncidentsInLoa { get; set; }

        [SettingPropertyBool("{=loa_settings_decisions}Decisions", Order = 2, RequireRestart = false,
            HintText = "{=loa_settings_decisions_hint}The Decisions tab in the camp screen: feasts, commissions and other actions you choose to take, each with its cost and outcome shown first. Off hides the tab.")]
        [SettingPropertyGroup("{=loa_settings_group_events}Events and stories", GroupOrder = 8)]
        public bool DecisionsEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_chains}Story chains", Order = 3, RequireRestart = false,
            HintText = "{=loa_settings_chains_hint}Stories in several stages that branch on your choices and end with an outcome, followed in the Stories tab of the camp screen. Off stops new stories from starting; stories under way wait until it is back on.")]
        [SettingPropertyGroup("{=loa_settings_group_events}Events and stories", GroupOrder = 8)]
        public bool ChainsEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_intrigue}Intrigue", Order = 4, RequireRestart = false,
            HintText = "{=loa_settings_intrigue_hint}Favours lords and notables owe you for their quests, the secrets your spymaster finds, and calling them in when you speak to them. Followed in the Intrigue tab of the camp screen. Off hides the tab and the favour lines; favours already owed wait until it is back on.")]
        [SettingPropertyGroup("{=loa_settings_group_events}Events and stories", GroupOrder = 8)]
        public bool IntrigueEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_starts}Life of Adventure start screen", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_starts_hint}Adds Life of Adventure to the main menu: start as a featured adventurer, a random one, or your own with LOA's starting picks. Off hides the menu entry; new games through Sandbox play as before.")]
        [SettingPropertyGroup("{=loa_settings_group_starts}Starting a game", GroupOrder = 9)]
        public bool StartsEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_landing}Landing", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_landing_hint}Found a realm of your own from the camp's Decisions tab once you hold a town or castle, or become landed when a liege grants you one. Landed, towns and villages raise men for you again, and the camp is kept while its bonuses ease to a quarter over a month. Abandon your realm to take to the road again and the camp's bonuses come back whole. Off hides the realm decisions and leaves your clan as it is.")]
        [SettingPropertyGroup("{=loa_settings_group_landing}Lands and realms", GroupOrder = 10)]
        public bool LandingEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_heirs}Heirs", Order = 1, RequireRestart = false,
            HintText = "{=loa_settings_heirs_hint}Name an heir from the camp's Decisions tab: a grown member of your family or a companion, who swears into the family. Should you die, your heir joins the company first, so whoever you play on as finds the camp, bands and men as they stand. Off hides the decision and leaves the game's own heir choice as it is.")]
        [SettingPropertyGroup("{=loa_settings_group_landing}Lands and realms", GroupOrder = 10)]
        public bool HeirsEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_restoration}Culture restorations", Order = 2, RequireRestart = false,
            HintText = "{=loa_settings_restoration_hint}When your people's realm is wiped from the map, take up its cause from the camp's Decisions tab: war on every realm holding its lands, then hand the lands you win to one of its noble clans as the restored realm. Off hides these decisions.")]
        [SettingPropertyGroup("{=loa_settings_group_landing}Lands and realms", GroupOrder = 10)]
        public bool RestorationEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_npc_adventurers}NPC adventurers", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_npc_adventurers_hint}Other adventurer companies ride the map, take contracts from the same boards you use, and can be met and hired for a while. Off stops new companies from appearing and leaves the ones there are where they stand.")]
        [SettingPropertyGroup("{=loa_settings_group_npc_adventurers}Other adventurers", GroupOrder = 11)]
        public bool NpcAdventurersEnabled { get; set; } = true;

        [SettingPropertyInteger("{=loa_settings_npc_adventurer_cap}Most companies at once", 0, 40, "0", Order = 1, RequireRestart = false,
            HintText = "{=loa_settings_npc_adventurer_cap_hint}How many NPC adventurer companies can be on the map. The world replaces losses below four companies, or below this limit if it is lower. The population grows by one a day up to this limit.")]
        [SettingPropertyGroup("{=loa_settings_group_npc_adventurers}Other adventurers", GroupOrder = 11)]
        public int NpcAdventurerCap { get; set; } = 15;

        [SettingPropertyFloatingInteger("{=loa_settings_contract_strength}Contract enemy strength", 1f, 3f, "0.00", Order = 9, RequireRestart = false,
            HintText = "{=loa_settings_contract_strength_hint}Multiplies the men in the parties contracts send against you, and above 1 makes them better trained. Affects parties spawned from now on.")]
        [SettingPropertyGroup("{=loa_settings_group_contracts}Contracts", GroupOrder = 6)]
        public float ContractStrength { get; set; } = 1.75f;

        [SettingPropertyBool("{=loa_settings_activities}Activities", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_activities_hint}Outings you plan from the camp's Decisions tab, such as a hunt: pick a place on the map, ride there, and make the choices that decide how it goes. Off hides them and ends one under way.")]
        [SettingPropertyGroup("{=loa_settings_group_activities}Activities", GroupOrder = 12)]
        public bool ActivitiesEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_hunt}The hunt", Order = 1, RequireRestart = false,
            HintText = "{=loa_settings_hunt_hint}Hunt game near a village for a trophy, prestige and renown. Off hides the hunt and ends one under way.")]
        [SettingPropertyGroup("{=loa_settings_group_activities}Activities", GroupOrder = 12)]
        public bool HuntEnabled { get; set; } = true;

        [SettingPropertyInteger("{=loa_settings_activity_dilemmas}Choices in an activity", 5, 8, "0", Order = 2, RequireRestart = false,
            HintText = "{=loa_settings_activity_dilemmas_hint}How many choices come up during an activity before its outcome. More choices take longer and move the chance further either way.")]
        [SettingPropertyGroup("{=loa_settings_group_activities}Activities", GroupOrder = 12)]
        public int ActivityDilemmas { get; set; } = 5;
    }
}
