# Testing notes, batch 2

Notes from the human tester after the "Notes after C25" build, logged while testing. None of these are built yet. The tester will send more, then they get built together. Each note has a first look at the cause or the work, which still needs checking against the code and refs/1.5.7 before building.

## Bugs

| # | Note | First look |
| --- | --- | --- |
| 1 | The random banner die doesn't change the banner, but it does change the tint of the character's armour | `CreatorSession.ApplyBanner` sets the clan colours (so the armour tint changes) and calls `SetMainClanBanner`, but the banner shown doesn't change. Check how vanilla's banner editor sets `Clan.PlayerClan.Banner` in refs, and that the VM's banner image refreshes after the change |
| 2 | The fifth building slot doesn't fit in the building details panel | The level 5 diamond is clipped at the panel's right edge. Buildings went from 4 to 5 levels in the last batch, but the prefab row was sized for 4 |
| 2a | Faint ghost text ("Locked slot… Command tent level 4") shows behind the attachment picker's cards | Seen in the screenshot. The details panel's locked-slot text isn't hidden while the picker is open, or the picker's background isn't opaque |
| 2b | The panel shows "Attachments: 0 of 0" and "Quartermaster's wagons: 0 of 0 places used" | A building at a level with no attachment places shows "0 of 0" instead of hiding the line or saying when places open |
| 6 | An item's story gives the date as "Day 91077" | Use the game's calendar text ("Summer 1, 1084"). Check `CampaignTime`'s date text in refs/1.5.7 |
| 13 | The game crashed right after some adventurer clans joined a faction | LOA.log has no exception at the crash; its last lines (18:27:24) are ordinary NPC adventurer planning. The crash is outside LOA's own error handling. Adventurer clans are not minor factions, so vanilla's `DiplomaticBartersBehavior.DailyTickClan` lets them join kingdoms as vassals (`ConsiderClanJoin`) and declare war on other clans. A kingdom then treats a LOA-locked party with no fiefs as a vassal (armies, kingdom decisions, claimants). Needs the vanilla crash report to confirm. Likely fix: stop adventurer companies joining kingdoms as vassals, or let them serve only as mercenaries (a design choice) |
| 13a | Earlier in the same log (17:59:22), right after loading: an error in the event window tick and the dialogue tick | `EventsBehavior.Blocker()` threw a NullReferenceException once, just after the campaign started, and both ticks then switch themselves off until the game restarts. Find which reference was null at load (likely a screen or layer not ready yet), and make a single failed tick skip that frame instead of turning events and intrigue dialogues off for the session |

## Content and design changes

These change the design, so each needs a design-doc comment when built.

| # | Note | First look |
| --- | --- | --- |
| 3 | Buildings have too few attachment options. Each should have at least 6, and they can give specific bonuses, such as barracks attachments that boost heavy infantry or archers | Content in `camp.xml`, but troop-type bonuses need a modifier stat key per troop class (infantry, archers, cavalry, heavy) that the game models read. Write attachments per building around what that building affects |
| 4 | Intrigue favours should come as minor and major ones. Major favours are more powerful and do more | A favour tier on the favour state (a new save id), and favour uses split by tier |
| 5 | Decisions specific to the character's culture, and hidden late-game decisions that only show once the player has achieved something (1 million gold, a maxed skill) and give good permanent rewards | Culture can use a `culture_is` condition. Hidden decisions need a "hidden until its conditions are met" flag on the decision, and conditions such as `gold_at_least` and a new `skill_at_least`. Permanent rewards go through the modifier service with no end date |
| 7 | The Stories tab should be hidden unless a story is active. A rare decision could start one | Hide the tab when no chain is active. A decision effect that starts a chain (`start_chain`) |
| 9 | Prestige has no use yet. Use it where it makes sense, such as upgrading artifacts or affecting contract difficulty (inspired by CK3) | A design pass: Prestige costs for artifact upgrades, Prestige unlocking higher-tier contracts, and so on |
| 10 | Contracts should pay only what the board shows: no extra troops, buffs or gold after completion | Remove any reward not in the contract's listed rewards, or show every reward on the board. Check the completion code for extras |
| 11 | The map's contract icon should show when more than one contract is at a place | A count badge on the contract map marker when a settlement has 2 or more offers |
| 12 | With enough Prestige, or enough relation with a clan leader, the leader contacts you to offer a mercenary contract. You must earn enough score to succeed | A new offer route (a message or dialogue from the leader) and a score-based mercenary contract type, with a score target and progress |

## Art

| # | Note | First look |
| --- | --- | --- |
| 8 | `docs/art-needed.md` has no rows for the Stories tab icon or the Decisions tab icon | Add both rows to the camp screen table |

## Status

All 13 notes are built and deployed. Nothing has been run in game yet: the steps are in [testing-notes-batch-2-in-game-check.md](testing-notes-batch-2-in-game-check.md).

| # | What was done |
| --- | --- |
| 1 | The banner die sets the clan banner, and the preview refreshes |
| 2, 2a, 2b | Five levels fit the details panel, the picker hides the locked-slot text, and a building with no places says "Attachments: open at level 1" |
| 3 | Six or more attachments per building, with new troop-class stats (XP and fewer deaths for infantry, archers, cavalry, horse archers and veterans) that the game models read |
| 4 | Favours are minor or major. A major favour opens bigger asks and rests 84 days when called in; a minor one is spent |
| 5 | Six Customs decisions, one per culture, and six Legacy decisions, hidden until their goal is met. The new `once` attribute lets a decision be taken only once, for permanent rewards |
| 6 | Item stories show calendar dates |
| 7 | The Stories tab shows only while a story runs. Put word out for old debts opens one week in every 45 days |
| 8 | Art rows for the Stories and Decisions tab icons, and for the 12 new decisions |
| 9 | Prestige improves artifacts (up to 3 times, 15% each) and buys a contract one tier above what renown opens ("Call on your name for harder work") |
| 10 | Contracts pay only what the board shows |
| 11 | The map's contract icon shows a count badge |
| 12 | A clan leader at war who trusts you (300 Prestige, or relation 20) writes with a score contract, at most every 30 days: 3 per lord captured, 2 per battle won, 1 per village raided. `loa.patron_letter` shows one now |
| 13 | LoaDiplomacyModel stops NPC adventurer clans joining kingdoms or declaring war, and a daily cleanup takes back any that already did. Not confirmed as the crash's cause: no crash report was saved |
| 13a | The event and dialogue ticks wait for the session to launch, and a failed tick turns back on with the next campaign |

## Still needed from the tester

- If the game crashes again, the vanilla crash report from `C:\ProgramData\Mount and Blade II Bannerlord\crashes`. None was saved for note 13.
