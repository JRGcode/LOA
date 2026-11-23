# F05 in-game check: conditions and effects

For the human tester. The agent has not run any of this; it builds, and the unit tests pass.

## Setup

1. Deploy: `dotnet build -c Release -p:DeployToGame=true`
2. In the launcher, tick LOA and its dependencies (Harmony, ButterLib, UIExtenderEx, MCM). Leave LOA Test Pack unticked for this check; F06 uses it, and it changes `loa:is_adventurer`.
3. Start a new campaign, or load any save from an earlier LOA build.
4. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.

## Checks

Open the developer console (Alt + ~ on most setups). The LOA commands do not need cheat mode. The console takes plain text for `source=`; content files need a `{=id}`.

| Step | Do | You should see |
| --- | --- | --- |
| 1 | `loa.script_types` | Conditions: `culture_is, gold_at_least, is_adventurer, scripted, skill_at_least` (plus All, Any, Not). Effects: `add_gold, add_modifier, scripted` |
| 2 | Note your gold, then `loa.effect add_gold value=500` | `DONE: main_hero gold X -> X+500` (the hero id may differ). The game shows its usual gold-gained message, and the gold in the bottom bar goes up by 500 |
| 3 | `loa.effect add_gold value=-100000` | `DONE: ... -> 0`. Gold is 0, not negative |
| 4 | `loa.effect add_gold value=1000`, then `loa.condition gold_at_least value=1000`, then `loa.condition gold_at_least value=1001` | `PASS`, then `FAIL: main_hero has 1000 gold, needs 1001` |
| 5 | `loa.condition skill_at_least skill=Leadership value=0`, then `loa.condition skill_at_least skill=Juggling value=1` | `PASS`, then `FAIL: there is no skill "Juggling" in this game` |
| 6 | `loa.condition culture_is value=<your culture>`, e.g. `value=vlandia`, then the same with another culture | `PASS`, then `FAIL: ...'s culture is vlandia, not ...`. `value=culture:vlandia` also passes |
| 7 | `loa.condition is_adventurer`, then `loa.set_adventurer false`, then `loa.condition is_adventurer`, then `loa.set_adventurer true` | `PASS`, then `FAIL: ...'s clan ... is not an adventurer company`. Leave it set back to true |
| 8 | `loa.condition gold_at_least value=1 scope=giver` | `FAIL: scope "giver" is not set here` (the console has no named scopes) |
| 9 | `loa.effect add_modifier stat=party_speed value=10% days=2 source=Console script` | `DONE: added ...`. Hover party speed on the map: a **Console script +10%** line |
| 10 | `loa.bonuses`, then `loa.remove_modifiers` | The bonus is listed under source `loa:console_script`. `loa.remove_modifiers` removes it, and the tooltip line goes |
| 11 | `loa.effect add_modifier stat=luck value=1 source=x` | `SKIPPED: unknown stat "luck"`, and a warning line in the LOA log |
| 12 | Typos: `loa.condition gold_at_least valeu=5`, `loa.condition nope`, `loa.effect add_gold value=lots`, `loa.effect add_gold value=0` | Each prints `Could not read it:` and the problem: needs a value attribute and unknown attribute valeu; unknown condition type "nope"; not a whole number; does nothing. Nothing changes in game |
| 13 | `loa.condition scripted id=loa:is_adventurer` | `PASS`. This is LOA's own scripted condition from `scripts/common.xml`, loaded by F06's pack loader |
| 14 | Save, reload, and repeat step 4 | Same results. F05 adds nothing to the save |

## Known limits of this slice

- The console runs everything against the player. Named scopes (`scope="giver"`) are set by events and contracts, which come in later phases.
- The six starter types are the ones the design's examples need now. Later systems add their own.

## Report back

Note any step that differed, with the LOA log and, for a crash, the game's crash report folder.
