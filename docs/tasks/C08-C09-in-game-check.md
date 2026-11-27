# C08 + C09 in-game check: rare contracts, world effects and map icons

This check is for the human tester. The agent has not run any of it. It covers C08 and C09 together.

What has passed so far:
- The build.
- The XML validation.
- 423 unit tests. They cover:
  - need-driven posting, the map cap and the 10-day lapse;
  - notable and lord givers, and pay by power or wealth;
  - deliveries;
  - the success and fail effects;
  - the new settlement conditions and effects;
  - the icon attribute and its defaults;
  - which towns get a map icon, and when the icons rebuild.

The C07 check still applies for taking, beating, abandoning and saving contracts. Where this check differs from C07 (rarity, one offer per town), go by this one.

## Setup

1. Deploy with `dotnet build -c Release -p:DeployToGame=true`.
2. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Start a new sandbox campaign as an adventurer with a party of about 20 men. Keep a C07 save with a contract held to hand for step 22.
4. Open the developer console with Alt + ~ for the `loa.` commands. Unpause the map between steps so the daily tick runs.

The contracts and when towns post them:

| Contract | Posted when | Giver | What success does |
| --- | --- | --- | --- |
| Clear the road | Any time, 2% a day | Notable | The village gains 20 hearths and the giver 5 power |
| Restore order | Town security under 35, 15% a day | Notable or lord | Security +15, loyalty +5, giver +5 power |
| Grain for the town | Town food under 40, 20% a day | Notable or lord | Food +40, loyalty +5 |
| Defend the village | A bound village raided, 15% a day, renown 50+ | Lord | The village gains 30 hearths and 10 militia; loyalty +5 |
| Hunt the bandits | 2+ bandit parties within 8 of the town, 10% a day, renown 50+ | Lord | Security +10, and a faction patrol rides out for 10 days |

## C08 checks: rare, need-driven contracts

| Step | Do | You should see |
| --- | --- | --- |
| 1 | `loa.contracts` on day 1, then again after a few days | It reads "Offers on the map: N of M". M is the number of towns divided by 5, about 10 on the vanilla map. N stays at or below M, and grows slowly |
| 2 | Visit 4 or 5 towns | Most have no board option, or a board saying no one has work and to look in other towns. A town with work shows **Contract board (1 posted)**. It never shows more than 1 |
| 3 | In a town, `loa.contract_needs` | Every contract is listed as NEEDED, with its daily chance, or as not needed, with a reason such as security too high or no raided village |
| 4 | `loa.contract_post` a few times | Offers appear in towns that need them, up to the cap, then it stops. `loa.contracts` shows each offer's pay factor and days until it lapses |
| 5 | Wait 10 days without taking an offer | It lapses. `loa.contracts` no longer lists it, and its board is empty |
| 6 | Find or force a notable's offer (`loa.contract_board` in a town), then hover it | The tooltip has a line saying the giver's power in town sets the pay at X% of the usual, and a line saying what doing it does for the town. A notable with more power pays more |
| 7 | Find a lord's offer, for example Hunt the bandits or Defend the village | The giver is the town's lord. The tooltip says the wealth of the lord's clan sets the pay. A rich clan pays up to twice the usual |
| 8 | Get a Grain for the town offer: lower a town's food, or use `loa.contract_board` until one appears | The line reads "(tier 1, 0 of 20 carried)". The tooltip lists the goods and how many you carry. No parties spawn when you take it |
| 9 | Buy 20 grain, return to that town, and use **Hand over contract goods (1)** | The grain leaves your inventory and the contract succeeds: gold, Prestige and relation. In the town's details, food is up about 40 and loyalty about 5 |
| 10 | Take Restore order in a low-security town, then beat its thugs | Success pays out. The town's security is up about 15, its loyalty about 5, and the giver's power about 5 |
| 11 | Take Restore order and let it time out | It fails with the fail relation, and the town's security drops about 5 |
| 12 | Win Clear the road or Defend the village | The target village's hearths go up (20 or 30). Defend the village also adds 10 militia |
| 13 | Win Hunt the bandits | A **Patrol** party of the town's faction rides out near the town and patrols for about 10 days, then leaves |
| 14 | Hold a contract from a notable, then have that notable die (or wait for it) | The contract is cancelled cleanly, as in C07 |

## C09 checks: map icons

| Step | Do | You should see |
| --- | --- | --- |
| 15 | On the campaign map, look at a town with an offer (`loa.contracts` lists them) | A large round icon floats above the town, separate from its nameplate: a dark disc, a gold rim and a work symbol. Towns with no offer have no icon |
| 16 | Compare the work symbols | Restore order has a security shield, Grain for the town a food icon, Defend the village a militia icon, Hunt the bandits a quest target and Clear the road an infantry figure. These are placeholders (see `docs/art-needed.md`) |
| 17 | Hover over an icon | A hint shows "Work in TOWN", the offer line, the pay and danger tooltip, and a line telling you to go to the town. Moving away hides it |
| 18 | Click an icon | The camera jumps to that town. Your party doesn't move |
| 19 | Pan and zoom the map | The icons stay over their towns, and icons off screen are hidden. Write down if the icon covers the nameplate, or sits too high or too low. The offset is a first guess |
| 20 | Take an offer, or let one lapse | Its icon goes within about half a second. A new offer's icon appears the same way (`loa.contract_post`) |
| 21 | Talk to a party on the map | No icons show over the conversation. They come back after it |
| 22 | Mod Options → Life of Adventure → Contracts → switch off **Contract icons on the map** | The icons go, and the boards still work. Switch it back on and they return. Switching off **Contracts** also hides them |
| 23 | Enter a town or a battle, then return to the map. Then save and load | The icons are back each time, with no duplicates. After each load the log says "Contract map icons added to the map screen" once, and no more until the next load |

## Both

| Step | Do | You should see |
| --- | --- | --- |
| 24 | Load a C07 save that holds a contract | It loads with no errors and the held contract still works. Old boards are gone, and new offers post the C08 way |
| 25 | Play a non-adventurer (vanilla) character | No boards, no contract lines and no map icons |
| 26a | Look at the contract icons on the map (new: the art pass) | Each icon is LOA's own art: a dark bronze-rimmed badge with a painted symbol (crossed swords for fighting, a cart for delivery, a rider for escort, a sealed letter for a missive, and their own symbols for Clear the road, Restore order, Grain for the town, Defend a village, Hunt the bandits and Bounty hunt). A small tail under the badge points down at the town. No vanilla sword or horse-head icons |
| 26b | Look at the stars on each icon | Gold stars across the lower half of the badge, one per tier: one star for a tier 1 offer, two for tier 2, three for tier 3. Hover over it: the hint's "(tier N)" matches the stars. No star with a number in it |
| 26c | Move the cursor over an icon and off again | The badge brightens while the cursor is on it and goes back when it leaves. The hint shows as before, and a click still moves the camera |
| 26 | Play normally for a game week or two | No crashes, and nothing at error level in the log. No raiders or patrols stay on the map after their contract or lifetime ends |

- [ ] A human has run this check
