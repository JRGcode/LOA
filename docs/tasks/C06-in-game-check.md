# C06 in-game check: the PartySpawner

For the human tester. The agent has not run any of this. The build passes, and so do the unit tests. They cover loading the spawn content and rejecting bad entries, the party size and troop roll, saving and loading the records, every behaviour's orders, expiry, release by owner, parties in battle, the destroyed and arrived events, and the after-load cleanup. The XML validates.

## Setup

1. Deploy: `dotnet build -c Release -p:DeployToGame=true`
2. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Start a new sandbox campaign (any start). Keep a C05 save to hand for step 15.
4. Have a party of about 20 men, so the party sizes below make sense.

The six test templates:

| Id | Behaviour | Clan | Men (for a 20-man party, tier 1) | Lifetime |
| --- | --- | --- | --- | --- |
| `loa:roaming_looters` | patrol | looters | about 12 | 5 days |
| `loa:road_ambushers` | ambush, tracked | forest bandits | about 16 | 4 days |
| `loa:smugglers_band` | travel, tracked | desert bandits | about 10 | 6 days |
| `loa:fleeing_thieves` | flee, tracked | looters | 6 | 3 days |
| `loa:hill_camp` | hold, tracked | mountain bandits | 20 | 7 days |
| `loa:bounty_riders` | hunt | steppe bandits | about 14 | 3 days |

## Checks

Open the developer console (Alt + ~) for the `loa.` commands. Unpause the map between steps so the hourly tick runs.

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Read the log after the campaign starts | `Loaded 0 spawned part(ies); 0 record(s) had lost their party, 0 orphan(s) removed` |
| 2 | `loa.spawn_party` | Usage, and the six spawns with their behaviours |
| 3 | `loa.spawn_party loa:roaming_looters` | "Spawned loa_spawn_roaming_looters…: N men, patrol, leaves in 5 day(s)." A party named **Roaming looters** appears a short way from you and wanders around that spot. Other parties ignore it |
| 4 | `loa.spawned` | The party, owner `console`, patrol, days left and position |
| 5 | `loa.spawn_party loa:road_ambushers`, then ride up to it | A tracked **Road ambushers** party waits. When you get close it charges you and keeps chasing |
| 6 | `loa.spawn_party loa:fleeing_thieves`, then ride towards it | **Thieves on the run** waits, then runs straight away from you as you near |
| 7 | `loa.spawn_party loa:smugglers_band` | **Smugglers** head for the nearest town. Follow them: when they reach the gate they vanish, and the log says `left the map: Arrived` |
| 8 | `loa.spawn_party loa:hill_camp` | **Hill camp** stands still for its whole life |
| 9 | `loa.spawn_party loa:bounty_riders` | **Bounty riders** chase you from the start |
| 10 | `loa.spawn_party loa:roaming_looters 3` | About 50% more men than at tier 1 |
| 11 | `loa.spawn_party loa:hill_camp 1 hunt` | The hill camp chases you instead of standing still |
| 12 | Beat one spawned party in battle | It is gone after the battle; the log says `left the map: Defeated`, and `loa.spawned` no longer lists it |
| 13 | Spawn the looters and wait 5 days | The party vanishes; the log says `left the map: Expired`. If its time runs out while it is fighting, it leaves when the fight ends |
| 14 | Spawn two parties, save, quit and load | `loa.spawned` lists the same parties with the same owners and days left, and they carry on with their behaviour. The log line from step 1 shows 2 parties and 0 orphans |
| 15 | Load a C05 save | It loads with no errors and `loa.spawned` shows 0 parties |
| 16 | `loa.despawn <one party id>`, then `loa.despawn all` | The party, then all of them, leave the map. A party in a battle leaves when the battle ends |
| 17 | Spawn a party, then Mod Options → Life of Adventure → Quest parties → switch off **Spawned quest parties** and wait an hour | Every spawned party leaves the map. `loa.spawn_party` says the spawner is switched off. Save and load with it off: still no parties. Switch it back on: spawning works again |
| 18 | Spawn a few parties and play normally for a while | No crashes, nothing in the log at error level, and no LOA party stays on the map past its lifetime |

## Re-check after the fixes

| Step | Do | You should see |
| --- | --- | --- |
| 19 | Stand right next to a village or town, then `loa.spawn_party loa:hill_camp` a few times | Each hill camp stands clear of the settlement, where you can ride up to it. If the console prints "found no spawn point clear of settlements", note where you were |
| 20 | As an adventurer, fight until a band's troops have enough experience to upgrade, then open the party screen | Their upgrade buttons are greyed out. Hovering one says "Troop upgrades are currently disabled." The experience bar still fills |
| 21 | Fill your bands beyond vanilla's party size (e.g. `loa.give_band` a few times), open the party screen and hover the party size | No flashing red count. The tooltip has a line "Adventurer: your bands set the company's size". Over a few days there is no over-limit morale penalty and nobody deserts |
| 22 | Switch Bands off in Mod Options and open the party screen | Upgrades work as vanilla, and the party size limit is vanilla's again |
