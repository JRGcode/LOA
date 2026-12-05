# Varek's companion and feature showcase: in-game check

This check is for the human tester. The agent has not run any of it. It covers [varek-companion-showcase.md](varek-companion-showcase.md).

## Setup

1. Close the game and deploy with `dotnet build -c Release -p:DeployToGame=true`.
2. Open LOA's log at `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`. It should load with no content errors.
3. Open the developer console with Alt + ~. Unpause the map between steps so the hourly and daily ticks run.
4. `loa.chains` lists running chains and their stage. `loa.chain_goto loa:varek_reclaims_tyal <stage>` jumps to a stage, which is the quick way through the long parts.

## The start and its companion

| Step | Do | You should see |
| --- | --- | --- |
| 1 | New game, start screen, Narrative: **Varek the Exile** | The start window lists Ingrith as a companion |
| 2 | Begin | Varek's intro event. Ingrith is in the party and in the clan screen as a companion, aged about 29, with a bow and Sturgian gear |
| 3 | Open Ingrith in the character screen | Bow 110, Scouting 90 and their focus points, Honor and Mercy |
| 4 | Camp, Stories tab | **Varek Reclaims Tyal**, its first stage saying Ingrith wants to ride ahead. Her name stands wherever the text has {SWORN} |
| 5 | `loa.apply_start loa:varek` in an older save | Ingrith joins that party too. (A second Ingrith, if run twice, is expected) |

## The chain

| Step | Stage | Do | You should see |
| --- | --- | --- | --- |
| 6 | road_north | Wait up to 2 days | **Hunting Country**, with Ingrith standing in front of the art. **Hunt** shows only because her Bow is 60 or more. Scout rolls her Scouting |
| 7 | tend_sworn | `loa.chain_goto loa:varek_reclaims_tyal tend_sworn` | A "-10% party speed, A wounded scout" line in `loa.bonuses`. After 3 days the chain moves on to gather_allies |
| 8 | gather_allies | Ride into Varcheg | The allies event fires on arrival (this was broken before: it waited for a town called "varcheg") |
| 9 | jarl_audience | Find the Sturgian lord the Stories tab names, and talk to him | **The King's Ear** opens from the conversation. Spy is greyed out unless Ingrith has Roguery 20 |
| 10 | wolf_trail | Keep 20 or more fit men | **Wolf Sign** after up to 3 days. The stage ends once both objectives are done. The fence side chain starts and shows on the Stories tab |
| 11 | side chain | Visit a town with a gang leader or merchant of bad character | **The Fence's Price**. Buy needs 500 gold. If no notable is found, the side chain ends "missed" after 20 days |
| 12 | rival_company | Wait a day | **The Grey Wolves** event, and their party on the map. Beat it: 15 renown, and Ragna Grey-Pelt's company (the Grey Wolves' survivors) appears at Varcheg as an NPC adventurer |
| 13 | final_choice | Pick **Retake Tyal** | The chain goes to tyal_road |
| 14 | tyal_road | Find the wardens near Tyal and beat them | The chain goes to march_on_tyal |
| 15 | march_on_tyal | Ride into Tyal | **The Gates of Tyal** |
| 16 | sworn_oath | Wait a day | **The Huntress's Oath**, Ingrith in front. **Stay** is greyed out until her relation with you is 5 or more |
| 17 | | Pick **Huscarl** | Tyal Huscarls can be recruited from the camp's Bands tab. Ingrith gains Leadership XP |
| 18 | tyal_retaken | | The chain ends. `loa.bonuses` shows "+1 daily Prestige, The exile come home" for 30 days |

## Side ways

| Step | Do | You should see |
| --- | --- | --- |
| 19 | Load a save from step 13 and pick **Sell the claim** | The chain ends at claim_sold: 5,000 gold and 10 Prestige lost |
| 20 | While the chain runs, open the Decisions tab | **Rally the Exiles** (needs 400 gold), which opens its own event. It goes once the chain ends |
| 21 | While the chain runs, talk to any Sturgian lord | A line, "My clan held Tyal before the debts...", asked once. It isn't offered once the chain ends |
| 22 | Dismiss Ingrith, or let her die, before sworn_oath | The oath scene doesn't fire, and the stage runs out after 10 days instead of getting stuck |
| 23 | Start a non-Varek game, then `loa.start_chain loa:varek_reclaims_tyal` | The chain picks a companion from your party for {SWORN}. With no companion, the stages that need her run out |

## Save and load

| Step | Do | You should see |
| --- | --- | --- |
| 24 | Save in the middle of wolf_trail, quit to the menu, load | The chain, the side chain, the stage, the days left and Ingrith in the {SWORN} scope are as they were |

## The editor

| Step | Do | You should see |
| --- | --- | --- |
| 25 | `node ../LOAEditor/server.js`, open LOA's pack, Starts, **Varek the Exile** | Varek and Ingrith ({SWORN}) on the overview, and no problems |
| 26 | The chain, Characters card | The sworn pick is `party_companion`, with a note that the Varek start fills it with Ingrith |
| 27 | In a scratch pack, **+ A new-game start**, add a companion, then make a chain from the start | The chain gets a `party_companion` scope named after the companion |
| 28 | Add a fifth companion, or give two the same scope | An error on the start's Problems tab |
