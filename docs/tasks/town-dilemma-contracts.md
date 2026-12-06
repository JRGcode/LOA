# Town dilemma contracts

The latest brief approves nine town contracts for the C07 contract board. Their skill checks and consequences use the existing dilemma system. The linked design artifact was unavailable during the previous batch. The brief and the local [contract notes](C07-contracts.md) describe the behavior this extends.

## Implementation plan

- Use the shared `task` contract type for a local dilemma. Reuse the contract owner, event queue, journal and contract payout. Keep queued town dilemmas through saves until the player chooses. No new save keys or IDs are needed.
- Define the nine offers and their branches in XML. Weight each offer toward its camp purposes. Use existing skill, trait, gold, relationship and settlement effects.
- Check posted offers, success, failure, declining, cancellation, save and load, and the events setting. Then validate all content and build the solution.

## In-game checks

1. Enter a town with notables and run `loa.spawn_contract loa:town_locked_granary 1`. Close the console or board. The dilemma should open in that town. Inspect both Charm choices and the option to decline. Verify that neither a party nor a travel target spawns.
2. On success, check denars, Prestige, relation and trait XP against the option and board. On failure, check the listed consequences and the quest result. Decline on a fresh instance and check that no contract payment or relation change occurs.
3. Save after accepting a town job before the dilemma is shown, leave town, and reload. The queued job should still resolve once in the posting town. Check that expiry or cancellation removes its dilemma. Switch off Dilemmas and confirm that town dilemma offers disappear and active town jobs clean up.
4. Use the other IDs in [town-work.xml](../../src/LOA.Content/ModuleData/LOA/contracts/town-work.xml) to check each skill. The Missing Cut needs an eligible criminal giver. In a town with such a giver, compare boards after switching between Freebooter and Brigand. Check Mercenary, Explorer, Scholar and Legitimist boards in towns with lawful givers.

The implementation uses the existing Bannerlord adapters for town access, skill checks, quests and settlement effects. The pinned references for those paths are `MobileParty.cs` (current settlement), `QuestBase.cs` (quest logs and outcomes), and `DefaultSkills.cs` (skill IDs). 
## Verification

The Release build reported zero warnings. All 1,489 tests passed and all 69 XML files validated. Human in-game checks are pending.
