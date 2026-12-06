# Leveled traits in the LOA Character Creator

A custom start can pick LOA's leveled traits in the creator, at 1 point each, starting at 0 XP. The module is renamed from Character Creator to LOA Character Creator.

## Decisions

- **Owned traits.** A hero owns a leveled trait only once it is picked in the creator or an event, decision or dilemma gives XP in it. Contract XP feeds only owned traits (criminal work still feeds the mystery trait, as before), the camp's Traits tab lists owned ones first and an "Undiscovered" row with a "?" for each of the rest (no name, no detail, so mysteries stay secret), and `leveled_trait_at_least` at rank 0 checks ownership. A save made before this gets every non-mystery track once on load, so nothing is lost. New save key `loa_leveled_traits_owned`, recorded in `State/SaveIds.md`.
- **Rename.** Module id `LOA_CharacterCreator`, display name "LOA Character Creator". The DLL, namespace and log prefix stay `CharacterCreator`. LOA's SubModule.xml depends on the new id.

## What changed

- `CharacterCreator.Api.ICreatorTraits`: a panel's trait options and toggle. `CreatorOption` gains `imagePath`, a PNG drawn by the new `CreatorArtWidget`.
- The creator's right column: a "+" by Traits opens a blade (`CreatorSlideWidget`) that slides out left of the right column, with a scrolling list of every trait, its icon, description and cost. Picked traits show as icons under the heading; clicking one takes it off. Escape closes the blade.
- `CustomStartPicks` holds the trait picks; they count in `Spent`, so the stats get what is left. `StartChoice.LeveledTraits` carries them, and `StartService.Apply` grants them through `IStartActions.GrantLeveledTrait` after the artifacts.
- Traits are offered only while the Trait bonuses setting is on. Every leveled trait is offered, the mystery and campaign traits too: picking one skips finding it. A trait can't be picked alongside the trait that blocks it (`blockedBy`, either way round); its tooltip names the blocker. Commander traits are not limited: every one the hero has applies (the one-active limit and its Commander traits decisions were removed). The blade's rows show only the icon, name and cost at half the old height; the description is in the tooltip. The creator module skips the sandbox's campaign intro video.
- Fixed a tab character in the `CC.Tile` brush's sprite name.

Game code checked in refs/1.5.7: `TaleWorlds.Engine/Texture.cs` (CreateFromMemory), `TaleWorlds.GauntletUI/TextureWidget.cs`, `Widget.cs` (OnUpdate, PositionXOffset), `Campaign.cs` (OnNewGameCreated before character creation).

## In-game check

1. Delete `Modules/CharacterCreator` if it is there, deploy, and check the launcher lists **LOA Character Creator** and LOA loads after it.
2. New campaign, custom start. After the loading screen the creator opens straight away, with no campaign intro video and with the menu music playing; the LOA Character Creator log says "Skipped the campaign intro video". In the right column, the Traits heading has a "+". Click it: a blade slides out to the left of the right column listing every leveled trait (Arms Veteran, Roadwise, Silver Tongue, Gallowsbait and the campaign traits such as Blademaster and Knight Errant), each as a short row with a small icon, the name and "1" (no description on the row). Scroll to check the list reaches the last one.
3. Hover a trait: the tooltip gives the description, the rank 1 bonuses and the cost Pick Gallowsbait: Knight Errant greys out and its tooltip says it can't be taken with Gallowsbait. Take Gallowsbait off again. Click two: each gets a selected mark, the points at the top drop by 2, and their icons appear under Traits.
4. Spend the rest of the points on stats. The traits not yet picked grey out. Click a picked icon under Traits: it comes off and the point returns.
5. Press Escape: the blade slides shut and the creator stays open. Press Escape again to check it then behaves as before.
6. Begin. In camp, open Traits: the picked traits are at the top, at rank 0, 0 XP, and every other trait is an "Undiscovered" row with a "?" badge, no stars. Hovering one explains how traits are found; clicking it opens nothing. `loa.traits` lists the others as "not owned". On a hero with no traits, the tab is all "?" rows.
6a. Give XP in a trait you don't own (`loa.trait_xp loa:roadwise 10`, or an event or dilemma option): reopen Traits and it has moved up among the owned traits with its name and stars.
6b. Pick two commander traits (Defender and Organizer), begin, give each 30 XP with `loa.trait_xp`, and check `loa.bonuses` lists both.
7. Save, reload, and check the same traits are still owned. Load a save from before this change: `rgl_log`/LOA log says the player was given the leveled trait tracks, and the Traits tab lists the non-mystery traits first, the rest as "?" rows.
8. In Mod Options turn Trait bonuses off, start a new custom start: no "+" by Traits.
