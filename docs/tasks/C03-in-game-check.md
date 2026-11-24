# C03 in-game check: camp recruitment

For the human tester. The agent has not run any of this. The build passes, the unit tests pass (camp list by culture and tier, unlocks, recruit price with the company factor, refills, capacity, refunds, renumbering, `unlock_band` and `band_unlocked`), and the XML validates.

## Setup

1. Deploy: `dotnet build -c Release -p:DeployToGame=true`
2. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Start a new sandbox campaign with an **Empire** character and finish character creation. Keep a save from the C01 + C02 check to hand for step 17.

An imperial hero's camp offers the 11 imperial bands of tiers 2 to 5. Tier 6 bands, such as `loa:imperial_elite_cataphract` and `loa:khuzait_khans_guard`, are unlock-only.

Prices: recruit price per man × men × the company factor, where the factor is 1 + 0.10 for each band beyond the first + 0.005 for each man of full size. Recruiting counts the company with the new band in it.

## Checks

Open the developer console (Alt + ~) for the `loa.` commands.

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Read the log after the campaign starts | `Loaded 0 band(s) and 0 band unlock(s)` and `Tavern mercenaries close for adventurers while the lockdown and Bands are on` |
| 2 | Close the console. On the map, press **X** | The camp menu opens. The header says `Bands in your company: 0 of 3.` The options are **Recruit a band**, **Refill your bands** (greyed out: every band is at full strength), **Disband a band** (greyed out: you have no bands) and **Break camp** |
| 3 | **Break camp** | Back on the map, with time and the party as before |
| 4 | Press X while typing in the console, inside a town menu, or in a conversation | Nothing opens |
| 5 | `loa.effect add_gold value=50000`. Press X, then **Recruit a band** | A list of the 11 imperial bands with troop pictures, ordered by tier, each with `(tier N, M men): P denars`. Hovering one shows the recruit price per man × men, `Company size: ×…` and the total. No other culture's bands and no tier 6 bands |
| 6 | Pick **Legionary** (8 men) and **Recruit** | `Legionary join your company: 8 men for P.` Gold drops by P. The header now lists `#1 Legionary: 8/8` and a company-factor line: `A company of 1 band(s) and 8 men costs ×1.04 ...` |
| 7 | `loa.recruitable` | The same 11 bands. Every price is higher than before step 6, because each counts a second band |
| 8 | Recruit two more bands from the camp | Bands #2 and #3. **Recruit a band** is now greyed out: your company can't hold another band. `loa.recruitable` marks every band `the party is at band capacity` |
| 9 | Spend gold until you have less than the cheapest band (`loa.effect add_gold value=-49000` or similar). Disband one band (step 11), then open the recruit list | Bands you can't afford are greyed out, with the "You don't have enough gold" hint. `loa.effect add_gold value=50000` to carry on |
| 10 | In the party screen, dismiss 3 Legionaries. Press X | The header shows `#1 Legionary: 5/8`. **Refill your bands: 3 men for N** has a tooltip with band #1's price parts. Pick it: `3 men join your bands for N`, and band #1 is `8/8` |
| 11 | **Disband a band**, pick band #2, then confirm | A confirmation names the band and says it can't be undone. After **Disband**: `You disband <band>. <men> men leave your company.` The old band #3 is now #2. `loa.bands` agrees |
| 12 | Lose every man of one band: dismiss them all in the party screen, or lose a battle. Wait two days | The band stays, at `0/8` or similar. No message disbands it. Its refill price is in **Refill your bands** |
| 13 | `loa.recruit_band loa:khuzait_khans_guard` | `Could not recruit loa:khuzait_khans_guard: not open to this hero ...` |
| 14 | `loa.unlock_band loa:khuzait_khans_guard`, then the camp's recruit list | `Unlocked loa:khuzait_khans_guard. The camp now offers it.` The Khan's Guard is listed after the imperial bands. Recruit it if there is room |
| 15 | `loa.unlock_band` with no id, then `loa.lock_band loa:khuzait_khans_guard` | The first lists the unlock. The second locks it again, and the camp no longer offers it. A recruited Khan's Guard band stays |
| 16 | Unlock it again. Save, quit to the menu and load | The log shows `Loaded <n> band(s) and 1 band unlock(s)`. `loa.bands` lists the same bands, numbered 1 to n. The Khan's Guard is still in the recruit list |
| 17 | Load the C01 + C02 save | It loads with no errors. Its bands are back, renumbered 1 to n in their old order. The town menu has no mercenary market option |
| 18 | Go to a town's tavern | No mercenary hiring option. The tavern's mercenary leader says: "Sorry, captain. Free companies hire out by the band these days... Raise your own bands at your camp." |
| 19 | `loa.camp` from the console, then close the console | The camp menu is open |
| 20 | Mod Options → Life of Adventure → Bands → switch off **Bands and camp recruitment**. Press X, and try `loa.camp` | X does nothing. `loa.camp` says `Bands are switched off in Mod Options.` Tavern mercenaries are back. The game plays as normal |
| 21 | Switch it back on | X opens the camp again, and the tavern closes again |

## Known limits of this slice

- The camp is a game menu, not the Gauntlet camp screen yet, and the X key can't be rebound.
- Refills cost gold only. Paying in provisions comes with C04.
- An `unlock_band` id isn't checked against the loaded packs. The camp leaves out ids no pack defines, and `loa.unlock_band` checks the id.
- Upgrades, troop types shared between bands, and the party size limit work as in the C01 + C02 check.

## Report back

Note any step that differed. Send the LOA log and, for a crash, the game's crash report folder.
