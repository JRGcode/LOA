# Culture town dilemmas

Phase 5, Decisions, events and chains. The town content uses the event rules recorded in the [C15 brief](C15-events.md) and the culture coverage in the pinned town data. The hosted design artifact was inaccessible during this task.

## Plan

- Add a daily town-wait trigger and a reusable scoped town culture condition. Arrival uses the existing settlement arrival trigger.
- Author three arrival and three waiting dilemmas per culture in XML. Share one painting across all six for each culture.
- Keep the Events setting and existing cooldown state. This adds no saved fields or IDs.
- Verify culture and trigger coverage, content loading, schemas and the Release build.

## Game references checked

Bannerlord 1.5.7 sources include `CampaignEvents.cs`, `Settlement.cs`, `Campaign.cs`, `MenuContext.cs`, `GameMenu.cs`, `PlayerEncounter.cs` and `PlayerTownVisitCampaignBehavior.cs`. The latter uses `town_wait_menus` for both towns and castles, and sets `IsPlayerWaiting` while the wait is active. The SandBox and War Sails `settlements.xml` files establish the six base town cultures and the Nord towns from War Sails.

## Catalogue

The [event XML](../../src/LOA.Content/ModuleData/LOA/events/culture_towns.xml) contains the full dialogue and rewards. Each trio has a skill lesson, a paid job and a local story.

| Town culture | Arrival | Waiting |
| --- | --- | --- |
| Aserai | The Broken Water Seal · The Date Seller's Short Weight · The Guest's Empty Jug | The Awning over the Cistern · Indigo by Lamplight · The Houses That Became Roads |
| Battania | Hazel at the Gate · Three Bundles of Goose Feathers · The Oak Inside the Wall | The Short Mark · The Last Blue Bath · The Verse Left Out |
| Empire | A Stamp in Two Pieces · The Freight Counted Twice · The Scraped Inscription | A Bathhouse with No Steam · The Copyist's Fee · Three Eagles in the Tilework |
| Khuzait | A Bell for the Grey Mare · Felt by the Pace · The Rope with No Knot | The Shot from the Low Side · The Saddle on Commission · The Tent Peg above the Door |
| Nords (War Sails) | The Roller at the Quay · The Salvager's Half · Names under the Keel | The Ring of a Good Rivet · The Empty Herring Barrels · The Lamp at the Winter Berth |
| Sturgia | The Frozen Fur Ropes · A Seal of Pine Pitch · Shavings at the Threshold | The Second Bucket · The Thaw under the Storehouse · The Last Log in the Hearth |
| Vlandia | The White Pavise · A Toll on the Greasy Fleece · The Borrowed Arms | The Guild's Last Spring · The Empty Rail at the Lists · The Name in the Empty Space |

## Art

The built-in image generator produced one square illustration per culture. The common prompt asked for an original, reusable town establishing shot for a grounded medieval mercenary game. It specified historical oil painting, tactile period materials, natural light, restrained earth tones, a central architectural focal point and small figures for scale. It excluded lettering, UI, borders, watermarks and modern objects.

The paintings are opaque 760 × 760 RGBA PNGs in [LoaArt/event](../../src/LOA.Core/_Module/LoaArt/event). The event window places the player character in front of the painting.

| Culture | File | Scene prompt |
| --- | --- | --- |
| Aserai | `town_aserai.png` | A sunlit Aserai desert caravan town, honey sandstone and whitewashed mudbrick, shaded cloth canopies, a public cistern, pack camels and baskets of dates, distant amber hills. |
| Battania | `town_battania.png` | A Battanian upland hill town built along a wooded ridge, rough dry-stone terraces, mossy timber and turf roofs, an old unmarked standing stone, carts of hazel and wool, misty green hills. |
| Empire | `town_empire.png` | An Imperial Calradian market town with a weathered late antique stone arcade, faded terracotta roofs, a shallow public fountain and reused marble columns, a vendor's canopy in the colonnade, dusty afternoon sunlight. |
| Khuzait | `town_khuzait.png` | A Khuzait town at the edge of the steppe, a low mudbrick gate opening onto a horse market with felt awnings and tethered horses, broad grassland and distant low hills, clear dry air. |
| Nords (War Sails) | `town_nord.png` | A Nord fjord town from an original medieval setting, steep shingled timber halls, a small working quay and clinker-built boats against steep grey coastal slopes, smoke and cold sea light. |
| Sturgia | `town_sturgia.png` | A Sturgian inland river town in cold weather, split-log palisades and dark broad log houses, fir forest beyond a broad frozen river, fur and firewood traders, thin grey-blue light. |
| Vlandia | `town_vlandia.png` | A Vlandian western market town, early feudal grey stone gate and squat square tower, steep timber-framed roofs, carts and dyed wool stalls in a cobbled square, soft overcast daylight. |

## In-game check

1. On a test save with Random events enabled, run `loa.events`. Confirm that `town_wait` appears in the trigger chances and that the 42 `loa:town_*` entries are listed.
2. Visit an Aserai town with a character of a different culture. Enter when the shared event cooldowns are clear and repeat visits across several days. Confirm that a natural town arrival dilemma belongs to the town's culture.
3. Use **Wait here for some time** and let several campaign days pass. Confirm that a waiting dilemma has the same Aserai painting. Close the event and check that waiting can resume. Repeat with a town of another culture to check that its painting changes. Try waiting in a castle or village to check that neither rolls town waiting events.
4. To check a specific branch or illustration, run `loa.fire_event loa:town_aserai_date_baskets` and `loa.fire_event loa:town_aserai_road_names`. The first displays a Trade check, a smaller guaranteed payment and a way to leave. The second offers two pieces of local lore. Both show the same painting. Forced events bypass the normal trigger and culture checks.
5. Disable **Random events** and repeat natural arrivals and waits. The new random dilemmas should stop. Load an existing save to check that LOA still reads its event cooldowns.
