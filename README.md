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
| Intrigue | Schemes, secrets and hooks, played out through dialogue scenes |
| Start screen | A Life of Adventure card on the SandBox start screen: a featured character, a random one or your own, starting at a town you pick |
| Adventurer menu | A new map-bar button that opens the camp and everything else the adventurer does |
| Landing | Found a realm, or lose your last fief and become an adventurer again |
| NPC adventurers | Rival companies that take contracts, roam the map and can be hired |

## Status

The **Foundation** phase is built and passed its in-game checks:

- adventurer state and saving
- the recruitment lockdown
- the modifier service
- conditions and effects
- the content-pack loader

The **core loop** and the **Contracts** phase are well under way. Each task has its notes and an in-game check script in [docs/tasks](docs/tasks).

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

**The camp screen (U01)** is a full window opened with X on the map, laid out after Crusader Kings 3's holding screen. It has five tabs:

- **Camp:** the camp's buildings on a scene. Clicking a building shows one level at a time, its attachments, and a picker that slides out to build new ones.
- **Bands:** grow, shrink and refill bands. Every bonus that applies is listed with its source.
- **Purpose:** choose the company's purpose. Each purpose shows its bonuses and the contracts it favours.
- **Officers:** appoint companions to camp posts by aptitude.
- **Artifacts:** equip, store and repair the artifacts you own, in five carried slots and four camp slots.

**The contract map icons** now use LOA's own art: a badge with a symbol for each kind of work and one star per tier. Hovering over an icon shows the offer, and clicking it moves the camera to the town.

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

Contributors and coding agents: see [AGENTS.md](AGENTS.md) for the rules, repo layout and workflow.
