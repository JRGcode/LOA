# Task: F06 Content-pack loader

Roadmap phase 1, Foundation. Follows F05 (conditions and effects). Covers the Foundation item "the content-pack loader", and the roadmap's Foundation exit test: *a test pack in another module loads*.

## Goal
Any Bannerlord module that ships `ModuleData/LOA/pack.xml` is an LOA content pack. At campaign start LOA reads every pack in launcher load order into its registries, reports bad content with file and line, and logs which pack won each override. `loa.reload` reloads them without restarting.

## Design
"Architecture and modding": Content packs (manifest `<LoaPack id="mypack" apiVersion="1"/>`, `ModuleData/LOA/**/*.xml`, launcher load order); Overriding other packs' content (namespaced ids, replace, `mode="merge"`, `mode="remove"`, every override logged); Shared services → Registries; Engineering rules → *a debug console command reloads XML and lists registry errors*.

Decisions made here:
- **The manifest is `ModuleData/LOA/pack.xml`.** A module with LOA XML and no manifest is skipped with a warning. A manifest with an `apiVersion` above what LOA supports (1) loads with a warning; a missing or bad one skips the pack.
- **Content files are matched by root element,** as the XML check already does. An unknown root is a warning and the file is skipped.
- **A pack may add only ids in its own namespace** (`mypack:...`). Replacing, merging or removing another pack's id is allowed and logged.
- **Load order decides overrides:** packs in launcher order, files in each pack by path. A later definition with the same id replaces the earlier one; within one pack that is also a warning, as it is usually a mistake.
- **Merge is defined per content type.** A type that has no sensible merge reports `mode="merge"` as an error.
- **The first registry is scripted conditions and effects** (`<Scripts>` files with `<ScriptedCondition id>` and `<ScriptedEffect id>`, used as `type="scripted" id="..."`). The design names no content type that belongs in Foundation, and events, decisions and contracts each need their own system. Scripted blocks are tiny, are useful to every later system (CK3's scripted triggers), and let the in-game check prove a pack loads, overrides and runs. Merge appends conditions (all must pass) or effects. *Comment left on the design doc.*
- **References are checked after everything loads,** so a pack can refer to an id that a later pack defines. A `scripted` reference to an unknown id is an error with file and line.
- **Runtime loading uses the C# checks, not the XSD.** The schemas are for editors and `LOA.XmlCheck`.
- **MCM switch "Load content packs from other modules"**, on by default. Off loads only LOA's own pack.
- **C# types from other modules:** at load, LOA registers condition and effect types from every loaded assembly that references LOA.

## Game code checked (refs/1.5.7)
- `TaleWorlds.Engine/Utilities.cs`: `GetModulesNames()`, the launcher's module ids in load order (`Module.cs` passes it to `ModuleHelper.InitializeModules`).
- `TaleWorlds.ModuleManager/ModuleHelper.cs`: `GetModuleInfo(id)` (null if not loaded) and `GetModuleFullPath(id)` (folder plus `/`). `ModuleInfo.IsActive`, `Id`.
- `Campaign.cs` `InitializeScenes`: the vanilla pattern of scanning each active module's `ModuleData/`.

## Files
- Add: `src/LOA.Core/Services/Content/` (PackSource, PackManifest, ContentLoader, ContentRegistry, ContentSet, ScriptDefinitions), `Adapters/GameModules.cs`, `Integration/Console/LoaContentCommands.cs`, `schemas/LoaPack.xsd`, `schemas/Scripts.xsd`, `src/LOA.Content/ModuleData/LOA/pack.xml`, `tests/LOA.TestPack/` (a test module, not shipped), `tests/LOA.Tests/ContentLoaderTests.cs`
- Change: `Services/LoaServices.cs`, `Services/ILoaSettings.cs`, MCM settings, `SubModule.cs`, `ShippedContentTests.cs` (also load LOA.Content through the loader)
- Don't touch: saved state, `LoaSaveDefiner`

## Acceptance criteria
- [x] Packs load in launcher order. Replace, merge and remove work across packs and are logged with the winning pack
- [x] Ids outside a pack's namespace, duplicate ids, unknown roots, bad manifests and broken references are reported with file and line, and the rest still loads
- [x] `loa.reload` reloads every pack and prints the issue count. `loa.packs` lists packs and definitions
- [x] The MCM switch off loads only LOA's own pack
- [x] Unit tests cover all of the above with folders on disk. LOA.Content loads with no issues
- [x] The test pack in `tests/LOA.TestPack` loads in game

## Out of scope
Events, decisions, chains or any other registry; compat profiles (`compat.xml`); `setting="calradia"` filtering; the example pack tutorial.

## In-game check
Its in-game check doc was removed at the 1.0.0 release.