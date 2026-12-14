# Task: Gear rewards

## What landed
- Reward kinds `gear` (random piece of a slot and tier) and `item` (a named game item).
- Effect `give_gear gear="..." tier="..."` for events and dilemmas.
- Tables `loa:gear_1` to `loa:gear_5` (tier 2 to 6 gear), offered by the bandit-fighting contracts at the matching contract level. The board states the pick and its tier.
- Four road dilemmas in `events/gear_finds.xml`.
- LOAEditor: schemas synced, `give_gear` described and added to the quick effects.

This changes the batch 2 rule that LOA's contracts name no reward table: they now name gear tables only, and the board says so.

## Checked in refs/1.5.7
`TaleWorlds.Core/ItemObject.cs`: `ItemType`, `Tier`, `NotMerchandise`, `IsCraftedByPlayer`, `IsUniqueItem`, `MultiplayerItem`.

## Save ids
None. A waiting pick stores the reward kind by name and the item id.

## In-game check
1. Take "Clear the road" at one star. The board says "Your choice of one of three pieces of tier 2 gear".
2. Beat both bands. A pick of three named items appears; choose one and find it in the inventory.
3. `loa.fire_event loa:gear_find_broken_wagon`, cut the ropes and pass the check: a tier 3 weapon arrives with a message.
4. Look over what is offered for anything that shouldn't be a reward (quest or test items).
5. Save with a pick waiting, load, and take it.
