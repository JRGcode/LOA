# C11: reward picks (task notes)

## Goal

A finished contract no longer pays only its base gold and Prestige. The player chooses **one of three rewards** drawn from a weighted table that the contract's tier names. A reward can be gold, Prestige, a band, a timed bonus, a skill gain, or attribute or focus points. Modders write the tables in XML and can add to LOA's own with `mode="merge"`.

## Design

"Troops and rewards" â†’ Reward picks (node `c29075d1-235b`), and its reward table (gold 500 to 3,000, Prestige 50 to 300, a band, a timed bonus, skill or character points). The user asked for C10 and C11 together, with one combined in-game check.

## Game code checked (refs/1.5.7)

- **Hero development:** `Hero.HeroDeveloper` and `HeroDeveloper.ChangeSkillLevel(SkillObject, int, bool)`. `UnspentAttributePoints` and `UnspentFocusPoints` have public setters. `Hero.GetSkillValue`.
- **Skills:** `Skills.All` (namespace `TaleWorlds.CampaignSystem.Extensions`), `SkillObject.StringId` and `SkillObject.Name`.
- **The popup:** `MBInformationManager.ShowMultiSelectionInquiry(MultiSelectionInquiryData, bool pauseGameActiveState)`, as `AlleyHelper` uses it. `MultiSelectionInquiryData(title, description, List<InquiryElement>, isExitShown, min, max, affirmativeText, negativeText, affirmativeAction, negativeAction, ...)`. `InquiryElement(object identifier, string title, ImageIdentifier image, bool isEnabled, string hint)`. The image may be null, as in `KingdomManagementVM`.
- **When to show it:** `CampaignEvents.HourlyTickEvent`, `Mission.Current` and `Campaign.Current.ConversationManager.IsConversationInProgress`.

## Plan and as built

- **Content:** `RewardTemplate.cs` (RewardKind, RewardEntry, RewardTable) and `RewardDefinitions.cs` (the `<Rewards>` loader). They are registered in `ContentSet.RewardTables` and loaded by `ContentLoader`. The schema is `schemas/Rewards.xsd`.
- **Contract tiers:** a `rewards="table id"` attribute on `<Tier>`, in the loader and in `Contracts.xsd`.
- **Service:** `Systems/Rewards/RewardService.cs`.
  - `Draw` picks up to 3 different entries by weight, without replacement. It leaves out entries the game can't give right now: bands while bands are off or the template is missing, bonuses on an unknown stat, and unknown skills. It then rolls the amounts.
  - Prestige is raised by `prestige_gain` when the pick is drawn, so the popup shows what will be paid.
  - An "any" skill rolls only from skills not already in the pick.
  - `Offer` queues a pick. `Choose` gives the reward and spends the pick. `Discard` drops it.
- **State:** `RewardState` holds the waiting picks. They are saved in one key, `loa_reward_picks`, recorded in `State/SaveIds.md`. No new save ids were needed.
- **Game side:**
  - `Adapters/CampaignRewards.cs` implements `IRewardWorld` through `HeroDeveloper`.
  - `RewardsBehavior` saves the picks and shows the oldest one on the hourly map tick. It never shows during a mission or a conversation, and never shows two at once. The popup can't be closed without choosing.
- **The contract hook:** `ContractService.Succeed` offers the tier's pick. `ContractEnd.Pick` carries the pick. The source name is the contract's title, taken from the new `IContractJournal.Title`.
- **Bonuses:** they go through the modifier service. The source id is `loa:reward:<pick id>` and the source name is the contract title, so the bonus shows in the stat's tooltip under that contract. They end after `days`.
- **Settings:** an MCM switch, **Reward picks**, in the Contracts group (default on). When it is off, contracts offer no picks and waiting picks are held until it is back on.
- **Console:** `loa.rewards`, `loa.reward_pick <table>`, `loa.reward_show` and `loa.reward_discard <id>`.
- **Shipped content:** `rewards/rewards.xml` holds `loa:contract_small`, `loa:contract_medium` and `loa:contract_large`, for tiers 1, 2 and 3 of every contract. The ranges follow the design table. Every table has at least 3 non-band entries, so a pick is full even with bands off.
- **New stat names for tooltips:** `contract_gold` ("Contract pay") and `prestige_gain` ("Prestige gained").
- **Tests:** `tests/LOA.Tests/RewardTests.cs`, 49 tests. They cover:
  - loading and every bad case, warnings, merge and remove;
  - the contract `rewards` attribute;
  - three distinct options, rolled ranges and the spread by weight;
  - "any" skills, and leaving out entries the game can't give;
  - bands off, and Prestige raised;
  - each grant kind, and the bonus's source and end day;
  - failed grants, wrong ids, discard, and save and load;
  - a contract success offering its pick, and no pick when there should be none;
  - shipped content: every tier names a table that exists, every band and stat exists, and every table can fill a pick.

  513 tests pass, the build has 0 warnings, and the XML is valid.

## Differences from the design

- **Kinds not built yet:** artifact, perk point, specialist and story hook rewards. Their systems (artifacts, paths, specialists, chains) come in later phases. Each will be added as a new `kind`. A comment covering all four points below is posted on "Reward picks" in the Troops and rewards tab.
- **Bands are named, not chosen by culture.** A table lists explicit band ids, one per culture, at each tier. A pick can offer a band from a culture other than the player's. A culture-aware "band of the giver's culture" kind can come later, if wanted.
- **When the popup shows.** The design doesn't say. Picks show on the next hourly tick on the map, never during a battle, mission or conversation. A pick waits across saves until it is chosen.
- **Only contracts offer picks for now.** Events and decisions will name tables the same way when those systems land.

## In-game check

Combined with C10: `docs/tasks/C10-C11-in-game-check.md`.
