# In-game checks for adventurers, recruitment and camp

Use a spare Bannerlord 1.5.7 sandbox save with LOA enabled. Open the console with Alt + backtick. Save before each feature if you want to test both paths. Run the tests on the campaign map unless a step names a different screen.

## 1. NPC adventurer recruitment and replacement

1. In Mod Options → Life of Adventure → Other adventurers, enable NPC adventurers and set **Most companies at once** to 2 on a fresh save. Let a campaign hour pass and run `loa.adventurers`. Expect two companies and a minimum of two. Each generated company should have one registered band and a culture-specific name on the map and its clan page.
2. With the normal population cap restored, run `loa.spawn_adventurer random empire` and `loa.spawn_adventurer random sturgia` on a disposable save. Inspect their map rosters. Both should start with an intact band from their own culture. Open the camp Bands tab for a captain of one matching culture and compare the offered troop types. Check that the ordinary company name has changed in an older save after the next daily tick, too.
3. Give time for an NPC company to finish jobs or take losses. In the LOA log, look for a purchase on a whole band or a refill of the missing men. Save and reload, then run `loa.adventurers` again. The registered band count should carry over.
4. With the cap set to 2 and two companies available, run `loa.remove_adventurer <company id>`. Let a campaign hour pass. Look for a new ID at a town on `loa.adventurers`. Set the cap to 0 or turn NPC adventurers off, remove one on the disposable save, and confirm no replacement appears.

## 2. Marriage and Sword Sisters recruitment

1. In an adventurer campaign, marry a person of a different culture. At clan tier 2, check that their ordinary troops are absent from **Bands → Recruit**. Raise the clan to tier 3 through play or the vanilla `campaign.add_renown_to_clan` cheat and reopen the camp. The spouse's recruitable tiers 2–5 should show with a marriage tooltip. Their tier 6 and reward-only bands should remain locked. Recruit one available band and use its normal refill control after losing a soldier.
2. Start a female captain and open **Decisions**. Find **Grant the Sword Sisters a charter** and verify its clan tier, Prestige and gold gates. For a test budget use `loa.effect add_gold value=25000` and `loa.prestige 1400`. At tier 3, take the charter and confirm the tier 3 and 4 bands appear in **Bands → Recruit**. At tier 4, take **Retain the Sword Sisters' finest** and confirm the two tier 5 bands appear. Recruit one, then save and reload and verify all four are available.
3. Check that a fresh male founder has no charter decision with the same resources. On a female-founded save, turn **Bands and camp recruitment** off and confirm the Sword Sisters decisions disappear. Switch it back on and confirm the existing unlocks are still available.

## 3. Contract skill challenges

1. From a criminal contract board, accept a smuggling, gang, or fugitive job. The debug path is `loa.spawn_contract loa:smuggle_goods 1` near a town with a criminal giver. Close the board or console and allow the map to show **The Wrong Seal**. Confirm that the hover shows Roguery and a percentage. Pick the free choice and check that the contract remains active.
2. Repeat using the skill choice. Change Roguery on the disposable save with the vanilla `campaign.set_skill_player Roguery | 200` or `campaign.set_skill_player Roguery | 0` commands, and check that the percentage moves. On success the result lists skill XP and +2 patron relation. On failure it lists −2 relation. Complete one of these contracts normally and check that its regular reward still arrives.
3. Try `loa.spawn_contract loa:supply_run 1`, `loa.spawn_contract loa:clear_the_road 1`, or a caravan escort. Trade, Tactics and Leadership should appear respectively. Verify that exiting and reopening the board does not repeat the challenge for an accepted contract.
4. In the console start a contract, use `loa.contracts` to find its ID, then run `loa.contract_end <id> cancel` before closing the console. Check that the cancelled contract's challenge does not open.

## 4. Companion bonuses

1. Note the clan's companion limit and a recruited companion's maximum health. Set `loa.set_upgrade loa:command_tent 4`. Expect +2 companion slots, +20 companion maximum HP and +50% companion skill XP. The Command tent's details and `loa.bonuses` should name the source. Check the clan companion count and the companion's character tooltip.
2. Run `loa.give_artifact loa:senate_seal`. Equip the newly granted seal in **Artifacts**. Expect two more companion slots. Unequip it and check that those two slots are removed. A newly granted `loa:wolfskin_mantle` adds +25 companion maximum HP while equipped.
3. On the spare save use `loa.effect add_modifier stat=companion_damage value=50% days=1`. Confirm the effect appears in `loa.bonuses`. In a fight, compare the same companion's attack damage with and without the effect. Companion damage should rise. Let a day pass and verify that the test modifier expires.

## 5. Camp sidebar

1. Press **X**. The camp sidebar should show the tab icons on evenly spaced rows with a thin horizontal divider between them. The selected tab should have a short gold mark on the left. Hover each icon for its hint, then click near the icon and near the edge of its row to check the full row is clickable.
2. With a story active, verify that **Stories** sits directly under **Intrigue**. Turn Intrigue off and check that **Stories** moves up with one divider above it. Finish the story and verify that both its icon and its divider disappear. Check at your normal screen resolution and with a smaller window.

## 6. Dilemma entrance and exit slides

1. On the map run `loa.fire_event loa:washed_out_ford` and close the console. The first page should slide in from the right with the same motion as the result page. The background shade can appear immediately.
2. Wait for the page to settle and select an option. The old page should slide out to the left and the result should enter from the right.
3. Click **Continue** on the result. The panel should slide left, then remove the shade and return control to the map. Repeat using **Esc**. Click **Continue** twice quickly on another result and check that it closes once. Try a dialogue with more than one page and check that **Continue** still opens the next page until the last one.
