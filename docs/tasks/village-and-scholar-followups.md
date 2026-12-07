# Scholar receipts and village contracts

1. Complete a scholar tour on time, then repeat with an exceptional return. Confirm the dilemma identifies the artifact, rarity and bonuses. Acknowledge it and check Camp → Artifacts for one copy. Save and reload before acknowledgement if another window delays the dilemma.
2. Run `loa.spawn_contract loa:stop_village_raid 3` from a town with a bound village. Check for the native raid encounter at the village, join its defenders, and win. Repeat at tiers one and five to compare the enemy count. Leave a raid alone to confirm that native looting fails the quest even before its deadline. Load an older save with an active defence contract and check that its raiders join a native raid.
3. In Galend, run `loa.spawn_contract loa:village_hostage 3`. Enter the target village, resolve the clue, and select Sneak into the villa. Check the original tutorial scene in both a StoryMode campaign and a campaign without the tutorial's captive or outfit in memory.

Pinned 1.5.7 references checked include `RaidEventComponent.cs`, `MapEvent.cs`, `DefaultEncounterModel.cs`, `CultureObject.cs`, `SneakIntoTheVillaMissionController.cs`, and `VillagersInNeed.cs`.
