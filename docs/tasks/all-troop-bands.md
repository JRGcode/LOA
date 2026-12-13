# Task: A band for every game troop

## Goal
Every soldier the game has can be a band. Troops that had no band, mercenaries and bandits included, get one now. They're locked, the way the Sword Sisters are, until decisions, chains or rewards add conditions for recruiting them.

## Design
"Troops and rewards", Unit acquisition. Decisions made with the user:
- Every missing unit gets a band, not just mercenaries and bandits.
- All new bands are `recruitable="false"`. The camp doesn't list them and NPC adventurers don't buy them until something unlocks them. `loa.give_band` reaches them for testing.

Later change: the troops of each culture's regular (non-noble) upgrade tree and the War Sails marines are recruitable from the camp. Noble lines, tier 1 recruits, militia and caravan crews stay locked.

## What was added (238 bands)
| File | Bands |
| --- | --- |
| `bands/mercenaries.xml` (new) | 10 eastern and western mercenaries, tiers 3 to 5 |
| `bands/bandits.xml` (new) | 27: looters, deserters, mounted pillagers and ransackers, the five regional gangs from bandit to boss, and the three town gangster tiers |
| `bands/minor_factions.xml` (new) | 42: three tiers for each of the 14 minor clans |
| `bands/war_sails.xml` (new, `optional="true"`) | 48: marines, naval caravan crews, vlandian sea traders, southern pirates, the Sea Hounds, the Vlandian fortune seekers |
| culture files, locked section at the end | 15 to 18 each: the tier 1 recruit, the noble line, militia archers and spearmen, and caravan crews. `nord.xml` also gets its own (`optional="true"`) |

Sizes follow the culture bands: T1 13, T2 11, T3 9, T4 8, T5 6.

**Left out on purpose:** scene-only troops (town and castle guards, tournament and training dummies), and War Sails story troops (`naval_storyline_alley_fight_enemy`, `sea_hound_captivity`, `captivity_troops`, `gangradirs_kin_*`).

## Acceptance criteria
- [x] Every soldier, mercenary, bandit, caravan and gangster troop in SandBoxCore, SandBox and NavalDLC has a band, except the ones left out above
- [x] All new bands are locked, and War Sails bands are optional
- [x] Tests: `EveryOtherGameTroopHasALockedBand`, `WarSailsBandsAreOptionalBecauseTheirTroopsComeWithTheDlc`
- [x] Build, tests and XML check pass

## In-game check
1. Start or load a campaign with LOA. In LOA's log, the "Checked band troops" line should list 238 more usable bands than before, with no dropped band errors. Without War Sails, the Nord and War Sails bands are skipped with no error.
2. Open the camp's recruit list. It should look the same as before: none of the new bands are offered.
3. Run `loa.give_band loa:eastern_mercenary`, `loa.give_band loa:looter`, `loa.give_band loa:ghilman_tier_2` and `loa.give_band loa:vlandian_knight`. Each adds a full band to the party with the right troop, shown on the camp's Bands tab.
4. With War Sails, run `loa.give_band loa:empire_marine_t5` and `loa.give_band loa:southern_pirates_chief`. Both add a band.
5. Save, load, and check the bands from steps 3 and 4 are still there.
