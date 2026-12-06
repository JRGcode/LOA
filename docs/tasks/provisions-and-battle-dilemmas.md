# Provisions and battle dilemmas

Phase 5, Decisions, events and chains. Use the existing trigger and choice rules from the [C15 brief](C15-events.md). The hosted design artifact was inaccessible during this task.

## Plan

- Keep five candidates per trigger by adding four provisions dilemmas, four defeat dilemmas and two victory dilemmas to the existing five.
- Use the existing XML conditions, checks and effects. All new choices have gameplay consequences, and some dilemmas incur a cost on every path.
- Reuse shipped event paintings. No game hooks, saved fields or IDs are added.
- Verify the three pools and the mandatory costs, validate the XML and run the Release build and test suite.

The existing battle hooks were checked against 1.5.7 `CampaignEvents.cs`, `MapEvent.cs` and `PlayerEncounter.cs`. Low provisions use the existing daily threshold crossing at three days of supply.

## Pools

The full dialogue and numerical outcomes for the ten additions are in [provisions_and_battle.xml](../../src/LOA.Content/ModuleData/LOA/events/provisions_and_battle.xml).

| Trigger | Dilemma | Choices |
| --- | --- | --- |
| Low provisions | Spoiled Stores | Stretch the grain at a morale cost or risk a Scouting check for more provisions. |
| Low provisions | The Last Ladle | Choose which people get a full meal, trading morale, recovery and ration use. |
| Low provisions | A Miller's Terms | Buy a larger delivery or carry a smaller one at reduced speed. |
| Low provisions | A Sack of Sweepings | Try a Steward check to recover sound grain or teach careful measuring to stretch existing supplies. |
| Low provisions | The Bread in the Lining | Seize the bread for the common store or allow an exception. Both choices cost morale. |
| Battle lost | A Hard Lesson | Own the defeat, study the tactics, or vent at the company. |
| Battle lost | The Broken Pay Tally | Honor both claims with your own coin or defer payment and lose morale. |
| Battle lost | One Sound Cart | Use the cart for the infirmary or the stores, trading healing against speed. |
| Battle lost | Who Heard the Signal? | Risk dividing the officers to learn more about the defeat or rehearse a simpler signal. |
| Battle lost | The Bootmaker's Reckoning | Pay for repairs, try a Crafting check, or slow the march to give sore feet time to recover. |
| Battle won | Picking the Field | Choose what to do with the fallen captain and his belongings. |
| Battle won | The Field is Ours | Rally the soldiers, remember the fallen, or pay a victory bounty. |
| Battle won | A Litter under Fire | Use Riding, Medicine or Polearm to help an injured teamster. |
| Battle won | A Claim on the Booty | Spend gold to honor both claims or make a ruling that costs morale. |
| Battle won | A Sketch of the Field | Study the fighting positions for Tactics and possible Prestige, or study the baggage routes for Scouting and faster movement. |

## In-game check

1. Run `loa.events`. Confirm that `provisions_low`, `battle_lost` and `battle_won` each list five dilemmas. With Random events enabled, let provisions cross from above three days to three days or fewer. Confirm that a low-provisions dilemma can appear.
2. Win and lose battles on separate test saves with clear cooldowns. After the battle screens close and the player is free, check that the corresponding victory or defeat pool can appear. Random rolls can take more than one battle.
3. Use `loa.fire_event loa:broken_pay_tally` on a test save with fewer than 220 denars. Payment should be unavailable. Deferring remains available and applies −5 party morale for three campaign days.
4. Use `loa.fire_event loa:last_ladle` and `loa.fire_event loa:contested_share`. Check the costs shown on every choice, then advance time and verify that the timed penalties expire.
5. Use `loa.fire_event loa:sketch_of_the_field` to check the Tactics and Scouting outcomes. Check that the player model appears alongside the reused painting.
