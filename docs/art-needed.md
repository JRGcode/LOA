# Art needed

Struck-through entries have finished artwork. Integration work is listed where the screen or map still needs to use the new files.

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
| 19a | ~~Work symbols~~ | `fight.png`, `delivery.png`, `escort.png`, `missive.png`, `clear_the_road.png`, `restore_order.png`, `supply_run.png`, `defend_villages.png`, `hunt_bandits.png`, `bounty_hunt.png` | 112 x 112 each | Rows 5 to 16. Transparent background, one strong silhouette each, light on dark so it reads over the badge |

## Camp and bands screen (U01)

Finished camp art is available in these packs.

- Extract `LOA_Camp_Buildings.zip` into `src/LOA.Core/_Module/LoaArt/camp/`.
- Extract `LOA_Camp_Art_25-31.zip` and `LOA_Camp_Art_31-60.zip` into `src/LOA.Core/_Module/`.

Rows 19b, 61 and 62 are in `LOA_Artifact_Art_19b_61-62.zip`. Extract it into `src/LOA.Core/_Module/`.

The window is drawn by `src/LOA.Core/_Module/GUI/Prefabs/LoaCampScreen.xml`, laid out after CK3's holding screen. Its own art is plain PNG files under `src/LOA.Core/_Module/LoaArt/`, loaded at run time by `LoaArtWidget` (`src/LOA.Core/UI/Camp/LoaArt.cs`). To replace a piece, overwrite its PNG at the same size. No sprite sheet is needed.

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
| 31 | ~~Side tabs~~ | `LoaArt/ui/tab_camp.png`, `tab_bands.png`, `tab_purpose.png`, `tab_officers.png` | 64 x 64 each | A tent, a banner, a compass and a figure with a chain of office, or similar |
| 32 | ~~Purpose: Mercenaries~~ | `LoaArt/purpose/mercenary.png` | 96 x 96 | A round medallion. Placeholder: a sword over a coin |
| 33 | ~~Purpose: Explorers~~ | `LoaArt/purpose/explorer.png` | 96 x 96 | A compass rose |
| 34 | ~~Purpose: Freebooters~~ | `LoaArt/purpose/freebooter.png` | 96 x 96 | A loot sack |
| 35 | ~~Purpose: Scholars~~ | `LoaArt/purpose/scholar.png` | 96 x 96 | An open book |
| 36 | ~~Purpose: Legitimists~~ | `LoaArt/purpose/legitimist.png` | 96 x 96 | A crown |
| 37 | ~~Purpose: Brigands~~ | `LoaArt/purpose/brigand.png` | 96 x 96 | A mask |
| 38 | ~~Purpose: default~~ | `LoaArt/purpose/default.png` | 96 x 96 | For pack purposes with no `art=`. A plain banner |
| 39 | ~~Level underline~~ | `LoaArt/ui/level_underline.png` | 30 x 3 | In use: drawn under the tier diamond on show in `LoaCampScreen.xml`. |
| 61 | ~~Side tab: Artifacts (C14)~~ | `LoaArt/ui/tab_artifacts.png` | 64 x 64 | Painted chalice with an inset gem. |
| 62 | ~~Artifacts by type and rarity (C12)~~ | `LoaArt/artifact/<type>_<rarity>.png` for helm, armour, blade, circlet, charm, standard, war_table, reliquary and trophy_rack × common, masterwork, famed and illustrious (36), plus `<type>.png` and `default[_<rarity>].png` | 96 x 96 | Painted object in a medallion whose ring matches the rarity colour (grey, blue, violet, gold); famed adds 3 stars, illustrious 5 stars and rays. A unique can name its own `art=` |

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
| 51 | ~~Attachment default~~ | `LoaArt/attachment/default.png` | 96 x 96 | For pack attachments with no art. A hammer |
| 52 | ~~Captain of the guard~~ | `LoaArt/officer/captain_of_the_guard.png` | 96 x 96 | A shield |
| 53 | ~~Master-at-arms~~ | `LoaArt/officer/master_at_arms.png` | 96 x 96 | Crossed swords |
| 54 | ~~Chief forager~~ | `LoaArt/officer/chief_forager.png` | 96 x 96 | Ears of grain |
| 55 | ~~Physician~~ | `LoaArt/officer/physician.png` | 96 x 96 | A bowl and a red cross |
| 56 | ~~Huntsman~~ | `LoaArt/officer/huntsman.png` | 96 x 96 | A bow and arrow |
| 57 | ~~Paymaster~~ | `LoaArt/officer/paymaster.png` | 96 x 96 | A stack of coins |
| 58 | ~~Man-haggler~~ | `LoaArt/officer/man_haggler.png` | 96 x 96 | Chain links |
| 59 | ~~Chronicler~~ | `LoaArt/officer/chronicler.png` | 96 x 96 | A page and a quill |
| 113 | Spymaster (C21) | `LoaArt/officer/spymaster.png` | 96 x 96 | Placeholder: an eye in a dark half-mask. Opens with the command tent's second tier |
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
| 114 | Lands Lost (`loa:realm_lost`, C24) | `LoaArt/event/realm_lost.png` | 760 x 760 | An empty hall with a fallen banner; the company's wagons waiting outside |
| 115 | Beaten to the Board (`loa:rival_took_contract`, C25) | `LoaArt/event/rival_took_contract.png` | 760 x 760 | A town contract board with one notice freshly torn down; a rival company riding out of the gate behind |

### Decisions

The picture on each decision card on the camp screen's Decisions tab. Falls back to `decision/default` (96 x 96) when the named file is absent.

| # | Decision | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 94 | ~~Hold a camp feast (`loa:hold_camp_feast`)~~ | `LoaArt/decision/hold_camp_feast.png` | 128 x 128 | A long table, roast and ale |
| 95 | ~~Pay the men a bonus (`loa:pay_bonus`)~~ | `LoaArt/decision/pay_bonus.png` | 128 x 128 | A paymaster counting coins into hands |
| 96 | ~~Drill the company hard (`loa:drill_company`)~~ | `LoaArt/decision/drill_company.png` | 128 x 128 | A shield wall drilling in the mud |
| 97 | ~~Put word out for old debts (`loa:seek_old_debts`)~~ | `LoaArt/decision/seek_old_debts.png` | 128 x 128 | A messenger with sealed letters |
| 115 | Found a realm (`loa:found_realm`, C24) | `LoaArt/decision/found_realm.png` | 128 x 128 | A new banner raised over a keep's walls |
| 116 | Abandon your realm (`loa:abandon_realm`, C24) | `LoaArt/decision/abandon_realm.png` | 128 x 128 | A crown left on an empty throne |

### Unique artifacts

A portrait for each named artifact, on the Artifacts tab (60 x 60 in the list, 96 x 96 in the detail). When a named file is absent, the game uses the corresponding type and rarity art, for example `artifact/blade_famed`.

| # | Artifact | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 98 | ~~The Oak Standard (`loa:oak_standard`)~~ | `LoaArt/artifact/unique/oak_standard.png` | 96 x 96 | A green banner sewn with an oak |
| 99 | ~~The Seal of the Old Senate (`loa:senate_seal`)~~ | `LoaArt/artifact/unique/senate_seal.png` | 96 x 96 | A gold imperial signet ring |
| 100 | ~~The Wolfskin Mantle (`loa:wolfskin_mantle`)~~ | `LoaArt/artifact/unique/wolfskin_mantle.png` | 96 x 96 | A grey wolf-pelt cloak over mail |
| 101 | ~~Tyal's Due (`loa:varek_axe`)~~ | `LoaArt/artifact/unique/varek_axe.png` | 96 x 96 | A long-hafted Sturgian axe, the head notched |
| 102 | ~~The Bow of the Endless Steppe (`loa:steppe_bow`)~~ | `LoaArt/artifact/unique/steppe_bow.png` | 96 x 96 | A Khuzait horn bow |
| 103 | ~~The Nahasa Astrolabe (`loa:nahasa_astrolabe`)~~ | `LoaArt/artifact/unique/nahasa_astrolabe.png` | 96 x 96 | A brass astrolabe |
| 104 | ~~The Lance of a Hundred Lists (`loa:hundred_lists_lance`)~~ | `LoaArt/artifact/unique/hundred_lists_lance.png` | 96 x 96 | A tourney lance scored with names |

## Intrigue (C21, C22)

The camp screen's eighth tab. Secrets and favours show the heroes' own portraits, so the tab needs only its rail icon. Favour conversations use Bannerlord's own conversation screen and need no art.

| # | Piece | File | Size | Notes |
| --- | --- | --- | --- | --- |
| 112 | Side tab: Intrigue | `LoaArt/ui/tab_intrigue.png` | 64 x 64 | Placeholder: a sealed letter with a red wax seal, drawn by `tools/art/draw_placeholders.py`. Should match the other painted tabs (row 31) |

Row 113, the spymaster's medallion, is with the other officers above.

## Character Creator (stand-alone module)

The one-screen creator (`src/CharacterCreator/_Module/GUI/Prefabs/CharacterCreatorScreen.xml`, brushes in `GUI/Brushes/CharacterCreator.xml`) has no art of its own yet. It uses flat colours and vanilla sprites, so every row below is a placeholder. The module may ship on its own, so its art goes under `src/CharacterCreator/_Module/`, not LOA's `LoaArt/`, and must not depend on LOA.

| # | Piece | Placeholder now | Where it's set | Size on screen | Notes |
| --- | --- | --- | --- | --- | --- |
| 105 | Screen background | `BlankWhiteSquare_9` tinted `#0F0C0AFF` | prefab, the first widget | full screen | A dark painted backdrop behind the three columns, such as a tent interior or a map table, kept dim in the middle so the hero stands out |
| 106 | Column and window frames | vanilla `Frame1Brush` over a flat `#1A1410FF` fill | prefab | the side columns, about 560 wide; the town list, about 760 x 760 | A parchment or dark-wood panel with a gold edge, 9-sliced so it stretches |
| 107 | Stat − and + buttons | `CC.Step`: a gold square with a dark fill and the sign drawn as bars | brushes `CC.Step`, `CC.Step.Fill` and `CC.Step.Glyph` | 26 x 26 | Default, hover, pressed and disabled states. Must stay easy to read at this size: vanilla's small round ones were too faint |
| 108 | Option and town rows | `CC.Row`: `BlankWhiteSquare_9` tinted `#3B2F25B0` | brush `CC.Row` | 510 x 34 (option), 700 x 56 (town) | A thin dark plate with hover and selected states. The gold bar on the left marks the selected one |
| 109 | "+" tile in a grid (Bands) | `StdAssets\plus_button_default` on the `tuple_portrait_slot` frame | prefab, `IsAddTile` | 44 x 44 on a 96 x 120 tile | A clearer add sign that matches row 107 |
| 110 | Dimmed screen behind the town list | `CC.Dim`: black at 70% | brush `CC.Dim` | full screen | Flat colour is fine. Listed so it isn't missed if the backdrop changes |
| 111 | Section dividers | `BlankWhiteSquare_9` tinted `#E8C56FFF` at 40% | prefab | 510 x 2 | A thin gold rule, perhaps with a small ornament in the middle |

## Elsewhere

Beyond the lists above, LOA has no other placeholder art. Events can also name a small `icon=` (96 x 96, top left of the window), but none does yet. The menus, tooltips and quest log use text and vanilla's own widgets. Possible later pieces:

- a Prestige currency icon for the camp header and tooltips. Prestige is text only now;
- an MCM or module icon.

## Attachment places (camp screen, U01, after the fifth test)

The row of attachment places under a building now shows one place per level. No new art is needed for it yet:

- **Empty place**: drawn as a gold "+" in text. A 46 x 46 icon of an empty socket would look better.
- **Locked place**: reuses the locked slot icon (`CampArt.SlotLocked`) at 34 x 34. A small padlock icon made for this size would be clearer.
