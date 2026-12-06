# UI pass and Character Creator (task notes)

## Goal

Tighter, more visual event and start windows. The start screen leads with Make Your Own, and the narrative campaigns get their own section. Make Your Own opens a one-screen, CK3-style character creator where the 10 company points are spent next to the hero. The creator is its own module, so it can ship as a separate mod.

## Design

- Overview → Start screen; Roadmap → Phase 6, Start screen. Decisions made with the user:
  - The creator replaces vanilla's culture, face, background, education, banner, clan name, review and options stages. Appearance and Banner open vanilla's own editors and come back.
  - The right column's stats are read only.
  - The 10 points sit in the left column, under the name, banner and appearance.
  - The creator is a separate module (`src/CharacterCreator`, placeholder name "Character Creator") with no LOA code. LOA plugs in through its public API.
  - Random Adventurer is no longer shipped. Begin goes straight into the new game, skipping vanilla's Default/Advanced starting options.

## Game code checked (refs/1.5.7)

- `CharacterCreationManager` (`AddStage`, `RemoveStage`, `GetStage`, `GetTotalStagesCount`), `ICharacterCreationContentHandler.AfterInitializeContent`, `CharacterCreationStageBase`.
- `CharacterCreationScreen` (finds a stage's view by `CharacterCreationStageViewAttribute`, builds it with ten arguments, re-reads `GetLayers` on refresh), `CharacterCreationStageViewBase`, `CharacterCreationCultureStageView` (layer, hotkeys, sprite categories, escape menu).
- `BodyGeneratorView` (face editor; stage delegates allow the sex change; Done calls `SaveCurrentCharacter`) and `BannerEditorView` (edits the banner in place, so Cancel restores a `Banner.Serialize()` backup).
- `HeroViewModel.FillFrom`, `BannerImageIdentifierVM`, `CampaignUIHelper.IsStringApplicableForHeroName`, `CultureObject.GetCulturalFeats`, `DefaultTraits.Personality`, `HeroDeveloper.GetFocus`.
- `ModuleInfo` reads `<DependedModule Optional="true">`, so the creator can be an optional dependency of LOA.

## As built

- **CharacterCreator module.** `Creation/` (the stage, session and rules), `UI/` (view models, stage view), `Api/` (what other mods use) and `_Module/` (SubModule.xml, brushes, prefab). Its README explains the screen and the API. It needs only the game's own modules.
- **LOA's panel.** `Integration/Creator`: `CreatorHookup` registers LOA if the creator is loaded, and logs and goes on if it isn't. `LoaCreatorExtension` makes the creator step aside for a featured start and gives a custom start a panel. `LoaCreatorPanel` draws the purpose, bands and artifacts with icons and gold costs.
- **Custom picks.** `Systems/Starts/CustomStartPicks` holds the picks, which are plain C#: one purpose, toggles within the points, re-offered on a culture change. Finishing runs `StartService.TryCustom`, the same check as the popups. `StartsBehavior` applies the finished choice once creation is over. Without the creator, or if the picks were refused, it still asks the old popups.
- **First-notes round.** Back from Appearance and Banner no longer crashes. The hero is drawn larger and clipped to the middle. Rows use a dark `CC.Row` brush in place of plain white widgets. The names are typed boxes. Attributes and skills sit in fixed columns with − and + buttons. Purpose and power level are dropdowns, bands are a grid of troop portraits with a "+" tile, and bands follow the troop's culture. Points the picks leave buy stats (`ICreatorStatPoints`, priced by the start's `<StatRates>`). A start can offer `<Power>` levels (shipped: Humble 10, Seasoned 15, Veteran 20, Legendary 30). The start town is picked on the creator, searchable, with each owner's banner, so LOA no longer asks it on the map.
- **Packaging.** `LOA.Core` references the creator project with `Private=false`, so LOA's module folder never carries `CharacterCreator.dll`. LOA's SubModule.xml lists the creator as optional and loaded before LOA. A deploy writes both `Modules/LOA` and `Modules/LOA_CharacterCreator` (the module was renamed from `CharacterCreator` to LOA Character Creator; delete an old `Modules/CharacterCreator` folder).

## Save keys

None. The creator saves nothing, and LOA's custom choice, power level and stat spend live only until creation is over.

## Tests

- `CustomStartPicksTests`: budget, purpose swap, toggling, finishing, a culture change through a test pack, power levels, stat spend, and bands following their troop's culture.
- `CreatorStatsTests`: free points first, the default rates, the cap, refunds, and turning skill buying off.
- `CreatorScreenPrefabTests`: every prefab binding names a member of its view model, dropdown selectors, `CC.*` brushes, and the typed boxes.
- `CharacterCreatorTests`: the creator's rules, rich text and API (registration, a throwing extension, suppression).

861 tests pass.

## Differences from the design

- The creator's text ids start with `cc_`, not `loa_`, because it is not part of LOA.
- The creator writes to the game's log (`rgl_log`, lines starting `[CharacterCreator]`), not LOA's log.
- The creator has no MCM switch. Turning it off means not loading its module, and LOA then uses vanilla's creation and the popups.
- Shipped bands carry no culture, so a band now follows its troop's culture as the game reports it. A band with neither is offered to every culture.
- Power levels and buying stats with company points are new; the design's custom start has one fixed budget.
- The start town is chosen on the creator, not asked once the map loads. Only towns are listed, not castles.
- Story mode should fall back to vanilla's creation because its stages differ. This has not been checked in game.
