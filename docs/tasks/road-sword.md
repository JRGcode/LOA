# A Sword for the Road

Phase 5, Decisions, events and chains. This story uses the checked-in events and chains briefs and the user's commission rules. The hosted design artifact was inaccessible during development.

## Plan and game references

- Add the six scenes, story stages, flag rules and four artifact grades in XML.
- Reuse the saved event queue and story flags. The reusable script additions tally flags, reimburse purchases, upgrade an artifact reward table and generate a local company. No new save IDs or game hooks are needed.
- Check the 1.5.7 `DefaultSkills.cs` entry for `Crafting` (displayed as Smithing), the one-handed sword slots in `CraftingTemplate.cs` and the installed Native crafting XML. The story mirrors those component slots in an LOA artifact commission.
- Check `CultureObject.cs`, `BasicCharacterObject.cs` and `HeroCreator.cs` for the culture templates, male template filter and existing company creation adapter.
- Validate the XML and test eligibility, all artifact grades, the sale and the saved story.

## Story

The merchant can approach while waiting in town at Smithing 150. Declining ends the offer. Accepting prepays 10,000 denars for the four basic parts and starts the story in the original town.

| Scene | Basic, 2,500 each prepaid | Improved, 6,250 each total | Finest, 10,000 each total |
| --- | --- | --- | --- |
| Blade | Straight arming blade (115) | Narrow fullered blade (155) | Long tapered blade (195) |
| Guard | Plain iron crossguard (120) | Downturned steel quillons (160) | Swept, inlaid quillons (200) |
| Grip | Leather-wrapped hardwood (125) | Woven leather (165) | Wire-wrapped grip (205) |
| Pommel | Plain disc (130) | Chalice (170) | Faceted silver-inlaid (210) |

Numbers in parentheses are Smithing difficulties. Each upgrade charges its difference from the prepaid price on both success and failure. Four finest parts cost 40,000 denars.

At appraisal, four successful checks always make an Illustrious sword. Three make a Famed one, two make a Masterwork one, and zero or one normally make a Common one. An improved part contributes one material mark and a finest part contributes two. At six marks, one success can produce a Masterwork sword and two can produce a Famed one.

- Illustrious and Famed work sells for the actual cost of materials plus a 10,000 denar bonus. A Masterwork sword with two passed checks can sell for its material cost.
- At zero or one passed check, the merchant refuses to pay and you can take the blade back. You can also insist on keeping the sword while a sale is on the table, losing 15 Prestige and 4 party morale for five days.
- A completed sale creates a new male-led adventurer company in the commission town's native culture. The sold blade goes with the son in the story. A kept or rejected blade goes into the player's Artifacts. If company creation fails, the sale falls through and the player gets the blade back.
- Leaving town defers the next scene until you return to the original town. Each stage with a scene gives you 12 campaign days to come back. Materials bought before a missed appointment remain spent.

The content uses existing smithy and artifact art. The full scene text is in [road_sword.xml](../../src/LOA.Content/ModuleData/LOA/events/road_sword.xml).

## In-game check

1. With Random Events, Stories, Artifacts and NPC Adventurers on, use **Wait here for some time** in a town. At Smithing 149 this offer is ineligible. At 150 it can appear on the existing random roll. In a separate equipped test save, `loa.fire_event loa:road_sword_offer` opens the offer for a direct check.
2. Decline once and check that no gold moves and no story begins. Reload, accept, and check that the choice tooltip shows the four checks and 10,000–40,000 denar cost range.
3. Try the finest choices and confirm the additional 7,500 denars per choice are paid even on failure. Save between two scenes, leave town, and return after reloading to check that the next scene uses the original workshop and prior results.
4. On a run with four successful checks, keep the sword. Check that the Illustrious artifact appears in Artifacts and that the Prestige and morale penalties apply. On a poor run, verify the refusal option grants the lower-grade artifact.
5. Reload a strong result and sell the sword. If all parts were finest, verify payment of 50,000 denars and check that the new company near the town has the town's culture and a male leader. Verify there is no sword in your Artifacts after the sale.
