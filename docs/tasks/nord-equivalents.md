# Nord equivalents for culture-specific content (task notes)

## Goal

The tester has been playing without the War Sails DLC. Everything LOA keys to a culture should also have a Nord version, so a Nord hero gets the same content as any other culture's hero. The game must stay clean without the DLC: no errors and no empty offers.

## Game code checked

- `Modules/SandBoxCore/ModuleData/spcultures.xml`: culture `nord` is there in the base game, but with `is_main_culture="false"`.
- `Modules/NavalDLC/ModuleData/XSLT/NavalDLC_SandBoxCore_SPCultures.xslt`: War Sails makes it a main culture (basic troop `nord_youngling`, elite basic troop `nord_ungmann`).
- `Modules/NavalDLC/ModuleData/kingdoms.xml`: the `nord` kingdom. Its fiefs are towns `town_N1` to `town_N4` and castles `castle_N1` to `castle_N9`.
- `Modules/NavalDLC/ModuleData/naval_characters.xml`: the Nord troop tree used for the bands.
  - Infantry: drengr, then axe and spear warriors, then boandi, hew-bearer and vargr, then berserkr, skjaldbrestir and ulfhednar.
  - Archers: huntsman, freeman archer, marksman, skathi.
  - Nobles: ungmann, thegn, jarlsmann, hirdmann, huscarl.
- `refs/1.5.7/TaleWorlds.CampaignSystem/.../CampaignData.cs`: `CultureNord = "nord"`.

## Audit

| Culture-keyed content | Nord before | Now |
| --- | --- | --- |
| Bands (`bands/*.xml`) | none | `bands/nord.xml`: 15 bands, T2 to T6 |
| Start offers (`starts.xml`) | none | drengr and huntsman (cost 2), axe warrior (cost 4) |
| Contract rewards (`rewards.xml`) | none | axe warrior (small), boandi (medium), berserkr (large) |
| Company names (`camp.xml` CultureNames) | none | `loa:names_nord` |
| Artifact names (`artifacts.xml` ArtifactNames) | none | `loa:names_nord` |
| Unique culture artifact | none | `loa:skerry_helm` (famed helm) |
| Customs decision (`decisions.xml`) | none | `loa:raid_drill` |
| Culture dilemma (`skill_and_culture_dilemmas.xml`) | none | `loa:nord_shield_wall` |
| Restorations (`restorations.xml`) | none | `loa:restore_nord_cause` and `loa:restore_nord_realm` |
| `loa.restoration` console list | missing | `nord` added to `LoaRestorationCommands.MainCultures` |
| NPC adventurer nicknames, start texts | already there | no change |
| Character Creator | no hard-coded cultures | no change |

Left as they are on purpose:

- Varek's story (Sturgian), and the `vlandia` value in chains.xml. These are story-specific.
- The two easy artifacts. Only Aserai and Sturgia have one, so there is no set to complete.

## Without War Sails

- **Bands.** A new band attribute, `optional="true"`, means: when the game has no such troop, skip the band quietly. Without it, a missing troop is logged as an error. Every Nord band is optional. The start-up log gets one Info line that lists the skipped bands. Start offers and rewards already skip bands that aren't loaded.
  - Changed: `BandTemplate`, `BandDefinitions`, `ContentLoader.DropMissingTroops` and `ContentStartup.CheckBandTroops`, plus `schemas/Bands.xsd` and section 2 of the modding guide.
- **Decisions, the dilemma and restorations.** All of them check `culture_is nord`. Without the DLC no hero is Nord, so they never show. The restorations also need Nord fiefs, which only exist with the DLC.
- **Names and the artifact.** The Nord name lists are only used for a Nord hero. The Skerry Helm can still drop as a famed helm in any game. That is the same as the other culture uniques.

## Tests

- `BandContentTests`:
  - an optional band with a missing troop is skipped with no issue
  - an optional band whose troop exists stays
  - a non-boolean `optional` value is an error
  - every `nord_` band is optional, and no other band is
  - the shipped band count and elite list include Nord
- `ArtifactTests.LoasArtifactsCoverEverySlotAndGrantCleanly`: now 43 artifacts, 16 of them unique.
- Results:
  - Build: 0 warnings.
  - Tests: 1344 passed.
  - XML check: 50 files, 0 errors.

## New text ids

- `loa_camp_cname_nord_*`
- the Nord ArtifactNames entries
- `loa_skerry_helm_*`
- `loa_raid_drill_*`
- `loa_nord_shield_wall_*`
- `loa_restore_nord_*`

No save ids. No settings.

## Artwork

The five PNGs are ready in `LOA_Nord_Art.zip`. Extract it into `src/LOA.Core/_Module/`. The game uses these fallbacks until the PNGs are installed:

| Art path | Falls back to |
| --- | --- |
| `artifact/unique/skerry_helm` | the famed helm art |
| `decision/raid_drill` | `decision/default` |
| `decision/restore_nord_cause` | `decision/default` |
| `decision/restore_nord_realm` | `decision/default` |
| `event/nord_shield_wall` | `event/morning_drill` |

## In-game check

### Without War Sails

1. Start a new game.
2. `rgl_log` / LOA's log should show one Info line, "Skipped 15 optional band(s)...", and no band errors.
3. Starts, rewards and the camp's Bands tab should behave as before.

### With War Sails

1. Make a Nord hero.
2. The start offers should list the Nord bands, and the camp's Bands tab should recruit tiers 2 to 5.
3. `loa.fire_event loa:nord_shield_wall` should open the dilemma.
4. The Decisions tab should show "Drill the Nord raid" under Customs.
5. `loa.give_artifact loa:skerry_helm` should give the helm, with its bonuses in the tooltips.
6. `loa.restoration nord` should report the Nord realm's state.
