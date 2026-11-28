# C13: paths (task notes)

> **Removed after testing.** The user decided Paths aren't needed for now, so the code, content, schema and the Paths tab were taken out after C12 to C14 were tested. The design section stays. Everything here can be restored from commit ec3918b. The `loa_paths` save key is retired and must never be reused.

## Goal

The adventurer grows along six **paths**: Martial, Stewardship, Diplomacy, Intrigue, Learning and Wanderer. Each path levels up from what the adventurer does, and each level is a point to spend on that path's perks. Perks are taken in order down three trees per path, and finishing a tree grants its trait. One path at a time is the **focus** and learns half again as fast. Modders add paths, trees, perks and the activities that feed them in XML.

## Design

"Troops and rewards" → Paths (node `c29075d1-235b`): six paths tied to the game's attributes, levels from activity, perk trees with a capstone trait, and a focus that can change once a year. The user asked for C12, C13 and C14 together, with one combined in-game check.

## Game code checked (refs/1.5.7)

- **Attributes:** `Hero.MainHero` and `Hero.GetAttributeValue(CharacterAttribute)`. `TaleWorlds.Core/DefaultCharacterAttributes.cs` creates the six attributes with the ids `vigor`, `control`, `endurance`, `cunning`, `social` and `intelligence`.
- **Battles won:** `CampaignEvents.OnPlayerBattleEndEvent`, with `MapEvent.HasWinner`, `MapEvent.WinningSide` and `MapEvent.PlayerSide`.
- **Settlements:** `CampaignEvents.SettlementEntered`, counted only for the main party.
- **Travel:** `MobileParty.GetPosition2D` and `Vec2.Distance` (TaleWorlds.Library/Vec2.cs), sampled on `HourlyTickEvent`.
- **The year:** `CampaignTime.DaysInYear` (84 in 1.5.7), already passed to `LoaServices` for the camp purpose.

## Plan and as built

- **Content:** `Services/Content/PathTemplates.cs` and `PathDefinitions.cs` (the `<Paths>` loader), registered in `ContentSet.Paths`. The schema is `schemas/Paths.xsd`.
  - `<Path>` names an attribute and holds `<Gain activity=".." xp=".."/>` lines and 1 to 4 `<Tree>`s.
  - A `<Tree>` holds 1 to 6 `<Perk>`s, taken in order, and an optional `<Trait>`. Perks and traits carry `<Modifier>` lines.
  - Activities are `battle_won`, `contract_done`, `camp_built`, `band_hired`, `artifact_found`, `artifact_repaired`, `settlement_discovered` and `travelled` (per 10 map units). An unknown activity is a warning.
- **Service:** `Systems/Paths/PathService.cs`, with no game code.
  - Levels: reaching level *l* takes 200 + 100 × (*l* − 1) more XP, so 200, 500, 900 and so on, up to level 15.
  - `AddXp` is raised by `path_xp` and by the path's own stat (`path_xp_martial` and so on). Levels gained wait in a queue, so the behaviour can announce them.
  - `TakePerk` spends a point of the perk's path, or a free point when the path has none. The perk before it in its tree must be taken first.
  - `SetFocus`: the first choice is free. After that, the focus can change once a campaign year. The focus is a +50% bonus on that path's XP stat, so it shows in the tooltip as "Path focus".
  - `DailyTick` gives every path 2 XP a day per level of its attribute.
  - `Record` turns an activity into XP for every path whose content lists it. `Travel` counts whole steps of 10 map units and keeps the rest. A jump of more than 30 in an hour is treated as a teleport, not travel. `Visit` counts the first visit to each settlement.
- **Bonuses:** perks, traits and the focus go through the modifier service. Source ids are `loa_path:perk:<id>`, `loa_path:trait:<tree id>` and `loa_path:focus`, and the source name is the perk's or trait's name.
- **State:** `PathState` holds XP and points spent per path, the free points, the perks taken, the focus and its day, the travel left over and the settlements visited. It is saved in one key, `loa_paths`, recorded in `State/SaveIds.md`. No new save ids were needed. The level-up queue isn't saved.
- **Game side:** `Adapters/CampaignPaths.cs` (`IPathWorld`) and `PathsBehavior`, which saves, feeds the activities and announces level-ups and traits. Camp builds and band hires are recorded where they happen (`CampBehavior`, `CampMenu`), and found and repaired artifacts in `ArtifactService`.
- **Sources of XP and points besides activities:**
  - the reward kind `perk_point` (`<Reward kind="perk_point" min="1" max="2"/>`). The contract reward tables offer it at every tier;
  - the scripts `add_path_xp` (`path=`, `xp=`), `add_perk_point` (`value=`), `has_perk` (`perk=`) and `path_level_at_least` (`path=`, `value=`);
  - LOA's supply run, defend villages, escort and bounty hunt contracts give their path XP on success.
- **Settings:** an MCM switch, **Paths** (default on). Off takes away every path bonus and stops XP. Progress is kept and comes back when it is on again.
- **Console:** `loa.paths`, `loa.add_path_xp <path> <xp>`, `loa.take_perk <perk>`, `loa.path_focus <path> [force]`, `loa.perk_point [count]` and `loa.path_activity <activity> [count]`.
- **Shipped content:** `paths/paths.xml` holds 6 paths, each with 3 trees of 5 perks and a trait (18 trees, 90 perks). What each path learns from:

  | Path | Attribute | Learns from |
  | --- | --- | --- |
  | Martial | Vigor | battles won 60, bands hired 15 |
  | Stewardship | Intelligence | camp builds 80, bands hired 20, travel 2 |
  | Diplomacy | Social | contracts done 70, new settlements 15 |
  | Intrigue | Cunning | contracts done 40, new settlements 20, battles won 15 |
  | Learning | Intelligence | artifacts found 80, artifacts repaired 40, camp builds 30 |
  | Wanderer | Endurance | travel 6, new settlements 30 |

- **New stats:** `path_xp`, and `path_xp_martial`, `path_xp_stewardship`, `path_xp_diplomacy`, `path_xp_intrigue`, `path_xp_learning` and `path_xp_wanderer`.
- **Tests:** `tests/LOA.Tests/PathTests.cs`, with 36 tests (26 test methods, some run with several inputs). They cover:
  - loading and every bad case, including the six-perk cap;
  - the XP curve, level-ups, the level cap, and XP being raised;
  - activities, travel steps and first visits;
  - daily attribute XP;
  - perk order, path and free points, traits, and the bonuses' sources;
  - the focus bonus, its cooldown and a forced change;
  - save and load, and bad lines;
  - the scripts;
  - the `perk_point` and `artifact` reward kinds;
  - every shipped perk being takeable, and every tree earning its trait.

## Differences from the design

A comment covering these points is posted on Paths in the Troops and rewards tab.

- **Trees have 5 perks, at most 6.** The camp screen's Paths tab shows six perks to a tree, so the loader and the schema cap a tree at six.
- **What a path learns from is content, not code.** Each path's `<Gain>` lines name its activities and amounts, so packs can retune them or feed a new path from the same activities.
- **Paths are open to every hero the player plays,** not only adventurer clans. The design ties paths to the adventurer start, but nothing in them depends on it. Gating them is easy to add if wanted.

## In-game check

Combined with C12 and C14: `docs/tasks/C12-C14-in-game-check.md`.
