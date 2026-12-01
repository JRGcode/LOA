# Personal stats on artifacts (task notes)

## Goal

Artifacts that belong to the player as a fighter (helms, armour, blades, charms) can also make the player hero stronger, not only the company. Modders give any artifact these stats in XML.

## Design

- Troops and rewards → Artifacts. The design's example rolls include "Leadership XP +10%", a personal stat.
- Asked for by the user after C12: personal stats on armour and weapons.

## Game code checked (refs/1.5.7)

- `ComponentInterfaces/CharacterStatsModel.cs` and `GameComponents/DefaultCharacterStatsModel.cs`. `MaxHitpoints` starts at 100 and adds perks. `CharacterObject.MaxHitPoints` and `MaxHitPointsExplanation` (the character screen's tooltip) read it, and so do battles.
- `ComponentInterfaces/GenericXpModel.cs`, `GameComponents/DefaultGenericXpModel.cs` and `HeroDeveloper.AddSkillXp`. The multiplier applies to raw experience before the focus factor, so a hero past their learning limit still learns nothing.
- `CharacterDevelopmentModel.CalculateLearningRate` was the other way to raise skill experience, and the only way to raise a single skill. It was not used: it gets the hero's attributes, not the hero, and the character screen passes it a copy, so LOA couldn't tell the player apart there or show the bonus in that tooltip.

## As built

- Two new stats:
  - `hero_hit_points` (flat), read by `LoaCharacterStatsModel`;
  - `hero_skill_xp` (percent, every skill), read by `LoaGenericXpModel`.
- Both apply to the player hero only, and both models wrap the model registered before LOA.
- New rolls:
  - helms: `hero_hit_points` 3 to 6;
  - armour: `hero_hit_points` 5 to 10;
  - blades: `hero_skill_xp` 5% to 10%;
  - charms: `hero_skill_xp` 4% to 8%.
- Rolls scale with rarity as the others do. Each type's other rolls are unchanged, so a common artifact has a one in five chance of the personal stat.
- The Wolfskin Mantle gains +10 hit points and Tyal's Due gains +10% skill experience.
- Map speed was already a roll (`party_speed`, on charms and standards) and is unchanged.

## Save keys

None. Artifact bonuses already save with their artifact.

## Console

`loa.give_artifact loa:wolfskin_mantle` or `loa:varek_axe`, then equip it on the Artifacts tab. `loa.bonuses` lists `hero_hit_points` and `hero_skill_xp` with the artifact's name.

## Tests

`ArtifactTests.HelmsArmourBladesAndCharmsCanRollPersonalStatsThatReachTheHero`: the right types carry the rolls, equipped uniques put both stats in the modifier service under their own names, and rolled hit points are whole numbers of at least 1.

## Differences from the design

- Skill experience is raised for every skill at once. A single skill ("Leadership XP +10%") needs the learning-rate model, which can't tell the player apart (see above).
- Skill experience shows no line in the game's own tooltips, as the game has none for this multiplier.
- Damage and armour in battle are not covered. They need mission-side models, a bigger job.
