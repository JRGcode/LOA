# Testing notes, batch 3

Notes from the human tester while testing the batch 2 build, and what was built for each. Every note is built and deployed: the build, the 1117 unit tests and the XML check pass. No human has played any of it yet; the check is in [testing-notes-batch-3-in-game-check.md](testing-notes-batch-3-in-game-check.md).

## Contracts and the board

| # | Note | What changed |
| --- | --- | --- |
| 1 | A hideout contract's title should say where it is | The title reads "near" the nearest town, castle or village to the hideout. |
| 2 | The favour line should name who owes it | The reward line reads "[Character] owes you a favour". |
| 3 | Prestige should show as an icon | The board and the contract window show Prestige with its icon (`LoaArt/ui/prestige.png`), not the word. |
| 4 | Descriptions and danger lines are too long | Shorter contract descriptions and danger lines. |
| 9 | Gang leaders, and notables with bad traits, should offer criminal contracts | A new giver kind, `givers="criminal"`: gang leaders (`Hero.IsGangLeader`), and notables whose Honor or Mercy is below 0. Three criminal contracts use it: `loa:smuggle_goods` (carry untaxed goods, with a faction patrol ambush; the town's security drops), `loa:gang_war` (beat a rival gang's thugs near the town) and `loa:spirit_away` (take a wanted man to another town, with bounty riders following). All three favour the Brigand and Freebooter purposes. |
| 11 | "Call on your name for harder work" is too cheap and can be repeated at will | It costs 3 times as much (120 Prestige a level, up from 40), and the player can use it once every 15 days across the whole map. The menu option greys out during the cooldown and its tooltip gives the days left. The day of the last use is saved as an `H|day` line in `loa_contracts`, which older builds skip. |
| 12 | Bandits spawned near Vostrum stood in the sea, so they couldn't be clicked | The spawner now rejects any spawn point a land party can't stand on (it checks the navigation face's terrain). A coastal town's spawns land on the shore side. A fleeing party no longer runs to a point out at sea; it holds instead. If no land point is found at all, the spawner uses the centre and logs a warning. |

## Camp

| # | Note | What changed |
| --- | --- | --- |
| 5 | Camp attachments and other bonuses gave troop battle XP, but band troops never upgrade, so it did nothing | Troop XP is gone from LOA's content. New combat stats take its place: `troop_damage` (damage dealt) and `troop_damage_taken` (damage taken), each also per kind (`_infantry`, `_archers`, `_cavalry`, `_horse_archers`, `_veterans`). They count in field battles (`LoaAgentDamageModel`) and in simulated ones (`LoaCombatSimulationModel`), for the player's troops only, not heroes. Both models wrap whatever model was registered before LOA. Attachments, decisions and the Valor trait now use these stats. `troop_battle_xp` still works for content packs. |
| 6 | The barracks should raise the band unit cap by 1 each level | Levels 1 to 5 add 1, 2, 3, 4 and 5 band units, down from 2, 4, 8, 12 and 16. |
| 10 | Clicking a character's thumbnail in the favours list should open their encyclopedia page | The portrait in the Intrigue tab's favours list is a button that opens the hero's encyclopedia page over the camp screen, with a tooltip saying so. Esc closes the encyclopedia first, then the camp screen. |

## Events and dilemmas

| # | Note | What changed |
| --- | --- | --- |
| 7 | Dilemmas should turn the page with a slide and a sound | The event window slides out to the left, changes page off screen, and slides back in from the right (`SlideTransition`). A turn plays the panel sound; an outcome after a skill check plays the quest finished or quest failed sound. Clicks wait until the slide ends. |
| 8 | Dilemmas should show posed 3D characters, as in CK3 | The player and the event's actor stand in their own idle poses. A new `<Pose who="player|actor" pose="" face="" reaction="" when=""/>` element on an event or an option sets a body pose, a face and a one-shot reaction, taken from the game's own conversation animations. An option's pose can apply on success or failure only. After a skill check with no pose for the player, the player reacts positively or negatively. Unknown names are warnings when the content loads and are skipped in game. The figures now also show when an event has an actor and its own art. Five of LOA's events use poses. |

## Save ids

No new save keys. `loa_contracts` gained the `H|day` line (see `State/SaveIds.md`).

## Design doc

Comments to add to the design doc: combat stats replace troop XP (with the two wrapping models), the dilemma slide and poses, the figures showing with an actor, criminal givers, the favour portrait link, and the harder work price and cooldown.
