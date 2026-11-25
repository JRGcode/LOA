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
| Contracts | A contract board with jobs that spawn their own parties and pay gold, Prestige and the giver's favour (reward picks later) |
| Rewards | Artifacts with slots and rarity, five Paths with perk trees, and spendable Prestige |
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

The core loop has begun. Bands (C01) passed their in-game check. The C02 town market gave way to recruiting from the camp (C03), which is built and waiting for its in-game check. Provisions (C04) are built and waiting for their in-game check: they replace food and troop wages for adventurers. Camp upgrades and the company purpose (C05) passed their in-game check, which closes the core loop; balancing comes later. The Contracts phase has begun with the PartySpawner (C06), which puts quest parties on the map and cleans them up; it passed its in-game check, including the fixes for troop upgrades, spawn points and the party size limit. Contracts (C07) are built and waiting for their in-game check: town notables post jobs on a contract board, starting with Clear the road, which pay gold, Prestige and relation. Each later phase is in the design's roadmap.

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
