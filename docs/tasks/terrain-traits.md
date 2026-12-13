# Terrain traits

Eight leveled traits (`traits/terrain_traits.xml`), one per kind of ground, each with three ranks: +3/6/9% damage dealt
and -2/4/6% damage taken by everyone in the party, in field battles on that ground. They are hidden until earned, from
the after-victory dilemmas in `events/terrain_dilemmas.xml` (30 XP each: ranks at 30, 90 and 180).
Character Creator offers them like the other hidden traits. No save changes.

## Trait icons

Each terrain has its own 128 × 128 transparent PNG in `src/LOA.Core/_Module/LoaArt/trait/`. The existing trait definitions already reference these filenames. The built-in image generator used Arms Veteran as the reference for each icon.

Shared prompt used for each icon followed by its subject below.

> Generate one original square Life of Adventure medieval game trait medallion. The supplied Arms Veteran image is the style reference: match its narrow circular weathered hammered-copper rim, dark brown wood inset, soft upper-left lighting and finely textured realistic hand-painted materials. Replace the sword and shield entirely. Keep one bold central composition in roughly 75 percent of the disk, readable at 54 pixels, with restrained detail. Complete circular rim centered at 93 percent of the square canvas width, genuine transparent alpha outside the circle, no outer shadow. No text, numbers, labels, extra frames or collage.

| PNG | Subject prompt |
| --- | --- |
| `terrain_plains.png` | A wide sunlit green plain with a low horizon, an ochre sun and two distinct bands of tall grass. A clean open silhouette. |
| `terrain_forest.png` | Two large distinct evergreen trees against deep mossy woodland ground, each with a clearly separated silhouette. |
| `terrain_hills.png` | Two rugged pale stone peaks rising above a dark scrub-covered slope, with one dominant peak and one lower peak. |
| `terrain_snow.png` | A single large realistically formed six-armed ice crystal resting on the dark timber, silver-white with muted blue facets. |
| `terrain_desert.png` | Two sculpted sweeping warm ochre sand dunes and a small sun above the crest, distinct from green plains and grassy steppe. |
| `terrain_steppe.png` | An open, dry windswept steppe with one curving ridge of straw-colored feather grass and a low hazy sun, remaining clearly grassland. |
| `terrain_swamp.png` | Three tall brown cattails with long olive reeds rising from shallow dark marsh water with one clear ripple. |
| `terrain_river.png` | A broad cool blue river flowing between low dark banks, with three clear silver ripple lines defining the water. |

## In-game check

1. Win a field battle in a forest, or stand in one and run `loa.fire_event loa:terrain_forest`. Choose to walk the woods.
2. The camp's traits tab shows Woodland Captain at rank 1, and `loa.bonuses` lists both forest bonuses.
3. Fight in a forest: damage is higher and damage taken lower; on open ground it is unchanged.
4. Auto-resolve a battle in a forest and check for no errors in LOA's log.
5. Win several battles on each ground over time: only that ground's dilemma appears.
6. In Character Creator, inspect the eight terrain traits. Each should have a distinct, readable medallion. Verify that Woodland Captain shows the same forest icon in the camp's traits tab.
