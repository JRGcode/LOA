# C15: the events engine and the event window (task notes)

## Goal

Random and follow-up events in the style of CK3's: a window with a title, text, art, the player and one other character drawn as 3D models, and options. An option can roll a skill check whose odds show on the button, give trait XP and run effects. Modders write events in XML.

## Design

- Roadmap → Phase 5, Decisions, events and chains. Quests and story → Events.
- The user asked for CK3's dilemma window with the characters' 3D models, so the window is a full `MapView` rather than a vanilla inquiry. The inquiry is kept as a fallback if the window fails to open.
- The user asked for the camp PNGs to be loaded when a save loads, so the camp screen doesn't open with empty panels.

## Game code checked (refs/1.5.7)

- `CampaignEvents`: `DailyTickEvent`, `SettlementEntered`, `OnPlayerBattleEndEvent` and `OnSessionLaunchedEvent`. `OnPlayerBattleEndEvent` fires from `PlayerEncounter.DoApplyMapEventResults` before the results are committed, so `MapEvent.WinningSide` and `PlayerSide` still hold.
- `PlayerEncounter.Current.EncounterState` and `PlayerEncounterState`, `MobileParty.SiegeEvent`, `Hero.IsPrisoner`, `Mission.Current`, `Campaign.Current.ConversationManager.IsConversationInProgress` and `InformationManager.IsAnyInquiryActive`, for when an event may show.
- `MBSubModuleBase.OnApplicationTick` runs every frame, even while time is paused, so events show from there rather than from the campaign tick.
- `CharacterViewModel` and `HeroViewModel` (`FillFrom`, the `CharacterTableauWidget` bindings), for the 3D characters.
- `MultiSelectionInquiryData` and `InquiryData`, for the fallback.
- `DefaultTraits` and `Hero.GetTraitLevel`, `TraitLevelingHelper` and `ChangeRelationAction`, behind `Adapters/CampaignHeroes`.
- `MobileParty.CurrentNavigationFace` with `Campaign.Current.MapSceneWrapper.GetFaceTerrainType` for the terrain, behind `Adapters/CampaignPlayerParty`.

## As built

- **Content.** `<Events>` files hold `<Category>` and `<Event>` elements, in `schemas/Events.xsd`. The loader reports bad triggers, scopes, traits, skills and targets with the file and line. A random event without a weight or a cooldown is an error. OnFailure without a Check is a warning.
- **Triggers.** daily, settlement_entered, battle_won, battle_lost, contract_finished, provisions_low (once, when provisions fall to 3 days or fewer) and followup (never rolled). Each trigger has a base chance, scaled by the MCM frequency setting. Random events are at least 2 days apart.
- **Odds.** 50% plus half the gap between the player's skill and the difficulty, held to 5–95%. Each trait tag on the option moves it by the trait step (10 by default) per trait level of the player, and of the check's target the other way round. Traits move it by 25 points at most, and the result is held to 5–95% again.
- **Scopes.** A `<Scope>` picks a hero (companion, notable_here, lord_here, random_lord, random_notable) that passes its conditions. A required scope with no hero stops the event; an optional one is left empty.
- **Queue.** `start_event` queues an event with the current scopes. A queued event whose conditions fail when it comes due is dropped, unless a chain owns it.
- **New conditions:** has_flag, trait_at_least, trait_at_most, relation_at_least, provisions_at_least, terrain_is, in_settlement, men_at_least.
- **New effects:** start_event, set_flag, clear_flag, add_trait_xp, change_relation, add_provisions, wound_troops, spawn_party.
- **Window.** `UI/Events`: `EventScreenView`, `EventScreenVM`, `LoaEventScreen.xml` and `LoaEvent.xml` brushes. The options list sits in a wrapper widget, because `IsVisible` on a widget with a `DataSource` binds to that data source.
- **Art.** `event/default.png` is a drawn placeholder, until real art is painted. Every PNG under LoaArt is now loaded when a save loads, and LOA.log says how many and how long it took.
- **Settings.** Random events on or off, and their frequency.

## Save keys

`loa_events` and `loa_flags`, recorded in `State/SaveIds.md`. Both are missing from old saves, which load with nothing fired and no flags.

## Console

`loa.fire_event <id>`, `loa.events`, `loa.flags`, `loa.flag_set <name> [days]` and `loa.flag_clear <name>`.

## Tests

`EventTests` covers the loader, the odds, the triggers and the weighted pick, cooldowns, scopes, resolving an option, the queue and saving. `EventScreenPrefabTests` checks the window's bindings and brushes.
