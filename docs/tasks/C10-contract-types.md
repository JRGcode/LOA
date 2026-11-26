# C10: escort, bounty hunt and missive contracts (task notes)

## Goal

The board can offer the three contract types the design lists beside the C07 fights and the C08 deliveries:

- **Escort the caravan.** Ride with a caravan from the giver's town to a nearby town. Ambushers may strike on the way.
- **Bounty hunt.** Track a named outlaw band from scout reports and beat it.
- **Deliver a missive.** Carry a letter to a lord, past rivals who try to stop you, and hand it over in conversation.

## Design

"Quests and story" → Contracts (node `1e56e36b-2bfb`), its contract table. User decision: "The 3 contract types".

## Game code checked (refs/1.5.7)

- **Dialogue:** `CampaignGameStarter.AddPlayerLine` and `AddDialogLine` (id, input token, output token, text, condition, consequence, priority). Vanilla's quest lines hang off `hero_main_options` and return to `lord_pretalk`, as in `HeadmanNeedsToDeliverAHerdIssueBehavior`. The talked-to hero is `Hero.OneToOneConversationHero`. Text variables come from `MBTextManager.SetTextVariable`.
- **Heroes:** `Hero.AllAliveHeroes`, `IsLord`, `IsClanLeader`, `IsPrisoner`, `IsActive`, `IsChild`, `Clan.IsNoble`, `Clan.IsMinorFaction` and `GetCampaignPosition()`, which returns `CampaignVec2.Invalid` when unknown.
- **The map:** `SettlementHelper.FindNearestSettlementToPoint(in CampaignVec2, Func<Settlement,bool>)` and `MobileParty.Position`.
- **Quests:** `QuestBase.AddLog`, `AddDiscreteLog` and `AddTrackedObject(ITrackableCampaignObject)`. `Hero` implements `ITrackableCampaignObject`.
- **The caravan:** C08's `CampaignParties.CreateFactionParty` (`CustomPartyComponent.CreateCustomPartyWithTroopRoster`) with the travel behaviour C06 already drives.

## Plan

There are no new save fields. `ActiveContract` already holds all this needs:

- **Ambush parties:** a side party is one whose spawn template is the contract's ambush spawn, not its main spawn.
- **Scout reports:** their timing comes from the start day.
- **The missive's lord:** stored as the contract's target id.

**Generic contract options. Any type can use them.**

- `<Ambush spawn="..." chance="0.25"/>`. Each day, if the contract has no live ambush party, roll the chance. On a hit, spawn one near the player with the spawn's own behaviour and lifetime. Ambush parties never count towards success, and their fate never ends the contract.
- `reportDays="2"`. The quest log says where the subject was last seen: at the start, then every N days. The subject is the first main party, or the lord for a missive.

**New types**

- **`escort`:**
  - The target is a nearby town: one of the 4 nearest that aren't hostile to the player.
  - The main spawn is a faction caravan. It spawns at the giver's town and travels to the target.
  - It succeeds if the caravan arrives while the player is within 8 of the target town. It fails if the caravan arrives without the player, is destroyed, or the time runs out.
  - Its tiers take no parties or amount. It is never offered in a town hostile to the player.
- **`missive`:**
  - The target is a lord: a living, free, adult clan leader of a noble clan, not the player and not hostile. It is picked from the 5 nearest to the town.
  - There is no main spawn. Interceptors come through `<Ambush>`.
  - It succeeds from dialogue: the player line "I carry a letter for you from {GIVER}." appears for that lord. It is cancelled if the lord dies.
- **Bounty hunt** needs no new type. It is `beat_parties`, `target="town"`, `parties="1"`, `reportDays`, and a new untracked spawn `loa:outlaw_band`.

**Interfaces**

- `IContractWorld` gets `PlayerPosition`, `PartyPosition`, `HeroPosition`, `NearestSettlement`, `HostileToPlayer` and `MissiveRecipients`.
- `IContractJournal` gets `Sighted`.

**Content and texts**

- Content: `loa:escort_caravan`, `loa:bounty_hunt` and `loa:deliver_missive` in `contracts.xml`. `loa:escort_caravan`, `loa:caravan_raiders`, `loa:outlaw_band` and `loa:missive_interceptors` in `spawns.xml`. The XSD adds the types, `reportDays` and `<Ambush>`.
- Texts: a task line, an offer line, a camp line and a progress label per type. A scout report line. The missive dialogue.

**Tests**

- Loading the new attributes and child, and the bad cases.
- Escort: success with the player, failure without, failure when destroyed.
- Ambush rolls, and that ambushers don't count.
- Scout report timing.
- Missive targets and the hand-over.
- Reconcile ignoring ambushers.

## Differences from the design

- **The missive's dialogue choice.** The design says "a dialogue choice decides the outcome". C10 has a single hand-over line. Branching outcomes (bribes, a rival's counter-offer) need the event and decision system from a later phase. A comment is left on the design doc.

- **No relation bonus on the missive.** The design's missive pays relation with the lord. LOA has no `change_relation` effect yet, so `loa:deliver_missive` pays gold and Prestige only (the giver's relation still comes from the tier).

## As built

- Shipped ambush chances: `loa:escort_caravan` 0.3, `loa:deliver_missive` 0.2.
- `loa:bounty_hunt` tier 1 needs 50 renown, so it can be reached early in a test.
- None of the three sets `<Post>`, so each uses the default 2% daily chance.
- Tests: `tests/LOA.Tests/ContractTypeTests.cs` (new), plus updates in `ContractTests.cs` and `SpawnTests.cs`. 464 tests pass.
- The design doc comment is posted on "Deliver a missive" (Quests and story tab).
- The in-game check is combined with C11 in `docs/tasks/C10-C11-in-game-check.md`.

## Save ids

None new. Old saves load as before. The new types only exist in new offers.

## Fixes after the first in-game run

The tester couldn't find the bounty party near Zeonica, and asked for contract parties to stand out on the map.

- **Faction parties weren't seen dying.** Spawned faction parties (the escort caravan) get a game id, not the `loa_spawn_` prefix, so `SpawnBehavior` ignored their destruction and settlement entry. The hourly check then ended them as Missing and the contract was cancelled instead of failed. The handlers now ask the spawn registry, and log who destroyed the party.
- **Scout reports give a direction.** When the quarry is 3 or more map units from the nearest settlement, the report reads "last seen north-west of Zeonica". Closer, it still says "near". On the map +Y is north and +X is east (checked against SandBox `settlements.xml`). Code: `Systems/Contracts/MapDirection.cs`.
- **`loa.spawned`** now also prints each party's nearest town and its distance from you.
- **The log** has a line for every spawned party, with its position (`SpawnRegistry.Added`).
- **Nameplate colours.** Parties in the spawn registry get their own nameplate colour: gold when friendly, violet when hostile. It is a Harmony postfix on `PartyNameplateVM.RefreshBinding` (`Integration/Patches/SpawnedPartyNameplatePatch.cs`), because the colour is worked out from diplomacy inside the view model and no model or event sets it. The switch is **Contract party colours** in the MCM Contracts group (default on). The colour choice is in `Services/Spawning/SpawnedPartyColours.cs`, with unit tests.
- 533 tests pass, the build has 0 warnings, and the XML is valid.
