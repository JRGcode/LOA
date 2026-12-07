# Camp and contract balance

The December 7 brief and the local C01, C04, C05, C10, C12, C16 and C25 notes specify the affected systems. The hosted design and its comment interface were unavailable. Save records are documented in `src/LOA.Core/State/SaveIds.md`.

## Balance choices

- The company starts with two band slots and a unit cap of one base-size allotment per band. Barracks levels four and five add +1 and +2 to both caps. Existing bands keep their size.
- Camp recruitment gets a 50% increase to the price before discounts. Band growth and refill prices use their existing rates.
- The Camp alert warns at three passive-wear days. Common generated artifacts use the nearest or current settlement's culture 75% of the time and otherwise draw from the other supported cultures.
- Banditry gives bandit units +50% damage dealt and −30% damage received. The decision changes the recruitment pool and keeps the player's existing bands. Noble recruitment unlocks after 30 successes for lords of the same culture. Both new contract counters start at zero on older saves.
- The rival dilemma has a 3% daily chance when an eligible neutral company is within 12 map units. It has a 90-day cooldown and a Charm difficulty of 100.

## In-game checks

1. Follow an ordinary caravan and a long LOA contract escort over several days. Check for starvation wounds and confirm the escort still resolves on arrival. Verify that battle wounds still occur.
2. Run `loa.give_artifact loa:helm_common` repeatedly in two regions and compare the names. Equip one with `loa.equip_artifact <instance_id>`, then use `loa.artifact_wear <amount>` to bring it to three service days. Verify the bottom-bar alert, then unequip or repair the artifact and check that the wear alert clears.
3. Use `loa.contracts` to inspect criminal and lord counts. `loa.contract_end <contract_id> success` can finish an active contract on a test save. Verify that noble bands open at 30 successes for their patron culture. Use `loa.trait_xp loa:gallowsbait 90` to reach rank 3 and verify that the bandit decision also needs 20 criminal successes and 150 Roguery. Take it on a disposable save, check the recruitment list and hostile factions, fight with a bandit band, then reload.
4. Open Decisions on two different cultures. Check the named culture section and fire `loa.fire_event loa:decision_practice_at_arms`. Win the sparring option on several rolls and check the six possible weapon skills for XP.
5. Check Barracks Tents at levels 1 through 5. Compare band slots and the unit cap, the starting recruitment quote, and troop HP in battle. The contract board should show the exceptional deadline as one-quarter of the contract duration.
6. Run `loa.spawn_adventurer random`, find the hero ID with `loa.adventurers`, then use `loa.fire_event loa:contract_rival_confrontation rival=<hero_id>`. Check the Charm success and failure branches and the hostile response. Try the natural trigger while travelling near a neutral company.

Pinned API references checked in `refs/1.5.7` include `FoodConsumptionBehavior.cs`, `DefaultPartyHealingModel.cs`, `PartyBase.cs`, `MobileParty.cs`, `HeroHelper.cs`, `Settlement.cs`, `CharacterObject.cs`, `CultureObject.cs`, `Occupation.cs`, `MapEventSide.cs`, `FactionManager.cs`, `Clan.cs` and `Kingdom.cs`.

## Art

Both illustrations were made with the built-in image generator and exported as RGBA PNGs.

- [Embrace Banditry](../../src/LOA.Core/_Module/LoaArt/decision/embrace_banditry.png), 128 × 128. Use case: illustration-story. Original square full-bleed decision-card painting for Life of Adventure, a grounded medieval mercenary campaign. An outlaw company raises a ragged charcoal banner above its rough woodland camp at blue hour. The foreground shows a close silhouette of the captain's gloved hand gripping the pike and the wind pulling the unmarked banner taut. Warm firelight accents worn leather and hand-forged iron, dark oak and canvas, restrained umber and blue-grey oil pigments. Strong simple composition readable at small card size. No lettering, UI, borders, watermarks or modern objects. Square crop.
- [A Dispute Over Work](../../src/LOA.Core/_Module/LoaArt/event/contract_rival_confrontation.png), 760 × 760. Use case: illustration-story. Original square full-bleed medieval oil painting as event art for Life of Adventure, a grounded mercenary campaign. On an open rutted road at dusk, an aggrieved rival captain reins in her weary brown horse and gestures sharply over a folded contract notice. Two riders and the company's weathered, unmarked pennant stand behind her. Place the captain and riders mainly in the right two thirds. Leave the left third a quiet, darker landscape for the game's standing player figure. Tactile wool, muddy leather, weathered iron, muted olive and earth pigments, restrained late sunlight, believable anatomy, readable silhouettes. Keep faces and hands clear. No lettering, game UI, ornamental frame, or watermark. Square crop.
