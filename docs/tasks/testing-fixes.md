# Testing fixes after C12 to C14 (task notes)

## Goal

These are the changes the tester asked for after the C12, C13 and C14 in-game check:

1. Bands are about a quarter smaller. Bannerlord has no levies, so band strength has to make up for that.
2. Artifacts give nothing unless equipped. Their fame now needs them equipped too.
3. Contracts are posted near the player. A rare hard contract can still appear far away.
4. Paths are removed for now. The design section stays.
5. Each artifact type has its own image for each rarity.
6. Prestige shows on the camp screen and in the camp menu.
7. Choosing a purpose gives the company a themed name, unless the player has named it already.

## Design

The relevant design sections are:

- Troops and rewards: bands, artifacts, Prestige and Paths.
- Quests and story: contract boards.
- The camp screen.

Each place where the code now differs from the design has a comment on the design doc.

## What changed

| Point | Change | Files |
| --- | --- | --- |
| 1 | Every band size is cut by about 25% (T2 15 to 11, T3 12 to 9, T4 10 to 8, T5 8 to 6, T6 5 to 4) | `bands/*.xml` |
| 2 | Fame (daily Prestige) is paid only for an equipped artifact that isn't broken, the same rule as its bonuses | `ArtifactService` |
| 3 | Boards post only in the 3 towns nearest the player. Common offers more than 6 towns away are taken down. On each posting round there is a 10% chance of one tier 3 or higher offer in a farther town, and those stay up | `ContractService` |
| 4 | Paths are removed: code, content, schema, console commands, the camp screen tab, the `has_perk`, `path_level_at_least`, `add_path_xp` and `add_perk_point` scripts, and the `perk_point` reward. The design section and the C13 notes stay. Everything can be restored from commit ec3918b | many; see the C13 note |
| 5 | An artifact's art is looked up in this order: its own `art`, then `<type art>_<rarity>`, then the type's art, then the default. Placeholder PNGs for every type and rarity, plus the bases, are in `LoaArt/artifact/` | `ArtifactService.ArtOf`, `CampArt.Of`, `artifacts.xml`, `draw_placeholders.py` |
| 6 | "Prestige: N (+D a day)" shows under the camp screen's title, with a hint, and in the camp menu text | `PrestigeTexts`, `CampScreenVM`, `LoaCampScreen.xml`, `CampMenu` |
| 7 | Each purpose has `<NameWord part="first\|second">` lines. Choosing a purpose names the company "The {FIRST} {SECOND}", such as "The Royal Banner" for a Legitimist company. The name LOA gives is saved, and any other custom name counts as the player's and is kept | `CompanyName`, `CampUpgradeMenu`, `CampState`, `CampBehavior`, `Camp.xsd`, `camp.xml` |

## Save ids

- New: `loa_camp_name_given`, a string. An old save doesn't have it, so a custom name in that save counts as the player's.
- Retired: `loa_paths`. It must never be reused.
- `loa_reward_picks` has no new format. If a waiting pick offered a perk point, that option no longer parses and is dropped on load.

## Tests

The build has 0 warnings, all 712 unit tests pass, and the XML check finds 0 errors. The new tests cover:

- loading name words and the bad cases;
- the themed name picker, using a seeded random number generator;
- the check for whether the player chose the name;
- saving and loading the given name;
- whether every shipped purpose has its words;
- near, far and taken-down contract offers;
- fame only while equipped and not broken;
- art lookup by rarity;
- the daily Prestige sum;
- the new Prestige binding in the camp screen prefab.

The in-game check is in [testing-fixes-in-game-check.md](testing-fixes-in-game-check.md).
