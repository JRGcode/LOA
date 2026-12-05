# Task: F02 Modifier service and party speed

Roadmap phase 1, Foundation. F01 was the solution scaffold. This is the first slice of the phase's own work.

## Goal
Any LOA source can add a bonus to a stat. The bonus changes the game's number and shows in the vanilla tooltip with its source name. First consumer: the player party's map speed.

## Design
[The bonus stack](https://claude.ai/artifact/3ovgWHk3h7XPifHwYzPm6k) (tab "Troops and rewards"), and the Modifier service row in "Architecture and modding → Shared services". Foundation's "done when" includes *a test modifier shows in a vanilla tooltip*.

Decisions made for this task (comment left on the design doc for the first one):
- **Caps apply to LOA's own percent total for a stat,** not to the whole vanilla number. `party_speed` is capped at +40%. Anything above the cap shows as a negative "LOA bonus cap" tooltip line.
- Percent values are stored as fractions (0.10 = +10%) to match `ExplainedNumber.AddFactor`.
- Modifiers apply to the player party only (phase 1 is player-only). Owners come with NPC adventurers.
- Modifiers are not saved yet. Saving lands with the adventurer-state slice, so a console-added modifier is gone after a load.
- Stat caps live in C# (`StatCatalog`) until the content-pack loader exists. Then they move to XML.

## Game code checked (refs/1.5.7)
- `ComponentInterfaces/PartySpeedModel.cs`: abstract members. It is an `MBGameModel<PartySpeedModel>` with `BaseModel`.
- `CampaignGameStarter.AddModel<T>(MBGameModel<T>)` sets `BaseModel` to the last registered model, and `GameModelsManager.GetGameModel<T>` uses the last one registered. So LOA wraps whatever was registered before it.
- `ExplainedNumber`: `Add` goes to the base, `AddFactor` sums into `SumOfFactors`, and the result is `base × (1 + factors)`. That matches the design's rule: flat first, then percents summed and applied once.
- `MobileParty.SpeedExplained` (the tooltip) calls `CalculateBaseSpeed(includeDescriptions: true)` and then `CalculateFinalSpeed`.
- `CommandLineFunctionality.CollectCommandLineFunctions` finds static `string F(List<string>)` methods with `[CommandLineArgumentFunction(name, group)]` in any assembly that references TaleWorlds.Library. The command is `group.name`.
- `CampaignTime.Now.ToDays` gives the clock for end dates.

## Files
- Add: `src/LOA.Core/Services/Modifiers/`: `Modifier`, `ModifierKind`, `StatKeys`, `StatCatalog`, `ModifierService`, `StatBreakdown`, `ModifierCommand` (console argument parsing)
- Add: `src/LOA.Core/Services/IGameClock.cs`, `src/LOA.Core/Adapters/CampaignClock.cs`
- Add: `src/LOA.Core/Integration/Models/LoaPartySpeedModel.cs`, `src/LOA.Core/Integration/Console/LoaModifierCommands.cs`
- Change: `LoaServices` (adds `Modifiers` and `Clock`), `SubModule` (registers the model, logs a line when the campaign starts)
- Don't touch: save definer, save ids, content XML

## Acceptance criteria
- [x] Flat values add first, percents sum and apply once, the cap clips LOA's percent total, and expired modifiers drop out
- [x] Re-adding the same source and stat replaces the old value instead of stacking
- [x] The vanilla speed tooltip lists each LOA modifier by source name
- [x] The model delegates everything else to `BaseModel` and never throws into the game
- [x] Unit tests cover the service and the console argument parser
- [x] Console commands `loa.add_modifier`, `loa.remove_modifiers` and `loa.bonuses` reach it

## Out of scope
Saving, XML stat definitions, any stat other than `party_speed`, MCM switches, NPC owners, and the `add_modifier` effect (that comes with the effects library).

## In-game check
Its in-game check doc was removed at the 1.0.0 release.
Status: done. The human tester ran all 12 steps on 2026-11-23 and all passed.
