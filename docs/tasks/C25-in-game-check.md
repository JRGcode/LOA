# C25 in-game check: NPC adventurers

This check is for the human tester. The agent has not run any of it. The notes are in [C25-npc-adventurers.md](C25-npc-adventurers.md).

## Setup

1. Close the launcher, then deploy with `dotnet build -c Release -p:DeployToGame=true`.
2. Open LOA's log at `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`. NPC adventurer lines start with `[NpcAdventurers]`.
3. Start a new sandbox campaign as an adventurer, with some men and at least 3,000 denars (`loa.effect add_gold value=3000`).
4. Open the developer console with Alt + ~.

## Companies appear

| Step | Do | You should see |
| --- | --- | --- |
| 1 | `loa.adventurers` | "NPC adventurers on: 0 of at most 15." (or 1 if a day has already passed) |
| 2 | Wait 3 days on the map, then `loa.adventurers` | One new company a day. Each line: id (`loa_npc_1`...), "&lt;Leader&gt;'s Company led by &lt;Leader&gt;", `loa:fortune_hunter` or `loa:wanderer`, men, gold, and what it is doing (idle, riding to a town, on a contract) |
| 3 | Look for them on the map (the encyclopedia's clan list also has them) | They start at towns of their own culture across the map, not all next to you. Each is a small party of its culture's basic troops (12 to 22 men for a fortune hunter, 6 to 12 for a wanderer), led by a hero with a clan banner |
| 4 | `loa.spawn_adventurer random empire` | "Spawned loa_npc_N: ..." with an imperial leader. The party appears at the town nearest you |
| 5 | Watch that company for a few days, or `loa.adventurer_plan loa_npc_N` | It rides to a town with a board offer it can handle, or (a wanderer) to a nearby town. It doesn't wander off like a lord or join a war |

## A rival takes the contract you saw

| Step | Do | You should see |
| --- | --- | --- |
| 6 | Enter a town with a contract board offer (`loa.contract_board` in a town forces one) and open the board. Don't take the offer | The board as usual |
| 7 | `loa.adventurer_take loa_npc_N` (the company from step 4), then close the console | "loa_npc_N took &lt;offer&gt;". On the map, a red message: "&lt;Company&gt; took the &lt;contract&gt; contract in &lt;town&gt; before you could." The offer is gone from the board |
| 8 | Wait for the event, or check right away | The "Beaten to the Board" event names the leader and the town. All three options are open; each tooltip says what it does. "Raise a cup" gives +3 relation with the leader, "Remember the name" -5 relation and +3 morale for 5 days (check with `loa.bonuses`) |
| 9 | `loa.adventurers` | The company is "on &lt;contract&gt; until day X", rivalry 1 |
| 10 | `loa.adventurer_resolve loa_npc_N` | It saw it through (more gold and Prestige, a done count of 1) or failed it (fewer men). It is idle again |
| 11 | Let a few weeks pass with the game running | In the log, companies take offers on their own (`took`), finish them, and buy bands with their pay (more men in `loa.adventurers`) |

## Meet and hire

| Step | Do | You should see |
| --- | --- | --- |
| 12 | Catch the company from step 7 on the map and talk to its leader | A line "Whose company is this, and what brings you to these roads?". The reply names the company, its goal and its record. `loa.adventurers` now marks it "met" |
| 13 | Look at the hire line | "Ride with me for a while. I'll pay X." X is higher than for a company of the same size with no rivalry (a quarter more per point). Greyed out with a reason if the company is on a contract, you already have one hired, or you can't afford it |
| 14 | Hire it | Gold drops by X. A green message: it rides with you until your next contract is done. The party follows you on the map |
| 15 | Attack a bandit party with it nearby | It joins the battle on your side |
| 16 | Take a contract and finish it (or `loa.contract_end`) | When the contract ends, a message says the company goes its own way, and it leaves |
| 17 | Hire it again with `loa.hire_adventurer loa_npc_N free`, talk to the leader and choose the dismiss line | It leaves. `loa.dismiss_adventurer` does the same |
| 18 | Hire it and let 30 days pass with no contract | It leaves after 30 days |

## Save, load and losses

| Step | Do | You should see |
| --- | --- | --- |
| 19 | With a company hired and another on a contract, save, quit to the menu and load. Check the log | `[NpcAdventurers]` summary line with the same number of companies. `loa.adventurers` matches what it said before. The hired company still follows you |
| 20 | Defeat a company in battle (or capture its leader) | The company is gone from `loa.adventurers` after the next day. A unique named adventurer would show under "Retired" |
| 21 | `loa.remove_adventurer loa_npc_N` | "Removed loa_npc_N." Its party and clan are gone from the map |

## The switch

| Step | Do | You should see |
| --- | --- | --- |
| 22 | In Mod Options, "Other adventurers" group, set "Most companies at once" to 2 and wait a few days | No more than 2 companies; existing ones above the cap stay until they end |
| 23 | Turn NPC adventurers off, with a company hired. Wait a day | The hired company is let go. No new companies spawn. Existing ones stay where they are. The rival message never shows. The game plays on normally |
| 24 | Turn it back on | Companies plan and spawn again |

Report anything that differs, with the step number and the log lines around it.
