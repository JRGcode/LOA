# Task: C03 Camp recruitment

Roadmap phase 2, Core loop. Replaces the C02 town market, from the C01 + C02 in-game test.

## Goal
The player recruits and refills bands from a camp menu, anywhere on the map, CK3 men-at-arms style. Their own culture's bands of tiers 2 to 5 are always open. Other bands, such as a tier 6 band or another culture's band, open when an event or dilemma unlocks them. A band stays in the company, even with no men left, until the player disbands it.

## Design
"Troops and rewards" → Unit acquisition → Recruiting from the camp (rewritten for this task).

Decisions made with the user:
- **The town market is removed.** The tavern stays closed for adventurers, and the mercenary leader now points the player to the camp.
- **Own culture, tiers 2 to 5, all at once.** A band can be recruited if its template has `recruitable="true"` (the default) and its culture matches the hero's: the troop's own culture, the template's `cultures` list, or `any`. Tier 6 bands are `recruitable="false"`.
- **Unlocks.** The `unlock_band` effect adds a template to the player's unlocked list, and the `band_unlocked` condition checks it. An unlocked band can be recruited whatever its culture or `recruitable` flag. The list is saved.
- **Price.** Recruit price per man × men × company factor, then `band_recruit_cost` modifiers. Refills work the same way, with `band_refill_cost`. Discounts stop at half price.
- **Company factor:** 1 + 0.10 for each band beyond the first + 0.005 for each man of full size. Recruiting counts the company with the new band in it, so disbanding and re-recruiting is never cheaper than refilling.
- **Refills are in gold for now.** The provisions option comes with provisions (C04).
- **Empty bands keep their slot.** No daily disband. Band numbers close up to 1..n when a band leaves.

## Game code checked (refs/1.5.7)
- `GameMenus/GameMenu.cs`: `ActivateGameMenu`, `SwitchToMenu`, `ExitToLast`. `CampaignBehaviors/BattleWreckageCampaignBehavior.cs` opens a menu from the map and leaves with `ExitToLast`.
- `TaleWorlds.Core/MultiSelectionInquiryData.cs`, `InquiryElement.cs` (identifier, title, image, isEnabled, hint), `MBInformationManager.ShowMultiSelectionInquiry`, `InformationManager.ShowInquiry` with `InquiryData`.
- `SandBox.View/Map/MapScreen.cs`: `MapScreen.Instance`, `IsInMenu`, `SceneLayer`. `TaleWorlds.ScreenSystem/ScreenManager.FocusedLayer`, `TaleWorlds.InputSystem/IInputContext.IsKeyReleased`. No map hotkey uses X.

## Files
- Remove: `Systems/Bands/MarketBoard.cs`, `MarketRules.cs`, `MarketService.cs`, `tests/LOA.Tests/MarketTests.cs`, and `loa.market` and `loa.market_reroll`.
- Keep, retired: `State/SavedMarketOffer.cs`, which stays registered as class 3 so C02 saves load. The `loa_market_offers` key is no longer synced, so old offers are never read.
- Add: `Systems/Bands/CampRecruitment.cs` (the list, prices and recruiting), `State/BandUnlocks.cs`, `Systems/Bands/BandScripts.cs` (`unlock_band`, `band_unlocked`), `Systems/Bands/CampMenu.cs` (the `loa_camp` menu), `Integration/CampHotkey.cs` (the X hotkey, ticked from `SubModule.OnApplicationTick`).
- Change: `Band`, `BandLedger`, `BandService`, `BandsBehavior`, `BandTexts`, `PriceQuote`, `StatKeys`, `BandTemplate`, `BandDefinitions`, `Bands.xsd`, `shared/Scripting.xsd`, the 6 shipped band files, `LoaServices`, `ScriptContext`, `LoaBandCommands`, `SubModule`, the MCM switch text.

## Acceptance criteria
- [ ] The camp menu lists the hero's culture's tier 2 to 5 bands, plus unlocked ones, each with a price tooltip
- [ ] Recruiting takes the gold and adds the band. A full company or too little gold greys out the choice with a reason
- [ ] Refills work anywhere and cost more the bigger the company
- [ ] Empty bands stay until disbanded from the camp, and numbers close up
- [ ] `unlock_band` and `band_unlocked` have unit tests and schema entries. Unlocks survive save and load
- [ ] C02 saves still load
- [ ] Console: `loa.camp`, `loa.recruitable`, `loa.recruit_band <id>`, `loa.unlock_band [id]`, `loa.lock_band <id>`

## Out of scope
Provisions and paying in provisions (C04), the Camp system's buildings and purposes, and the Gauntlet camp screen.

## In-game check
Its in-game check doc was removed at the 1.0.0 release.