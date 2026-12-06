# Task: Switch off Calradia content for total conversions

## Goal
A total conversion with its own world, such as a Lord of the Rings overhaul, can use LOA's systems without Calradia's content. Its pack's manifest says `disableSettings="calradia"`, or a player switches off Calradia content in Mod Options. Either way, LOA drops everything tagged `setting="calradia"` and everything that depends on it.

## Design
AGENTS.md, Writing XML content → Setting tags: "Content that depends on Calradia's map, cultures or lore carries `setting="calradia"`, so overhauls with their own maps can switch it off." Until now the tag was read and stored, but nothing switched it off. This task adds the switch. It is not the compat profiles, which wait for their own phase.

## What changed
- **`SettingFilter`** (`Services/Content/SettingFilter.cs`). It runs once every pack has loaded, before the reference checks.
  - It drops tagged definitions from the 18 content types that take `setting`.
  - Then it repeatedly drops whatever needs a dropped definition: scripted references, chain entries, start bands, artifacts and purposes, contract spawns and ambush spawns, artifact types, adventurer bands and commission dilemmas.
  - Lists of choices lose only the dropped choice: start offers, random start culture bands and reward table entries.
- **Manifest.** `<LoaPack disableSettings="calradia">`, with spaces or commas between names. A bad name is a warning. The schema is updated.
- **MCM.** "Calradia content" under Content packs, on by default. `ContentLoader.Load` takes the extra settings to switch off.
- **Log.** One line naming the settings switched off, who switched them off, and every id dropped.
- **Content tagging.**
  - `loa:roadside_ambush` is tagged.
  - So are the spawns `loa:roaming_looters`, `loa:fleeing_thieves`, `loa:road_raiders` and `loa:town_thugs`.
  - "Found a realm" no longer says "the kingdoms of Calradia".
- **`loa.restoration`.** With no culture named, it lists only the Calradian cultures this world has.
- **Docs.** The modding guide has a new section 7, "Using LOA in a total conversion".

## Acceptance criteria
- [x] Tagged content from any pack is dropped when any manifest or the MCM switch disables its setting
- [x] A later pack's replacement of a tagged id keeps it
- [x] Dependants are dropped, and a reference that never existed is still an error
- [x] LOA's content loads with no issues with Calradia off, and no kept definition names dropped content (except `fallbackSpawn`, which is safe to miss)
- [x] Tests: `SettingFilterTests` (10)
- [x] Build, tests and XML check pass

## In-game check
1. Load a campaign with LOA as normal. LOA's log has no "Settings switched off" line, and the camp, contracts and Varek start look the same as before.
2. In Mod Options → Life of Adventure → Content packs, switch off **Calradia content**, then run `loa.reload`.
   - The log has a "Settings switched off: calradia ... Dropped N definition(s)" line, and no new errors.
   - `loa.reload` reports 0 errors.
3. With the switch off:
   - `loa.fire_event loa:town_empire_bath_house` says there is no such event.
   - The camp's recruit list is empty.
   - The contract board offers only supply runs, hideouts, war contracts and smuggling.
4. Start a new campaign with the switch off.
   - The start screen shows only "Make Your Own", with no band offers.
   - Starting with it works.
5. Make a test module with `ModuleData/LOA/pack.xml` containing `<LoaPack id="tc" apiVersion="1" disableSettings="calradia"/>`, load it after LOA, and switch Calradia content back on.
   - The log's "Settings switched off" line names pack `tc`.
   - Step 3 holds.
6. Switch it all back on and `loa.reload`. Everything from step 1 is back.
