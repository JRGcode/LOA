# Life of Adventure

![Varek's company at the gates of Tyal](src/LOA.Core/_Module/LoaArt/event/varek_tyal_gates.png)

**Life of Adventure (LOA)** is a Mount & Blade II: Bannerlord mod for single-player campaigns. You don't build a kingdom from the start. You lead a landless company of adventurers: you take contracts, make hard choices, win artifacts and build a name. Then, if you choose, you found a realm of your own.

Your company grows through decisions and rewards, not by grinding villages for recruits. Every soldier, artifact and camp upgrade is something you chose or earned.

**Version 1.6.0** · Bannerlord 1.5.7 and 1.4.8 · Single player

---

## Highlights

- **Your own company.** A mobile camp with buildings, officers and a purpose. It travels with you and grows with you.
- **Soldiers who matter.** Vanilla recruitment is off. Troops come in small bands, recruited from the camp or won through events, so every loss hurts. You start with your own culture's lowest two tiers; each Barracks level opens the next, and the top tier also needs clan tier 2. Serving a region's lords, befriending a minor faction, your company's purpose and rare offers on the road open other peoples' troops; a brigand company can recruit the bandit gangs of its leader's homeland.
- **Contracts to take.** Town notables, lords and gang leaders post work on contract boards: escorts, bounties, hideouts, missives, war and transport jobs, smithing, board games and village troubles. Each one spawns its own parties on the map.
- **Choices with consequences.** Pop-up dilemmas, camp decisions and multi-step story chains, with skill checks, trait-based options and risks.
- **Outings worth the risk.** Hunt for trophies, study at a university or dig at an ancient ruin, each a run of dilemmas with a reward that depends on how it went.
- **Artifacts with a history.** Helms, blades, charms, standards and more, each with a rarity and its own story of where it was found. They wear down, can be repaired and improved, and can be commissioned from a smith.
- **One visible bonus stack.** Every bonus, from the camp, officers, artifacts, traits or a passing effect, shows by name in the game's own tooltips.
- **Rivals on the road.** NPC adventurer companies roam Calradia. You can meet them and hire them.
- **From the road to a throne, and back.** Found a realm from a fief you hold, or give it all up and take to the road again.
- **Ready to translate.** All text uses Bannerlord's standard language files, so a translation is a language folder dropped into `ModuleData/Languages`, with no code. See the [modding guide](docs/modding-guide.md#85-translating-loa).
- **Built to be modded.** All content is XML in content packs, so other modders can add events, contracts, bands, artifacts and story chains without writing code, with [LOAEditor](#loaeditor) to help.

---

## Starting out

LOA adds a **Life of Adventure** button to the main menu. Only campaigns begun from it start as an adventurer company; vanilla's Sandbox and Story Mode start as usual.

<img src="src/LOA.Core/_Module/LoaArt/start/varek.png" alt="Varek the Exile" width="190" align="right" />

- **Make your own.** Create your adventurer on a single screen, spend your points, then pick the town where your story begins.
- **Varek the Exile.** A narrative start. Varek is a Sturgian exile who rides with his sworn huntress Ingrith. He is out to reclaim Tyal through a 14-stage story with a side chain, six of his own events, a band of his own, a rival company, a decision and an audience with a lord.

<br clear="right" />

---

## The camp

Press **X** on the map, or use the **Camp** button on the map bar, to open the camp screen. It is laid out like a grand-strategy holding screen and has eight tabs:

| Tab | What you do there |
| --- | --- |
| **Camp** | Raise buildings on the camp scene: the command tent, quartermaster's wagons, barracks, surgeon's tent, scouts' lodge and war chest. Each is built up level by level, with more than 30 attachments between them that give bonuses to troop classes |
| **Bands** | Recruit, grow, shrink and refill your bands, with every bonus that applies listed by its source |
| **Purpose** | Choose what your company is: mercenary, explorer, freebooter, scholar, legitimist or brigand. Each has its own bonuses, favoured contracts and company name |
| **Officers** | Appoint companions to 17 posts by aptitude, from camp roles to combat officers who raise hero skills, troop health, weapon damage and horse speed in battle. Officers also gain XP each day in their post's skills |
| **Artifacts** | Equip, store, repair, improve and sell artifacts, in carried slots and camp slots |
| **Decisions** | Actions the company can take, each with a cost, requirements and cooldown, including hidden one-time Legacy decisions |
| **Stories** | The journal of running story chains, with objectives, days left and where to find the people you need |
| **Intrigue** | The secrets you know and the favours owed to you |

**Provisions** replace food and troop wages for an adventurer company, so keeping the company fed and paid is one clear resource. Seasoned troops eat more than recruits, and each town only has so many provisions to spare before it needs a week to restock, so a large veteran company has to plan its route between markets. Some dilemmas let you pay in provisions instead of coin.

![The camp screen, with the quartermaster's wagons open at level 2 and its attachment slots](docs/screenshots/campbuildingswithattachmentslevels.png)

![The Bands tab: four bands with their bonuses and refill costs, and the bands on offer to recruit](docs/screenshots/bands.png)

![The Officers tab: a sword master appointed, with the bonus their aptitude gives](docs/screenshots/officers.png)

---

## Contracts

Contracts are posted on town boards and shown as icons over towns on the campaign map. Each icon has a badge for the kind of work and a star for each tier. Hovering over an icon shows the offer.

- **Kinds of work:** escort a caravan or a person, hunt a bounty, clear a hideout, deliver a missive, run supplies, defend villages, stop a raid, fight in a lord's war, smith a weapon to order, win a board game, take a town alley, break a prisoner out, turn a trading profit for a backer, fill a merchant's order, survey a region's prices, steward a village, stock a castle, shadow an army, meet a contact in disguise, work a job inside a town house, and criminal jobs from gang leaders and notables of bad character. Each giver posts one offer at a time, and a town's lords and ladies post alongside its notables.
- **Pay:** gold, Prestige, the giver's favour and a reward pick, all shown up front. An exceptional success pays half again.
- **Gear:** contracts against bandits and pirates let you pick one of three pieces of equipment, of a higher tier the harder the job.
- **Scale:** spend Prestige to take on harder contracts. A clan leader at war may post a score contract on their town's board.
- **Small companies:** some quiet jobs are only offered to a small company, of 25 to 40 men at most, and a hideout cleared by the night approach pays half again.
- **Renown:** a successful contract of three stars or more adds renown to your clan.
- **Mercenary offers:** after 50 finished contracts or 2,500 Prestige, the realms start to take notice.

![A town's contract board, with the rewards for success and exceptional success](docs/screenshots/contractboard.png)

---

## Events, decisions and stories

More than 200 events, more than 50 decisions and nine story chains ship with LOA.

- **Dilemmas** open in a window with art, the characters as posed 3D figures, and your own character in front of the scene. Every option shows its effects in a tooltip before you choose.
- **Traits matter.** Valor, Mercy, Honor, Generosity and Calculating each give bonuses at every level, and some options are only open to a character with the right trait.
- **Road encounters, camp life, the sea, skills and culture** each have their own dilemmas.
- **Story chains** run over weeks of play: such as *The Oathbreaker's Debt*, *A Captain's Perfume* and Varek's two chains.
- **Culture restoration.** Fourteen decisions (two of them for the Nords of War Sails) let you take up a wiped-out realm's cause and crown a native clan.
- **Courtship.** Win the heart of a companion, or of a noble you have earned the trust of, by dowry or elopement.
- **Succession.** Name an heir, a family member or a sworn companion. They join the company and inherit the camp as it stands.

A dilemma shows the odds and what is at stake before you choose, then what you got.

![A dilemma with the chance of success and its effects in a tooltip](docs/screenshots/dilemmaskillcheck.png)

![The same dilemma after a successful skill check](docs/screenshots/dilemmaskillchecksuccess.png)

![The Traits tab: a trait at its highest rank and the bonuses it gives](docs/screenshots/traits.png)

---

## Activities

Activities are outings of several days, planned from the camp's Decisions tab. You pick where to hold one on the map, ride there and choose how much to risk. A run of dilemmas along the way raises or lowers your chance, and the ending pays out by how well it went.

- **The Hunt.** Ride out after quarry near a village. Bigger game is harder to bring down, but its trophy brings more fame.
- **The University.** Spend a term at a kingdom's capital. Harder courses teach more, and the best students leave with a book worth keeping.
- **The Ruin Expedition.** Dig at a ruin chosen by the land's culture and terrain. Deeper sites hold richer finds, from torcs and legion eagles to the rare illustrious piece, but are more likely to cave in on your men.

---

## War Sails

With the War Sails expansion, LOA also adds sea dilemmas about weather and fishing, a story that can win you a ship, figurehead artifacts and pirate bounties.

---

## Intrigue

Your spymaster turns up **secrets** about lords and notables. You can expose a secret, or hold it over them.

You earn **favours**, minor or major, by finishing vanilla quests or by holding a secret over someone. You call them in through Bannerlord's own conversations, for crimes cleared, gold, relation or a notable's backing.

![Calling in a favour from a gang leader, with its effect in a tooltip](docs/screenshots/favour.png)

---

## Artifacts

There are nine artifact types: helm, armour, blade, circlet, charm, standard, war table, reliquary and trophy rack, plus figureheads with War Sails. Each comes in common, masterwork and famed rarities, and each type has its own art for every rarity. Illustrious artifacts are one of a kind, among them 24 that wink at medieval games, films and television.

- Artifacts give bonuses only while equipped, and earn you fame (daily Prestige) while they are.
- They wear with use and in battle, break at zero, and can be repaired.
- Spend Prestige to improve them. Sell them in towns.
- Each artifact records when and where it was found, and can carry a written story.
- **Commission** new pieces from a smith, or forge them through the camp's decisions.

![The Artifacts tab: carried and camp slots, every artifact owned with its condition, and commissions](docs/screenshots/artifacts.png)

---

## NPC adventurers

Rival adventurer companies spawn across the map. They roam with nicknames and goals of their own, buy bands with their pay, and appear in the encyclopedia. You can meet them on the road and hire one to ride with you for a while.

---

## Landing and the road

The adventurer's life builds toward Bannerlord's own late game rather than replacing it. After 50 contracts or 2,500 Prestige, realms start offering mercenary work. Asking a lord to take you as a vassal is turned off. Instead, once your clan reaches tier 3 with 100 finished contracts and more than 5,000 Prestige, a ruler may send you an offer of fealty as a dilemma, which you can accept or turn down. From clan tier 3 your bands also grow larger, and you can pay to set up a companion or family member as captain of their own adventurer company within your clan. Swearing fealty or founding a realm from a fief you hold brings back vanilla's systems: provisions turn back into grain, your troops draw food and wages as usual, and you can recruit from towns and villages again. Your camp isn't lost. Its buildings stay, and its bonuses ease to a quarter over 30 days. If you give up your lands or lose your last fief, you can take to the road again and the camp comes back at full strength, so you only need to restore your bands and re-equip your artifacts and officers.

- **A ruler's offer.** Lords no longer take your oath when you ask. Once your clan is tier 3, with 100 finished contracts and more than 5,000 Prestige, a ruler may send you an offer of fealty, which you can accept or refuse.
- **Clan tier counts.** From clan tier 3, each tier lets every band grow larger.
- **Sponsor a company.** Pay to set up a companion or family member as the captain of their own adventurer company, a party of your clan that takes contracts on its own.
- **Found a realm** from a fief you hold. A landed clan recruits from towns and villages again.
- **Give it all up** from the camp and ride as an adventurer once more. The camp keeps its buildings: its bonuses ease to a quarter over 30 days after you land and return in full when you take to the road again.
- **Lose your last fief**, and the road is waiting.

Swearing fealty ends the adventurer's life: provisions turn back into grain, and the company draws food and wages the usual way.

---

## LOA Character Creator

LOA ships with **LOA Character Creator**, a separate module with no LOA code in it, so it can also be used on its own. It replaces vanilla's creation menus with one screen. Your choices and points are on the left, your hero is in the middle, and the stats are on the right. There are dice for the name, the clan name and the banner. In a custom start, the "+" by Traits opens a list of LOA's leveled traits, at 1 point each.

LOA works without it: it falls back to vanilla's creation and then asks for its points in pop-ups. Other mods can add their own picks through its [API](src/CharacterCreator/README.md).

![Character creation: identity and company on the left, attributes and skills on the right](docs/screenshots/charactercreator1.png)

![Character creation: starting bands, artifacts and traits](docs/screenshots/charactercreator2.png)

---

## Installing

Needs Bannerlord **1.5.7** or **1.4.8** (download the build for your version) and these mods:

- Harmony
- ButterLib
- UIExtenderEx
- Mod Configuration Menu (MCM)

Put the `LOA` and `LOA_CharacterCreator` folders in `Modules`, then tick both in the launcher. Load them after the mods above. The creator's folder was called `CharacterCreator` before; delete that old folder if you have it.

Every system can be switched on or off in **Mod Options**. Switching a system off leaves the game playable.

---

## Modding

Everything LOA adds is XML content: events, decisions, chains, contracts, bands, artifacts, starts, secrets, companions and NPC adventurers. A content pack uses the same format as LOA's own content, checked against the schemas in [`schemas/`](schemas).

Start with the [modding guide](docs/modding-guide.md). It covers the content files, the conditions and effects they can use, and worked examples. Varek's story was written as a showcase for modders, using nearly every chain feature.

---

## LOAEditor

[LOAEditor](https://github.com/JRGcode/LOAEditor) is a companion tool for making LOA content without hand-writing XML. It runs on your own computer, in your browser.

- Browse everything LOA ships, and copy any entry into your own pack as a starting point.
- Edit with forms that only offer fields and values LOA accepts, and build story chains on a map of their stages.
- Check your pack for broken references and other problems, then package it as a mod that loads after LOA.

Downloads for Windows and Mac are on its [Releases](https://github.com/JRGcode/LOAEditor/releases) page.

---

## Building from source

Needs the .NET SDK. The game doesn't need to be installed to build.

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

This writes the `LOA` and `LOA_CharacterCreator` modules into the game's `Modules` folder.

Contributors and coding agents: see [AGENTS.md](AGENTS.md) for the rules, repo layout and workflow.

## Credits

Some pictures are screenshots by members of the Mount & Blade community. See [CREDITS.md](CREDITS.md).
