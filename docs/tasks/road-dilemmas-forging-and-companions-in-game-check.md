# Road dilemmas, artifact forging and companion invitations in-game check

Use an adventurer save with Decisions, Dilemmas, Chains and Artifacts enabled. Keep separate saves before paid and permanent choices.

## Road dilemmas

1. Enter a town with an unrecruited wanderer and a free companion slot. Run `loa.fire_event loa:wanderer_duel`. Hover the contest choice and confirm it shows the appropriate weapon skill for that candidate and the difficulty. On a win, check that the wanderer joins without a fee. Reload and pay instead. Confirm that the quoted native fee is taken once. Reload and decline to check the Prestige and morale losses. Test a failed contest and verify the wanderer stays available.
2. Leave a settlement and run `loa.fire_event loa:mystery_wares`. Compare both skill tooltips. The chosen route charges 1,250 denars on both success and failure. Success should put the advertised Masterwork charm or blade in Artifacts. Failure should put a Common charm there. Declining should be free.
3. Travel in the mountains with a healthy companion physically in your party, and run `loa.fire_event loa:mountain_missing_companion`. Make sure the text names that companion. Check that the wait option wounds them and leaves them alive in the party. Reload and try the other options. On Scouting failure the companion is wounded. On rope-party failure regular troops can be wounded instead.
4. Test culture-gated rolls with the culture shown in [the content file](../../src/LOA.Content/ModuleData/LOA/events/skill_and_culture_dilemmas.xml). The console's `loa.fire_event` bypasses random-roll gates, which is useful for inspecting all the content. With War Sails active and a party at sea, fire `loa:watch_in_fog`, `loa:shifting_cargo`, and `loa:current_under_bow` to check the three naval skills.

## Four-step perfume story

1. Visit a town with five healthy troops and at least 18,400 denars. Run `loa.fire_event loa:scent_of_the_road`. Take the premium bottle, close the result and check that A Captain's Perfume appears in Stories.
2. Let two campaign days pass per stage after the first choice. Pick premium oil, heart notes and fixative. Buy all four premium ingredients for 18,400 denars. Confirm the Masterwork Fourfold Attar appears under Artifacts as a trinket with the four bonuses listed in the handoff.
3. Reload from before the first event and mix premium and ordinary purchases. Check for the appropriate weaker Common trinket. Save and reload between two stages to verify that already purchased ingredients still count. On another run, abandon the work or let a stage expire. The journal should close the story, and no bottle should be granted.

## Artifact forging

1. Use `loa.give_artifact loa:blade_famed` to test with a Famed blade. For Illustrious, use a weapon or armour reward from a completed commission. Enter a town, open Decisions and select Commission a smith. Inspect the item and fee in the picker. Cancel and verify your money and order state are unchanged.
2. Confirm one pattern. Verify the fee is taken once and the decision moves to Collect the smith's work. Inspect the same town and the days remaining. A Famed artifact costs 45,000 and takes 21 days. An Illustrious artifact costs 90,000 and takes 28 days. The source artifact should still be in the collection.
3. Save, leave the town, and wait past the due date. Try to collect from another town. Return to the original town, collect, and equip the native item from Inventory. The order should disappear immediately. Reopening Decisions cannot collect it twice or order another copy of that artifact.
4. Repeat with a helm or body armour and check that the physical item equips in the right slot. Take a named axe, bow or lance as a pattern and verify that the smith quotes the matching weapon class. Try using a broken artifact or a trinket. Neither should be eligible.

## Invite companions

1. Enter a town with a free companion slot. From Camp → Decisions, choose **Invite companions**. Check that the picker shows three different roles, each with a portrait, rolled skill values and a hiring fee. The company should still have the same roster until you hire.
2. Choose Decide later. Save and reload, then open **Review the companion shortlist** in the same town. The continuing candidates should have the same identities, specialties and stats. A second invitation should be unavailable.
3. Hire one. Check their native character screen against the preview and verify one fee was paid. Visit the tavern and look for the other candidates as independent wanderers. Try recruiting one later through Bannerlord's normal dialogue.
4. Try accepting a candidate without enough gold or while your clan is at the companion limit. The picker or decision should stop the hire. Wait seven days or visit another town and verify the shortlist is expired or locked to its original town. A new search should become available after the 28-day cooldown.
