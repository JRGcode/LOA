# Bands, commissions, artifact bonuses and settlement contracts

## In-game check

- Open Camp → Bands and click a troop thumbnail. Check that the Encyclopedia shows that unit and its upgrade tree. Close it and check the Bands menu still responds.
- In a town with a smith, take each commission decision. Check that its cooldown is one campaign day and survives save and load.
- From the same town, compare separate runs of `loa.spawn_contract loa:escort_caravan 1` and `loa.spawn_contract loa:escort_caravan 3`. Use a town with multiple land destinations. Compare route length, time allowed and raider strength. Check that raid parties still pursue the caravan.
- Compare `loa.spawn_contract loa:smuggle_goods 1` and `loa.spawn_contract loa:smuggle_goods 3` in a town with a criminal giver. Check the crime rating increases by 5 and 15, respectively.
- Browse the Purpose tab and compare contract postings over several days as a Scholar and as a Mercenary. Confirm that each favors its advertised jobs and both can still see eligible work outside those preferences.
- Spawn `loa:town_counterfeit_weights`, `loa:castle_gate_counterweight`, and `loa:village_spoiled_seed` as contracts from a town with suitable destinations and givers. Confirm that each dilemma opens at the quest destination. Test the skill check and paid option in separate runs, and decline once to check that no payment or contract reward is processed.
- Browse newly generated weapons, helms, and armour for personal combat bonuses. Equip an artifact with a weapon speed or damage bonus and compare the affected weapon in a field battle before and after equipping it.

## Pinned reference

The troop link uses `CharacterObject.cs`, `EncyclopediaManager.cs` and `EncyclopediaUnitPageVM.cs`. Castle selection uses `Settlement.cs`. Combat properties and damage use `SandboxAgentStatCalculateModel.cs`, `SandboxAgentApplyDamageModel.cs`, `AttackInformation.cs` and `DefaultSkillEffects.cs` from `refs/1.5.7`.
