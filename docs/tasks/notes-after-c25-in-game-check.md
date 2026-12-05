# Notes after C25: in-game check

This check is for the human tester. The agent has not run any of it. It covers the 25 notes sent after the C15 to C25 check. Each step gives its note's number.

## Setup

1. Close the launcher, then deploy with `dotnet build -c Release -p:DeployToGame=true`.
2. Open LOA's log at `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Start a new sandbox campaign with the Character Creator. Steps 1 and 2 run during creation.
4. Open the developer console with Alt + ~. Unpause the map between steps so the hourly and daily ticks run.

## Character creation

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 1 | 1 | Click the die beside the name box a few times | A new name from your culture each time. Change culture: the name rerolls to fit the new culture |
| 2 | 1 | Click the die beside the clan box, then the small die on the banner's corner | A new clan name from your culture, and a new banner. The clan name stays when you change culture. Hovering over each die explains it |

## Camp

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 3 | 3 | After the first hour on the map, press X | The camp's name comes from your culture, not a generic one |
| 4 | 5, 6 | Look at the camp tab | The command tent is already level 1 of 4, and one building place is open. Its tooltip lists a small flat camp bonus with "Command tent" as its source |
| 5 | 7 | Look at a building's levels | Buildings go to level 5 |
| 6 | 8, 9 | Look at the top corner | Prestige and gold show as icons with numbers, tight in the corner. There is no "Buildings x of x" line |
| 7 | 4 | Open the Bands tab and note a price, then compare it with the last build | Band prices are 25% higher. Provisions refills cost the same as before |
| 8 | 10 | On the Bands tab, look at a band card and hover over its buttons | The button has no word "Recruit". The tier icon sits in the thumbnail's top left. "x[size]" sits under the name. The recruit and +/- tooltips have no sums in them |

## Artifacts

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 9 | 2 | Open the Artifacts tab and look at a common starting item | Its description reads "A common [item type]." Its story says "came into your hands" rather than a garbled line |
| 10 | 11 | Outside a town, open a common artifact's details | A Sell button with a price. It is greyed out, and its tooltip says only a town's merchants buy artifacts |
| 11 | 11 | In a town, click Sell, then Cancel. Click Sell again, then confirm | Cancel keeps it. Confirming removes it, adds the gold shown, and says "You sell ... for ... gold." The tooltip has no sums |
| 12 | 11 | `loa.give_artifact loa:helm_common` and `loa.give_artifact loa:helm_famed`, and compare their Sell prices | Common helm 200, famed helm 1800 (masterwork 600, illustrious 5000). An armour piece pays 1.5 times as much and a charm 0.75 times as much. A broken one pays half |

## Contracts

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 13 | 15 | Enter a town and open its contract board | A window, not a list: offers on the left with a portrait, title, giver and stars. On the right: the giver's portrait and name, tier stars, title, type line and description. Below that are Potential Rewards (Exceptional Success, Success) and Potential Failures tabs, and Take Contract. Esc and the X close it, and time stays stopped while it is open |
| 14 | 15 | Take a contract from the window | The window closes, and the contract is in the quest log. With 3 contracts held, Take Contract is greyed out and its tooltip says why |
| 15 | 15 | Finish a contract within half its days | The end message calls it exceptional and pays half again in gold and Prestige |
| 16 | 13 | Ride to a town you haven't entered for 15 days or more, and enter it | 1 to 3 new offers appear in it and the towns around it. Entering again at once posts nothing new |
| 17 | 14 | `loa.contract_post` a few times while in a lord's main town | Some offers there are given by the lord |
| 18 | 18 | Find a kingdom at war, and `loa.contract_post` in one of its towns | Mercenary offers (capture lords, win battles, raid villages) at a higher tier than the ordinary ones. Taking one with no kingdom puts you at war with the enemy until it ends, then at peace |
| 19 | 17 | Enter a town with a bandit hideout nearby and `loa.contract_post` | A hideout clearing offer. Clearing the hideout completes it |
| 20 | 20, 22 | `loa.contract_board` in a town | Offers in this town and the towns nearest it, not only here. Over a few days, the map always has a reasonable number of offers |
| 21 | 16 | `loa.spawn_contract loa:escort_caravan`, then ride with the caravan to its town | It succeeds when the caravan arrives with you near the gate. It does not fail after arriving |
| 22 | 23 | `loa.spawn_contract loa:escort_person` | A person joins your party, and can't be wounded in battle. Bring them to the town to succeed, then they leave |
| 23 | 23, 24 | `loa.spawn_contract loa:transport_goods` a few times | Each destination is a town of the giver's own faction, sometimes far off, not only nearby |
| 24 | 25 | Travel for several in-game days across the map with contracts held | No crash. LOA.log has no errors |

## NPC adventurers

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 25 | 21 | Wait a few days near towns with offers | Adventurer companies roam the map with their own names, banners and goals, but never take contracts from the boards |
| 26 | 12 | Open the encyclopedia: Concepts, then Clans | Concepts has an Adventurers entry. Clans has a filter that shows only adventurer companies |

## Events

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 27 | 19 | `loa.fire_event loa:washed_out_ford` and other events with long options | The option text sits inside the green box with even spacing |

## Save and load

| Step | Do | You should see |
| --- | --- | --- |
| 28 | Save with a contract held and an artifact sold, quit to the menu, then load | The contract, gold and artifacts are as they were. LOA.log has no errors |
| 29 | Load a save from the last build | The command tent is at least level 1, with one building place open. It loads with no errors |

## Report back

For anything that doesn't match, note the step, what you saw, and the lines in LOA.log around that time.
