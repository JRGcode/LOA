# Campaign traits, morale, and criminal contracts

## What changed

- Sixteen mystery traits are shipped. Campaign deeds, successful contract outcomes, and new dilemmas reveal them in play. The ordinary traits have three ranks at 30, 90, and 180 XP. A subsequent distinct deed earns 15 XP. The final rank requires proof of mastery and stays at 179 XP until that proof is recorded. Repeated targets for the same deed do not give credit. A battle can record evidence for several traits while awarding rank XP to at most one personal and one commander trait, with the active commander trait taking priority.
- Every commander trait the hero has contributes its bonuses; there is no single active one. (Earlier, one was active at a time and **Decisions → Commander traits** switched it; that limit, its decisions and the `commander_trait_available` and `select_commander_trait` scripts are gone.) One battle can advance every commander trait it proves, but still only one ordinary trait.
- Gallowsbait has its own milestones at 8, 16, and 24 completed criminal contracts. Its ranks add 8/16/24% criminal contract pay, 5/10/15% criminal contract Prestige, and 5/10/15 percentage points on Roguery checks. Lawful contract Prestige is reduced by 5/10/15%. The reputation suspends Knight-Errant bonuses. **Make Restitution** costs 1,500 denars and resets Gallowsbait progress, restoring any earned Knight-Errant bonuses.
- The board's red highlight and **Criminal** label use the same classification as the acceptance crime and the trait. Mixed-giver offers are marked when their actual employer makes them criminal. The fallback list also labels criminal offers. Base terms for NPC adventurers do not use player trait bonuses.
- Authored morale penalties in existing dilemmas increased by 50%, rounded up to whole points. Family, age, and remembrance use the `party_morale` stat for all morale changes. Player defeat applies 1.5 times the base model's negative morale change (−30 with vanilla). When wages apply, the daily missed-wage morale loss also increases by 50% rounded up (−5 with vanilla). Provisions apply −5 morale at one or two full days left, −10 below one day, and −40 at zero. The low-stock and empty-stock penalties are alternatives.

## How to reveal the traits

| Track | Required deeds |
|---|---|
| Gallowsbait | Eight successful criminal contracts. |
| Blademaster | Tournament victories in two towns and a personal sword takedown of an enemy hero in a field battle. Rank 3 offers a sword challenge in Terms at the Tavern. |
| Poet | A verse commission and a public recitation in another town. |
| Engineer | A completed camp upgrade of at least tier 2 and a civilian works dilemma success. |
| Knight-Errant | Lawful escort or protection contracts for three patrons, then choose the promise over pay in A Promise Before the Purse. |
| Hunter | A woodland hunt and an open-ground hunt, plus a personal ranged takedown of an enemy hero in a field battle. |
| Peasant Leader | Two credible village defences with at least 20 tier 1–2 troops and at least 60% of the player's party in those tiers. |
| Aggressive Attacker | Three offensive field victories against different credible opponents. |
| Defender | Two defensive victories against different credible opponents, including a settlement defended and an outnumbered win. |
| Faithful Blade | Defend two settlements of the player's culture, then take the oath in a town of that culture. The combat bonus applies to troops of the player's culture when defending settlements of that culture. |
| Flexible Leader | Attack and win credible battles in two different terrain types. At least two troop categories must each provide a fifth of the company. Its damage bonus applies in forest or mountain terrain. |
| Forder | Find two different ford areas and demonstrate a crossing during an active escort, a credible ford battle, or the ford survey dilemma. The damage bonus is limited to ford battles. |
| Logistician | Complete two long lawful supply routes and take a company of at least 30 through a six-day, supplied expedition that covers at least 40 map units from its start. |
| Military Engineer | Lead successful assaults on two different fortifications while serving as engineer, and finish construction of a siege engine while serving as engineer. |
| Organizer | Complete long lawful escort contracts exceptionally on two distinct routes with a starting strength of at least 20, and at least 90% of that starting strength healthy at delivery. |
| Pillager | Two wartime raids on different villages and an offensive field victory in wartime. The field victory can occur independently of the raid. |

Campaign battle checks use starting healthy headcounts, with a credible opponent starting at 25 troops and at least four-fifths of the player's side. The tournament callback verifies a win and venue. The actual sword and ranged weapon requirements are verified in the field takedown. Milestones and exact rank bonuses are in `traits/campaign_traits.xml` and `traits/leveled_traits.xml`.

## Files and pinned game references

- `CampaignEvents.cs`, `MapEvent.cs`, `MapEventSide.cs`, `RaidEventComponent.cs`, `SiegeEvent.cs`, `ISiegeEventSide.cs`, `BesiegerCamp.cs`, and `MobileParty.cs` in refs/1.5.7 for battle, raid, siege, engineer, and travel observations.
- `MBSubModuleBase.cs`, `MissionBehavior.cs`, `KillingBlow.cs`, `WeaponClass.cs`, `WeaponComponentData.cs`, `Team.cs`, and `AgentState.cs` for personal takedowns.
- `RaidModel.cs`, `SiegeEventModel.cs`, `DefaultPartyMoraleModel.cs`, `DefaultPartySpeedCalculatingModel.cs`, `TroopSacrificeModel.cs`, and `EncounterGameMenuBehavior.cs` for model hooks. The model wrappers delegate to the model previously installed. The retreat model is used by both the vanilla preview and the action.
- `ContractState.Save` appends a record of acceptance classification and party strength. The trait save adds separate lines for deeds and expedition state. Active-commander lines (`C|...`) from older saves are read and dropped. Existing row formats are retained.
- CK3 inspiration comes from its own [commander trait changelog](https://steamcommunity.com/games/1158310/announcements/detail/506196542647960569) and [Roads to Power notes](https://steamcommunity.com/games/1158310/announcements/detail/4670885074768242945).

## In-game check

1. Open a board with both lawful and underworld offers. Check that the selected and unselected criminal rows both keep the red highlight and **Criminal** label. Inspect the description and accept a criminal job to confirm the same offer adds crime. Try a mixed-giver content pack if available.
2. Complete criminal jobs and check `loa.traits` after the seventh and eighth. Save before completion eight and reload. Check the first rank is revealed once, that legal contracts do not advance it, and that lawful and criminal quotes use the right pay and Prestige terms. In a disposable save, test each rank with `loa.trait_xp loa:gallowsbait 30`. Try **Make Restitution** and verify the trait's modifiers disappear.
3. Use `loa.fire_event loa:poet_commission` in one town and `loa.fire_event loa:poet_recitation` in a second town to preview both events. Use normal play to verify a discovery and that repeating the same site gives no credit. Try the Engineer repair and Hunter events the same way.
4. Grant Rank 1 to two commander traits with `loa.trait_xp loa:defender 30` and `loa.trait_xp loa:organizer 30` in a disposable save. `loa.bonuses` lists both traits' bonuses, and Decisions has no Commander traits category. Save and load: both still apply. Compare assault construction progress, raid progress, and the estimate on the **Try to get away** encounter option with the matching traits active and inactive.
5. Check morale at three days, two days, below one day and empty using `loa.set_provisions <amount>`. Confirm the shortage line changes to the starvation line at zero. Lose a battle in a disposable save and inspect recent events. Trigger `loa.fire_event loa:last_ladle` and check its outcome in the party morale tooltip.
6. Disable Trait bonuses in Mod Options and allow a daily tick. Verify bonuses and progress pause. Re-enable them and confirm the same captain and selected commander retain their progress.
