# LOA art direction and image generation

[Art needed](art-needed.md) is the asset checklist. Start with the relevant row for the subject, path, dimensions, and any pending UI integration. Use this guide to make new artwork fit the painted assets already in the game.

**Use shared art first.** Before generating an image for a new event or decision, check the shared scenes in `event/scene/` and the shared icons in `decision/shared/`. An event names its scene in `fallbackArt=`, and a decision names its icon in `icon=`. Generate a new image only when no shared one fits the moment. The [art sharing audit](art-sharing-audit.md) lists what each shared image covers.

## Visual style

Life of Adventure takes place in a grounded medieval mercenary world. Paint believable people, tools, buildings, and landscapes with the material detail of historical oil illustration. Use worn wool and canvas, dark oak, rubbed leather, weathered iron, aged brass, and parchment. Keep the base palette earthy and restrained. Give each scene a clear light source and let the setting determine its colours, from blue-grey snow and amber dust to warm firelight against a cool dusk.

For UI, start from charcoal or dark brown and use antique gold or bronze for borders and highlights. Use a single recognisable shape per small icon. Reserve strong colour for information such as rarity, hover, selection, and disabled states. Keep panel interiors quiet enough for text and keep the Character Creator backdrop dark through the centre so the hero reads clearly.

| Asset family | What to match | Reference |
| --- | --- | --- |
| Camp buildings | High three-quarter view with the roof and the front and right faces visible. Soft upper-left light. Keep the same footprint and anchor across the finished and `_building` sprites. Exposed timber, rope, and rolled canvas show work in progress. | [Command tent](../src/LOA.Core/_Module/LoaArt/camp/command_tent.png), [under construction](../src/LOA.Core/_Module/LoaArt/camp/command_tent_building.png) |
| Camp backdrop | Worn earth and subdued colour under the brighter buildings. Keep the building positions visually quiet. | [Camp clearing](../src/LOA.Core/_Module/LoaArt/camp/backdrop.png) |
| Camp icons | Round bronze-rimmed purpose and officer medallions. Square dark-wood attachment tiles. Standalone pale brass or canvas silhouettes for the side tabs. | [Guard captain](../src/LOA.Core/_Module/LoaArt/officer/captain_of_the_guard.png), [Spare axles](../src/LOA.Core/_Module/LoaArt/attachment/spare_axles.png), [Intrigue tab](../src/LOA.Core/_Module/LoaArt/ui/tab_intrigue.png) |
| Contract map markers | Pale symbols over a dark round badge. Keep hover framing aligned with the normal badge. The tier star must still read at 13 × 13 px. | [Fight symbol](../src/LOA.Core/_Module/LoaArt/contracts/fight.png), [Hover badge](../src/LOA.Core/_Module/LoaArt/contracts/badge_hover.png), [Tier star](../src/LOA.Core/_Module/LoaArt/contracts/star.png) |
| Artifacts | Paint the object as a distinct silhouette inside a grey round medallion. A type needs only this one icon: the screen draws the rarity ring over it (Masterwork blue, Famed violet with three stars, Illustrious gold with five stars). Keep the object inside the inner 68 px of the 96 px canvas so the ring doesn't cover it. A unique icon paints the ring for its configured rarity itself. | [Armour](../src/LOA.Core/_Module/LoaArt/artifact/armour.png), [Illustrious ring](../src/LOA.Core/_Module/LoaArt/artifact/frame/illustrious.png) |
| Events, starts, and decisions | Full-bleed paintings. Events show the immediate moment, starts establish a character or premise, and decisions use a tight composition that reads at card size. Keep recurring faces, heraldry, gear, and regions consistent across a chain. | [Varek portrait](../src/LOA.Core/_Module/LoaArt/start/varek.png), [Desert scene](../src/LOA.Core/_Module/LoaArt/event/scene/desert.png), [Crown icon](../src/LOA.Core/_Module/LoaArt/decision/shared/crown.png) |
| Character Creator | Standalone tent backdrop, dark oak and brass panels, and legible control states. Match border geometry across states. The 192 × 192 window frame is designed for 24 px nine-slice insets. | [Backdrop](../src/CharacterCreator/_Module/GUI/Art/screen_background.png), [Window frame](../src/CharacterCreator/_Module/GUI/Art/window_frame.png), [Plus button](../src/CharacterCreator/_Module/GUI/Art/step_plus_normal.png) |

## Image-generation prompts

Use the closest shipped image as a visual reference when the generator supports it. In the prompt, describe the actual materials, light, framing, and output treatment. Fill in the bracketed fields from the asset checklist and any relevant content XML.

### Event or start illustration

```text
Original painted illustration for Life of Adventure, a grounded medieval
mercenary campaign. [Scene and immediate story beat]. [Location, weather,
time of day, and recurring character or heraldry details].
Historical oil painting with believable faces and anatomy, tactile wool,
leather and timber, natural light and muted earth tones. [Square event
framing or tall start portrait]. Full bleed, with the focal subject clear
and room around the edges for cropping. No lettering, UI, borders,
watermarks or modern objects.
```

### Camp building and construction variant

```text
Two isolated paintings of [building and defining props] in a fixed
high three-quarter view. Show the roof and front and right faces, with soft
warm daylight from the upper left. Weathered canvas, rough timber and rope.
Left is complete. Right shows the same structure under construction,
with exposed framing, partially fitted canvas and a few building materials.
Match the footprint, scale, perspective and ground contact across both
states. Fully visible cutouts on real alpha, with transparent gutters and
clear margins around each. No ground plane, scenery, labels or grid lines.
```

### Icon sheet

```text
Painted medieval game UI icons in an exactly [columns] by [rows] grid.
[List the subject of each cell in reading order]. [Standalone cutouts,
round officer medallions, or square attachment tiles]. Hand-painted
aged brass, muted steel and dark oak with soft upper-left light.
One bold recognisable silhouette per icon, readable at [display size].
Each object fits entirely inside its cell. Real transparent background
and clear transparent gutters. No text, grid marks, checkerboard,
cast shadows or extraneous ornaments.
```

### Window frame or control states

```text
Front-facing medieval game UI skin for [control]. Near-black oak or leather
inside a restrained antique-gold bevel. Keep the centre even behind UI text.
[Match the geometry across normal, hover, pressed, selected and disabled
states as applicable]. Use lighter brass for hover, an inset treatment for
pressed, a brighter rim for selected, and subdued grey for disabled.
Keep ornament inside the corners for nine-slice frames. Real alpha outside
the edges. No labels or baked-in UI text.
```

## Export and review

1. **Confirm the target.** Check [art-needed.md](art-needed.md), the existing file, and the XML binding. Distinguish source dimensions from draw dimensions. A contract symbol is exported at 112 × 112 and typically displayed at 56 × 56.
2. **Generate related pieces together where useful.** An exact 2 × 2 sheet works well for related square scenes, and a 3 × 3 sheet with transparent gutters works for icons. Ask for the largest useful sheet size so the cells have enough pixels. Keep recurring subject descriptions and visual references consistent across sheets. Use a standalone image for a large backdrop or a scene that needs more detail.
3. **Crop and assemble the final files.** Use individual PNGs for LOA bindings. Crop to the real cell boundaries, then resize with aspect ratio preserved. Full-bleed scenes can be cropped to fit. Centre icons on transparent canvases and align state variants before resizing. Use generated art for the painted parts and add precise elements such as small glyph bars or rarity star counts during export when that improves consistency.
4. **Save as 32-bit RGBA PNG.** Use real alpha for cutouts and opaque alpha for paintings and backdrops. Inspect icons on both light and dark backgrounds for halos and stray pixels. RGBA avoids relying on the LOA loader's conversion for 24-bit RGB PNGs.
5. **Preview at game size.** Inspect scenes for clipped focal points and fragments from adjacent cells. Preview small icons over their actual backing, compare control states side by side, and check medallion rarity colours and star counts. Compare buildings before and during construction to catch shifts in scale or anchor.
6. **Verify the delivery.** Reopen the exported PNGs and check their filenames, dimensions, colour mode, and transparency. Match the names to the existing bindings. LOA files live under `src/LOA.Core/_Module/LoaArt/`. Its XML art paths use the module ID and omit the extension, as in `LOA/LoaArt/event/sandstorm`. The standalone Character Creator art belongs under `src/CharacterCreator/_Module/GUI/Art/`.
7. **Package and record the result.** Preserve any directory hierarchy in the delivery archive and state its extraction root. Mark the relevant checklist rows once the art is ready. Track any remaining prefab, brush, or XML integration in the checklist so artwork completion and in-game availability are both clear.
