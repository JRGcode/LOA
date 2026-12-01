# UI pass and Character Creator in-game check

This check is for the human tester. The agent has not run any of it. The notes are in [ui-pass-character-creator.md](ui-pass-character-creator.md).

## Setup

1. Close the launcher, then deploy with `dotnet build -c Release -p:DeployToGame=true`. This writes `Modules/LOA` and `Modules/CharacterCreator`.
2. In the launcher, tick both Character Creator and Life of Adventure. Character Creator should sort above LOA.
3. LOA's log is `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`. The creator writes to the game's `rgl_log` in the same folder, each line starting `[CharacterCreator]`.

## Part 1: the start screen

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Click "Life of Adventure" on the main menu | Make Your Own is first and selected. Below it, under a "Narrative campaigns" heading with a story icon, is Varek the Exile. There is no Random Adventurer |
| 2 | Look at Make Your Own's details, then Varek's | Short lines, each led by an icon, with numbers in gold. Varek's story and art fit without overlapping |
| 3 | Pick Make Your Own and press Begin | The new game opens straight into character creation. There is no Default/Advanced starting options screen |

## Part 2: the creator, on its own

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Look at the creator | Left: banner, then the name and clan name in boxes, then Culture, Sex, Age and Outfit with arrows, then Start town, then Appearance and Banner, then "Your company". Centre: the hero. Right: culture feats in green and red, then attributes and skills with − and + buttons, then traits. The − and + buttons are gold-edged squares with a bright sign, easy to see; one that can't be pressed is faded |
| 2 | Look at the hero, on a normal and on an ultrawide screen | The hero fills most of the middle's height, with little empty space above the head or below the feet. Nothing is cut off |
| 3 | Look at the option rows and the right column's rows | No plain white boxes. Rows have a dark background. The attribute and skill numbers and buttons line up in straight columns |
| 4 | Step through the cultures with the arrows | The hero and the feats change with each culture |
| 5 | Change sex, age and outfit | The hero changes each time. An older age gives more free focus and attribute points |
| 6 | Click into the name box and type a new name. Do the same for the clan. Then clear the name box | Both names change as you type. With the name cleared, Begin greys out with "Give your hero a name." until you type one again |
| 7 | Press + on a skill's focus, then on an attribute, then on a skill's Levels | The age's free points are used first, and the numbers go up. Levels adds 10 to the skill. − gives them back. + greys out at the game's cap. The right column's summary says "Free: 2 focus points, 1 attribute points and 100 skill levels" at age 20, and a red line while free skill levels are left |
| 7a | Change the age to 50, then back to 20 | At 50 there are 160 free skill levels. Back at 20, levels past the free 100 are paid from the company's points (with LOA) or taken back, newest first (without it) |
| 8 | Press Appearance, change the face, press Done | The hero is in the face editor from the first time it opens, without switching sex first. Back on the creator, with the new face, and no crash. Repeat, change it, press Cancel: the face is as it was |
| 9 | In Appearance, switch the sex and press Done | The creator's Sex row matches |
| 10 | Press Banner, change it, press Done. Then change it again and press Cancel | No crash either time. The banner on the left shows the first change, not the second |
| 11 | Press Choose by Start town | A list of towns opens in a box over the creator, which stays visible, dimmed, behind it (not a white screen). The list has each town with its owner's banner and clan name. Type part of a name in the search box: the list narrows. A search with no match says so |
| 12 | Pick a town, then close the list | The Start town row shows that town and its owner's banner. Escape or Close shuts the list without leaving the creator |
| 13 | Press Escape with the town list closed | The escape menu opens. Close it: nothing is lost |
| 14 | Press Back | You are on the main menu. Start again from step 3 of Part 1 |

## Part 3: LOA's points on the creator

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Look at "Your company" | "10 of 10 points left". A Power level dropdown (Humble: 10 points), a Purpose dropdown, a Bands grid with a "+" tile, then Artifacts. Begin is greyed out, with "Choose your company's purpose." above it |
| 2 | Hover over options and tiles | Each shows its tooltip, with its cost |
| 3 | Pick a purpose from the dropdown, then use its arrows | One purpose at a time, its cost in the label. Begin is now enabled |
| 4 | Press "+" in Bands | A list of bands opens under the grid. Only bands of the hero's culture are offered. Pick one: it becomes a tile with the troop's portrait, and the points left go down |
| 5 | Change culture to another one | Bands of the old culture leave the grid and their points come back. The "+" list now offers the new culture's bands |
| 6 | Click a band tile | It comes off and its points come back |
| 7 | With points left over, press + on a focus, an attribute and a skill's levels | Once the age's free points and free skill levels are used: a focus point costs 1, an attribute point 2, and +10 skill levels 1. The points left go down. + greys out when the points run out |
| 8 | Set Power level to Legendary ("30 points"), spend some on stats, then set Humble again | Points left goes red and below zero. Begin greys out with "Your picks and stats cost more points than you have". Take a pick or a stat off until it is back to zero or more |
| 9 | Look at the right column's bottom | The purpose, the bands, the artifacts and 1000 gold |
| 10 | Choose a start town, then press Begin | The game starts at that town's gate. There are no purpose, bands and artifacts or start town popups |
| 11 | Check the party, the camp screen and the character screen | The picked purpose, bands and artifacts, 1000 gold, the bought focus, attributes and skill levels, and the name, culture, age and face set on the creator. LOA.log says "the creator placed the party, so no town is asked" |
| 12 | Start again, but press Begin with no start town chosen | The game starts at the culture's vanilla starting point, with no town popup |

## Part 4: other starts and fallbacks

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Start Varek the Exile | The creator does not open. Creation goes straight to the banner, clan name and review, as before |
| 2 | Start a vanilla Sandbox game | The creator opens with no "Your company" panel. Begin starts a normal game with no LOA questions |
| 3 | In the launcher, untick Character Creator and start Make Your Own | Vanilla's whole creation runs, then the purpose and the bands and artifacts popups, as before. LOA.log says Character Creator is not loaded |
| 4 | Start story mode with the creator ticked | Vanilla's story-mode creation runs, not the creator |

## Part 5: the rest of the pass

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Open any event, such as `loa.fire_event loa:varek_intro` | Tight spacing; effects shown as short coloured lines with icons |
| 2 | Hover over an event option, or a camp decision on the Stories tab, that has no effect | Its tooltip, or "What it does", says "Nothing happens." |
| 3 | Reach Varek's letter ("The Price of Tyal") | The letter's text is readable against its background |
| 4 | Run `loa.bonuses`, and look at the camp's officer and upgrade tooltips | No bonus to troop battle XP. The master-at-arms lowers battle deaths instead |
