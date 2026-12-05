# Testing notes batch 4: in-game check

This check is for the human tester. The agent has not run any of it. It covers the notes in [testing-notes-batch-4.md](testing-notes-batch-4.md). Each step gives its note's number.

## Setup

1. Close the game, then deploy with `dotnet build -c Release -p:DeployToGame=true`.
2. Open LOA's log at `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Load a campaign as an adventurer company, or start a new one. An old save should load with no errors in the log, and the log should say it hid 2 vanilla mercenary lines.
4. Open the developer console with Alt + ~. Unpause the map between steps so the hourly and daily ticks run.

## Mercenary offers

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 1 | 5 | `loa.contracts` | A line "Finished with a success: N", saying offers open from 50, or above 10000 Prestige, and "not yet" for a young company |
| 2 | 5 | Play a few days at war-time near a kingdom's lords | No mercenary offer comes, however high the clan tier |
| 3 | 5 | `loa.prestige 10000`, then `loa.contracts` | Prestige is over 10,000 and the line says "offers open". Over the next days a kingdom may offer mercenary service, as in vanilla |
| 4 | 5 | Finish a contract (`loa.spawn_contract <id>`, then `loa.contract_end <id> success`), save, load, `loa.contracts` | The count went up by one and kept its value through the save |

## Lords and vassals

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 5 | 1 | As an adventurer, talk to a lord of a kingdom | No "I am offering my sword as a mercenary" line, and no mission line that leads to it. Other lines are as usual |
| 6 | 1 | Ask the lord to swear fealty (clan tier high enough, or `loa.give_fief` first if needed) | Before the oath, the lord warns that a sworn vassal is no free captain. Two answers: "I understand. I am ready to swear" (its tooltip lists what ends and what you keep) and "Then I must think on it longer" |
| 7 | 1 | Choose "Then I must think on it longer" | The conversation steps back. You are not sworn |
| 8 | 1 | Ask again and choose "I understand" | The vanilla oath follows. Once sworn, a message says your company is now a lord's household. `loa.landing` says the clan is landed. The lords' mercenary lines show again |
| 9 | 1 | Press the camp key (X) on the map | A lord's camp menu opens, not the adventurer's camp. It explains what giving up your holdings means, with "Give up your holdings and take to the road again" and "Leave" |
| 10 | 1 | Choose "Give up your holdings" | A confirmation says what you lose and that it can't be undone. "Give it all up" leaves the kingdom and gives away your towns and castles. A message says men without a band leave. `loa.landing` says you are an adventurer company again, and the camp key opens the adventurer's camp |
| 11 | 1 | Save as a vassal (before step 10), load it | The clan loads as landed, with the lord's camp menu |

## Stories

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 12 | 2 | `loa.start_chain loa:oathbreaker`, then open the camp screen's Stories tab | Under "talk to" the oathbreaker's objective, a line "Word today: [name] is in [place]", "was seen near [place]", "is held prisoner near [place]" or "No word today" |
| 13 | 2 | Find the lord on the map or in the encyclopedia | The place matches where the lord is, or was at the start of the day |
| 14 | 2 | Wait a day or two while the lord moves, and look again | The line changes once a day, not hour by hour |
| 15 | 2 | Look at a story card with two objectives and the "Word today" line | All the lines fit inside the card, with nothing cut off |

## Artifacts

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 16 | 3 | `loa.give_artifact loa:senate_seal`, then open the camp screen's Personal tab and pick it | Under its story: the day it was found, then a few lines about its past |
| 17 | 3 | `loa.artifact_wear`, `loa.repair_artifact`, `loa.improve_artifact` on an artifact, then look at it again | Its story still only shows the day it was found. No repaired, improved or broken lines |
| 18 | 3 | Load a save from before this build with an artifact that had been repaired | Only the day it was found shows |
| 19 | 4 | `loa.artifacts` | `loa:ferryman_lantern`, `loa:shield_wall_drum` and `loa:moneylender_ledger` are listed |
| 20 | 4 | `loa.give_artifact loa:ferryman_lantern`, equip it, then `loa.bonuses` | The Ferryman's Lantern shows in the trinket slot with its own description and story. Its bonuses show under its name: sight +10%, speed +3%, morale +4 |
| 21 | 4 | Hover over party speed on the map | The lantern's bonus is in the tooltip with its name |

## Modding guide

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 22 | 6 | Follow section 1 of `docs/modding-guide.md`: make a pack with an `<EasyArtifacts>` file holding the Silver Horn example. Enable it after LOA | `loa.packs` lists the pack. `loa.give_artifact mypack:silver_horn` gives the horn with its bonuses |
| 23 | 6 | Add the guide's wounded knight event and hunting lodge to the pack, then `loa.reload` | `loa.reload` reports no problems. `loa.fire_event mypack:wounded_knight` shows the event. The hunting lodge is on the camp screen |

## Switches

| Step | Note | Do | You should see |
| --- | --- | --- | --- |
| 24 | 1 | Switch Landing off in Mod Options, then talk to a lord | The mercenary lines show as vanilla has them, and the oath has no warning. The game stays playable |
| 25 | 3, 4 | Switch Artifacts off, then on again | The artifacts disappear and come back. The game stays playable |
