# Art needed

See [LOA art direction and image generation](art-direction.md) for visual references, reusable prompts, and export checks.

Before adding a row for a new event or decision, check whether an existing image fits it. Most events can reuse a shared scene such as a campfire, a road, a guild hall table or a letter.

Struck-through entries have finished artwork. Integration work is listed where the screen or map still needs to use the new files.

Rows 167 to 194 and the new decision, leveled trait and trait dilemma art are in `LOA_Officers_Legacy_Traits_Art.zip`. Extract it into `src/LOA.Core/_Module/`.

The named artifacts in rows 120 to 122, the batch 2 attachments and decisions, and the expedition art are in `LOA_Art_Pass_120-166.zip`. Extract it into `src/LOA.Core/_Module/`.

Rows 105 to 116 are covered by `LOA_Art_Pass_105-116.zip`. Extract it at the repository root to preserve both modules' paths.

## Contract map icons (C09)

The icons are drawn by `src/LOA.Core/_Module/GUI/Prefabs/LoaContractMapIcons.xml` and sit above towns that have work on offer. They should be large and readable from a zoomed-out map, in the spirit of Crusader Kings 3's map icons. Each icon is a round badge with a work-type symbol on it.

| # | Piece | Placeholder now | Where it's set | Size on screen | Notes |
| --- | --- | --- | --- | --- | --- |
| 1 | ~~Badge backing~~ | `BlankWhiteCircle` tinted `#1A1410E6` | prefab | 90 x 90 | A dark shield or disc to set the symbol on. Should read over any terrain |
| 2 | ~~Badge frame~~ | `BlankWhiteCircleOutlined` tinted gold `#D4AF5AFF` | prefab | 90 x 90 | A gold rim. A version per giver (notable or lord) would be a nice extra |
| 3 | ~~Badge hover state~~ | none. The cursor change is the only feedback | prefab | 90 x 90 | A brighter rim or glow on hover |
| 4 | ~~Pointer or tail~~ | none | prefab | about 20 x 24 | Optional. A small tail under the badge so it points at the town |
| 5 | ~~Work icon: fight (the default for `beat_parties`)~~ | `General\TroopTypeIcons\icon_troop_type_infantry` | `ContractTemplate.DefaultIcon` | 56 x 56 | Crossed swords |
| 6 | ~~Work icon: delivery (the default for `deliver`)~~ | `General\Icons\Coin@2x` | `ContractTemplate.DefaultIcon` | 56 x 56 | A crate or cart |
| 7 | ~~Work icon: Clear the road (`loa:clear_the_road`)~~ | the fight default | contracts.xml, `icon=""` (not set) | 56 x 56 | A road with a sword, or a broken cart |
| 8 | ~~Work icon: Restore order (`loa:restore_order`)~~ | `SPGeneral\MapOverlay\Settlement\icon_security` | contracts.xml `icon=` | 56 x 56 | A club and a torch, or a town watch badge |
| 9 | ~~Work icon: Grain for the town (`loa:supply_run`)~~ | `General\Icons\Food` | contracts.xml `icon=` | 56 x 56 | A sheaf of grain or a sack |
| 10 | ~~Work icon: Defend a village (`loa:defend_villages`)~~ | `General\Icons\Militia` | contracts.xml `icon=` | 56 x 56 | A shield in front of a hut |
| 11 | ~~Work icon: Hunt the bandits (`loa:hunt_bandits`)~~ | `General\Icons\quest_target_icon` | contracts.xml `icon=` | 56 x 56 | A bounty notice or a target over a mask |
| 12 | ~~Work icon: escort (the default for `escort`, C10)~~ | `General\TroopTypeIcons\icon_troop_type_cavalry` | `ContractTemplate.DefaultIcon` | 56 x 56 | A wagon with a rider beside it |
| 13 | ~~Work icon: missive (the default for `missive`, C10)~~ | `General\Icons\quest_target_icon` | `ContractTemplate.DefaultIcon` | 56 x 56 | A sealed letter with a wax seal |
| 14 | ~~Work icon: Escort a caravan (`loa:escort_caravan`, C10)~~ | the escort default | contracts.xml, `icon=""` (not set) | 56 x 56 | Can share row 12's art |
| 15 | ~~Work icon: Bounty hunt (`loa:bounty_hunt`, C10)~~ | `General\Icons\quest_target_icon` | contracts.xml `icon=` | 56 x 56 | A "wanted" poster. Should differ from row 11 |
| 16 | ~~Work icon: A missive for a lord (`loa:deliver_missive`, C10)~~ | the missive default | contracts.xml, `icon=""` (not set) | 56 x 56 | Can share row 13's art |

New contracts need a row here too, unless the type's default suits them.

### Art pass

~~Contract map icon artwork~~ is in `LOA_Contract_Map_Art_1-19a.zip`. Extract it into `src/LOA.Core/_Module/` to place the RGBA PNGs under `LoaArt/contracts/`.

- **In use.** `LoaContractMapIcons.xml` draws these PNGs with `LoaArtWidget`: the badge (swapped for `badge_hover` while the cursor is over it), the work symbol, a row of stars for the tier, and the tail. A contract names its symbol with `art=""` (`ContractTemplate.DefaultArt` gives each type's). The vanilla sprites in rows 5 to 16 are only drawn when a contract's PNG is missing.

| # | Piece | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 17 | ~~Badge (backing and frame in one)~~ | `badge.png` | 180 x 180 | Replaces rows 1 and 2 |
| 18 | ~~Badge on hover~~ | `badge_hover.png` | 180 x 180 | Replaces row 3 |
| 19 | ~~Pointer~~ | `tail.png` | 40 x 48 | Row 4 |
| 19b | ~~Tier star~~ | `star.png` | 32 x 32, shown at 13 x 13 | Painted gold star with a dark edge. One per tier across the badge's lower half. |
| 19a | ~~Work symbols~~ | `fight.png`, `delivery.png`, `escort.png`, `missive.png`, `restore_order.png`, `bounty_hunt.png` (Clear the road, Defend a village and Hunt the bandits now use `fight.png`, and Grain for the town uses `delivery.png`) | 112 x 112 each | Rows 5 to 16. Transparent background, one strong silhouette each, light on dark so it reads over the badge |

## Camp and bands screen (U01)

Finished camp art is available in these packs.

- Extract `LOA_Camp_Buildings.zip` into `src/LOA.Core/_Module/LoaArt/camp/`.
- Extract `LOA_Camp_Art_25-31.zip` and `LOA_Camp_Art_31-60.zip` into `src/LOA.Core/_Module/`.

Rows 19b, 61 and 62 are in `LOA_Artifact_Art_19b_61-62.zip`. Extract it into `src/LOA.Core/_Module/`.

The window is drawn by `src/LOA.Core/_Module/GUI/Prefabs/LoaCampScreen.xml`, laid out after CK3's holding screen. Its own art is plain PNG files under `src/LOA.Core/_Module/LoaArt/`, loaded at run time by `LoaArtWidget` (`src/LOA.Core/UI/Camp/LoaArt.cs`). To replace a piece, overwrite its PNG at the same size. No sprite sheet is needed.

The Messenger officer uses the existing sealed-letter `LoaArt/contracts/missive.png` in the standard square officer art slots.

The placeholders are flat shapes drawn by `tools/art/draw_placeholders.py`. Run it with `python tools/art/draw_placeholders.py [camp] [ui] [purpose] [attachment] [officer] [artifact]`. It only writes files that don't exist yet, so painted art is kept. Add `--force` to overwrite the groups named.

The backdrop (`camp/backdrop.png`) and the command tent (`camp/command_tent.png` and `_building`) are painted already, so they have no rows.

Save art as 32-bit RGBA PNGs where you can. The engine draws 24-bit RGB PNGs with red and blue swapped, so the loader converts them to 32-bit when it reads them (`PngRgba.cs`) and logs a line saying so. That costs a little load time, nothing more.

Content packs set a building's art with `art="<module id>/<path without .png>"` on its `<Upgrade>`. While a tier of that building is under way, the screen shows `<path>_building.png` instead. A missing file falls back to `LOA/LoaArt/camp/default`.

| # | Piece | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 20 | ~~Quartermaster's wagons~~ | `LoaArt/camp/quartermasters_wagons.png` and `_building` | 260 x 190 each | |
| 21 | ~~Barracks tents~~ | `LoaArt/camp/barracks_tents.png` and `_building` | 260 x 190 each | |
| 22 | ~~Surgeon's tent~~ | `LoaArt/camp/surgeons_tent.png` and `_building` | 260 x 190 each | |
| 23 | ~~Scouts' lodge~~ | `LoaArt/camp/scouts_lodge.png` and `_building` | 260 x 190 each | |
| 24 | ~~War chest~~ | `LoaArt/camp/war_chest.png` and `_building` | 260 x 190 each | |
| 25 | ~~Default building~~ | `LoaArt/camp/default.png` and `_building` | 260 x 190 each | For pack buildings with no art |
| 26 | ~~Free slot~~ | `LoaArt/ui/slot_empty.png` | 96 x 96 | A cleared plot with a "+" |
| 27 | ~~Locked slot~~ | `LoaArt/ui/slot_locked.png` | 96 x 96 | A padlock or a roped-off plot |
| 28 | ~~Tier diamonds~~ | `LoaArt/ui/tier_on.png`, `tier_off.png`, `tier_next.png` | 64 x 64 each | One each for built, not built, and the next tier to build |
| 29 | ~~Label icon~~ | `LoaArt/ui/label_icon.png` | 48 x 48 | The small diamond on each building's name plate |
| 30 | ~~Header plate~~ | `LoaArt/ui/plate.png` | 300 x 44, drawn at 760 x 60 | Behind the window title |
| 31 | ~~Side tabs~~ | `LoaArt/ui/tab_camp.png`, `tab_bands.png`, `tab_purpose.png`, `tab_officers.png` | 64 x 64 each | A tent, a banner, a compass and a figure with a chain of office. All sidebar icons render at 56 x 56 in 76 x 80 rows. The dividers and selection mark use existing Gauntlet sprites. |
| 32 | ~~Purpose: Mercenaries~~ | `LoaArt/purpose/mercenary.png` | 96 x 96 | A round medallion. Placeholder: a sword over a coin |
| 33 | ~~Purpose: Explorers~~ | `LoaArt/purpose/explorer.png` | 96 x 96 | A compass rose |
| 34 | ~~Purpose: Freebooters~~ | `LoaArt/purpose/freebooter.png` | 96 x 96 | A loot sack |
| 35 | ~~Purpose: Scholars~~ | `LoaArt/purpose/scholar.png` | 96 x 96 | An open book |
| 36 | ~~Purpose: Legitimists~~ | `LoaArt/purpose/legitimist.png` | 96 x 96 | A crown |
| 37 | ~~Purpose: Brigands~~ | `LoaArt/purpose/brigand.png` | 96 x 96 | A mask |
| 38 | ~~Purpose: default~~ | `LoaArt/purpose/default.png` | 96 x 96 | For pack purposes with no `art=`. A plain banner |
| 39 | ~~Level underline~~ | `LoaArt/ui/level_underline.png` | 30 x 3 | In use: drawn under the tier diamond on show in `LoaCampScreen.xml`. |
| 61 | ~~Side tab: Artifacts (C14)~~ | `LoaArt/ui/tab_artifacts.png` | 64 x 64 | Painted chalice with an inset gem. |
| 121 | ~~Side tab: Decisions (C16)~~ | `LoaArt/ui/tab_decisions.png` | 64 x 64 | Ivory quill over a folded order with a red wax seal, in a bronze octagon. Transparent PNG, shown at 56 × 56. |
| 122 | ~~Side tab: Stories (C17)~~ | `LoaArt/ui/tab_stories.png` | 64 x 64 | Open leather journal with a teal ribbon, in a bronze octagon. Transparent PNG, shown at 56 × 56 when a story is under way. |
| 62 | ~~Artifacts by type and rarity (C12)~~ | `LoaArt/artifact/<type>.png` for helm, armour, blade, circlet, charm, standard, war_table, reliquary and trophy_rack, plus `default.png`, and the rarity rings `LoaArt/artifact/frame/{masterwork,famed,illustrious}.png` | 96 x 96 | Painted object in a grey medallion. The screen draws the ring for its rarity over it (blue; violet with 3 stars; gold with 5 stars), so one picture serves every rarity. A unique can name its own `art=`, with its own ring painted in |

These pieces still use vanilla art, and can stay that way:

- the window panel (`Frame1Brush`, vanilla's default panel and stone frame);
- the frames (`frame_9`);
- the band grow and shrink arrows (`SPGeneral\SPScoreboard\arrow_up` and `arrow_down`, in `LoaCamp.xml`);
- the provisions and bonus icons (`General\Icons\Food@2x`, `Party@2x`, `TroopCost@2x`, `PartyCost@2x`, `Health@2x`, `Health_Sick@2x`);
- the buttons (`Popup.Done.Button.NineGrid`, `Popup.Cancel.Button`);
- the list fields (`scrollable_field_9`);
- the portrait slot.

Optional later: a strength bar for each band.

### Attachments and officers

Attachments are square tiles and officer posts are round medallions, set by `art=` on `<Attachment>` and `<Officer>`. A missing file falls back to the default. The screen draws attachments at 54 x 54 in the building's row and 48 x 48 in the detail panel. It draws posts at 64 x 64 in the list and 48 x 48 in the post panel. Draw them at 96 x 96.

| # | Piece | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 40 | ~~Spare axles~~ | `LoaArt/attachment/spare_axles.png` | 96 x 96 | Quartermaster's wagons. A spare wheel |
| 41 | ~~Reserve stores~~ | `LoaArt/attachment/reserve_stores.png` | 96 x 96 | Wagons. Stacked crates |
| 42 | ~~Sutler's cart~~ | `LoaArt/attachment/sutlers_cart.png` | 96 x 96 | Wagons, mercenary purpose. A covered cart |
| 43 | ~~Guard posts~~ | `LoaArt/attachment/guard_posts.png` | 96 x 96 | Barracks. A spear and a brazier |
| 44 | ~~Drill posts~~ | `LoaArt/attachment/drill_posts.png` | 96 x 96 | Barracks. A training dummy |
| 45 | ~~Herb carts~~ | `LoaArt/attachment/herb_carts.png` | 96 x 96 | Surgeon's tent. A leaf |
| 46 | ~~Kennels~~ | `LoaArt/attachment/kennels.png` | 96 x 96 | Scouts' lodge. A paw print; the placeholder is dark on dark |
| 47 | ~~Climbing gear~~ | `LoaArt/attachment/climbing_gear.png` | 96 x 96 | Scouts' lodge, explorer purpose. A coiled rope and a pick |
| 48 | ~~Ledger clerks~~ | `LoaArt/attachment/ledger_clerks.png` | 96 x 96 | War chest. A ledger and quill |
| 49 | ~~Ransom cages~~ | `LoaArt/attachment/ransom_cages.png` | 96 x 96 | War chest, brigand purpose. A barred cage |
| 50 | ~~Letters of claim~~ | `LoaArt/attachment/letters_of_claim.png` | 96 x 96 | War chest, legitimist purpose. A sealed scroll |
| 123 | ~~Pack mules (batch 2)~~ | `LoaArt/attachment/pack_mules.png` | 96 x 96 | Quartermaster's wagons. A laden mule |
| 124 | ~~Smokehouse wagon (batch 2)~~ | `LoaArt/attachment/smokehouse_wagon.png` | 96 x 96 | Wagons. Hanging smoked hams |
| 125 | ~~Remount string (batch 2)~~ | `LoaArt/attachment/remount_string.png` | 96 x 96 | Wagons. A horse's head with a lead rope |
| 126 | ~~Armourer's wagon (batch 2)~~ | `LoaArt/attachment/armourers_wagon.png` | 96 x 96 | Wagons. An anvil and a mail shirt |
| 127 | ~~Shield-wall yard (batch 2)~~ | `LoaArt/attachment/shield_wall_yard.png` | 96 x 96 | Barracks. Two overlapping round shields |
| 128 | ~~Archery butts (batch 2)~~ | `LoaArt/attachment/archery_butts.png` | 96 x 96 | Barracks. A straw target with arrows in it |
| 129 | ~~Horse lines (batch 2)~~ | `LoaArt/attachment/horse_lines.png` | 96 x 96 | Barracks. A horseshoe on a picket post |
| 130 | ~~Riding range (batch 2)~~ | `LoaArt/attachment/riding_range.png` | 96 x 96 | Barracks. A horseman's bow and a target on a pole |
| 131 | ~~Veterans' mess (batch 2)~~ | `LoaArt/attachment/veterans_mess.png` | 96 x 96 | Barracks. A dented tankard on a scarred table |
| 132 | ~~Recruiting table (batch 2)~~ | `LoaArt/attachment/recruiting_table.png` | 96 x 96 | Barracks. A drum and a ledger |
| 133 | ~~Stretcher bearers (batch 2)~~ | `LoaArt/attachment/stretcher_bearers.png` | 96 x 96 | Surgeon's tent. A canvas stretcher |
| 134 | ~~Bonesetter's bench (batch 2)~~ | `LoaArt/attachment/bonesetters_bench.png` | 96 x 96 | Surgeon's tent. A splint and bandage |
| 135 | ~~Arrow-pullers (batch 2)~~ | `LoaArt/attachment/arrow_pullers.png` | 96 x 96 | Surgeon's tent. Tongs holding a barbed arrowhead |
| 136 | ~~Farrier-surgeon (batch 2)~~ | `LoaArt/attachment/farrier_surgeon.png` | 96 x 96 | Surgeon's tent. A horseshoe crossed with a lancet |
| 137 | ~~Quarantine tent (batch 2)~~ | `LoaArt/attachment/quarantine_tent.png` | 96 x 96 | Surgeon's tent. A small tent with a hanging lamp |
| 138 | ~~Signal horns (batch 2)~~ | `LoaArt/attachment/signal_horns.png` | 96 x 96 | Scouts' lodge. A curved horn |
| 139 | ~~Outriders' tents (batch 2)~~ | `LoaArt/attachment/outriders_tents.png` | 96 x 96 | Scouts' lodge. A pennant on a lance |
| 140 | ~~Hunters' camp (batch 2)~~ | `LoaArt/attachment/hunters_camp.png` | 96 x 96 | Scouts' lodge. A brace of game birds |
| 141 | ~~Map-maker's table (batch 2)~~ | `LoaArt/attachment/mapmakers_table.png` | 96 x 96 | Scouts' lodge. A sketch map and dividers |
| 142 | ~~Skirmish range (batch 2)~~ | `LoaArt/attachment/skirmish_range.png` | 96 x 96 | Scouts' lodge. An arrow in a tree stump |
| 143 | ~~Loot wagons (batch 2)~~ | `LoaArt/attachment/loot_wagons.png` | 96 x 96 | War chest. A cart heaped with arms and plate |
| 144 | ~~Iron strongbox (batch 2)~~ | `LoaArt/attachment/iron_strongbox.png` | 96 x 96 | War chest. A bolted iron chest |
| 145 | ~~Banner fund (batch 2)~~ | `LoaArt/attachment/banner_fund.png` | 96 x 96 | War chest. A furled banner and coins |
| 146 | ~~Bounty for prowess (batch 2)~~ | `LoaArt/attachment/prowess_bounty.png` | 96 x 96 | War chest. A purse tied with a red ribbon |
| 147 | ~~Repair fund (batch 2)~~ | `LoaArt/attachment/repair_fund.png` | 96 x 96 | War chest. A jeweller's hammer and a gem |
| 51 | ~~Attachment default~~ | `LoaArt/attachment/default.png` | 96 x 96 | For pack attachments with no art. A hammer |
| 52 | ~~Captain of the guard~~ | `LoaArt/officer/captain_of_the_guard.png` | 96 x 96 | A shield |
| 53 | ~~Master-at-arms~~ | `LoaArt/officer/master_at_arms.png` | 96 x 96 | Crossed swords |
| 54 | ~~Chief forager~~ | `LoaArt/officer/chief_forager.png` | 96 x 96 | Ears of grain |
| 55 | ~~Physician~~ | `LoaArt/officer/physician.png` | 96 x 96 | A bowl and a red cross |
| 56 | ~~Huntsman~~ | `LoaArt/officer/huntsman.png` | 96 x 96 | A bow and arrow |
| 57 | ~~Paymaster~~ | `LoaArt/officer/paymaster.png` | 96 x 96 | A stack of coins |
| 58 | ~~Man-haggler~~ | `LoaArt/officer/man_haggler.png` | 96 x 96 | Chain links |
| 59 | ~~Chronicler~~ | `LoaArt/officer/chronicler.png` | 96 x 96 | A page and a quill |
| 113 | ~~Spymaster (C21)~~ | `LoaArt/officer/spymaster.png` | 96 x 96 | Painted eye and half-mask medallion. Opens with the command tent's second tier. |
| 167 | ~~Sword master (batch 5)~~ | `LoaArt/officer/sword_master.png` | 96 x 96 | A single upright arming sword. Opens with the barracks' second tier. |
| 168 | ~~Champion (batch 5)~~ | `LoaArt/officer/champion.png` | 96 x 96 | A greatsword over a laurel. Freebooters and brigands only. Opened by the veterans' mess. |
| 169 | ~~Bodyguard captain (batch 5)~~ | `LoaArt/officer/bodyguard_captain.png` | 96 x 96 | A round shield over a crown. Legitimists and mercenaries only. Opens with the barracks' fourth tier. |
| 170 | ~~Shield sergeant (batch 5)~~ | `LoaArt/officer/shield_sergeant.png` | 96 x 96 | Three overlapping kite shields. Mercenaries and legitimists only. Opened by the shield-wall yard. |
| 171 | ~~Pike master (batch 5)~~ | `LoaArt/officer/pike_master.png` | 96 x 96 | Two crossed pikes. Mercenaries only. Opens with the barracks' third tier. |
| 172 | ~~Master of horse (batch 5)~~ | `LoaArt/officer/master_of_horse.png` | 96 x 96 | A horse's head and a horseshoe. Explorers and legitimists only. Opened by the horse lines. |
| 173 | ~~Master bowman (batch 5)~~ | `LoaArt/officer/master_bowman.png` | 96 x 96 | A drawn longbow over a target. Explorers and brigands only. Opened by the archery butts. |
| | Marine captain | `LoaArt/officer/marine_captain.png` | 96 x 96 | A boarding grapnel crossed with a short sword. War Sails. Opened by barracks tents tier 2. |
| | Sailing master | `LoaArt/officer/sailing_master.png` | 96 x 96 | A ship's wheel over a sail. War Sails. Opened by the quartermaster's wagons tier 2. |
| 174 | ~~Camp button on the map bar (batch 5)~~ | `LoaArt/ui/mapbar_camp.png` | 64 x 64 RGBA, fitted into the bar's icon space | A tent in the style of vanilla's bar icons: a pale, flat silhouette on a transparent canvas, no frame (the bar draws the clan button's frame around it). Until it exists the bar shows `LoaArt/ui/tab_camp.png`; `Integration/CampMapButton.cs` names the file to use. |
| 60 | ~~Officer default~~ | `LoaArt/officer/default.png` | 96 x 96 | For pack posts with no art. A plain figure |

The screen draws these states with overlays, so they need no separate art: not built (shaded), idle (a red wash), under way (a gold bar) and chosen (a gold frame). Optional later:

- an aptitude pip or gem in five steps, Terrible to Excellent. The steps are text now;
- an empty portrait frame for a post with no holder. The row shows the post's icon instead.

## Events, starts, decisions and unique artifacts (C15 to C20)

Rows 63 to 104 are in `LOA_Story_Art_63-104.zip`. Extract it into `src/LOA.Core/_Module/` to install the artwork.

Every event, start, decision and unique artifact already names its own art file. Until a file exists, the screen shows the placeholder, so each piece only has to be saved at its path to appear. To share one picture between several, point their `art=` at the same file.

### Start screen

The picture on the right of the start screen (`LoaStartScreen.xml`). Falls back to `event/default` when the named file is absent.

| # | Piece | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 63 | ~~Varek the Exile (`loa:varek`)~~ | `LoaArt/start/varek.png` | 380 x 580 | Varek in Sturgian mail with his axe, a northern road behind him. Portrait, as in CK3's start screen |
| 64 | ~~A Random Adventurer (`loa:random_adventurer`)~~ | `LoaArt/start/random.png` | 380 x 580 | No longer shipped (the start was removed). Kept for packs that add a random start. A faceless traveller at a crossroads, signposts to every culture |
| 65 | ~~Make Your Own (`loa:custom_adventurer`)~~ | `LoaArt/start/custom.png` | 380 x 580 | An empty campfire, gear laid out to choose from. Portrait, as in CK3's start screen |

### Events

The big picture in the event window (`LoaEventScreen.xml`), in the style of CK3's event art. Falls back to `event/default` when the named file is absent.

The seven shared culture town paintings are 760 × 760 PNGs. Each culture's arrival and waiting dilemmas use the same painting.

Batch 3: an event with an actor shows the player and the actor as 3D figures in front of its art, as CK3 does: each stands in a 380 x 700 strip along the bottom-left and bottom-right of the picture. Art for those events works best as a scene with no one in the foreground and quiet lower corners. Words Around the Fire (73), A Favour Asked (77) and A Claim on Your Gear (79) now have actors, and their current paintings put people where the figures stand, so they may want repainting as backgrounds. The figures need no art.

Batch 6: events can now say `figures="player"`, which stands the 3D player in the bottom-left 380 x 700 strip even with no actor. All LOA events in `events.xml`, `landing.xml`, `npc_adventurers.xml` and `varek.xml` (rows 66 to 72, 74 to 76, 78, 80 to 93, 114 and 115) now use it, so the left third of their finished art is partly covered. If anything important sits there, it may want repainting or flipping. The new rows 188 to 194 are drawn for it.

| # | Event | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 66 | ~~A Washed-Out Ford (`loa:washed_out_ford`)~~ | `LoaArt/event/washed_out_ford.png` | 760 x 760 | A river in spate over a broken ford, carts stuck on the bank |
| 67 | ~~Snow in the Pass (`loa:snowbound_pass`)~~ | `LoaArt/event/snowbound_pass.png` | 760 x 760 | A mountain pass deep in snow, men leading horses |
| 68 | ~~The Wall of Sand (`loa:sandstorm`)~~ | `LoaArt/event/sandstorm.png` | 760 x 760 | A brown wall of sand rolling over a desert column |
| 69 | ~~Too Quiet a Road (`loa:roadside_ambush`)~~ | `LoaArt/event/roadside_ambush.png` | 760 x 760 | A wooded road, shapes waiting behind the trees |
| 70 | ~~Spoiled Stores (`loa:spoiled_stores`)~~ | `LoaArt/event/spoiled_stores.png` | 760 x 760 | Opened sacks and barrels gone bad in a supply tent |
| 71 | ~~Lame Horses (`loa:lame_horses`)~~ | `LoaArt/event/lame_horses.png` | 760 x 760 | A farrier lifting a hoof, horses picketed behind |
| 72 | ~~A Stranger at the Fire (`loa:stranger_at_camp`)~~ | `LoaArt/event/stranger_at_camp.png` | 760 x 760 | A hooded stranger sitting down at the company's fire |
| 73 | ~~Words Around the Fire (`loa:officers_quarrel`)~~ | `LoaArt/event/officers_quarrel.png` | 760 x 760 | Two officers on their feet across a fire, the men watching |
| 74 | ~~Caught in the Night (`loa:deserters_caught`)~~ | `LoaArt/event/deserters_caught.png` | 760 x 760 | Sentries with torches holding two deserters |
| 75 | ~~Fever in the Tents (`loa:camp_fever`)~~ | `LoaArt/event/camp_fever.png` | 760 x 760 | A sick tent, men on pallets, a healer between them |
| 76 | ~~A Challenge in the Ring (`loa:camp_wrestling`)~~ | `LoaArt/event/camp_wrestling.png` | 760 x 760 | Two men wrestling in a ring of cheering soldiers |
| 77 | ~~A Favour Asked (`loa:follower_request`)~~ | `LoaArt/event/follower_request.png` | 760 x 760 | A camp follower asking something of the captain |
| 78 | ~~A Name on the Blade (`loa:artifact_old_owner`)~~ | `LoaArt/event/artifact_old_owner.png` | 760 x 760 | A blade held to firelight, an old name cut in it |
| 79 | ~~A Claim on Your Gear (`loa:artifact_rival_claim`)~~ | `LoaArt/event/artifact_rival_claim.png` | 760 x 760 | A stranger pointing at the company's prized gear |
| 80 | ~~The Wandering Smith (`loa:wandering_smith`)~~ | `LoaArt/event/wandering_smith.png` | 760 x 760 | A travelling smith with a cart forge by the road |
| 81 | ~~A Merchant in Need (`loa:merchant_in_need`)~~ | `LoaArt/event/merchant_in_need.png` | 760 x 760 | A merchant beside a broken wagon, waving the company down |
| 82 | ~~Dice in the Tavern (`loa:tavern_gambler`)~~ | `LoaArt/event/tavern_gambler.png` | 760 x 760 | Dice on a tavern table, coins and eager faces |
| 83 | ~~Refugees on the Road (`loa:refugees_on_road`)~~ | `LoaArt/event/refugees_on_road.png` | 760 x 760 | Families with bundles and carts on a muddy road |
| 84 | ~~Picking the Field (`loa:battlefield_spoils`)~~ | `LoaArt/event/battlefield_spoils.png` | 760 x 760 | Men picking over a battlefield at dusk |
| 85 | ~~A Grateful Patron (`loa:contract_bonus`)~~ | `LoaArt/event/contract_bonus.png` | 760 x 760 | A patron handing over a heavy purse |
| 86 | ~~The Witness (`loa:ob_witness_talk`)~~ | `LoaArt/event/ob_witness_talk.png` | 760 x 760 | The Oathbreaker's Debt: a nervous witness in a back room |
| 87 | ~~The Debt Called In (`loa:ob_confrontation`)~~ | `LoaArt/event/ob_confrontation.png` | 760 x 760 | The Oathbreaker's Debt: a face-off in a hall |
| 88 | ~~A Purse in the Dark (`loa:ob_payment`)~~ | `LoaArt/event/ob_payment.png` | 760 x 760 | The Oathbreaker's Debt: a purse passed in a dark alley |
| 89 | ~~The Exile's Road (`loa:varek_intro`)~~ | `LoaArt/event/varek_intro.png` | 760 x 760 | Varek on a northern road, his grandfather's axe on his back |
| 90 | ~~Haldvar's Hall (`loa:varek_allies`)~~ | `LoaArt/event/varek_allies.png` | 760 x 760 | A Sturgian jarl's hall at Varcheg, Haldvar on his high seat |
| 91 | ~~The Grey Wolves (`loa:varek_rival_word`)~~ | `LoaArt/event/varek_rival_word.png` | 760 x 760 | A rival company under a grey wolf banner |
| 92 | ~~The Price of Tyal (`loa:varek_choice`)~~ | `LoaArt/event/varek_choice.png` | 760 x 760 | A letter unrolled on a camp table by candlelight |
| 93 | ~~The Gates of Tyal (`loa:varek_tyal_gates`)~~ | `LoaArt/event/varek_tyal_gates.png` | 760 x 760 | Tyal's wooden gates, the company drawn up before them |
| 114 | ~~Lands Lost (`loa:realm_lost`, C24)~~ | `LoaArt/event/realm_lost.png` | 760 x 760 | An empty hall with a fallen banner; the company's wagons waiting outside |
| 115 | ~~Beaten to the Board (`loa:rival_took_contract`, C25)~~ | `LoaArt/event/rival_took_contract.png` | 760 x 760 | A town contract board with one notice freshly torn down; a rival company riding out of the gate behind |
| 188 | ~~A Likeness in Oils (`loa:portrait_painter`, batch 6)~~ | `LoaArt/event/portrait_painter.png` | 760 x 760 | A painter's easel in a sunny town square, brushes and a half-finished canvas turned away from the viewer. No one in the foreground; leave the left third quiet for the player |
| 189 | ~~Steel at Dawn (`loa:morning_drill`, batch 6)~~ | `LoaArt/event/morning_drill.png` | 760 x 760 | Lines of soldiers drilling with wooden swords on a misty field at dawn, in the middle distance. Left third quiet for the player |
| 190 | ~~A Tale by the Fire (`loa:fireside_tale`, batch 6)~~ | `LoaArt/event/fireside_tale.png` | 760 x 760 | Soldiers seated round a big campfire at night, cups raised, all looking left towards where the player stands. Left third quiet |
| 191 | ~~A Face in Still Water (`loa:still_water`, batch 6)~~ | `LoaArt/event/still_water.png` | 760 x 760 | A still forest stream at first light, mist on the water, the camp's tents faint behind. Left third quiet for the player |
| 192 | ~~The Field is Ours (`loa:victory_speech`, batch 6)~~ | `LoaArt/event/victory_speech.png` | 760 x 760 | A battlefield at dusk, smoke and broken banners, soldiers raising weapons in the middle distance. Left third quiet for the player |
| 193 | ~~A Hard Lesson (`loa:hard_lesson`, batch 6)~~ | `LoaArt/event/hard_lesson.png` | 760 x 760 | A grey camp after a defeat: bandaged men by low fires, a torn banner on a pole. Left third quiet for the player |
| 194 | ~~Your Name in a Song (`loa:minstrels_verse`, batch 6)~~ | `LoaArt/event/minstrels_verse.png` | 760 x 760 | A crowded tavern, a minstrel with a lute on a table in the middle distance, a painted dragon on the wall behind. Left third quiet for the player |

### Contract skill challenges

The seven challenge backgrounds, two Sword Sisters decision cards, and expedition return background are in `LOA_Contract_Challenge_Art.zip`. Extract it into `src/LOA.Core/_Module/`.

These are 760 × 760 dilemma backgrounds. The player and patron tableaux overlay the lower-left and lower-right, so leave those areas quiet and keep foreground people out of the paint. Put the key prop near the upper centre where it will stay visible.

| Dilemma | File | Size | Notes |
| --- | --- | --- | --- |
| ~~The Wrong Seal~~ | `LoaArt/event/contract_challenge_criminal.png` | 760 × 760 | A customs wax seal and ledger under a single lantern in a back room. |
| ~~A Map of Old Scars~~ | `LoaArt/event/contract_challenge_battle.png` | 760 × 760 | A campaign table with a village map and stones marking troop positions. |
| ~~Tracks in the Verge~~ | `LoaArt/event/contract_challenge_hunt.png` | 760 × 760 | Boot prints split at a dry stream bed, with scrub and broken reeds. |
| ~~A Merchant's Measure~~ | `LoaArt/event/contract_challenge_trade.png` | 760 × 760 | An old weighhouse with a set of scales and sacks left along the back wall. |
| ~~One Set of Orders~~ | `LoaArt/event/contract_challenge_escort.png` | 760 × 760 | A hitching yard at dawn with a wagon, tack and rolled route orders. |
| ~~The Courtesy Copy~~ | `LoaArt/event/contract_challenge_missive.png` | 760 × 760 | A folded letter bearing wax and a draft of its salutation on a writing desk. |
| ~~The Supply Track~~ | `LoaArt/event/contract_challenge_raid.png` | 760 × 760 | Deep wagon ruts on a woodland rise, with distant watchfires in the upper background. |

### Decisions

The 924 × 626 detail panel displays the selected decision's square art at 96 × 96 in its header. The 650-wide list uses 44-high rows with the title and availability only. The new adaptations use existing decision icons until their own art is installed, with `decision/default` (96 × 96) as the final fallback.

| # | Decision | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 94 | ~~Hold a camp feast (`loa:hold_camp_feast`)~~ | `LoaArt/decision/hold_camp_feast.png` | 128 x 128 | A long table, roast and ale |
| 95 | ~~Pay the men a bonus (`loa:pay_bonus`)~~ | `LoaArt/decision/pay_bonus.png` | 128 x 128 | A paymaster counting coins into hands |
| 96 | ~~Drill the company hard (`loa:drill_company`)~~ | `LoaArt/decision/drill_company.png` | 128 x 128 | A shield wall drilling in the mud |
| 97 | ~~Put word out for old debts (`loa:seek_old_debts`)~~ | `LoaArt/decision/seek_old_debts.png` | 128 x 128 | A messenger with sealed letters |
| 115 | ~~Found a realm (`loa:found_realm`, C24)~~ | `LoaArt/decision/found_realm.png` | 128 x 128 | A new banner raised over a keep's walls |
| 116 | ~~Abandon your realm (`loa:abandon_realm`, C24)~~ | `LoaArt/decision/abandon_realm.png` | 128 x 128 | A crown left on an empty throne |
| 150 | Give up adventuring (`loa:give_up_adventuring`) | `LoaArt/decision/give_up_adventuring.png` | 128 x 128 | Placeholder: a copy of the abandon art. A pack mule unloaded outside a farmhouse door, the road behind |
| 148 | ~~Drill in the legion's manner (`loa:legion_drill`, batch 2)~~ | `LoaArt/decision/legion_drill.png` | 128 x 128 | Infantry in a tight testudo on a dusty drill field |
| 149 | ~~Swear the winter oath (`loa:winter_oath`, batch 2)~~ | `LoaArt/decision/winter_oath.png` | 128 x 128 | Sturgian warriors passing a drinking horn by a fire in the snow |
| 150 | ~~Hire caravan guides (`loa:caravan_guides`, batch 2)~~ | `LoaArt/decision/caravan_guides.png` | 128 x 128 | A robed guide pointing across dunes to a distant well |
| 151 | ~~Hold a tourney in camp (`loa:camp_tourney`, batch 2)~~ | `LoaArt/decision/camp_tourney.png` | 128 x 128 | Two riders with couched lances meeting on a cleared field |
| 152 | ~~Drill forest ambushes (`loa:forest_ambush_drills`, batch 2)~~ | `LoaArt/decision/forest_ambush_drills.png` | 128 x 128 | Archers crouched among ferns and tall trees at dawn |
| 153 | ~~Ride the steppe circuit (`loa:steppe_ride`, batch 2)~~ | `LoaArt/decision/steppe_ride.png` | 128 x 128 | Horse archers shooting at a gallop across open grass |
| 154 | ~~Raise a hall of war (`loa:legacy_war_hall`, batch 2)~~ | `LoaArt/decision/legacy_war_hall.png` | 128 x 128 | A great timber hall on wagons, with banners and an armoury |
| 155 | ~~Become a captain of legend (`loa:legacy_captain`, batch 2)~~ | `LoaArt/decision/legacy_captain.png` | 128 x 128 | A captain before ranks of saluting soldiers |
| 156 | ~~Write a book of war (`loa:legacy_tactician`, batch 2)~~ | `LoaArt/decision/legacy_tactician.png` | 128 x 128 | An open book of battle maps with carved unit markers |
| 157 | ~~Map the roads of the world (`loa:legacy_pathfinder`, batch 2)~~ | `LoaArt/decision/legacy_pathfinder.png` | 128 x 128 | A detailed hand-drawn map with a compass and riding gloves |
| 158 | ~~Open a trading house (`loa:legacy_merchant_prince`, batch 2)~~ | `LoaArt/decision/legacy_merchant_prince.png` | 128 x 128 | A counting house with ledgers, scales and stacked goods |
| 159 | ~~Let the bards sing (`loa:legacy_living_legend`, batch 2)~~ | `LoaArt/decision/legacy_living_legend.png` | 128 x 128 | A bard singing in a crowded hall, a tapestry of the hero behind |
| 175 | ~~Name your heir (`loa:name_heir`, batch 6)~~ | `LoaArt/decision/name_heir.png` | 128 x 128 | A captain laying a sword in the open hands of a kneeling heir before the camp |
| 176 | ~~Restore the rightful forest rulers (`loa:restore_battania_cause`, batch 6)~~ | `LoaArt/decision/restore_battania_cause.png` | 128 x 128 | Battanian clansmen gathering under an old banner in a misty forest glade |
| 177 | ~~Crown a High King of Battania (`loa:restore_battania_realm`, batch 6)~~ | `LoaArt/decision/restore_battania_realm.png` | 128 x 128 | A torc lifted over a kneeling chieftain among standing stones |
| 178 | ~~Call the knights of Vlandia home (`loa:restore_vlandia_cause`, batch 6)~~ | `LoaArt/decision/restore_vlandia_cause.png` | 128 x 128 | Mounted knights riding through a castle gate under raised banners |
| 179 | ~~Seat a Vlandian king (`loa:restore_vlandia_realm`, batch 6)~~ | `LoaArt/decision/restore_vlandia_realm.png` | 128 x 128 | A crown on a cushion before a hall full of kneeling barons |
| 180 | ~~Raise the northern war-host (`loa:restore_sturgia_cause`, batch 6)~~ | `LoaArt/decision/restore_sturgia_cause.png` | 128 x 128 | Northern warriors with round shields on a frozen riverbank |
| 181 | ~~Seat a Sturgian ruler on the high seat (`loa:restore_sturgia_realm`, batch 6)~~ | `LoaArt/decision/restore_sturgia_realm.png` | 128 x 128 | A carved wooden high seat in a long hall lit by a fire |
| 182 | ~~Raise the horsetail standard (`loa:restore_khuzait_cause`, batch 6)~~ | `LoaArt/decision/restore_khuzait_cause.png` | 128 x 128 | A horsetail standard planted on open steppe with riders gathering |
| 183 | ~~Call the clans to choose a Khan (`loa:restore_khuzait_realm`, batch 6)~~ | `LoaArt/decision/restore_khuzait_realm.png` | 128 x 128 | Clan elders seated in a circle inside a great felt tent |
| 184 | ~~Answer the call of the Banu (`loa:restore_aserai_cause`, batch 6)~~ | `LoaArt/decision/restore_aserai_cause.png` | 128 x 128 | Riders on camels at an oasis under the banners of the great families |
| 185 | ~~Raise a new Sultan (`loa:restore_aserai_realm`, batch 6)~~ | `LoaArt/decision/restore_aserai_realm.png` | 128 x 128 | A sultan's turban and a jewelled scimitar on a palace cushion |
| 186 | ~~Restore the Calradic Empire (`loa:restore_empire_cause`, batch 6)~~ | `LoaArt/decision/restore_empire_cause.png` | 128 x 128 | A torn imperial standard raised again over legionaries |
| 187 | ~~Raise a new Emperor (`loa:restore_empire_realm`, batch 6)~~ | `LoaArt/decision/restore_empire_realm.png` | 128 x 128 | A purple cloak and a laurel wreath on the steps of a marble senate house |
| | ~~Grant the Sword Sisters a charter~~ | `LoaArt/decision/sword_sisters_charter.png` | 128 × 128 | A charter with a sword laid across the seal. Keep both shapes legible on a small card. |
| | ~~Retain the Sword Sisters' finest~~ | `LoaArt/decision/sword_sisters_veterans.png` | 128 × 128 | An armoured sister beside a saddled horse, with a second sister carrying a foot shield. Use a simple silhouette. |

#### New decisions

Use square 128 × 128 paintings with a single focal point readable at 96 × 96. Titles sit beside the artwork, so the painting needs no lettering.

| Decision | File | Subject |
| --- | --- | --- |
| ~~Practice at Arms~~ | `LoaArt/decision/practice_at_arms.png` | Two blunted blades crossing. |
| ~~Survey the Old Roads~~ | `LoaArt/decision/survey_old_roads.png` | A milestone beside an unrolled survey map. |
| ~~Settle a Market Dispute~~ | `LoaArt/decision/settle_market_dispute.png` | Two merchant seals tied to the same crate. |
| ~~Lead the Vanguard~~ | `LoaArt/decision/lead_vanguard.png` | A captain's shield with a file of infantry behind it. |
| ~~Publish the Company Chronicle~~ | `LoaArt/decision/publish_company_chronicle.png` | An open illustrated book with a quill. |
| ~~Convene the Patron Council~~ | `LoaArt/decision/convene_patron_council.png` | Sealed letters around a circular table. |
| ~~Forage Beyond Camp~~ | `LoaArt/decision/forage_beyond_camp.png` | A basket of gathered roots and greens. |
| ~~Commission a Company Ballad~~ | `LoaArt/decision/commission_company_ballad.png` | A worn lute with a folded song sheet. |
| ~~Hire a Local Guide~~ | `LoaArt/decision/hire_local_guide.png` | A guide's hand pointing to a river crossing. |
| ~~Sponsor a Company Salon~~ | `LoaArt/decision/found_company_salon.png` | A singer and a scholar sharing a lamplit tent. |
| ~~Offer the Dispossessed a Banner~~ | `LoaArt/decision/banner_for_outcasts.png` | Rough hands taking hold of a clean company standard. |

### Leveled traits

The Traits tab uses the established 76 × 80 sidebar row, with its armillary icon painted at 56 × 56. The 650-wide trait list uses 44-high rows with names and Bannerlord's star sprites. Trait art appears at 96 × 96 in the 924 × 600 detail panel. Company Purpose uses the same detail art slot with its existing artwork. The Decisions panel reuses Bannerlord's checkbox, denar and food sprites and LOA's Prestige icon.

| Asset | File | Size | Notes |
| --- | --- | --- | --- |
| ~~Traits tab~~ | `LoaArt/ui/tab_traits.png` | 64 × 64 | A brass armillary dial with three engraved marks. Transparent edges, same frame and silhouette scale as the other camp tabs. |
| ~~Arms Veteran~~ | `LoaArt/trait/arms_veteran.png` | 128 × 128 | A nicked training sword over a battered shield. Readable at 90 × 90 on the charcoal card. |
| ~~Roadwise~~ | `LoaArt/trait/roadwise.png` | 128 × 128 | A split milestone beside a folded survey map. Keep the two shapes distinct. |
| ~~Silver Tongue~~ | `LoaArt/trait/silver_tongue.png` | 128 × 128 | A silver speaking token laid over a wax-sealed market ledger. |

### Trait decision dilemmas

The six follow-ups show the player figure on the left. Leave the left third of each 760 × 760 illustration quiet and place the main subject at center-right. The game uses existing event art until the named painting is installed.

| Dilemma | File | Subject |
| --- | --- | --- |
| ~~A Blunted Blade~~ | `LoaArt/event/decision_practice_at_arms.png` | A practice sword offered across a muddy sparring yard. |
| ~~The Last Milestone~~ | `LoaArt/event/decision_survey_old_roads.png` | A leaning stone marker above a washed-out road cut. |
| ~~Two Names on the Crate~~ | `LoaArt/event/decision_settle_market_dispute.png` | Two merchants and a constable around a crate with competing marks. |
| ~~The First Rank~~ | `LoaArt/event/decision_lead_vanguard.png` | Recruits carrying practice shields into a narrow lane. |
| ~~A Book With Two Uses~~ | `LoaArt/event/decision_publish_company_chronicle.png` | A clerk's open chronicle with road sketches in the margins. |
| ~~A Place at the Table~~ | `LoaArt/event/decision_convene_patron_council.png` | Patrons with seals and folded letters at a candlelit table. |

### Road dilemmas, forging and companion invitations

The 22 dilemma backgrounds, four decision illustrations, and shared perfume bottle are in `LOA_Road_Dilemmas_Art.zip`. Extract it into `src/LOA.Core/_Module/`.

The dilemma backgrounds are 760 × 760. Leave the left third quiet for the player figure. The decision illustrations are 128 × 128, shown at 96 × 96 in the detail header. The perfume trinkets use a shared bottle illustration, shown at 60 × 60 in the collection and 96 × 96 in details. Forged inventory equipment and applicants use Bannerlord's own item models and character portraits.

| Asset | File under `LoaArt/` | Subject |
| --- | --- | --- |
| ~~Terms at the Tavern~~ | `event/wanderer_duel.png` | A practice weapon and a challenger in a tavern yard. |
| ~~Wax on Every Box~~ | `event/mystery_wares.png` | A pack mule and three wax-sealed boxes. |
| ~~Missing companion~~ | `event/mountain_missing_companion.png` | A broken trail vanishing into cloud above a steep rocky slope. |
| ~~A Scent of the Road~~ | `event/scent_of_the_road.png` | A groom holding reins beside a glassmaker's stall. |
| ~~The Carrier Oil~~ | `event/perfume_oil.png` | Linen tasting strips and two glass oil jars. |
| ~~The Heart of the Scent~~ | `event/perfume_heart.png` | Bowls of blossoms, dried lavender, and cedar shavings. |
| ~~What Remains at Dusk~~ | `event/perfume_fixative.png` | A perfumer sealing blue glass beside a pinched measure of resin. |
| ~~Perfume bottle~~ | `artifact/perfume_bottle.png` | Blue stoppered glass with thin silver wire around the neck. 128 × 128 source art. |
| ~~Smith commission~~ | `decision/commission_artifact_forge.png` | Smith's hammer and borrowed blade pattern. |
| ~~Smith collection~~ | `decision/collect_artifact_forge.png` | Finished equipment wrapped beside an anvil. |
| ~~Invite companions~~ | `decision/invite_companions.png` | Three travellers waiting outside a tavern. |
| ~~Review the shortlist~~ | `decision/review_companions.png` | A list of names on a table beside three tankards. |
| ~~The Bent Crank~~ | `event/vlandian_winches.png` | Wooden jig, pavise and crooked winding crank. |
| ~~A Bow from Living Ash~~ | `event/battanian_ash_branch.png` | Green ash and a straight billet beside a low fire. |
| ~~Doors across the Ice~~ | `event/sturgian_river_doors.png` | A makeshift wooden sled on a frozen stream. |
| ~~The Remount Line~~ | `event/khuzait_remount_line.png` | Three horses tethered in open steppe. |
| ~~The Cistern Cup~~ | `event/aserai_cistern.png` | An old stone cistern with a rope over the rim. |
| ~~The Last Watch Bell~~ | `event/imperial_watch.png` | A weathered bronze bell on a shield rack. |
| ~~A Bent Tang~~ | `event/bent_tang.png` | Disassembled sword grip and fittings on an armourer's table. |
| ~~Marks in the Reeds~~ | `event/reeds_targets.png` | White cloth markers among wind-bent reeds. |
| ~~The House with the Closed Shutters~~ | `event/quarantine_house.png` | Closed shutters and fresh bread on a doorstep. |
| ~~A Litter under Fire~~ | `event/wounded_team.png` | An empty litter and a half-loaded cart after battle. |
| ~~The Second File~~ | `event/shield_files.png` | A pair of practice ranks turning beside a shield rack. |
| ~~The Stone in the Harness~~ | `event/stone_in_harness.png` | A tipped cart, torn leather and a deep road rut. |
| ~~The Current under the Bow~~ | `event/current_under_bow.png` | A ship's bowsprit above a band of moving driftwood. |
| ~~Cargo to Port~~ | `event/shifting_cargo.png` | Barrels and ropes in the tilted hold of a ship. |
| ~~A Bell in the Fog~~ | `event/watch_in_fog.png` | A rail watch, a lead line, and the faint silhouette of another boat. |

### Unique artifacts

A portrait for each named artifact, on the Artifacts tab (60 x 60 in the list, 96 x 96 in the detail). When a named file is absent, the game uses its `fallbackArt=` or its type's art with the rarity ring drawn over it, for example `artifact/blade` with the famed ring. The perfumes (`artifact/unique/perfume_*`) and the road sword's four forms (`artifact/unique/road_sword_*`) name portraits that are not needed: they share `artifact/perfume_bottle` and `artifact/blade`.

| # | Artifact | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 98 | ~~The Oak Standard (`loa:oak_standard`)~~ | `LoaArt/artifact/unique/oak_standard.png` | 96 x 96 | A green banner sewn with an oak |
| 99 | ~~The Seal of the Old Senate (`loa:senate_seal`)~~ | `LoaArt/artifact/unique/senate_seal.png` | 96 x 96 | A gold imperial signet ring |
| - | The One Ring of Many (`loa:one_ring_of_many`) | `LoaArt/artifact/unique/one_ring_of_many.png` | 96 x 96 | A plain gold band, worn smooth, with faint scratched script around it. Not drawn yet: it shows the trinket art with the illustrious ring until the file exists, and the artifact already names it |
| 100 | ~~The Wolfskin Mantle (`loa:wolfskin_mantle`)~~ | `LoaArt/artifact/unique/wolfskin_mantle.png` | 96 x 96 | A grey wolf-pelt cloak over mail |
| 101 | ~~Tyal's Due (`loa:varek_axe`)~~ | `LoaArt/artifact/unique/varek_axe.png` | 96 x 96 | A long-hafted Sturgian axe, the head notched |
| 102 | ~~The Bow of the Endless Steppe (`loa:steppe_bow`)~~ | `LoaArt/artifact/unique/steppe_bow.png` | 96 x 96 | A Khuzait horn bow |
| 103 | ~~The Nahasa Astrolabe (`loa:nahasa_astrolabe`)~~ | `LoaArt/artifact/unique/nahasa_astrolabe.png` | 96 x 96 | A brass astrolabe |
| 104 | ~~The Lance of a Hundred Lists (`loa:hundred_lists_lance`)~~ | `LoaArt/artifact/unique/hundred_lists_lance.png` | 96 x 96 | A tourney lance scored with names |
| 120 | ~~The Ferryman's Lantern (`loa:ferryman_lantern`)~~ | `LoaArt/artifact/unique/ferryman_lantern.png` | 96 x 96 | A pierced brass Aserai lantern, glowing |
| 121 | ~~The Shield-Wall Drum (`loa:shield_wall_drum`)~~ | `LoaArt/artifact/unique/shield_wall_drum.png` | 96 x 96 | A Sturgian war drum with a hide head and painted shield rim |
| 122 | ~~The Moneylender's Ledger (`loa:moneylender_ledger`)~~ | `LoaArt/artifact/unique/moneylender_ledger.png` | 96 x 96 | A thick ledger bound in leather, a brass clasp and coins on it |

## Intrigue (C21, C22)

The camp screen's eighth tab. Secrets and favours show the heroes' own portraits, so the tab needs only its rail icon. Favour conversations use Bannerlord's own conversation screen and need no art.

| # | Piece | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 112 | ~~Side tab: Intrigue~~ | `LoaArt/ui/tab_intrigue.png` | 64 x 64 | Painted parchment letter with red wax, matched to the camp tabs. |

Row 113, the spymaster's medallion, is with the other officers above.

## Character Creator (stand-alone module)

The Character Creator artwork is under `src/CharacterCreator/_Module/GUI/Art/` and is self-contained.

**Pending integration.** The creator still uses the brushes and sprites listed below. Bind the painted assets in `CharacterCreatorScreen.xml` and `GUI/Brushes/CharacterCreator.xml`. The 70% dim overlay continues to use `CC.Dim`.

| # | Piece | Placeholder now | Where it's set | Size on screen | Notes |
| --- | --- | --- | --- | --- | --- |
| 105 | ~~Screen background~~ | `BlankWhiteSquare_9` tinted `#0F0C0AFF` | prefab, the first widget | full screen | Painted tent interior with a dim centre for the hero. `screen_background.png`, 1920 x 1080. |
| 106 | ~~Column and window frames~~ | vanilla `Frame1Brush` over a flat `#1A1410FF` fill | prefab | the side columns, about 560 wide; the town list, about 760 x 760 | Dark oak with a gold border. `window_frame.png`, 192 x 192, with 24 px insets on all four sides for nine-slice stretching. |
| 107 | ~~Stat − and + buttons~~ | `CC.Step`: a gold square with a dark fill and the sign drawn as bars | brushes `CC.Step`, `CC.Step.Fill` and `CC.Step.Glyph` | 26 x 26 | Painted gold-edged buttons. `step_<sign>_<state>.png` includes normal, hover, pressed and disabled at 26 x 26. |
| 108 | ~~Option and town rows~~ | `CC.Row`: `BlankWhiteSquare_9` tinted `#3B2F25B0` | brush `CC.Row` | 510 x 34 (option), 700 x 56 (town) | Dark plates with normal, hover and selected states at each size. `option_row_<state>.png` and `town_row_<state>.png`. Keep the existing left gold selection bar. |
| 109 | ~~"+" tile in a grid (Bands)~~ | `StdAssets\plus_button_default` on the `tuple_portrait_slot` frame | prefab, `IsAddTile` | 44 x 44 on a 96 x 120 tile | `add_tile.png`, 44 x 44. Matches the stat buttons. |
| 110 | ~~Dimmed screen behind the town list~~ | `CC.Dim`: black at 70% | brush `CC.Dim` | full screen | Keep the existing 70% black `CC.Dim` brush. |
| 120 | ~~Dice buttons (random name, clan name, banner)~~ | `CC.Step` with three pips drawn as `CC.Step.Glyph` squares | prefab, `ExecuteRandom*` buttons | 40 x 40, 36 x 36 and 28 x 28 | Painted ivory die on the stat button frames. `dice_<state>.png` is 64 x 64 for each of normal, hover and pressed. Pending prefab and brush integration. |
| 111 | ~~Section dividers~~ | `BlankWhiteSquare_9` tinted `#E8C56FFF` at 40% | prefab | 510 x 2 | `section_divider.png`, 510 x 2. A fine gold rule. |

## Contract board window and camp header (notes after C25)

The contract title uses the existing map work symbol at 26 × 26 in the list and 38 × 38 in the selected heading. Each PNG keeps its transparent padding, and the map's sprite fallback also works on the board.

Rows 117 to 120 are in `LOA_Art_Pass_117-120.zip`. Extract it at the repository root. The three LOA icons use the existing bindings. The standalone Character Creator dice are under `src/CharacterCreator/_Module/GUI/Art/`.

| # | Piece | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 117 | ~~Prestige icon~~ | `LoaArt/ui/prestige.png` | 64 x 64, shown at 28 x 28 | Painted gold laurel. Shown beside Prestige in the camp header, next to the vanilla gold icon. |
| 121 | Provisions icon (apple) | `LoaArt/ui/provisions.png` | 64 x 64, shown at 28 x 28 | Placeholder drawn. Painted red apple with a stem and a leaf, as in CK3. Shown beside the provisions total and days left, under the purse in the camp header. |
| 118 | ~~Tier star, lit~~ | `LoaArt/ui/star_on.png` | 64 x 64, shown at 18 to 28 | Painted gold star based on the map badge star (row 19b). Lit through the contract's tier. |
| 119 | ~~Tier star, dim~~ | `LoaArt/ui/star_off.png` | 64 x 64, shown at 18 to 28 | Matching unlit star with a muted bronze rim and dark inset centre. |

## Artifact commission expeditions

The tracker is an 80 × 80 circular badge on the right edge of the campaign HUD, inside the HUD safe area. The badge, countdown ring, and 44 × 44 artifact symbol share one center. Keep the left side clear for the tooltip to open inward. Match the dark backing and antique brass of the contract map markers.

| # | Piece | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 160 | ~~Expedition badge backing~~ | `LoaArt/commission/badge.png` | 160 × 160 RGBA, shown at 80 × 80 | Dark circular backing with a quiet center. Leave the outer 12 px of the source for the separate ring. Transparent corners. |
| 161 | ~~Countdown ring~~ | `LoaArt/commission/ring_track.png`, `LoaArt/commission/ring_fill.png` | 160 × 160 RGBA each, shown at 80 × 80 | Two concentric rings with identical bounds and a 10 px stroke in the source files. Muted bronze track and bright gold fill. Supply both as complete circles. The HUD clips the fill in a radial sweep from 12 o'clock as the return approaches. |
| 162 | ~~Expedition artifact symbols~~ | `LoaArt/commission/<type>.png` | 88 × 88 RGBA each, shown at 44 × 44 | One pale, readable silhouette per supported type. Use the shapes from row 62 as references. Keep the canvas transparent and the symbol centered. A type without one uses its artifact art. |
| 163 | ~~Dilemma indicator~~ | `LoaArt/commission/dilemma.png` | 32 × 32 RGBA, shown at 16 × 16 | A sealed letter on a small dark disc, overlaid at the tracker's upper-left edge. Keep clearance from the center symbol. |

Commission requests use the right column of the Artifacts tab. Each card is 560 × 158 and uses the existing artifact type art at 56 × 56. The Artifacts tab's 20 × 20 request count uses existing Gauntlet sprites. All nine artifact types have expedition silhouettes for the existing 44 × 44 tracker slot. The dilemma window uses these full-bleed backgrounds and falls back to `LoaArt/event/default.png` when their PNGs are missing. Leave the lower-left and lower-right figure strips quiet for the hero tableaux. The returned artifact uses row 62. The map marker's entrance animates its existing art.

| # | Event | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 164 | ~~A Road Cut Off~~ | `LoaArt/event/commission_pass.png` | 760 × 760 | A swollen ford with the trail breaking away upstream. Place the damaged crossing near the upper center. |
| 165 | ~~A Broker's Price~~ | `LoaArt/event/commission_bargain.png` | 760 × 760 | A broker's study with shelves of ledgers and an open register on a desk in the middle distance. |
| 166 | ~~The Last Lead~~ | `LoaArt/event/commission_cache.png` | 760 × 760 | An old stone cache near a wooded trail, with a pack and digging tools beside the entrance. |

~~The Expedition Returns background~~ is `LoaArt/event/commission_return.png` at 760 × 760. The artifact's medallion from row 62, with its rarity ring, is drawn at 256 × 256 over the quiet centre of the right-hand panel. The item details and choices sit in the left-hand panel.

## Varek's longer story

The six event paintings and the decision card are ready in `LOA_Varek_Story_Art.zip`. Extract it into `src/LOA.Core/_Module/`.

Varek's chain now runs through six more scenes and a camp decision. Each event names its own art and a `fallbackArt`, so it shows one of rows 89 to 93 until its picture is installed. Events are drawn for `figures="player"` or an actor standing in the bottom-left strip, as in batch 6. The decision falls back to `decision/pay_bonus` as its icon.

| # | Event | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 195 | ~~Hunting Country (`loa:varek_sworn_scouts`)~~ | `LoaArt/event/varek_sworn_scouts.png` | 760 x 760 | A Sturgian huntress kneeling over tracks in snowy hill country, bow across her back, the company small on the road below |
| 196 | ~~The King's Ear (`loa:varek_jarl_audience`)~~ | `LoaArt/event/varek_jarl_audience.png` | 760 x 760 | A Sturgian lord's hall at night, a lord with a drinking horn on a carved seat, hounds by the fire |
| 197 | ~~Wolf Sign (`loa:varek_wolf_sign`)~~ | `LoaArt/event/varek_wolf_sign.png` | 760 x 760 | A dead campfire in a birch wood, a grey wolf pelt nailed to a tree as a mark |
| 198 | ~~The Fence's Price (`loa:varek_fence_talk`)~~ | `LoaArt/event/varek_fence_talk.png` | 760 x 760 | A cluttered back room of stolen goods: furs, silver, weapons, a lamp on a counting table |
| 199 | ~~The Huntress's Oath (`loa:varek_sworn_oath`)~~ | `LoaArt/event/varek_sworn_oath.png` | 760 x 760 | Night outside Tyal's walls, a lone campfire, a bow and an axe laid side by side |
| 200 | ~~Rally the Exiles (`loa:decision_varek_rally`)~~ | `LoaArt/event/decision_varek_rally.png` | 760 x 760 | Exiled Sturgians around a big fire, cups raised, banners of a lost clan behind them |

| # | Decision | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 201 | ~~Rally the exiles (`loa:varek_rally_exiles`)~~ | `LoaArt/decision/varek_rally_exiles.png` | 128 x 128 | A clan banner with a wolf's-head axe, raised over a crowd |

## Nord culture equivalents

These five PNGs are in `LOA_Nord_Art.zip`. Extract it into `src/LOA.Core/_Module/`.

| # | Piece | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 202 | ~~The Helm of the Skerries~~ | `LoaArt/artifact/unique/skerry_helm.png` | 96 x 96 | Salt-pitted iron spectacle helm in a violet three-star Famed medallion. Transparent corners. |
| 203 | ~~Drill the Nord raid~~ | `LoaArt/decision/raid_drill.png` | 128 x 128 | A company forms a shield line as it disembarks from a longship during a practice landing. |
| 204 | ~~Raise the jarls' banner again~~ | `LoaArt/decision/restore_nord_cause.png` | 128 x 128 | An old Nord clan banner flies over a fjord as longships gather below. |
| 205 | ~~Call a Nord thing to choose a king~~ | `LoaArt/decision/restore_nord_realm.png` | 128 x 128 | Jarls gather in an open-air assembly to acclaim a king at the high seat. |
| 206 | ~~The Skald's Wager~~ | `LoaArt/event/nord_shield_wall.png` | 760 x 760 | A Nord skald and her two shield-bearing nephews share a beach campfire. Quiet left third for the player figure. |

## Contract road dilemmas, artifact finds and town tasks

These events have dedicated backgrounds. The game uses the listed fallbacks if their PNGs are missing. The dilemma backgrounds are 760 × 760. Leave the left third quiet for the player figure, and put the key prop near the upper centre. The nine town tasks now have dedicated backgrounds and share the `contracts/task` map symbol.

| # | Piece | File | Size | Fallback | Subject |
| --- | --- | --- | --- | --- | --- |
| 207 | ~~Riders on the Ridge (`loa:contract_road_watchers`)~~ | `LoaArt/event/contract_road_watchers.png` | 760 × 760 | `contract_challenge_raid` | A file of armed riders on a ridgeline at dawn, just out of bowshot, above a road that narrows into a defile. |
| 208 | ~~Toll at the Ford (`loa:contract_road_toll`)~~ | `LoaArt/event/contract_road_toll.png` | 760 × 760 | `contract_challenge_missive` | A shallow river ford barred by a rope and a dozen armed men in mismatched kit, wearing no lord's colours. Wagons wait on the near bank. |
| 209 | ~~Stuck in the Pass (`loa:contract_road_breakdown`)~~ | `LoaArt/event/contract_road_breakdown.png` | 760 × 760 | `contract_challenge_escort` | A wagon with a split wheel tilted on rocks in a narrow mountain pass, with a signal fire's smoke rising behind it. |
| 210 | ~~The Old Fort (`loa:old_fort_rest`)~~ | `LoaArt/event/old_fort_rest.png` | 760 × 760 | `mystery_wares` | A ruined hill fort at dusk with tumbled walls and a roofed gate tower. Campfires are being lit, and a cellar door lies half buried in rubble. |
| 211 | ~~The Merchant's Curio (`loa:merchant_curio`)~~ | `LoaArt/event/merchant_curio.png` | 760 × 760 | `merchant_in_need` | A market stall counter with a worn war-captain's piece, such as a gauntlet or a bound hilt, laid on cloth. Coin scales sit beside it. |
| 212 | ~~Where the River Went (`loa:town_task_where_the_river_went`)~~ | `LoaArt/event/town_task_where_the_river_went.png` | 760 × 760 | `washed_out_ford` | A silted survey stake on a table, beside a sketch of an old and a new river channel. |
| 213 | ~~The Fire Bell (`loa:town_task_fire_bell`)~~ | `LoaArt/event/town_task_fire_bell.png` | 760 × 760 | `contract_challenge_battle` | A bronze alarm bell above a map of lanes, wells and gatehouses, with scorch marks on a gate behind. |
| 214 | ~~The Missing Cut (`loa:town_task_missing_cut`)~~ | `LoaArt/event/town_task_missing_cut.png` | 760 × 760 | `contract_challenge_criminal` | A wax tablet of chalk totals on a back-room table, with the same small nick on every third line. |
| 215 | ~~The Locked Granary (`loa:town_task_locked_granary`)~~ | `LoaArt/event/town_task_locked_granary.png` | 760 × 760 | `contract_challenge_trade` | A barred granary door, with flour sacks and an unpaid steward's bill on a bargaining table. |
| 216 | ~~The Unpaid Watch (`loa:town_task_unpaid_watch`)~~ | `LoaArt/event/town_task_unpaid_watch.png` | 760 × 760 | `contract_challenge_escort` | A town gate at sunset, with watch spears stacked against the wall and a wage ledger on a stool. |
| 217 | ~~A Fair Weight (`loa:town_task_fair_weight`)~~ | `LoaArt/event/town_task_fair_weight.png` | 760 × 760 | `contract_challenge_trade` | An impounded cart beside two different sets of guild scales, with two bundles of receipts. |
| 218 | ~~The Winter Ledger (`loa:town_task_winter_ledger`)~~ | `LoaArt/event/town_task_winter_ledger.png` | 760 × 760 | `contract_challenge_trade` | A storehouse in winter light, with a tally board and grain measures split into three piles. |
| 219 | ~~The Fever Ward (`loa:town_task_fever_ward`)~~ | `LoaArt/event/town_task_fever_ward.png` | 760 × 760 | `contract_challenge_hunt` | Empty cots in a whitewashed ward, with admission notes and a well bucket by the door. |
| 220 | ~~The Cracked Sluice (`loa:town_task_cracked_sluice`)~~ | `LoaArt/event/town_task_cracked_sluice.png` | 760 × 760 | `contract_challenge_escort` | A mill sluice gate with a crack along its stone seat, and timber braces stacked nearby. |
| 221 | ~~Work symbol: town task (the default for `task`)~~ | `LoaArt/contracts/task.png` | 112 × 112 | `General\Icons\quest_target_icon` | A town seal over a quill and a set of scales: work settled by skill, not arms. Used by `ContractTemplate.DefaultArt` for `Task`. |

The paintings use the subjects above in a full-bleed medieval oil illustration style, with muted earth tones, natural light and quiet lower corners for the in-game figures. The icon uses an isolated antique brass balance with a quill and red wax town seal on transparent alpha.

## Town, castle and village contract dilemmas

Nine full-bleed paintings at 760 × 760. The left third is kept clear for the player figure. These contracts use the existing task map symbol.

| # | Piece | File | Size | Fallback | Subject |
| --- | --- | --- | --- | --- | --- |
| 222 | ~~The Counterfeit Dies (`loa:local_task_town_counterfeit_weights`)~~ | `LoaArt/event/local_task_town_counterfeit_weights.png` | 760 × 760 | `mystery_wares` | Rejected wax impressions and a counterfeit die on a guild receiving counter. |
| 223 | ~~The Disputed Charter (`loa:local_task_town_disputed_charter`)~~ | `LoaArt/event/local_task_town_disputed_charter.png` | 760 × 760 | `town_task_winter_ledger` | Two sealed charter copies on a council table with guild delegates beyond. |
| 224 | ~~The Missing Masons (`loa:local_task_town_missing_masons`)~~ | `LoaArt/event/local_task_town_missing_masons.png` | 760 × 760 | `town_task_cracked_sluice` | An empty worksite and a braced retaining wall in a market street. |
| 225 | ~~The Gate Counterweight (`loa:local_task_castle_gate_counterweight`)~~ | `LoaArt/event/local_task_castle_gate_counterweight.png` | 760 × 760 | `old_fort_rest` | A cracked stone counterweight and strained beam inside a working gatehouse. |
| 226 | ~~The Garrison’s Arrears (`loa:local_task_castle_garrison_arrears`)~~ | `LoaArt/event/local_task_castle_garrison_arrears.png` | 760 × 760 | `imperial_watch` | A payroll ledger and an empty wage pouch in the guardroom. |
| 227 | ~~The Night Manifest (`loa:local_task_castle_night_manifest`)~~ | `LoaArt/event/local_task_castle_night_manifest.png` | 760 × 760 | `contract_road_watchers` | A lantern-lit manifest tucked among old freight receipts on a wagon. |
| 228 | ~~The Spoiled Seed (`loa:local_task_village_spoiled_seed`)~~ | `LoaArt/event/local_task_village_spoiled_seed.png` | 760 × 760 | `spoiled_stores` | Two sacks of seed grain, one dry and one sprouting, on a raised pallet. |
| 229 | ~~The Midwife’s Round (`loa:local_task_village_midwife_round`)~~ | `LoaArt/event/local_task_village_midwife_round.png` | 760 × 760 | `camp_fever` | A midwife crosses a village footbridge toward the cottages beyond. |
| 230 | ~~The Boundary Oath (`loa:local_task_village_boundary_oath`)~~ | `LoaArt/event/local_task_village_boundary_oath.png` | 760 × 760 | `washed_out_ford` | A broken fence divides two groups of herders on common grazing land. |

## Elsewhere

Beyond the lists above, LOA has no other placeholder art. Events can also name a small `icon=` (96 x 96, top left of the window), but none does yet. The menus, tooltips and quest log use text and vanilla's own widgets. Possible later pieces:

- an MCM or module icon.

## Attachment places (camp screen, U01, after the fifth test)

The row of attachment places under a building now shows one place per level. No new art is needed for it yet:

- **Empty place**: drawn as a gold "+" in text. A 46 x 46 icon of an empty socket would look better.
- **Locked place**: reuses the locked slot icon (`CampArt.SlotLocked`) at 34 x 34. A small padlock icon made for this size would be clearer.

## Ventures, courtship and War Sails

New events use a shared scene painting until their own is drawn.

| # | Piece | File | Size | Fallback | Subject |
| --- | --- | --- | --- | --- | --- |
| 231 | The Strayed Flock (`loa:village_task_strayed_flock`) | `LoaArt/event/village_task_strayed_flock.png` | 760 × 760 | `scene/village` | As the event text |
| 232 | The Fouled Well (`loa:village_task_village_well`) | `LoaArt/event/village_task_village_well.png` | 760 × 760 | `scene/village` | As the event text |
| 233 | The Miller and the Harvest (`loa:village_task_millers_quarrel`) | `LoaArt/event/village_task_millers_quarrel.png` | 760 × 760 | `scene/village` | As the event text |
| 234 | A Road of Their Own (`loa:caravaneer_ask`) | `LoaArt/event/caravaneer_ask.png` | 760 × 760 | `scene/market` | As the event text |
| 235 | The Route (`loa:caravaneer_route`) | `LoaArt/event/caravaneer_route.png` | 760 × 760 | `scene/market` | As the event text |
| 236 | The Guild Table (`loa:caravaneer_guild`) | `LoaArt/event/caravaneer_guild.png` | 760 × 760 | `scene/guild_hall` | As the event text |
| 237 | Friends' Rates (`loa:caravaneer_cheap`) | `LoaArt/event/caravaneer_cheap.png` | 760 × 760 | `scene/payment` | As the event text |
| 238 | The Full Price (`loa:caravaneer_full`) | `LoaArt/event/caravaneer_full.png` | 760 × 760 | `scene/payment` | As the event text |
| 243 | A Hull on the Shingle (`loa:hull_rumour`) | `LoaArt/event/hull_rumour.png` | 760 × 760 | `scene/at_sea` | As the event text |
| 244 | The Survey (`loa:hull_survey`) | `LoaArt/event/hull_survey.png` | 760 × 760 | `scene/workbench` | As the event text |
| 245 | The Refit (`loa:hull_refit`) | `LoaArt/event/hull_refit.png` | 760 × 760 | `scene/workbench` | As the event text |
| 246 | Launched (`loa:hull_launch`) | `LoaArt/event/hull_launch.png` | 760 × 760 | `scene/at_sea` | As the event text |
| 247 | The Black Line (`loa:squall_line`) | `LoaArt/event/squall_line.png` | 760 × 760 | `scene/at_sea` | As the event text |
| 248 | Fire on the Mast (`loa:lightning_mast`) | `LoaArt/event/lightning_mast.png` | 760 × 760 | `scene/at_sea` | As the event text |
| 249 | Three Days of Rain (`loa:cold_rain`) | `LoaArt/event/cold_rain.png` | 760 × 760 | `scene/at_sea` | As the event text |
| 250 | Silver in the Water (`loa:shoal_water`) | `LoaArt/event/shoal_water.png` | 760 × 760 | `scene/at_sea` | As the event text |
| 251 | The One on the Line (`loa:big_fish`) | `LoaArt/event/big_fish.png` | 760 × 760 | `scene/at_sea` | As the event text |
| 252 | Something in the Net (`loa:strange_catch`) | `LoaArt/event/strange_catch.png` | 760 × 760 | `scene/at_sea` | As the event text |
| 253 | The Fishing Boat (`loa:becalmed_fishers`) | `LoaArt/event/becalmed_fishers.png` | 760 × 760 | `scene/at_sea` | As the event text |
| 254 | Ice in the Rigging (`loa:ice_on_rigging`) | `LoaArt/event/ice_on_rigging.png` | 760 × 760 | `scene/at_sea` | As the event text |
| 255 | The Grey Gull (`loa:figurehead_grey_gull`) | `LoaArt/artifact/unique/figurehead_grey_gull.png` | 512 × 512 | `artifact/standard` | A weathered gull figurehead with outstretched wings |
| 260 | A Small Wedding (`loa:wedding_companion`) | `LoaArt/event/wedding_companion.png` | 760 × 760 | `scene/tavern` | As the event text |
| 261 | The Contract Is Drawn (`loa:wedding_dowry`) | `LoaArt/event/wedding_dowry.png` | 760 × 760 | `scene/tavern` | As the event text |
| 262 | Before Dawn (`loa:wedding_elope`) | `LoaArt/event/wedding_elope.png` | 760 × 760 | `scene/tavern` | As the event text |

## Batch 7: progression to vassal

| # | Piece | File | Size | Shown until then | Notes |
| --- | --- | --- | --- | --- | --- |
| 263 | A Ruler's Offer (`loa:vassal_offer`) | `LoaArt/event/vassal_offer.png` | 760 × 760 | `scene/campfire_night` | A royal herald handing a sealed offer of fealty to the captain at the company's camp |
| 264 | Sponsor a company (`loa:sponsor_company`) | `LoaArt/decision/sponsor_company.png` | 128 × 128 | `decision/default` | A captain handing a purse and a banner to a companion, a small band mustered behind them |

## Batch 8: trade, stewardship and quiet work

| # | Piece | File | Size | Shown until then | Notes |
| --- | --- | --- | --- | --- | --- |
| 265 | The Markets of a Town (`loa:price_survey_stop`) | `LoaArt/event/price_survey_stop.png` | 760 × 760 | `scene/market` | As the event text |
| 266 | The Fair Price (`loa:market_fair_haggle`) | `LoaArt/event/market_fair_haggle.png` | 760 × 760 | `scene/market` | As the event text |
| 267 | The Partner's Debt (`loa:market_bad_debt`) | `LoaArt/event/market_bad_debt.png` | 760 × 760 | `scene/guild_hall` | As the event text |
| 268 | The Spoiled Cargo (`loa:market_spoiled_cargo`) | `LoaArt/event/market_spoiled_cargo.png` | 760 × 760 | `scene/stores` | As the event text |
| 269 | Two Guilds, One Street (`loa:market_guild_dispute`) | `LoaArt/event/market_guild_dispute.png` | 760 × 760 | `scene/guild_hall` | As the event text |
| 270 | The Price Ring (`loa:market_price_ring`) | `LoaArt/event/market_price_ring.png` | 760 × 760 | `scene/market` | As the event text |
| 271 | The Treasury Audit (`loa:steward_audit`) | `LoaArt/event/steward_audit.png` | 760 × 760 | `scene/lords_hall` | As the event text |
| 272 | Billeting the Levy (`loa:steward_billeting`) | `LoaArt/event/steward_billeting.png` | 760 × 760 | `scene/lords_hall` | As the event text |
| 273 | Market Day (`loa:steward_market_day`) | `LoaArt/event/steward_market_day.png` | 760 × 760 | `scene/market` | As the event text |
| 274 | The Lord's Feast (`loa:steward_feast`) | `LoaArt/event/steward_feast.png` | 760 × 760 | `scene/lords_hall` | As the event text |
| 275 | The Tithe Barn (`loa:steward_tithe_barn`) | `LoaArt/event/steward_tithe_barn.png` | 760 × 760 | `scene/village` | As the event text |
| 276 | Settling In at {TARGET} (`loa:steward_village_arrive`) | `LoaArt/event/steward_village_arrive.png` | 760 × 760 | `scene/village` | As the event text |
| 277 | The Mid-Week Court (`loa:steward_village_court`) | `LoaArt/event/steward_village_court.png` | 760 × 760 | `scene/village` | As the event text |
| 278 | The Reckoning at {TARGET} (`loa:steward_village_reckoning`) | `LoaArt/event/steward_village_reckoning.png` | 760 × 760 | `scene/village` | As the event text |
| 279 | The Cut-Purse Ring (`loa:night_cutpurse_ring`) | `LoaArt/event/night_cutpurse_ring.png` | 760 × 760 | `town_night` | As the event text |
| 280 | The Forged Pass (`loa:night_forged_pass`) | `LoaArt/event/night_forged_pass.png` | 760 × 760 | `town_night` | As the event text |
| 281 | The Watch Rota (`loa:night_watch_rota`) | `LoaArt/event/night_watch_rota.png` | 760 × 760 | `town_night` | As the event text |
| 282 | The Smugglers' Cellar (`loa:night_smugglers_cellar`) | `LoaArt/event/night_smugglers_cellar.png` | 760 × 760 | `town_night` | As the event text |
| 283 | A Letter Over the Rooftops (`loa:night_rooftop_letter`) | `LoaArt/event/night_rooftop_letter.png` | 760 × 760 | `town_night` | As the event text |
| 284 | Two Sets of Books (`loa:house_ledger_scene`) | `LoaArt/event/house_ledger_scene.png` | 760 × 760 | `town_night` | As the event text |
| 285 | The Man Who Owes (`loa:house_debtor_scene`) | `LoaArt/event/house_debtor_scene.png` | 760 × 760 | `town_night` | As the event text |

## Batch 9: band variety

| # | Piece | File | Size | Shown until then | Notes |
| --- | --- | --- | --- | --- | --- |
| 286 | Recruit among the Aserai (`loa:recruit_aserai_bands`) | `LoaArt/decision/recruit_aserai_bands.png` | 128 × 128 | `decision/default` | Warriors of that people mustering before the company's banner, a captain counting coin with their elder |
| 287 | Recruit among the Battanians (`loa:recruit_battania_bands`) | `LoaArt/decision/recruit_battania_bands.png` | 128 × 128 | `decision/default` | Warriors of that people mustering before the company's banner, a captain counting coin with their elder |
| 288 | Recruit among the Empire (`loa:recruit_empire_bands`) | `LoaArt/decision/recruit_empire_bands.png` | 128 × 128 | `decision/default` | Warriors of that people mustering before the company's banner, a captain counting coin with their elder |
| 289 | Recruit among the Khuzaits (`loa:recruit_khuzait_bands`) | `LoaArt/decision/recruit_khuzait_bands.png` | 128 × 128 | `decision/default` | Warriors of that people mustering before the company's banner, a captain counting coin with their elder |
| 290 | Recruit among the Nords (`loa:recruit_nord_bands`) | `LoaArt/decision/recruit_nord_bands.png` | 128 × 128 | `decision/default` | Warriors of that people mustering before the company's banner, a captain counting coin with their elder |
| 291 | Recruit among the Sturgians (`loa:recruit_sturgia_bands`) | `LoaArt/decision/recruit_sturgia_bands.png` | 128 × 128 | `decision/default` | Warriors of that people mustering before the company's banner, a captain counting coin with their elder |
| 292 | Recruit among the Vlandians (`loa:recruit_vlandia_bands`) | `LoaArt/decision/recruit_vlandia_bands.png` | 128 × 128 | `decision/default` | Warriors of that people mustering before the company's banner, a captain counting coin with their elder |
| 293 | Recruit from the Ghilman (`loa:recruit_ghilman_bands`) | `LoaArt/decision/recruit_ghilman_bands.png` | 128 × 128 | `decision/default` | The faction's fighters in their own colours, taking service under the company's banner |
| 294 | Recruit from the Legion of the Betrayed (`loa:recruit_legion_of_the_betrayed_bands`) | `LoaArt/decision/recruit_legion_of_the_betrayed_bands.png` | 128 × 128 | `decision/default` | The faction's fighters in their own colours, taking service under the company's banner |
| 295 | Recruit from the Skolderbroda (`loa:recruit_skolderbrotva_bands`) | `LoaArt/decision/recruit_skolderbrotva_bands.png` | 128 × 128 | `decision/default` | The faction's fighters in their own colours, taking service under the company's banner |
| 296 | Recruit from the Company of the Golden Boar (`loa:recruit_company_of_the_boar_bands`) | `LoaArt/decision/recruit_company_of_the_boar_bands.png` | 128 × 128 | `decision/default` | The faction's fighters in their own colours, taking service under the company's banner |
| 297 | Recruit from the Beni Zilal (`loa:recruit_beni_zilal_bands`) | `LoaArt/decision/recruit_beni_zilal_bands.png` | 128 × 128 | `decision/default` | The faction's fighters in their own colours, taking service under the company's banner |
| 298 | Recruit from the Wolfskins (`loa:recruit_wolfskins_bands`) | `LoaArt/decision/recruit_wolfskins_bands.png` | 128 × 128 | `decision/default` | The faction's fighters in their own colours, taking service under the company's banner |
| 299 | Recruit from the Brotherhood of the Woods (`loa:recruit_brotherhood_of_woods_bands`) | `LoaArt/decision/recruit_brotherhood_of_woods_bands.png` | 128 × 128 | `decision/default` | The faction's fighters in their own colours, taking service under the company's banner |
| 300 | Recruit from the Hidden Hand (`loa:recruit_hidden_hand_bands`) | `LoaArt/decision/recruit_hidden_hand_bands.png` | 128 × 128 | `decision/default` | The faction's fighters in their own colours, taking service under the company's banner |
| 301 | Recruit from the Lake Rats (`loa:recruit_lakepike_bands`) | `LoaArt/decision/recruit_lakepike_bands.png` | 128 × 128 | `decision/default` | The faction's fighters in their own colours, taking service under the company's banner |
| 302 | Recruit from the Embers of the Flame (`loa:recruit_embers_of_flame_bands`) | `LoaArt/decision/recruit_embers_of_flame_bands.png` | 128 × 128 | `decision/default` | The faction's fighters in their own colours, taking service under the company's banner |
| 303 | Recruit from the Jawwal (`loa:recruit_jawwal_bands`) | `LoaArt/decision/recruit_jawwal_bands.png` | 128 × 128 | `decision/default` | The faction's fighters in their own colours, taking service under the company's banner |
| 304 | Recruit from the Karakhergit (`loa:recruit_karakhuzaits_bands`) | `LoaArt/decision/recruit_karakhuzaits_bands.png` | 128 × 128 | `decision/default` | The faction's fighters in their own colours, taking service under the company's banner |
| 305 | Recruit from the Forest People (`loa:recruit_forest_people_bands`) | `LoaArt/decision/recruit_forest_people_bands.png` | 128 × 128 | `decision/default` | The faction's fighters in their own colours, taking service under the company's banner |
| 306 | Recruit from the Eleftheroi (`loa:recruit_eleftheroi_bands`) | `LoaArt/decision/recruit_eleftheroi_bands.png` | 128 × 128 | `decision/default` | The faction's fighters in their own colours, taking service under the company's banner |
| 307 | Have an Artifact Made (`loa:craft_artifact`) | `LoaArt/decision/craft_artifact.png` | 128 × 128 | `decision/default` | A master smith at the bench, sketching a piece to order beside patterns, a crossbow stock and a half-finished helm |
