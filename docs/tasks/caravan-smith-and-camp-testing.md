# Caravan, smith and camp checks

## Caravan raider pursuit

1. In a town, run `loa.spawn_contract loa:escort_caravan 1`. Ride out with the caravan and advance campaign days until caravan raiders appear.
2. Check that the raiders spawn near the caravan and pursue it. The raiders' speed breakdown should show **Pursuing a caravan** with a 50% bonus. Save and reload during the pursuit and check their target again.
3. Intercept the raiders before they reach the caravan, then ride with the caravan to its destination. Check that the contract can be completed and its parties are removed. Compare a transport contract, where raiders should still pursue the player.

## Caravan troops

Inspect the newly spawned caravan's roster on the map. Its troops should come from the origin town's land caravan template. Repeat in a town of a different culture.

## Artifact commissions

Enter a town that allows entry to the smithy. Choose **Commission an Artifact** from the Major Decisions list, or run `loa.take_decision loa:commission_artifact`. Inspect the names, rarities, prices and bonus tooltips for all three artifacts. Buy one and compare the amount paid and the stored artifact in the Artifacts tab. Repeat with insufficient gold and choose **Leave**. Check availability outside towns, in a town where the smithy is blocked, and with Artifacts or Dilemmas switched off. Per offer, the configured odds are 88% Common, 10% Famed and 2% Masterwork. The purchase price is 150% of the town resale quote, rounded up.

## The Wrong Seal

Start several fresh criminal contracts with `loa.spawn_contract loa:smuggle_goods 1`, `loa.spawn_contract loa:gang_war 1` or `loa.spawn_contract loa:spirit_away 1`. Complete or cancel each before repeating, using `loa.contracts` for the active id and `loa.contract_end <id> cancel` if needed. Let the dilemma display before ending its contract. It has one 25% chance per acceptance. Other contract challenges should retain their previous frequency.

## Band bonuses

With archer and horse archer bands in camp, enable company-wide bonuses and two horse archer damage bonuses of +10% and +8%. The horse archers should show a single +18% horse archer damage row, with both sources on hover. The archer list should have no bonuses unless a source affects archers or their veteran class.

## Contract selection by camp purpose

With the **Mercenary** purpose, run `loa.contract_board` repeatedly in a town and record how often combat jobs appear. Repeat with **Freebooter** and track criminal jobs. Compare multiple daily refreshes with `loa.contract_post`, which uses the regular posting rules. Use towns with eligible givers for both types of work.

## Pinned game references

Bannerlord 1.5.7 sources checked include `CaravanHelper.cs`, `CultureObject.cs`, `PartyTemplateObject.cs`, `CaravanAmbushIssueBehavior.cs`, `SetPartyAiAction.cs`, `MobileParty.cs`, `PlayerTownVisitCampaignBehavior.cs`, `DefaultSettlementAccessModel.cs` and `CharacterObject.cs`. Human in-game checks are pending.
