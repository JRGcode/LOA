# C23: Trait bonuses and trait options

Comes before roadmap phase 9 (Landing), at the user's request. Design: [Quests and story → Events → Traits and success chance](https://claude.ai/artifact/3ovgWHk3h7XPifHwYzPm6k), and the Troops and rewards tab, which says Bannerlord's traits (Valor, Mercy, Honor, Generosity and Calculating) gain LOA modifiers.

Before this task, traits only did three things: they moved a check's odds, gave trait XP when chosen, and weighted secrets. Options could name a trait, but nothing in the window said so. C23 adds three things:

- traits give bonuses;
- some options are open only to a character with a trait;
- the event window shows what each option says about your character.

## Game code checked (refs/1.5.7)

- `Hero.GetTraitLevel(TraitObject)` and `Hero.SetTraitLevel(TraitObject, int)`. The setter is clamped to the trait's range.
- `DefaultTraits.Mercy`, `Valor`, `Honor`, `Generosity` and `Calculating`, and `TraitObject.MinValue` and `StringId`.
- `GameTexts.TryGetText("str_trait_name_" + StringId.ToLower(), out text, variation)`, where the variation is the level plus `|MinValue|`. This is how `CampaignUIHelper.GetTraitNameText` and `DefaultLogsCampaignBehavior` name a level.
- `CampaignEvents.PlayerTraitChangedEvent` (`IMbEvent<TraitObject, int>`), `DailyTickEvent` and `OnSessionLaunchedEvent`.

## Rules as built

**Trait bonuses:**

- A `<Traits>` file gives each level of a trait (-2, -1, 1 or 2) a list of modifiers.
- Each level lists its whole effect, as a camp upgrade's tier does, so level 2 replaces level 1 rather than adding to it. Level 0 gives nothing.
- Bonuses go through the modifier service. The source id is `loa_trait:<id>`, and the source name is the game's own name for the level, so the tooltip line reads, for example, "Fearless +6". If the game has no name for a level, the line falls back to the trait and the level, such as "valor +2".
- Nothing is saved. `TraitsBehavior` works the bonuses out again:
  - when a session starts, after `ModifierBehavior` has restored the saved modifiers;
  - when a trait level changes;
  - once a day, which also picks up `loa.reload` and the MCM switch.
- The **Trait bonuses** switch in Mod Options (Artifacts group) turns the bonuses off. They are taken out by the next daily tick, or at once with `loa.traits`. The player's traits are kept.

The shipped values (`traits/traits.xml`). Each level that helps in one way costs something in another, and the good side is the side the trait stands for.

| Trait | +1 | +2 | -1 | -2 |
| --- | --- | --- | --- | --- |
| Valor | morale +3 | morale +6, troop battle XP +10%, troop deaths +5% | troop deaths -5%, morale -2 | troop deaths -10%, morale -5 |
| Mercy | healing +10% | healing +20%, ransoms -10% | ransoms +10% | ransoms +20%, morale -3 |
| Honor | contract prestige +10% | contract prestige +20%, battle loot -10% | battle loot +10%, contract prestige -5% | battle loot +20%, contract prestige -10%, secret reveal +2 |
| Generosity | morale +2 | morale +4, provisions price +5% | provisions price -5%, band refill cost -5% | provisions price -10%, band refill cost -10%, morale -3 |
| Calculating | hero skill XP +5% | hero skill XP +10%, secret reveal +2 | party speed +3% | party speed +5%, troop deaths +5% |

**Trait options:**

- An option is a trait option when its `<ShowIf>` tests the player's trait with `trait_at_least` or `trait_at_most`, either at the top or inside an `<All>`.
  - A trait test under `<Any>` or `<Not>`, or one on another hero (`scope="..."`), doesn't count, because the option may show without it.
- **How it looks.** A trait option is drawn in gold and starts with the trait level's name, for example "[Fearless] Take a shovel...". The name is the player's own level when it is past the gate. A Fearless player sees "Fearless" on a Valor 1 option.
- **Its tooltip** says "Open to you because you are Fearless."
- **Trait lines.** Every option tagged with `trait=` now shows one line per tag in its tooltip:
  - "Shows Valor" or "Goes against Mercy";
  - "Shows Valor (+20 trait XP)" when the option gives trait XP.
- **Loader warning.** The loader warns when every option of an event is a trait option, so no character is left with no option. The older warning, for an event whose every option has a ShowIf or ValidIf, still covers other conditions.
- **Shipped options.** Eight events gain a trait option. Each is an extra, so every event keeps the options it had:

  | Event | Option | Open to | Effect |
  | --- | --- | --- | --- |
  | `loa:washed_out_ford` | Send riders downstream | Calculating 1+ | Party speed +3% for 2 days, no check |
  | `loa:snowbound_pass` | Break the trail yourself | Valor 2 | Morale +8 for 7 days, no check |
  | `loa:roadside_ambush` | Leave a cart of wine as bait | Honor -1 or lower | 200 denars, 1 provisions, no fight |
  | `loa:officers_quarrel` | Remind them of their oath | Honor 1+ | Relation +5 with the rival, morale +3 for 5 days, no check |
  | `loa:deserters_caught` | Pay off their debts | Generosity 1+ | 100 denars for morale +8 for 7 days |
  | `loa:camp_fever` | Boil the water, move the camp | Calculating 1+ | 1 provisions, no check |
  | `loa:camp_wrestling` | Bet your purse on yourself | Calculating -1 or lower | Athletics 65 for ±200 denars, morale +10 on a win |
  | `loa:battlefield_spoils` | Tend the enemy wounded | Mercy 1+ | 2 provisions for prestige +15 |

## Differences from the design

- **Traits don't lock options; they add them.** The design says traits never hide or lock an option, so every character still has a way through. LOA keeps that promise by making trait options extras on top of an event's normal options, never replacing them, and by warning when an event has only trait options. A comment on the design doc explains this.

## Files

- **Added:**
  - `src/LOA.Core/Services/Content/TraitDefinitions.cs`
  - `src/LOA.Core/Systems/Traits/TraitBonusService.cs` and `TraitsBehavior.cs`
  - `src/LOA.Core/Integration/Console/LoaTraitCommands.cs`
  - `schemas/Traits.xsd`
  - `src/LOA.Content/ModuleData/LOA/traits/traits.xml`
  - `tests/LOA.Tests/TraitTests.cs`
- **Changed:**
  - content wiring: `ContentSet` (the `TraitBonuses` registry) and `ContentLoader`;
  - `LoaServices.TraitBonusesOrNull`;
  - `CampaignHeroes`: the player's trait level, setting it, and the level's name;
  - the event window: `EventService` (`TraitGate`, `EventOptionView.TraitGate` and `TraitLines`), `EventScripts` (public `Trait`, `Value` and `Scope` on the trait conditions), `EventDefinitions` (the warning), `ScriptLineText` (`@traitlevel:`), `EventScreenVM` (the marker, `IsTraitOption` and the tooltip lines) and `LoaEventScreen.xml` (the gold option text);
  - settings: `ILoaSettings`, `LoaMcmSettings` and `McmSettingsSource` (`TraitBonusesEnabled`);
  - `SubModule`, which registers `TraitsBehavior` last;
  - `events/events.xml`;
  - `ShippedContentTests`.
- **No new save ids.** Nothing new is saved.

## Console commands

| Command | What it does |
| --- | --- |
| `loa.traits` | Re-applies the trait bonuses, then lists the player's five trait levels with the game's names, and each bonus in effect with its modifiers |
| `loa.set_trait <trait> <level>` | Sets the player's level in a trait (-2 to 2) and re-applies the bonuses |

## Tests

- **`TraitTests`, 19 tests:**
  - loading, and its errors for an unknown trait, level 0, a duplicate level and an unknown attribute, plus remove mode;
  - bonuses by level, levels past 2, apply and re-apply, clear, and the name fallback;
  - trait options: shown only with the trait, gates at the top and in `<All>`, but not under `<Any>` or `<Not>` or on another hero, and the marker's level;
  - the trait lines with and without XP;
  - the loader warning.
- **`ShippedContentTests.LoaShipsABonusForEveryTraitLevel`:** all four levels of every trait, every event keeps an option open to everyone, and at least eight events have a trait option.

The in-game check is [C23-in-game-check.md](C23-in-game-check.md).
