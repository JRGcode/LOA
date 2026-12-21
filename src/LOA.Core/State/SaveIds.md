# Save ids

LOA's save id base is **4731100** (`LoaSaveDefiner.BaseId`). Every saved class, struct, enum and container gets the base plus a number from this table.

Rules:

- Never change or reuse a number, even after its type is deleted. Mark deleted types as retired instead.
- Never change the base id. Old saves would stop loading.
- Add the row in the same change that adds the type.

| Number | Type | System | Added in | Status |
| --- | --- | --- | --- | --- |
| 1 | `SavedModifier` (fields 1 to 7) | Modifiers | F04 | live |
| 2 | `SavedBand` (fields 1 to 9; field 7, the base size, added in U01; fields 8 and 9, the band's lifetime battles and its battles since its last promotion, added with band bond. Older saves load with 0) | Bands | C01 | live |
| 3 | `SavedMarketOffer` (fields 1 to 5) | Bands (market) | C02 | retired in C03, still registered so C02 saves load |
| 4 | `LoaContractQuest` (a `QuestBase`; its own fields 1 `_contractId`, 2 `_title`, 3 `_progressLog`) | Contracts | C07 | live |

Containers need no number, but list them here so nobody removes one an old save still uses.

| Container | System | Added in | Status |
| --- | --- | --- | --- |
| `List<SavedModifier>` | Modifiers | F04 | live |
| `List<SavedBand>` | Bands | C01 | live |
| `List<SavedMarketOffer>` | Bands (market) | C02 | retired in C03, still registered so C02 saves load |

## Behaviour data keys

Campaign behaviours also save base-game types (strings, bools, `List<string>`) under string keys through `SyncData`. These need no save ids, but the keys follow the same rule: never rename or reuse one.

| Key | Type | Behaviour | Added in | Status |
| --- | --- | --- | --- | --- |
| `loa_adventurer_clans` | `List<string>` (clan string ids) | `AdventurerBehavior` | F03 | live |
| `loa_adventurer_initialized` | `bool` | `AdventurerBehavior` | F03 | live |
| `loa_modifiers` | `List<SavedModifier>` | `ModifierBehavior` | F04 | live |
| `loa_bands` | `List<SavedBand>` | `BandsBehavior` | C01 | live |
| `loa_market_offers` | `List<SavedMarketOffer>` (current week only) | `BandsBehavior` | C02 | retired in C03: no longer synced, never reuse |
| `loa_unlocked_bands` | `List<string>` (band template ids) | `BandsBehavior` | C03 | live |
| `loa_bands_founder` | `int` (0 unrecorded, 1 male, 2 female) | `BandsBehavior` | Band recruitment expansion | live. Old saves record their current captain on first load. |
| `loa_provisions` | `float` (stockpile; missing in old saves, so 0) | `ProvisionsBehavior` | C04 | live |
| `loa_provisions_converted` | `bool` (food already pooled into provisions; cleared when provisions end and the stockpile goes back to grain) | `ProvisionsBehavior` | C04 | live |
| `loa_provisions_town_sold` | `Dictionary<string, float>` (provisions bought from each town not yet restocked, by settlement id; missing in old saves, so every market is full) | `ProvisionsBehavior` | provisions rework | live |
| `loa_camp_upgrades` | `List<string>` (`upgrade id=tier`) | `CampBehavior` | C05 | live |
| `loa_camp_build` | `string` (upgrade id being built, empty for none) | `CampBehavior` | C05 | live |
| `loa_camp_build_tier` | `int` | `CampBehavior` | C05 | live |
| `loa_camp_build_days_left` | `int` | `CampBehavior` | C05 | live |
| `loa_camp_build_paid` | `int` (gold refunded on cancel) | `CampBehavior` | C05 | live |
| `loa_camp_purpose` | `string` (purpose id, empty for none) | `CampBehavior` | C05 | live |
| `loa_camp_purpose_day` | `double` (campaign day of the last choice, -1 for none) | `CampBehavior` | C05 | live |
| `loa_camp_attachments` | `List<string>` (attachment ids built; missing in old saves, so none) | `CampBehavior` | U01 | live |
| `loa_camp_build_attachment` | `string` (attachment id being built, empty when the build is a tier or there is none; missing in old saves, so empty) | `CampBehavior` | U01 | live |
| `loa_camp_officers` | `List<string>` (`post id=hero string id`; missing in old saves, so none) | `CampBehavior` | U01 | live |
| `loa_camp_layout` | `int` (camp layout version: 1 since the notes batch after C25, when the command tent starts at level 1; missing in old saves, so 0, and the saved tent levels move up one on load) | `CampBehavior` | Notes batch after C25 | live |
| `loa_camp_landed_day` | `double` (campaign day the company was landed while its camp's bonuses fade, -1 while an adventurer; missing in old saves, so -1 and a clan landed then gets no fading bonuses) | `CampBehavior` | Batch 7 | live |
| `loa_camp_name_given` | `string` (the themed company name LOA last gave when a purpose was chosen, empty for none; missing in old saves, so a custom name there counts as the player's) | `CampBehavior` | Testing fixes | live |
| `loa_contracts` | `List<string>` (`N|next id`, `B|town|day` per board, `O|...` per offer, `A|...|party ids` per active contract, and from C25 `S|offer id` per board offer the player has seen, which older builds skip, and `V|town|day` per town the player has entered, the day of the last visit, which older builds also skip, and from the notes batch after C25 `E|contract id|value` per active contract that keeps an extra value (the escorted person's hero id, or `war` when the contract declared the player's war), which older builds skip, and from testing notes batch 2 `L|day`, the day a clan leader last wrote with a score contract, which older builds skip (missing, so no letter yet), and from testing notes batch 3 `H|day`, the day the player last called on their name for harder work, which older builds skip (missing, so no cooldown), and from testing notes batch 4 `D|count`, how many contracts the player has finished with a success, which older builds skip (missing, so 0); see `ContractState.Save`) | `ContractsBehavior` | C07 | live |
| `loa_prestige` | `float` (the player's Prestige; missing in old saves, so 0) | `PrestigeBehavior` | C07 | live |
| `loa_reward_picks` | `List<string>` (`N|next id`, then one `P|id|source id|table id|options|source name` line per waiting pick; see `RewardState.Save`. Reward kinds are saved by name, so `artifact` (C12) and `perk_point` (C13) were added without a migration. `perk_point` went with Paths: a waiting pick's perk point option no longer parses and is dropped on load) | `RewardsBehavior` | C11 | live |
| `loa_spawn_records` | `List<string>` (one `party|template|owner|behaviour|spawned|expires|x|y|target|radius|sprung|releasing|targetParty` line per spawned party. Older records without the trailing party target load with no explicit target) | `SpawnBehavior` | C06 | live |
| `loa_artifacts` | `List<string>` (`N|next id`, then one `A|id|template|rarity|type|slot|fixed name|adjective|word|noun|durability|equipped|day gained|bonuses|history|improvements|name quality|trinket position` line per artifact owned). Older lines default to zero improvements and keep the original name format when name quality is absent. An equipped trinket without a position occupies the first slot. Legacy built-in blade stats and misclassified named pieces are migrated in `ArtifactState.Load`. | `ArtifactsBehavior` | C12 | live |
| `loa_artifact_commissions` | `List<string>` (next offer day, optional expedition row with profile, traveler, type, target, progress, pause state, skill, outcomes, dilemma schedule, `travelerAway` and optional wanderer return town, followed by an optional standard artifact row for a rolled reward awaiting a disposition. Earlier rows without a return town use the clan traveler path.) | `ArtifactsBehavior` | Artifact commissions | live |
| `loa_artifact_commission_requests` | `List<string>` (`profile|hero|tavern town or empty|skill|expiry day` per request; older saves start with an empty list) | `ArtifactsBehavior` | Commission requests | live |
| `loa_artifact_forge` | `List<string>` (`used|artifact instance id` per collected copy and optional `order|artifact instance id|town id|item id|rarity|due day`; missing in older saves) | `ArtifactsBehavior` | Artifact forging | live |
| `loa_paths` | `List<string>` (`N|free points`, `D|distance`, `F|focus|day`, then `P|path|xp|spent`, `K|perk` and `V|settlement` lines; see `PathState.Save`; missing in old saves, so a fresh start) | `PathsBehavior` | C13 | retired: Paths were removed after testing (restore from commit ec3918b). Never reuse the key; an old save's value is ignored |
| `loa_events` | `List<string>` (`L|last random day`, `E|event|day` and `C|category|day` per cooldown, `Q|event|due|owner|heroes|settlements` per queued event; see `EventState.Save`; missing in old saves, so nothing has fired) | `EventsBehavior` | C15 | live |
| `loa_flags` | `List<string>` (`name|expiry day`, -1 for a flag that stays; see `FlagStore.Save`; missing in old saves, so none) | `EventsBehavior` | C15 | live |
| `loa_decisions` | `List<string>` (`decision id|day last taken` per decision taken; see `DecisionState.Save`; missing in old saves, so none taken. From testing notes batch 2 a `once` decision counts as taken while its line is there, so no new field was needed) | `DecisionsBehavior` | C16 | live |
| `loa_companion_search` | `List<string>` (shortlist header `town id|expiry day` followed by up to three vanilla hero ids; older saves start empty) | `DecisionsBehavior` | Companion search | live |
| `loa_leveled_traits` | `List<string>` (`hero id|trait id|xp|qualifying contracts since last award`; absent on existing saves) | `TraitsBehavior` | Leveled traits | live. From creator traits a hero owns a trait once it has a line, even at 0 XP |
| `loa_leveled_traits_owned` | `bool` (true once traits are owned: set on a new game. Missing, so false, in older saves, which grant existing non-mystery tracks once and then save true) | `TraitsBehavior` | Creator traits | live |

Contract progress adds R|count for criminal successes and P|culture|count for successful contracts for lords of each culture to loa_contracts. Missing records start at zero. The permanent loa:embraced_banditry flag uses the existing loa_flags store.

Campaign traits add `P|hero|trait|deed|target` proof records, and `J|hero|days|x|y` expedition progress within `loa_leveled_traits`. Missing records mean no proof or expedition. Saves from before every commander trait applied also hold `C|hero|trait|day` commander selections; loading reads and drops them, and they are no longer written. Contracts add `K|contract|criminal bit|starting strength` within `loa_contracts`. Contracts from older saves fall back to their template and employer for criminal classification. The starting strength required for Organizer credit is recorded on new acceptances.
| `loa_chains` | `List<string>` (`run|chain|stage|started|stage day|done|fired|heroes|settlements|parties` per running chain, `end|chain|day|result` per chain that has ended; see `ChainState.Save`; missing in old saves, so none) | `ChainsBehavior` | C17 | live |
| `loa_start_id` | `string` (the id of the start the game began with, empty for none; missing in old saves, so none) | `StartsBehavior` | C19 | live |
| `loa_intrigue` | `List<string>` (`X|hero|secret|known|used` per hero seeded, and `F|hero|weak or strong|last used day|expiry day` per favour owed. Older minor favours gain a 45-day window on first load, and major favours ignore expiry.) | `IntrigueBehavior` | C21 | live |
| `loa_npc_adventurers` | `List<string>` (`N|next id`, `C|...` per NPC company, `B|company id|band template id` per owned band, `R|adventurer id` per retired unique adventurer, `H|company id` per company at war with the player, `S|company id` per company the player sponsored (batch 7); see `NpcAdventurerState.Save`) | `NpcAdventurerBehavior` | C25 | live. Old companies keep their existing troops and record future band purchases. Old saves have no `H` lines, so their companies load at peace with the player. Old saves have no `S` lines either, so no company loads as sponsored. |
| `loa_named_heir` | `string` (the string id of the hero the player named heir, empty for none; missing in old saves, so none) | `SuccessionBehavior` | Testing notes batch 6 | live |
| `loa_activities` | `List<string>` (`cooldown|activity|day planned` per activity planned, and at most one `run|activity|stage|x|y|grounds|culture|terrain|created|pursuit options|pursuit|risk|phase|phase done|phase counts|drawn|progress|next due|awaited event|outcome|final chance|final roll|results` line, lists split by `;`, each result `+text` (good) or `-text` (bad) with its separators escaped; see `ActivityState.Save`. Missing in old saves, so no cooldowns and no outing; a run line without results, from before the activity window, loads with none) | `ActivitiesBehavior` | Activities: the hunt | live |

The `loa_camp_pet` decision behavior key stores three string entries: species, name, and a missing-dog bit. Old saves have no pet. New `loa_contracts` records `I|contract|first,second,third` and `U|contract|stage` preserve the scholar itinerary and traveller pursuit stage. Old saves default to an empty itinerary and no pursuit.

The `loa_contracts` record `F|contract|objective` stores the named prisoner, village, or pirate party for field contracts. The existing progress count records whether the village clue has been found. Older saves have no field objective.

The `loa_contracts` record `Y|artifact id|giver id` preserves an unacknowledged scholar artifact receipt. The artifact is already owned and the receipt never grants a second copy.
