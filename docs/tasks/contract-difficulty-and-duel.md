# Harder combat contracts, and a duel

**Difficulty.** Parties spawned as contract opponents have 1.75 times the men (their minimum and maximum too) and are
trained one tier higher. The mod option "Contract enemy strength" (1 to 3) sets this; 1 is the old numbers and training
for tier 2 and up. War and hideout contracts spawn no party of LOA's own, so they are unchanged.

**Duel.** `loa:blood_challenge` is a task contract: travel to the town, and its dilemma opens the game's arena duel
against the top troop of the town's culture. No save changes.

## In-game check

1. Accept Hunt the Bandits with 50 men: each gang has about 53 trained men. Set the option to 1: about 30.
2. `loa.spawn_contract loa:blood_challenge`, accept it and ride to the town. Choose to step onto the sand.
3. The arena loads with you against one champion. Win: the contract succeeds. Lose: it fails and you are wounded.
4. Press the leave key after the duel and check the follow-up appears on the town menu.
5. Wounded, only "Come back tomorrow" and "Refuse" show.
