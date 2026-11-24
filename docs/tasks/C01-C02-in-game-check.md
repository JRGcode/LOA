# C01 + C02 in-game check: bands and the mercenary market

For the human tester. The agent has not run any of this. The build passes and the unit tests pass (ledger, reconcile, capacity, refill cost, market rules, buying, loading and saving). Every shipped troop id was checked against the game's own XML for 1.5.7.

## Setup

1. Deploy: `dotnet build -c Release -p:DeployToGame=true`
2. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Start a new sandbox campaign and finish character creation. Keep a save from F06 to hand for step 18.

LOA ships 69 bands: 9 to 12 per culture from tier 2 to tier 5, plus one tier 6 band per culture that is reward-only. Their ids are `loa:` + the troop id, e.g. `loa:imperial_legionary`.

## Checks

Open the developer console (Alt + ~). The LOA commands do not need cheat mode.

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Read the log after the campaign starts | `Pack loa (module LOA, API 1): 7 file(s), 70 definition(s)`. The summary includes `69 band(s)` and `0 error(s), 0 warning(s)`. Then `Checked band troops: 69 band(s) usable, 0 dropped or not checked` and `Tavern mercenaries close for adventurers while the lockdown and Bands are on` |
| 2 | `loa.packs` | `bands (69):` and the band ids, each `from loa` |
| 3 | `loa.set_adventurer true`, then `loa.bands` | `Bands: 0 of 3 (base 3)` |
| 4 | `loa.give_band loa:imperial_legionary`, then `loa.bands` | `Gave band #1: 8 imperial_legionary.` Then `#1 Legionary  8/8 imperial_legionary  template loa:imperial_legionary, from console, day ...`. The party screen shows 8 more Legionaries |
| 5 | `loa.give_band loa:vlandian_sergeant 3` | Bands #2, #3 and #4. Only #4 warns: `the party now holds 4 bands, over its capacity of 3` |
| 6 | `loa.dismiss_band 4`, then `loa.bands` | `Dismissed band #4: 10 vlandian_sergeant left the party.` Three bands are left, and the party has 20 Sergeants |
| 7 | In the party screen, dismiss 3 Legionaries. Then `loa.bands` | `#1 ... 5/8` |
| 8 | Enter any town. Look at the town menu | **Visit the mercenary market** sits just after **Recruit troops** |
| 9 | Open it | The header names the town, then `Bands in your company: 3 of 3.` and one line per band (`Legionary: 5/8`, ...). Each offer reads `Hire <troop>: <men> men, tier <n> (<price>)`. Every offer is greyed out, and its tooltip says your company can't hold another band. **Refill your bands: 3 men for N** has a tooltip listing band #1 and its cost |
| 10 | `loa.effect add_gold value=20000`, then **Refill your bands** | `3 men join your bands for N`. N matches the option. `loa.bands` shows `8/8` |
| 11 | `loa.dismiss_band 3`. Leave the market, then open it again | The offers are now open. Hovering one shows the recruit price per man × men, the relation with the town's owner if it isn't 0, and the total |
| 12 | Hire one | `<band> join your company: <men> men for <gold>.` Gold drops by that amount. The offer is greyed out: already hired, restocks next week. `loa.bands` lists it as `from market:<town id>` |
| 13 | `loa.market`, then `loa.market town_V1` (Sargot) and `loa.market town_K1` (Baltakhand) | The current town's list matches the menu. Sargot offers only Vlandian troops and Baltakhand only Khuzait. Each list shows its prosperity and `up to tier 3/4/5`: tier 3 below 3,000 prosperity, tier 4 below 6,000, tier 5 above. No tier 6 bands, and prosperous towns have 4 or 5 offers |
| 14 | Wait in the town for a few days, checking `loa.market` | The same offers all week. In the next week (the `week` number goes up) the list changes and sold offers are back |
| 15 | In the party screen, dismiss every man of one band. Wait one day on the map | `Your band of <name> is no more: none of its men are left.` `loa.bands` no longer lists it |
| 16 | Go to the tavern | The tavern menu has no mercenary hiring option. Talking to the tavern's mercenary leader gets: "Sorry, captain. Free companies hire out by the band these days..." |
| 17 | `loa.set_adventurer false`, then go back to the tavern. Then `loa.set_adventurer true` | Vanilla mercenaries are back while you are not an adventurer |
| 18 | Save, quit to the menu and load the save | The log shows `Loaded <n> band(s) and <m> market offer(s)`. `loa.bands` lists the same band numbers and sizes. `loa.market` in the same town shows the same offers, with hired ones still sold |
| 19 | Load the F06 save | It loads with no bands and no errors. `loa.bands` shows `0 of 3` |
| 20 | Mod Options → Life of Adventure → Bands → switch off **Bands and mercenary market**. Visit a town and its tavern, then wait a day | No market option in the town menu. Tavern mercenaries are back. `loa.bands` still lists the bands, notes that Bands are switched off, and no band is disbanded |
| 21 | Switch it back on | The market option and the tavern closure are back |
| 22 | Optional. In the deployed copy, `Modules\LOA\ModuleData\LOA\bands\empire.xml`, change one `troop:imperial_legionary` to `troop:imperial_legionaryy`. Then `loa.reload` | An error naming `empire.xml`, its line and the missing troop. That band is skipped, and the summary has `68 band(s)`. Undo the change and run `loa.reload` again; redeploying also restores it |

## Known limits of this slice

- **Upgrades:** the game's upgrade button doesn't ask any model LOA can hook (`PartyScreenLogic`). Upgraded men become another troop type. The band shrinks as if they were lost, and the upgraded men are unbanded.
- **Bands share men by troop type.** A troop type's count in the roster fills that type's bands in band order, and only what's left over is unbanded. So men of the same type who were in the party before a band joined count toward the band first. Losing them shrinks the band, not the unbanded group.
- Party size limit: a band can take the party past its size limit, as vanilla prisoner recruiting can. A size check comes with the camp phase.
- Shipped bands use their troop's own name. Packs can name a band with `name="{=...}..."`.
- The tavern closure wraps the vanilla `recruit_mercenaries` option's condition. If another mod removes or replaces that option, LOA logs it and leaves the tavern alone.

## Report back

Note any step that differed. Send the LOA log and, for a crash, the game's crash report folder.
