# C07: contracts and Prestige (task notes)

## Goal

Adventurers can take paid work. Every town has a contract board, where its notables post jobs. Taking one spawns its parties through the PartySpawner and adds a quest log entry. Beating them pays gold, Prestige and the giver's favour. Prestige is a new spendable currency, saved and shown in the camp menu. This task builds the contract framework and its first contract type, Clear the road.

## Decisions (user, this task)

- **Scope:** the framework plus one contract, Clear the road. More contract types come in later tasks.
- **Payout:** Prestige is added now. Contracts pay gold, Prestige and relation with the giver.
- **Givers:** the town's notables.

## Game code checked (refs/1.5.7)

- **The quest log:** `QuestBase.cs`:
  - the constructor (id, giver, due time, reward);
  - `StartQuest`, `AddLog`, `AddDiscreteLog`, `UpdateCurrentProgress`;
  - `CompleteQuestWithSuccess`, `CompleteQuestWithFail`, `CompleteQuestWithCancel`;
  - `IsOngoing`, `IsSpecialQuest`, `OnTimedOut`, `OnCanceled`, `SetDialogs`, `InitializeQuestOnGameLoad`.
- **Quest saving:** `QuestManager` cancels a non-special quest it can't reload in `OnGameLoaded`. So `LoaContractQuest` is a saved class (id 4), and LOA's own state decides which contracts are real.
- **The pattern followed:** `Issues/GangLeaderNeedsWeaponsIssueQuestBehavior.cs`, a quest with a notable giver, a log and a timeout.
- **Settlements and heroes:**
  - `Settlement.cs` (`Find`, `IsTown`, `Notables`, `BoundVillages`, `IsRaided`, `IsUnderRaid`, `GatePosition`);
  - `Village.cs` (`VillageState`), `Town.AllTowns`;
  - `Hero.cs` (`Find`, `IsAlive`, `GetRelationWithPlayer`), `Clan.PlayerClan.Renown`.
- **Actions:** `ChangeRelationAction.ApplyPlayerRelation` and `GiveGoldAction.ApplyBetweenCharacters`.
- **Events and menus:**
  - `CampaignEvents.OnSessionLaunchedEvent`, `OnAfterSessionLaunchedEvent` and `DailyTickEvent`;
  - the `town` menu in `PlayerTownVisitCampaignBehavior` (where the board option goes);
  - `MBInformationManager.ShowMultiSelectionInquiry`.

## How it works

- **Board:**
  - Each town posts up to 3 offers (`OffersPerBoard`) and reposts them every 7 days (`BoardDays`), or when the player first opens it.
  - Each offer has a living notable as giver, a template picked by weight and a target, which is one of the town's bound villages that isn't raided or under raid.
  - Each offer takes the highest tier the player's renown opens.
  - Contracts whose `purposes` include the company's purpose are 3 times as likely.
- **Board tooltip:** shows the pay (after `contract_gold` and `prestige_gain` bonuses), the relation lost on failing it, the days and the danger.
  - Danger compares the men the contract will spawn with the player's men: under 0.75 is Low, under 1.25 Moderate, under 2 High, else Deadly.
- **Taking a contract:**
  - The player can hold at most 3 contracts (`MaxActive`).
  - Gold and Prestige are fixed when it is taken.
  - Its parties spawn near the target village, owned by `contract:<id>`. Each one's lifetime is the contract's days plus 2.
  - A quest log entry opens with the giver, the due date and a progress bar.
- **Ending a contract:**

  | Outcome | When | Result |
  | --- | --- | --- |
  | Success | Every party is beaten | Gold, Prestige and relation are paid |
  | Failure | The time runs out, a party's lifetime expires, or the player abandons it in camp | Fail relation |
  | Cancelled, no penalty | The giver dies, a party vanishes for another reason, or the switches go off | None |

  Any parties still on the map are released when the contract ends.
- **After a load:** `Reconcile` matches LOA's state with the quest log.
  - A contract with no quest gets one again.
  - A quest with no contract is cancelled.
  - A contract whose parties are all gone is ended.
- **Prestige:** `PrestigeStore` gains through `prestige_gain`, and spends only if there is enough. It has the condition `prestige_at_least` and the effect `add_prestige`. Its behaviour is always on, so Prestige is never lost.

## Files

- **Content:**
  - `src/LOA.Content/ModuleData/LOA/contracts/contracts.xml`: `loa:clear_the_road`, 3 tiers.
  - `spawns.xml`: adds `loa:road_raiders`.
  - Schemas: `schemas/Contracts.xsd` is new; `shared/Scripting.xsd` adds the two Prestige scripts.
- **Loading:** `Services/Content/ContractTemplate.cs` and `ContractDefinitions.cs`. `ContentSet` gains `Contracts`, and `ContentLoader` reads `<Contracts>`.
- **Logic** (`Systems/Contracts`): has no game code and is unit tested.
  - `IContractWorld`, `IContractJournal`;
  - `ContractState`, which is saved as lines and raises `Ended`;
  - `ContractService`, which handles the board, quote, accept, daily tick, spawn ends, the end of a contract, cancelling everything, reconcile and abandoning.
- **Prestige** (`Systems/Prestige`): `PrestigeStore`, `PrestigeScripts`, `PrestigeBehavior`.
- **Game side:**
  - `Adapters/CampaignContracts.cs`;
  - `Systems/Contracts/LoaContractQuest.cs`, `ContractJournal.cs`, `ContractsBehavior.cs`, `ContractBoardMenu.cs`, `ContractTexts.cs`;
  - the camp menu header and an "Abandon a contract" option in `Systems/Bands/CampMenu.cs`.
- **Settings:** `ContractsEnabled`, in a new MCM group, Contracts. Contracts also need **Spawned quest parties** on.
- **Bonuses:** the stat keys `contract_gold` and `prestige_gain` (both percent).
- **Tests:**
  - `tests/LOA.Tests/ContractTests.cs` covers loading and bad content, the board, weights and tiers, quotes and danger, accepting and its rollback, the limit, every outcome, abandoning, cancelling everything, reconcile, the save round trip and Prestige.
  - `SpawnTests` now checks every shipped contract's spawn and text.

## Save data

- **New save id:** 4, `LoaContractQuest`, with fields 1 to 3. It is recorded in `State/SaveIds.md`.
- **New behaviour keys:** `loa_contracts` (a `List<string>`) and `loa_prestige`.
- **Old saves:** C06 saves load with no contracts and 0 Prestige. A damaged line is skipped and logged.

## Console commands

| Command | What it does |
| --- | --- |
| `loa.contracts` | Lists the switches, Prestige, active contracts, offers and templates |
| `loa.spawn_contract <id> [tier]` | Starts a contract now, in the player's town or the nearest one |
| `loa.contract_end <id> success\|fail\|cancel` | Ends a contract now |
| `loa.contract_board` | Posts a fresh board in the town the player is in |
| `loa.prestige [amount]` | Shows Prestige, or adds it (a minus amount spends it) |

## Where the code differs from the design

- **Payout** is gold, Prestige and relation, not reward picks. Reward picks need the reward tables, artifacts and Paths, which come later.
- **Givers** are the town's notables only. Lords and faction givers come with the contracts that need them.
- **Adventurers only:** the board shows only for an adventurer clan.
- **One contract type**, `clear_the_road`. The `type` attribute is there for the next ones.
- **Prestige can't be spent** in game yet. Only the console and the `add_prestige` effect change it. Spending comes with the systems that sell things for it.
- **Danger** is a ratio of men, not the game's party strength, the same as the spawner's party size.
- **Setting tags** on contracts are read but not acted on yet.

## Not done (later tasks)

- More contract types (escort, hunt, deliver, hold a point) and faction givers.
- Reward picks in place of fixed payouts.
- Spending Prestige.
- NPC adventurers taking contracts from the same boards.
- Balancing the pay and the party sizes.
- The Gauntlet UI for the board, which comes with the adventurer menu, in roadmap order.
