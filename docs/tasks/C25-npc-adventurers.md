# C25: NPC adventurers

Roadmap phase 10. Design: [Quests and story → NPC adventurers](https://claude.ai/artifact/3ovgWHk3h7XPifHwYzPm6k). Done when a rival company takes a contract the player saw, and the player can later hire it.

The in-game check is in [C25-in-game-check.md](C25-in-game-check.md).

## Game code checked (refs/1.5.7)

- `RebellionsCampaignBehavior.CreateRebelPartyAndClan` and `Clan.CreateSettlementRebelClan`: how the game makes a small clan with no kingdom, its banner, colours, home settlement and leader at run time. `Clan.CreateClan`, `SetLeader` and `SetInitialHomeSettlement` are used the same way; the clan joins no kingdom. `Clan.Tier` and `HomeSettlement` have private setters, so they are not set.
- `HeroCreator.CreateSpecialHero(template, settlement, clan, supporterOf, age)`, using the culture's `RebelliousHeroTemplates` (else `LordTemplates`), then `Hero.ChangeState(Active)` and `SetName`.
- `MobilePartyHelper.SpawnLordParty(hero, settlement)`. `LordPartyComponent` fills the party from the clan's `DefaultPartyTemplate`, so LOA clears the regular troops and adds its own.
- `MobileParty.Ai.SetDoNotMakeNewDecisions`, `SetMoveGoToSettlement`, `SetMoveEscortParty`, `SetMovePatrolAroundSettlement` and `SetMoveModeHold`; `CampaignEventDispatcher.Instance.OnClanCreated`; `Settlement.Culture` (a field).
- `DestroyClanAction.Apply` (also removes the clan's living heroes), `KillCharacterAction.ApplyByRemove`, `DestroyPartyAction.Apply`.
- `GiveGoldAction.ApplyBetweenCharacters` (a null recipient just removes gold), `Clan.AddRenown`.
- `CampaignEvents.SettlementEntered`, `MobilePartyDestroyed`, `HeroKilledEvent`, `DailyTickEvent`, `OnSessionLaunchedEvent`.
- `CampaignGameStarter.AddPlayerLine` / `AddDialogLine` with a clickable condition, as the lord dialogue in `LordConversationsCampaignBehavior` does.

## What was built

- **State** (`NpcAdventurerState`): one record per company (hero, clan, party, goal, plan, gold and Prestige earned, rivalry, contracts done and failed, met), plus retired unique adventurers. Saved by `NpcAdventurerBehavior` under `loa_npc_adventurers` (State/SaveIds.md). No new save type ids.
- **Content** (`Adventurers.xsd`, `adventurers/adventurers.xml`): goals with a behaviour (`contracts` or `wander`) and weight, and named adventurers with their bands. LOA ships two goals: `loa:fortune_hunter` (weight 3) and `loa:wanderer` (weight 1). No named adventurers yet; packs can add them.
- **Planner** (`NpcAdventurerPlanner`, pure C#, unit tested): picks an offer by pay, distance (halving every 40 map units, none past 250) and whether the company is strong enough (1.2× the enemy); buys bands with gold above a 500 reserve at 1.5× the troop price, up to 60 men; wanderers ride between the six nearest towns and sometimes rest. Hire cost: 200 + 25 a man, a quarter more per point of rivalry, to the nearest 50.
- **Service** (`NpcAdventurerService`): one new company a day up to the cap (15 by default), at a random town of its culture; console and effect spawns appear at the town nearest the player. Each company plans on its own day, rides to a board and takes the offer, works it for the contract's days, then rolls success (by strength against the enemy) for the pay and Prestige, or fails and loses 30% of its men.
- **Shared board** (`ContractBoardForNpcs`): companies see and take the same offers as the player. The board now records which offers the player has seen (`S|offer` lines in `loa_contracts`). Taking a seen offer raises the company's rivalry, shows a red message ("X took the Y contract in Z before you could") and queues the event `loa:rival_took_contract`.
- **Meeting and hiring**: a line on the leader's dialogue asks who they are (marks the company met, shows its goal and record). Hire for the cost above: the company follows the player and joins their battles until the player's next contract ends, or for 30 days. One hired company at a time. A dismiss line lets it go.
- **Adapter** (`Adapters/CampaignNpcAdventurers.cs`): every game call. Parties are quest-owned with AI decisions locked, so the game's AI doesn't steer them.
- **Scripts**: conditions `npc_adventurers_enabled`, `is_npc_adventurer`, `has_hired_adventurer`; effects `spawn_npc_adventurer`, `hire_npc_adventurer` (with `free`).
- **Settings**: Mod Options group "Other adventurers": on/off and "Most companies at once" (0 to 40).
- **Console**: `loa.adventurers`, `loa.spawn_adventurer`, `loa.adventurer_plan`, `loa.adventurer_take`, `loa.adventurer_resolve`, `loa.hire_adventurer`, `loa.dismiss_adventurer`, `loa.remove_adventurer`.

## Where the code differs from the design

These are posted as a comment on the design doc's NPC adventurers section.

- Only two goals (fortune hunter, wanderer). Others the design lists wait for content.
- Companies are made new (generated or named in XML), not taken from existing wanderers or lords.
- An NPC company's contract is rolled, not played out on the map. It just holds near the town while it works.
- There is no shared market stock. Companies buy bands with their own gold at 1.5× the troop price.
- The cap is a setting, not scaled to map size.
- Parties use the game's `LordPartyComponent` with AI decisions locked, not a custom party component.
- A hired company follows the player, but only joins battles against its own enemies (bandits, and kingdoms at war with it), not every fight the player picks.
- No encyclopedia page or rumours yet.
- With the switch off, existing companies freeze, a hired one is dismissed, and no new ones spawn.
- Vanilla wages and recruiting can still change a company's gold and men.

## Tests

`NpcAdventurerTests` (planner, service, state, scripts) and additions to `ContractTests` (seen offers, rival takes). 1007 tests pass. XML check: 25 files, 0 errors. `dotnet build -c Release`: 0 warnings.
