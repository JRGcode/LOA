# Task: C01 Bands

Roadmap phase 2, Core loop. Follows the Foundation phase (F01–F06). C02 (mercenary market) builds on it and lands in the same change.

## Goal
The player's troops come in **bands**: named groups of one troop type with a full size. LOA tracks which bands the party holds, refills them in towns for gold, and disbands a band once all its men are lost. A content pack defines band templates in XML, and `loa.give_band` reaches any of them.

## Design
"Troops and rewards" → Unit acquisition (bands bought with gold and refilled in towns, CK3's men-at-arms) and the reward table's "Band" row.

Decisions made here, each left as a comment on the design doc:
- **A band is bookkeeping over the vanilla roster.** The men stay ordinary troops in `MobileParty.MainParty.MemberRoster`, so battles, wages, upgrades, the party screen and overhaul troop trees all work unchanged. LOA keeps a ledger of bands and reconciles it with the roster: each troop type's count is handed out to that type's bands in order, and the rest show as unbanded.
- **Capacity:** 3 bands, plus the flat `roster_capacity` modifier (camp upgrades and Paths raise it later). Buying past capacity is blocked; rewards and the console can go over it, with a warning.
- **Refill:** in a town, through the market menu. Each missing man costs the game's own recruit price for that troop (`PartyWageModel.GetTroopRecruitmentCost`) times `1 + band_refill_cost`.
- **Empty bands are disbanded** at the daily tick, with a message.
- **One switch:** "Bands and mercenary market" covers C01 and C02.

## Game code checked (refs/1.5.7)
- `TaleWorlds.CampaignSystem.Roster/TroopRoster.cs`: `AddToCounts`, `GetElementNumber`, `GetTroopRoster` (each `TroopRosterElement` has `Character`, `Number` including wounded, `WoundedNumber`), `RemoveTroop`, `TotalManCount`.
- `TaleWorlds.CampaignSystem/CharacterObject.cs`: `Find`, `Tier`, `Culture`, `IsHero`, `UpgradeTargets`.
- `ComponentInterfaces/PartyWageModel.cs`: `GetTroopRecruitmentCost(troop, buyerHero, withoutItemCost)` returns an `ExplainedNumber`.
- `Actions/GiveGoldAction.cs`: `ApplyBetweenCharacters(null, Hero.MainHero, -cost)`.
- `Party/PartyScreenLogic.cs`: XP upgrades don't go through a model LOA can veto, so a band's men can still be upgraded into another type. Out of scope here (Known limits).
- Save pattern: `SaveableTypeDefiner`, `[SaveableField]`, `CampaignBehaviorBase.SyncData` as in F04.

## Files
- Add: `Services/Content/BandTemplate.cs`, `BandDefinitions.cs` (the `<Bands>` XML reader), and a `Bands` registry on `ContentSet`; troop ids checked after load through an `ITroopCatalog`.
- Add: `Systems/Bands/Band.cs`, `BandLedger.cs` (add, remove, reconcile with roster counts), `BandService.cs` (capacity, refill cost, give and dismiss), `ITroopWorld.cs`.
- Add: `Systems/Bands/BandsBehavior.cs`: saves the ledger, daily tick, the town menus (shared with C02).
- Add: `State/SavedBand.cs` (class id 2) and `Adapters/CampaignTroops.cs` (the game side of `ITroopWorld`).
- Add: `Integration/Console/LoaBandCommands.cs`: `loa.bands`, `loa.give_band <id> [count]`, `loa.dismiss_band <n>`, `loa.refill_bands`.
- Add: `schemas/Bands.xsd` and `src/LOA.Content/ModuleData/LOA/bands/*.xml` (starter bands for the six cultures, `setting="calradia"`).
- Change: `LoaServices`, `SubModule`, `ContentLoader`, `ContentStartup`, `LoaSaveDefiner`, `StatKeys`, the settings classes, `State/SaveIds.md`, `schemas/README.md`.

## Acceptance criteria
- [ ] Band templates load from XML, with bad troop ids logged with file and line and skipped
- [ ] `loa.give_band` adds a band's men to the party, `loa.bands` lists bands with current/full size
- [ ] Losing men shrinks the band; an empty band is disbanded with a message
- [ ] Refilling charges the recruit price per man, and the cost modifier shows in its tooltip
- [ ] Bands survive save and load; an older save loads with no bands
- [ ] Unit tests cover the ledger, reconcile, capacity and refill cost
- [ ] The switch off leaves vanilla behaviour

## Out of scope
Party size limit, band captains, camp purpose, provisions, blocking XP upgrades, a `give_band` effect for events (comes with the rewards phase).

## In-game check
Its in-game check doc was removed at the 1.0.0 release.