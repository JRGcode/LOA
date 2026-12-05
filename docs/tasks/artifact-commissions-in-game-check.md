# Artifact commission in-game check

For tavern wanderers and the one-week request queue, see the [new commission checks](commissions-contract-travel-and-artifact-sales-in-game-check.md#1-tavern-wanderers-and-commission-types). These steps also cover the party traveler, tracker, dilemmas, and return.

## Setup

1. Launch Bannerlord 1.5.7 with Life of Adventure enabled. Load a disposable campaign with at least one adult companion or family member in your party. Equip a horse and harness on both the player and the intended traveler for the crash check. Record the traveler's Scouting and Leadership progress. Start with **Artifacts** and **Artifact commissions** enabled in Mod Options.
2. Open the console with Alt + ~. Use `loa.artifacts` to record your existing artifacts and note your gold. If needed, enable cheats in the console with `config.cheat_mode 1` and use `campaign.add_gold_to_hero 100000` after the affordability check.
3. After queuing a request, close the console and open **Camp → Artifacts**. After using `loa.commission_step`, close the console and unpause for an in-game hour. Keep the map clear of conversations and encounters so dilemma pop-ups can open.

## Offer, tracker, and dilemmas

| Step | Do | You should see |
| --- | --- | --- |
| 1 | With less than 40,000 gold, run `loa.commission_offer loa:commission_blade`. | A named traveler asks to seek a blade across the sea. The offer shows Masterwork as the target, a 30-day estimate, and a skill-based quote. **Fund expedition** is disabled. Declining costs nothing. |
| 2 | Fund the same profile with enough gold. Run `loa.commission_status` and check Party. | The quoted amount is deducted once. Status shows `away True`, and the traveler is gone from the party roster. A second offer request reports that an expedition is already running. |
| 3 | Hover over the right-side round tracker. Let a few campaign days pass, then pause. Repeat at a second UI scale. | The blade icon stays centered in the ring. Gold fill shrinks while time advances and holds when paused. The tooltip opens inward and identifies the traveler, artifact type, and days left. The tracker clears other HUD controls at both scales. |
| 4 | Advance to **A Road Cut Off**. If the save from before the reported crash is available, repeat there while waiting in town. | The window opens with both figures on foot and the original traveler named. The 3,000-gold choice and free choice are available when their requirements are met. Hover over the Scouting option to see the traveler's odds and XP reward. |
| 5 | Save before the dilemma is due. Try the Scouting check. Load that save again to try funding the guides. | A successful check awards the traveler 1,500 Scouting XP and records `2`. A failed check records `-2` and awards no skill XP. Funding instead deducts 3,000 gold once and records `1`. |
| 6 | Use `loa.commission_step` twice more, resolving the dilemma after each use. | **A Broker's Price** offers payment or a Trade check. **The Last Lead** offers only rallying the crew with Leadership or heading home. Passing Leadership awards the traveler 1,500 XP. |

## Save, return, and compare

| Step | Do | You should see |
| --- | --- | --- |
| 7 | On a fresh trip, save during travel. Then queue a milestone with `loa.commission_step` while the clock is paused and save before letting time advance. Quit to menu and reload each save. | The same countdown returns and the traveler remains absent. The due dilemma appears when time advances. Funding is charged once. |
| 8 | Before the final milestone, turn **Artifact commissions** off in Mod Options and advance time. Turn it back on and advance another hour. | The badge hides while the feature is off. Elapsed travel time holds, and the same expedition resumes when enabled. |
| 9 | After all three dilemmas, save, run `loa.commission_step`, then advance an hour. | **The Expedition Returns** shows the artifact's art, name, rarity, description, individual bonuses and sale quote. The traveler rejoins the roster. The item awaits your decision. |
| 10 | Choose **Keep the artifact**, equip it, and check `loa.bonuses`. Save and reload, then compare the item's rarity and stats with the preview. | The previewed artifact appears once with the same stats. Applicable bonuses list the blade by name. |
| 11 | Load the save from step 9 and complete the trip again while on the open map. Note the quoted price and choose **Sell**. | The buyer pays exactly the quoted gold once. The item stays out of the collection and the tracker disappears. |
| 12 | Start `loa.commission_offer loa:commission_standard` after the blade expedition ends. | The offer targets a Famed standard with a different price. The HUD uses a banner symbol in the same frame and ring. |
| 13 | Open the Artifacts tab on a save that owns **The Imperial Dawn-Blade**. | Its description mentions the gold sunburst, the legionary who first crossed the walls at dawn, and the filed-off city's name. |

If anything differs, record the step, the traveler, the quoted price, `loa.commission_status`, and any relevant entries in `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
