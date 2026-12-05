# Testing notes, batch 4

Notes from the human tester while testing the batch 3 build, and what was built for each. Every note is built and deployed: the build, the 1168 unit tests and the XML check pass. No human has played any of it yet. The check is in [testing-notes-batch-4-in-game-check.md](testing-notes-batch-4-in-game-check.md).

## Lords, vassals and mercenaries

| # | Note | What changed |
| --- | --- | --- |
| 1 | Lords shouldn't offer an adventurer mercenary service in dialogue | While the player runs an adventurer company and Landing is on, the lords' "I am offering my sword as a mercenary" line (`player_is_offering_mercenary`) and the related mission line (`lord_request_mission_ask`) are hidden (`Adapters/ConversationLines.cs`). With Landing off, or once the clan is landed, they show as vanilla has them. |
| 1 | Becoming a vassal should warn that it ends the adventurer playstyle | Before the oath, the lord warns that a sworn vassal holds land, raises levies and rides when summoned. The player can go on ("I understand. I am ready to swear", with a tooltip listing what ends and what is kept) or step back. Every vanilla oath goes through the same lord line, so the warning covers the lord dialogue and the vassal offer alike. Swearing fealty lands the clan (`OnClanChangedKingdomEvent`), and a save with a vassal clan loads as landed. |
| 1 | A landed player should be able to give it all up and start again as an adventurer | The camp key on a landed clan opens a lord's camp menu instead of the adventurer's camp. Its option "Give up your holdings and take to the road again" asks for confirmation, then leaves the kingdom, gives away every town and castle, and turns the clan back into an adventurer company with its bands, companions, artifacts and gold. Men without a band leave. It is the same `abandon_realm` the Decisions tab uses. |
| 5 | Mercenary offers come too early | Kingdoms only offer mercenary service once the company has finished 50 contracts with a success, or holds more than 10,000 Prestige. `LoaClanTierModel` wraps the clan tier model registered before LOA and sets the mercenary tier out of reach until then. The count is saved as a `D|count` line in `loa_contracts`, which older builds skip (old saves start at 0). `loa.contracts` shows the count and whether offers are open. |

## Stories

| # | Note | What changed |
| --- | --- | --- |
| 2 | It is too hard to find a specific person, as in The Oathbreaker's Debt | An open "talk to" objective on the Stories tab gets a line under it with the day's word of where that person is: in a place, seen near a place, held prisoner near a place, or no word. It is worked out once a day (`Systems/Chains/Whereabouts.cs`, `Adapters/HeroLocator.cs`), so it doesn't track the person hour by hour. The story card is 22 pixels taller so four objective lines fit. |

## Artifacts

| # | Note | What changed |
| --- | --- | --- |
| 3 | An artifact's story shouldn't log repairs | An artifact's history now records only when it was found. Repairs, improvements and breaking aren't recorded, and old saves' entries for them are hidden. An artifact can carry a written story, a new `story` attribute in the content, shown after the day it was found. Four of LOA's uniques have one: the Oak Standard, the Senate Seal, Tyal's Due and the Lance of the Hundred Lists. |
| 4 | An easy way to add artifacts from a file | A new file type, `<EasyArtifacts>`: one `<Artifact name slot [rarity] [culture] [description] [story] [art]>` per artifact with `<Bonus stat value>` lines, where `value="+8"` is a flat amount and `"+4%"` a percentage. LOA makes the id from the pack id and the name, and makes the text ids, so a modder writes only the name, the slot and the bonuses. It has its own schema (`schemas/EasyArtifacts.xsd`). LOA's own `artifacts/easy_artifacts.xml` adds three: the Ferryman's Lantern, the Shield-Wall Drum and the Moneylender's Ledger. Each names its own picture under `LoaArt/artifact/unique/`; until those are painted (rows 120 to 122 of `docs/art-needed.md`) they show the placeholder. |

## Modding

| # | Note | What changed |
| --- | --- | --- |
| 6 | A document showing how to add artifacts, dilemmas, buildings and a chain like Varek the Exile | [docs/modding-guide.md](../modding-guide.md): setting up a pack, the rules every file follows, artifacts in the easy and full formats and how players get them, dilemmas and decisions, camp buildings and attachments, the Varek chain stage by stage, testing with the console, and lists of stats, conditions and effects. Linked from the README and `schemas/README.md`. |

## Save ids

No new save keys. `loa_contracts` gained the `D|count` line (see `State/SaveIds.md`).

## Found while working on this

Unique artifacts can't be found in normal play. Only a start, an event or chain effect, or the console hands them out. LOA's contracts no longer draw from reward tables, and spawned parties only drop generic artifacts. The modding guide explains how a pack hands its own uniques out. LOA itself needs a decision on where its uniques should come from.

## Design doc

Comments to add to the design doc: the hidden mercenary lines and the oath warning, swearing fealty landing the clan, the lord's camp menu and giving up holdings, the mercenary offer threshold (50 contracts or 10,000 Prestige), the Stories tab's daily whereabouts line, an artifact's history recording only when it was found plus the `story` attribute, the `<EasyArtifacts>` format, and the modding guide.
