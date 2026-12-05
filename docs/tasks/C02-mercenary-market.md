# Task: C02 Mercenary market

Roadmap phase 2, Core loop. Builds on C01 (bands) and lands with it.

## Goal
Every town has a **mercenary market**: a few bands for sale, drawn from that town's culture and sized by its prosperity, restocked each week. It replaces tavern mercenaries for adventurers, and is where bands are refilled.

## Design
"Troops and rewards" → Unit acquisition and Vanilla systems removed or changed (tavern mercenaries are replaced by the LOA market).

Decisions made here, each left as a comment on the design doc:
- **Offers per town:** 3, +1 at 4,000 prosperity, +1 at 7,000, plus the `market_offers` modifier, kept between 1 and 8.
- **Highest tier on sale:** 3 below 3,000 prosperity, 4 below 6,000, 5 above. Tier 6 bands are reward-only (`market="false"`).
- **Which bands:** templates with `market="true"` whose culture matches the town (the troop's culture, the template's `cultures` list, or `any`). Picked by weight without repeats, with `IRandom`.
- **Restock:** weekly. A town's offers are rolled the first time it is visited in a new week, not on a tick, so unvisited towns cost nothing.
- **Price:** recruit price per man × size × (1 − relation with the town owner / 400) × (1 + `market_band_price`, the discount capped at 50%). The option tooltip lists each part.
- **Tavern mercenaries close** for adventurers while the lockdown and the Bands switch are both on. The vanilla `recruit_mercenaries` menu option is hidden by wrapping its condition, and the tavern mercenary's greeting gets an LOA line that points to the market. No Harmony.

## Game code checked (refs/1.5.7)
- `CampaignBehaviors/RecruitmentCampaignBehavior.cs`: `GetMercenaryData(Town)`, the `town_backstreet`/`recruit_mercenaries` option and its condition, and the `mercenary_recruit_start` / `mercenary_recruit_start_single` dialogue lines (input `start`, priority 100, occupation Mercenary/CaravanGuard/Gangster).
- `GameMenus/GameMenuOption.cs` (`OnCondition` is a public field, `IdString`), `GameMenus/GameMenu.cs` (`MenuOptions`), `GameMenuManager.GetGameMenu`, `MenuCallbackArgs` (`IsEnabled`, `Tooltip`, `optionLeaveType`).
- `CampaignGameStarter`: `AddGameMenu`, `AddGameMenuOption` (with `index`), `AddDialogLine` (priority).
- The "town" menu order: `recruit_volunteers` is at index 5, so the market goes just after it.
- `Settlements/Town.cs`: `Prosperity`, `Culture`, `OwnerClan`; `Hero.GetRelation`.
- `MBTextManager.SetTextVariable` for dynamic option text; the `GOLD_ICON` pattern from vanilla menus.

## Files
- Add: `Systems/Bands/MarketOffer.cs`, `MarketRules.cs` (offer count, tier cap, eligible templates, price), `MarketBoard.cs` (per-town offers and weekly restock).
- Add: `State/SavedMarketOffer.cs` (class id 3).
- Change: `Systems/Bands/BandsBehavior.cs` (the `loa_market` menu, the town option, the tavern closure), `Integration/GameClans.cs` and `Systems/Recruitment/RecruitmentLockdown.cs` (`ClosesTavernMercenaries`), `Integration/README.md`.
- Add to `LoaBandCommands`: `loa.market [town]`, `loa.market_reroll`.

## Acceptance criteria
- [ ] A town's market lists bands of its culture, more and better in prosperous towns
- [ ] Buying adds the band and takes the gold; sold, over-capacity and too-poor offers are disabled with a reason
- [ ] Offers stay the same within a week and change the next week; they survive save and load
- [ ] Adventurers can't hire tavern mercenaries; with the lockdown or Bands off, vanilla mercenaries are back
- [ ] Unit tests cover offer count, tier cap, eligibility, weighted picks with a seeded `IRandom`, and price
- [ ] Every new string has a `{=loa_...}` id

## Out of scope
Market events, rival buyers, NPC adventurers buying bands, a market screen (a game menu is enough for now).

## In-game check
Its in-game check doc was removed at the 1.0.0 release.