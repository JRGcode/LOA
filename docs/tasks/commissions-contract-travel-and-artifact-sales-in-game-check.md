# In-game checks for commission requests, contract travel and artifact sales

Use a spare Bannerlord 1.5.7 sandbox save. Keep Artifacts, Artifact commissions, Contracts, and contract map icons enabled in Mod Options. Use Alt + backtick to open the console.

## 1. Tavern wanderers and commission types

1. Enter a town tavern and talk to an adult wanderer who isn't your companion. End the conversation without recruiting them. Open **Camp → Artifacts** and look for a request from that wanderer, with the tavern name and a type, quality target, destination, duration, and price.
2. Fund the request. Confirm the price is deducted once, the wanderer is absent from the tavern, and your companion count stays the same. Use `loa.commission_status` and `loa.commission_step` to run the trip through its dilemmas. Confirm the wanderer returns to the departure town as a wanderer, and the result window offers **Keep** and **Sell**.
3. With a party companion available and an empty request slot, use `loa.commission_offer loa:commission_helm`. Try `loa:commission_armour`, `loa:commission_circlet`, `loa:commission_war_table`, `loa:commission_reliquary`, and `loa:commission_trophy_rack` in the same command, declining between requests. The existing blade, standard and charm also have profiles. On a funded trip, check that its type appears in the HUD tracker.

## 2. Contract map marker entrance

1. On the map, pan to a town with no work marker. Run `loa.contract_post` or wait for a new daily posting. Look for its icon to rise from below its resting position, overshoot briefly, and settle above the town.
2. Pan and zoom past existing markers, and wait through another refresh or posting. A marker that has settled should follow its town without restarting the entrance. Hover and click to verify the existing tooltip and camera behavior.

## 3. Dilemma ambushes

1. On the road, use `loa.fire_event loa:roadside_ambush`. Take the Scouting option to slip past and use a low skill or reload until the check fails. Return to the map and inspect the new **Roadside bandits**. Compare their headcount to your fit-to-fight party members and their tiers to your roster. Try with a small party and a larger one. A successful check avoids these pursuers.
2. Take a criminal contract and fail the Roguery option in **The Wrong Seal**. At peace, expect bandits. On a save already at war with the owner of a nearby town, expect a **Border patrol** of that faction. Check that the encounter leaves existing diplomacy intact. Keep the contract active and verify the pursuers expire after three campaign days if they survive.

## 4. Artifact sale prices

1. In a town, compare intact items on the Artifacts tab. A Common charm or trophy rack should offer 250 gold, a Common blade 750, and Common armour 1,000. A Masterwork charm or trophy rack should offer 10,000, a Masterwork blade 20,000, and Masterwork armour 25,000. Use `loa.give_artifact loa:blade_common` or `loa.give_artifact loa:blade_masterwork` to add test blades.
2. Check a Famed or Illustrious item. Their ranges are 35,000–65,000 and 75,000–150,000 respectively. Break a test item and check that its sale quote is halved. Sell an intact one and check that the gold paid matches the quote.
3. On a completed expedition in the field, confirm **Sell** pays the quoted amount at handover. Reload the save and choose **Keep**, then compare that item's town sale quote.

## 5. Longer escort and transport destinations

1. Try several `loa.spawn_contract loa:escort_caravan 1` or `loa.spawn_contract loa:transport_goods 1` runs from a town with several nearby settlements. Reload or end a contract with `loa.contract_end <id> cancel` before starting another. Expect a mix of short trips and destinations beyond the nearest towns. Some can cross a peaceful border. Try an `loa:escort_person` contract as well.
2. Follow a longer caravan to its destination. Check that the quest deadline allows extra time and that arrival completes the escort. Repeat with a longer transport or person escort and hand the delivery over at the destination.
3. Inspect several offers from a border town on a wartime save. Towns hostile to the player and land routes between warring towns should be absent from the offers.

## 6. Commission request panel and expiry

1. With an eligible party traveler, run `loa.commission_offer loa:commission_blade`. The camp's Artifacts tab should show a request count and the request in its right column. With insufficient gold the Fund button is disabled. Choose an artifact and verify its detail panel occupies that same column. Close its details to see the request again.
2. Leave a request unanswered. Save, quit, and reload before the deadline. The same traveler and countdown should remain. Advance through one campaign week from the time of the request. The expired card and its count should clear.
3. With two requests, fund one and confirm the other remains visible but cannot be funded while the first trip is active. Decline an unfunded request and verify it costs no gold.
