# Decisions and leveled traits in-game check

Use an adventurer save from before this update, with a town nearby, at least 600 denars and 2 provisions. Save before giving console XP or trying permanent decisions. Run the tests on the campaign map. The agent has not run these checks in Bannerlord.

## Decisions menu

1. Open Camp → Decisions. Check the quill icon and title-only rows with Ready or Locked. Locked rows should be slightly dimmed and clickable. Toggle the two group headings independently. Each group should fold without a blank gap and reopen under the same heading.
2. Select a Locked decision such as Lead the Vanguard. The right panel should show checked boxes next to met requirements and empty boxes with dimmed text next to unmet requirements. Check the denar and Prestige icons beside the cost amounts, and the food icon on Survey the Old Roads. Close the panel with × and select a Ready decision. A row click should open its details without spending anything.
3. Use `loa.set_provisions 3` outside a settlement with five healthy troops. Take Forage Beyond Camp. Expect 9 provisions before any travel use and a 14-day cooldown. In a town with enough gold, take Commission a Company Ballad and check -2,200 denars and +55 base Prestige. Hire a Local Guide should add a named speed bonus for seven days.
4. On a company founded by a woman, select Grant the Sword Sisters a charter. The effects should list Sisterhood Follower and Sword Sister under the recruitment heading. The veteran charter should list Gallant Sword Sister and Veteran Sword Sister when visible.
5. On an eligible save, open Name your heir and Raise the horsetail standard. Check for the heir receiving a sword and a Khuzait banner on the steppe in their respective panels. With a story active, check that Stories has its own open-journal icon.

## Trait XP and rank bonuses

1. Open Camp → Traits from its armillary icon. The rows should show only the trait names and rank stars. Click a row to see its art, XP, bonuses and qualifying-contract counter. An older save should start at zero XP with empty stars. Select Practice at Arms in Decisions, pay the cost, close Camp and let the next safe map tick run. The player character should appear in A Blunted Blade. A successful spar gives 12 Arms Veteran XP. Failure or watching should give none.
2. Use `loa.trait_xp loa:arms_veteran 30`. A qualifying choice in A Blunted Blade now appears with a rank marker. Use `loa.fire_event loa:decision_practice_at_arms` to see it again without waiting. Use `loa.bonuses` to check the named +4 hit point modifier at rank I. Raise the same trait to 90 XP total. Check for one +8 source and no leftover +4.
3. Use `loa.fire_event loa:washed_out_ford` and succeed with the Athletics choice. Check +8 Roadwise XP. Use `loa.fire_event loa:fireside_tale` and succeed with the Charm choice. Check +8 Silver Tongue XP.
4. From a save with no Roadwise XP or qualifying completions, use `loa.spawn_contract loa:transport_goods 1` and note the active ID returned by the console. Run `loa.contract_end <active_id> success`. Repeat until three successes. Also end one job with `fail` and one with `cancel`. Check that the Traits tab still reads 3/4. Save, reload and complete the fourth success. Check Roadwise rank I, 30 XP, 0/4, and +1% map speed under Roadwise. Repeat with combat contracts for Arms Veteran or goods deliveries for Silver Tongue if testing all categories.
5. Disable Trait bonuses in Mod Options and let a day pass. Open the Traits tab. Progress should still be visible as paused. `loa.trait_xp loa:roadwise 30` should give no XP. Turn the option on and confirm the same rank bonuses return after the next day or after `loa.traits`.
6. With an heir eligible in a separate test save, advance a trait and follow the [succession check](testing-notes-batch-6-in-game-check.md). On taking over, check that the new captain has their own trait progress and the previous captain's trait bonus drops out immediately. Verify the camp and completed Major decisions persist.

## Six trait-linked decisions

| Decision | Fast test | Expected |
| --- | --- | --- |
| Practice at Arms | 600 denars, try at ranks 0 and I | One Handed check and a no-award fallback. Rank I adds the coaching route. |
| Survey the Old Roads | 2 provisions, adventurer, try at ranks 0 and I | Scouting check and a no-award fallback. Rank I adds the drainage route. |
| Settle a Market Dispute | Enter a town and try at ranks 0 and I | Charm check and a no-award fallback. Rank I adds the bargain. |
| Lead the Vanguard | Clan tier 3, 20 healthy troops, 3,000 denars, 100 Prestige, Arms Veteran II | Pick a captain or infantry bonus for 21 days. Rank III adds the rotated lead file. The decision goes on a 90-day cooldown. |
| Publish the Company Chronicle | Clan tier 3, 10,000 denars, 300 Prestige, Roadwise II | Choose maps or patron standing. Rank III adds the short roadbook. Verify the chosen permanent modifier and that the decision disappears. |
| Convene the Patron Council | Town, clan tier 3, 8,000 denars, 250 Prestige, Silver Tongue II | Choose better pay or more Prestige. Rank III adds a compromise reward. Verify the chosen permanent modifier and that the decision disappears. |

Use `loa.trait_xp <trait_id> <xp>` to reach 30, 90 or 180 **total** XP. For a fresh trait, 90 XP opens rank II and another 90 opens rank III. Reload a pre-decision save to try different major outcomes. Switch Events off and check that a trait decision which would queue a dilemma shows Locked and takes no resources.

## Company Purpose

1. Open Camp → Purpose. The compact list should show purpose names and mark the active one as Chosen. Select a different purpose to inspect its description, bonuses, favoured work and Choose button.
2. Close and reopen the details. Confirm that selection does not change company purpose. Use Choose and accept the existing confirmation. Verify that Chosen moves to the new purpose and the cooldown still blocks another change.
