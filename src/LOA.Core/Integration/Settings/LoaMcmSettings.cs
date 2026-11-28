using LOA.Services;
using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base.Global;

namespace LOA.Integration.Settings
{
    /// <summary>
    /// LOA's page in Mod Options (MCM). MCM finds this class itself. Every system adds its on/off switch here.
    /// Checked against MCM 5.12.3: AttributeGlobalSettings&lt;T&gt;, SettingPropertyBool (v2), SettingPropertyGroup.
    /// </summary>
    public sealed class LoaMcmSettings : AttributeGlobalSettings<LoaMcmSettings>, ILoaSettings
    {
        public override string Id => "LOA_v1";

        public override string DisplayName => "{=loa_settings_title}Life of Adventure";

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

        [SettingPropertyBool("{=loa_settings_bands_camp}Bands and camp recruitment", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_bands_camp_hint}Troops come in bands, recruited and refilled from your camp (press X on the map), in place of tavern mercenaries for adventurers. Off closes the camp and brings tavern mercenaries back; troops already in the party stay.")]
        [SettingPropertyGroup("{=loa_settings_group_bands}Bands", GroupOrder = 2)]
        public bool BandsEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_camp_screen}Camp screen", Order = 1, RequireRestart = false,
            HintText = "{=loa_settings_camp_screen_hint}X opens the camp screen: the camp's buildings, your bands and the company purpose in one window. Off, X opens the camp menu instead, whose lists do the same things.")]
        [SettingPropertyGroup("{=loa_settings_group_bands}Bands", GroupOrder = 2)]
        public bool CampScreenEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_officers}Camp officers", Order = 2, RequireRestart = false,
            HintText = "{=loa_settings_officers_hint}Companions and family in your party can hold camp posts, such as Paymaster or Physician, and give a bonus that grows with their aptitude. Off stops the bonuses; who holds each post is kept.")]
        [SettingPropertyGroup("{=loa_settings_group_bands}Bands", GroupOrder = 2)]
        public bool OfficersEnabled { get; set; } = true;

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

        [SettingPropertyBool("{=loa_settings_reward_picks}Reward picks", Order = 2, RequireRestart = false,
            HintText = "{=loa_settings_reward_picks_hint}A finished contract lets you choose one of three rewards: gold, Prestige, a band, a timed bonus, a skill or character points. Off pays only the contract's base gold and Prestige; picks you were already offered wait until it is back on.")]
        [SettingPropertyGroup("{=loa_settings_group_contracts}Contracts", GroupOrder = 6)]
        public bool RewardPicksEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_contract_colours}Contract party colours", Order = 3, RequireRestart = false,
            HintText = "{=loa_settings_contract_colours_hint}Parties spawned for contracts get their own name colour on the map: gold for caravans and other friendly parties, violet for raiders, outlaws and other enemies. Off keeps the game's usual colours.")]
        [SettingPropertyGroup("{=loa_settings_group_contracts}Contracts", GroupOrder = 6)]
        public bool ContractPartyColours { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_artifacts}Artifacts", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_artifacts_hint}Rare helms, banners, relics and other artifacts, won from rewards and foes, that fill nine slots and give their bonuses while equipped. They wear down and are repaired in towns. Famed ones add Prestige each day. Off takes their bonuses and Prestige away within the hour; artifacts you hold are kept.")]
        [SettingPropertyGroup("{=loa_settings_group_artifacts}Artifacts", GroupOrder = 7)]
        public bool ArtifactsEnabled { get; set; } = true;

        [SettingPropertyBool("{=loa_settings_paths}Paths", Order = 0, RequireRestart = false,
            HintText = "{=loa_settings_paths_hint}Six paths of growth (Martial, Stewardship, Diplomacy, Intrigue, Learning, Wanderer) that level up from what you do and buy perks in their trees. Off takes the perks' bonuses away within the hour and stops path XP; your progress is kept.")]
        [SettingPropertyGroup("{=loa_settings_group_paths}Paths", GroupOrder = 8)]
        public bool PathsEnabled { get; set; } = true;
    }
}
