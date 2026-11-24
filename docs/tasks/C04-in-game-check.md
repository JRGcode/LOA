# C04 in-game check: provisions and no wages

For the human tester. The agent has not run any of this. The build passes, and so do the unit tests. They cover capacity, travel cost by ground and party size, terrain and use modifiers, days left, buying up to capacity, starvation spread, pooling food once, refills in provisions, and the morale line. The XML validates.

## Setup

1. Deploy: `dotnet build -c Release -p:DeployToGame=true`
2. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Start a new sandbox campaign with an adventurer start. Keep a C03 save to hand for step 18.

Numbers to expect:

- **Capacity:** 50 + 3 per man.
- **Use:** about 0.2 provisions per man per marching day on open ground, so 40 men use about 8 a day. Roads cost ×0.8, forests, rivers and swamps ×1.25, and mountains, deserts, canyons and snow ×1.5.
- **Refill price in provisions, per man by tier:** 1, 2, 4, 8, 15, then 30 from tier 6 up. Mounted men cost ×1.5. The total is then multiplied by the company factor.

## Checks

Open the developer console (Alt + ~) for the `loa.` commands.

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Go through all of character creation (it used to crash on leaving the face screen), then read the log | `Patched MapInfoVM.UpdatePlayerInfo` and `Patched CampaignUIHelper.GetPartyFoodTooltip`. Within an hour of game time: `Pooled N food item(s) into N provisions`, with an on-screen message saying your food is pooled into provisions |
| 2 | Open the inventory | No food items are left |
| 3 | Look at the food number on the map bar, then hover it | The number is your provisions. The tooltip is titled **Provisions** with `amount / capacity`, then the marching use, the ground note and the "about N days of marching" line |
| 4 | `loa.provisions` | Amount, capacity, daily use and days left. `Applies to the player's party: True`, and `no wages: True` |
| 5 | Hover the daily gold change in the map bar, or open the clan screen's finances | Wages are cancelled by an **Adventurer: no wages** line. The daily total has no troop wage cost |
| 6 | Hover party morale | A **Provisions** line of +2 (none if you have Warrior's Diet). No food-variety penalty is left over |
| 7 | `loa.provisions`, march for a day across open ground, then `loa.provisions` again | The amount drops by about the daily use |
| 8 | Repeat across a mountain pass or a forest, then along a road | Hard ground uses about 1.5× as much, forests 1.25×, and roads 0.8× |
| 9 | Wait inside a town for a day | Provisions don't drop |
| 10 | Enter a town | **Buy provisions (N of C, P each)** is in the town menu. Hover it: the use lines. Pick it: 10, 25, 50 and "As many as you can", each with a price. Buy 25: your gold drops by 25 × P and the town gets the gold |
| 11 | `loa.set_provisions 0`, then fill the stock up with buying | **Buy provisions** stays available until you reach capacity. At capacity it is greyed out: "Your company can carry no more provisions" |
| 12 | `loa.set_provisions 5` and march | Within a day: "Your provisions will last about N more days of marching", in yellow |
| 13 | `loa.set_provisions 0` and wait a day on the map | Morale shows **Out of provisions −30**. Each day, a red message: "N of your men starved to death". `loa.bands` shows the losses. Heroes never die |
| 14 | `loa.give_provisions 500`. Dismiss a few men from a band. Press X | The camp header shows `Provisions: N of C, about D days of marching.` Next to **Refill your bands** (gold) is **Refill your bands with provisions: M men for P provisions**. Its tooltip shows the per-man provisions price, the company size factor and the total |
| 15 | Pick the provisions refill | "M men join your bands for P provisions." Provisions drop by P, and gold is unchanged |
| 16 | `loa.set_provisions 1`, lose some men again, press X | The provisions refill is greyed out: "You don't have enough provisions" |
| 17 | `loa.set_provisions 80`. Save, quit and load | `loa.provisions` shows 80, and no second pooling message appears |
| 18 | Load a C03 save | It loads with no errors. Within an hour your food is pooled into provisions once |
| 19 | Mod Options → Life of Adventure → Upkeep → switch off **No troop wages for adventurers** | Wages are back in the daily gold change. Provisions still work |
| 20 | Switch off **Provisions replace food** | The map bar shows food again, and the vanilla food tooltip is back. **Buy provisions** and the provisions refill are gone. The party eats food items again; buy some in the market. Switch it back on: the old stockpile is still there |
| 21 | Play a non-adventurer campaign, or look at any AI party | Vanilla food and wages for everyone else |
