# C12: artifacts (task notes)

## Goal

The adventurer can own **artifacts**: helms, blades, banners, relics and other named objects that give bonuses while they sit in a slot. They come from contract reward picks, from beaten spawned parties, from scripts and from the console. They wear down with use and break. Famed and illustrious ones bring Prestige just by being owned. Modders add artifact types, artifacts and name lists in XML.

## Design

"Troops and rewards" → Artifacts (node `c29075d1-235b`): four rarities (common, masterwork, famed, illustrious), personal slots and camp slots, generated names from culture word lists, unique named artifacts, durability and repairs, and fame from the rarer ones. The user asked for C12, C13 and C14 together, with one combined in-game check.

## Game code checked (refs/1.5.7)

- **Where the player is:** `MobileParty.MainParty`, `MobileParty.CurrentSettlement`, `Settlement.IsTown`, `Hero.IsPrisoner`.
- **Giving the item a unique artifact names:** `MobileParty.ItemRoster` and `ItemRoster.AddToCounts(ItemObject, int)`. `MBObjectManager.Instance.GetObject<ItemObject>(id)`, as `CampaignContracts.FindItem` already uses it.
- **Events:** `CampaignEvents.OnSessionLaunchedEvent`, `HourlyTickEvent`, `DailyTickEvent` and `OnPlayerBattleEndEvent` (an `IMbEvent<MapEvent>`, as `PartyHealCampaignBehavior` uses it).
- **Drops from spawned parties:** the destroyer check `SpawnBehavior` already makes when a spawned party is destroyed (`PartyBase.MainParty`).

## Plan and as built

- **Content:** `Services/Content/ArtifactTemplates.cs` and `ArtifactDefinitions.cs` (the `<Artifacts>` loader), registered in `ContentSet` as `ArtifactTypes`, `Artifacts` and `ArtifactNames`. The schema is `schemas/Artifacts.xsd`.
  - `<ArtifactType>` gives a slot, a noun and the `<Roll>` lines that generated artifacts draw from.
  - `<Artifact>` is either generated (a type and a rarity) or unique (its own name and fixed `<Modifier>` lines, and an optional game `item`).
  - `<ArtifactNames>` are culture word lists for generated names ("The Sturgian Bear-Helm").
  - Bad content is logged with its file and line and skipped. An unknown stat is a warning.
- **Slots:** five personal slots (helmet, armour, weapon, regalia, trinket) and four camp slots (banner, war table, reliquary, trophy rack). One artifact per slot. Equipping into a full slot swaps the old one out.
- **Rarity:** a generated artifact rolls 1 to 4 different bonuses (one per rarity step) from its type's rolls, scaled ×1, ×1.5, ×2 or ×3. Rolls go through `IRandom`. Flat rolls are whole and never 0.
- **Service:** `Systems/Artifacts/ArtifactService.cs`, with no game code.
  - `Grant`, `Equip`, `Unequip`, `Remove` and `Repair`.
  - `DailyTick` wears equipped artifacts using the campaign calendar and each rarity's service life. `BattleWear` adds wear scaled by rarity. Both use `artifact_wear`. At zero durability the artifact breaks and its bonuses return on repair. [Current wear balance and checks](artifact-wear-messenger-contract-tiers-in-game-check.md#artifact-service-life)
  - Repairs need a town and gold: the rarity's price (250, 600, 1,500 or 4,000) for the share missing, changed by `artifact_repair_cost`.
  - Fame: famed 0.5 and illustrious 1 Prestige a day, through the `prestige_daily` stat, paid even when broken or stored.
- **Bonuses:** every equipped bonus goes through the modifier service. The source id is `loa_artifact:<artifact id>` and the source name is the artifact's name, so the tooltip shows "The Oak Standard".
- **State:** `ArtifactState` holds the artifacts owned, each with its name parts, rolled bonuses, durability and a short history (found, broken, repaired; at most 12 lines, the "found" line always kept). It is saved in one key, `loa_artifacts`, recorded in `State/SaveIds.md`. No new save ids were needed. A generated artifact keeps its rolled name and bonuses, so a later content change doesn't reroll it.
- **Game side:** `Adapters/CampaignArtifacts.cs` (`IArtifactWorld`) and `ArtifactsBehavior`. The behaviour saves, wears, pays the fame and tells the player about new and broken artifacts on the next hour.
- **Sources:**
  - the reward kind `artifact` (`<Reward kind="artifact" artifact="loa:..."/>`). A unique artifact already owned isn't offered again;
  - spawn templates take `artifact=` and `artifact_chance=`. LOA's hill camp (50%), bandit gang (25%) and outlaw band (60%) drop one when beaten;
  - the scripts `give_artifact` and `has_artifact` (`artifact=`, `equipped=`).
- **Settings:** an MCM switch, **Artifacts** (default on). Off takes away every artifact bonus and its fame. The artifacts are kept and come back when it is on again.
- **Console:** `loa.artifacts`, `loa.give_artifact <template>`, `loa.equip_artifact <id>`, `loa.unequip_artifact <id>`, `loa.repair_artifact <id> [free]`, `loa.artifact_wear <amount>` and `loa.remove_artifact <id>`.
- **Shipped content:** `artifacts/artifacts.xml`. It has 9 types (one per slot), 33 artifacts and 7 culture name lists. Six artifacts are uniques: the Oak Standard, the Seal of the Old Senate, the Wolfskin Mantle, the Bow of the Endless Steppe, the Nahasa Astrolabe and the Lance of a Hundred Lists. The contract reward tables now offer artifacts at each tier.
- **New stats:** `artifact_wear`, `artifact_repair_cost` and `prestige_daily`.
- **Tests:** `tests/LOA.Tests/ArtifactTests.cs`, with 43 tests (31 test methods, some run with several inputs). They cover:
  - loading and every bad case, with the line;
  - uniques, generated names and borrowed culture words;
  - roll counts and ranges by rarity;
  - equip swaps, unequip, remove and the switch;
  - wear, breaking, `artifact_wear`, repair costs, the town and gold checks, and a forced repair;
  - fame;
  - save and load of every field, including texts that contain the separators;
  - the history cap, the scripts, and every shipped artifact being granted cleanly.
- **Bugs found by the tests and fixed:** a text that was just "-" loaded as null, and a history line whose text held "~" was dropped on load. Both now escape correctly.

## Differences from the design

A comment covering these points is posted on Artifacts in the Troops and rewards tab.

- **Not built yet:** commissioning an artifact from a smith, and claims on, or theft of, artifacts held by lords. They need the Intrigue and NPC adventurer phases.
- **Fame is paid daily, not monthly.** Daily payments are smoother, and they show in the `prestige_daily` tooltip.
- **Repairs are done in towns only,** by the town's smiths. Camp repairs could come with a camp attachment later.

## In-game check

Combined with C13 and C14: `docs/tasks/C12-C14-in-game-check.md`.
