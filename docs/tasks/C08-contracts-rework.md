# C08: rare, need-driven contracts with world effects (task notes)

## Goal

Contracts are rare, so players have a reason to travel. Towns post work they need: order restored, grain brought in, raided villages defended, bandits hunted. Notables and lords both give work. Pay scales with the giver's power or wealth, and finishing a contract changes the world.

## Decisions (user, this task)

- **Rarity:** both at once. Work is posted when a town needs it (a `<Post>` condition) and the daily chance hits. The whole map holds only a few offers.
- **Givers:** notables and lords. The town's lord gives lord work.
- **Pay:** a notable's power or the lord's clan wealth scales it.
- **World effects:** town security and loyalty, the town's food, a village's hearths and militia, the giver's power, and a faction patrol.
- **Icons:** big map icons, kept separate from the nameplate, in the spirit of Crusader Kings 3. These were built as C09 (see `C09-map-icons.md`).

## Game code checked (refs/1.5.7)

- **Settlements:**
  - `Settlement.cs`: `Find`, `Town`, `Village`, `Militia`, `BoundVillages`, `IsRaided`, `IsUnderRaid`, `MapFaction`, `GatePosition`, `OwnerClan`;
  - `Town.cs`: `Security` and `Loyalty`, kept between 0 and 100 by their setters; `Prosperity`; `FoodStocksUpperLimit`;
  - `Fief.cs` (`FoodStocks`) and `Village.cs` (`Hearth`).
- **Heroes and clans:** `Hero.cs` (`IsNotable`, `Power`, `AddPower`, which doesn't stop at 0), `Clan.Gold` and `Clan.Leader`.
- **Parties and factions:** `MobileParty.AllBanditParties` and `Position`, `IFaction.IsAtWarWith` and `Kingdom.All`.
- **Items:** `MBObjectManager.GetObject<ItemObject>`, `ItemRoster.GetItemNumber` and `AddToCounts` on `MobileParty.MainParty.ItemRoster`.
- **Patrols:** the PartySpawner's faction allegiance (C06), which `spawn_patrol` uses.

## How it works

- **Posting:**
  - The daily tick checks every town with no offer.
  - A contract can post there once its `<Post>` condition passes and its chance (default 2% a day) hits.
  - Work the town needs comes first.
  - The map holds one offer per 5 towns (`TownsPerOffer`), and never fewer than 2 (`MinMapOffers`).
  - A town holds one offer at a time, and an offer lapses after 10 days (`OfferDays`).
- **Givers:** `givers="notable lord"` picks a living notable or the town's lord.
- **Pay:** a notable pays `0.6 + power/250`, between 0.6 and 1.8 times the usual. A lord pays `0.8 + clan gold/50000`, between 0.8 and 2 times. The offer tooltip names the reason.
- **Targets:** `target="village"` (the default) or `target="town"`.
- **Deliveries:** `type="deliver" item="item:grain"` and a tier `amount`. The town menu gets **Hand over contract goods**, which takes all the goods in one go.
- **Effects:** `<OnSuccess>` and `<OnFail>` take any effect. The new ones are `change_settlement`, `change_power` and `spawn_patrol`.
- **New conditions:** `settlement_stat`, `villages_raided`, `bandits_near` and `settlement_at_war`.
- **Shipped contracts:** `clear_the_road` (the old one, now rare), `restore_order`, `supply_run`, `defend_villages` and `hunt_bandits`.
- **Console:**
  - `loa.contracts` shows the offers against the map cap, the pay factor and the days left;
  - `loa.contract_needs [town]` says which contracts a town needs and why;
  - `loa.contract_post` runs one day's posting;
  - `loa.contract_board` forces an offer in the player's town.

## Save ids

None are new. Board lines (`B|`) from C07 saves are ignored on load and no longer written.

## Limits and known gaps

- **Faction patrols are missed by the start-up orphan sweep.** Their party ids don't use the `loa_spawn_` prefix. They still expire through their lifetime, 10 days.
- **Effects are set per contract.** They are not scaled by tier.
- **Deliveries are all at once.** There is no partial handover.
- **Changes from the design doc:** C07 built a board of 3 offers per town, reposted every 7 days. That is replaced by the rare, need-driven model above. A comment on the design doc records this.
