# Testing notes batch 6: in-game check

This check is for the human tester. The agent has not run any of it. It covers the requests in [testing-notes-batch-6.md](testing-notes-batch-6.md). Each step gives its request's number.

## Setup

1. The build is already deployed. After any later change, close the game and deploy again with `dotnet build -c Release -p:DeployToGame=true`.
2. Open LOA's log at `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Load a batch 5 save of an adventurer company with bands, a few companions and some family. It should load with no errors in the log.
4. Open the developer console with Alt + ~. Unpause the map between steps so the hourly and daily ticks run. The `campaign.` cheats need cheat mode on.

## Desertion

| Step | # | Do | You should see |
| --- | --- | --- | --- |
| 1 | 2 | Load a save where the party is at or near its limit with bands. Don't open the party screen | The troop count on the map bar is not red. If the limit was stale, the log has "Party size limit was stale (on load)" with the old and new numbers |
| 2 | 2 | Let three or four days pass on the map | No desertion messages while the party fits its limit |
| 3 | 2 | Open the party screen | The limit there matches the map bar |

## Heirs

| Step | # | Do | You should see |
| --- | --- | --- | --- |
| 4 | 1 | Open the camp, Decisions tab | **Name your heir** in the Realm group, with its picture |
| 5 | 1 | Take it | A picker with grown family first, then companions. Cancelling it changes nothing |
| 6 | 1 | Take it again and pick a companion | A message that they swore into the family. `loa.heir` names them as heir. In the clan screen they now show as family |
| 7 | 1 | `loa.name_heir <hero id>` with a family member's id from `loa.heir`, then `loa.heir` | That hero is now the heir |
| 8 | 1 | Send the heir off in their own party, or leave them in a town. Then `campaign.kill_hero <your character's name>` (or die in battle) | Before the game's heir pop-up, the heir joins the player's party. In the pop-up the heir is at the top and already selected |
| 9 | 1 | Confirm the heir | You play on as the heir, in the same party, with the same camp, bands, officers, artifacts and men. `loa.heir` says no heir is named |
| 10 | 1 | Repeat with an heir who is a prisoner | They stay a prisoner, and the game still lets you choose them |
| 11 | 1 | Mod Options, untick **Heirs** | The decision is gone from the Decisions tab, and the game's own heir choice is unchanged. Tick it again |
| 12 | 1 | Name an heir, save, quit to the menu, load | `loa.heir` still names them |

## Culture restorations

Wiping a realm from the map takes a long campaign, so the steps below use the console to reach each part.

| Step | # | Do | You should see |
| --- | --- | --- | --- |
| 13 | 3 | As a Battanian character, open the Decisions tab | **Restore the rightful forest rulers**, in the Realm group, with its list of needs in red: no Battanian realm left standing, Battanian lands in foreign hands, no liege, clan tier 4, 100 men, 600 Prestige and 25,000 gold. As any other culture it isn't there |
| 14 | 3 | `loa.restoration battania` | Battania's kingdoms left, how many of its towns and castles you and others hold, who holds them, and which clan would take the crown |
| 15 | 3 | `loa.take_decision loa:restore_battania_cause force` | War with every realm that holds Battanian towns or castles, and a message saying how many. The gold and half your Prestige go, renown and morale go up. `loa.flags` shows `loa:cause_battania` |
| 16 | 3 | The Decisions tab | The cause decision is gone, and **Crown a High King of Battania** is there, with its needs |
| 17 | 3 | `campaign.give_settlement_to_player <name>` for two Battanian towns or castles (`campaign.give_settlement_to_player help` lists the names), then `loa.take_decision loa:restore_battania_realm force` | A new realm called Battania under a Battanian noble clan, which gets your Battanian towns and castles. A message names the clan. The new realm is at peace with you and at war with the realms you fought for the cause. Your relation with its ruler rose by 30. Look in the Kingdom screen and the encyclopedia |
| 18 | 3 | `loa.restore_war vlandia` and `loa.restore_kingdom vlandia` | The same two steps without the decisions, for another culture |
| 19 | 3 | Mod Options, untick **Culture restorations** | The restoration decisions are gone. Tick it again |
| 20 | 3 | As a vassal or a mercenary, look at the decision | Its needs show "no liege" in red |

## Events that show your character

| Step | # | Do | You should see |
| --- | --- | --- | --- |
| 21 | 4 | `loa.fire_event loa:camp_wrestling` | Your character stands at the bottom left of the picture, hand on hip, teasing face. The picture is behind them |
| 22 | 4 | Choose "Step into the ring" | On the result page your character cheers if you won, or stands weary and beaten if you lost |
| 23 | 4 | `loa.fire_event loa:hard_lesson`, then each of the other new ones: `loa:portrait_painter`, `loa:morning_drill`, `loa:fireside_tale`, `loa:still_water`, `loa:victory_speech`, `loa:minstrels_verse` | Your character in each, with the default picture for now. Each answer changes their pose or face on the result page |
| 24 | 4 | `loa.fire_event loa:officers_quarrel` | As before: you on the left, the officer on the right |
| 25 | 4 | Fire a few of the older events, such as `loa:sandstorm`, `loa:varek_intro`, `loa:realm_lost` | Your character in front of the picture. Note any where they hide something important in the art |
| 26 | 4 | Check the log | No "unknown pose", "unknown face" or missing action lines. An action the game lacks plays the reaction instead and is logged |
