# Testing notes batch 3: in-game check

This check is for the human tester. The agent has not run any of it. It covers the notes in [testing-notes-batch-3.md](testing-notes-batch-3.md). Each step gives its note's number.

## Setup

1. Close the game, then deploy with `dotnet build -c Release -p:DeployToGame=true`.
2. Open LOA's log at `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Load a campaign, or start a new one. An old save should load with no errors in the log.
4. Open the developer console with Alt + ~. Unpause the map between steps so the hourly and daily ticks run.

## Contracts

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 1 | 1 | `loa.spawn_contract loa:clear_hideout`, then open the quest log or the contract's tooltip | The title says the hideout is "near" a named town, castle or village, the one closest to the hideout |
| 2 | 2 | Look at a contract that gives a favour, on the board or in its window | The reward line reads "[giver's name] owes you a favour" |
| 3 | 3 | Open a town's contract board | Prestige rewards show the Prestige icon, not the word |
| 4 | 4 | Read a few offers on the board | Descriptions and danger lines are a line or two, with nothing cut off |
| 5 | 9 | Enter a town with a gang leader (most towns have one). Run `loa.contract_board` a few times and open the board | Now and then `loa:smuggle_goods`, `loa:gang_war` or `loa:spirit_away` is offered, always by a gang leader or a notable of bad character (check their traits in the encyclopedia: Honor or Mercy below 0). Never by the lord or a good notable |
| 6 | 9 | `loa.spawn_contract loa:gang_war` in a town | Thug parties spawn near the town. Beating them completes the contract, and the giver's power rises |
| 7 | 11 | In a town, `loa.prestige 1000`, then look at the town menu | "Call on your name for harder work" costs 3 times as much as before (120 Prestige per level, so 240 for level 2) |
| 8 | 11 | Choose it | Harder work goes up on the board and the Prestige is spent |
| 9 | 11 | Ride to a different town and look at the same menu option | It is greyed out. Its tooltip says you can call on your name again in about 15 days, in any town. `loa.harder_work` says `Cooldown` and the days left |
| 10 | 11 | Save, load, and check the option again | The cooldown is still there. Wait 15 days on the map: the option works again |
| 11 | 12 | Go to Vostrum or another coastal town. Run `loa.spawn_contract loa:restore_order` (or `loa:gang_war`) there several times | Every spawned party stands on land, never in the water. You can click and attack each one. The log has no "found no spawn point on land" warning |

## Camp

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 12 | 5 | Open the camp screen and hover over the attachments in each building, then run `loa.bonuses` | No attachment, decision or trait gives troop battle XP. Infantry attachments lower the damage infantry take; archer, cavalry and horse archer attachments raise their damage. Each shows in the tooltip with its source |
| 13 | 5 | Build an attachment that raises archer damage, then fight a field battle with archers | `loa.bonuses` lists the archer damage bonus with the attachment as its source. Archers deal a little more damage (8%); heroes (you, companions) get none of it. The log has no errors from the damage model |
| 14 | 5 | Auto-resolve a battle with the same party | No error in the log. The result looks a little better than before |
| 15 | 6 | Look at the barracks at each level | The band unit cap rises by 1 per level: +1 at level 1 up to +5 at level 5 |
| 16 | 10 | Get a favour owed (or hold a secret over someone), open the camp screen's Intrigue tab, hover over a favour's portrait | A tooltip says the portrait opens their encyclopedia page |
| 17 | 10 | Click the portrait | The hero's encyclopedia page opens over the camp screen. Esc closes the encyclopedia and leaves the camp screen open. A second Esc closes the camp screen |

## Events and dilemmas

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 18 | 7 | `loa.fire_event loa:officers_quarrel`, then choose an option | The window slides out to the left and back in from the right with the outcome, with a page sound. After a skill check, the quest finished sound on success or the quest failed sound on failure. Clicking during the slide does nothing |
| 19 | 7 | Press Continue on the last page | The window closes with no slide |
| 20 | 8 | Same event | Your character and the officer stand at the bottom of the art. The officer stands in an aggressive pose with a furious face. On the outcome, the poses change: calm on success, angry on failure |
| 21 | 8 | `loa.fire_event loa:follower_request`, then `loa.fire_event loa:artifact_rival_claim` | Each shows the follower or claimant posed (nervous, or aggressive), and the options change their poses. The log has no "isn't in the game's conversation animations" warnings |
| 22 | 8 | Any event with a skill check and no poses | After the check your character reacts: a positive gesture on success, a negative one on failure |

## Switches

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 23 | All | Switch Contracts off in Mod Options, then on again | The board and "Call on your name" disappear and come back. The game stays playable |
