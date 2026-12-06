# LOA Character Creator

A stand-alone Bannerlord module that replaces vanilla's step-by-step character creation with one screen, in the style of CK3's character designer. It holds no LOA code and works without LOA. Its module id is `LOA_CharacterCreator`; it was `CharacterCreator` before the rename, and the DLL and namespace still are.

## The screen

- **Left:** the clan banner, the hero's name and clan name in typed boxes, then the culture, sex, age and outfit, each with arrows. Then the start town, with the owning clan's banner and a Choose button. Below them are the Appearance and Banner buttons, then any picks other mods add.
- **Centre:** the hero, drawn live in the chosen outfit.
- **Right:** the culture's feats, then attributes and skills in fixed columns, each with − and + buttons, and a Levels column of +10 skill levels. The age's free focus points, attribute points and skill levels are spent first. After that a mod's panel can sell more (see below). Then the Traits heading, with a "+" when a mod offers traits, the traits picked so far as icons, and what other mods' picks will give.
- **Bottom:** Back (to the main menu) and Begin. If a mod's picks aren't finished, Begin is greyed out with the reason above it.

Appearance opens vanilla's face editor and Banner opens vanilla's banner editor. Done keeps the change and Cancel drops it; both come back to the screen. The sandbox's campaign intro video is skipped, so the screen opens straight after loading. Vanilla's culture, background, education and review stages are skipped, as are the starting options (campaign difficulty uses vanilla's defaults). Vanilla gives its starting skills in the background and education menus, about +10 to two skills in each of five menus. In their place each age gives free skill levels to spend in steps of 10: 100 at 20, 120 at 30, 140 at 40 and 160 at 50. Free levels left unspent are lost, and the screen says so. The culture's feats still apply. The ages are vanilla's four, each with vanilla's focus and attribute points.

**Start town.** Choose opens a list of every town, searchable by name, each with its owning clan's banner and name. Once creation is over the party is moved to the chosen place's gate. With nothing chosen it starts where vanilla puts it, at the culture's starting point.

The creator steps aside, and vanilla's creation runs, when another mod has changed creation's stages, and when a registered mod asks it to. Story mode's creation has different stages, so it should also fall back to vanilla's; that is not yet checked in game.

## For other mods

Reference `CharacterCreator.dll` (compile only, don't ship it) and add `LOA_CharacterCreator` to your SubModule.xml with `LoadBeforeThis`. Mark it optional if your mod should work without it. Then register an `ICreatorExtension` in `OnSubModuleLoad`:

```csharp
CharacterCreatorApi.Register(new MyExtension());
```

- `SuppressCreator()` returns true to leave vanilla's creation in place this time.
- `CreatePanel(CreatorHero)` returns an `ICreatorPanel`, or null for none. The panel's sections and options appear in the left column, and its summary lines appear in the right column.
- Each section has a style. `List` draws one row per option. `Dropdown` draws one pick with arrows, and the option's `label` is what the dropdown shows. `Grid` draws the picked options as tiles, with a troop portrait (`characterId`) or a sprite, and a "+" tile that opens the rest.
- A panel that also implements `ICreatorStatPoints` lets the player spend its points on stats. `StatRates` gives the prices (default: 1 point per focus point, 2 per attribute point, 1 per 10 skill levels; a skill step cost of 0 turns skill buying off, though the age's free levels can still be spent). `StatBudget` is what the panel's own picks leave, and the creator calls `SetStatSpend` with what the stats now cost.
- `CreatorHero.StartSettlementId` is the chosen start town, empty when none was chosen.
- The creator calls `Toggle` when an option is clicked, `OnHeroChanged` when the culture, sex or age changes, and `CanFinish` before Begin. It calls `OnFinish` once the hero is done, and `OnCancel` if the player goes back to the main menu. After any change it reads the sections again.
- A panel that also implements `ICreatorTraits` offers traits. The "+" by the Traits heading opens a blade that slides out from the right column, listing every option `GetTraitOptions` returns: `label` is the name, `text` the description, `costText` the price, and `imagePath` (or `sprite`) the icon. A disabled option can't be taken now (too few points, or a conflicting pick); say why in its hint. Clicking one calls `ToggleTrait`; picked ones show as icons under the heading, and clicking an icon calls `ToggleTrait` again to take it off. The panel prices the traits in its own points and gives them to the hero in `OnFinish`.
- An option's `imagePath` draws a PNG file instead of a sprite: the module id, then the path inside that module without `.png`, such as `MyMod/Art/traits/brave`. Use 32-bit RGBA PNGs.
- For colours and icons in text, use `CreatorText`: `Gold`, `Good`, `Bad` and `Icon(sprite)`.

An extension that throws is logged and skipped, so it can never stop creation.

## Text and logs

Text ids start with `cc_`. The creator writes to the game's own log (`rgl_log`), each line starting with `[CharacterCreator]`.
