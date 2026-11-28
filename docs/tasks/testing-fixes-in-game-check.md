# Testing fixes in-game check

This check is for the human tester. The agent has not run any of it. It covers the seven fixes asked for after the C12 to C14 check. The notes are in [testing-fixes.md](testing-fixes.md).

## Setup

1. Close the launcher, then deploy with `dotnet build -c Release -p:DeployToGame=true`. The deploy copies files but doesn't delete old ones. You can delete these leftovers from the game's `Modules/LOA` folder: `ModuleData/LOA/paths/`, `LoaArt/path/` and `LoaArt/ui/tab_paths.png`.
2. Open LOA's log at `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Start a new sandbox campaign as an adventurer. Don't rename the company.
4. Open the developer console with Alt + ~. Unpause the map between steps so the hourly and daily ticks run.

## Checks

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Open the camp menu, then hire a T2 and a T4 band | A T2 band has 11 men and a T4 band has 8 (they were 15 and 10) |
| 2 | Press X to open the camp screen | Under the title: "Prestige: 0". Hovering over it explains what Prestige is |
| 3 | Look at the side tabs | Five tabs: Camp, Bands, Purpose, Officers and Artifacts. There is no Paths tab |
| 4 | `loa.give_artifact loa:oak_standard`, leave it in storage, note `loa.prestige` and wait 2 days | Prestige hasn't changed |
| 5 | Equip the Oak Standard, then wait 2 days | Prestige rose by 1. The camp screen's Prestige line says "(+0.5 a day)" and the camp menu shows the same line |
| 6 | `loa.artifact_wear 200` so it breaks, then wait 2 days | Prestige stops rising and the "a day" part is gone |
| 7 | `loa.give_artifact` a common, masterwork, famed and illustrious helm (`loa:helm_common`, and so on) and open the Artifacts tab | Each helm shows a helm picture with a different rim colour for its rarity: more stars for famed, stars and rays for illustrious. A unique such as the Oak Standard keeps its own picture |
| 8 | `loa.contract_board` | Offers are only in the 3 towns nearest you, apart from now and then one offer of tier 3 or higher in a farther town |
| 9 | Ride well across the map, then wait a day and run `loa.contract_board` again | The common offers left behind are gone. New ones are near your new place. A far tier 3+ offer stays up |
| 10 | Choose a purpose for the first time (Legitimist) | A message: "Your company takes the name The ... ...", with a word such as Royal, Crown's or King's. The name shows over your party on the map and in the camp screen's title |
| 11 | `loa.reset_purpose_cooldown`, then choose Freebooter | The company gets a new themed name, such as "The Black-Sail Rovers" |
| 12 | Rename the company on the camp screen, `loa.reset_purpose_cooldown`, then choose another purpose | Your own name stays. No naming message appears |
| 13 | Save, quit to the menu, load, then reset the cooldown and choose a purpose again | Your own name is still kept |
| 14 | Load a save made before this build that has a renamed company, then choose a purpose | The old custom name is kept |
| 15 | `loa.reward_pick loa:contract_large`, a few times | No pick offers perk points |
| 16 | Load a save from the last build that used Paths | It loads with no errors. If the old `Modules/LOA/ModuleData/LOA/paths/paths.xml` is still in the game folder, LOA.log has one warning that `<Paths>` was skipped, and nothing else about Paths |

## Report back

For anything that doesn't match, note the step, what you saw, and the lines in LOA.log around that time.
