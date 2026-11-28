# C12 + C13 + C14 in-game check: artifacts, paths, and their camp screen tabs

This check is for the human tester. The agent has not run any of it. It covers C12, C13 and C14 together.

> **Passed, then changed.** The tester cleared this check. After it, Paths were removed (skip the C13 section and the Paths parts of C14), fame is paid only while an artifact is equipped (step 17), and reward picks no longer offer perk points (step 19). See [testing-fixes-in-game-check.md](testing-fixes-in-game-check.md).

What has passed so far:
- The build, with 0 warnings.
- The XML validation.
- 721 unit tests. The 79 new ones cover:
  - artifact and path loading and their bad cases;
  - generated names, rolls by rarity, slots and swaps;
  - wear, breaking, repairs and fame;
  - path XP, levels, perks in order, traits and the focus;
  - activities, the new reward kinds and the scripts;
  - saving and loading both systems.
- The prefab checks, covering the two new tabs.

The U01 check still applies to the rest of the camp screen.

## Setup

1. Deploy with `dotnet build -c Release -p:DeployToGame=true`, with the launcher closed.
2. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Start a new sandbox campaign as an adventurer with a party of about 20 men. Note your culture.
4. Open the developer console with Alt + ~ for the `loa.` commands. Unpause the map between steps so the hourly and daily ticks run.
5. Press X on the map to open the camp screen. The two new tabs are at the bottom of the side tabs.

## C12: artifacts

| Step | Do | You should see |
| --- | --- | --- |
| 1 | `loa.artifacts` | "Owned: 0", all nine slots "-", and a list of the 33 artifact templates, six of them marked unique |
| 2 | `loa.give_artifact loa:oak_standard`, then unpause for an hour | A message that you found **The Oak Standard**. `loa.artifacts` lists it as famed, in storage, at 100 durability |
| 3 | `loa.give_artifact loa:oak_standard` again | Refused: you already own it |
| 4 | `loa.give_artifact loa:helm_common` twice | Two helms named from your culture's words, such as "The Sturgian Bear-Helm". Each has one bonus, and the two may differ |
| 5 | `loa.give_artifact loa:helm_illustrious` | An illustrious helm with four different bonuses, each rolled three times as big as a common one's |
| 6 | Open the camp screen's **Artifacts** tab | The **Carried** and **In camp** slots are empty. **Every artifact you own** lists four artifacts, each name coloured by rarity: grey-white for common, gold for illustrious, violet for famed |
| 7 | Choose the Oak Standard and press **Equip** | It moves to the **Banner** slot under **In camp**. The detail panel says it is equipped and lists its bonuses under **While equipped** |
| 8 | Open the party screen and hover over morale | The tooltip has a line from **The Oak Standard** |
| 9 | Equip one common helm, then the other | The second takes the **Helmet** slot and the first goes back to storage. The Equip button's hint names the helm it replaces |
| 10 | Press **Store** on the equipped helm | The helmet slot is empty and its bonus is gone from the tooltip |
| 11 | Equip a helm, then wait 4 days | The equipped helm and the standard lose 1 durability (0.25 a day). Stored artifacts don't change |
| 12 | Fight and win a battle | Each equipped artifact loses 2 more |
| 13 | `loa.artifact_wear 200` | A message that each equipped artifact broke. Their bonuses leave the tooltips. The detail panel says it is broken, and its story has a "broken" line |
| 14 | On the map, choose a broken artifact | **Repair** is greyed out, and its hint says it needs a town |
| 15 | Enter a town, open the screen and repair the common helm | It costs 250 gold for a full repair (famed: 1,500). Your gold drops by that much, durability is back to 100, the bonus returns and the story has a "repaired" line |
| 16 | With too little gold, try to repair the Oak Standard | The button is greyed out and the hint says you need more gold |
| 17 | Note your Prestige (`loa.prestige`), then wait 2 days | It went up by 1 from the Oak Standard's fame (0.5 a day), even while broken or stored. The Artifacts tab says how much Prestige your famed artifacts bring |
| 18 | `loa.spawn_party loa:hill_camp`, then beat it | Half the time, you find a common trophy rack on the next hour. The log has a "dropped" or "dropped no artifact" line |
| 19 | `loa.reward_pick loa:contract_large`, a few times | Some picks offer an artifact (a famed one or one of the uniques) or perk points. Choosing an artifact gives it. A unique you own is never offered again |
| 20 | Switch **Artifacts** off in Mod Options | Every artifact bonus leaves the tooltips, no fame is paid, and the Artifacts tab says it is switched off |
| 21 | Switch it back on | The bonuses return. The artifacts were kept |
| 22 | With something equipped and something damaged, save, quit to the menu and load | The same artifacts, names, bonuses, durability, slots and stories |

## C13: paths

| Step | Do | You should see |
| --- | --- | --- |
| 23 | `loa.paths` | Six paths at level 0, no focus and no points |
| 24 | Open the **Paths** tab | Six paths on the left, each with level 0 and an empty XP bar. The header says you have no focus |
| 25 | Choose Martial and press **Make it your focus** | Martial shows a **Focus** tag. The header says Martial learns half again as fast |
| 26 | Choose Wanderer | **Make it your focus** is greyed out. The hint says you can change it again in 84 days |
| 27 | `loa.add_path_xp loa:martial 400` | Martial gets 600 XP (raised by the focus), so messages say it reached levels 1 and 2. The Paths tab shows "2 to spend" |
| 28 | In Martial's **Vanguard** tree, try the second perk | Greyed out: the first perk must come first |
| 29 | Learn **First into the breach**, then **Shield wall** | Both show **Learned**. Martial has 0 to spend. The morale tooltip has a **First into the breach** line |
| 30 | Learn any perk on another path | Greyed out: no points |
| 31 | `loa.perk_point 3`, then learn Vanguard's last three perks | The free points are spent. When the fifth perk is learned, a message says you gained **Iron vanguard**, and its line shows in the morale tooltip |
| 32 | Win a battle | Martial gets 90 (60, raised by the focus) and Intrigue 15. `loa.paths` shows it |
| 33 | Enter a town you haven't visited this game | Wanderer gets 30, Diplomacy 15, Intrigue 20. Entering it again gives nothing |
| 34 | Ride across the map for a while | Wanderer and Stewardship grow as you travel |
| 35 | Wait a day | Each path grows by 2 XP per point of its attribute (Martial from Vigor, and so on) |
| 36 | Hire a band in the camp menu | Martial and Stewardship grow |
| 37 | Finish a supply run contract with success | Stewardship gets 40 XP from the contract, plus 70 to Diplomacy and 40 to Intrigue from any finished contract |
| 38 | `loa.path_focus loa:wanderer force` | The focus moves to Wanderer despite the cooldown |
| 39 | Switch **Paths** off in Mod Options | Perk, trait and focus lines leave the tooltips. Battles give no path XP. The Paths tab says it is switched off |
| 40 | Switch it back on | Everything returns as it was |
| 41 | Save, quit to the menu and load | Same levels, XP, points, perks, focus and cooldown |

## C14: the tabs

| Step | Do | You should see |
| --- | --- | --- |
| 42 | Look at the side tabs | Artifacts (a chalice) and Paths (a road and a star) below Officers, each with a hint |
| 43 | Hover over each button on both tabs | Each one has a hint that says what it does, or why it is greyed out |
| 44 | Open the screen in a town | The camp tabs' buttons are greyed out, but Equip, Store, Repair, Learn and the focus work |
| 45 | Give yourself many artifacts (`loa.give_artifact` a dozen times) | The owned list scrolls, and long names fit |
| 46 | Look at a path whose trees have long perk names | Three trees fit side by side, and six perks fit in a tree |

## Report back

For anything that doesn't match, note the step, what you saw, and the lines in LOA.log around that time.
