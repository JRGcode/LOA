# In-game check: stronger NPC adventurers, road dilemmas, artifact finds, trait bullets, contract previews, task contracts

Agents built and unit-tested this batch. No human has run it in game yet. Use a new campaign with LOA's Bands, Contracts, Events and Artifacts switched on in Mod Options, and keep the LOA log open.

## 1. NPC adventurers

1. On the campaign map, run `loa.spawn_adventurer loa:ragna_grey_pelt`.
2. Look at the company's party.
   - It starts with 2 to 4 bands, mostly tier 2 to 4, and the tiers vary from company to company. Spawn a few to see the spread.
   - It never has more than 80 men. Later it may buy bands up to 5, but only with gold.
3. Let several days pass while it moves around.
   - It never recruits in towns or villages and never takes troops from its prisoners. Its size only drops through fighting.
   - The log has no "recruited" lines for it.

## 2. Road dilemmas on travelling contracts

1. In a town, take an escort, missive, transport or escort-person contract: `loa.spawn_contract loa:escort_caravan`.
   - About 1.5 days out, three times in four, one of three dilemmas opens: Riders on the Ridge, Toll at the Ford, or Stuck in the Pass.
   - Each option's tooltip lists its skill XP and trait XP.
2. To reach each one directly, run `loa.fire_event loa:contract_road_watchers`, `loa.fire_event loa:contract_road_toll` and `loa.fire_event loa:contract_road_breakdown`.
3. Pass a check: you get the skill XP and trait XP, and nothing spawns.
4. Fail a check, or pick the fight option: as soon as the window closes and you are on open ground, a hostile party falls on you and the battle screen opens. You can't ride away from it first.
5. While you are inside a town, the attack waits. Leave the town and it comes within moments.
6. Smuggling contracts never get these dilemmas.

## 3. Artifact finds

1. On open ground away from settlements, run `loa.fire_event loa:old_fort_rest`.
   - Pass Scouting or Engineering: you get a new common artifact in storage.
   - Fail: you get a little gold instead.
   - The rest option gives +5 morale for 3 days, and `loa.bonuses` shows it with its source.
2. In a town with at least 1,200 gold, run `loa.fire_event loa:merchant_curio`.
   - A successful Trade haggle costs 700 and gives an artifact with a 10% chance of being famed. A failed haggle costs the full 1,200 and still gives an artifact.
   - Paying the asking price costs 1,200 and gives an artifact with a 5% chance of being famed.
   - Gold drops by the right amount each time, and the artifact appears in the camp's artifact storage.

## 4. Trait bonuses as bullets

1. Open the camp, go to the Traits tab and select a trait you own.
   - Current, paused and next-rank bonuses are a bulleted list, one bonus per line, with no commas.
   - Long lists don't overflow their panel.

## 5. Contract previews above your renown

1. Start a character with little renown and visit many towns' boards over a couple of weeks.
   - Now and then (about 1 offer in 20) a board offers a tier 3, 4 or 5 contract you haven't unlocked.
   - Its tooltip says it is beyond your renown and far more dangerous.
   - Taking it works, at that tier's pay and danger.

## 6. Task contracts (skill-check work in town)

1. In a town, run `loa.spawn_contract loa:town_fire_bell`, or any other `loa:town_*` contract from `contracts/town-work.xml`.
   - The quest log says to settle the matter in the town, and the board shows its danger as "a test of skill, not of arms".
   - The dilemma opens while you are still in the town. If you leave first, it waits until you come back.
2. Pass the check: the contract succeeds at once and pays its gold, Prestige and relation. Skill and trait XP arrive too.
3. Fail the check: the contract fails at once and you lose relation with the giver.
4. Walking away cancels the contract with no penalty.
5. Take another task contract, leave town, and let it run out: it fails when the time is up.
6. Finish four task contracts: Silver Tongue gains its contract XP, as it does for deliveries and missives.

## Switching off

- With Contracts switched off, no road dilemmas or task contracts appear, and `end_contract` does nothing.
- With Artifacts switched off, the old fort and merchant dilemmas don't appear.
- With NPC adventurers switched off, the rest of the game plays normally.
