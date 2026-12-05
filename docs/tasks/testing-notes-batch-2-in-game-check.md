# Testing notes batch 2: in-game check

This check is for the human tester. The agent has not run any of it. It covers the 13 notes in [testing-notes-batch-2.md](testing-notes-batch-2.md). Each step gives its note's number.

## Setup

1. Close the game, then deploy with `dotnet build -c Release -p:DeployToGame=true`. The agent deployed this build already.
2. Open LOA's log at `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Start a new sandbox campaign with the Character Creator. Step 1 runs during creation.
4. Open the developer console with Alt + ~. Unpause the map between steps so the hourly and daily ticks run.

## Character creation

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 1 | 1 | Click the small die on the banner's corner a few times | The banner itself changes each time, in the preview and on the finished clan. The armour tint follows the banner's colours |

## Camp

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 2 | 2 | Press X, open the Camp tab and click a building | All five level diamonds fit inside the details panel |
| 3 | 2a | Open a building's attachment picker | No faint "Locked slot" text shows through behind the picker's cards |
| 4 | 2b | Click a building at a level with no attachment places | No "0 of 0" lines. The header reads "Attachments: open at level 1" instead |
| 5 | 3 | `loa.finish_build` until a building is at level 5, then open its picker | At least six attachments for every building. The barracks have XP and fewer-deaths attachments for infantry, archers, cavalry and horse archers, the surgeon's tent has fewer deaths by class, and the scouts' lodge has XP for archers and riders |
| 6 | 3 | Build a troop attachment, then hover over the bonus in the Bands tab or the party screen | The bonus shows with the attachment's name as its source. `loa.bonuses` lists it with its troop class |

## Intrigue

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 7 | 4 | `loa.give_favour <a lord's name>` and `loa.give_favour <another lord> major`, then open the Intrigue tab | One minor and one major favour. Talk to each lord: the major one opens the bigger asks, and calling it in rests it 84 days instead of using it up |

## Decisions and stories

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 8 | 5 | Open the Decisions tab | A Customs decision for your culture (for an Empire character, Legion drill). No other culture's Customs decision shows |
| 9 | 5 | `loa.decisions`, then `loa.take_decision loa:legacy_captain force` | The legacy decisions don't show in the tab until their goal is met (1,000,000 gold, a skill at 275, or 5000 Prestige at clan tier 6). Taken, its bonus stays with no end date in `loa.bonuses`, and it leaves the list for good |
| 10 | 7 | Look at the camp screen's tabs with no story running | No Stories tab |
| 11 | 7 | `loa.start_chain loa:oathbreaker`, then reopen the camp screen | The Stories tab is back, with the chain in it. `loa.chain_stop loa:oathbreaker` hides it again |
| 12 | 7 | `loa.decisions` | Put word out for old debts shows only for one week in every 45 days. It is how a story starts without the console |

## Artifacts

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 13 | 6 | Open an artifact's story on the Artifacts tab | The dates are calendar dates, like "Summer 1, 1084", not "Day 91077" |
| 14 | 9 | `loa.prestige 500`, then `loa.give_artifact loa:helm_common`, and in a town open its details | An Improve button with a Prestige cost (20, then 40, then 60). Each click raises its bonuses by 15% and the cost. After three it says Fully improved. Outside a town the button is greyed out, and its tooltip says why |
| 15 | 9 | Save, load, and open the same artifact | It is still improved, and `loa.artifacts` shows "improved 3" |

## Contracts

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 16 | 9 | With little renown, enter a town and look at its menu | "Call on your name for harder work (N Prestige)". With too little Prestige it is greyed out, and its tooltip says how much you need. With enough, it posts one contract a tier above what your renown opens and opens the board. `loa.harder_work` does the same |
| 17 | 10 | Finish any contract | You get only the gold, Prestige and relation the board showed. No extra troops, buffs or gold |
| 18 | 11 | `loa.contract_board` in a town with two or more offers, then look at the map | The town's contract icon shows a number badge with how many offers it holds |
| 19 | 12 | `loa.prestige 300`, ride outside any kingdom, then `loa.patron_letter` | A letter from a clan leader whose kingdom is at war. It gives the war score needed, the days, the pay, and the warning that accepting puts you at war |
| 20 | 12 | Accept the letter | A quest "Fight [leader]'s war with [kingdom]" with War score 0 of N, and your clan at war with that kingdom |
| 21 | 12 | Win a field battle against that kingdom, raid one of its villages, and take one of its lords prisoner | The score goes up by 2, 1 and 3. At the target the contract succeeds, pays what the letter said, and makes peace |
| 22 | 12 | Play 30 or more days with 300 Prestige, or with relation 20 with a clan leader | Now and then a letter comes by itself, at most one every 30 days. Declining costs nothing |

## Adventurer companies

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 23 | 13 | `loa.spawn_adventurer` a few times, then play 60 days at speed | No NPC adventurer clan joins a kingdom or declares war, and no crash. `loa.adventurers` shows each company with no kingdom |
| 24 | 13a | Load a save, then start a new campaign | No "event window tick failed" error in LOA.log right after loading. Events still show later in the session |

## Saving

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 25 | All | Save with a letter's contract running, an improved artifact and a legacy decision taken. Quit to the menu and load | All three are still there. LOA.log shows no skipped lines for `loa_contracts` or `loa_artifacts` |
| 26 | All | Load a save from before this build | It loads. Artifacts show "improved 0", and the first letter can come at once |
