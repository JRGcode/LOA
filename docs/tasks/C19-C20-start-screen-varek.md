# C19 and C20: the start screen and Varek the Exile (task notes)

## Goal

A new LOA game can begin from LOA's own main-menu button as a featured character, a random adventurer or a custom character, at a town the player picks. The featured start, Varek the Exile, has an intro event and a chain that runs to one of four endings. Modders add starts in XML.

## Design

- Roadmap → Phase 6, Start screen. Overview → Start screen. Quests and story → NPC adventurers (Varek's traits: honor -1, valor 2).
- Done when a new LOA game can start as any of the three at a chosen town, and Varek's chain runs to an ending.

## Game code checked (refs/1.5.7)

- `TaleWorlds.MountAndBlade.InitialStateOption` and `Module.AddInitialStateOption`, for the main-menu button. Vanilla's "SandBoxNewGame" (order 3, `SandBoxViewSubModule`) is disabled when `Module.CurrentModule.IsOnlyCoreContentEnabled`, and LOA's button follows it.
- `SandBoxViewSubModule.StartGame`: `AdvancedStartOptionsManager.CreateCampaignStartOptions`, `SandBoxViewCreator.CreateCampaignAdvancedStartOptions` and `MBGameManager.StartNewGame(new SandBoxGameManager(...))`. LOA's Begin does the same once the start is queued.
- `GauntletCampaignStartingOptionsView`: a `GlobalLayer` with a `GauntletLayer` at order 11, focus taken each tick and closed when `GauntletInitialScreen` is no longer on top. The start screen is built the same way.
- `CharacterCreationManager` (its constructor fires `OnCharacterCreationInitialized`, then each handler's `InitializeContent` in priority order; vanilla's `CharacterCreationCampaignBehavior` adds the stages at 800) and `RemoveStage`, plus `CharacterCreationContent.SetSelectedCulture` and `SetMainCharacterName`, for taking out the culture, face and background stages of a featured or random start. Behind `Adapters/CampaignCharacterCreation`.
- `Hero.SetBirthDay`, `SetName` and `SetTraitLevel`, `HeroDeveloper.SetInitialSkillLevel`, `AddFocus`, `UnspentFocusPoints` and `UnspentAttributePoints`, and `EquipmentHelper.AssignHeroEquipmentFromEquipment` with a troop's `FirstBattleEquipment` and `FirstCivilianEquipment`. Behind `Adapters/CampaignStartWorld`.
- `CampaignAdvancedStartingPlayerOptionsCampaignBehavior`, whose starts set `MobileParty.MainParty.Position` to a town's `Settlement.GatePosition` and reset the map camera. LOA moves the party the same way, behind `Adapters/CampaignStartTowns`.

## As built

- **Content.** `<Starts>` files, in `schemas/Starts.xsd`. Three types: featured (a fixed hero, gold, bands, artifacts, purpose, intro event and chains), random (cultures with equipment and band lists, and a roll for skills, traits and an artifact) and custom (points to spend on offers of purposes, bands and artifacts). The loader checks every band, artifact and purpose a start names once all packs have loaded.
- **Main menu.** A "Life of Adventure" button next to vanilla's Sandbox button opens the start screen: the starts on the left, the chosen one's story and what it gives in the middle, art on the right, and Back, Reroll (random starts) and Begin. Begin queues the start and starts the new game at once, without vanilla's Default/Advanced starting options (campaign options keep their defaults).
- **Character creation.** A featured or random start skips the culture, face and background stages, since the start sets them. The player still picks a banner and clan name. A custom start spends its points on Character Creator's screen when that module is loaded ([ui-pass-character-creator.md](ui-pass-character-creator.md)); without it, vanilla's whole creation runs and then the start asks for its picks.
- **After creation.** `StartsBehavior` applies the start (`StartService.Apply`): gold, age, name, equipment, skills, focus, traits, purpose, bands, artifacts, then the intro event and chains. Then it asks for the town to begin at, the start's suggested town first, with a filter by culture. A problem with one part is logged and the rest still applies.
- **LOA's starts.** Make Your Own (custom, 10 points), listed first, and Varek the Exile (featured) under "Narrative campaigns". A Random Adventurer was removed in the UI pass; the random type stays open to packs.
- **Varek (C20).** The intro event `loa:varek_intro` fires a day after the game begins. The chain `loa:varek_reclaims_tyal` goes: gather allies in Varcheg (40 days), beat the rival company the Grey Wolves (30 days), then a choice to retake Tyal or sell the claim. Retaking means marching to Tyal's gates (30 days). Four endings: Tyal retaken, claim sold, the rival claims it, and the claim forgotten (a stage timed out). New content: the artifact Tyal's Due (`loa:varek_axe`), the spawn `loa:varek_rival_company`, `events/varek.xml` and `chains/varek.xml`.
- **Settings.** Starts on or off. Off hides the main-menu button; a game started from vanilla's button is unchanged.

## Save keys

`loa_start_id` (C19), recorded in `State/SaveIds.md`. It is missing from old saves, which load with no start.

## Console

`loa.starts` lists the starts and the one this game began with. `loa.apply_start <id>` applies a start to the current hero, as if the game had begun with it, then asks the town question.

## Tests

`StartTests` covers LOA's three starts, Varek's choice, seeded and spread random rolls, custom picks and their budget, and applying a start with fakes. `ChainTests` plays Varek's chain to all four endings. `StartScreenPrefabTests` checks the start screen's bindings, brushes and text ids.

## Differences from the design

- The hero is written inside the start (`<Hero>`), not as a separate hero template.
- Towns are named by game id (`town:town_S5` for Tyal), as everywhere else in LOA.
- Varek's band is Sturgian veteran warriors and spearmen. There is no huscarl band.
- Retaking Tyal ends with a scene at its gates and Prestige, not a conquest. LOA can't yet give the player a town.
- The rival company is a spawned party, not an NPC adventurer company. NPC adventurers come in a later phase.
- The start screen is a main-menu button and its own screen, not a card added to vanilla's screen through UIExtenderEx.
- The start screen shows no 3D character, as there is no hero yet at the main menu.
- Bands carry no culture of their own (it comes from the troop in game), so a custom start offers every band to every culture.
- `setting=` tags are not filtered yet, so Calradia starts always show.
- Vanilla's own scenario starts skip LOA's town question.
- The player's home settlement is not changed by the town they pick.
- Each start names its art (`LoaArt/start/varek`, `start/random`, `start/custom`). Until those are painted, the screen falls back to the event window's placeholder, `event/default`.
