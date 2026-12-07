# Stealth contracts, War Sails and starting funds

## Human test

1. Load a save with an orphaned commission request and open Camp â†’ Artifacts. Check that the request has disappeared. Speak to a real tavern wanderer to check that an eligible request uses their display name. Check that an active party companion can still lead an expedition.
2. Enter a town with an unmet wanderer and a spare companion slot. Let the Terms at the Tavern event roll and verify that the wanderer has a standing 3D model beside the player.
3. Start `loa.spawn_contract loa:village_hostage 3` from a town with a criminal patron. Enter the target village and speak to the villagers in the dilemma. Select Sneak into the villa in the village menu. Test slipping past a guard, a stealth takedown, freeing the hostage, and using the marked exit. Repeat and leave before freeing the hostage, or raise the alarm to test failure. The scene uses the installed StoryMode tutorial villa and requires its content.
4. Start `loa.spawn_contract loa:keep_prison_break 4` in a town with a nearby keep or town dungeon holding a hero. Check the named prisoner in the journal and choose that prisoner in the native Stage a Prison Break menu. Verify that actual escape pays and that ransom or release by another party cancels.
5. With War Sails, check a port board near a native pirate crew. Verify that a bounty is blocked without a ship, can be accepted with one, and tracks the target until defeated. Sail for several days and check that sea events pause once ashore. Repeat with War Sails disabled and verify that pirate bounties and sea events are absent.
6. Check a 3-, 4- and 5-star contract reward panel. The artifact roll rises from 25% to 40% to 55%, and the conditional famed and masterwork odds also rise.
7. In the custom character creator, add 10,000 denars and check that two points are deducted. Reduce the amount and check that the points return. Finish creation and check the actual purse.

## Pinned game references

Bannerlord 1.5.7 references checked include `StoryModeMissions.cs`, `SneakIntoTheVillaMissionController.cs`, `VillagersInNeed.cs`, `PrisonBreakCampaignBehavior.cs`, `PrisonBreakMissionController.cs`, `EndCaptivityAction.cs`, `Mission.cs`, `PassageUsePoint.cs`, `SandBoxHelpers.cs`, `BehaviorSets.cs`, `MobileParty.cs`, `ModuleHelper.cs`, `LocationComplex.cs`, `HeroViewModel.cs`, and `CharacterViewModel.cs`.

The new events and contract cards use existing raid, coastal travel and bounty art. The villa uses the installed gameâ€™s original scene.
