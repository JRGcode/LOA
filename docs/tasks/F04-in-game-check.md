# F04 in-game check: saving modifiers

For the human tester. The agent has not run any of this; it builds, and the unit tests pass.

## Setup

1. Deploy: `dotnet build -c Release -p:DeployToGame=true`
2. In the launcher, tick LOA and its dependencies (Harmony, ButterLib, UIExtenderEx, MCM).
3. Keep a save from the F03 build to hand for step 1.
4. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.

## Checks

Open the developer console (Alt + ~ on most setups). The LOA commands do not need cheat mode. "Reload" below means save, quit to the main menu, and load that save.

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Load the F03-era save | It loads as before. The log shows `[INFO] [Modifiers] Loaded 0 saved modifier(s)` and no LOA errors. `loa.bonuses` lists nothing |
| 2 | `loa.add_modifier party_speed 10% 30`, then `loa.add_modifier party_speed 1` | Two lines added, `loa:console_1` and `loa:console_2`. Note the end day `loa.bonuses` prints for the first |
| 3 | Hover party speed on the map bar and note the lines and the total | **Console test +10%** and a flat **Console test +1** line |
| 4 | Reload | The log shows `Loaded 2 saved modifier(s)` |
| 5 | Hover party speed, then `loa.bonuses` | The same two lines and the same total as step 3. The first modifier has the same end day as in step 2 |
| 6 | `loa.add_modifier party_speed 5%` | It is added as `loa:console_3`, and both earlier modifiers are still there (it does not replace `loa:console_1`) |
| 7 | `loa.add_modifier party_speed 20% 1`, then wait two in-game days on the map | The +20% line is gone from the tooltip and from `loa.bonuses` |
| 8 | Reload | `loa.bonuses` still lacks the +20% modifier. The other three are there |
| 9 | `loa.remove_modifiers`, then reload | `loa.bonuses` is empty after the load, and the log shows `Loaded 0 saved modifier(s)` |
| 10 | Start a new campaign | The log shows `Loaded 0 saved modifier(s)` and `loa.bonuses` is empty |
| 11 | Check the F03 checks still hold: `loa.lockdown` after a reload | The player clan is still an adventurer and recruitment is still closed |

## Known limits of this slice

- Loading a save made with LOA modifiers after removing LOA is not tested or promised. No slice covers removing LOA from a save yet.
- There is no way to make a corrupt saved modifier in game. Skipping bad records is covered by unit tests only.

## Report back

Note any step that differed, with the LOA log and, for a crash, the game's crash report folder.
