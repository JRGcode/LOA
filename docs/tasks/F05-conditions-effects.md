# Task: F05 Conditions and effects libraries

Roadmap phase 1, Foundation. Follows F04 (saving modifiers). Covers the Foundation item "the conditions and effects libraries": the named checks and actions every event, decision, contract and chain will use from XML.

## Goal
Content can say `<Condition type="gold_at_least" value="500"/>` and `<Effect type="add_gold" value="-500"/>`, combine conditions with `All`, `Any` and `Not`, and point them at a named scope. A modder who writes C# adds a new type with one attribute, e.g. `[LoaEffect("grant_title")]`, and any pack's XML can use it. Bad XML is reported with file and line and skipped.

## Design
"Architecture and modding": Shared services → Conditions and Effects; Example definition (`ShowIf`, `ValidIf`, `Effects`); Three levels of authoring → *registered by attribute*; Scopes (CK3-style); Tools for authors → *load-time validation reports bad ids, missing scopes ... with file and line*.

Decisions made here:
- **The library lives in `Services/Scripting`, plain C#.** Conditions and effects read and change the game through `IGameWorld`, which `Adapters/CampaignWorld` implements. Tests use a fake world.
- **A type is a class with an attribute and a constructor that takes `ScriptArgs`.** The constructor reads its XML attributes through `ScriptArgs`, which records errors with file and line. Any attribute the type did not read is an error, so typos are caught at load.
- **Scopes hold string ids, not game objects,** so a chain can save them later. This slice supports hero scopes. `root` is the player. Other names (`giver`, `target`, saved scopes) are set by whoever runs the script; an unset scope fails the condition, or skips the effect, with a reason. `scope="scope:oathbreaker"` and `scope="oathbreaker"` mean the same.
- **Conditions return a reason when they fail,** for the console now and the "why can't I pick this" tooltip later.
- **Effects never throw.** The runner catches, logs, and carries on with the next effect.
- **`add_modifier` takes `value="10%"` for percent and `value="2"` for flat,** like the console command. Its source id defaults to whatever runs the effect (an event id later, `loa:console` from the console), or `sourceId` sets it.
- **Player-facing text in XML must carry a `{=id}`.** `add_modifier`'s `source` without one is a load error, except from the console.
- **Starter types are only those with a system to back them:** conditions `is_adventurer`, `gold_at_least`, `skill_at_least`, `culture_is`; effects `add_gold`, `add_modifier`. The rest of the design's list (`has_upgrade`, `camp_purpose`, `give_band`, `start_event`, ...) lands with its system. `relation_at_least` waits for dialogue, which sets the `giver` scope.
- **The XSD lists the attributes and known type names in `schemas/shared/Scripting.xsd`,** included by each content schema. C# validation at load is the real check; the XSD is for editors and the XML check. A pack's own C# types are not in LOA's schema (open question for the modding docs).

## Game code checked (refs/1.5.7)
- `Hero.cs`: `MainHero`, `Gold`, `Clan`, `Culture`, `GetSkillValue(SkillObject)`, `Find(string)` (through `CampaignObjectManager.Find<Hero>`).
- `Actions/GiveGoldAction.cs`: `ApplyBetweenCharacters(giver, recipient, amount)`. A null giver creates gold; a null recipient destroys it; the giver's amount is capped at what they have. LOA uses this rather than `ChangeHeroGold` so the game's gold notification and `OnHeroOrPartyTradedGold` event fire.
- `Extensions/Skills.cs`: `Skills.All` for looking up a skill by `StringId`.
- `CommandLineFunctionality` for the console commands, as in F02.

## Files
- Add: `src/LOA.Core/Services/Scripting/` (ICondition, IEffect, attributes, ScriptArgs, ScriptContext, IGameWorld, ScriptTypeRegistry, ScriptParser, EffectRunner, ScriptCommand, Builtins/), `Adapters/CampaignWorld.cs`, `Integration/Console/LoaScriptCommands.cs`, `schemas/shared/Scripting.xsd`, `tests/LOA.Tests/Scripting*Tests.cs`
- Change: `Services/LoaServices.cs` (script types and world), `SubModule.cs`, `Services/Content/ContentValidator.cs` (schema includes)
- Don't touch: saved state (this slice saves nothing new), the modifier and recruitment systems

## Acceptance criteria
- [x] The six starter types parse from XML, and evaluate or apply against a fake world in unit tests
- [x] `All`, `Any` and `Not` combine conditions, nested any depth
- [x] Unknown types, missing or bad attributes, unknown attributes and text without a `{=id}` are reported with file and line
- [x] A condition type in another assembly registers by attribute (unit test with a type in the test assembly)
- [x] An effect that throws is logged and the next effect still runs
- [x] `loa.condition`, `loa.effect` and `loa.script_types` reach every type from the console

## Out of scope
The content-pack loader and registries (F06), events or any content that uses conditions, tooltips for effects, saved scopes.

## In-game check
Its in-game check doc was removed at the 1.0.0 release.