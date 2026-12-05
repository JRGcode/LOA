# Testing notes, batch 5

Four requests from the human tester after batch 4, and what was built for each, plus a fix to the Mod Options page. The build, the 1250 unit tests and the XML check pass. It is deployed to the game, and no human has played any of it yet. The check is in [testing-notes-batch-5-in-game-check.md](testing-notes-batch-5-in-game-check.md).

## Combat officers

| # | Request | What changed |
| --- | --- | --- |
| 4 | Officer posts that specialise in combat: bonuses to the heroes in the party, troop health, weapon damage and horse speed, so a company can be built around one kind of fighting | Seven new posts in `camp/camp.xml`, listed below. Each bonus grows with the holder's aptitude, like the other posts, and goes through the modifier service under the post's name, so `loa.bonuses` and the post's tooltip show it. |
| 4 | Some posts only for some company purposes | An `<Officer>` can name `purpose="loa:mercenary loa:legitimist"`. The post is closed while the company has another purpose. A post that closes after a purpose change keeps its holder, but its bonus stops until the purpose fits again. A post with no `purpose` is open to every company. The schema (`schemas/Camp.xsd`) and the [modding guide](../modding-guide.md) cover it. |
| 4 | A collapsible divider between open and closed posts | The Officers tab lists the open posts first. Under them a divider, "Unavailable posts (N)", folds the closed posts away, and is shut by default. A post closed by the purpose says which purposes have it; one waiting for a building says what opens it. |

**The new posts**

| Post | Needs | Purposes | Bonuses at full aptitude |
| --- | --- | --- | --- |
| Sword master | Barracks (tents), second tier | Any | +20% one-handed skill to the heroes in the party, +10% one-handed swing damage |
| Champion | Veterans' mess | Freebooter, Brigand | +20% two-handed skill to the heroes, +12% two-handed swing damage |
| Bodyguard captain | Barracks, fourth tier | Legitimist, Mercenary | +40 health to the heroes in the party |
| Shield sergeant | Shield-wall yard | Mercenary, Legitimist | +20 health to infantry |
| Pike master | Barracks, third tier | Mercenary | +15% polearm thrust damage, +10% polearm swing damage, +15% polearm skill to the heroes |
| Master of horse | Horse lines | Explorer, Legitimist | +10% horse speed for cavalry, +15% riding skill to the heroes, +10 health to cavalry |
| Master bowman | Archery butts | Explorer, Brigand | +20% bow skill to the heroes, +10% archer damage |

"Heroes in the party" means the player and every companion or other hero riding in the player's party. The skill bonus is capped at +50% and the horse speed at +25%, however many sources add to them.

**How it reaches battle**

- Hero health: `LoaCharacterStatsModel` (MaxHitpoints), which wraps the model registered before LOA. The hero's health tooltip in the character screen names the post.
- Troop health: `LoaAgentStatModel`, as each troop of the player's party enters battle, by whether it is infantry, archer or cavalry.
- Weapon damage: `LoaAgentDamageModel`, by the weapon's skill and whether the blow is a swing or a thrust.
- Horse speed: `LoaAgentStatModel`, for horses ridden by the player's party.
- Hero weapon skills: a Harmony postfix, `Integration/Patches/PartyHeroSkillPatch.cs`. Sandbox's agent stat model reads skills through its own `GetEffectiveSkill`, so a wrapping model can't change them; the file says why in full. The patch is checked at start-up and switched off with a log line if the method is missing.
- Simulated battles don't use agent stats, so these posts only count in battles that are fought. An overhaul whose agent model doesn't derive from Sandbox's gets the health bonuses but not the skill ones.

## The map bar

| # | Request | What changed |
| --- | --- | --- |
| 1 | A camp button on the bottom bar with clan, party and inventory, in the last slot, with a red "!" when something waits in the camp | `Integration/CampMapButton.cs` adds a "Camp" button second from the end of the bar, just before the last button, vanilla's or another mod's. The last button's frame is the bar's curved end piece, so it stays last and no frame or button has to change (moved there after the first in-game look, where Camp in the last place broke the bar's shape). It is one of vanilla's own bar items, so it gets vanilla's frame, tooltip ("Camp (X)") and red "!" badge. It opens what X opens. The "!" shows while artifact commission requests wait on the Artifacts tab, and its tooltip gives the count. It is greyed out while the camp can't open: in a town menu for a lord, with the camp switched off, or while another screen is open. A new switch, "Camp button on the map bar" in the Bands group of Mod Options, turns it off; that takes effect the next time the map opens. If another mod replaces the bar, LOA logs it once and X still works (`Adapters/MapBarButtons.cs`). |

The icon reuses the camp tab's picture, `LoaArt/ui/tab_camp.png`, on the clan button's frame. A picture drawn for the bar would sit better; it is row 174 of `docs/art-needed.md`.

## Contracts

| # | Request | What changed |
| --- | --- | --- |
| 2 | An expiring contract's map icon should leave with the pop-up animation in reverse | When a town's last offer goes (taken, lapsed, or taken by a rival), its icon now plays the pop-up backwards: it rises a little, then drops away. An icon that gets work again while leaving pops back up from where it is. The timing is in `UI/Contracts/ContractIconPop.cs`, with unit tests. |
| 3 | Mercenary contract offers should come through the contract system, not a separate pop-up | A clan leader's war-score contract (batch 2 note 12) no longer comes as a letter in a pop-up. The leader posts it on their own town's contract board, with a map icon, and a yellow line in the message log says who posted it and where. It is taken from the board like any other offer and lapses after 10 days. The same rules hold: 300 Prestige or relation 20, one every 30 days at most, only while the company serves no kingdom, and a posted one disappears if the company joins one. No rival company takes it, it isn't dropped for being far away, and a town lists one at a time. `loa.patron_letter [hero]` now posts one. `PatronLetter.cs` is gone. |

Vanilla's offer of mercenary service to a kingdom still comes as the game's own pop-up once the company has 50 contracts or 10,000 Prestige (batch 4 note 5). Moving it onto the boards would need a new kind of contract, and the tester chose to leave it as it is.

## Mod Options

| Request | What changed |
| --- | --- |
| The page's title was garbled | MCM shows a settings class's `DisplayName` as it is, so the raw `{=loa_settings_title}` id showed in the title. `LoaMcmSettings.DisplayName` now localizes the text first, so the page is called "Life of Adventure". |
| The page still offered the contract reward pop-up | The "Reward picks" switch is gone from the Contracts group. LOA's own contracts name no reward table, so they never offer picks; a content pack's contract that names one still does, always on (`ILoaSettings.RewardPicksEnabled` is now always true). `loa.rewards` no longer prints the switch. A value saved by an older version in MCM's settings file is ignored. |

## Save ids

No new save keys. Purposes on posts are content, and patron offers are saved as ordinary board offers in `loa_contracts`.

## For the design doc

- Camp → Officers: the seven combat posts, the `purpose` attribute, closed posts keeping their holder, and the folded list.
- Camp: the map bar button and its setting.
- Contracts → clan leaders' score contracts: posted on the giver's board instead of a letter.
- Compatibility: the `GetEffectiveSkill` postfix and the private map bar fields LOA reads.
