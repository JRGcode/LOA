# Ventures, courtship and War Sails content

Contracts and stories for native systems LOA did not touch. Vanilla notable quests are left alone on purpose.

## What landed

| Feature | How it works |
| --- | --- |
| Village contracts (3) | Strayed flock, fouled well, miller's quarrel. Task contracts posted by town notables, resolved at a village. |
| Board game contract | `win_board_game`. The first decided game in the town's tavern or keep settles it. |
| Smithing contract | `smith_weapon`. Rolls a weapon kind (sword, two-handed sword, axe, polearm) and a difficulty; needs a weapon you forged of tier level + 1 or better, handed over from the town menu. |
| Alley contract | `take_alley`. Tiers 3 and 4. Succeeds when you take an alley in that town through the game's own fight. |
| Caravan master | Chain `loa:caravaneer`. Two checks; pass both and the caravan costs half. |
| Courtship | Conversation. Companions of the opposite sex (relation 20, "walk with me" raises it weekly) or nobles who are not clan heads (relation 30 with a dowry, 40 to elope). A noble needs 50,000 to 100,000 gold shown by clan tier; the dowry is paid, elopement costs -80 with the clan head. The wedding is a dilemma three days later. |
| Beached hull (War Sails) | Chain `loa:beached_hull`. Gives a `northern_light_ship` and the Grey Gull figurehead. |
| Figureheads (War Sails) | New camp slot `figurehead` and stat `sea_speed`. Random finds only with the DLC on. |
| Sea dilemmas (War Sails) | Eight weather and fishing dilemmas. |

New conditions: `weather_is`, `can_form_caravan`, `can_court`, `can_receive_ship`. New effects: `form_caravan`,
`marry_hero`, `give_ship`. No new save ids: a smithing order keeps its weapon kind in the contract's party count.

## Game code checked (refs/1.5.7)

`CampaignEvents.OnPlayerBoardGameOverEvent`, `CampaignEvents.AlleyOccupiedByPlayer`, `ItemObject.IsCraftedByPlayer`,
`Alley.State`, `MarriageAction`, `DefaultMarriageModel`, `CaravanConversationsCampaignBehavior`, `CaravanHelper`,
`MapWeatherModel`, `ChangeShipOwnerAction`, `NavalDLCCheats`, War Sails `ship_hulls.xml`.

## In-game check

Run in a campaign with LOA; steps 6 to 8 need War Sails.

1. Take each village contract from a town board (or `loa.spawn_contract loa:village_strayed_flock`). Visit the village; the dilemma opens and ends the contract.
2. `loa.spawn_contract loa:tavern_wager`. Play a board game in that town's tavern. A win pays; a loss fails.
3. `loa.spawn_contract loa:smith_commission`. Forge what it asks for, then use the town menu's hand-over option. The quest log should name the weapon and tier.
4. `loa.spawn_contract loa:alley_claim` in a town with a gang alley. Take the alley with a companion to run it.
5. `loa.start_chain loa:caravaneer` with a companion in the party. Check the caravan appears on the map and survives save and load.
5b. While unmarried, talk to an opposite-sex companion ("Walk with me a while") and to a noble ("I would speak of us"). Check the options, finish a wedding of each kind (dowry and elopement on spare saves), and that the spouse is in your clan and party after save and load.
6. `loa.start_chain loa:beached_hull` in a port. Check the ship is in your fleet and the Grey Gull is in your artifacts.
7. Open the camp screen: a Figurehead slot shows. Equip the Grey Gull and check the speed tooltip at sea.
8. Sail in clear, rainy and stormy weather and check the new dilemmas turn up (or `loa.fire_event loa:shoal_water`).
9. Without War Sails: no figurehead slot, no hull rumour, no sea dilemmas.
