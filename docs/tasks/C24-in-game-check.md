# C24 in-game check: landing

This check is for the human tester. The agent has not run any of it. The notes are in [C24-landing.md](C24-landing.md).

## Setup

1. Close the launcher, then deploy with `dotnet build -c Release -p:DeployToGame=true`.
2. Open LOA's log at `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`. Landing lines start with `[Landing]`.
3. Start a new sandbox campaign as an adventurer. Leave a few bands in the party, and some men outside them.
4. Open the developer console with Alt + ~.

## Found a realm

| Step | Do | You should see |
| --- | --- | --- |
| 1 | `loa.landing` | "Landing on. The player's clan is an adventurer company." Standing independent, 0 towns and castles. Found a realm: possible. Abandon: "no, the player's clan is already an adventurer company" |
| 2 | Close the console and press X, then open the Decisions tab | A Realm group with "Found a realm". It is greyed out, with lines for a town or castle, clan tier 3, 400 Prestige and 15,000 denars. There is no "Abandon your realm" |
| 3 | `loa.give_fief town_V1` (any town or castle id works) | "town_V1 is the player's. The clan is still an adventurer company and holds 1 town(s) and castle(s)." On the map, a green message: the town is yours, found a realm from the Decisions tab |
| 4 | `loa.effect add_gold value=20000`, `loa.prestige 500`, and raise the clan to tier 3 if needed (vanilla cheat `campaign.add_renown_to_clan` in cheat mode, or play) | The decision's lines turn green in the Decisions tab |
| 5 | Take "Found a realm" | A box asks for the realm's name, with "Realm of" and your clan's name filled in. Type a name and press Done. A green message says the realm is founded and the company is landed. Gold is 15,000 less and Prestige 400 less |
| 6 | Open the Kingdom screen (K) | Your kingdom under the name you typed, with your clan ruling it and the town as its fief |
| 7 | `loa.landing` | "The player's clan is landed." Standing: ruler in your realm |
| 8 | Enter a village or town and talk to the notables | You can recruit volunteers. The lockdown is gone |
| 9 | `loa.bonuses` | Within an hour of game time, the camp bonuses are gone |
| 10 | Save, quit to the menu and load. Check the log | `[Landing] Landing on: the player's clan is landed, ruler, 1 fief(s)`. Still landed |

## Abandon your realm

| Step | Do | You should see |
| --- | --- | --- |
| 11 | Recruit a few men outside any band, then press X and open Decisions | "Abandon your realm" in the Realm group, open to take. "Found a realm" is gone |
| 12 | Take "Abandon your realm" | A red message: you give up your lands and take to the road, with the number of men without a band who leave. Bands, artifacts and companions stay |
| 13 | Kingdom screen and the town's owner | Your kingdom is gone. If another clan was in it, that clan rules it now and holds the town. Otherwise the town belongs to a ruler of its culture |
| 14 | `loa.landing` | Adventurer company again, independent, 0 towns and castles |
| 15 | Try to recruit volunteers in a village | Locked again, as for any adventurer |

## The last fief lost

| Step | Do | You should see |
| --- | --- | --- |
| 16 | `loa.give_fief town_V1`, then `loa.found_realm` and name the realm | Landed again, without the costs |
| 17 | `loa.realm_lost`, then close the console | The "Lands Lost" event. "Take to the road again" has a tooltip saying what it does. "Hold on" is open to everyone |
| 18 | Choose "Hold on" | Nothing changes. `loa.landing` still says landed |
| 19 | Optional: lose the town in a siege, or gift it with the vanilla barter | "Lands Lost" comes up by itself once the last town or castle is gone |

## A vassal granted land

| Step | Do | You should see |
| --- | --- | --- |
| 20 | `loa.abandon_realm`, then join a kingdom as a vassal by talking to a ruler, if your clan's tier allows it | `loa.landing` says adventurer company, standing vassal. Found a realm: no, "sworn to a kingdom" |
| 21 | `loa.give_fief castle_V1` (or be granted one by vote) | A green message: with the castle in your hands you are a landed lord. `loa.landing` says landed |

## The switch

| Step | Do | You should see |
| --- | --- | --- |
| 22 | In Mod Options, "Lands and realms" group, turn Landing off. Then `loa.landing` | "Landing off". The Realm decisions are hidden. Giving or losing fiefs changes nothing. The game plays on normally |
| 23 | Turn Landing back on | The Realm decisions are back |

Report anything that differs, with the step number and the log lines around it.
