# F03 in-game check: adventurer state and recruitment lockdown

For the human tester. The agent has not run any of this; it builds, and the unit tests pass.

## Setup

1. Deploy: `dotnet build -c Release -p:DeployToGame=true`
2. In the launcher, tick LOA and its dependencies (Harmony, ButterLib, UIExtenderEx, MCM).
3. Start a **new** sandbox campaign and get to the campaign map. Keep an F02-era save to hand for step 12.
4. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`. You should see:
   - `[INFO] [Core] LOA started for this campaign`
   - `[INFO] [Recruitment] Recruitment lockdown: on (volunteers and prisoners)`
   - `[INFO] [Adventurer] Flagged the player clan (player_faction) as an adventurer`
   - `[INFO] [Adventurer] Adventurer clans: player_faction`

## Checks

Open the developer console (Alt + ~ on most setups). The LOA commands do not need cheat mode.

Settlement menus are built when you enter them. After changing a setting or the flag, leave the settlement and enter again before checking the menu.

| Step | Do | You should see |
| --- | --- | --- |
| 1 | `loa.lockdown` | Setting `on (volunteers and prisoners)`, player clan is an adventurer: yes, volunteers closed: yes, prisoners closed: yes, adventurer clans: `player_faction` |
| 2 | Enter a town | No **Recruit troops** option in the town menu. Other options (trade, tavern, arena, keep) are there as usual |
| 3 | Enter a village | No **Recruit troops** option |
| 4 | Fight and win against a looter or bandit party, taking prisoners. Wait a few in-game days on the map | In the party screen the prisoners never show a recruit button or a recruitable count |
| 5 | Watch a nearby AI lord's party over a few days (click it on the map) | Their troop count still grows: AI lords recruit as usual |
| 6 | Options → Mod Options → **Life of Adventure** → Recruitment. Turn **Lockdown includes prisoners** off. Back to the map, run `loa.lockdown` | Setting `volunteers only`, prisoners closed: no |
| 7 | Open the party screen | Prisoners that have been with you long enough now show as recruitable. Towns and villages still have no **Recruit troops** |
| 8 | Turn **Recruitment lockdown** off, then `loa.lockdown` and re-enter a town | Setting `off`. **Recruit troops** is back in towns and villages and works |
| 9 | Turn both switches back on. `loa.set_adventurer false`, then re-enter a town | `loa.lockdown` shows the player clan is not an adventurer; **Recruit troops** is back |
| 10 | `loa.set_adventurer true`, re-enter a town | **Recruit troops** is gone again |
| 11 | Save, quit to the main menu, load the save. Run `loa.lockdown` | Player clan is still an adventurer. The log shows `Adventurer clans: player_faction` and **no** new "Flagged the player clan" line |
| 12 | Load an F02-era save (made before this build) | The log shows `Flagged the player clan ...`, and `loa.lockdown` shows the player clan is an adventurer |
| 13 | On the step 11 save: `loa.set_adventurer false`, save, load | The player clan stays **not** an adventurer after load; LOA does not flag it again |
| 14 | `loa.set_adventurer maybe` | A plain format message, no crash |

## Known limits of this slice

- Tavern mercenaries (the backstreet "Recruit mercenaries" option) are still open. The LOA mercenary market replaces them in a later slice.
- Prisoner conformity still builds up while the lockdown is on, so turning the prisoner switch off makes long-held prisoners recruitable straight away (step 7). That is expected.
- Bandit and minor-faction troops joining through dialogue, and quest troop rewards, are not covered yet.

## Report back

Note any step that differed, with the LOA log and, for a crash, the game's crash report folder.
