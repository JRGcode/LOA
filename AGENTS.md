# LOA — AI Agent Development Guide

This guide is for AI coding agents (Claude Code and similar) building Life of Adventure. The design lives in the [LOA design doc](https://claude.ai/artifact/3ovgWHk3h7XPifHwYzPm6k). This file says how to build it: the rules, the repo, the commands and when a change is done.

This file is a copy of the [AI Agent Development Guide](https://claude.ai/artifact/PKJU1MxeskB4kPqhgujuuR). Change the guide doc first, then copy the change here, so the two stay the same.

## Ground rules

**Always**

- Treat the design doc as the spec. When code and design disagree, or the design is silent, stop and leave a comment on the relevant section rather than guessing.
- Check every Bannerlord type, method and field against the decompiled assemblies for the pinned game version before using it. Never write an API from memory.
- Put content in XML and logic in C#. If a new event, contract or artifact needs a code change, add a generic condition or effect instead of special-casing it.
- Send every bonus through the modifier service so it shows in tooltips.
- Keep each change to one system and one roadmap phase, and finish it with a build, tests and a note for the human tester.

**Never**

- Commit TaleWorlds assemblies, decompiled game code or game assets. They are copyrighted and stay outside the repo.
- Edit files in the game install, other than deploying the built LOA module.
- Reuse or renumber a save id, or rename a saved field without a migration.
- Add a Harmony patch where a game model, campaign event or behaviour would do (see Harmony rules below).
- Hard-code player-facing text. All text goes through `{=loa_...}` localization strings.
- Mark work as done that was not built and tested, or claim it works in game when no human has run it.

## Repo layout and setup

The repo builds two Bannerlord modules. `LOA` comes from two projects: `LOA.Core` (all C#) and `LOA.Content` (XML only), matching the design's rule that LOA's own content uses the public modding API. `CharacterCreator` is a stand-alone character creation module with no LOA code, so it can ship as its own mod. LOA lists it as an optional dependency and plugs in through its API, and works without it.

```text
LOA/
  AGENTS.md, CLAUDE.md        this guide
  LOA.sln                     the solution: LOA.Core, LOA.Content, CharacterCreator,
                              LOA.Tests, LOA.XmlCheck
  Directory.Build.props       game version pin, package versions, shared build settings
  Directory.Build.targets     build overrides that must load after NuGet package targets
  Directory.Build.user.props  GameFolder path (git-ignored, per machine; copy the .example)
  dotnet-tools.json           local .NET tools (ilspycmd), installed by dotnet tool restore
  src/
    LOA.Core/
      Services/               modifier service, registries, PartySpawner, conditions, effects
      Systems/                one folder per system: Bands, Camp, Artifacts, Paths, Contracts,
                              Decisions, Events, Chains, Intrigue, NpcAdventurers, StartScreen
      State/                  saved state classes and the SaveableTypeDefiner
      Integration/            game models, campaign behaviours, Harmony patches (rare)
      Adapters/               version-sensitive game calls
      UI/                     Gauntlet view models and prefabs
    LOA.Content/
      ModuleData/LOA/         events, chains, contracts, artifacts, starts, compat profiles
    CharacterCreator/         stand-alone creator module (no LOA code; optional for LOA)
      Api/                    the API other mods, LOA included, register with
      Creation/               the creation stage, session and rules
      UI/                     view models and the stage view
      _Module/                SubModule.xml, brushes and the prefab
  schemas/                    XSD for every content file type
  tests/LOA.Tests/            unit tests (no game needed)
  tools/                      LOA.XmlCheck (XML validator), decompile.ps1
  refs/                       decompiled game code (git-ignored, never committed)
```

**Toolchain**

| Need | Use |
| --- | --- |
| Target framework | .NET Framework 4.7.2 for the Steam and GOG builds |
| Game assemblies to compile against | BUTR's `Bannerlord.ReferenceAssemblies` NuGet packages, pinned to the game version in `Directory.Build.props` |
| Module packaging and deploy | `Bannerlord.BuildResources`, which writes `SubModule.xml` and copies the build to `GameFolder/Modules/LOA` |
| Dependencies | Harmony, ButterLib, UIExtenderEx, MCM, all from NuGet and listed as module dependencies |
| Decompiling | `ilspycmd` (ILSpy's command line) |

**Commands**

| Task | Command |
| --- | --- |
| Build | `dotnet build -c Release` |
| Build and deploy to the game | `dotnet build -c Release -p:DeployToGame=true` (needs `GameFolder` set) |
| Unit tests | `dotnet test tests/LOA.Tests` |
| Validate all XML | `dotnet run --project tools/LOA.XmlCheck -- src/LOA.Content` |
| Decompile the pinned game version into `refs/` | `powershell -ExecutionPolicy Bypass -File tools/decompile.ps1` (add `-Assemblies a.dll,b.dll` for just some) |

Agents can build, test and validate without the game installed. Only deploying and playing need a game install, and playing needs a human. To set up a new machine, copy `Directory.Build.user.props.example` to `Directory.Build.user.props` and set `GameFolder`. A plain build never touches the game folder; only `-p:DeployToGame=true` copies both modules there. The decompile script runs in Windows PowerShell 5.1 or PowerShell 7 and refuses to run if the installed game is not the pinned version.

## Working with Bannerlord's code

Bannerlord has no official API docs, so the decompiled game code is the reference. Agents must read it, not recall it.

- **Pin one game version.** `Directory.Build.props` names the game version LOA targets. Reference assemblies, decompiled code and every API claim use that version. Moving to a new game version is its own task.
- **Decompile, then search.** `tools/decompile.ps1` runs `ilspycmd` over the game's `TaleWorlds.*.dll` and `SandBox*.dll` files into `refs/<version>/`. Before using an API, search there for the type and read its source. Name the file you checked in the task notes.
- **Learn from vanilla.** For a new behaviour, find the closest vanilla `CampaignBehaviorBase` (for example `RecruitmentCampaignBehavior` for the recruitment lockdown) and follow how it registers events, adds menus and saves data.
- **Keep version-sensitive calls in `Adapters/`.** Party creation, party position, kingdom creation, character creation and recruit screens have changed between versions. Systems call the adapter, never the game directly.

**Hooking into the game, in order of preference**

| Choice | When to use it |
| --- | --- |
| Campaign events (`CampaignEvents.*`) | React to something that happened: daily tick, battle ended, settlement entered |
| Game models (`AddModel` with a subclass of the default model) | Change a number the game calculates: speed, wages, party size, morale |
| Campaign behaviours, menus and dialogue lines | Add features, menus, conversations and quests |
| Harmony patch | Only when none of the above can do it |

**Harmony rules**

- Every patch lives in `Integration/Patches/`, one class per patched method, with a comment saying why no model or event could do the job.
- Prefer postfixes. A prefix that skips the original needs the same written reason plus a compatibility note in the design doc's compatibility table.
- Patch by name through `AccessTools` and check the target exists at start-up. If it is missing, log it and switch that feature off instead of crashing.
- Model overrides must wrap the model that was registered before LOA, not the vanilla default, so overhauls that also replace the model still work.

## Code conventions

| Area | Convention |
| --- | --- |
| Namespaces | `LOA.<Folder>.<System>`, e.g. `LOA.Systems.Contracts` |
| One behaviour per system | Each system has one `CampaignBehaviorBase` that registers its events and saves its state. Behaviours talk to each other through services, never directly |
| Services | Shared logic (modifiers, conditions, effects, registries, spawning) lives in services, reached through `LoaServices`. No other static mutable state |
| Bonuses | Add a modifier with a stat key, value, source name and optional end date. Game models read it and add it to `ExplainedNumber` with the source name |
| Saving | One `LoaSaveDefiner : SaveableTypeDefiner` with a fixed base id. Every saved class and field gets a number that is never reused. Record each new id in `State/SaveIds.md` |
| Text | `new TextObject("{=loa_contract_escort_title}Escort the caravan")`. Ids are `loa_` + system + purpose and must be unique. After changing any text, run `tools/extract-strings.ps1` to rebuild `ModuleData/Languages/EN`; a test fails if it is stale |
| Settings | User-facing switches (system on or off, NPC adventurer cap) go in the MCM settings class. Every system has an on/off switch |
| Randomness | Take an `IRandom` from the services so tests can seed it. Never call `MBRandom` directly in system logic |
| Errors | Bad content is logged with the file and line and then skipped. LOA never throws into the game loop |
| Logging | `LoaLog.Info/Warn/Error`, written to LOA's own log file, with the system name as a prefix |

**Conditions and effects**

New gameplay checks and outcomes are written once as a condition or an effect class and registered by their XML name (`gold_at_least`, `add_modifier`, `spawn_party`). After that, any event, decision, contract or chain can use them. Each one ships with an XSD entry and a unit test.

## Task workflow

Agents work one roadmap phase at a time, in the order the design doc's roadmap gives, in small tasks that each end in a working build.

1. **Read the brief and the design.** Open the design section the brief names and its open comments. List anything unclear; if it blocks the work, comment on the design doc and stop.
2. **Check the game code.** Find the vanilla classes involved in `refs/` and note them.
3. **Plan.** Write a short plan in the task notes: files to add or change, save ids needed, new conditions or effects, tests.
4. **Build the smallest working slice.** Services and state first, then the behaviour, then XML content, then UI.
5. **Test.** Unit tests for the logic, XML validation for the content, then a full build.
6. **Write the in-game check.** A short script for the human tester: console commands to run and what they should see.
7. **Update the docs.** If the code had to differ from the design, say so in a comment on the design doc. Add new XML elements to the modding docs.

**Definition of done**

- [ ] `dotnet build -c Release` passes with no new warnings
- [ ] `dotnet test` passes, with tests for the new logic
- [ ] All XML validates against the schemas
- [ ] New save ids are recorded and none were reused
- [ ] Every new bonus shows in a tooltip with its source name
- [ ] Every new player-facing string has a `{=loa_...}` id
- [ ] The system's on/off switch works, and switching it off leaves the game playable
- [ ] Any Harmony patch has a written reason and a start-up check
- [ ] The in-game check script is written
- [ ] A human has run the in-game check (the agent never ticks this one)

## Testing

Agents cannot run Bannerlord. Keep game logic in plain C# classes that unit tests can reach, and keep the code that touches the game thin.

| Area | How to test | Who runs it |
| --- | --- | --- |
| Modifier stack: sums, caps, sources | Unit tests against the bonus service with fake sources | Agent |
| Conditions and effects | Unit tests with a fake game state behind the Adapters interfaces | Agent |
| XML loading: events, chains, starts, adventurers | Load every file in `src/LOA.Content` in a test; fail on any error | Agent |
| Reward tables and random rolls | Unit tests with a seeded `IRandom`; check the spread over many rolls | Agent |
| NPC adventurer planner | Unit tests with a seeded `IRandom` and a fake map; check goal choices | Agent |
| Behaviours, menus, dialogue, UI | In-game check script | Human |
| Save and load | In-game check: save, quit, load, compare | Human |
| Overhaul compatibility | Load order runs with the target overhauls | Human |

**Console commands.** Every system adds debug commands so a tester can reach its content fast. Agents write the commands alongside the system.

| Command | What it does |
| --- | --- |
| `loa.reload` | Reloads all LOA XML without restarting |
| `loa.start_chain <id>` | Starts a narrative chain at its first step |
| `loa.fire_event <id>` | Fires an event now, skipping its conditions |
| `loa.give_artifact <id>` | Gives the player an artifact |
| `loa.give_band <id> [count]` | Adds a band to the player's party |
| `loa.spawn_contract <id>` | Spawns a contract and its parties near the player |
| `loa.spawn_adventurer <id>` | Spawns an NPC adventurer company near the player |
| `loa.bonuses` | Prints every active bonus and its source |
| `loa.dump_state` | Writes LOA's saved state to the log |

**Save compatibility.** Before any change to a saved class, check `State/SaveIds.md`. Never change or reuse a save id. A new field must have a safe default for old saves. Each release keeps a test save from the last release; the human tester loads it as part of the release check.

## Writing XML content

LOA's own events, chains, starts, artifacts, bands and adventurers use the same XML format as content packs. Write them as a modder would, and if something can't be expressed, add the condition or effect in C# rather than special-casing the content.

- **Ids.** Every id has a namespace: `loa:` for LOA's own content, the pack's prefix for anything else. Ids are lower case with underscores and never change once released.
- **Text.** Every player-facing string uses a `{=loa_<id>_<part>}` text id, so it can be translated. Never write text inside C#.
- **Game references.** Refer to game objects by their string id, such as `town:tyal` or `culture:sturgia`. Never by index or display name.
- **Setting tags.** Content that depends on Calradia's map, cultures or lore carries `setting="calradia"`, so overhauls with their own maps can switch it off.
- **Validation.** Every file must validate against the schemas in `schemas/`. Run the XML check before committing. A new element or attribute needs a schema change first.
- **Weights and cooldowns.** Every random event needs a weight and a cooldown, so it can't repeat often.

**Event and chain checklist**

- [ ] Its trigger and conditions can't fire it in the wrong place, such as during a siege or while a prisoner
- [ ] Every option has a tooltip showing its effects
- [ ] At least one option is open to every character, so no one gets stuck
- [ ] Rewards fit the reward tables in the design doc
- [ ] Each chain step can time out, and a failed or missed step ends the chain cleanly
- [ ] Any spawned party is cleaned up when the event or chain ends
- [ ] A console command reaches it for testing

## Task brief template

Use this template to hand a task to an agent. A brief should fit on one screen. If it doesn't, split the task.

```markdown
# Task: <short name>

## Goal
One or two sentences on what the player or modder can do once this lands.

## Design
Link to the design doc section, for example "Troops and rewards → Unit acquisition".
Any decisions made since the design was written.

## Files
- Add: src/LOA.Core/Systems/<System>/...
- Change: ...
- Don't touch: ...

## Acceptance criteria
- [ ] ...
- [ ] Unit tests cover ...
- [ ] Console command <loa.command> reaches it

## Out of scope
What this task must not do, even if it looks related.

## In-game check
Steps the human tester will run, and what they should see.
```
