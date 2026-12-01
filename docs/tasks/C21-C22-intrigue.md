# C21, C22: Intrigue — secrets, favours and calling them in through conversation

Roadmap phase 7. Design: [Quests and story → Intrigue and dialogue](https://claude.ai/artifact/3ovgWHk3h7XPifHwYzPm6k).

**Rescoped during the task.** The design describes CK3-style schemes (Assassinate and others), agents, scheme power and intrigue scenes. The user decided not to copy CK3 this far: Bannerlord has no schemes or murder plots. Intrigue is now leverage that fits Bannerlord's own systems:

- secrets and favours;
- favours earned from Bannerlord's own quests and from secrets;
- favours spent through the game's own levers: crime, gold, relation and a notable's backing.

The phase is done when a favour is called in during a live conversation. The differences from the design are recorded as comments on the design doc (see "Differences from the design" below).

## Game code checked (refs/1.5.7)

- `CampaignGameStarter.AddPlayerLine` / `AddDialogLine` (ids, input and output tokens, condition, consequence, priority, clickable condition), `ConversationSentence.OnConditionDelegate`, `OnClickableConditionDelegate(out TextObject)`, `OnConsequenceDelegate`.
- Tokens `hero_main_options`, `lord_pretalk` (back to `hero_main_options`, `LordConversationsCampaignBehavior`), `close_window`.
- `Hero.OneToOneConversationHero`, `Hero.AllAliveHeroes`, `Hero.HasMet`, `IsAlive`, `IsLord`, `IsNotable`, `IsChild`, `Clan`, `MapFaction` (a clan's kingdom or clan; for a notable, its home settlement's faction).
- `IFaction.MainHeroCrimeRating`, and `ChangeCrimeRatingAction.Apply(IFaction, delta, showNotification)`, which goes through `CrimeModel.GetEffectiveCrimeChange`.
- `Clan.Renown` (public setter). `GainRenownAction.Apply` ignores values at or under 0, so a renown loss lowers `Clan.Renown` directly, never below 0. As in vanilla, the tier never drops.
- `CampaignEvents.OnQuestCompletedEvent` (`QuestBase`, `QuestCompleteDetails`), `QuestBase.QuestGiver`, `CampaignEvents.HeroKilledEvent`, `DailyTickEvent`, `OnSessionLaunchedEvent`.
- `MBTextManager.SetTextVariable(name, string)`, as `ChainsBehavior` uses it for line text.

## Rules as built

**Favours:**

- **Earning one.**
  - Finishing any quest with success makes its giver owe the player a weak favour, if the giver is a living lord or notable who owes none yet. This covers vanilla's quests and issues and LOA's own contracts, which are quests too.
  - Holding a known secret over its keeper gives a favour of the secret's strength.
  - The `add_favour` effect also gives one.
- **Weak favours** are spent when used.
- **Strong favours (leverage)** are never spent, but rest 84 days (one game year) after each use. A strong favour replaces a weak one. A weak one never weakens a strong one.
- **Calling one in.** Talk to the hero. While they owe a usable favour, "About that favour you owe me..." shows among your lines. Favour options show as "[Favour]", always succeed, and call the favour in when chosen. Every node has a way out that keeps the favour. The shipped dialogues:

  | Dialogue | Who | Options |
  | --- | --- | --- |
  | `loa:favour_lord` | Lords | Clear my name (crime -100 with their realm; only shown with crime of 1 or more), 2000 denars from their purse (only if they have it), relation +15, or keep it |
  | `loa:favour_notable` | Notables | Clear my name (crime -30), speak for me (relation +20), 1000 denars, or keep it |

**Secrets:**

- **Seeding.** A hero is seeded the first time LOA looks at them. About half of heroes have a secret (`IntrigueService.SecretChance`, 50), picked by weight, and each trait level moves the weight by the secret's `perLevel`. LOA ships five:
  - gambling debts (weak);
  - a secret lover (strong);
  - a buried crime (strong);
  - disloyal letters (strong);
  - fenced goods (weak).
- **The spymaster** (a new camp officer, Roguery, opened by the command tent's second tier) adds `secret_reveal`: 1 to 10 flat, scaling with skill. That number is the percent chance each day to learn the secret of a random lord or notable you have met. The `reveal_secret` effect also reveals one.
- **Expose:** the secret's `<OnExpose>` runs with the hero in scope `target`. The shipped ones cost the hero 20 to 60 renown and 10 to 30 relation with you. The secret is then used up.
- **Hold it over them:** they owe you a favour of the secret's strength. The secret is used up.
- **Leaving the game.** When a hero dies, their secret and favour are dropped.

**Camp screen.** An eighth tab, Intrigue, lists:

- the secrets you know, each with Expose and Hold buttons, and tooltips that show the effects;
- the favours owed, each with whether it is ready or how many days it still rests.

The tab hides when Intrigue is switched off.

## Content and code

- **Content:** `secrets/secrets.xml` (root `<Secrets>`, schema `Secrets.xsd`) and `dialogues/dialogues.xml` (root `<Dialogues>`, schema `Dialogues.xsd`). Dialogue options reuse the event option format plus `next`, `failNext` and `favour="<scope>"`. A favour option can't have a check. `entry` is `lord`, `notable`, `any` or `none`; `none` is started only by `loa.play_dialogue`.
- **New conditions:** `has_favour` (`strength="strong"` for leverage only), `knows_secret` (optional `secret`), `crime_at_least`.
- **New effects:** `add_crime`, `add_renown`, `add_favour`, `use_favour`, `reveal_secret`, `expose_secret`, `secret_to_favour`. Each has an XSD entry in `shared/Scripting.xsd` and a unit test in `IntrigueTests`.
- **Core (plain C#, unit tested):**
  - `IntrigueState`, `IntrigueService`, `DialogueSession`;
  - `IIntrigueWorld`, with the adapter `Adapters/CampaignIntrigue.cs`;
  - `IIntrigue`, which is what scripts see.
- **Game side:**
  - `IntrigueBehavior`: the daily tick, the save, quest-completion favours, dropping heroes who die, and dialogues queued from the console in the event window.
  - `IntrigueDialogues`: the conversation compiler, which builds the lines when a session launches.
  - `LoaIntrigueCommands`: the console commands.
  - `UI/Camp/CampScreenVM.Intrigue.cs` and the Intrigue panel in `LoaCampScreen.xml`.
- **Settings:** the MCM switch `IntrigueEnabled` (Events and stories → Intrigue).
- **Stat:** `secret_reveal`. Scheme power, scheme discovery and the spymaster's scheme agents are gone.
- **Save:** one new key, `loa_intrigue` (see `State/SaveIds.md`). No save class ids.
- **Art:** `ui/tab_intrigue.png` and `officer/spymaster.png`, both placeholders drawn by `tools/art/draw_placeholders.py` (rows 112 and 113 in `docs/art-needed.md`).

## Differences from the design

- No schemes, agents, scheme power, Assassinate or intrigue scenes. The design's "Done when a full Assassinate scheme plays out with a scene" became "a favour is called in during a live conversation".
- Hooks are called favours.
- Strong favours rest 84 days between uses instead of never expiring.
- A favour option is its own "[Favour]" option that always succeeds, not a way to force an option that would otherwise fail.
- The spymaster only reveals secrets. There is no Intrigue path, because Paths were removed.
- Exposing a secret hurts the hero but gives the player nothing directly.
- Dialogue entry lines are built once, when the session launches. A dialogue added by `loa.reload` needs a reload of the save to appear in conversation.
- No `play_dialogue` effect yet. Only the console plays an `entry="none"` dialogue.
- Deferred to later: using favours for votes, defections, persuasion and ransom.

## Console commands

| Command | What it does |
| --- | --- |
| `loa.intrigue` | Lists the known secrets and the favours owed, with how long leverage still rests |
| `loa.give_favour <hero> [strong]` | The hero owes the player a favour |
| `loa.quest_favour <hero>` | As if a quest for the hero was done: a lord or notable owes a weak favour |
| `loa.reveal_secret <hero>` | Reveals the hero's secret, seeding it if needed |
| `loa.play_dialogue <dialogue> <hero>` | Plays a dialogue in the event window once the map is free |

## Tests

- `IntrigueTests` (47 tests) covers:
  - the save lines and damaged lines;
  - quest favours;
  - weak and strong favours, and the rest days;
  - seeding by weight and traits;
  - reveal, the spymaster's daily roll, expose and hold;
  - the secret and dialogue parsers, including a favour option with a check;
  - every new condition and effect;
  - favour options in a dialogue: hidden, shown, spent and resting.
- `ShippedContentTests` loads and validates the shipped secrets and dialogues.
- `CampScreenPrefabTests` checks the Intrigue panel's bindings.
- `CampTests` counts the spymaster among the nine officers.
