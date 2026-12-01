# C16 to C18: decisions, chains and Phase 5 content (task notes)

## Goal

The player can take decisions from the camp screen, follow multi-stage stories (chains) that branch and end, and meet LOA's first events, decisions and chain in play. Modders write all three in XML.

## Design

- Roadmap → Phase 5, Decisions, events and chains. Architecture → Narrative chains. Quests and story → Events.
- C15, the events engine and window, has its own notes in [C15-events.md](C15-events.md).

## As built

- **C16, decisions.** `<Decisions>` files, in `schemas/Decisions.xsd`. A decision has ShowIf and ValidIf conditions, a cost, a cooldown and effects. It is taken from the camp screen's new Decisions tab. `DecisionService` keeps the logic and `DecisionsBehavior` saves when each decision was last taken.
- **C17, chains.** `<Chains>` files, in `schemas/Chains.xsd`. A chain has entries (an event option, a decision or a start), saved hero and settlement scopes, and stages. Each stage has a time limit, an objective (event, talk_to, travel_to, defeat_party, condition or wait), branches by option, and OnSuccess, OnExpire and OnFail exits. A stage with no objective is an ending. The camp screen's new Stories tab is the journal: each running chain, its stage text, its objectives and the days left. talk_to adds a dialogue line to the hero. defeat_party spawns its party through the PartySpawner, owned by the chain, and the party is removed when the chain moves on or ends.
- **C18, content.** 20 more events (23 in all), the decisions Hold a camp feast, Pay a bonus, Drill the company and Put word out for old debts, and the chain "The Oathbreaker's Debt", built from the design's example. The new condition `artifacts_at_least` came with them.
- **Settings.** Decisions on or off, and chains on or off.

## Save keys

`loa_decisions` (C16) and `loa_chains` (C17), recorded in `State/SaveIds.md`. Both are missing from old saves, which load with nothing taken and no chains running.

## Console

`loa.decisions`, `loa.take_decision <id>`, `loa.chains`, `loa.start_chain <id>`, `loa.chain_goto <id> <stage>` and `loa.chain_stop <id>`.

## Tests

`ChainTests` covers decisions (taking, ShowIf, ValidIf, cooldowns, saving) and chains (entries, scopes, every objective type, branches, time-outs, endings, the journal, saving), and plays The Oathbreaker's Debt to three of its endings.

## Differences from the design

- The design's `blackmail_scheme` stage is a timed event, as LOA has no scheme system yet.
