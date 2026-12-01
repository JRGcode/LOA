# C23 in-game check: trait bonuses and trait options

This check is for the human tester. The agent has not run any of it. The notes are in [C23-traits.md](C23-traits.md).

## Setup

1. Close the launcher, then deploy with `dotnet build -c Release -p:DeployToGame=true`.
2. Open LOA's log at `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`. Trait lines start with `[Traits]`.
3. Start a new sandbox campaign as an adventurer, or load a save from before this change.
4. Open the developer console with Alt + ~.

## Checks

| Step | Do | You should see |
| --- | --- | --- |
| 1 | `loa.traits` | "Trait bonuses on". Your five traits with their levels, and a line for each bonus in effect. With every trait at 0 there are none |
| 2 | `loa.set_trait valor 2` | "valor is now +2. 3 trait modifier(s) in effect." |
| 3 | `loa.traits` | Valor +2 with the game's name for that level (the one the character screen shows). One bonus line: `party_morale 6 flat; troop_battle_xp 0.1 percent; battle_deaths 0.05 percent;` |
| 4 | Close the console and hover over the party's morale on the map | A line for Valor's level name with +6 |
| 5 | `loa.bonuses` | The three valor modifiers, each under the level name |
| 6 | `loa.set_trait valor 1`, then `loa.bonuses` | Only morale +3 under the level 1 name. The level 2 bonuses are gone |
| 7 | `loa.set_trait mercy -2`, then `loa.traits` | Mercy -2 with its name, giving ransoms +20% and morale -3 |
| 8 | Save, quit to the menu and load. Then `loa.bonuses` | The same trait bonuses, each listed once |
| 9 | `loa.set_trait valor 2`, then `loa.fire_event loa:snowbound_pass` and close the console | Three options. The last is gold and starts with "[" and the Valor level name: "...Take a shovel and break the trail yourself..." |
| 10 | Hover over that option | "Open to you because you are ..." with the level name, then "Shows Valor (+10 trait XP)", then the morale effect |
| 11 | Hover over "Put every man to the shovels." | "Shows Valor", and the odds breakdown with a Valor line |
| 12 | Choose the gold option | Morale +8 for 7 days, under "Led from the front" |
| 13 | `loa.set_trait valor 0`, then `loa.fire_event loa:snowbound_pass` | Only the two usual options. No gold option |
| 14 | `loa.set_trait honor -1`, then `loa.fire_event loa:roadside_ambush` | A gold "[...] Leave a cart of wine on the road..." option beside the two usual ones |
| 15 | `loa.set_trait calculating -1` and 200 denars or more, then `loa.fire_event loa:camp_wrestling` | A gold "Throw your purse in the ring..." option with odds, after the three usual ones. All four options fit in the window |
| 16 | In Mod Options, Artifacts group, turn Trait bonuses off. Then `loa.traits` | "Trait bonuses off, 0 modifier(s) in effect." `loa.bonuses` shows no trait bonuses. Gold trait options still show in events. The game plays on normally |
| 17 | Turn Trait bonuses back on and wait a day on the map | The trait bonuses are back in `loa.bonuses` |

Report anything that differs, with the step number and the log lines around it.
