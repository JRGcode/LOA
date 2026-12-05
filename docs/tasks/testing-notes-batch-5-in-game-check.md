# Testing notes batch 5: in-game check

This check is for the human tester. The agent has not run any of it. It covers the requests in [testing-notes-batch-5.md](testing-notes-batch-5.md). Each step gives its request's number.

## Setup

1. The build is already deployed. After any later change, close the game and deploy again with `dotnet build -c Release -p:DeployToGame=true`.
2. Open LOA's log at `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Load a batch 4 save of an adventurer company. It should load with no errors in the log, and the log should say "Camp button added to the map bar".
4. Open the developer console with Alt + ~. Unpause the map between steps so the hourly and daily ticks run.

## The camp button

| Step | # | Do | You should see |
| --- | --- | --- | --- |
| 1 | 1 | Look at the bar at the bottom of the map | A Camp button second from the end, just before the last button (Kingdom in vanilla, or another mod's button if one was added last). The bar keeps its curved end on the last button. Camp has the same frame as the others, with the camp tent icon |
| 2 | 1 | Hover it | A tooltip "Camp (X)" |
| 3 | 1 | Click it | The camp opens, as X opens it. While it is open, the button shows as active. Close the camp |
| 4 | 1 | Enter a town and hover the button in the town menu | For an adventurer company the button works and opens the camp screen. For a landed clan it is greyed out, with "Leave this menu to open the camp." |
| 5 | 1 | `loa.commission_offer`, then look at the button | A red "!" on the button. Hovering it says artifact commission requests are waiting in camp, with the count. Open the Artifacts tab: the request is there |
| 6 | 1 | Let the request lapse or answer it, then look again | The "!" is gone |
| 7 | 1 | Mod Options, Bands, untick "Camp button on the map bar". Enter and leave a town, or save and load | No Camp button. X still opens the camp. Tick it again and the button comes back the same way |
| 8 | 1 | Save, quit to the menu, load the save | One Camp button, not two |

## Contract map icons

| Step | # | Do | You should see |
| --- | --- | --- | --- |
| 9 | 2 | Zoom the map in on nearby towns and run `loa.contract_post` (one day's posting) until a town on screen gets its first offer | Its icon pops up as before |
| 10 | 2 | Take that town's offers from its board until none are left, or wait for them to lapse | The icon plays the pop-up backwards: it lifts a little, then drops away and is gone. No icon is left behind, and the hover tooltip doesn't stick |
| 11 | 2 | Post an offer in a town, and right after it starts leaving post another there | The icon stops leaving and pops back up from where it was |

## Clan leaders' score contracts

| Step | # | Do | You should see |
| --- | --- | --- | --- |
| 12 | 3 | As an adventurer company serving no kingdom, `loa.patron_letter` (or `loa.patron_letter <lord id>` for a lord who owns a town at war) | No pop-up. A yellow line in the message log: "<lord> has posted work for your company on the contract board in <town>: the war with <kingdom>." The console names the offer id |
| 13 | 3 | Look at that town on the map, then open its board | A contract icon over the town. The board lists "Fight <lord>'s war with <kingdom>", saying how war score is earned, what it pays, and that unless you serve a kingdom you are at war with the target until it ends |
| 14 | 3 | Take it from the board | It starts like any contract. You are at war with the target kingdom, and the quest log shows the war score to earn |
| 15 | 3 | Post another with `loa.patron_letter <lord id>`, then join a kingdom as a mercenary (or with `loa.give_fief`) | The offer is gone from the board and its icon leaves |
| 16 | 3 | With `loa.prestige 300`, play 30 or more days at war-time without the console | Now and then a lord posts score work, with the message line, never as a pop-up. At most one every 30 days |
| 17 | 3 | With an NPC adventurer company near that town (`loa.spawn_adventurer`) | It never takes the score work from the board |

## Combat officers

Before these steps: `loa.prestige 5000` and enough gold, a companion or two in the party, and `loa.officers` to see every post with its id.

| Step | # | Do | You should see |
| --- | --- | --- | --- |
| 18 | 4 | Open the camp's Officers tab | The open posts first. Under them a divider "Unavailable posts (N)" with a "+", folded shut |
| 19 | 4 | Click the divider | The closed posts unfold and the "+" turns to "-". A post closed by the purpose says "Only a company with the ... purpose has this post."; one waiting for a building says what opens it. Click again: they fold away |
| 20 | 4 | Choose the Mercenary purpose (`loa.reset_purpose_cooldown` first if needed) | Pike master, Shield sergeant and Bodyguard captain move up among the open posts, once their buildings are built. Champion and Master bowman sit under the divider |
| 21 | 4 | `loa.set_upgrade loa:barracks_tents 4`, then put a companion in Sword master and Bodyguard captain | Both posts show their holder and their bonuses in the tooltip. `loa.bonuses` lists the one-handed skill, one-handed swing damage and hero health bonuses, each with the post's name |
| 22 | 4 | Open the character screen and hover the health of the player and of a companion | The health is higher, and the tooltip names Bodyguard captain |
| 23 | 4 | Fight a battle (not a simulated one) with a one-handed hero | Nothing odd in the log. The hero swings and hits as usual or better; Bodyguard captain's extra health shows on the hero's health bar |
| 24 | 4 | Build the shield-wall yard, put someone in Shield sergeant, fight with infantry | Infantry start the battle with more than their usual health |
| 25 | 4 | As an Explorer, build the horse lines, fill Master of horse, fight with cavalry | Your cavalry ride a little faster than the enemy's of the same horse, and start with more health |
| 26 | 4 | Change the purpose to one a filled post doesn't fit | The post moves under the divider and keeps its holder. Its bonus is gone from `loa.bonuses`. Change back: the bonus returns |
| 27 | 4 | Save, quit, load | Every post keeps its holder, and the bonuses are the same |
| 28 | 4 | Check the log after the battles | "Patched SandboxAgentStatCalculateModel.GetEffectiveSkill" at start-up, and no errors from the agent models |

## Mod Options

| Step | # | Do | You should see |
| --- | --- | --- | --- |
| 29 | - | From the main menu, open Mod Options | LOA's page is listed and titled "Life of Adventure", with no `{=...}` in it |
| 30 | - | Open the Contracts group | Contracts, Contract icons on the map, Contract party colours and Days away before new work. No "Reward picks" switch |
