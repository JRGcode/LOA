# Big in-game check: everything not yet confirmed

This check is for the human tester. The agent has not run any of it. It merges every in-game check still open into one run, ordered so a few campaigns cover it all. C01 to C07, F02 to F06 and C12 to C14 are confirmed and not repeated.

| Part | Covers | From |
| --- | --- | --- |
| A | Start screen, Character Creator, Make Your Own | [ui-pass-in-game-check.md](ui-pass-in-game-check.md), [phase5-6-in-game-check.md](phase5-6-in-game-check.md) parts 1 and 3 (C19) |
| B | Varek the Exile and his chain | phase5-6 parts 1 and 2 (C17, C20) |
| C | The camp screen | [U01-in-game-check.md](U01-in-game-check.md), [testing-fixes-in-game-check.md](testing-fixes-in-game-check.md) |
| D | Contracts, map icons and reward picks | [C08-C09-in-game-check.md](C08-C09-in-game-check.md), [C10-C11-in-game-check.md](C10-C11-in-game-check.md), testing fixes |
| E | Events, decisions and artifact stats | phase5-6 parts 4 and 6 (C15, C16, C18), UI pass part 5 |
| F | Intrigue | [C21-C22-in-game-check.md](C21-C22-in-game-check.md) |
| G | Traits | [C23-in-game-check.md](C23-in-game-check.md) |
| H | NPC adventurers | [C25-in-game-check.md](C25-in-game-check.md) |
| I | Landing | [C24-in-game-check.md](C24-in-game-check.md) |
| J | Saves, old saves and vanilla characters | all of the above |
| K | The switches | all of the above |
| L | A long play | all of the above |

Steps were updated where later work changed them. Paths were removed, the camp screen has eight tabs, contracts post near the player, and the map icons have their own art. Where this file and an older check disagree, go by this file.

## Setup (once)

1. Close the launcher, then deploy with `dotnet build -c Release -p:DeployToGame=true`. This writes `Modules/LOA` and `Modules/CharacterCreator`. The deploy doesn't delete old files. You can delete these leftovers from the game's `Modules/LOA` folder: `ModuleData/LOA/paths/`, `LoaArt/path/` and `LoaArt/ui/tab_paths.png`.
2. In the launcher, tick Character Creator and Life of Adventure, with Character Creator above LOA.
3. LOA's log is `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`. Each line starts with its system, such as `[Contracts]`, `[Intrigue]`, `[Traits]`, `[Landing]` or `[NpcAdventurers]`. Character Creator writes to the game's `rgl_log` in the same folder, with lines starting `[CharacterCreator]`.
4. Alt + ~ opens the developer console. Unpause the map between steps so the hourly and daily ticks run.
5. Keep these saves to hand for Part J: one from before C08 that holds a contract, one from the build that still had Paths, one with a renamed company, and one with bands from before U01.

## Part A: starting a game

### A1. The start screen

| Step | Do | You should see |
| --- | --- | --- |
| A1.1 | Look at the main menu | A "Life of Adventure" button next to Sandbox. Hovering over it explains it |
| A1.2 | Click it | Make Your Own is first and selected. Below it, under a "Narrative campaigns" heading with a story icon, is Varek the Exile. There is no Random Adventurer |
| A1.3 | Look at Make Your Own's details, then Varek's | Short lines, each led by an icon, with numbers in gold. Make Your Own says you design your hero and have 10 points for purpose, bands and artifacts, and 1000 gold. Varek's story, starting kit and art fit without overlapping |
| A1.4 | Press Back, or Escape | The screen closes and the main menu works as before |
| A1.5 | Pick Make Your Own and press Begin | The game opens straight into character creation. There is no Default/Advanced starting options screen |

### A2. The creator on its own

| Step | Do | You should see |
| --- | --- | --- |
| A2.1 | Look at the creator | Left: banner, the name and clan name in boxes, then Culture, Sex, Age and Outfit with arrows, Start town, Appearance and Banner, then "Your company". Centre: the hero. Right: culture feats in green and red, attributes and skills with − and + buttons, then traits. The − and + buttons are gold-edged squares with a bright sign; one that can't be pressed is faded |
| A2.2 | Look at the hero, on a normal and on an ultrawide screen | The hero fills most of the middle's height. Nothing is cut off |
| A2.3 | Look at the option rows and the right column | No plain white boxes. Rows have a dark background. The numbers and buttons line up in straight columns |
| A2.4 | Step through the cultures, then change sex, age and outfit | The hero and the feats change each time. An older age gives more free focus and attribute points |
| A2.5 | Type a new name and clan name, then clear the name box | Both change as you type. With the name cleared, Begin greys out with "Give your hero a name." |
| A2.6 | Press + on a skill's focus, an attribute, and a skill's Levels | The age's free points are used first. Levels adds 10. − gives them back. + greys out at the game's cap. The summary reads "Free: 2 focus points, 1 attribute points and 100 skill levels" at age 20, with a red line while free skill levels are left |
| A2.7 | Change the age to 50, then back to 20 | At 50 there are 160 free skill levels. Back at 20, levels past the free 100 are paid from the company's points (with LOA) or taken back, newest first (without it) |
| A2.8 | Press Appearance, change the face, press Done. Repeat, but press Cancel | The face editor works the first time, with no sex switch needed. Done keeps the new face, Cancel keeps the old one, no crash |
| A2.9 | In Appearance, switch the sex and press Done | The creator's Sex row matches |
| A2.10 | Press Banner, change it, press Done. Change it again and press Cancel | No crash. The banner shows the first change, not the second |
| A2.11 | Press Choose by Start town and type part of a town name | A list in a box over the dimmed creator (not a white screen), each town with its owner's banner and clan. The search narrows it; a search with no match says so |
| A2.12 | Pick a town and close the list. Then press Escape with the list closed | The Start town row shows the town and its owner's banner. Escape opens the escape menu; closing it loses nothing |

### A3. LOA's points on the creator

| Step | Do | You should see |
| --- | --- | --- |
| A3.1 | Look at "Your company" | "10 of 10 points left". A Power level dropdown (Humble: 10 points), a Purpose dropdown, a Bands grid with a "+" tile, then Artifacts. Begin is greyed out with "Choose your company's purpose." |
| A3.2 | Hover over options and tiles, then pick a purpose | Each has a tooltip with its cost. One purpose at a time. Begin is now enabled |
| A3.3 | Press "+" in Bands and pick one | Only bands of the hero's culture. The pick becomes a tile with the troop's portrait, and the points go down |
| A3.4 | Change culture, then click a band tile | Bands of the old culture leave and their points come back. Clicking a tile takes it off and gives its points back |
| A3.5 | With points left, press + on a focus, an attribute and a skill's levels | After the free points: a focus point costs 1, an attribute point 2, +10 skill levels 1. + greys out when the points run out |
| A3.6 | Set Power level to Legendary ("30 points"), spend some, then set Humble again | Points left go red and below zero. Begin greys out with "Your picks and stats cost more points than you have" |
| A3.7 | Fix the points, choose a start town and press Begin | The game starts at that town's gate. No purpose, bands-and-artifacts or start town popups |
| A3.8 | Check the party, the camp screen and the character screen | The purpose, bands and artifacts picked, 1000 gold, the bought stats, and the name, culture, age and face from the creator. LOA.log says "the creator placed the party, so no town is asked" |
| A3.9 | `loa.starts` | Both starts listed |
| A3.10 | Start again and press Begin with no start town | The game starts at the culture's vanilla starting point, with no town popup |

**Keep this game.** It is the test bed for parts C to I.

### A4. Other starts and fallbacks

| Step | Do | You should see |
| --- | --- | --- |
| A4.1 | Start a vanilla Sandbox game | The creator opens with no "Your company" panel. Begin starts a normal game with no LOA questions |
| A4.2 | Start story mode with the creator ticked | Vanilla's story-mode creation runs, not the creator |
| A4.3 | Untick Character Creator in the launcher and start Make Your Own | Vanilla's whole creation runs, then "Your company's purpose" and "Bands and artifacts". Picking more than 10 points' worth says it costs too much. The picks and 1000 gold arrive. LOA.log says Character Creator is not loaded. Tick it again afterwards |

## Part B: Varek the Exile

| Step | Do | You should see |
| --- | --- | --- |
| B1 | On the start screen, pick Varek and press Begin | The creator doesn't open. Creation goes straight to the banner, clan name and review |
| B2 | Finish creation | "Where your story begins" offers Tyal. Choose "Choose another town", then Sturgia towns, look at the list, go Back and choose Begin in Tyal |
| B3 | Look at the map, party and character screen | At Tyal's gate. Varek, 34, in Sturgian veteran kit, Two Handed 120, Leadership 80, 1 unspent focus point. Valor 2, honor -1. 2000 gold. Two bands (veteran warriors and spearmen). Tyal's Due on the Artifacts tab. Purpose Legitimist |
| B4 | `loa.starts` | "This game began with: loa:varek" |
| B5 | Wait a day | "The Exile's Road" opens. Pick either option |
| B6 | Press X, open the Stories tab | "Varek Reclaims Tyal", stage "Go to Varcheg", with days left |
| B7 | Enter Varcheg | "Haldvar's Hall". Pick "Hold him to his oath". `loa.bonuses` has -15% battle deaths from "Haldvar's huscarls" |
| B8 | Look at Stories, then wait a day | Stage "Defeat the Grey Wolves". A day later "The Grey Wolves" opens and a party of that name hunts you |
| B9 | Beat the Grey Wolves | "The Price of Tyal" opens at once. The letter's text is readable against its background |
| B10 | Pick "Burn the letter", then enter Tyal | Stage "Go to Tyal", then "The Gates of Tyal". The chain ends with the text about Tyal's people, Prestige +60, and `loa.flags` lists loa:varek_tyal_retaken |
| B11 | `loa.start_chain loa:varek_reclaims_tyal`, `loa.chain_goto loa:varek_reclaims_tyal final_choice`, wait two days, pick "Sell it" | The chain ends with the claim sold, +5000 gold |
| B12 | `loa.start_chain loa:varek_reclaims_tyal`, `loa.chain_goto loa:varek_reclaims_tyal rival_company`, and run from the Grey Wolves for 30 days | The chain ends with the rival claiming Tyal, and the Grey Wolves are gone from the map |
| B13 | Save, quit to the main menu and load | `loa.starts` still says loa:varek |
| B14 | In the Part A game, `loa.apply_start loa:varek` and close the console | Varek's gold, skills, traits, bands and axe are added, the chain starts, and the town question asks again. (Do this last in that game, or in a copy of it) |

## Part C: the camp screen

Use the Part A game. Add gold with `campaign.add_gold_to_hero 20000`, a band or two with `loa.give_band <id>`, and hire two companions for the officer steps.

### C1. The window and the Camp tab

| Step | Do | You should see |
| --- | --- | --- |
| C1.1 | On the map, press X | The camp screen opens over the map and time stops. Under the title: "Prestige: 0"; hovering explains Prestige |
| C1.2 | Look at the side tabs | Eight: Camp, Bands, Purpose, Officers, Artifacts, Decisions, Stories and Intrigue (a sealed-letter icon). No Paths tab |
| C1.3 | Look at the window and the scene | The game's usual panel and stone frame. A drawn brown backdrop with the Command tent and its name plate in the middle, one free slot ("+") and some padlocked slots. No torn or stretched picture behind the scene and detail panel, only a dark shade inside the gold trim. Building names float beside their label icon in light outlined text, with no black box |
| C1.4 | Search the log for "Camp art" | At most a line that the backdrop is a 24-bit PNG loaded as 32-bit RGBA. A "not found" line means a missing PNG |
| C1.5 | Hover over the slots count | A tooltip naming the base slot, and the Command tent once built |
| C1.6 | Click the Command tent | The detail panel opens: title, a large picture (inside its frame, on a dark backing) with "Not built" and tier diamonds beside it, the description, what it gives now and next, then cost, days and **Build** on one row |
| C1.7 | Press Build | Gold goes down. The tent shows its being-built art and the days left. The panel shows progress and **Stop building** |
| C1.8 | While it builds, hover over another building's greyed Build, then click a locked slot | A hint says why it can't be built. The locked slot says which tent level opens it |
| C1.9 | `loa.finish_build`, then click the tent's diamonds 1, 2 and 3 | Under the picture, "Level 1 (current)" and only what level 1 gives; then "Level 2 (next)", then "Level 3 (after level 2)". The diamond on show has the painted underline, which moves as you click. Cost and **Build** stay for level 2. An unbuilt building shows "Level 1 (not built yet)" |
| C1.10 | Click the free slot, pick a building, Build, `loa.finish_build` | The slot lists the buildings with art and cost; once done it shows the finished art, "Level 1" |
| C1.11 | Raise the tent to level 2, then 3 | A locked slot frees at each level. 4 slots in all at level 3. With six buildings, two can't be built. With every slot full, a new building's hint says there is no free slot; upgrades still work |
| C1.12 | Look over every tab for boxes and text | Frames and lines sit on the edge of their boxes. No text runs past its box or over another |

### C2. Bands

| Step | Do | You should see |
| --- | --- | --- |
| C2.1 | In the camp menu, hire a T2 and a T4 band | A T2 band has 11 men, a T4 band 8 |
| C2.2 | Open the Bands tab | The header reads "Your bands 2/3"; hovering shows capacity sources and the company factor. Provisions with the food icon on the left (hover: days left), **Refill all** and its price on the right. Recruits on the right of the tab |
| C2.3 | Look at a band row | No "#1" in names. Up and down arrows, the portrait with "1/2", the name and "10 of 10 men", a bonus box (or "No bonuses yet"), **Disband**, and **Refill** with its price (plus a small provisions refill when short). No "Full size" line or **Grow by** button |
| C2.4 | Refill a short band | Gold goes down and it fills. A full band's button reads "Full", greyed |
| C2.5 | Hover over the up arrow, then the portrait | The arrow's hint gives the unit cap, its base of 2, sources and fee. The portrait reads e.g. "Full size 10 of 20 (unit cap 2 × 10)" |
| C2.6 | Press the up arrow, then refill | Gold drops by the fee. "2/2", "10 of 20 men", and the refill fills the new places. The up arrow greys out with what raises the cap |
| C2.7 | Hover over and press the down arrow | The hint says it shrinks by 10, the men above leave, no refund. After: "1/2", "10 of 10 men", a message that 10 men left. Gold unchanged |
| C2.8 | Build Barracks tents level 1 (`loa.finish_build`) and reopen Bands | Portraits read "1/4". The bonus box shows "+2 Band unit cap" in green, "From Barracks tents" on hover. `loa.bands` shows the cap and each band's base and max |
| C2.9 | Get a bonus that hurts, if one is in play | It shows in red in the bonus box. With more than four bonuses the box scrolls |
| C2.10 | Press **Rename**, type "  The Iron   Hounds ", press Done. Try an empty name and one with { or < | "The Iron Hounds" on the title and over the party on the map. The bad names grey out Done with a reason |

### C3. Purpose and the company's name

| Step | Do | You should see |
| --- | --- | --- |
| C3.1 | New campaign (or one with no purpose): wait on the map | About 3 seconds in, a popup asks for the company's purpose. **Choose now** opens the Purpose tab |
| C3.2 | Start again and press **Later** | It doesn't come back while you play; it does after save and load, until a purpose is chosen. The log has "Asked the player to choose a purpose" each time. `loa.purpose_prompt` shows it at once |
| C3.3 | Look at the Purpose tab | Each purpose is a card with its round icon, name and description, a **Bonus** and a **Favours** column, and **Choose** on the right. The current one has a gold frame. A paid purpose asks first |
| C3.4 | Hover over Scholar, Legitimist and Brigand | None says its bonuses come with contracts. Scholar: +10% hero skill XP and +15% party healing. Legitimist: +10% Prestige gain and +20% pay from missive contracts. Brigand: +20% pay from delivery contracts and +15% ransom value |
| C3.5 | Without a custom name, choose Legitimist | "Your company takes the name The ... ...", with a word like Royal, Crown's or King's, over the party and on the title |
| C3.6 | `loa.reset_purpose_cooldown`, choose Freebooter | A new themed name, such as "The Black-Sail Rovers" |
| C3.7 | Rename the company, reset the cooldown, choose another purpose | Your own name stays. No naming message |
| C3.8 | Save, load, reset and choose again | Your own name still kept |
| C3.9 | Choose Legitimist, then `loa.spawn_contract loa:deliver_missive` | Its pay is 20% higher, and its hover lists "Legitimists". A bounty's pay is unchanged |

### C4. Attachments and officers

| Step | Do | You should see |
| --- | --- | --- |
| C4.1 | `loa.set_upgrade loa:quartermasters_wagons 1`, click it | "Attachments: 0 of 1", a gold "+" for the open place and a lock per later place. Hints say empty, or which level opens it |
| C4.2 | Click the "+" | A panel slides out to the left: "Build an attachment", "Quartermaster's wagons: 0 of 1 places used", one card per attachment with icon, name, cost, days, **Build**, its bonus in green, and what it needs or opens. It scrolls if long |
| C4.3 | Build **Spare axles**, then `loa.finish_build` | Gold -600. While building: its icon with a gold bar, and **Stop building**. Then "Attachments: 1 of 1", and the party speed tooltip lists "Spare axles". Clicking its icon shows it; again goes back |
| C4.4 | Click a lock, or open the picker with no free place | Every Build greyed with "no free place". Built ones read "Built" with a gold line. The X, the "+" again, or another building closes it. At wagons level 2 a new "+" appears and Reserve stores can be built |
| C4.5 | Open the picker with a purpose other than Mercenaries | **Sutler's cart** says it needs the mercenary purpose; Build greyed |
| C4.6 | Click Spare axles and press **Take down** | It asks, offering 300 back. Yes: +300 gold and the place frees |
| C4.7 | Open the Officers tab | Eight posts with icons. Closed posts say what opens them (the paymaster: Ledger clerks). The header counts the filled posts |
| C4.8 | `loa.set_attachment loa:reserve_stores`, click **Chief forager** | Its description, range ("Bonus by aptitude, 0 to 100"), what aptitude is made of, and companions best first with portrait, aptitude ("47, Average") and bonus |
| C4.9 | Hover over a companion, press **Appoint** | The hint adds up skill, second skill and traits. The post shows their name and bonus; the provisions tooltip lists "Chief forager: <name>" |
| C4.10 | Appoint them to another post, then **Dismiss** | They move; the first post is empty. Dismiss empties a post |
| C4.11 | Let an officer leave the party (or be captured), wait an hour | A message says they can't serve; the post is empty |
| C4.12 | Take down Reserve stores with a chief forager | The post closes and empties |
| C4.13 | With Mercenaries, build Sutler's cart, then change purpose | The cart gets a red wash and says it gives nothing now; its bonus leaves the tooltips. It returns with Mercenaries |
| C4.14 | `loa.officers` and `loa.camp_state` | Posts, holders, aptitudes, candidates, and the attachments built |
| C4.15 | Officer and building tooltips | No officer or camp building gives troop battle XP; the master-at-arms lowers battle deaths. (Valor +2 does give troop battle XP, Part G) |

### C5. Artifacts and Prestige (testing fixes)

| Step | Do | You should see |
| --- | --- | --- |
| C5.1 | `loa.give_artifact loa:oak_standard`, leave it in storage, note `loa.prestige`, wait 2 days | Prestige unchanged |
| C5.2 | Equip it, wait 2 days | Prestige +1. The camp screen and camp menu show "(+0.5 a day)" |
| C5.3 | `loa.artifact_wear 200`, wait 2 days | Prestige stops rising; the "a day" part is gone |
| C5.4 | `loa.give_artifact` loa:helm_common, then the masterwork, famed and illustrious helms; open Artifacts | A helm picture with a rim per rarity: more stars for famed, stars and rays for illustrious. The Oak Standard keeps its own picture |

### C6. Closing and menus

| Step | Do | You should see |
| --- | --- | --- |
| C6.1 | Close with the X, reopen, close with Esc | It closes each time and time goes back as it was |
| C6.2 | In a town menu, press X | It opens with a red line that another menu is open; every action is greyed out with that hint |

## Part D: contracts, map icons and reward picks

Use the Part A game, with about 20 men. `loa.spawn_contract <id> [tier]` starts a contract in your town or the nearest; `loa.contract_end <id> success` ends one.

### D1. Posting and the board

| Step | Do | You should see |
| --- | --- | --- |
| D1.1 | `loa.contract_board` | Offers only in the 3 towns nearest you, apart from now and then one tier 3+ offer farther off. A town with work shows **Contract board (1 posted)**, never more than 1 |
| D1.2 | Ride across the map, wait a day, `loa.contract_board` again | The common offers left behind are gone, new ones are near you, a far tier 3+ offer stays |
| D1.3 | In a town, `loa.contract_needs` | Each contract NEEDED with its daily chance, or not needed with a reason |
| D1.4 | `loa.contract_post` a few times, then `loa.contracts` | Offers appear where needed, up to the cap. Each shows its pay factor and days to lapse |
| D1.5 | Wait 10 days without taking one | It lapses: gone from `loa.contracts` and its board |
| D1.6 | Hover over a notable's offer, then a lord's | Notable: the giver's power sets the pay at X%, and what it does for the town. Lord: the clan's wealth sets the pay, up to twice the usual |

### D2. Contract types

| Step | Do | You should see |
| --- | --- | --- |
| D2.1 | Get a Grain for the town offer and take it | "(tier 1, 0 of 20 carried)". The tooltip lists the goods. No parties spawn |
| D2.2 | Bring 20 grain back and use **Hand over contract goods (1)** | The grain goes, the contract succeeds; food about +40, loyalty about +5 |
| D2.3 | Restore order: beat the thugs; then another, let it time out | Success: security +15, loyalty +5, giver +5 power. Timeout: fail relation, security -5 |
| D2.4 | Win Clear the road and Defend the village | Village hearths +20 or +30; Defend adds 10 militia |
| D2.5 | Win Hunt the bandits | A **Patrol** of the town's faction patrols near it for about 10 days |
| D2.6 | Hold a notable's contract and have them die | Cancelled cleanly |
| D2.7 | `loa.spawn_contract loa:escort_caravan` | A caravan of the town's faction, its name in **gold**, sets off; the quest names a nearby town not hostile to you |
| D2.8 | Ride with it to the target | Success when it arrives with you within about 8 |
| D2.9 | Another escort: ride away | Fails when it arrives without you |
| D2.10 | Another escort: watch for raiders, then let the caravan be destroyed | **Caravan raiders** appear some days (30% a day). Beating them doesn't end it. A destroyed caravan **fails** it, and the log says "was destroyed by", not "left the map: Missing" |
| D2.11 | Check a board in a town hostile to you | No escort offered |
| D2.12 | With 50 renown, `loa.spawn_contract loa:bounty_hunt` | One **Wanted outlaws** party, not marked, its name in **violet**. The quest says where it was last seen |
| D2.13 | Wait 2 days, read the quest log, `loa.spawned` | A scout report with nearest place and direction ("north-west of Zeonica"), every 2 days. Check it on the map. `loa.spawned` shows its position and distance |
| D2.14 | Beat the outlaws | Success |
| D2.15 | `loa.spawn_contract loa:deliver_missive` | A noble clan leader near the town, not hostile, tracked on the map |
| D2.16 | Wait a few days | **Hired riders** hunt you some days (20%). Scout reports every 3 days |
| D2.17 | Find the lord and talk | "I carry a missive for you from GIVER." Success. Other lords lack the line |
| D2.18 | Missive: have the lord die, or be captured | Death cancels cleanly. Write down what capture does |
| D2.19 | Let any of the three time out | Fails cleanly; its parties leave within a few days |
| D2.20 | `loa.spawn_party` any hostile template | Its name in violet; other bandits stay red |

### D3. Map icons

| Step | Do | You should see |
| --- | --- | --- |
| D3.1 | Look at a town with an offer | LOA's own badge above the town, apart from the nameplate: a dark bronze-rimmed disc with a painted symbol (crossed swords, a cart, a rider, a sealed letter, and symbols for each town contract), and a small tail pointing at the town. No vanilla icons. Towns without offers have none |
| D3.2 | Look at the stars | Gold stars on the lower half, one per tier. The hint's "(tier N)" matches |
| D3.3 | Hover over it and off | It brightens, then goes back. The hint: "Work in TOWN", the offer, pay and danger, and to go there |
| D3.4 | Click it | The camera jumps to the town; your party doesn't move |
| D3.5 | Pan and zoom | Icons stay over towns and hide off screen. Note if one covers the nameplate or sits too high or low |
| D3.6 | Take or let an offer lapse; `loa.contract_post` | Icons go or appear within about half a second |
| D3.7 | Talk to a party | No icons over the conversation; back after |
| D3.8 | Enter a town or battle and return; save and load | Icons back, no duplicates. After each load, "Contract map icons added to the map screen" once |

### D4. Reward picks

| Step | Do | You should see |
| --- | --- | --- |
| D4.1 | Succeed at a contract | Base gold and Prestige, then within an in-game hour **Choose a reward** with 3 different rewards. It can't be closed without taking one |
| D4.2 | Hover over each | Gold or Prestige amount, a band's size and troop, a bonus's stat, size and days, or a skill's level now and after |
| D4.3 | Take one | A green message; it arrives (purse, `loa.prestige`, band list, skill) |
| D4.4 | Take a timed bonus such as party speed | In the speed tooltip under the contract's name; `loa.bonuses` shows the end day; gone after |
| D4.5 | `loa.rewards`, then `loa.reward_pick loa:contract_large` a few times | 3 tables and waiting picks. Tier 3 rewards: gold 2,000 to 3,000, Prestige 200 to 300, veteran bands. No pick offers perk points. One popup at a time |
| D4.6 | Start a battle or conversation with a pick waiting; save and load with one waiting | Never opens during either. Survives load. `loa.reward_show` reopens, `loa.reward_discard <id>` drops |

## Part E: events, decisions and artifact stats

| Step | Do | You should see |
| --- | --- | --- |
| E1 | Load a save and look at the log | "Preloaded N art files in X ms". The camp screen's pictures show at once |
| E2 | `loa.events`, then `loa.fire_event loa:stranger_at_camp` | The event window: player and stranger as 3D figures, art, options. A skill check shows its odds. Effects are short coloured lines with icons, tightly spaced |
| E3 | Pick "listen" | "The Oathbreaker's Debt" starts and shows on Stories |
| E4 | Hover over an option, or a decision, with no effect | "Nothing happens." |
| E5 | Open Decisions | Hold a camp feast, Pay a bonus, Drill the company, Put word out for old debts. One you can't afford is greyed with the reason |
| E6 | Take "Drill the company" | It applies and shows its cooldown |
| E7 | Play a few days | Random events now and then, at most one every two days |
| E8 | Character screen, hover over hit points; note it | Vanilla's tooltip, no LOA lines |
| E9 | `loa.give_artifact loa:wolfskin_mantle`, equip it | Hit points +10 with a line for The Wolfskin Mantle. A battle starts at the new maximum |
| E10 | `loa.give_artifact loa:varek_axe`, equip it, `loa.bonuses` | `hero_skill_xp` +10% from Tyal's Due, `hero_hit_points` +10 from the mantle. A little more skill XP in a fight |
| E11 | Unequip both | Hit points back to E8 |

## Part F: Intrigue

Pick a lord (`<lord>`, name or id), and a notable (`<notable>`) you can reach.

| Step | Do | You should see |
| --- | --- | --- |
| F1 | Open the Intrigue tab | "0 secret(s) known, 0 favour(s) owed", both columns empty |
| F2 | `loa.give_favour <lord>` | "<lord> owes you a favour." Listed as "A favour", "Ready to call in" |
| F3 | Talk to the lord | "About that favour you owe me..." |
| F4 | Choose it | "I have not forgotten...". Options: friendship, "My men want paying..." (greyed with a reason under 2000 denars) and "Nothing yet...". No "Clear my name" without a crime |
| F5 | "Nothing yet..." | Back to the lord's options. The favour remains |
| F6 | Call it in for friendship | Relation +15. The favour is gone everywhere |
| F7 | Commit a crime in their realm, give a favour, talk | "My name has been blackened..." shows and sets the crime rating to 0 |
| F8 | `loa.give_favour <lord> strong`, call it in | "Leverage", "Resting: 84 day(s)". The line hides while resting. Leverage is never spent |
| F9 | `loa.give_favour <notable>`, talk | Clear my name (with crime), speak for me (+20 relation), 1000 denars |
| F10 | Finish a notable's own quest | A message that they owe you a favour |
| F11 | `loa.reveal_secret <lord>`, other lords until one works | "You learn a secret of <lord>: ...". Listed with portrait, the name in purple and its text |
| F12 | Hover over Expose and Hold it over them | Expose: renown and relation costs. Hold: a favour once, or leverage every 84 days |
| F13 | Hold it over them | The secret leaves; the lord is under favours ("Leverage" or "A favour") |
| F14 | Reveal another and Expose | "You expose ...". Their clan's renown and relation with you drop |
| F15 | Appoint a Roguery companion as Spymaster (tent tier 2) | The eye-in-a-mask medallion and "Daily chance to learn a secret" 1 to 10. Secrets arrive over days or weeks |
| F16 | `loa.play_dialogue loa:favour_lord <lord>` with a favour owed | The dialogue in the event window; a "[Favour]" option spends it |

## Part G: traits

| Step | Do | You should see |
| --- | --- | --- |
| G1 | `loa.traits` | "Trait bonuses on", your five traits and the bonuses in effect (none at 0) |
| G2 | `loa.set_trait valor 2`, `loa.traits` | "3 trait modifier(s) in effect". Valor +2 with the game's level name: `party_morale 6 flat; troop_battle_xp 0.1 percent; battle_deaths 0.05 percent;` |
| G3 | Hover over party morale on the map; `loa.bonuses` | A line for Valor's level name, +6. The three modifiers under the level name |
| G4 | `loa.set_trait valor 1` | Only morale +3 under the level 1 name |
| G5 | `loa.set_trait mercy -2`, `loa.traits` | Ransoms +20%, morale -3 |
| G6 | `loa.set_trait valor 2`, `loa.fire_event loa:snowbound_pass` | A gold third option starting "[" and the level name: "...break the trail yourself..." |
| G7 | Hover over it, then "Put every man to the shovels." | "Open to you because you are ...", "Shows Valor (+10 trait XP)", the morale effect. The second shows Valor and an odds line for Valor |
| G8 | Choose the gold option | Morale +8 for 7 days, "Led from the front" |
| G9 | `loa.set_trait valor 0`, fire it again | No gold option |
| G10 | `loa.set_trait honor -1`, `loa.fire_event loa:roadside_ambush` | A gold "Leave a cart of wine on the road..." |
| G11 | `loa.set_trait calculating -1`, 200+ denars, `loa.fire_event loa:camp_wrestling` | A gold "Throw your purse in the ring..." with odds. All four options fit |

## Part H: NPC adventurers (new)

Have at least 3,000 denars.

| Step | Do | You should see |
| --- | --- | --- |
| H1 | `loa.adventurers` | "NPC adventurers on: N of at most 15." |
| H2 | Wait 3 days, then `loa.adventurers` | One new company a day: id, "&lt;Leader&gt;'s Company led by &lt;Leader&gt;", `loa:fortune_hunter` or `loa:wanderer`, men, gold, and what it's doing |
| H3 | Find them on the map | At towns of their own culture across the map, not all near you. Small parties of basic troops (12 to 22 for fortune hunters, 6 to 12 for wanderers), led by a hero with a banner |
| H4 | `loa.spawn_adventurer random empire` | "Spawned loa_npc_N", an imperial leader, at the town nearest you |
| H5 | Watch it a few days, or `loa.adventurer_plan loa_npc_N` | It rides to a town with an offer it can handle (or a wanderer to a nearby town). It doesn't wander like a lord or join a war |
| H6 | Open a town's board (`loa.contract_board` forces an offer); don't take it | The board as usual |
| H7 | `loa.adventurer_take loa_npc_N`, close the console | A red message: "&lt;Company&gt; took the &lt;contract&gt; contract in &lt;town&gt; before you could." The offer is gone |
| H8 | The event | "Beaten to the Board" names the leader and town. Three options, all open, each tooltip says what it does. "Raise a cup": +3 relation. "Remember the name": -5 relation, +3 morale for 5 days |
| H9 | `loa.adventurers`, then `loa.adventurer_resolve loa_npc_N` | "on &lt;contract&gt; until day X", rivalry 1. Then it succeeds (more gold, Prestige, 1 done) or fails (fewer men), and is idle |
| H10 | Talk to its leader on the map | "Whose company is this, and what brings you to these roads?" The reply names the company, goal and record. `loa.adventurers` marks it met |
| H11 | Look at the hire line | "Ride with me for a while. I'll pay X." X is a quarter higher per point of rivalry. Greyed with a reason if it's on a contract, you have one hired, or you can't pay |
| H12 | Hire it | Gold -X. A green message: it rides with you until your next contract is done. It follows you |
| H13 | Attack bandits with it nearby | It joins on your side |
| H14 | Finish a contract (or `loa.contract_end`) | The company goes its own way, with a message |
| H15 | `loa.hire_adventurer loa_npc_N free`, then the leader's dismiss line | It leaves. `loa.dismiss_adventurer` does the same |
| H16 | Hire it, let 30 days pass without a contract | It leaves after 30 days |
| H17 | Defeat a company, or capture its leader | It is gone from `loa.adventurers` |
| H18 | `loa.remove_adventurer loa_npc_N` | "Removed loa_npc_N." Party and clan gone |

## Part I: landing

Do this after Parts C to H, as it changes the clan. Leave a few bands, and some men outside them.

| Step | Do | You should see |
| --- | --- | --- |
| I1 | `loa.landing` | "Landing on. The player's clan is an adventurer company." Independent, 0 fiefs. Found: possible. Abandon: "already an adventurer company" |
| I2 | Decisions tab | A Realm group with "Found a realm", greyed, with lines for a fief, clan tier 3, 400 Prestige, 15,000 denars. No "Abandon your realm" |
| I3 | `loa.give_fief town_V1` | The town is yours, still an adventurer; a green message points to Found a realm |
| I4 | `loa.effect add_gold value=20000`, `loa.prestige 500`, reach clan tier 3 | The lines turn green |
| I5 | Take "Found a realm" | A name box ("Realm of" and your clan). A green message; gold -15,000, Prestige -400 |
| I6 | Kingdom screen (K), `loa.landing` | Your kingdom with your clan ruling and the town. "The player's clan is landed." |
| I7 | Talk to notables; `loa.bonuses` within an hour | Volunteers can be recruited. The camp bonuses are gone |
| I8 | Save, load, check the log | `[Landing] Landing on: the player's clan is landed, ruler, 1 fief(s)` |
| I9 | Recruit men outside bands, open Decisions | "Abandon your realm" open; "Found a realm" gone |
| I10 | Take it | A red message with how many men without a band leave. Bands, artifacts, companions stay. The kingdom is gone; the town goes to another clan or a ruler of its culture. Recruiting is locked again |
| I11 | `loa.give_fief town_V1`, `loa.found_realm`, name it | Landed, no costs |
| I12 | `loa.realm_lost` | "Lands Lost". "Take to the road" has a tooltip; "Hold on" is open to all. "Hold on" changes nothing |
| I13 | Optional: lose the last fief for real | "Lands Lost" comes up by itself |
| I14 | `loa.abandon_realm`, join a kingdom as a vassal, `loa.give_fief castle_V1` | Adventurer and vassal at first; with the castle, a green message that you are a landed lord |

## Part J: saves, old saves and vanilla characters

| Step | Do | You should see |
| --- | --- | --- |
| J1 | In the Part A game, with a hired company, a company on a contract, a waiting reward pick, intrigue entries, trait bonuses and a built camp: save, quit, load | Everything as before: camp buildings, tiers, attachments, officers and the build under way; grown bands keep their size; the company's name; the pick shows; `loa.intrigue` the same, with rest days; `loa.bonuses` lists each trait bonus once; `loa.adventurers` the same, with an `[NpcAdventurers]` summary line in the log; the hired company still follows |
| J2 | Load the pre-C08 save that holds a contract | No errors. The contract still works and its success offers a pick. Old boards are gone; new offers post the new way |
| J3 | Load the Paths-era save | No errors. If `paths/paths.xml` is still in the game folder, one warning that `<Paths>` was skipped, nothing else about Paths |
| J4 | Load the save with a renamed company, choose a purpose | The custom name is kept |
| J5 | Load the pre-U01 save with bands | Each band keeps its old size as its base and can grow. No attachments or officers, no complaints in the log |
| J6 | Load a save from before C21 to C25 | It loads. No secrets or favours, no companies yet (they start appearing a day later), traits apply |
| J7 | Play a non-adventurer (vanilla) character | No boards, contract lines, icons or picks |

## Part K: the switches

All in Mod Options. After each, the game should play on normally; switch each back on after.

| Step | Do | You should see |
| --- | --- | --- |
| K1 | "Starting a game" off, back to the main menu | The Life of Adventure button is gone; vanilla Sandbox works |
| K2 | Bands → Camp screen off, press X | The old camp side menu opens |
| K3 | Bands → Camp officers off | Within the hour, officer bonuses leave the tooltips. The Officers tab says they're switched off. Holders kept |
| K4 | Contracts → Contract icons on the map off | Icons go; boards work. Contracts off also hides them |
| K5 | Contracts → Contract party colours off | Spawned parties go back to the game's colours at once |
| K6 | Contracts → Reward picks off, succeed at a contract | Base pay only. Waiting picks stay hidden and return when on |
| K7 | Bands off, `loa.reward_pick loa:contract_small` several times | No band offered; always 3 rewards |
| K8 | Decisions and chains off, load a save | The Decisions and Stories tabs show nothing to take or follow |
| K9 | Intrigue off | The Intrigue button is gone, no favour line, quests give no favours |
| K10 | Artifacts group → Trait bonuses off, `loa.traits` | "Trait bonuses off, 0 modifier(s)". Gold trait options still show. On again: back after a day |
| K11 | Other adventurers → "Most companies at once" 2, wait a few days | No more than 2 new; those above the cap stay until they end |
| K12 | Other adventurers → NPC adventurers off, with a company hired, wait a day | The hired company is let go. No new ones; existing ones stay put. No rival message. On again: they plan and spawn again |
| K13 | Lands and realms → Landing off, `loa.landing` | "Landing off". Realm decisions hidden; fiefs change nothing |

## Part L: a long play

| Step | Do | You should see |
| --- | --- | --- |
| L1 | Play the Part A game normally for a few game weeks: take contracts from boards, use the camp, let events fire | Contracts post now and then near you and offer picks. NPC companies take offers on their own (`took` in the log), finish them and buy bands. No crashes, nothing at error level in the log, no raiders or patrols left after their contract or lifetime |

## Report back

For anything that doesn't match, note the step id (such as D2.10), what you saw, and the LOA.log lines around that time. Once a part passes, its source check counts as confirmed.
