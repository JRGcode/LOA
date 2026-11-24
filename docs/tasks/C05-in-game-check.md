# C05 in-game check: camp upgrades and company purpose

For the human tester. The agent has not run any of this. The build passes, and so do the unit tests. They cover loading the camp content and rejecting bad entries, saving and loading the camp, paying up front, one build at a time, the daily countdown, refunds, tiers replacing each other, the free first purpose, the change price and yearly cooldown, upcoming purposes giving nothing, and the healing, deaths and loot sums. The XML validates.

## Setup

1. Deploy: `dotnet build -c Release -p:DeployToGame=true`
2. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Start a new sandbox campaign with an adventurer start. Keep a C04 save to hand for step 19.
4. Give yourself gold to build with: `campaign.add_gold_to_hero 30000` in the console.

Upgrade prices, tier 1 / 2 / 3:

| Upgrade | Gold | Days | Effect |
| --- | --- | --- | --- |
| Quartermaster's wagons | 1000 / 2500 / 5000 | 3 / 5 / 7 | provisions carried +25 / 50 / 75%, provisions used −5 / 10 / 15% |
| Barracks tents | 1500 / 4000 / 8000 | 4 / 6 / 8 | +1 / 2 / 3 bands |
| Surgeon's tent | 1000 / 2500 / 5000 | 3 / 5 / 7 | daily healing +15 / 30 / 45%, deaths among the struck down −10 / 20 / 30% |
| Scouts' lodge | 800 / 2000 / 4000 | 2 / 4 / 6 | map sight +1 / 2 / 3 |
| War chest | 1500 / 3500 / 7000 | 4 / 6 / 8 | share of plundered gold +10 / 20 / 30% |

## Checks

Open the developer console (Alt + ~) for the `loa.` commands. Press X on the map to open the camp.

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Read the log after the campaign starts | `Loaded the camp: 0 upgrade(s) built, building nothing, purpose none` |
| 2 | Press X | Under the provisions line: "Nothing is being built.", "No upgrades built yet." and "Your company has no purpose yet. The first choice is free." Before **Break camp**: **Build an upgrade** and **Choose your company's purpose (free)** |
| 3 | Pick **Build an upgrade** | Five upgrades in order, each with "tier 1 of 3", gold and days. Hover one: its description, "Now: not built." and "Next tier:" with its effects |
| 4 | Build **Quartermaster's wagons** | "You pay 1000 denars and work begins on Quartermaster's wagons, tier 1. It will take 3 day(s)." Gold drops by 1000. The header shows "Building: Quartermaster's wagons, tier 1. 3 day(s) left." **Build an upgrade** is greyed out: "Your camp is already building something" |
| 5 | Press X again | **Stop building Quartermaster's wagons (1000 denars back)** is there. Pick it, then **Cancel** in the confirmation: nothing changes |
| 6 | Pick it again and confirm | "Work on Quartermaster's wagons stops. 1000 denars are returned to you." Gold is back |
| 7 | Build the wagons again, march or wait three days | Each day the header's days left drops by one, inside a town or out. On the third day: "Your camp finishes Quartermaster's wagons, tier 1." |
| 8 | Press X; hover the map bar's provisions | The header says "Built: Quartermaster's wagons (tier 1 of 3)." `loa.provisions` shows a higher capacity and a lower daily use, each with a **Quartermaster's wagons** line |
| 9 | `loa.set_upgrade loa:barracks_tents 1`, press X | The camp's band count allows one more band. `loa.bands` or the recruit list shows the new limit |
| 10 | `loa.set_upgrade loa:surgeons_tent 3`, fight a battle with wounded men, then hover the party's healing in the party screen | A **Surgeon's tent** line on daily healing. After a few battles, fewer of your struck-down men die than before (a feel check; `loa.bonuses` shows `battle_deaths -0.3`) |
| 11 | `loa.set_upgrade loa:scouts_lodge 3` | Parties are spotted from further away on the map |
| 12 | `loa.set_upgrade loa:war_chest 3`, win a battle against a party carrying gold | The gold you take is about a third more than before. There is no vanilla tooltip for it: `loa.camp_state` lists `battle_gold` from **War chest** |
| 13 | Start a build, then `loa.finish_build` | "Finished … tier …", and the header updates |
| 14 | Build every upgrade to tier 3 with `loa.set_upgrade`, press X | **Build an upgrade** is greyed out: "Every upgrade is fully built." |
| 15 | Pick **Choose your company's purpose (free)** | Six purposes. Hover each: its description, its bonus or "Its bonuses come with contracts." (Scholar, Legitimist, Brigand), and "Favours:" its contracts. Choose **Mercenary**: "Your company is now Mercenary." Gold is unchanged. The header says "Purpose: Mercenary." Band recruit and refill prices are 15% lower, with a **Mercenary** line in their tooltips |
| 16 | Press X | The option now reads **Change your company's purpose (2000 denars)** and is greyed out: "Your company changed its purpose too recently. It can change again in N day(s)." N is about a campaign year |
| 17 | `loa.reset_purpose_cooldown`, change to **Explorer** | 2000 gold is taken. Recruit prices are back to normal; map speed shows an **Explorer** line and provisions use drops 10% |
| 18 | Start a build. Save, quit and load | `loa.camp_state` shows the same tiers, the build with the same days left and gold paid, and the purpose. The log line from step 1 shows the counts. The bonuses are back (`loa.bonuses`) |
| 19 | Load a C04 save | It loads with no errors, the camp is empty and has no purpose |
| 20 | Mod Options → Life of Adventure → Camp → switch off **Camp upgrades and purpose** and wait an hour | The camp lines and options are gone from the camp menu. `loa.bonuses` lists no camp bonuses, and provisions capacity is back to normal. A build doesn't count down. Switch it back on: within an hour everything built and the purpose are back |
| 21 | Play a non-adventurer campaign | No camp upgrades or purpose anywhere; healing, sight and loot are vanilla |
