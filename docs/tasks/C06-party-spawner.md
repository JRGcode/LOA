# C06: the PartySpawner (task notes)

## Goal

LOA can put its own parties on the campaign map: content describes a party in XML (troops, size, behaviour, lifetime), and the PartySpawner makes it, drives it every hour and takes it off the map when it runs out of time, is beaten, arrives or its owner lets it go. Contracts (C07 on), events and schemes will all spawn their parties through it. The first task of the Contracts phase.

## Decisions (user, this task)

- **Scope:** the PartySpawner first. Spawn templates in XML, the spawner and its adapter, the patrol, ambush, travel and flee behaviours, lifetime and owner cleanup, and `loa.spawn_party`. Contracts start in C07.
- **Allegiance:** every spawned party belongs to a vanilla bandit clan (looters, forest, mountain, desert, steppe or sea raiders).
- **Bandit removal** (taking vanilla's own bandit parties off the map for adventurers) is its own task, after this one.

## Game code checked (refs/1.5.7)

- **The pattern followed:** `Issues/CaravanAmbushIssueBehavior.cs`. It creates its party with `BanditPartyComponent.CreateBanditParty` at the nearest hideout's clan, clears and refills the roster, then calls `SetPartyUsedByQuest(true)`, `IgnoreByOtherPartiesTill`, `Ai.SetDoNotMakeNewDecisions(true)` and `InitializePartyTrade(QuestHelper.CalculateInitialGoldForBanditQuestParty(...))`. It removes the party with `DestroyPartyAction.Apply(null, party)`.
- **Parties:** `MobileParty.CreateParty` (makes the id unique), `UpdateLocator`, `Position` (`CampaignVec2`), `MapEvent`, `SiegeEvent`, `Aggressiveness`, `SetMovePatrolAroundPoint`, `SetMoveModeHold`, `SetMoveEngageParty`, `SetMoveGoToPoint`, `SetMoveGoToSettlement` (all with `NavigationType`), `MobilePartyAi.SetInitiative`.
- **Map:** `IMapScene.GetAccessiblePointNearPosition`, `SettlementHelper.FindNearestSettlementToPoint` and `FindNearestHideoutToMobileParty`, `Settlement.Find`, `GatePosition`.
- **Content:** `Clan.BanditFactions`, `PartyTemplateObject.Stacks` (`Character`, `MinValue`, `MaxValue`), `CharacterObject.Find`.
- **Tracking:** `VisualTrackerManager.RegisterObject` and `RemoveTrackedObject`.
- **Events:** `CampaignEvents.HourlyTickEvent`, `MobilePartyDestroyed`, `SettlementEntered`, `OnSessionLaunchedEvent`.
- **Game ids used in content**, read from the game's XML: the clans `looters`, `forest_bandits`, `mountain_bandits`, `desert_bandits`, `steppe_bandits`; their `<clan>_template` party templates; the troop `looter`.

## Files

- **Content:** `src/LOA.Content/ModuleData/LOA/spawns/spawns.xml`, six templates, one per behaviour. Schema `schemas/Spawns.xsd`.
- **Loading:** `Services/Content/SpawnTemplate.cs` and `SpawnDefinitions.cs`; `ContentSet` gains `Spawns`; `ContentLoader` reads `<Spawns>`.
- **Logic** (`Services/Spawning`), no game code, unit tested:
  - `IPartyWorld`: the map as the spawner sees it, with `MapPoint` and `PartyOrder`.
  - `SpawnMath`: party size from the player's party, strength and tier; the weighted troop roll; points around the player and away from a threat.
  - `SpawnRegistry`: who owns each spawned party, its behaviour and when it expires; saved as one line per party; raises `Ended` with a reason.
  - `PartySpawner`: spawn, the hourly tick that drives each behaviour, release by owner or party, the destroyed and arrived events, and the after-load check.
- **Game side:** `Adapters/CampaignParties.cs` (the `IPartyWorld` over the game), `Systems/Spawning/SpawnBehavior.cs` (save, session start, hourly tick, the switch, the two events).
- **Console:** `Integration/Console/LoaSpawnCommands.cs`: `loa.spawn_party <id> [tier] [behaviour]`, `loa.spawned`, `loa.despawn <party id|all>`.
- **Settings:** `SpawnerEnabled`, in a new MCM group, Quest parties.
- **Tests:** `tests/LOA.Tests/SpawnTests.cs`: loading and bad content, the sums, the save round trip and damaged saves, every behaviour, expiry, release, battles, the events, the after-load check and the shipped content.

## Behaviours

| Behaviour | What the party does |
| --- | --- |
| `patrol` | Patrols around where it was spawned |
| `ambush` | Waits. When the player comes within `radius`, it springs and chases the player until it leaves |
| `travel` | Heads for a town (the nearest, or the one the owner names) and leaves the map when it gets there |
| `flee` | Waits. When the player comes within `radius`, it runs straight away from them |
| `hold` | Stays where it was spawned |
| `hunt` | Chases the player from the start |

A party in a battle or siege is left alone until it ends. Every spawned party ignores and is ignored by other parties for its lifetime, so only the player meets it.

## Save data

- No new save ids.
- New behaviour key, recorded in `State/SaveIds.md`: `loa_spawn_records`, a `List<string>`.
- Old saves load with no spawned parties. A damaged line is skipped and logged. After a load, records whose party is gone are dropped, and any `loa_spawn_` party no record owns is removed.

## Where the code differs from the design

- **Strength** scales the number of men from the player's party size (strength × the player's men, +25% per tier above 1, then clamped to `min` and `max`), not the game's own strength rating. It is simple to read and balance; it can change later.
- **Allegiance** is bandit only. Faction and neutral parties come with the contracts that need them.
- **Leader, encounter scene, loot table and the `escort` behaviour** are not here. They come with the contracts that use them (escort needs a party that follows another, which the caravan contracts will add).
- **`hold` and `hunt`** are added, alongside the design's patrol, ambush, travel and flee. Hold is a camp or a band at rest; hunt is a party sent after the player.
- **Lifetime** counts from the spawn. A party whose time runs out during a battle leaves once the battle ends.
- **Travel parties leave the map** when they reach their town rather than entering it, so they don't join the town's garrison or trade.
- **Clan, template and troop ids** are checked when a party spawns, not when content loads, because the game's objects don't exist yet at load. A bad id fails the spawn with a reason, or is a warning when the rest of the troops are fine.

## Fixes after the first in-game check

The first test run passed, and turned up three problems:

- **Static parties could spawn inside a settlement** and so couldn't be reached. The spawner now looks for a point at least `SettlementClearance` (3 map units) from the centre of every settlement, hideouts included. It tries 12 times, turning to a new angle and looking half a unit further out each time. If none is clear, it uses the clearest and warns. `IPartyWorld` gains `DistanceToNearestSettlement` (`Settlement.All`, `Settlement.Position`).
- **Troops could still upgrade** from experience, outside the bands system. While bands shape the player's party, the party screen's troop upgrades are switched off (`Integration/PartyScreenGuard.cs`, vanilla's `IsTroopUpgradesDisabled` mode). Troops still earn experience.
- **Vanilla's party size limit** flashed red in the party screen when bands carried more men than it allowed. It also triggers vanilla's over-limit morale penalty and desertion. `LoaPartySizeLimitModel` raises the limit to the men in the party, with a tooltip line, while bands shape the party.

These two are part of Bands and follow its switch: with Bands off, upgrades and the size limit are vanilla. Details are in `src/LOA.Core/Integration/README.md`. Game code checked (refs/1.5.7):

- `PartyCharacterVM.InitializeUpgrades`, `PartyScreenLogic` (`IsTroopUpgradesDisabled`, `RightOwnerParty`, `ValidateCommand`).
- `PartyScreenHelper`, `PartyState`, `GameStateManager.OnPushState`, `IGameStateManagerListener`, `Campaign.OnInitialize` (the order of `OnGameStart` and `CreateGameManager`).
- `PartyUpgraderCampaignBehavior.UpgradeReadyTroops`, which skips the main party.
- `PartySizeLimitModel`, `PartyBase.PartySizeLimit`.
- `DefaultPartyMoraleModel` and `DefaultPartyDesertionModel`, which punish going over the limit.

## Not done (later tasks)

- Contracts (C07 on), which will be the main owners of spawned parties.
- Removing vanilla bandit parties for adventurers (its own task).
- Faction and neutral allegiances, leaders (heroes), escort, custom encounter scenes and loot tables.
- Balancing the six test templates.
