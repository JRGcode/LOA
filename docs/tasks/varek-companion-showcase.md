# Task: Varek's companion and feature showcase

## Goal

A start can give the player up to four companions who join the clan and party on day one. Varek the Exile now starts with Ingrith, a Sturgian huntress, and his story is a long chain that uses nearly every chain, event and scripting feature the mod has, so modders can copy a working example of each.

## Design

Decisions, events and chains, and the start screen. The design was silent on start companions; they follow the start's own hero: a name, gender, age, equipment, skills and traits from XML.

## What changed

**The mod**

- `schemas/Starts.xsd`: a `<Companion>` element (up to four) with `scope`, `name`, `female`, `age`, `culture`, `equipment`, `<Skill>` and `<Trait>`.
- `StartTemplates`, `StartDefinitions`, `StartService`, `LoaStartActions`, `CampaignStartWorld.AddCompanion`: the companion is made from a wanderer template of the start's culture, joins the player's clan and party, and fills a hero scope of its own name in any chain the start begins.
- `ChainService.OnStartChosen` passes the start's companion scopes to its chains. `start_chain` passes its caller's hero and settlement scopes on.
- `ChainDefinitions`: a `travel_to` objective whose `settlement=` names one of the chain's settlement scopes is an error (use `scope=`). This was a real bug in the first Varek chain: it waited for a town called "varcheg".
- `schemas/Events.xsd`: the `party_companion` and `wanderer_here` hero picks are documented.
- Content: `starts.xml` (Ingrith), `chains/varek.xml` (14 stages, four endings and a side chain), `events/varek.xml` (six new events), `spawns.xml` (`loa:varek_tyal_wardens`), `bands/varek.xml` (`loa:tyal_huscarls`), `adventurers/varek.xml` (`loa:ragna_grey_pelt`), `decisions/varek.xml` (`loa:varek_rally_exiles`), `dialogues/varek.xml` (`loa:varek_lord_word`).
- `docs/modding-guide.md` section 6 is rewritten, with a table of where in Varek's story each feature is used. `docs/art-needed.md` rows 195 to 201.

**The editor (LOAEditor)**

- The schemas folder is synced with LOA's.
- A start's overview shows its hero and each companion.
- Making a chain from a start adds a `party_companion` scope for each companion, and the chain's character card says which companion fills it.
- New checks: more than four companions, a scope used twice, a companion no chain of the start uses, and `travel_to` with both or neither of `settlement` and `scope`, or `settlement=` naming a settlement scope.

## Save ids

None. The companion is an ordinary hero, and chain scopes were already saved.

## Tests

`StartTests` cover companion parsing, the limit of four and the scope handed to the chain. `ChainTests` walk Varek's chain through every branch: retaking Tyal, selling the claim, a failed scouting check, losing the duel, the hidden ambush option, the side chain running out with no notable, the wolves getting away, never reaching Varcheg, and the new `settlement=` check. 1337 tests pass, the build is clean and all 49 content files validate.

## In-game check

See [varek-companion-showcase-in-game-check.md](varek-companion-showcase-in-game-check.md).
