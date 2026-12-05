# Vanilla incidents and band troops, and artifact names in tooltips (task notes)

## Goal

Two bugs the tester found:

1. A vanilla map incident downgraded one of the player's troops while bands shaped the party. While bands shape the party (an adventurer clan with Bands on), vanilla incidents must not change the troops. The incidents themselves stay the same: same text, options, conditions and hints. Only their troop effects do nothing.
2. In Varek's oath event (`loa:varek_sworn_oath`), an option's tooltip said "Gain loa:charm_masterwork" instead of a name.

## Game code checked

- `refs/1.5.7/TaleWorlds.CampaignSystem/TaleWorlds.CampaignSystem.Incidents/IncidentEffect.cs`: private `_condition`, `_consequence`, `_hint`, `ChanceToOccur` and `WithChance`. `Consequence()` rolls the chance, then runs `_consequence`.
- `.../TaleWorlds.CampaignSystem.Incidents/CampaignIncidentEffects.cs`: every static factory. These change the main party's troop numbers or tiers:
  - `KillTroopsRandomlyOrderedByTier`, `KillTroopsRandomly`, `KillTroopsRandomlyByChance` and `KillTroop`
  - `ChangeTroopAmount`, which adds or removes troops
  - both `UpgradeTroop` overloads
  - `DemoteTroopsRandomlyWithPredicate` (the bug)
  - both `WoundTroopsRandomlyWithChanceOfDeath` overloads
- `.../TaleWorlds.CampaignSystem.CampaignBehaviors/IncidentsCampaignBehaviour.cs`: the incidents. Its Custom effects change garrisons, bandit parties and prisoners, never the player's member roster. `Group` and `Select` run their inner effects, so the wrapped inner effects still apply.
- `.../Incidents/IncidentManager.cs`, `GameState/MapState.cs` and `Campaign.cs`: an incident is queued by setting `MapState.NextIncident`. The campaign tick then opens it if `CanIncidentBeInvoked()` still holds.

Effects left alone, because they change no troop's number or tier:
- plain wound and heal effects
- prisoner effects
- party XP (`PartyScreenGuard` already stops upgrades while bands shape the party)

## What changed

| Change | Files |
| --- | --- |
| Harmony postfixes on the troop factories listed above. Each replaces the returned effect with one that keeps the original's condition, hint and chance. While `Upkeep.BandsShapePlayer()` is true, its consequence skips the original and reports "Your bands hold their ranks: the company's troops are unchanged." Otherwise it runs the original. No original method is skipped. | `Integration/Patches/IncidentTroopEffectsPatch.cs`, `IncidentTroopGuard.cs`, `LoaPatches.cs` |
| Start-up check: each factory is found by name and exact parameter types, and so are IncidentEffect's private fields. Anything missing is logged and that part stays off. The log line says how many of the 10 were patched. | same |
| `loa.fire_incident <id>` queues a vanilla incident on the map. With no id, it lists the incidents that can open here and now. | `Integration/Console/LoaIncidentCommands.cs` |
| `@artifact:` values in effect and condition tooltips use `ArtifactTexts.TemplateName`, so a tiered template with no name of its own reads "a masterwork charm". | `UI/Events/ScriptLineText.cs` |
| Tests for the guard: held, not held, and no original | `tests/LOA.Tests/IncidentTroopGuardTests.cs` |

New text id: `loa_incident_bands_hold`. No save ids. No settings: the guard follows the Bands switch, so with Bands off, incidents work as vanilla wrote them.

## Notes

- The guard holds the whole effect, including the wound part of the "wound with a chance of death" effects. That is the plain reading of "the effect doesn't apply".
- The option's hint still names the vanilla effect, such as "3 Imperial Legionaries are demoted". Only the result changes, to the held line. This keeps the event unchanged, as asked.
- The wrapped effect calls the original's consequence directly, so the chance is rolled once, not twice.
- The patch is postfix-only, so it needs no compatibility-table note in the design doc. A mod that adds its own incident effects with code of its own, not through these factories, is not covered.
