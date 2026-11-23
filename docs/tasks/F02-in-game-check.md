# F02 in-game check: modifier service and party speed

For the human tester. The agent has not run any of this; it builds, and the unit tests pass.

## Setup

1. Deploy: `dotnet build -c Release -p:DeployToGame=true`
2. In the launcher, tick LOA and its dependencies (Harmony, ButterLib, UIExtenderEx, MCM).
3. Start a new sandbox or story campaign, or load a save, and get to the campaign map.
4. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`. You should see:
   - `[INFO] [Core] Life of Adventure 0.1.0.0 loaded`
   - `[INFO] [Core] LOA started for this campaign`

## Checks

Open the developer console (Alt + ~ on most setups). The commands do not need cheat mode.

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Hover the party speed number on the map bar and note the lines | Vanilla lines only, no LOA lines |
| 2 | `loa.add_modifier party_speed 10% 30` | `Added party_speed +10% from loa:console_1 until day ...` |
| 3 | Hover party speed again | A **Console test +10%** line, and the speed total is higher |
| 4 | `loa.bonuses` | `party_speed: flat 0, percent +10%` and the modifier listed under it |
| 5 | `loa.add_modifier party_speed 50%` | Added, no end day |
| 6 | Hover party speed | Two **Console test** lines (+10%, +50%) and a **LOA bonus cap -20%** line, so LOA adds +40% in total |
| 7 | `loa.bonuses` | `percent +40% (cap removed 20%)` |
| 8 | `loa.add_modifier party_speed 1` | A flat **Console test +1** line in the tooltip |
| 9 | `loa.add_modifier fast 10%` and `loa.add_modifier party_speed abc` | A plain error message for each, no crash |
| 10 | `loa.remove_modifiers` | `Removed 3 console modifier(s).` and the tooltip is back to step 1 |
| 11 | Add `loa.add_modifier party_speed 10% 1`, then wait two in-game days on the map | The line is gone from the tooltip once the day passes |
| 12 | Hover an AI lord's party speed (click their party on the map) | No LOA lines: modifiers apply to the player party only |

## Known limits of this slice

- Modifiers are not saved yet. After save and load they are gone, and that is expected for F02.
- The cap's meaning (LOA's own percent total, not the whole speed) is waiting on the design-doc comment on "party speed at most +40%".

## Report back

Note any step that differed, with the LOA log and, for a crash, the game's crash report folder.
