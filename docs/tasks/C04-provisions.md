# C04: provisions at camp (task notes)

## Goal

Adventurers live on a provisions stockpile instead of food items and troop wages. Provisions are bought in towns and used up on the march, by distance, ground and party size. At zero, men starve. Bands can be refilled with provisions as well as gold.

## Decisions (user, this task)

- **Full loop:**
  - a stockpile;
  - buying in towns;
  - an hourly travel cost;
  - starvation at zero, which kills troops only for now;
  - refills paid in provisions.
- **Replace vanilla food:** the party eats no food items. Its food is pooled into provisions once.
- **Refill price by tier and company:** provisions per man by tier, times missing men, times the company factor, then `band_refill_cost`.
- **No troop wages in adventurer mode,** in this task, behind an MCM switch.
- **Bandits** go with the Contracts phase. See the design doc.

## Game code checked (refs/1.5.7)

- **Food:**
  - `MobilePartyFoodConsumptionModel` and `FoodConsumptionBehavior.DailyTickParty`, which only eats when `DoesPartyConsumeFood` is true;
  - `PartyBase.RemainingFoodPercentage` and `IsStarving`.
- **Wages:** `PartyWageModel`, and `MobileParty.TotalWage` and `TotalWageExplained`.
- **Morale:**
  - `PartyMoraleModel`;
  - `DefaultPartyMoraleModel`: `CalculateFoodVarietyMoraleBonus`, and starvation −30.
- **Terrain:**
  - `IMapScene.GetFaceTerrainType`;
  - `MobileParty.CurrentNavigationFace` and `IsCurrentlyAtSea`;
  - `TaleWorlds.Core.TerrainType`.
- **Items and buying:**
  - `ItemRoster` (the indexer, `AddToCounts(EquipmentElement, int)`, `FoodVariety`);
  - `ItemObject.IsFood`;
  - `DefaultItems.Grain`, `Town.GetItemPrice`;
  - `GiveGoldAction.ApplyForCharacterToSettlement`.
- **Town menu:** the "town" menu (`PlayerTownVisitCampaignBehavior`) and `GameMenuOption.LeaveType.Trade`.
- **Map bar:**
  - `MapInfoVM._foodInfo` and `UpdatePlayerInfo`;
  - `MapInfoItemVM`;
  - `CampaignUIHelper.GetPartyFoodTooltip`.

## Files

- **Logic** (`Systems/Provisions`):
  - `ProvisionRules`, `ProvisionStore`, `ProvisionService`: no game code, unit tested.
  - `ProvisionTexts`.
  - `ProvisionsBehavior`: save, hourly and daily ticks, town buying.
- **Bands:** `BandService` gains `RefillPayment` and provisions quotes. `CampMenu` gains a provisions header line and refill option. `BandTexts` gains the provisions price label and failures.
- **Adapter:** `Adapters/CampaignProvisions`, for ground, food items, grain price and paying the town.
- **Models** (`Integration/Models`), each wrapping BaseModel: `LoaFoodConsumptionModel`, `LoaPartyWageModel`, `LoaPartyMoraleModel`.
- **Gate:** `Integration/Upkeep` answers whether provisions or no-wages apply: the main party only, an adventurer clan, and the switch on.
- **Patches** (`Integration/Patches`): `LoaPatches`, `MapFoodInfoPatch`, `PartyFoodTooltipPatch`. Both are postfixes, with written reasons and start-up checks.
- **Console:** `Integration/Console/LoaProvisionCommands`: `loa.provisions`, `loa.give_provisions <n>`, `loa.set_provisions <n>`.
- **Settings:** `ProvisionsEnabled` and `AdventurerWagesOff`, in a new MCM group, Upkeep.
- **Stat keys:**
  - `provisions_use`, `provisions_capacity` and `provisions_terrain_cost`;
  - `provisions_terrain_cost` scales only the part of a ground's cost above 1.

## Save data

- No new save ids.
- New behaviour keys: `loa_provisions` (float) and `loa_provisions_converted` (bool), recorded in `State/SaveIds.md`.
- Old saves load with an empty stockpile, and food is pooled on the first hour.

## Where the code differs from the design

- The provisions refill price per man rises steeply with tier: 1, 2, 4, 8, 15, 30. Mounted men cost ×1.5. This follows the shape of vanilla recruit prices.
- The ground table lives in C#, in the adapter, and is not yet content XML.
- The map bar needs two Harmony postfixes. No model or event feeds it.
- Wages are removed for the player's own party only. The party screen still lists per-troop wages, because `GetCharacterWage` is left alone.
- Food bought after the one-time pooling sits unused in the inventory.

## Not done (later tasks)

- Starvation effects beyond deaths: desertion, morale events.
- Dilemmas from travel.
- Removing bandits (the Contracts phase).
- Gauntlet camp UI.
