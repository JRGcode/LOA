# Artifact commission expeditions

## Ownership

Codex owns implementation of artifact commission offers, expedition progression, rewards, and the campaign HUD tracker in this checkout. Claude can use this brief as the handoff and coordinate here before editing the same feature. The smith commission described in [C12](C12-artifacts.md) is a separate acquisition route.

The first pass uses the player flow and balance below. The [in-game check](artifact-commissions-in-game-check.md) covers the test console commands, gold, quality odds, HUD placement, and save/load.

## Player flow

1. A companion, adult family member, or independent wanderer you talk to in a town tavern can request funding. The requests stay on the Artifacts tab for one campaign week. Each describes the traveler, destination, artifact type, target rarity, duration, and up-front gold cost. Declining is free. Accepting rechecks eligibility and gold, sends the traveler on the expedition, and charges once.
2. The traveler sends dilemmas during the expedition. The ford and broker dilemmas offer funding alongside a skill check and fallback. The cache crew can be rallied through Leadership or sent home with what they already found. Passing the ford check awards the traveler 1,500 Scouting XP. Passing the cache check awards them 1,500 Leadership XP.
3. On return, a party traveler rejoins the main party once it is free of battles and sieges. A tavern wanderer returns to their departure town. **The Expedition Returns** shows the rolled artifact, its art, rarity, description, and equipped bonuses. Keep it to add that item to the Artifacts tab, or accept an immediate buyer's offer at the standard artifact sale price. The return offer can be accepted in the field.

## Price and quality

The requested rarity and the traveler's relevant skill both affect the quote. A strong traveler might quote 50,000 gold for a Masterwork weapon expedition. A well-run expedition at that price should usually yield Masterwork or better. Multiple failures should make Common more likely. Funding buys the expedition and its starting prospects. A target rarity is an estimate, and later spending can improve the odds. Use LOA's Common, Masterwork, Famed, and Illustrious rarities in order. Actual rarity controls the number and strength of the usual artifact bonuses.

## Campaign HUD

An active expedition has a circular icon anchored to the side of the campaign screen. The center symbol shows the artifact type, such as a weapon or banner. The outer ring counts down in campaign time to the expected return. Hover details show the traveler, artifact type, and days remaining. A due dilemma gets a clear attention state. The icon survives save and load and disappears when the expedition ends.

Use the [art checklist](../art-needed.md#artifact-commission-expeditions) for the right-edge badge, concentric ring, type symbol, and dilemma indicator. Check in game that they stay aligned at different UI scales and the tooltip opens inward without covering the badge.

## Implementation boundaries

- `ArtifactCommissions` extends the Artifacts system and uses the existing event window for dilemmas. Commission profiles in `artifacts/commissions.xml` set destinations, durations, skill and cost. Follow-up events in `events/artifact_commissions.xml` set the choices, checks and extra costs. The destinations are deliberately generic so the offers can appear on other maps.
- Bind each dilemma to the same traveler and expedition throughout. The existing event odds read the player hero's skill. A traveler check needs an explicit hero scope and shared odds and resolution logic.
- `loa_artifact_commissions` also persists the rolled artifact until the player keeps or sells it. Saving and loading at handover preserves the name, rarity and exact bonuses. The preview uses the same rarity art and description lookup as the Artifacts tab.
- Generated illustrious artifacts use authored type descriptions. The blade type also matches the saved Imperial adjective and Dawn word to a dedicated passage about the legionary who first carried it over the walls. Already-owned matching blades display the new passage.
- `CampaignCommissionHeroes` follows the roster removal and `Traveling` state sequence in `TeleportHeroAction.cs`. LOA owns the schedule and uses `AddHeroToPartyAction.cs` to rejoin the party. `HeroDeveloper.cs` handles explicit `add_skill_xp` training awards. They add progress toward skill levels without applying the focus multiplier.
- The December 4 crash log ended immediately after `loa:commission_pass` opened, with the native `as_horse does not contain act_conversation_normal2_loop` error. `CharacterTableau.cs` reuses a figure's idle on its separate mount model. `CharacterPoses.CreateStandingFigure` clears the horse, harness, and mount key on both event view models before binding them. Campaign equipment is untouched.
- Use seeded `IRandom` for outcome tests. Apply generated artifact bonuses through the existing modifier service. Check any Bannerlord hooks against the pinned decompiled references before adding them.
- Pinned 1.5.7 references checked for the implementation plan are `Hero.cs` and `Clan.cs` for skills and eligibility, `CampaignEvents.cs` and `CampaignTime.cs` for scheduling, `GiveGoldAction.cs` for payment, and `MapView.cs` and `GauntletMapBasicView.cs` for the campaign HUD lifecycle. Start from the existing `CampaignWorld` gold adapter and the map view pattern in [C09](C09-map-icons.md).

## First-pass tuning

- Allow one expedition at a time. Represent travel through correspondence and campaign time. Bannerlord handles the traveler as absent from the roster while away.
- The nine shipped profiles each take 30 days, with dilemmas on days 7, 16, and 24. A Masterwork blade expedition quotes 40,000 gold plus 50 per point of the traveler's Scouting skill, up to 300 skill. At 200 Scouting the quote is 50,000 gold. Investment adds one point to quality, a passed check adds two, a failed check subtracts two, and a free fallback subtracts one. The final roll combines a 0–99 random roll, a small traveler skill bonus, and 14 per quality point. Its distance above or below the target threshold selects the resulting rarity.
- Unknown or removed dilemma content is logged and skipped with zero change to quality. The next offer waits 35 campaign days after an offer or a trip's end. The first can appear after three campaign days with an eligible traveler.
- Cancel if the traveler dies or leaves the clan, with a message and no artifact or refund. Pause for captivity and shift the expected return by the time lost. Hold the final reward until any due dilemma can be presented and resolved. Disabling commissions suppresses new offers and pauses funded trips until re-enabled.

## Acceptance checks

- Declining, failing an affordability check, and accepting each leave the expected gold balance. Additional funding charges only once per choice.
- A seeded trip with successes has better final rarity odds than the same trip with failures. A 50,000-gold Masterwork example can return a Common artifact if the trip goes poorly.
- Save during travel and with a dilemma pending. After reload, check the traveler, ring, schedule, and recorded choices. Finish the trip and reload again. Verify that only one artifact of the promised type was granted.
- In game, start a test expedition, inspect the side icon and tooltip, advance campaign time, resolve the dilemmas, and verify that the ring and icon clear on return. Equip the reward and verify the tooltip lists its bonuses under the artifact's name.
