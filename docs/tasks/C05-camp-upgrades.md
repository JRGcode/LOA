# C05: camp upgrades and company purpose (task notes)

## Goal

The camp menu gets a purpose. Adventurers pay gold to build camp upgrades, one at a time, and each tier gives a lasting bonus through the modifier service. The company also picks a purpose, which gives its own bonus and, later, decides which contracts find it. With this the core loop is complete: recruit a band, march, run low on provisions and build an upgrade.

## Decisions (user, this task)

- **Price:** gold only for now. Prestige prices come with the Prestige system.
- **Upgrades:** only ones whose effect works today, five of them:
  - Quartermaster's wagons: more provisions carried, fewer used.
  - Barracks tents: room for more bands.
  - Surgeon's tent: faster healing, fewer deaths among the struck down.
  - Scouts' lodge: map sight.
  - War chest: a bigger share of plundered gold.
  - Drill yard, Workshop and Shrine come later, with the systems they feed.
- **Building:** any time. A build counts down one day every day, wherever the party is. Pay up front; cancelling refunds every denar.
- **Purpose:** chosen from the camp menu, all six listed.
  - The first choice is free. A change after that costs 2000 gold and can be made once a campaign year.
  - Mercenary, Explorer and Freebooter give bonuses now.
  - Scholar, Legitimist and Brigand show "Its bonuses come with contracts" and give nothing yet.

## Game code checked (refs/1.5.7)

- **Healing:** `ComponentInterfaces/PartyHealingModel`, `GameComponents/DefaultPartyHealingModel` (`GetDailyHealingForRegulars`, `GetDailyHealingHpForHeroes`, `GetSurvivalChance`, which returns 1 when the blow can't kill), and `MapEventSide`, which calls `GetSurvivalChance` with the struck troop's party.
- **Sight:** `MapVisibilityModel` and `DefaultMapVisibilityModel` (`GetPartySpottingRange`, `MaximumSeeingRange`).
- **Battle rewards:** `BattleRewardModel` and `DefaultBattleRewardModel` (`GetExpectedLootedItemValueFromCasualty`, `GetLootGoldChances`, and the ship members).
- **Time:** `CampaignTime.DaysInYear`.
- **Menus and lists:** `CampaignGameStarter.AddGameMenuOption`, `MultiSelectionInquiryData`, `InquiryData`, `MBTextManager.SetTextVariable`.
- **Saving:** `IDataStore.SyncData` with `List<string>`, `string`, `int` and `double`.

## Files

- **Content:** `src/LOA.Content/ModuleData/LOA/camp/camp.xml`, the five upgrades and six purposes. Schema `schemas/Camp.xsd`.
- **Loading:** `Services/Content/CampTemplates.cs` and `CampDefinitions.cs`; `ContentSet` gains `CampUpgrades` and `CampPurposes`; `ContentLoader` reads `<Camp>`.
- **Logic** (`Systems/Camp`), no game code, unit tested:
  - `CampState`: tiers, the build under way, the purpose and the day it was chosen.
  - `CampService`: building, cancelling, the daily countdown, purpose choice and cooldown, and putting the bonuses in the modifier service.
  - `CampMath`: the battle-deaths and scaling sums the models use.
- **Game side** (`Systems/Camp`): `CampBehavior` (save, session start, daily tick, the switch), `CampUpgradeMenu` (header lines and three options in `loa_camp`), `CampTexts`.
- **Camp menu:** `Systems/Bands/CampMenu` adds the camp lines to its header and the camp options before **Break camp**.
- **Models** (`Integration/Models`), each wrapping BaseModel: `LoaPartyHealingModel`, `LoaMapVisibilityModel`, `LoaBattleRewardModel`; `LoaExplained` writes a stat breakdown into an `ExplainedNumber`.
- **Stat keys:** `party_healing`, `battle_deaths`, `map_sight` (flat), `battle_gold`, `battle_loot`.
- **Console:** `Integration/Console/LoaCampCommands`: `loa.camp_state`, `loa.finish_build`, `loa.set_upgrade <id> <tier>`, `loa.reset_purpose_cooldown`.
- **Settings:** `CampEnabled`, in a new MCM group, Camp.
- **Tests:** `tests/LOA.Tests/CampTests.cs`: loading and bad content, save round trip and damaged saves, every build and purpose rule, re-applying bonuses, the sums, and the shipped content.

## Save data

- No new save ids.
- New behaviour keys, recorded in `State/SaveIds.md`: `loa_camp_upgrades`, `loa_camp_build`, `loa_camp_build_tier`, `loa_camp_build_days_left`, `loa_camp_build_paid`, `loa_camp_purpose`, `loa_camp_purpose_day`.
- Old saves load with an empty camp and no purpose. The camp's bonuses are not saved: they are rebuilt from the state at session start, so a content change takes effect on load.

## Where the code differs from the design

- Gold only; no Prestige prices yet.
- Five upgrades, not eight. Drill yard, Workshop and Shrine wait for training, crafting and faith.
- Building runs any time, wherever the party is, not only while camped.
- **War chest** gives a bigger share of plundered battle gold, not "+10% gold from all sources". A bonus on all gold could be farmed by buying and selling.
- The gold and loot bonuses have no vanilla tooltip to join. They show in the upgrade and purpose hints, in `loa.camp_state` and in `loa.bonuses`.
- The purpose is changed from the camp menu for 2000 gold, once a campaign year, rather than for Prestige.
- Upgrades and purpose live in the camp menu, so they need the Bands switch on as well as Camp.

## Not done (later tasks)

- Prestige prices.
- Drill yard, Workshop and Shrine.
- The bonuses of Scholar, Legitimist and Brigand, and the contracts every purpose favours (the Contracts phase).
- A Gauntlet camp screen.
