# Artifact weapon families and armour slots

The Artifacts tab has one Weapon slot and five armour slots. Sword, dagger, axe, mace, polearm, bow, crossbow, sling, javelin, throwing axe and throwing knife artifacts can appear in random finds, smith stock and companion commissions. New weapon commissions use the original blade commission's terms. New armour commissions use the torso armour commission's terms. Generated names use a quality prefix, culture adjective, item type and dedication. Named artifacts keep their written names.

The changes follow the user's artifact brief and the C12 task notes. This pass updates artifact data, the existing battle consumers and the Artifacts tab. The save keeps the original slot keys for Head and Torso, with an optional quality field appended to each artifact row. Legacy blades keep their name, durability, history and general bonuses. Their old weapon rolls are converted to the item's family and duplicate effects keep the strongest value.

## Bannerlord 1.5.7 references

- `TaleWorlds.Core/WeaponClass.cs` and `WeaponComponentData.cs` define weapon classes and their associated skills, including Throwing as the skill for javelins, thrown axes, throwing knives and slings.
- `TaleWorlds.Core/DefaultSkills.cs` supplies the names shown on the character sheet. Skill tooltips use One Handed for daggers, One Handed or Two Handed for swords, axes and maces, Polearm for spear and lance use, and Bow or Crossbow for the corresponding ranged family. They name Throwing for all four throwing families. `WeaponClass.Pick` has no relevant skill in 1.5.7.
- `TaleWorlds.Core/EquipmentIndex.cs` defines the five armour equipment positions.
- `TaleWorlds.MountAndBlade/Agent.cs` maps head, torso, arm and leg armour to hit locations. Shoulder hits use torso armour.
- `TaleWorlds.MountAndBlade/MissionCombatMechanicsHelper.cs`, `AttackInformation.cs` and `ComponentInterfaces/AgentApplyDamageModel.cs` define how missile records and attack modifiers reach damage.
- `SandBox.GameComponents/SandboxAgentStatCalculateModel.cs` resets armour values on each human stat update and reads effective skill through its own method. The existing effective-skill postfix adds the artifact points. The existing wrapped models apply damage, handling and armour.

## Icon art

The built-in ImageGen tool generated transparent inventory objects with the full silhouette visible, diagonal framing for long items, worn materials and restrained amber highlights. The Common silver-grey medallion uses the existing Blade rim, and the Sword type uses the original Blade art. The new icons are 96 × 96 RGBA PNGs in `src/LOA.Core/_Module/LoaArt/artifact`. The existing quality overlays provide the Masterwork, Famed and Illustrious rings.

The equipment panel uses a separate transparent ImageGen silhouette of a standing medieval traveler with a muted bronze outline. Edit the image under **Artifacts → Equipment silhouettes** in LOA Editor or set `art` on `ArtifactEquipment` in XML. The Gauntlet layout uses the same fixed-position list binding pattern as `LoaContractMapIcons.xml`.

Company bonuses join the existing troop combat bonus stack. The played-battle model supplies the attack's weapon family. The 1.5.7 `SandboxAgentStatCalculateModel.InitializeMissionEquipment`, `Agent.Build` and `MissionEquipment.SetAmountOfSlot` were checked for spawn timing and ammunition-capacity updates. Company ammunition adds once per spawning troop to an eligible carried stack.

## In-game check

1. In a campaign, grant `loa:blade_illustrious`, `loa:steppe_bow` and `loa:javelin_illustrious` with `loa.give_artifact`. Check the icons, modular names on the generated items and weapon-family labels in each tooltip.
2. Equip each in turn and run `loa.bonuses`. Each one replaces the previous weapon artifact. The Steppe Bow contributes +10 effective Bow skill under its own name. In a battle with a bow and a javelin, switch between the two and compare handling with and without the matching artifact.
3. Give yourself `loa:helm_illustrious`, `loa:wolfskin_mantle`, `loa:armour_illustrious`, `loa:arm_guards_illustrious` and `loa:leg_guards_illustrious`. Equip all five alongside a weapon artifact. The mantle adds +8 body armour. Check that the corresponding armour and combat bonuses show with their own sources in `loa.bonuses`.
4. At a town smith, open the artifact purchase offers and inspect their bonus tooltips. With an eligible companion, run `loa.commission_offer loa:commission_bow` and look for the bow request on the Artifacts tab.
5. Save and reload, compare names and equipped slots, and then turn off Artifacts in MCM. Check that the artifact bonuses disappear and come back when Artifacts is enabled.
6. Load a save that already owns a mixed-bonus blade. Check that the original name and durability are present and that the weapon bonuses now apply to swords.
7. Grant five trinkets with `loa.give_artifact loa:charm_common`. Equip four, then select the fifth in storage and click a numbered trinket tile. Check that only the clicked trinket goes back into storage and that the four positions survive save and reload.
8. Run `loa.add_modifier troop_archers_ammunition 5`, `loa.add_modifier troop_archers_bow_damage 25%` and `loa.add_modifier troop_cavalry_polearm_damage 25%`. Compare a played battle with these modifiers against a run after `loa.remove_modifiers`. Check the archer's quiver at spawn and compare clean hits from a foot archer using a bow and a cavalry troop using a polearm. Switch to an unmatched weapon for the same troop, or have an enemy use that weapon, and check that the corresponding company bonus is absent.
9. Grant throwing axe artifacts with `loa.give_artifact loa:throwing_axe_illustrious` until one rolls effective skill. Its tooltip names Throwing and specifies throwing axes. Equip that artifact and compare handling with a throwing axe and a javelin in battle. The skill bonus applies while wielding the throwing axe.
