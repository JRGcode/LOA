# Art needed

LOA uses vanilla sprites as placeholders until it has its own art. This list covers every placeholder. Replace an item, then delete its row.

All the placeholders below come from Native's `ui_group1` sprite category, which the game always loads (`Modules/Native/GUI/NativeSpriteData.xml`). LOA's own art will need:

- a sprite sheet;
- a `GUI/LOASpriteData.xml` in the module;
- a sprite category that loads on the map. If it isn't `AlwaysLoad`, load it in `ContractMapIconsView.CreateLayout`.

## Contract map icons (C09)

The icons are drawn by `src/LOA.Core/_Module/GUI/Prefabs/LoaContractMapIcons.xml` and sit above towns that have work on offer. They should be large and readable from a zoomed-out map, in the spirit of Crusader Kings 3's map icons. Each icon is a round badge with a work-type symbol on it.

| # | Piece | Placeholder now | Where it's set | Size on screen | Notes |
| --- | --- | --- | --- | --- | --- |
| 1 | Badge backing | `BlankWhiteCircle` tinted `#1A1410E6` | prefab | 90 x 90 | A dark shield or disc to set the symbol on. Should read over any terrain |
| 2 | Badge frame | `BlankWhiteCircleOutlined` tinted gold `#D4AF5AFF` | prefab | 90 x 90 | A gold rim. A version per giver (notable or lord) would be a nice extra |
| 3 | Badge hover state | none. The cursor change is the only feedback | prefab | 90 x 90 | A brighter rim or glow on hover |
| 4 | Pointer or tail | none | prefab | about 20 x 24 | Optional. A small tail under the badge so it points at the town |
| 5 | Work icon: fight (the default for `beat_parties`) | `General\TroopTypeIcons\icon_troop_type_infantry` | `ContractTemplate.DefaultIcon` | 56 x 56 | Crossed swords |
| 6 | Work icon: delivery (the default for `deliver`) | `General\Icons\Coin@2x` | `ContractTemplate.DefaultIcon` | 56 x 56 | A crate or cart |
| 7 | Work icon: Clear the road (`loa:clear_the_road`) | the fight default | contracts.xml, `icon=""` (not set) | 56 x 56 | A road with a sword, or a broken cart |
| 8 | Work icon: Restore order (`loa:restore_order`) | `SPGeneral\MapOverlay\Settlement\icon_security` | contracts.xml `icon=` | 56 x 56 | A club and a torch, or a town watch badge |
| 9 | Work icon: Grain for the town (`loa:supply_run`) | `General\Icons\Food` | contracts.xml `icon=` | 56 x 56 | A sheaf of grain or a sack |
| 10 | Work icon: Defend a village (`loa:defend_villages`) | `General\Icons\Militia` | contracts.xml `icon=` | 56 x 56 | A shield in front of a hut |
| 11 | Work icon: Hunt the bandits (`loa:hunt_bandits`) | `General\Icons\quest_target_icon` | contracts.xml `icon=` | 56 x 56 | A bounty notice or a target over a mask |
| 12 | Work icon: escort (the default for `escort`, C10) | `General\TroopTypeIcons\icon_troop_type_cavalry` | `ContractTemplate.DefaultIcon` | 56 x 56 | A wagon with a rider beside it |
| 13 | Work icon: missive (the default for `missive`, C10) | `General\Icons\quest_target_icon` | `ContractTemplate.DefaultIcon` | 56 x 56 | A sealed letter with a wax seal |
| 14 | Work icon: Escort a caravan (`loa:escort_caravan`, C10) | the escort default | contracts.xml, `icon=""` (not set) | 56 x 56 | Can share row 12's art |
| 15 | Work icon: Bounty hunt (`loa:bounty_hunt`, C10) | `General\Icons\quest_target_icon` | contracts.xml `icon=` | 56 x 56 | A "wanted" poster. Should differ from row 11 |
| 16 | Work icon: A missive for a lord (`loa:deliver_missive`, C10) | the missive default | contracts.xml, `icon=""` (not set) | 56 x 56 | Can share row 13's art |

New contracts need a row here too, unless the type's default suits them.

## Elsewhere

There is no other placeholder art in LOA so far. The menus, tooltips and quest log use text and vanilla's own widgets. Possible later pieces:

- a Prestige currency icon for the camp header and tooltips. Prestige is text only now;
- an MCM or module icon.
