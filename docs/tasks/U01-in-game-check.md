# U01 in-game check: the camp screen

This check is for the human tester. The agent has not run any of it.

What has passed so far:

- the build, with 0 warnings;
- the XML validation;
- 635 unit tests, including the prefab binding tests, the camp slot and scene tests, the band growth tests, the PNG colour tests, and the attachment and officer tests.

## Setup

1. Deploy with `dotnet build -c Release -p:DeployToGame=true`. Check that `Modules/LOA/LoaArt/camp/`, `ui/`, `purpose/`, `attachment/` and `officer/` now hold PNG files.
2. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Start a sandbox campaign as an adventurer.
4. Add gold with `campaign.add_gold_to_hero 20000`, and a band or two with `loa.give_band <id>`. Alt + ~ opens the console.
5. For the officer steps, have two or more companions in your party. Hire them in a tavern, or use `campaign.add_companion` if your game has it.

## Steps

| Step | Do | You should see |
| --- | --- | --- |
| 1 | On the map, press X | The camp screen opens over the map, not the side menu. Time stops |
| 2 | Look at the scene | A drawn backdrop, with the Command tent and its name plate in the middle. Around it: one free slot (a "+") and some locked slots (padlocks) |
| 2a0 | Look at the window and the camp panel (changed after the third test) | The window has the game's usual panel and stone frame, not the plain popup fill. Behind the scene and the detail panel there is no torn or stretched picture, only a dark shade inside the gold trim. The building names have no black box behind them: the name and level float beside the label icon, in light outlined text that reads over the art |
| 2a | Look at the backdrop and the panel around it (changed after the second test) | The backdrop is brown, as in its PNG, not blue. The scene and the detail panel sit on one panel with the map bar's fill (as behind health and gold), inside a gold trim like other game windows. The log has a line "Camp art ... is a 24-bit PNG; loaded it as 32-bit RGBA" for the backdrop. Report it if the fill looks smeared |
| 2b | Compare the buildings | Each building shows its own picture. Clicking a building or a slot doesn't change the other pictures (fixed: before, every picture turned into the last one loaded) |
| 3 | Search the log for "Camp art" | No lines. A "not found" line means a PNG is missing. If the art draws nothing and there is no line, the art provider wasn't found: report it |
| 4 | Hover over the slots count in the header | A tooltip naming the base slot, and the Command tent once it is built |
| 5 | Click the Command tent (fixed: before, it took no clicks) | The detail panel opens on the right. The title, then a large picture at the top left with "Not built" and the tier diamonds beside it. Under the picture, the description, then what the tent gives now and at the next level with no big gap. The cost, days and **Build** sit on one row at the bottom. The name isn't repeated |
| 5a | Build the Command tent to level 1 (`loa.finish_build`), then click its diamonds 1, 2 and 3 in turn (new after the fourth test) | Diamond 1 is filled (built). Clicking 2 shows "At level 2" and its bonuses; clicking 3 shows "At level 3 (after level 2)"; clicking 1 shows only what it gives now, under "Now". The clicked diamond has a gold underline. The cost and **Build** stay for level 2 throughout. Clicking another building shows its next level again |
| 5b | Look at the picture in the detail panel (changed after the third test) | The picture sits inside its frame on a dark backing and doesn't spill past the frame |
| 6 | Press Build | Gold goes down. The tent's art changes to its being-built picture, and its plate shows the days left. The panel shows the progress and **Stop building** |
| 7 | While the tent is being built, click another building and hover over its greyed-out Build button | A hint says why it can't be built |
| 8 | Click a locked slot | The panel says which tent level opens it |
| 9 | Run `loa.finish_build`, then click the free slot | The panel lists the buildings that can go there, with their art and cost. Pick one and press Build |
| 10 | Run `loa.finish_build` | The slot shows the building's finished art, labelled "Level 1" |
| 11 | Raise the tent to level 2 (Build, then `loa.finish_build`) | One locked slot becomes free. The level line reads "Level 1 of 3", then "Level 2 of 3" |
| 11b | Raise the tent to level 3 | 4 slots in all, and no more locked slots. With six buildings, two can't be built |
| 12 | Fill every slot, then look at a building option for a new building | Its hint says there is no free building slot. Upgrading a building that already has a slot still works |
| 13 | Click the Bands tab (changed after the third test) | The header reads "Your bands 2/3" and nothing more; hovering over it shows the capacity's sources and the company factor. Under it, on the left, the food icon and your provisions (hover: days left and what uses them); on the right, **Refill all** and its price. Recruits are on the right of the tab |
| 13a | Look at a band row | Band names have no "#1". From the left: up and down arrows, the portrait with "1/2" at its top right, the name and "10 of 10 men", a box of bonuses (or "No bonuses yet"), then **Disband** with **Refill** and its price under it, and a small provisions refill beside it when provisions are on and the band is short. No "Full size" line and no **Grow by** button |
| 13b | Refill a short band | Gold goes down and the band fills. A full band's button reads "Full" and is greyed out |
| 13c | Hover over the up arrow, then the portrait | The arrow's hint says what growing does, the unit cap, its base of 2 and any sources, and the fee. The portrait's hint reads, for example, "Full size 10 of 20 (unit cap 2 × 10)" |
| 13d | Press the up arrow, then refill the band | Gold goes down by the fee. The portrait reads "2/2", the band "10 of 20 men", and the refill fills the 10 new places. The up arrow is now greyed out, and its hint says what raises the cap |
| 13e | Hover over the down arrow, then press it | The hint says the band shrinks by 10 men to 10, the men above that leave, and the fee isn't paid back. After pressing, the portrait reads "1/2", the band "10 of 10 men", and a message says 10 men left the company. Gold doesn't change. The down arrow is greyed out at 1/2 |
| 13f | Build Barracks tents level 1 (`loa.finish_build`), then reopen the Bands tab | The portraits read "1/4", and the up arrow works again. The bonus box lists "+2 Band unit cap" (or the Barracks value) in green, with "From Barracks tents" when you hover over it. `loa.bands` shows the cap and each band's base and max |
| 13g | Get a bonus that hurts (a curse or a purpose with a cost, if one is in play) | It shows in red in each band's bonus box. With more than four bonuses, the box scrolls. Report it if the box doesn't scroll |
| 13h | Press **Rename** beside the title, type "  The Iron   Hounds ", press Done | The title now reads "The Iron Hounds". Close the screen: your party on the map has that name. Try again with an empty name, or one with { or <: the Done button is greyed out and the box says why |
| 14 | Click the Purpose tab, then choose a purpose that costs gold (changed after the third test: before, the tab was still empty) | The header, the current purpose line, then a list of purposes, one per row, each with its name, what it gives and a **Choose** button; the current one is outlined in gold. Choosing a paid purpose asks first |
| 14a | Look at the Purpose tab again (new after the fourth test) | Each purpose is a card with its own round icon on the left, the name and description beside it, then a **Bonus** column and a **Favours** column under a thin line. **Choose** sits on the right, the current purpose has a gold frame, and nothing overlaps or is cut off |
| 14b | Start a new campaign as an adventurer and wait on the open map | About 3 seconds after the map shows, a popup asks you to choose your company's purpose. **Choose now** opens the camp screen on the Purpose tab |
| 14c | Start again (or load a save with no purpose), and press **Later** | The popup closes and doesn't come back while you play. It comes back after you save and load, until a purpose is chosen. Once one is chosen, it never comes up. The log has "Asked the player to choose a purpose" each time |
| 14d | Run `loa.purpose_prompt` | The popup shows at once, and the console says whether it would have come up by itself |
| 14e | Build Quartermaster's wagons to level 1 (`loa.set_upgrade loa:quartermasters_wagons 1`, or Build and `loa.finish_build`), then click it (changed after the fifth test) | Under its description, a row headed "Attachments: 0 of 1" with one place per level: a gold "+" for the open place, and a small lock for each place a later level opens. Hovering over the "+" says it is empty; hovering over a lock says which level opens it |
| 14f | Click the "+" | A panel slides out to the left, from under the building panel, over the camp picture. It is headed "Build an attachment" with "Quartermaster's wagons: 0 of 1 places used" under it, then one card per attachment: its icon, name, cost and days, a **Build** button on the right, what it gives in green, and any purpose or post it needs or opens. Every card and line sits inside its box. The list scrolls if it is longer than the panel |
| 14g | Press **Build** on **Spare axles**, then `loa.finish_build` | The panel slides away. Gold goes down by 600. While it builds, the place shows its icon with a gold bar along its bottom and the panel shows **Stop building**. Once finished, the header reads "Attachments: 1 of 1", and the party speed tooltip on the map lists "Spare axles". Clicking the icon shows the attachment; clicking it again goes back to the level view |
| 14h | Click a lock, or open the picker again with no free place | The picker opens, and every Build button is greyed out with a hint that the building has no free place. Built ones read "Built" in gold with a gold line round their card. The X at the top right, clicking the "+" again, or choosing another building closes it. Raise the wagons to level 2: a new "+" appears and Reserve stores can be built |
| 14i | Open the picker on the wagons with a purpose other than Mercenaries | The **Sutler's cart** card says it needs the mercenary purpose, and its Build is greyed out with that hint |
| 14j | Click the built **Spare axles** and press **Take down** | It asks first, saying you get 300 denars back, half what it cost. Yes: gold goes up by 300, and the slot frees up |
| 14k | Click the Officers tab (the fourth side tab, new) | Eight posts, each with its icon. Posts whose opener isn't built show what opens them, such as "Opened by Reserve stores (Quartermaster's wagons)." The paymaster opens with Ledger clerks. The header says how many are filled |
| 14l | Build **Reserve stores** (`loa.set_attachment loa:reserve_stores`), reopen the Officers tab and click **Chief forager** | The post opens on the right: its description, its range ("Bonus by aptitude, 0 to 100: …"), what aptitude is made of, and your companions, best first, each with a portrait, aptitude (for example "47, Average"), and the bonus they'd give |
| 14m | Hover over a companion, then press **Appoint** | The hint shows how their aptitude adds up (skill, second skill, traits). After Appoint, the post row shows their name and bonus, and the provisions tooltip on the map lists "Chief forager: <name>" |
| 14n | Appoint the same companion to another open post | They move: the first post is empty again. **Dismiss** empties a post |
| 14o | Dismiss an officer from your party (or let them be captured), then wait an hour | A message says they can no longer serve, and the post is empty |
| 14p | Take down Reserve stores while it has a chief forager | The post closes and is empty |
| 14q | With the mercenary purpose, build **Sutler's cart**, then change purpose (`loa.reset_purpose_cooldown` first) | The cart's icon gets a red wash, and its panel says it stands but gives nothing now. Its bonus is gone from the tooltips. It comes back when you choose Mercenaries again |
| 14r | Run `loa.officers` and `loa.camp_state` | They list the posts, holders, aptitudes and candidates, and the attachments built |
| 14s | Mod Options → Bands → turn **Camp officers** off | Within the hour, officer bonuses leave the tooltips. The Officers tab says officer bonuses are switched off in Mod Options. Holders are kept. Turn it back on and they return |
| 14t | Click a building you have at level 1 (new after the fifth test) | Under the picture, "Level 1 (current)" and only what level 1 gives. The cost and button are for the next level |
| 14u | Click its level 2 diamond, then level 3 | The list changes to "Level 2 (next)" and what level 2 gives, then "Level 3 (after level 2)" and what level 3 gives. Clicking the diamond you're on goes back to the current level. On a building not built yet, it shows "Level 1 (not built yet)" |
| 14u2 | Look under the diamond on show while clicking between levels (new: the art pass) | The underline under the diamond on show is the painted level underline, not a flat gold bar, and it moves to each diamond you click |
| 14v | Look over every tab for boxes and text (fixes after the fifth test) | The building frames, the picture frame, the attachment places, the officer list and post panel, and the purpose cards have square lines that sit on the edge of their box. No text runs past its box or over another box |
| 14w | Open the Purpose tab and hover over Scholars, Legitimists and Brigands (changed after the fifth test) | None of them says its bonuses come with contracts any more. Scholars: "+10% Troop battle XP" and "+15% Party healing". Legitimists: "+10% Prestige gain" and "+20% Pay from missive contracts". Brigands: "+20% Pay from delivery contracts" and "+15% Ransom value" |
| 14x | Choose Legitimists, then take a missive contract (`loa.spawn_contract loa:deliver_missive`, or one from a town notice) | Its pay reads 20% higher than before, and its hover lists "Legitimists". A bounty contract's pay is unchanged |
| 15 | Close with the X at the top right, then open again and close with Esc | The window closes each time, and time goes back to how it was |
| 16 | Enter a town, and in the town menu press X | The screen opens. A red line says another menu is open, and every action button is greyed out with that hint |
| 17 | Mod Options → Life of Adventure → Bands → turn **Camp screen** off, then press X on the map | The old camp side menu opens instead. Turn the switch back on |
| 18 | Save, quit and load | The camp's buildings, their tiers, attachments, officers and the build under way (a tier or an attachment) are as they were. A grown band keeps its full size, and can still grow by its old base size. The company keeps the name you gave it |
| 19 | Load a save from before this change that has bands | Each band loads with its old full size as its base size, and can grow. The camp has no attachments and no officers, and nothing in the log complains |

- [ ] A human has run this check
