# C07 in-game check: contracts and Prestige

This check is for the human tester. The agent has not run any of it.

What has passed so far:
- The build.
- The unit tests. They cover:
  - loading contract content and rejecting bad entries;
  - the board, its weights and tiers, the quotes and danger;
  - accepting a contract, and rolling it back when its parties can't spawn;
  - the 3-contract limit;
  - success, timeout, party expiry, a vanished party, a dead giver and abandoning;
  - cancelling everything;
  - matching LOA's state with the quest log after a load;
  - saving and loading;
  - Prestige.
- The XML validation.

> **Changed by C08:** boards are now rare and need-driven. A town holds at most 1 offer, many towns hold none, and offers lapse after 10 days. Steps 3, 4, 13 and 17 assume a full board, so use `loa.contract_board` in a town to post an offer there. `docs/tasks/C08-C09-in-game-check.md` covers the new posting.

## Setup

1. Deploy with `dotnet build -c Release -p:DeployToGame=true`.
2. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Start a new sandbox campaign as an adventurer. Keep a C06 save to hand for step 16.
4. Have a party of about 20 men, so the sizes below make sense.

Clear the road spawns `loa:road_raiders`, which are looters that patrol around one of the town's villages. For a 20-man party:

| Tier | Renown | Pay | Parties | Men each | Danger |
| --- | --- | --- | --- | --- | --- |
| 1 | 0 | 600 gold, 50 Prestige, +5 relation | 2 | about 10 | Moderate |
| 2 | 150 | 1400 gold, 120 Prestige, +8 relation | 2-3 | about 12 | Moderate to High |
| 3 | 350 | 2600 gold, 250 Prestige, +12 relation | 3 | about 15 | High |

## Checks

Open the developer console with Alt + ~ for the `loa.` commands. Unpause the map between steps so the daily tick runs.

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Read the log after the campaign starts | `Loaded 0 contract(s) and 0 offer(s); 0 cancelled, 0 quest(s) reopened, 0 orphan quest(s) closed` |
| 2 | Open the camp menu (X) | The header has **Prestige: 0** and **Contracts held: 0 of 3** |
| 3 | Enter a town | The town menu has **Contract board (N posted)**, with N from 1 to 3. Its tooltip describes the board |
| 4 | Open the board and hover each notice | Each line reads "Giver: Clear the road (tier 1, Moderate)". The tooltip shows the pay, the relation lost on failing it, 12 days, and about 20 raiders against your 20 men |
| 5 | Take one | A green message: "You take the contract… You have 12 days." You return to the town menu, and the board count drops by one |
| 6 | Open the quest log | A **Clear the road** quest, given by that notable, with a due date 12 days out, the description, and "Parties beaten 0/2" |
| 7 | Leave town and look around the village named in the quest | 2 tracked **Road raiders** parties of about 10 men each, patrolling near it. Other parties ignore them |
| 8 | Open the camp menu | It has the contract line, with "0 of 2 beaten" and the days left |
| 9 | Beat one raider party | "Raiders beaten: 1 of 2." The quest log progress is 1/2 |
| 10 | Beat the other | "Contract done…: the giver pays you 600 denars, and you gain 50 Prestige." You get the gold, relation with the giver goes up 5, and the quest is marked a success. The camp header shows **Prestige: 50** |
| 11 | Take another contract, then use camp → **Abandon a contract** | The list shows the contract, and its tooltip gives the relation cost. Abandoning it gives a red "Contract failed" message and costs relation. The quest log marks it failed, and its raiders leave the map |
| 12 | `loa.spawn_contract loa:clear_the_road`, then wait 12 days without fighting | When time runs out the contract fails with the fail relation. The raiders leave, and the quest is marked failed |
| 13 | Take 3 contracts and go to another town's board | The board option is greyed out, and its tooltip says you already hold 3 |
| 14 | Try each console command: `loa.contracts`; `loa.contract_board` in a town; `loa.contract_end <id> success`, `fail` and `cancel` on three contracts; `loa.prestige 100` and `loa.prestige -30` | `loa.contracts` lists everything. `loa.contract_board` reposts the board. Each `loa.contract_end` ends its contract that way. Prestige goes up 100, then down 30. Spending more than you have is refused |
| 15 | Hold 2 contracts, then save, quit and load | `loa.contracts` and the quest log show the same 2 contracts, with the same days left and progress. Their raiders are still there. Prestige is the same. The log line from step 1 shows 2 contracts, with 0 cancelled, reopened or closed |
| 16 | Load a C06 save | It loads with no errors, 0 contracts and 0 Prestige. The board works |
| 17 | Gain 150 renown (or use a character that has it), then repost a board | Tier 2 offers appear and pay more |
| 18 | Hold a contract, then switch off Mod Options → Life of Adventure → Contracts → **Contracts** and wait a day | The contract is cancelled with no penalty, its raiders leave and the board option is gone. Prestige is kept. Switch it back on, and the board returns |
| 19 | Hold a contract, then switch off **Spawned quest parties** | The same as step 18: the contract is cancelled, and `loa.spawn_contract` says the switch is off |
| 20 | Play a non-adventurer (vanilla) character | There is no board and no contract lines in any menu |
| 21 | Play normally for a while with contracts | No crashes and nothing in the log at error level. No raiders stay on the map after their contract ends |
