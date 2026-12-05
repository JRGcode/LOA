# Task: F04 Saving through the save definer, starting with modifiers

Roadmap phase 1, Foundation. Follows F03 (adventurer state and recruitment lockdown). Covers the Foundation item "saving": LOA's first class saved through `LoaSaveDefiner`, which sets the pattern every later system follows.

## Goal
Modifiers survive save and load. A bonus added before saving is still in the tooltip after loading, with the same value, source name and end day. Expired modifiers are dropped once a day. F02 promised this "with the adventurer-state slice", but F03 didn't deliver it, so it lands here.

## Design
"Architecture and modding": *Every saved LOA class gets a fixed save id from one `SaveableTypeDefiner`; ids are never reused.* The overhaul table adds: *Saved state refers to objects by string id and tolerates missing ones on load.* "Troops and rewards" → The bonus stack.

Decisions made here:
- **A separate saved record, `SavedModifier`,** not the `Modifier` class itself. `Modifier` stays immutable and free of game types. The record is a flat bag of fields that converts both ways.
- **Base types only inside the record:** string, float, int, bool and double. The kind is saved as an int and the end day as a bool plus a double, so no enum or `Nullable<double>` definitions are needed.
- **Only active modifiers are saved.** Expired ones are dropped on save, and on a daily tick.
- **Bad records are skipped on load with a warning,** such as a blank stat or an unknown kind. A stat key the current build doesn't know still loads, because the stat may come from a content pack loaded later.
- **Console test sources are numbered from the stack,** one above the highest `loa:console_N` already there, instead of a static counter. The counter restarted at 1 after a reload and would have replaced a restored modifier. It was also static mutable state outside `LoaServices`.
- **Save ids:** `SavedModifier` = base + 1, `List<SavedModifier>` is a container (no id). Field ids 1 to 7. Behaviour key `loa_modifiers`.

## Game code checked (refs/1.5.7)
- `TaleWorlds.SaveSystem/SaveableTypeDefiner.cs`: `AddClassDefinition(Type, int)` and `ConstructContainerDefinition(Type)`.
- `TaleWorlds.SaveSystem.Definition/DefinitionContext.cs`: finds every non-abstract `SaveableTypeDefiner` in assemblies that reference the save system, so `LoaSaveDefiner` needs no registration.
- `TaleWorlds.SaveSystem.Load/ObjectHeaderLoadData.cs`: objects load with `GetUninitializedObject`, so constructors don't run. A save id with no definition leaves the object null.
- `TaleWorlds.SaveSystem/SaveableBasicTypeDefiner.cs`: int, float, double, bool and string are base types.
- `CampaignBehaviors/AllianceCampaignBehavior.cs`: the same pattern, a nested definer, `[SaveableField]` classes, `List<>` containers and `SyncData`.
- `CampaignEvents.DailyTickEvent` and `OnSessionLaunchedEvent`.

## Files
- Add: `src/LOA.Core/State/SavedModifier.cs`, `src/LOA.Core/Systems/Modifiers/ModifierBehavior.cs`, `tests/LOA.Tests/SavedModifierTests.cs`
- Change: `State/LoaSaveDefiner.cs`, `State/SaveIds.md`, `Services/Modifiers/ModifierService.cs` (add `Restore`), `Services/Modifiers/ModifierCommand.cs` and `Integration/Console/LoaModifierCommands.cs` (console numbering), `SubModule.cs`
- Don't touch: the adventurer behaviour's keys, `LoaSaveDefiner.BaseId`

## Acceptance criteria
- [x] A modifier added with `loa.add_modifier` is still there after save and load, with the same tooltip line and end day
- [x] Expired modifiers drop out on the daily tick and are not saved
- [x] An F03-era save (no `loa_modifiers` key) loads with no modifiers and no errors
- [x] A bad saved record is skipped with a warning and the rest load (unit tests only; there is no way to make one in game)
- [x] Unit tests cover the record round trip, skipped bad records, `ModifierService.Restore` and console numbering
- [x] `SaveIds.md` lists base + 1 and the `loa_modifiers` key

## Out of scope
The conditions and effects libraries, the content-pack loader, MCM switches for other systems, and saving anything other than modifiers.

## In-game check
Its in-game check doc was removed at the 1.0.0 release.
Status: done. The human tester ran all 11 steps on 2026-11-23 and all passed.
