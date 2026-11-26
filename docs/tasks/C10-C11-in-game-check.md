# C10 + C11 in-game check: escort, bounty hunt and missive contracts, and reward picks

This check is for the human tester. The agent has not run any of it. It covers C10 and C11 together.

What has passed so far:
- The build, with 0 warnings.
- The XML validation.
- 533 unit tests. They cover:
  - escort success and failure, ambush rolls, scout reports, missive targets and the hand-over;
  - reward tables and their bad cases;
  - draws of three different rewards by weight;
  - each reward kind being given;
  - waiting picks being saved and loaded;
  - a contract success offering its pick;
  - scout report directions and the spawned-party colours.

The C07 and C08 + C09 checks still apply to boards, beating parties, deliveries and map icons.

## Setup

1. Deploy with `dotnet build -c Release -p:DeployToGame=true`. A plain `dotnet build` no longer touches the game folder.
2. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Start a new sandbox campaign as an adventurer with a party of about 20 men. Keep a C08/C09 save that holds a contract for step 25.
4. Open the developer console with Alt + ~ for the `loa.` commands. Unpause the map between steps so the daily and hourly ticks run.
5. `loa.spawn_contract <id> [tier]` starts a contract in your town, or the nearest one. `loa.contract_end <id> success` ends one at once.

## C10 checks: the three new contract types

| Step | Do | You should see |
| --- | --- | --- |
| 1 | In a town, `loa.spawn_contract loa:escort_caravan` | A caravan of the town's faction appears at the town and sets off. The quest log names the target town, one of the nearby towns that isn't hostile to you |
| 2 | Ride with the caravan until it reaches the target | When it arrives while you are close (within about 8), the contract succeeds and pays out |
| 3 | Start another escort and ride away from the caravan | When the caravan arrives without you, the contract fails with the fail relation |
| 4 | Start another escort and watch for ambushers | Some days, a **Caravan raiders** party appears near you and hunts you (30% a day while none is alive). Beating them doesn't end the contract. If the caravan is destroyed, the contract fails |
| 5 | Check the board in a town hostile to you | No escort is offered there |
| 6 | Gain 50 renown (or start with it), then `loa.spawn_contract loa:bounty_hunt` | One **Wanted outlaws** party spawns near the town. It is not marked on the map, but its name shows in **violet**. The log has a "spawned at" line for it. The quest log says where it was last seen |
| 7 | Wait 2 days, then read the quest log. Run `loa.spawned` | A new scout report gives the band's nearest place, and a direction when it is away from it ("last seen north-west of Zeonica"). Check the direction is right on the map. One comes every 2 days. `loa.spawned` shows its position, nearest town and distance from you |
| 8 | Find and beat the outlaws | The contract succeeds |
| 9 | `loa.spawn_contract loa:deliver_missive` | The quest names a lord: a clan leader of a noble clan near the town, not hostile to you. The lord is tracked on the map, and the log says where they were last seen |
| 10 | Wait a few days | Some days a **Hired riders** party appears near you and hunts you (20% a day while none is alive). Beating it doesn't end the contract. A scout report on the lord comes every 3 days |
| 11 | Find the lord and talk to them | A line reads "I carry a missive for you from GIVER." The lord answers, and the contract ends the contract with success. Other lords don't show the line |
| 12 | Start a missive, then have the lord die or be taken prisoner (or wait for it) | If the lord dies, the contract is cancelled cleanly. Write down what happens if they are taken prisoner |
| 13 | Let any of the three time out | It fails cleanly, and its spawned parties leave the map within a few days |

## C11 checks: reward picks

| Step | Do | You should see |
| --- | --- | --- |
| 14 | Succeed at any contract (`loa.contract_end <id> success` works) | The base gold and Prestige are paid as before. Within an in-game hour on the map, a **Choose a reward** popup opens. It names the contract and shows 3 different rewards. It can't be closed without taking one |
| 15 | Hover over each reward | Each has a hint: the gold or Prestige amount, a band's size and troop, a bonus's stat, size and days, a skill's level now and after, or the points to spend |
| 16 | Choose a reward and press **Take it** | A green message says what you took. Check that it arrived: gold in the purse, Prestige in `loa.prestige`, a band in the camp's band list, skill levels or unspent points on the character screen |
| 17 | Take a timed bonus such as party speed | The party speed tooltip shows the bonus under the contract's name. `loa.bonuses` lists it with its end day. It is gone after that many days |
| 18 | `loa.rewards` | Lists the 3 reward tables and any waiting picks |
| 19 | `loa.reward_pick loa:contract_large`, then close the console | The popup opens with tier 3 rewards: gold 2,000 to 3,000, Prestige 200 to 300, veteran bands, longer bonuses |
| 20 | Run `loa.reward_pick` twice, then close the console | One popup at a time. After choosing, the second opens within an hour |
| 21 | Open a pick and start a battle or conversation before it shows, or save with a pick waiting and load | It never opens during a battle or conversation. A waiting pick survives save and load and shows after the load. `loa.reward_show` reopens a lost popup. `loa.reward_discard <id>` drops one |
| 22 | Mod Options → Life of Adventure → Contracts → switch off **Reward picks**, then succeed at a contract | Only the base pay. No popup, and waiting picks stay hidden. Switch it back on and they show again |
| 23 | Switch off **Bands**, then `loa.reward_pick loa:contract_small` several times | No band is ever offered. Every pick still has 3 rewards |

## Both

| Step | Do | You should see |
| --- | --- | --- |
| 24 | Play normally for a game week or two, taking the new contracts from boards | They post now and then (about 2% a day each). Success offers a pick each time. No crashes, and nothing at error level in the log |
| 25 | Load a C08/C09 save that holds a contract | It loads with no errors. The held contract still works, and its success now offers a pick |
| 26 | Play a non-adventurer (vanilla) character | No boards, no contract lines, no picks |

## Fixes after the first run

| Step | Do | You should see |
| --- | --- | --- |
| 27 | `loa.spawn_contract loa:escort_caravan` | The caravan's name shows in **gold**. Ordinary caravans keep their usual colour |
| 28 | Let raiders or bandits destroy the escorted caravan (or attack it yourself) | The contract **fails** (not cancelled). The log reads "... was destroyed by ...", not "left the map: Missing" |
| 29 | `loa.spawn_party` any hostile template | Its name shows in violet, while other bandits stay red |
| 30 | Mod Options → Life of Adventure → Contracts → switch off **Contract party colours** | Spawned parties go back to the game's colours at once. Switch it on and they change back |

- [ ] A human has run this check
