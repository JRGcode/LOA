# Art sharing audit

December 2026. This audit covers every `art=` reference in `src/LOA.Content` and every image in `src/LOA.Core/_Module/LoaArt`. It looks for places where shared artwork could replace one-off generated images. The CharacterCreator module's art is out of scope. The sections after "Done" are the audit as written, and their figures describe the project before any changes.

## Done

All five steps in the suggested order are done. `LoaArt` went from 384 images (142.6 MB) to 246 (67 MB), and no new images were generated. None of it has been checked in game yet.

| | Before | After |
| --- | --- | --- |
| Event scenes | 120 | 26 shared scenes in `event/scene/`, plus 26 kept at the top of `event/` |
| Decision icons | 54 | 18 shared icons in `decision/shared/`, plus 8 kept |
| Artifact icons | 51 (10 types × 4 rarities, 10 base icons, `perfume_bottle`) | 11 base icons and 3 rarity rings in `artifact/frame/` |
| Contract work symbols | 15 | 11 |
| Commission symbols | 14 | 13 |

### Events

Each shared scene was picked by eye from the images it replaces, then moved with `git mv` to `event/scene/<name>.png`. The others were deleted.

| Scene | Moved from |
| --- | --- |
| campfire_night | fireside_tale |
| camp_day | follower_request |
| stores | spoiled_stores |
| drill_yard | shield_files |
| sickroom | camp_fever |
| battlefield_after | battlefield_spoils |
| road | decision_survey_old_roads |
| road_danger | contract_road_watchers |
| raid | village_raid |
| river_ford | washed_out_ford |
| mountain_pass | mountain_missing_companion |
| woodland_hunt | contract_challenge_hunt |
| tavern | minstrels_verse |
| guild_hall | local_task_town_disputed_charter |
| letter | contract_challenge_missive |
| payment | contract_bonus |
| workbench | bent_tang |
| perfumer | perfume_oil |
| market | merchant_curio |
| village | local_task_village_boundary_oath |
| walls_and_gate | local_task_castle_gate_counterweight |
| lords_hall | decision_convene_patron_council |
| horse_lines | khuzait_remount_line |
| desert | sandstorm |
| ruins | old_fort_rest |
| at_sea | current_under_bow |

The final groups differ a little from the plan in section 1. `stores`, `raid` and `payment` became scenes of their own. `aserai_cistern` uses `town_aserai`, and `realm_lost` keeps its own image.

Every event keeps `art="LOA/LoaArt/event/<its id>"`, as the content rule asks (`StartTests.ShippedContentWithDedicatedArtUsesItsOwnAssetPath`). Its `fallbackArt` names the shared scene, and its own file is simply never made. **To keep an event on shared art, don't make its own image.** Dropping in `event/<id>.png` would override the scene for that event.

Kept at the top of `event/`: `default`, `pets`, `town_night`, the seven `town_<culture>` scenes, `still_water`, `commission_return`, `rival_took_contract`, `contract_rival_confrontation`, `realm_lost`, `decision_varek_rally` and the ten `varek_*` images.

### Decisions

The 18 shared icons were moved to `decision/shared/`:

- `drill`, `coin`, `map`, `song`, `book`, `feast`, `crown`, `forge`, `companions`, `sisters` and `banner`;
- one per culture, `culture_<culture>`, shared by `restore_<culture>_cause` and `restore_<culture>_realm`.

Decisions have no `fallbackArt`, but the screen tries `art`, then `icon`, then `decision/default`. So each of the 47 merged decisions keeps `art="LOA/LoaArt/decision/<its id>"` and names its shared icon in `icon=`. The companion search's hard-coded icon in `CampaignCompanionSearch` points at `decision/shared/companions`.

### Artifacts

- **Rarity is drawn as a ring.** The old rarity variants were the base icon with a different ring, identical across all ten types. So the 40 `<type>_<rarity>` files were deleted. The three rings above common were cut out of the old variants into `artifact/frame/{masterwork,famed,illustrious}.png`.
- **Where the rings show.** The camp screen (slots, list and detail) and the Expedition Returns preview draw the ring over the art. `ArtifactService.RingOf` decides when a ring shows: only over LOA's own type icons and `artifact/default`, and never for a common artifact.
- **Where they don't.** Unique portraits have their own ring painted in, so they get none. Nor does a content pack's own art.
- **The only visible change** is that illustrious items lose the faint rays inside the gold ring.
- **Modding hook kept.** `ArtOf` still tries `<type art>_<rarity>` first, so a pack can supply its own rarity variants.
- **Perfumes and the road sword.** The perfumes keep sharing `perfume_bottle`. The road sword's four forms now fall back to `artifact/blade`. Their `art=` portraits are marked as not needed in [art-needed.md](art-needed.md).
- **The Oak Standard keeps its portrait.** On a closer look it is a different picture (a green oak banner), not a copy of the famed standard.

### Contracts and commissions

- **Contracts.** `clear_the_road`, `defend_villages` and `hunt_bandits` lost their `art=` and use their type's `fight` symbol, and `supply_run` uses `delivery`. `bounty_hunt` and `restore_order` keep their own, so bounty work still looks different on the map.
- **Commissions.** `commission/default.png` was byte-identical to `commission/reliquary.png` and is deleted. A type with no commission symbol now falls back to its artifact art.

### Docs

[art-needed.md](art-needed.md) says to look for a shared scene first and marks the retired rows. [art-direction.md](art-direction.md) has the same rule.

## Summary

| | Now | After the proposals below |
| --- | --- | --- |
| Images in `LoaArt` | 384 (142.6 MB) | about 250 (about 70 MB) |
| Event scene images (760 x 760, about 1 MB each) | 120 | 48 |
| Content items pointing at an image that doesn't exist (they show the default art) | 90 | 9, all of which already show their `fallbackArt` |
| New images that have to be generated | n/a | none. Every shared scene reuses an existing image |

Where things stand:

- **Almost nothing is shared.** Of 370 distinct `art=` paths, 361 are used by exactly one item. The only shared images are the seven culture town scenes (six events each), `pets` (now only the three pet decisions) and `contracts/restore_order` (2). The culture town pattern works well, and the proposal is to extend it.
- **90 references point at images that don't exist** and fall back to `event/default` today. 80 of them are events: all 16 `age_*`, all 16 `family_*`, all 8 remembrance events, 10 provisions and battle events, 8 trait deeds, the 6 road sword steps and the 16 events in the section below. They are effectively a queue of art waiting to be generated. If they are pointed at shared scenes instead, that queue mostly goes away.
- **The newest content goes the other way.** The pets, town-night and road-and-research event files (staged, not committed) used to share `pets`, `town_night`, `traveller_bounty`, `scholar_tour` and `village_raid`. Each of those 16 events now has its own art path (`pet_cat_bird`, `night_mugging`, `traveller_keep_cover`, `scholar_collect_keepsake`, `guard_reports_a_raid` and so on), and none of the images exist yet. Unless those images are wanted, put the shared paths back. The table below does that.
- **Event scenes are 86% of the art's disk size** (123 MB of 142.6 MB). Merging them saves the most effort and the most download size.
- **No two event images are near-copies.** A perceptual-hash comparison found none, so the savings come from grouping events by subject, not from removing duplicates. The closest pair is `local_task_town_disputed_charter` and `town_task_winter_ledger`, which show nearly the same room.

## 1. Event scenes: 97 images into 25 shared scenes

Each row is one shared scene, for example `LOA/LoaArt/event/scene/<name>`. Reuse the best of the existing images listed and repoint the rest. "No art yet" lists events whose `art=` points at a missing file today. They get real art for free.

| Shared scene | Existing images it replaces | Events with no art yet that it covers |
| --- | --- | --- |
| **campfire_night**: the company round a fire after dark | fireside_tale, stranger_at_camp, officers_quarrel, ob_payment, hard_lesson, nord_shield_wall | age_a_place_by_the_fire, age_tell_it_with_their_names, death_an_empty_place, execution_the_toast_that_waited, family_the_missing_verse |
| **camp_day**: tents, cook pots and men at work | camp_wrestling, deserters_caught, follower_request, spoiled_stores, battanian_ash_branch | last_ladle, hidden_seam, mixed_cloth_sacks, age_whose_trick_is_that, age_the_second_chair, age_two_appointments, age_someone_my_age |
| **drill_yard**: files of shields and practice weapons | morning_drill, decision_lead_vanguard, decision_practice_at_arms, shield_files, vlandian_winches | age_one_more_muster, age_splinters_in_the_old_shield |
| **sickroom**: cots, basins, shuttered light | camp_fever, quarantine_house, town_task_fever_ward, local_task_village_midwife_round | |
| **battlefield_after**: the field once the fighting stops | battlefield_spoils, victory_speech, wounded_team | contested_share, sketch_of_the_field, missing_signal, one_sound_cart, bootmakers_reckoning, broken_pay_tally |
| **road**: an open road with carts and travellers | refugees_on_road, merchant_in_need, mystery_wares, stone_in_harness, decision_survey_old_roads, contract_challenge_escort, imperial_watch | death_the_empty_road, errant_oath, age_the_nearest_gate, age_an_ear_for_weather, age_the_first_wager |
| **road_danger**: riders on a ridge or a road through trees | roadside_ambush, contract_road_watchers, traveller_bounty, contract_challenge_raid | traveller_keep_cover, traveller_bounty_demand |
| **river_ford**: a swollen ford, sluice or mill race | washed_out_ford, contract_road_toll, reeds_targets, town_task_where_the_river_went, town_task_cracked_sluice, commission_pass | ford_survey, engineer_mill |
| **mountain_pass**: a narrow pass in snow and loose rock | snowbound_pass, contract_road_breakdown, mountain_missing_companion, commission_cache, sturgian_river_doors | |
| **woodland_hunt**: tracks under trees | contract_challenge_hunt | hunt_woodland, hunt_open |
| **tavern**: a crowded common room | tavern_gambler, wanderer_duel, minstrels_verse | road_sword_offer |
| **guild_hall**: a clerk's table with ledgers, scales and seals | local_task_town_disputed_charter, town_task_winter_ledger, town_task_unpaid_watch, town_task_missing_cut, town_task_fair_weight, town_task_locked_granary, local_task_town_counterfeit_weights, local_task_castle_garrison_arrears, local_task_castle_night_manifest, contract_challenge_trade, contract_challenge_criminal, decision_settle_market_dispute, commission_bargain | age_the_cost_of_a_good_name, age_what_the_box_can_hold, age_the_old_company_roll, age_on_your_own_name |
| **letter**: a sealed letter by candlelight | contract_bonus, contract_challenge_missive, decision_publish_company_chronicle | 14 family_* events (all except family_the_missing_verse and family_the_first_knife), age_a_bed_for_the_winter, execution_what_we_owe_the_living, execution_the_witnesses_account, execution_the_last_petition, execution_the_word_for_it, execution_the_invoice_you_kept |
| **workbench**: a smith's bench and forge | wandering_smith, bent_tang | smith_artifact_offers, road_sword_blade, road_sword_guard, road_sword_grip, road_sword_pommel, road_sword_appraisal, family_the_first_knife |
| **perfumer**: bottles, bowls and oils | perfume_oil, perfume_heart, perfume_fixative, scent_of_the_road | |
| **market**: a town square with stalls | merchant_curio, artifact_old_owner, artifact_rival_claim, portrait_painter, scholar_tour | scholar_collect_keepsake |
| **village**: fields, fences and a headman's yard | local_task_village_spoiled_seed, local_task_village_boundary_oath, village_raid | miller_terms, guard_reports_a_raid |
| **walls_and_gate**: a gatehouse or wall under repair | local_task_castle_gate_counterweight, local_task_town_missing_masons, town_task_fire_bell | |
| **lords_hall**: a lit hall, a high table, petitioners | decision_convene_patron_council, realm_lost, ob_confrontation, ob_witness_talk, contract_challenge_battle | cultural_oath, poet_commission, poet_recitation |
| **horse_lines** | lame_horses, khuzait_remount_line | |
| **desert** | sandstorm, aserai_cistern | |
| **ruins** | old_fort_rest | |
| **at_sea**: a deck in rough water | current_under_bow, shifting_cargo, watch_in_fog | |
| **pets** (already exists) | pets | pet_cat_bird, pet_cat_grain, pet_cat_map, pet_cat_trinket, pet_dog_boot, pet_dog_missing, pet_dog_runs_off, pet_dog_sentry. If one image is too few, use one for cats and one for dogs |
| **town_night** (already exists) | town_night | night_guard_questions, night_mugging, night_tavern_company |

Notes:

- The `family_*` events are nearly all "a letter from {KIN} arrives". The `execution_*` events are mostly papers and accounts. One `letter` scene fits them better than 20 separate paintings would.
- The six road sword steps and `smith_artifact_offers` happen at a forge bench. One `workbench` scene suits the whole chain.
- The seven culture skill dilemmas (`vlandian_winches`, `battanian_ash_branch` and the rest) take place in camp or on the road, not in town, so they go to the matching setting above rather than to the `town_<culture>` art. If culture flavour matters more than the setting, `town_<culture>` is the fallback.
- **Kept as they are (22):** the seven culture town scenes, `still_water`, `commission_return`, `rival_took_contract`, `contract_rival_confrontation` and the 11 Varek story images. Varek is the flagship start, so its art is worth keeping unique. If more savings are wanted, `varek_jarl_audience` and `varek_allies` could use `lords_hall`, `varek_fence_talk` could use `tavern`, and `varek_sworn_scouts` and `varek_wolf_sign` could use `woodland_hunt`. That would retire five more images.

## 2. Decisions: 53 icons into about 25

Decision icons are 128 x 128 and event scenes are 760 x 760 with a faded left side for text, so the two can't share files. Within decisions:

| Shared icon | Decisions | Saves |
| --- | --- | --- |
| One per culture (cause and realm share it) | restore_<culture>_cause and restore_<culture>_realm, for 7 cultures | 7 (12 if you use one generic banner and one generic crown) |
| drill | drill_company, legion_drill, raid_drill, forest_ambush_drills, steppe_ride, practice_at_arms, lead_vanguard | 6 |
| coin purse | pay_bonus, seek_old_debts, settle_market_dispute, legacy_merchant_prince | 3 |
| map and guide | caravan_guides, hire_local_guide, survey_old_roads, legacy_pathfinder | 3 |
| song | commission_company_ballad, legacy_living_legend, found_company_salon | 2 |
| book | publish_company_chronicle, legacy_tactician | 1 |
| feast and council | hold_camp_feast, convene_patron_council | 1 |
| crown | found_realm, name_heir | 1 |
| forge | commission_artifact_forge, collect_artifact_forge, commission_artifact (no image yet) | 1 |
| companions | invite_companions, review_companions | 1 |
| sword sisters | sword_sisters_charter, sword_sisters_veterans | 1 |
| banner | banner_for_outcasts, varek_rally_exiles | 1 |

Kept: abandon_realm, camp_tourney, embrace_banditry, forage_beyond_camp, legacy_captain, legacy_war_hall, winter_oath and `default`. Total saved: 28.

## 3. Artifacts: duplicate files and rarity variants

- **10 exact duplicates to delete.** Each `artifact/<type>_common.png` is pixel-identical to `artifact/<type>.png`, including `default_common`. `ArtifactService.ArtOf` tries `<type>_<rarity>` and then `<type>`, so deleting the `_common` files changes nothing on screen.
- **`commission/reliquary.png` is identical to `commission/default.png`.** Delete one of them. Check the fallback in `CommissionTrackerView` first: without `commission/reliquary` it falls back to `artifact/reliquary`, not `commission/default`.
- **30 more rarity variants** (`_masterwork`, `_famed` and `_illustrious` for each of 10 types) could become the base icon plus a rarity frame or glow drawn by the widget. That needs a small UI change in `CampScreenVM` and the artifact widgets, but it removes 30 images and means a new artifact type only needs one icon.
- **Perfumes and the road sword already share art.** Their `art="…/unique/perfume_*"` and `art="…/unique/road_sword_*"` paths point at files that don't exist, and `fallbackArt` (`perfume_bottle` and `blade_<rarity>`) is what shows. Either remove the dead `art=` paths or mark them in `art-needed.md` as not needed, so nobody generates nine more icons.
- `unique/oak_standard` is visually very close to `standard_famed` (hash distance 12). It could simply use that.

## 4. Contracts

31 of the 38 contracts already use their type's default icon. Five of the seven contracts with their own icon are close to a type default:

- `hunt_bandits`, `bounty_hunt`, `clear_the_road` and `defend_villages` are all `beat_parties`, so they could use `fight`. `art-needed.md` row 15 wants bounty hunt to look different from hunt bandits, so keeping one of them is reasonable.
- `supply_run` could use `delivery`.

That saves up to 5 icons. These are map badges, though, and a distinct symbol helps players tell work apart on the map, so this is the lowest-value change in the audit.

## 5. Camp, officers, traits, attachments, purposes: keep

These icons sit side by side in grids, where each one identifies its slot, so sharing inside a grid would confuse players. A few pairs appear on different screens and could share if you want to go further:

| Officer | Shares a subject with |
| --- | --- |
| huntsman | trait `hunter`, attachment `hunters_camp` |
| master_bowman | attachment `archery_butts` |
| master_of_horse | attachments `horse_lines` and `remount_string` |
| physician | attachment `bonesetters_bench` |
| master_at_arms | trait `arms_veteran` |
| sword_master | trait `blademaster` |
| shield_sergeant | attachment `shield_wall_yard` |
| chronicler | trait `poet` |

Officers and attachments are 96 px and traits are 128 px. They are drawn at prefab sizes, so mixing them works, but test it in game.

## Suggested order

1. Delete the 10 `_common` duplicates. No code change, no visual change.
2. Point the 80 events with no art at shared scenes. This only edits `art=` attributes. Players see real art instead of the default, and the art queue shrinks.
3. Fold the 97 existing event images into the 25 scenes. This edits `art=` and deletes about 72 images (about 74 MB).
4. Merge the decision icons.
5. Optionally, draw rarity frames in the UI instead of using rarity variants, and merge the contract icons.

Two follow-ups for the docs: add a "use a shared scene first" rule to `art-direction.md`, and update `art-needed.md` so retired rows say which shared image they use.

## How this was measured

The audit scanned every `art=` attribute in the content XML and the art paths hard-coded in `LOA.Core`. It compared them with the PNGs in `LoaArt`, compared every pair of images with a 256-bit difference hash, and read each event's trigger and opening text to group events by setting. Images that look unused are reached by naming convention (`<type>_<rarity>`, `commission/<type>`, camp `_building` variants, `fallbackArt`), so the audit doesn't call them dead.
