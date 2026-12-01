# Phases 5 and 6 in-game check

This check is for the human tester. The agent has not run any of it. It covers C15 to C20: events, decisions, chains, the start screen and Varek the Exile. The notes are in [C15-events.md](C15-events.md), [C16-C18-decisions-chains-content.md](C16-C18-decisions-chains-content.md) and [C19-C20-start-screen-varek.md](C19-C20-start-screen-varek.md).

## Setup

1. Close the launcher, then deploy with `dotnet build -c Release -p:DeployToGame=true`.
2. Open LOA's log at `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Open the developer console with Alt + ~ when a step asks for it. Unpause the map between steps so the hourly and daily ticks run.

## Part 1: the start screen

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Start the game and look at the main menu | A "Life of Adventure" button next to Sandbox. Hovering over it explains it |
| 2 | Click it | The start screen: Make Your Own on the left and selected, then Varek the Exile under "Narrative campaigns". Clicking Varek shows his story, what he starts with, and his art on the right |
| 3 | Click Make Your Own | It says you design your hero and have 10 points for purpose, bands and artifacts, and 1000 gold |
| 4 | Press Back, or Escape | The screen closes and the main menu works as before |
| 5 | Start a vanilla Sandbox game, then quit to the main menu | No LOA questions. With Character Creator loaded, its screen replaces vanilla's creation, with no LOA panel |
| 6 | Open the screen, pick Varek and press Begin | No starting options screen. Character creation goes straight to the banner, clan name and review. There is no culture, face or background stage |
| 7 | Finish creation | A "Where your story begins" question offers Tyal. Choose "Choose another town", then Sturgia towns, and look at the list. Go Back and choose Begin in Tyal |
| 8 | Look at the map, your party and the character screen | The party is at Tyal's gate. The hero is Varek, 34, in Sturgian veteran warrior kit, with Two Handed 120, Leadership 80 and 1 unspent focus point. Valor 2, honor -1. 2000 gold. Two bands (veteran warriors and spearmen). The camp screen's Artifacts tab has Tyal's Due. The purpose is Legitimist |
| 9 | Run `loa.starts` | The two starts are listed, and "This game began with: loa:varek" |
| 10 | Wait a day | The event "The Exile's Road" opens. Pick either option |
| 11 | Save, quit to the main menu, and load the save | `loa.starts` still says the game began with loa:varek |

## Part 2: Varek's chain

Use the same game. The chain's stages show on the camp screen's Stories tab.

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Press X and open the Stories tab | "Varek Reclaims Tyal", stage "Go to Varcheg", with days left |
| 2 | Travel to Varcheg and enter it | The event "Haldvar's Hall". Pick "Hold him to his oath". A bonus of -15% battle deaths shows in `loa.bonuses` with the source "Haldvar's huscarls" |
| 3 | Look at the Stories tab, then wait a day | The stage is now "Defeat the Grey Wolves". A day later the event "The Grey Wolves" opens. A party named The Grey Wolves hunts your party on the map |
| 4 | Beat the Grey Wolves | The stage moves on and the event "The Price of Tyal" opens at once |
| 5 | Pick "Burn the letter" | The stage is "Go to Tyal" |
| 6 | Travel to Tyal and enter it | The event "The Gates of Tyal". After it, the chain ends with the text about Tyal's people, Prestige rises by 60, and `loa.flags` lists loa:varek_tyal_retaken |
| 7 | Run `loa.start_chain loa:varek_reclaims_tyal`, then `loa.chain_goto loa:varek_reclaims_tyal final_choice` and wait two days. Pick "Sell it" | The chain ends with the claim sold, and 5000 gold is added |
| 8 | Run `loa.start_chain loa:varek_reclaims_tyal`, then `loa.chain_goto loa:varek_reclaims_tyal rival_company`, and run from the Grey Wolves until the stage times out (30 days) | The chain ends with the rival claiming Tyal, and the Grey Wolves party is gone from the map |

## Part 3: the other starts

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Start Make Your Own | With Character Creator loaded, the points are spent on its screen ([ui-pass-in-game-check.md](ui-pass-in-game-check.md), Part 3). Without it, vanilla's whole creation runs, then "Your company's purpose" asks for a purpose and "Bands and artifacts" for the rest. Picking more than 10 points' worth says it costs too much |
| 2 | Finish the picks and the town question | The bands and artifact you picked are in the party, with 1000 gold |
| 3 | In any game, run `loa.apply_start loa:varek` and close the console | Varek's gold, skills, traits, bands and axe are added, the chain starts, and the town question asks again |

## Part 4: events and decisions (C15 to C18)

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Load a save and look at LOA.log | A line "Preloaded N art files in X ms". Pressing X opens the camp screen with its pictures at once |
| 2 | Run `loa.events`, then `loa.fire_event loa:stranger_at_camp` | The event window, with the player and the stranger as 3D figures, art, and options. An option with a skill check shows its odds |
| 3 | Pick "listen" | "The Oathbreaker's Debt" starts and shows on the Stories tab |
| 4 | Open the camp screen's Decisions tab | Hold a camp feast, Pay a bonus, Drill the company and Put word out for old debts. A decision you can't afford is greyed out with the reason |
| 5 | Take "Drill the company", then look at the tab again | Its effect applies and it shows its cooldown |
| 6 | Play a few in-game days | Random events show now and then, at most one every two days |

## Part 5: switches

| Step | Do | You should see |
| --- | --- | --- |
| 1 | In Mod Options, turn off "Starting a game" and go back to the main menu | The Life of Adventure button is gone. Vanilla's Sandbox start works |
| 2 | Turn off decisions and chains, and load a save | The Decisions and Stories tabs show nothing to take or follow, and the game plays normally |

## Placeholder art

- Every start, event and decision names its own art file, and each unique artifact its own portrait. None of these files is painted yet, so the screens show the placeholders: `event/default` for starts and events, `decision/default` for decisions, and the type's art for unique artifacts (Tyal's Due shows the famed blade). The pieces are listed in [art-needed.md](../art-needed.md).

## Part 6: personal stats on artifacts

| Step | Do | You should see |
| --- | --- | --- |
| 1 | In any LOA game, open the character screen and hover over hit points. Note the number | Vanilla's hit point tooltip, no LOA lines |
| 2 | Run `loa.give_artifact loa:wolfskin_mantle`, equip it on the camp screen's Artifacts tab, then look again | Hit points are 10 higher, and the tooltip has a line for The Wolfskin Mantle |
| 3 | Start a battle (or a fight in an arena) | The hero's health bar starts at the new maximum |
| 4 | Run `loa.give_artifact loa:varek_axe`, equip it and run `loa.bonuses` | `hero_skill_xp` +10% from Tyal's Due, and `hero_hit_points` +10 from the mantle |
| 5 | Note one skill's experience bar, fight, and compare with the same fight with the axe unequipped | A little more experience with the axe equipped |
| 6 | Unequip both | Hit points go back to the number from step 1 |
