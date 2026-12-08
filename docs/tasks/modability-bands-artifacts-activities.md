# Modability: auto bands, generated rarities, general activities

Roadmap phase: Activities (before the modding release). Design: [Troops and rewards → Unit acquisition](https://claude.ai/artifact/3ovgWHk3h7XPifHwYzPm6k), [Artifacts](https://claude.ai/artifact/3ovgWHk3h7XPifHwYzPm6k) and [Activities → The hunt](https://claude.ai/artifact/3ovgWHk3h7XPifHwYzPm6k). Done when an overhaul's troops get bands with no XML per troop, an artifact type gives one artifact per rarity with no XML per rarity, and a second activity (such as a course of study in towns) can be written in XML alone.

## What changed

- **Auto bands** (`AutoBands.cs`, `bands/auto.xml`, `schemas/Bands.xsd`). An `<AutoBands>` rule makes a band for every game troop it covers that no `<Band>` names, once the campaign's troops have loaded: id `<rule namespace>:auto_<troop id>`, the troop's culture, a size by tier, `bandit="true"` for bandits, recruitable at tiers 2 to 5. It can be filtered by `minTier`, `maxTier`, `occupations`, `cultures` and `exclude` (with `*` and `?`), and it takes `sizes` and `recruitable`. LOA ships `loa:every_troop`, which leaves out multiplayer, tournament, story, tutorial and quest troops. In an unmodded game every regular troop already has a `<Band>`, so it adds nothing there. It runs at session launch and again on `loa.reload`.
- **Generated rarity artifacts** (`ArtifactDefinitions.AddRarityArtifacts`). Every artifact type with a `<Roll>` gets `<type>_common`, `_masterwork`, `_famed` and `_illustrious`, unless an `<Artifact>` with that id is written. The 24 trophy artifacts in `artifacts/trophies.xml` and the per-rarity artifacts in `artifacts/artifacts.xml` were removed, since they are now generated. `give_activity_trophy` also takes `illustrious`.
- **Activities, generalised** (`ActivityDefinitions.cs`, `ActivityService.cs`, the UI, `schemas/Activities.xsd`):
  - `<Quarry>` is now `<Pursuit>`, and its `trophy` is optional. The scripts `activity_quarry_is` and `choose_activity_quarry` are now `activity_pursuit_is` and `choose_activity_pursuit`, and the text variables `{QUARRY}` and `{QUARRY_<RISK>}` are now `{PURSUIT}` and `{PURSUIT_<RISK>}`. The hunt's own ids (`loa:hunt_quarry`, `loa_hunt_quarry_*`) are unchanged.
  - `venue` (`village`, `town`, `castle`, or several) and `settlements` choose where an activity can be held. A raided village, or a town or castle under siege, can't host one.
  - `result="meter"` ends a run without a roll: the chance is a meter from 0 to 100, and an outcome's `margin` is the least value it must end at. An `<Outcome name="...">` names the level reached; outcome events can show it as `{LEVEL}`.
  - `choosingName`, `choosingText`, `pursuingText`, `pursuitLabel` and `chanceLabel` replace the window's hunt wording. The hunt sets them to its old words, so it reads as before.
- **The LOAEditor** (`../LOAEditor`): an Activities group with Activities and Pursuits, an Auto-band rules list under World, overviews for each, starters for an activity (roll or meter), a pursuit and an auto-band rule. Generated artifact ids are known to links, pickers, the "nothing has that id" check and "Used by" (through their type). There are new checks for a pursuit's risk, a trophy type with no rolls, an activity's settlements against its venues, and meter margins.

No save ids were added or changed. The `loa_activities` line keeps its positions; only `State/SaveIds.md`'s wording changed (quarry to pursuit).

## Game code checked (refs/1.5.7)

- `Settlement.IsTown`, `IsCastle`, `IsVillage`, `IsRaided`, `IsUnderRaid`, `IsUnderSiege`, and `Village.VillageState`, for the venues a site can use.
- `CharacterObject.All`, `IsHero`, `IsTemplate`, `BasicCharacterObject.IsObsolete`, `Tier`, `Culture` and `Occupation`, for the troops an auto-band rule covers.

## Tests

`AutoBandTests` covers bands made for unlisted fighting troops, filters and sizes being read, a later pack removing a rule, no troop list, a switched-off setting, bad rules, exclude patterns, and the shipped rule leaving out vanilla special troops. `ArtifactTests` covers generated rarities, a written artifact winning, and a switched-off type taking its artifacts with it. `ActivityPursuitTests` covers venue, settlements, the result mode and texts being read; grounds kept to venues and settlements; a meter ending at 85, 80, 55 and 39 on the right level with no roll; a pursuit with no trophy giving none; and bad venue, result and trophy values being reported. `ActivityTests` were renamed. 1593 tests pass. XML check: 84 files, 0 errors. `dotnet build -c Release`: 0 warnings, 0 errors. Not yet run in game.

## In-game check

1. **Auto bands, unmodded.** Start or load a campaign. In `LOA.log`, the Content lines say "Checked band troops" and either nothing about auto bands or a small number. `loa.bands` and the camp's recruit list look as before.
2. **Auto bands, with an overhaul or a troop mod.** Load a mod that adds troops. `LOA.log` says "Auto bands: added N band(s)". In a town of that mod's culture, the camp's recruit list shows its tier 2 to 5 troops as bands. `loa.give_band loa:auto_<one of its troop ids> 1` adds one.
3. **Reload.** Run `loa.reload`. In a modded game, `LOA.log` says "Auto bands: added N" again, and the recruit list still shows them.
4. **Generated artifacts.** Run `loa.give_artifact loa:helm_illustrious`. An illustrious helm with a generated name and four bonuses appears on the Artifacts tab. Then `loa.give_artifact loa:trophy_bear_pelt_famed`: a famed bear pelt appears in the trophy rack.
5. **The hunt still reads the same.** Run `loa.reset_activity_cooldown`, then `loa.spawn_hunt_site`. The foot reads "Choosing the quarry". Hovering the site shows "Quarry: ..." and "Chance of success: N%". Pick a quarry: the status line reads "You are after a ... Time passes while your party works the grounds." Play it through. On a success, a trophy of the outcome's rarity reaches the trophy rack, as before.
6. **Planning.** `loa.plan_activity loa:hunt` shows grounds near villages only, and none near a village being raided.
7. **Save and load.** Save in the middle of a hunt, load, and `loa.activities` shows the same pursuit, phase and progress.

A meter activity, or one held in towns, has no content in LOA yet. The unit tests cover them. To see one in game, add the guide's "Lectures" example in a pack.
