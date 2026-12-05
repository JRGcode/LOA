# Testing notes, batch 6

Four requests from the human tester after batch 5, and what was built for each. The build has no warnings, and the 1310 unit tests and the XML check (33 files) pass. It is deployed to the game, and no human has played any of it yet. The check is in [testing-notes-batch-6-in-game-check.md](testing-notes-batch-6-in-game-check.md).

## Desertion with a party that fits

| # | Request | What changed |
| --- | --- | --- |
| 2 | Troops deserted though the party size matched its limit. The troop count on the map bar was red until the party screen was opened | The game caches each party's size limit and only works it out again when the roster changes. A limit read while a save loads, before LOA is ready, stayed at vanilla's number, so the daily desertion check saw too many men. `Adapters/PartySizeCache.cs` asks the size model for the limit and, if the cached one differs, marks the roster changed so the next read is fresh. `BandsBehavior` runs it when the save loads and every hour, and logs "Party size limit was stale" when it fixes one. No Harmony. |

## Heirs

| # | Request | What changed |
| --- | --- | --- |
| 1 | Choose who to play on as when the character dies, family or companion, inheriting the camp as it is, as a decision | A new decision, **Name your heir** (`loa:name_heir`, Realm, 7-day cooldown), opens a picker of grown family and companions: family first, then companions. A companion named heir swears into the family, because the game's heir list only has family in it. When the player dies, the named heir is brought into the player's party before the game's heir choice opens, and heads that list, already chosen (`LoaHeirSelectionModel`). The camp, bands, officers, artifacts and men belong to the clan and party, so whoever is picked finds them as they were. An heir who is a prisoner stays where they are; one leading their own party stays with it. Once the heir inherits, no heir is named. A new switch, **Heirs** in Mod Options, hides the decision and leaves the game's own choice alone. |

New conditions `heirs_enabled` and `has_heir_candidates`, and effect `name_heir`. Console: `loa.heir`, `loa.name_heir [hero id]`, `loa.clear_heir`.

## Culture restorations

| # | Request | What changed |
| --- | --- | --- |
| 3 | Special decisions per culture, with high requirements, to restore a culture's realm once it is wiped from the map: war with whoever holds its lands, and the lands given to a clan of that culture | Twelve decisions in `decisions/restorations.xml`, two for each main culture, all `setting="calradia"`, Realm category, one-year cooldown. Each shows only to a character of that culture. The first takes up the cause, and the second crowns a restored ruler. |

**Taking up the cause** (`loa:restore_<culture>_cause`) needs:

- no kingdom of the culture left standing, and at least one of its towns or castles held by another realm;
- no liege: an independent company, or a ruler of its own realm (a vassal or mercenary would drag their liege into the war);
- clan tier 4, 100 men, 600 Prestige and 25,000 gold (the Empire: tier 5, 150 men, 1,000 Prestige, 40,000 gold).

It declares war on every realm holding the culture's towns and castles, costs the gold and half the Prestige, and gives 50 renown and +10 morale for 120 days.

**Crowning a ruler** (`loa:restore_<culture>_realm`) needs the cause taken up, still no kingdom of the culture, two of its towns or castles held by the player's clan (three for the Empire), and a noble clan of the culture left to rule. It founds the realm under the highest-tier free noble clan of that culture (not the player's, and not one ruling a kingdom). That clan gets every town and castle of the culture the player holds. The new realm makes peace with the player and takes up the player's wars on the holders. The player's relation with its ruler rises by 30. It gives back the Prestige, adds 150 renown and +10 morale for 60 days.

| Culture | Cause | Crown | Realm |
| --- | --- | --- | --- |
| Battania | Restore the rightful forest rulers | Crown a High King of Battania | Battania |
| Vlandia | Call the knights of Vlandia home | Seat a Vlandian king | Vlandia |
| Sturgia | Raise the northern war-host | Seat a Sturgian ruler on the high seat | Sturgia |
| Khuzait | Raise the horsetail standard | Call the clans to choose a Khan | Khuzait Khanate |
| Aserai | Answer the call of the Banu | Raise a new Sultan | Aserai Sultanate |
| Empire | Restore the Calradic Empire | Raise a new Emperor | Calradic Empire |

The Empire's cause needs all three imperial kingdoms gone, since they share the culture. A culture's towns and castles are the ones the map gives it; a capture doesn't change a town's culture. A new switch, **Culture restorations** in Mod Options' Lands and realms group, hides all twelve.

New conditions `restoration_enabled`, `culture_kingdoms_at_most`, `culture_fiefs_at_least` (`held="player|others"`), `can_restore_kingdom` and `serves_no_liege`. New effects `declare_war_on_culture_holders` and `restore_kingdom`. Console: `loa.restoration [culture]`, `loa.restore_war <culture>`, `loa.restore_kingdom <culture>`.

## Events that show your character

| # | Request | What changed |
| --- | --- | --- |
| 4 | More events that show the player's character model | The event window only stood the 3D player in front of the picture when the event had no art of its own, or had a second person in it. Now every event has art, so most events showed no one. Events can now say `figures="player"`, which always shows the player, and the actor too if there is one. `figures="none"` shows no one, and `auto` (the default) keeps the old rule. The 27 LOA events with no second person now use `figures="player"`, with a pose and face for the choosing page and one for each answer, some with a gesture (a cheer, a pointed threat, a wave goodbye). Answers with a skill check have one pose for success and one for failure. |
| 4 | | Seven new events about the character, also `figures="player"`, in `events/character_moments.xml`: **A Likeness in Oils** (a painter in a town), **Steel at Dawn** (morning drill), **A Tale by the Fire**, **A Face in Still Water** (a rare quiet moment), **The Field is Ours** (after a won battle), **A Hard Lesson** (after a lost one) and **Your Name in a Song** (a minstrel in a town, clan tier 2 and up). Each has a weight and a cooldown, and at least one answer open to everyone. Rewards are the size of the other camp events: up to 15 Prestige, 5 renown, +12 morale for a week, or 500 skill experience. |

The finished art of the 27 older events was painted with no figure in mind, so the player now covers part of its left third. `docs/art-needed.md` says so, and has rows 188 to 194 for the new events, drawn with the left third quiet. Until that art exists, the new events use the default event picture.

The commission events in `events/artifact_commissions.xml` (Codex's) were left as they were. The contract challenge events already show the patron and the player.

## Save ids

One new key, `loa_named_heir` (a string, `SuccessionBehavior`), in `State/SaveIds.md`. Restorations save nothing of their own: the cause is a story flag. The figures switch is content.

## For the design doc

- Heirs: the decision, companions swearing into the family, and the heir brought into the party before the game's choice. LOA uses the game's own heir pop-up rather than a screen of its own.
- Culture restorations: the twelve decisions, their requirements and the realm founded under a native clan. Restoration has no behaviour class of its own, against "one behaviour per system": it has no state or events to keep, only conditions and effects, and its switch is in Mod Options.
- Not done from request 3: restorations for cultures beyond the six main ones, such as the Nords, and restoring a character's "default starting area" rather than their culture's realm. Both need a design decision.
- Events: the `figures` attribute, and art for `figures="player"` events keeping the left third quiet.
- No Harmony patches in this batch.
