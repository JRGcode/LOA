# Life of Adventure (LOA)

A Mount & Blade II: Bannerlord mod that turns your landless clan into a CK3-style adventurer. You progress through decisions, contracts and the rewards they pay out, not by grinding villages for recruits.

Single-player campaign only. Targets Bannerlord 1.5.7.

## The design

- **Every gain is a choice.** Units, artifacts, perks and camp upgrades come from decisions and reward picks, never from passive accumulation.
- **Scarce, valuable soldiers.** Vanilla recruitment is switched off. Troops are bought in small bands or won as rewards, so each loss matters.
- **One visible bonus stack.** Every bonus (camp, officers, artifacts, perks, traits, temporary effects) feeds one modifier system and shows by name in the game's tooltips.
- **Stories, not checklists.** Contracts, intrigue and events branch through choices with skill checks, risks and consequences.
- **Open and compatible.** All content is XML in content packs, so other modders can add events, contracts and story chains, and LOA runs alongside overhauls.

When it's finished, the main systems will be:

| System | What it adds |
| --- | --- |
| Camp | A mobile home with buildings, a purpose (mercenary, explorer, freebooter...), officers, follower mood and provisions |
| Bands and camp recruitment | Small troop bands of your own culture, recruited and refilled from the camp, in place of vanilla recruitment. Other bands are won through events |
| Contracts | A contract board with jobs that spawn their own parties and pay gold, Prestige, the giver's favour and a reward pick |
| Rewards | Artifacts with slots and rarity, and spendable Prestige. Paths with perk trees were built in C13 and then removed after testing; they can be restored from commit ec3918b |
| Decisions, events and chains | A decisions panel, pop-up events, and multi-step story chains |
| Intrigue | Secrets and favours: leverage over lords and notables, called in through Bannerlord's own conversations for crime cleared, gold, relation or a notable's backing |
| Start screen | A Life of Adventure button on the main menu: make your own adventurer on a one-screen character creator, or play a narrative campaign, starting at a town you pick |
| Adventurer menu | A new map-bar button that opens the camp and everything else the adventurer does |
| Landing | Found a realm from a fief you hold, or give it up, or lose your last fief, and take to the road again |
| NPC adventurers | Rival companies that take contracts, roam the map and can be hired |

## Status

The **Foundation** phase is built and passed its in-game checks:

- adventurer state and saving
- the recruitment lockdown
- the modifier service
- conditions and effects
- the content-pack loader

The **core loop**, **Contracts**, **Decisions, events and chains**, **Start screen** and **Intrigue** phases are built. Each task has its notes and an in-game check script in [docs/tasks](docs/tasks).

| Task | What it adds | State |
| --- | --- | --- |
| C01 | Bands: small troop units of your own culture | Passed its in-game check |
| C02, C03 | Recruiting bands from the camp, in place of the town mercenary market | Built, in-game check open |
| C04 | Provisions, which replace food and troop wages for adventurers | Built, in-game check open |
| C05 | Camp upgrades and the company purpose | Passed its in-game check |
| C06 | The PartySpawner, which puts quest parties on the map and cleans them up | Passed its in-game check |
| C07 | The contract board: town notables and lords post jobs that pay gold, Prestige and relation | Built, in-game check open |
| C08, C09 | Rarer, need-driven contracts with world effects, and contract icons above towns on the map | Built, in-game check open |
| C10, C11 | Escort, bounty and missive contracts, and reward picks on success | Built, in-game check open |
| U01 | The camp screen | Built, in-game check under way |
| C12, C13, C14 | Artifacts, the six paths with their perk trees, and the Artifacts and Paths tabs on the camp screen | Built and checked. Paths removed after testing |
| Testing fixes | Smaller bands, artifact fame only while equipped, contracts near the player, Paths removed, artifact art by rarity, Prestige on the camp screen, themed company names | Built, in-game check open |
| C15 | Events, in a window after Crusader Kings 3's with the characters as 3D figures, and the camp art loaded with the save | Built, in-game check open |
| C16, C17, C18 | Decisions and chains on the camp screen's Decisions and Stories tabs, 23 events, four decisions and the chain "The Oathbreaker's Debt" | Built, in-game check open |
| C19, C20 | The start screen on the main menu (a featured, a random and a custom start, and a choice of town), and Varek the Exile with his intro and chain | Built, in-game check open |
| C21, C22 | Intrigue: secrets the spymaster turns up, favours earned from vanilla quests or held over a secret, called in through Bannerlord's own conversations, and the camp screen's Intrigue tab | Built, in-game check open |
| C23 | Trait bonuses: each level of Valor, Mercy, Honor, Generosity and Calculating gives modifiers under the game's name for it, and eight events gain a gold option open only to a character with a trait | Built, in-game check open |
| C24 | Landing: found a realm from a fief you hold, abandon it to take to the road again, a vassal granted land is landed, and losing the last fief offers the road. A landed clan recruits from towns and villages again | Built, in-game check open |
| C25 | NPC adventurers: rival companies spawn across the map, ride for the same contract boards, take offers the player saw (with a message and an event), buy bands with their pay, and can be met and hired to ride with the player until their next contract ends | Built, in-game check open |
| UI pass | Tighter event and start windows with icons and colours, Make Your Own first and a Narrative section, no Random Adventurer, Begin without the starting options, no troop XP bonuses, and Character Creator: a one-screen creator where the 10 points are spent | Built, in-game check open |

**The camp screen (U01)** is a full window opened with X on the map, laid out after Crusader Kings 3's holding screen. It has eight tabs:

- **Camp:** the camp's buildings on a scene. Clicking a building shows one level at a time, its attachments, and a picker that slides out to build new ones.
- **Bands:** grow, shrink and refill bands. Every bonus that applies is listed with its source.
- **Purpose:** choose the company's purpose. Each purpose shows its bonuses and the contracts it favours.
- **Officers:** appoint companions to camp posts by aptitude.
- **Artifacts:** equip, store and repair the artifacts you own, in five carried slots and four camp slots.
- **Decisions:** actions the company can take, with their cost, requirements and cooldown.
- **Stories:** the journal of running chains, with each stage's objectives and the days left.
- **Intrigue:** the secrets you know, each with Expose and Hold it over them, and the favours lords and notables owe you. Favours are called in by talking to whoever owes them.

**The contract map icons** now use LOA's own art: a badge with a symbol for each kind of work and one star per tier. Hovering over an icon shows the offer, and clicking it moves the camera to the town.

**Character Creator** is a separate module in `src/CharacterCreator`, with no LOA code in it, so it can ship as its own mod (the name is a placeholder). It replaces vanilla's character creation with one screen: the hero's choices and LOA's points on the left, the hero in the centre and read-only stats on the right. LOA lists it as an optional dependency. Without it, LOA uses vanilla's creation and then asks for the points in popups. Its [README](src/CharacterCreator/README.md) covers the API for other mods.

The art is LOA's own PNG files under `LoaArt/`. [docs/art-needed.md](docs/art-needed.md) lists which pieces are finished and which are still placeholders. Balancing comes later. Each later phase is in the design's roadmap.

## Building

Needs the .NET SDK. The build doesn't need the game installed.

```powershell
dotnet build -c Release
```

```powershell
dotnet test tests/LOA.Tests
```

To deploy to the game, copy `Directory.Build.user.props.example` to `Directory.Build.user.props`, set `GameFolder`, then run:

```powershell
dotnet build -c Release -p:DeployToGame=true
```

This writes two modules, `Modules/LOA` and `Modules/CharacterCreator`. Tick both in the launcher.

Contributors and coding agents: see [AGENTS.md](AGENTS.md) for the rules, repo layout and workflow.
