# Artifact wear, messenger, and combat tiers

Use the updated module on Bannerlord 1.5.7. Open the camp screen with X and the developer console with Alt + ~. Use a disposable save for the spawned contracts and accelerated wear checks.

The Release build passed with zero warnings, all 1,208 tests passed, and 29 content XML files validated. The deployed DLL, camp prefab, and camp XML match the workspace files. The deploy target emitted one warning from generated MSBuild code. The campaign checks below are pending.

## Artifact service life

The lifespan rebalance passed a clean Release build, 1,220 unit tests and validation of all 31 content XML files. The deployed DLL matches the build. The in-game steps are pending.

1. Use `loa.give_artifact loa:armour_common` and `loa.give_artifact loa:senate_seal`. Equip both. With no active wear modifiers and full durability, the details should show 1 year for the Common armour and 50 years for the Illustrious seal. A full Masterwork lasts 5 years and a full Famed artifact lasts 20 years.
2. Advance one campaign day without fighting. The estimates should each drop by one campaign day. Store the armour and wait another day. Its estimate should stay the same while it is stored.
3. Equip both and run `loa.artifact_wear 10`. Use `loa.artifacts` to check that the Common loses 10 percentage points and the Illustrious loses 1. Repair either with `loa.repair_artifact <artifact id> free` to verify its full-life estimate returns. Wear modifiers and battles still affect the remaining life.
4. Open an existing save. The artifacts should keep their saved durability percentages and use the new estimates. If testing an accelerated campaign, confirm the full-life estimates are still 1 and 50 years on that campaign's shorter calendar.

## Messenger office

1. Open **Officers → Messenger** in a camp with a level 1 Command Tent. **Send message** is disabled while the post is vacant. Appoint an available party member and confirm the button becomes enabled.
2. Open the searchable picker. Search by a notable's name or settlement, select a notable in another town or village, and press **Send message**. The map opens a native conversation with the selected notable and keeps your party at its current position. End the conversation and check that normal map controls return.
3. Try cancelling the picker, then try dismissing the messenger and opening the post again. Cancelling leaves the map playable. Dismissing the officer disables sending. An officer who is away on an expedition likewise cannot send messages while absent.

## Combat contract troop quality

1. Save before spawning a contract. Run `loa.spawn_contract loa:clear_the_road 1` from near a town. Use `loa.contracts` to identify its parties and inspect a roving party's roster. Tier 1 keeps the original looter roster.
2. Reload the clean save and run `loa.spawn_contract loa:clear_the_road 2`. The spawned raiders are mostly trained troops of the posting town's culture. Each party has at most three low-tier recruits or looters, and at most one for every seven troops.
3. Reload and run `loa.spawn_contract loa:clear_the_road 3`. The spawned raiders have no looters and use tier 3 or better troops. For a second example, use `loa.spawn_contract loa:hunt_bandits 2` and inspect the upgraded bandit roster.
4. On an existing save with a combat contract already active, its existing parties retain their original roster. A newly spawned enemy party uses the new tier rules.

## Implementation notes

- Passive wear uses the campaign year and lifespans of 1, 5, 20 and 50 years at full durability. Battle and console wear use the existing 100%, 50%, 25% and 10% multipliers by rarity. The modifier service still applies `artifact_wear` to both. The existing save field stores the same 0–100 percentage with enough precision to survive thousands of daily ticks. Calendar fields were checked in `CampaignTime.cs` and `DefaultCampaignTimeModel.cs` for pinned 1.5.7. The linked design artifact was inaccessible, so the lifespan targets follow the latest brief.
- The Messenger is a content-defined camp officer action. The 1.5.7 APIs checked were `ConversationCharacterData`, `CampaignMapConversation`, and `MultiSelectionInquiryData`. `BettingFraudIssueBehavior.cs` shows the native map conversation with a notable, and `MapScreen.RemoveMapView` closes the camp layer before the inquiry starts.
- Only new combat-contract opponents and contract ambushes request scaled troop quality. Spawns use `CharacterObject.Tier` and `UpgradeTargets`, preferring the template's troops and falling back to the posting settlement's culture. Tier 3+ removes looters before selection. Parties that already exist retain their saved rosters.
